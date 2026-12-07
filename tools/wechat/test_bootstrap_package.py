import hashlib
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import tempfile
import unittest


SPLITTER = Path(__file__).resolve().parent / "project/tools/split_wechat_data.py"
CODE = "0123456789abcdef"
VERSION_JS = """const isPcBrotliInvalid = isPc && !compareVersion(SDKVersion, false ? '2.29.2' : '2.32.3');
const isMobileBrotliInvalid = isMobile && !compareVersion(SDKVersion, '2.21.1');
const isBrotliInvalid = false && (isPcBrotliInvalid || isMobileBrotliInvalid);
"""


class BootstrapPackageTest(unittest.TestCase):
    def setUp(self):
        scratch = tempfile.TemporaryDirectory(prefix="wechat-bootstrap-test-")
        self.addCleanup(scratch.cleanup)
        self.export = Path(scratch.name)
        self.mini = self.export / "minigame"
        self.package = self.mini / "data-package"
        self.package.mkdir(parents=True)
        (self.package / "game.js").touch()
        (self.package / "custom.txt").write_text("keep")
        (self.mini / "wasmcode").mkdir()
        self.wasm = self.mini / "wasmcode" / (CODE + ".webgl.wasm.code.unityweb.wasm.br")
        self.wasm.write_bytes(b"wasm")
        self.web = self.export / "webgl"
        (self.web / "Build").mkdir(parents=True)
        (self.mini / "game.json").write_text(json.dumps({
            "plugins": {"UnityPlugin": {"version": "1.3.14"}},
            "subpackages": [{"name": "data-package", "root": "data-package/"}],
            "parallelPreloadSubpackages": [{"name": "wasmcode"}],
        }))
        (self.mini / "check-version.js").write_text(VERSION_JS)
        (self.mini / "game.js").write_text(f"""import './webgl.wasm.framework.unityweb';
import checkVersion from './check-version';
const managerConfig = {{
    DATA_FILE_MD5: 'initial',
    DATA_FILE_SIZE: '0',
    CODE_FILE_MD5: '{CODE}',
    loadDataPackageFromSubpackage: false,
    compressDataPackage: false,
}};
GameGlobal.managerConfig = managerConfig;
gameManager.onLaunchProgress((e) => {{
}});
GameGlobal.manager = gameManager;
""")
        (self.mini / "webgl.wasm.framework.unityweb.js").write_text(
            "function updateMemoryViews(){Module.HEAPU8=1;Module.HEAPF32=1;}")

    def export_data(self, metadata, node=None):
        entries = [(b"data.unity3d", b"assets"), (b"boot.config", metadata)]
        magic = b"UnityWebData1.0\0"
        offset = len(magic) + 4 + sum(12 + len(name) for name, _ in entries)
        header = bytearray(magic + struct.pack("<I", offset))
        for name, content in entries:
            header.extend(struct.pack("<III", offset, len(content), len(name)) + name)
            offset += len(content)
        (self.web / "Build/webgl.data").write_bytes(header + b"".join(content for _, content in entries))
        env = dict(os.environ)
        if node:
            env["XIUXIAN_WECHAT_NODE"] = node
        subprocess.run([sys.executable, str(SPLITTER), str(self.export)], env=env, check=True, capture_output=True)
        self.js = (self.mini / "game.js").read_text(encoding="utf8")
        self.version = (self.mini / "check-version.js").read_text(encoding="utf8")
        self.preloads = json.loads((self.mini / "game.json").read_text())["parallelPreloadSubpackages"]
        loader = (self.mini / "load-wechat-archive.js").read_text(encoding="utf8")
        self.manifest = json.loads(re.search(r"const archive = (\{[^}]+\});", loader)[1])
        digest = re.search(r"DATA_FILE_MD5: '([a-f0-9]+)'", self.js)[1]
        self.stem = digest + ".webgl.data.unityweb.bin"
        self.raw = (self.web / (self.stem + ".txt")).read_bytes()
        self.assertEqual(hashlib.md5(self.raw).hexdigest()[:16], digest)
        self.assertIn(f"DATA_FILE_SIZE: '{len(self.raw)}'", self.js)

    def test_embedded_bootstrap_and_repeat_exports(self):
        self.export_data(b"first")
        original = self.package / (self.stem + ".br")
        self.assertTrue(original.is_file())
        self.export_data(b"second")
        self.assertFalse(original.exists())
        self.export_data(b"second")
        self.assertEqual(self.js.count("unityNamespace.UnityModule.warmArchive(managerConfig);"), 2)
        self.assertEqual(self.preloads, [{"name": "wasmcode"}, {"name": "data-package"}])
        self.assertIn("compressDataPackage: supportsBootstrapBrotli", self.js)
        self.assertIn("loadDataPackageFromSubpackage: supportsBootstrapBrotli", self.js)
        self.assertEqual(self.version.count("export const supportsBootstrapBrotli"), 1)
        self.assertIn("true ? '2.29.2'", self.version)
        self.assertIn("const isBrotliInvalid = false", self.version)
        self.assertEqual((self.package / "custom.txt").read_text(), "keep")
        node = os.environ.get("XIUXIAN_WECHAT_NODE") or "node"
        unpack = "process.stdout.write(require('node:zlib').brotliDecompressSync(require('node:fs').readFileSync(0)))"
        compressed = (self.package / (self.stem + ".br")).read_bytes()
        self.assertEqual(subprocess.check_output([node, "-e", unpack], input=compressed), self.raw)

    def test_cdn_when_code_is_too_large_or_encoder_missing(self):
        self.export_data(b"sample")
        with self.wasm.open("wb") as stream:
            stream.truncate(29 * 1024**2)
        self.export_data(b"sample")
        self.assertEqual(list(self.package.glob("*.br")), [])
        self.assertEqual(self.preloads, [{"name": "wasmcode"}])
        self.assertIn("loadDataPackageFromSubpackage: false", self.js)
        self.assertIn("compressDataPackage: false", self.js)
        self.assertEqual(self.version, VERSION_JS)
        self.wasm.write_bytes(b"wasm")
        self.export_data(b"sample", node=str(self.export / "missing-node"))
        self.assertEqual(list(self.package.glob("*.br")), [])
        self.assertTrue(self.raw.endswith(b"sample"))

    def test_only_affected_frameworks_receive_the_plugin_dependency(self):
        self.export_data(b"sample")
        self.assertTrue(self.manifest["addSdkPreloadDependency"])
        framework = self.mini / "webgl.wasm.framework.unityweb.js"
        original = framework.read_text()
        framework.write_text(original + "const dep='wasm-preloadAssets'; Module.addRunDependency(dep);")
        for _ in range(2):
            self.export_data(b"sample")
            self.assertFalse(self.manifest["addSdkPreloadDependency"])
        framework.write_text(original)
        descriptor_path = self.mini / "game.json"
        descriptor = json.loads(descriptor_path.read_text())
        descriptor["plugins"]["UnityPlugin"]["version"] = "2.0.0"
        descriptor_path.write_text(json.dumps(descriptor))
        self.export_data(b"sample")
        self.assertFalse(self.manifest["addSdkPreloadDependency"])

    def test_older_devices_can_continue_using_uncompressed_cdn_data(self):
        self.export_data(b"sample")
        capabilities = self.version.replace("export const", "const")
        check = """
const evaluate = new Function('isPc', 'isMobile', 'SDKVersion', 'compareVersion', process.argv[1] +
    '\\nreturn [supportsBootstrapBrotli, isBrotliInvalid];');
function compare(a, b) { return a.localeCompare(b, 'en', {numeric:true}) >= 0; }
for (const [pc, mobile, sdk, packaged] of [[true,false,'2.29.1',false], [true,false,'2.29.2',true],
    [false,true,'2.21.0',false], [false,true,'2.21.1',true], [false,false,'2.17.0',true]]) {
    require('node:assert/strict').deepEqual(evaluate(pc, mobile, sdk, compare), [packaged, false]);
}
"""
        node = os.environ.get("XIUXIAN_WECHAT_NODE") or "node"
        subprocess.run([node, "-e", check, capabilities], check=True)


if __name__ == "__main__":
    unittest.main()
