"""Move the large Unity asset archive out of the simulator's single binary request."""
import hashlib
import json
import os
import re
import struct
import subprocess
import sys
from pathlib import Path


def brotli_bootstrap(bootstrap):
    # Node's built-in Brotli is also used by our export verifier. CDN loading
    # remains available on build machines without the encoder.
    script = """
const zlib = require('node:zlib');
const input = require('node:fs').readFileSync(0);
const output = zlib.brotliCompressSync(input, {params: {
    [zlib.constants.BROTLI_PARAM_QUALITY]: 11,
    [zlib.constants.BROTLI_PARAM_LGWIN]: 22
}});
if (!zlib.brotliDecompressSync(output).equals(input)) process.exit(1);
process.stdout.write(output);
"""
    try:
        node = os.environ.get("XIUXIAN_WECHAT_NODE") or "node"
        return subprocess.run([node, "-e", script], input=bootstrap, stdout=subprocess.PIPE,
                              stderr=subprocess.PIPE, check=True, timeout=300).stdout
    except (OSError, subprocess.SubprocessError) as error:
        print(f"Bootstrap Brotli unavailable, using CDN: {error}")
        return None


def package_bootstrap(directory, js, digest, compressed):
    descriptor_path = directory / "game.json"
    version_path = directory / "check-version.js"
    descriptor = json.loads(descriptor_path.read_text(encoding="utf-8-sig"))
    version_js = version_path.read_text(encoding="utf-8-sig")
    package = directory / "data-package"
    if package.resolve() != directory.resolve() / "data-package":
        raise ValueError("Unexpected data-package path")

    # Use the SDK's own platform and version tests. Devices without Brotli support
    # select the uncompressed CDN file and retain the original version gate.
    capability = "supportsBootstrapBrotli"
    version_export = f"export const {capability} = !(isPcBrotliInvalid || isMobileBrotliInvalid);"
    version_js = version_js.replace("\n" + version_export, "")
    pc_check = re.compile(r"(const isPcBrotliInvalid = isPc && !compareVersion\(SDKVersion, )(?:true|false)( \? '2\.29\.2' : '2\.32\.3'\);)")
    gate = re.compile(r"(const isBrotliInvalid = )(?:true|false)( && \(isPcBrotliInvalid \|\| isMobileBrotliInvalid\);)")
    plain_import = "import checkVersion from './check-version';"
    br_import = f"import checkVersion, {{ {capability} }} from './check-version';"
    js = js.replace(br_import, plain_import)
    code = re.search(r"\bCODE_FILE_MD5: '([a-f0-9]{16})'", js)
    wasm = directory / "wasmcode" / (code[1] + ".webgl.wasm.code.unityweb.wasm.br") if code else None
    declared = any(p.get("name") == "data-package" and p.get("root", "").rstrip("/") == "data-package"
                   for p in descriptor.get("subpackages", []))
    output = package / (digest + ".webgl.data.unityweb.bin.br")
    enabled = (compressed is not None and declared and (package / "game.js").is_file()
               and wasm is not None and wasm.is_file() and wasm.stat().st_size + len(compressed) <= 29 * 1024**2
               and plain_import in js and pc_check.search(version_js) and gate.search(version_js)
               and "const isMobileBrotliInvalid = isMobile && !compareVersion(SDKVersion, '2.21.1');" in version_js)
    if enabled:
        if output.is_symlink():
            raise ValueError("Unexpected symlink for packaged bootstrap")
        output.write_bytes(compressed)
        js = js.replace(plain_import, br_import, 1)
    for field in ("loadDataPackageFromSubpackage", "compressDataPackage"):
        pattern = rf"(?m)^(\s*{field}:\s*)(?:true|false|{capability})(,)"
        js, matches = re.subn(pattern, r"\g<1>" + (capability if enabled else "false") + r"\2", js)
        if matches != 1:
            raise ValueError(f"Missing SDK managerConfig.{field}")
    version_js = pc_check.sub(r"\g<1>" + ("true" if enabled else "false") + r"\2", version_js)
    version_js = gate.sub(r"\g<1>false\2" + ("\n" + version_export if enabled else ""), version_js)
    version_path.write_text(version_js, encoding="utf8")

    preload = [p for p in descriptor.get("parallelPreloadSubpackages", []) if p.get("name") != "data-package"]
    if enabled:
        preload.append({"name": "data-package"})
    if preload != descriptor.get("parallelPreloadSubpackages", []):
        descriptor["parallelPreloadSubpackages"] = preload
        descriptor_path.write_text(json.dumps(descriptor, indent=2, ensure_ascii=False) + "\n", encoding="utf8")

    # Only the SDK's generated resource filenames directly inside this subpackage
    # belong to the exporter. Preserve all CDN files, scripts and unrelated assets.
    for previous in package.glob("*.webgl.data.unityweb.bin.*"):
        if (re.fullmatch(r"[a-f0-9]{16}\.webgl\.data\.unityweb\.bin\.(?:txt|br)", previous.name)
                and previous.is_file() and not previous.is_symlink() and (not enabled or previous != output)):
            previous.unlink()
    print(f"Bootstrap in {directory.name}: " + (f"{len(compressed)} bytes in data-package" if enabled else "CDN"))
    return js


export = Path(sys.argv[1]).resolve()
framework = (export / "minigame/webgl.wasm.framework.unityweb.js").read_text(encoding="utf8")
refresh = re.search(r"function\s+updateMemoryViews\s*\(\s*\)\s*\{([^}]+)", framework)
for heap in ("HEAPU8", "HEAPF32"):
    export_name = rf"""Module\s*(?:\[\s*['"]{heap}['"]\s*\]|\.{heap})\s*="""
    if refresh is None or not re.search(export_name, refresh[1]):
        raise ValueError(f"WeChat battle audio needs Module.{heap} refreshed when Wasm memory grows")
data = (export / "webgl/Build/webgl.data").read_bytes()
magic = b"UnityWebData1.0\0"
if not data.startswith(magic):
    raise ValueError("Unknown Unity data container")
header_end, = struct.unpack_from("<I", data, len(magic))
pos = len(magic) + 4
entries = []
while pos < header_end:
    offset, length, name_len = struct.unpack_from("<III", data, pos)
    name = data[pos + 12:pos + 12 + name_len]
    entries.append((name, memoryview(data)[offset:offset+length]))
    pos += 12 + name_len

archive, = [content for name, content in entries if name == b"data.unity3d"]
chunk_size = 2 * 1024 * 1024
folder = "unity-archive-" + hashlib.sha256(archive).hexdigest()[:16]
directory = export / "webgl" / folder
directory.mkdir(exist_ok=True)
for index, offset in enumerate(range(0, len(archive), chunk_size)):
    (directory / str(index)).write_bytes(archive[offset:offset + chunk_size])

small = [(name, content) for name, content in entries if name != b"data.unity3d"]
offset = len(magic) + 4 + sum(12+len(name) for name, _ in small)
header = bytearray(magic + struct.pack("<I", offset))
for name, content in small:
    header.extend(struct.pack("<III", offset, len(content), len(name)) + name)
    offset += len(content)
bootstrap = header + b"".join(content for _, content in small)
digest = hashlib.md5(bootstrap).hexdigest()[:16]
(export / "webgl" / (digest + ".webgl.data.unityweb.bin.txt")).write_bytes(bootstrap)
compressed = brotli_bootstrap(bootstrap)
template = Path(__file__).with_name("load-wechat-archive.js").read_text(encoding="utf8")
for directory in [export / "minigame", *map(Path, sys.argv[2:])]:
    js = (directory / "game.js").read_text(encoding="utf8")
    js = re.sub(r"(DATA_FILE_MD5: ')[^']+", r"\g<1>" + digest, js)
    js = re.sub(r"(DATA_FILE_SIZE: ')\d+", r"\g<1>" + str(len(bootstrap)), js)
    js = package_bootstrap(directory, js, digest, compressed)
    line = "import './webgl.wasm.framework.unityweb';"
    if line not in js:
        raise ValueError("Unity framework import missing")
    if "import './load-wechat-archive';" not in js:
        js = js.replace(line, line + "\nimport './load-wechat-archive';")
    config_line = "GameGlobal.managerConfig = managerConfig;"
    preload_line = "unityNamespace.UnityModule.configureArchivePreload(managerConfig);"
    if config_line not in js:
        raise ValueError("Unity manager configuration missing")
    if preload_line not in js:
        js = js.replace(config_line, preload_line + "\n" + config_line, 1)
    # Cache APIs may become available after startGame returns, during SDK launch progress.
    for anchor, indent in [("GameGlobal.manager = gameManager;", "        "),
                           ("gameManager.onLaunchProgress((e) => {", "            ")]:
        with_warmup = anchor + "\n" + indent + "unityNamespace.UnityModule.warmArchive(managerConfig);"
        if anchor in js and with_warmup not in js:
            js = js.replace(anchor, with_warmup, 1)
    descriptor = json.loads((directory / "game.json").read_text(encoding="utf-8-sig"))
    plugin_version = descriptor.get("plugins", {}).get("UnityPlugin", {}).get("version")
    # UnityPlugin 1.3.14 releases this dependency after unpacking its bootstrap.
    # The Unity 6 glue omits it. Leave frameworks that already own the token
    # (including those which store the name in a variable) and other plugins alone.
    needs_sdk_dependency = plugin_version == "1.3.14" and "wasm-preloadAssets" not in framework
    settings = dict(folder=folder, length=len(archive), chunkSize=chunk_size,
                    addSdkPreloadDependency=needs_sdk_dependency)
    (directory / "load-wechat-archive.js").write_text(template.replace("__SETTINGS__", json.dumps(settings)), encoding="utf8")
    (directory / "game.js").write_text(js, encoding="utf8")
print("Bootstrap bytes:", len(bootstrap), "archive bytes:", len(archive))
