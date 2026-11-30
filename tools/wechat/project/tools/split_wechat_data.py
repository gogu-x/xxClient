"""Move the large Unity asset archive out of the simulator's single binary request."""
import hashlib
import json
import re
import struct
import sys
from pathlib import Path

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
template = Path(__file__).with_name("load-wechat-archive.js").read_text(encoding="utf8")
for directory in [export / "minigame", *map(Path, sys.argv[2:])]:
    js = (directory / "game.js").read_text(encoding="utf8")
    js = re.sub(r"(DATA_FILE_MD5: ')[^']+", r"\g<1>" + digest, js)
    js = re.sub(r"(DATA_FILE_SIZE: ')\d+", r"\g<1>" + str(len(bootstrap)), js)
    line = "import './webgl.wasm.framework.unityweb';"
    if line not in js:
        raise ValueError("Unity framework import missing")
    if "import './load-wechat-archive';" not in js:
        js = js.replace(line, line + "\nimport './load-wechat-archive';")
    settings = dict(folder=folder, length=len(archive), chunkSize=chunk_size)
    (directory / "load-wechat-archive.js").write_text(template.replace("__SETTINGS__", json.dumps(settings)), encoding="utf8")
    (directory / "game.js").write_text(js, encoding="utf8")
print("Bootstrap bytes:", len(bootstrap), "archive bytes:", len(archive))
