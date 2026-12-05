"""客户端导表的格式与发布回归测试。"""
import csv
import struct
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

import export_client_config as exporter


class ClientConfigExportTest(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.source = self.root / "tsv"
        self.output = self.root / "package"
        self.source.mkdir()

    def write_table(self, rows, domains=("cs", "c", "s")):
        with (self.source / "Example.tsv").open("w", encoding="utf-8-sig", newline="") as f:
            writer = csv.writer(f, delimiter="\t")
            writer.writerows([[], domains, ["int", "string", "int"], ["ID", "Name", "Secret"],
                              [], [], [], [], [], *rows])

    def run_tool(self, *args, success=True):
        result = subprocess.run([sys.executable, exporter.__file__, "--source", self.source,
                                 "--output", self.output, *args], capture_output=True, text=True)
        self.assertEqual(result.returncode == 0, success, result.stderr)
        return result.stderr

    def test_publish_and_withdraw(self):
        self.write_table([[0, '玉"髓\t\n', "服务端专用"]])
        self.run_tool()
        asset = self.output / exporter.RESOURCES / "Example.bytes"
        code = self.output / exporter.CODE
        self.assertNotIn("Secret", code.read_text())
        data = asset.read_bytes()
        self.assertEqual(data[:4], b"XCF1")
        count, key, length = struct.unpack_from("<iii", data, 12)
        self.assertEqual((count, key, length), (1, 0, len(data[24:])))
        self.assertEqual(data[24:].decode(), '玉"髓\t\n')
        self.run_tool("--check")
        self.write_table([[0, "新", "s"]])
        self.run_tool("--check", success=False)
        self.assertEqual(asset.read_bytes(), data)
        self.write_table([[0, "一", "s"], [0, "二", "s"]])
        self.assertIn("主键重复", self.run_tool(success=False))
        self.assertEqual(asset.read_bytes(), data)
        self.write_table([], ("s", "s", "s"))
        self.run_tool()
        self.assertFalse(asset.exists())
        self.assertNotIn("ExampleRow", code.read_text())
        self.run_tool("--check")

    def test_battle_effect_references(self):
        statuses = [{"CfgID": 2, "Kind": 1}]
        skill = {"CfgID": 1, "TargetRule": 1, "Cooldown": 0, "Effects": [{"typ": "battle_status", "id": 2}]}
        exporter.validate_battle(statuses, [skill])
        for change in [{"Effects": [{"typ": "battle_status", "id": 3}]}, {"Cooldown": -1},
                       {"Effects": []}, {"Effects": [{"typ": "unknown"}]}]:
            with self.subTest(change=change), self.assertRaises(ValueError):
                exporter.validate_battle(statuses, [dict(skill, **change)])

    def test_reject_invalid_cells(self):
        for kind, cell in [("int", "2147483648"), ("bool", "yes"), ("int[]", '["1"]'),
                           ("TypIDVal[]", '[{"unknown":4}]'), ("string[]", "{}")]:
            with self.subTest(kind=kind), self.assertRaises((ValueError, struct.error)):
                exporter.encode_value(kind, exporter.parse_cell(cell, kind))


if __name__ == "__main__":
    unittest.main()
