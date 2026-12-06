import tempfile
import unittest
from pathlib import Path

from prepare import MANAGED_DIRS, SDK_NAME, WECHAT_SETTINGS, publish_update


class PublishUpdateTest(unittest.TestCase):
    def setUp(self):
        scratch = tempfile.TemporaryDirectory()
        self.addCleanup(scratch.cleanup)
        self.old = Path(scratch.name) / "wx-unity-secure3"
        self.new = Path(scratch.name) / "stage"
        for project in (self.old, self.new):
            for name in MANAGED_DIRS:
                (project / name).mkdir(parents=True)
                (project / name / project.name).touch()
            for setting in WECHAT_SETTINGS:
                path = project / setting
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text(project.name)
            sdk = project / "Packages" / SDK_NAME
            sdk.mkdir()
            (sdk / "package.json").touch()

    def test_refreshes_managed_files_and_keeps_settings_and_cache(self):
        (self.old / "Library").mkdir()
        publish_update(self.new, self.old)
        for name in MANAGED_DIRS:
            self.assertTrue((self.old / name / "stage").is_file())
            self.assertFalse((self.old / name / self.old.name).exists())
        for setting in WECHAT_SETTINGS:
            self.assertEqual((self.old / setting).read_text(), self.old.name)
        self.assertTrue((self.old / "Library").is_dir())

    def test_failed_swap_restores_original_directories(self):
        (self.new / "tools").rename(self.new / "missing-tools")
        with self.assertRaises(FileNotFoundError):
            publish_update(self.new, self.old)
        for name in MANAGED_DIRS:
            self.assertTrue((self.old / name / self.old.name).is_file())
            self.assertFalse((self.old / name / "stage").exists())

    def test_open_project_is_untouched(self):
        (self.old / "Temp").mkdir()
        (self.old / "Temp/UnityLockfile").touch()
        with self.assertRaisesRegex(RuntimeError, "Close"):
            publish_update(self.new, self.old)
        self.assertTrue((self.old / "Assets" / self.old.name).is_file())


if __name__ == "__main__":
    unittest.main()
