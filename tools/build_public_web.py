"""Build a mobile Web player in an isolated copy, with downloadable battle assets."""
import argparse
import json
import re
import shutil
import subprocess
import tempfile
from pathlib import Path
from urllib.parse import urlsplit


def prepare(project, gate):
    endpoint = urlsplit(gate)
    if endpoint.scheme not in ("ws", "wss") or not endpoint.hostname:
        raise ValueError("Expected an absolute WebSocket endpoint")
    (project / "Library").mkdir(exist_ok=True)
    workspace = Path(tempfile.mkdtemp(prefix="PublicWeb-", dir=project / "Library"))
    stage = workspace / "g1Client"
    config_tables = workspace / "glconf"
    config_tables.mkdir()
    for name in ("BattleStatusCfg.tsv", "BattleSkillCfg.tsv"):
        shutil.copy2(project.parent / "glconf" / name, config_tables / name)
    for folder in ("Assets", "Packages", "ProjectSettings"):
        shutil.copytree(project / folder, stage / folder)
    resources = stage / "Assets/Resources"
    monsters = resources / "Characters/MixamoMonsters"
    destination = stage / "Assets/PublicWebMonsters"
    monsters.rename(destination)
    monsters.with_suffix(".meta").rename(destination.with_suffix(".meta"))
    # Retired rigs and the earlier vampire animations are still available to
    # editor tools. Only explicitly referenced legacy assets belong in a player.
    legacy = stage / "Assets/PublicWebLegacy"
    legacy.mkdir()
    for asset in [resources / "BattleAnimations/Vampire", *sorted((resources / "Characters").glob("*.fbx")),
                  resources / "Characters/VampireTextures", resources / "Characters/MawTextures"]:
        if asset.exists():
            asset.rename(legacy / asset.name)
            asset.with_name(asset.name + ".meta").rename(legacy / (asset.name + ".meta"))
    config = resources / "GateConfig.asset"
    contents, count = re.subn(r"(?m)^  gateUrl:.*$", lambda _: "  gateUrl: " + gate, config.read_text())
    if count != 1:
        raise ValueError("Missing gateUrl in GateConfig.asset")
    config.write_text(contents)
    settings = stage / "ProjectSettings/ProjectSettings.asset"
    source = settings.read_text(encoding="utf-8")
    def release_defines(match):
        symbols = [s for s in match[1].split(";") if s and s != "XIUXIAN_DEV_TOOLS"]
        return "    WebGL: " + ";".join([*symbols, "XIUXIAN_SPLIT_WEB"])
    source, count = re.subn(r"(?m)^    WebGL: ([^\r\n]*)$", release_defines, source, count=1)
    if count != 1:
        raise ValueError("Missing WebGL scripting defines")
    settings.write_text(source, encoding="utf-8")
    return stage


def package(build, output):
    output.parent.mkdir(parents=True, exist_ok=True)
    html = (build / "index.html").read_text(encoding="utf-8")
    exclude_debug = shutil.ignore_patterns("*DoNotShip*", "*BackUpThisFolder*")

    def exclude_stale_files(directory, names):
        excluded = exclude_debug(directory, names)
        if Path(directory) == build / "Build":
            excluded.update(name for name in names if name.endswith(
                (".data.unityweb", ".wasm.unityweb", ".framework.js.unityweb", ".loader.js")) and name not in html)
        return excluded

    shutil.copytree(build, output, ignore=exclude_stale_files)
    data_file, = (output / "Build").glob("*.data.unityweb")
    size = data_file.stat().st_size
    part_size = 4 * 1024 * 1024
    parts = 0
    with data_file.open("rb") as source:
        while chunk := source.read(part_size):
            data_file.with_name(f"{data_file.name}.part{parts:03}").write_bytes(chunk)
            parts += 1
    manifest = dict(file="Build/" + data_file.name, bytes=size, partBytes=part_size, parts=parts)
    loader = Path(__file__).with_name("web_split_data.js").read_text(encoding="utf-8")
    script = data_file.name.split(".")[0] + ".parts.js"
    (output / "Build" / script).write_text(loader.replace("__DATA_PARTS__", json.dumps(manifest)), encoding="utf-8")
    index = output / "index.html"
    if "</head>" not in html or data_file.name not in html:
        raise ValueError("Generated template does not reference the expected data file")
    index.write_text(html.replace("</head>", f'<script src="Build/{script}"></script>\n</head>', 1), encoding="utf-8")
    data_file.unlink()
    shutil.make_archive(str(output), "zip", output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--unity", required=True, type=Path)
    parser.add_argument("--gate", required=True)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    project = Path(__file__).resolve().parents[1]
    output = args.output.resolve()
    if output.exists() or Path(str(output) + ".zip").exists():
        raise FileExistsError(output)
    stage = prepare(project, args.gate)
    print("Staging project:", stage, flush=True)
    command = [str(args.unity), "-batchmode", "-nographics", "-quit", "-projectPath", str(stage),
               "-buildTarget", "WebGL", "-executeMethod", "XiuXian.EditorTools.PublicWebBuilder.Build"]
    log = stage / "build.log"
    build = subprocess.run([*command, "-logFile", str(log)])
    if build.returncode and log.exists() and "Backend has requested a buildprogram run 6 times" in log.read_text(
            encoding="utf-8", errors="replace"):
        # Bee can hit its graph-regeneration limit on the first clean WebGL build.
        # A second invocation reuses the compiled player and completes the template.
        build = subprocess.run([*command, "-logFile", str(stage / "retry.log")])
    build.check_returncode()
    package(stage / "PublicWeb", output)
