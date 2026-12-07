"""List runtime files for one WeChat export and optionally check the public CDN."""
import hashlib
import json
import os
import re
import shutil
import sys
import tempfile
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.parse import quote, urlsplit
from urllib.request import Request, urlopen


def runtime_files(export):
    web = export / "webgl"
    mini = export / "minigame"
    game = (mini / "game.js").read_text(encoding="utf-8-sig")

    def setting(name, pattern):
        match = re.search(r"\b" + name + r":\s*'(" + pattern + r")'", game)
        if not match:
            raise ValueError(f"game.js 缺少 {name}")
        return match[1]

    cdn = setting("DATA_CDN", "[^']*").rstrip("/")
    bootstrap = setting("DATA_FILE_MD5", "[a-f0-9]{16}")
    wasm = setting("CODE_FILE_MD5", "[a-f0-9]{16}")
    files = [web / (bootstrap + ".webgl.data.unityweb.bin.txt"),
             web / (wasm + ".webgl.wasm.code.unityweb.wasm.br")]
    loader = (mini / "load-wechat-archive.js").read_text(encoding="utf-8-sig")
    archive = json.loads(re.search(r"const archive = (\{[^}]+\});", loader)[1])
    if not re.fullmatch("unity-archive-[a-f0-9]{16}", archive["folder"]):
        raise ValueError("启动归档目录无效")
    size = archive["chunkSize"]
    for offset in range(0, archive["length"], size):
        chunk = web / archive["folder"] / str(offset // size)
        if chunk.stat().st_size != min(size, archive["length"] - offset):
            raise ValueError(f"分片大小不符：{chunk}")
        files.append(chunk)

    streaming = web / "StreamingAssets"
    gameplay = streaming / "gameplay"
    catalog = web / "wechat-gameplay-catalog.json"
    if catalog.exists():
        packs = json.loads(catalog.read_text(encoding="utf-8-sig"))["packs"]
        for pack in packs:
            if not re.fullmatch(r"[a-f0-9]{32}-[a-z0-9-]+\.bundle", pack["file"]):
                raise ValueError(f"玩法资源名无效：{pack['file']}")
            files.append(gameplay / pack["file"])
    elif gameplay.is_dir():
        # Older exports have no sidecar. Never silently pick between old versions.
        packs = sorted(gameplay.glob("*.bundle"))
        names = [p.name.partition("-")[2] for p in packs]
        if len(names) != len(set(names)):
            raise ValueError("目录中存在多个版本的玩法包，请重新导出以生成准确的玩法清单")
        files.extend(packs)
    files.extend(sorted(p for p in streaming.rglob("*") if p.is_file() and gameplay not in p.parents))
    for file in files:
        if not file.is_file():
            raise FileNotFoundError(file)
    return cdn, files


def check_file(cdn, web, file):
    url = cdn + "/" + quote(file.relative_to(web).as_posix())
    try:
        with urlopen(Request(url, method="HEAD"), timeout=8) as response:
            tag = response.headers.get("ETag", "").strip('"').lower()
            if re.fullmatch("[a-f0-9]{32}", tag):
                local = hashlib.md5(file.read_bytes()).hexdigest()
                return "已一致" if tag == local else "需要上传"
            return "待核实"
    except HTTPError as error:
        return "需要上传" if error.code == 404 else "待核实"
    except (URLError, OSError):
        return "待核实"


def write_report(export, online):
    web = export / "webgl"
    cdn, files = runtime_files(export)
    groups = defaultdict(list)
    if online and urlsplit(cdn).scheme in ("http", "https"):
        with ThreadPoolExecutor(max_workers=8) as pool:
            statuses = list(pool.map(lambda file: check_file(cdn, web, file), files))
    else:
        statuses = ["待核实" if online else "本包引用"] * len(files)
    for file, status in zip(files, statuses):
        groups[status].append(file.relative_to(web).as_posix())
    lines = ["微信小游戏 CDN 上传清单", f"资源根地址：{cdn}", f"本地目录：{web}",
             "文件路径相对于 webgl。上传时保留目录层级，完成后再发布同目录下的 minigame。"]
    if online:
        lines.append("需要上传 = 线上缺失或内容不同；待核实 = 无法确认线上内容。")
    else:
        lines.append("双击同目录的「检查CDN.cmd」比对线上内容，刷新此清单。")
    for status in (["需要上传", "待核实", "已一致"] if online else ["本包引用"]):
        lines.extend(["", f"【{status}】{len(groups[status])} 个文件", *groups[status]])
    target = export / "CDN上传清单.txt"
    with tempfile.NamedTemporaryFile("w", encoding="utf-8-sig", dir=export, delete=False) as tmp:
        tmp.write("\n".join(lines) + "\n")
    Path(tmp.name).replace(target)
    return target


def install_checker(export):
    shutil.copyfile(__file__, export / "check_cdn.py")
    (export / "检查CDN.cmd").write_bytes(
        b'@echo off\r\ncd /d "%~dp0"\r\npython check_cdn.py --open\r\nif errorlevel 1 pause\r\n'
    )
    write_report(export, online=False)


if __name__ == "__main__":
    report = write_report(Path(__file__).resolve().parent, online=True)
    if "--open" in sys.argv:
        os.startfile(report)
