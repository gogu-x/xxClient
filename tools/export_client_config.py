"""从 glconf TSV 导出 Unity 客户端配置。仅依赖 Python 3 标准库。"""
import argparse
import csv
import filecmp
import hashlib
import json
import math
import os
import re
import shutil
import struct
import tempfile
import uuid
from pathlib import Path

CLIENT = Path(__file__).resolve().parents[1]
PACKAGE = CLIENT / "Packages/com.xiuxian.config"
RESOURCES = Path("Runtime/Resources/GameConfig")
CODE = Path("Runtime/GameConfig.Generated.cs")
MAGIC = b"XCF1"
# 表格类型、C# 类型、BinaryReader 的解码方法。
TYPES = {
    "int": ("int", "ReadInt32"), "long": ("long", "ReadInt64"),
    "float": ("float", "ReadSingle"), "double": ("double", "ReadDouble"),
    "bool": ("bool", "ReadBoolean"), "string": ("string", None),
    "TypIDVal": ("ConfigEffect", None),
    "RewardItem": ("ConfigReward", None),
}
FORMATS = {"int": "<i", "long": "<q", "float": "<f", "double": "<d", "bool": "<?"}


def validate_name(name):
    if not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", name):
        raise ValueError(f"无效的 C# 标识符 {name!r}")


def encode_value(kind, value):
    if kind.endswith("[]"):
        if not isinstance(value, list):
            raise ValueError("应为数组")
        return struct.pack("<i", len(value)) + b"".join(encode_value(kind[:-2], item) for item in value)
    if kind == "string":
        if not isinstance(value, str):
            raise ValueError("应为字符串")
        raw = value.encode("utf-8")
        return struct.pack("<i", len(raw)) + raw
    if kind == "TypIDVal":
        if not isinstance(value, dict) or value.keys() - {"typ", "id", "val", "pro"}:
            raise ValueError("TypIDVal 仅接受 typ、id、val、pro")
        return (encode_value("string", value.get("typ", "")) + encode_value("int", value.get("id", 0))
                + encode_value("long", value.get("val", 0)) + encode_value("int", value.get("pro", 0)))
    if kind == "RewardItem":
        if not isinstance(value, dict) or value.keys() - {"id", "count"}:
            raise ValueError("RewardItem 仅接受 id、count")
        return encode_value("int", value.get("id", 0)) + encode_value("long", value.get("count", 0))
    if kind in ("int", "long") and type(value) is not int:
        raise ValueError("应为整数")
    if kind in ("float", "double") and (type(value) not in (float, int) or not math.isfinite(value)):
        raise ValueError("应为有限数值")
    if kind == "bool" and type(value) is not bool:
        raise ValueError("应为布尔值")
    return struct.pack(FORMATS[kind], value)


def parse_cell(raw, kind):
    if kind.endswith("[]"):
        return json.loads(raw) if raw.strip() else []
    if kind in ("TypIDVal", "RewardItem"):
        return json.loads(raw)
    if kind in ("int", "long"):
        return int(raw)
    if kind in ("float", "double"):
        return float(raw)
    if kind == "bool":
        values = {"true": True, "false": False, "1": True, "0": False, "": False}
        if raw.strip().lower() not in values:
            raise ValueError("无效的布尔值")
        return values[raw.strip().lower()]
    return raw


def columns_for(header):
    domains, types, names = header[1:4]
    if not (len(domains) == len(types) == len(names)):
        raise ValueError("域、类型、字段名列数不一致")
    columns = []
    for index, (domain, kind, name) in enumerate(zip(domains, types, names)):
        domain, kind, name = domain.strip().lower(), kind.strip(), name.strip()
        if domain not in ("s", "cs", "sc", "c", ""):
            raise ValueError(f"第 {index + 1} 列的域无效: {domain!r}")
        if "c" not in domain:
            continue
        validate_name(name)
        if kind.removesuffix("[]") not in TYPES:
            raise ValueError(f"{name}: 未支持的类型 {kind!r}")
        columns.append((index, name, kind))
    if columns:
        if columns[0] not in ((0, "CfgID", "int"), (0, "ID", "int")):
            raise ValueError("首列主键 ID 或 CfgID 必须是标为 c/cs 的 int")
        if len({name for _, name, _ in columns}) != len(columns):
            raise ValueError("客户端列名重复")
    return columns


def validate_battle(statuses, skills):
    if not statuses or not skills:
        raise ValueError("战斗表现必须同时导出非空的 BattleStatusCfg 和 BattleSkillCfg")
    kinds = {row["CfgID"]: row["Kind"] for row in statuses}
    for key, kind in kinds.items():
        if key <= 0 or not 1 <= kind <= 5:
            raise ValueError(f"BattleStatusCfg {key}: 未知状态类型 {kind}")
    for row in skills:
        key = row["CfgID"]
        if key <= 0 or row["TargetRule"] <= 0 or row["Cooldown"] < 0 or not row["Effects"]:
            raise ValueError(f"BattleSkillCfg {key}: 目标、冷却或效果无效")
        for effect in row["Effects"]:
            kind = effect.get("typ")
            if kind == "battle_status":
                if effect.get("id") not in kinds:
                    raise ValueError(f"BattleSkillCfg {key}: 引用了不存在的状态 {effect.get('id')}")
            elif kind not in ("battle_damage", "battle_heal"):
                raise ValueError(f"BattleSkillCfg {key}: 未知效果 {kind}")


# 任务跳转入口，空字符串表示无跳转。
TASK_ROUTES = ("", "Realm", "Equipment", "Talent", "Cultivation")
# 全服任务类型编号，与 gogs/def/task_type.go 保持一致。
TASK_TYPES = (1, 2, 3, 102, 103, 104, 105, 106, 107, 108)
# TaskCfg.category：1=主线，2=每日，3=每周。
TASK_MAIN, TASK_CATEGORIES = 1, (1, 2, 3)


def validate_cultivation(tables):
    rules = {row["CfgID"]: row for row in tables["CultivationRuleCfg"]}
    realms = {row["CfgID"]: row for row in tables["CultivationRealmCfg"]}
    pills = {row["CfgID"]: row for row in tables["CultivationPillCfg"]}
    if not rules.get(1) or rules[1]["OfflineSeconds"] <= 0 or not pills:
        raise ValueError("CultivationRuleCfg 缺少有效的离线规则或丹药目录")
    visited = set()
    key = rules[1]["InitialRealm"]
    while key:
        if key in visited or key not in realms:
            raise ValueError(f"CultivationRealmCfg 的突破链路无效，境界 {key}")
        visited.add(key)
        realm = realms[key]
        if realm["NextID"] and (realm["Required"] <= 0 or realm["PerMinute"] < 0):
            raise ValueError(f"CultivationRealmCfg {key}: 修炼门槛或收益无效")
        key = realm["NextID"]
    if not visited:
        raise ValueError("CultivationRuleCfg 缺少起始境界")
    for row in pills.values():
        if row["Gain"] <= 0:
            raise ValueError(f"CultivationPillCfg {row['CfgID']}: 获得修为必须大于零")


def validate_tasks(tables):
    items = {row["CfgID"] for row in tables["ItemCfg"]}
    tasks = {row["CfgID"]: row for row in tables["TaskCfg"]}
    for key, row in tasks.items():
        if row["Route"] not in TASK_ROUTES:
            raise ValueError(f"TaskCfg {key}: 未注册的跳转入口 {row['Route']!r}")
        if row["Category"] not in TASK_CATEGORIES or row["TaskType"] not in TASK_TYPES or row["Target"] <= 0:
            raise ValueError(f"TaskCfg {key}: 分类、任务类型或目标值无效")
        if not row["Rewards"] or any(r.get("id") not in items or r.get("count", 0) <= 0 for r in row["Rewards"]):
            raise ValueError(f"TaskCfg {key}: 奖励为空或引用了不存在的资源")
        nxt = row["NextID"]
        if nxt and (row["Category"] != TASK_MAIN or tasks.get(nxt, {}).get("Category") != TASK_MAIN):
            raise ValueError(f"TaskCfg {key}: next_id 只能在主线任务之间链接")


def export_table(path, stage, records=None):
    with path.open(encoding="utf-8-sig", newline="") as source:
        reader = csv.reader(source, delimiter="\t", strict=True)
        header = [next(reader, None) for _ in range(9)]
        if None in header:
            raise ValueError("TSV 缺少九行表头")
        columns = columns_for(header)
        if not columns:
            return None
        name = path.stem
        validate_name(name)
        if name in {"GameConfig", "ResetConfigTables"} or any(field == name + "Row" for _, field, _ in columns):
            raise ValueError("表名或字段名与生成的 C# 成员冲突")
        schema = json.dumps([name, [(n, k) for _, n, k in columns]], separators=(",", ":")).encode()
        fingerprint = hashlib.sha256(schema).digest()[:8]
        ids = set()
        with (stage / RESOURCES / (name + ".bytes")).open("wb") as binary:
            binary.write(MAGIC + fingerprint + bytes(4))
            for row in reader:
                if not any(cell.strip() for cell in row):
                    continue
                if len(row) != len(header[3]):
                    raise ValueError(f"第 {reader.line_num} 行列数错误")
                values = {} if records is not None else None
                for index, field, kind in columns:
                    try:
                        value = parse_cell(row[index], kind)
                        if index == 0:
                            if value in ids:
                                raise ValueError(f"主键重复: {value}")
                            ids.add(value)
                        binary.write(encode_value(kind, value))
                        if values is not None:
                            values[field] = value
                    except (ValueError, TypeError, OverflowError, struct.error) as error:
                        raise ValueError(f"第 {reader.line_num} 行 {field} ({kind}): {error}") from error
                if records is not None:
                    records.append(values)
            binary.seek(12)
            binary.write(struct.pack("<i", len(ids)))
    return name, columns, int.from_bytes(fingerprint, "little")


def csharp_field(kind):
    array = kind.endswith("[]")
    base = kind.removesuffix("[]")
    typename, method = TYPES[base]
    reader = "r" if array else "reader"
    if method:
        expression = f"{reader}.{method}()"
    elif base == "string":
        expression = f"ConfigBinary.ReadString({reader})"
    else:
        expression = f"new {typename}({reader})"
    if array:
        return typename + "[]", f"ConfigBinary.ReadArray(reader, r => {expression})"
    return typename, expression


def generate_code(tables):
    lines = ["// 自动生成。请修改 glconf 源表后重新导出。", "using System.IO;", "using UnityEngine;", "",
             "namespace XiuXian.Config", "{", "    public static class GameConfig", "    {"]
    for name, columns, fingerprint in tables:
        key = columns[0][1]
        lines.extend([f"        public static readonly ClientTable<Rows.{name}Row> @{name} =",
                      f'            new ClientTable<Rows.{name}Row>("{name}", 0x{fingerprint:016X}UL,',
                      f"                reader => new Rows.{name}Row(reader), row => row.@{key});", ""])
    lines.extend(["        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]",
                  "        private static void ResetConfigTables()", "        {"])
    for name, _, _ in tables:
        lines.append(f"            @{name}.Clear();")
    lines.extend(["        }", "    }", "}", "", "namespace XiuXian.Config.Rows", "{"])
    for name, columns, _ in tables:
        lines.extend([f"    public sealed class {name}Row", "    {"])
        for _, field, kind in columns:
            lines.append(f"        public readonly {csharp_field(kind)[0]} @{field};")
        lines.extend(["", f"        internal {name}Row(BinaryReader reader)", "        {"])
        for _, field, kind in columns:
            lines.append(f"            this.@{field} = {csharp_field(kind)[1]};")
        lines.extend(["        }", "    }", ""])
    lines.extend(["}", ""])
    return "\n".join(lines)


def asset_meta(relative):
    guid = uuid.uuid5(uuid.NAMESPACE_URL, f"com.xiuxian.config/{relative.as_posix()}").hex
    return (f"fileFormatVersion: 2\nguid: {guid}\nTextScriptImporter:\n  externalObjects: {{}}\n"
            "  userData:\n  assetBundleName:\n  assetBundleVariant:\n").encode()


def publish(stage, output, check):
    expected = {p.relative_to(stage) for p in stage.rglob("*") if p.is_file()}
    changed = []
    for rel in sorted(expected):
        path = output / rel
        if not path.is_file() or not filecmp.cmp(path, stage / rel, shallow=False):
            changed.append(rel)
    # 只清理由本工具生成且已经撤表的资源。GUID 可避免误删手工资产。
    obsolete = []
    for meta in (output / RESOURCES).glob("*.bytes.meta"):
        asset = meta.with_suffix("")
        rel = asset.relative_to(output)
        if rel not in expected and meta.read_bytes().splitlines()[:2] == asset_meta(rel).splitlines()[:2]:
            obsolete.extend([asset, meta])
    if check:
        if changed or obsolete:
            files = [str(p) for p in changed] + [str(p.relative_to(output)) for p in obsolete]
            raise ValueError("产物缺失或过期: " + ", ".join(files))
        return
    for rel in changed:
        path = output / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        # 在目标目录内原子替换，导出到不同文件系统时也适用。
        with tempfile.NamedTemporaryFile(dir=path.parent, suffix="~", delete=False) as temp:
            temp_path = Path(temp.name)
        try:
            shutil.copyfile(stage / rel, temp_path)
            os.chmod(temp_path, 0o644)
            os.replace(temp_path, path)
        finally:
            temp_path.unlink(missing_ok=True)
    for path in obsolete:
        path.unlink(missing_ok=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=CLIENT.parent / "glconf", help="TSV 源目录")
    parser.add_argument("--output", type=Path, default=PACKAGE, help="配置包根目录（生成产物写入 Runtime）")
    parser.add_argument("--check", action="store_true", help="仅检查产物是否最新")
    args = parser.parse_args()
    try:
        paths = sorted(args.source.glob("*.tsv"))
        if not paths:
            raise ValueError(f"{args.source}: 没有 TSV 表")
        with tempfile.TemporaryDirectory() as folder:
            stage = Path(folder)
            (stage / RESOURCES).mkdir(parents=True)
            tables = []
            seen_names = set()
            battle = {"BattleStatusCfg": [], "BattleSkillCfg": []}
            cultivation = {name: [] for name in ("CultivationRuleCfg", "CultivationRealmCfg", "CultivationPillCfg")}
            task = {name: [] for name in ("TaskCfg", "ItemCfg")}
            validated = {**battle, **cultivation, **task}
            for path in paths:
                try:
                    table = export_table(path, stage, validated.get(path.stem))
                except (ValueError, csv.Error) as error:
                    raise ValueError(f"{path}: {error}") from error
                if table:
                    if path.stem.casefold() in seen_names:
                        raise ValueError(f"{path}: 客户端表名大小写冲突")
                    seen_names.add(path.stem.casefold())
                    tables.append(table)
                    rel = RESOURCES / (path.stem + ".bytes")
                    (stage / (str(rel) + ".meta")).write_bytes(asset_meta(rel))
            if args.output.resolve() == PACKAGE.resolve() or any(p.stem in battle for p in paths):
                try:
                    validate_battle(battle["BattleStatusCfg"], battle["BattleSkillCfg"])
                except KeyError as error:
                    raise ValueError(f"战斗表现缺少客户端字段 {error}") from error
            if args.output.resolve() == PACKAGE.resolve() or any(p.stem in cultivation for p in paths):
                try:
                    validate_cultivation(cultivation)
                except KeyError as error:
                    raise ValueError(f"修炼配置缺少客户端字段 {error}") from error
            if args.output.resolve() == PACKAGE.resolve() or any(p.stem == "TaskCfg" for p in paths):
                try:
                    validate_tasks(task)
                except KeyError as error:
                    raise ValueError(f"任务配置缺少客户端字段 {error}") from error
            (stage / CODE).write_bytes(generate_code(tables).encode())
            publish(stage, args.output, args.check)
            print(f"{'校验' if args.check else '导出'}成功，共 {len(tables)} 张客户端表，目录 {args.output}")
    except (OSError, ValueError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
