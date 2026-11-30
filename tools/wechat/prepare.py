"""Create a WeChat Unity project from the current game sources and the pinned SDK."""
import argparse
import io
import json
import shutil
import subprocess
import tempfile
import zipfile
from pathlib import Path


SOURCE = Path(__file__).resolve().parent
CLIENT = SOURCE.parents[1]
SDK_URL = "https://github.com/wechat-miniprogram/minigame-tuanjie-transform-sdk.git"
SDK_REV = "915d4bf4f60ef0cd1c29316a8d67257185d609a7"
SDK_NAME = "com.qq.weixin.minigame"


def prepare_sdk(local_sdk, destination):
    with tempfile.TemporaryDirectory() as scratch:
        temp = Path(scratch)
        if local_sdk is None:
            local_sdk = temp / "upstream"
            subprocess.run(["git", "clone", "--no-checkout", SDK_URL, str(local_sdk)], check=True)
        blob = subprocess.check_output(["git", "-C", str(local_sdk), "archive",
                                        "--format=zip", SDK_REV])
        patched = temp / "package"
        with zipfile.ZipFile(io.BytesIO(blob)) as archive:
            archive.extractall(patched)
        patch = (SOURCE / "unity6-wechat.patch").read_text(encoding="utf-8")
        subprocess.run(["git", "apply", "--whitespace=nowarn", "-"],
                       input=patch.encode("utf-8"), cwd=patched, check=True)
        shutil.copytree(patched, destination)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path, help="New Unity project alongside g1Client and glconf")
    parser.add_argument("--sdk", type=Path, help="Local Git checkout of the official SDK for offline setup")
    args = parser.parse_args()
    destination = args.destination.resolve()
    if destination.parent != CLIENT.parent or destination.exists():
        parser.error("Choose a new directory alongside g1Client so the game can find its sibling config tables.")

    # Publish the project only after all source files and the patched package are ready.
    with tempfile.TemporaryDirectory(dir=destination.parent, prefix=".wechat-prepare-") as scratch:
        project = Path(scratch) / "project"
        for folder in ("Assets", "Packages", "ProjectSettings"):
            shutil.copytree(CLIENT / folder, project / folder,
                            ignore=shutil.ignore_patterns("_Recovery", "_Recovery.meta"))
        sdk = project / "Packages" / SDK_NAME
        prepare_sdk(args.sdk.resolve() if args.sdk else None, sdk)
        # PROJECT: resolves under Assets, and its imported asset GUIDs must differ from the package.
        template = "WebGLTemplates/WXTemplate2022"
        shutil.copytree(sdk / template, project / "Assets" / template,
                        ignore=shutil.ignore_patterns("*.meta"))
        shutil.copytree(SOURCE / "project", project, dirs_exist_ok=True)
        manifest = project / "Packages/manifest.json"
        settings = json.loads(manifest.read_text(encoding="utf-8"))
        # Match the shipping WeChat project's dependency set. The desktop AI tools
        # pull inference shaders into Resources, even when no scene uses them.
        for package in ("com.unity.ai.assistant", "com.unity.ai.inference", "com.unity.multiplayer.center"):
            settings["dependencies"].pop(package, None)
        settings["dependencies"][SDK_NAME] = "file:" + SDK_NAME
        manifest.write_text(json.dumps(settings, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        project.rename(destination)
    print(destination)


if __name__ == "__main__":
    main()
