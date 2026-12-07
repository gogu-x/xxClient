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
MANAGED_DIRS = ("Assets", "Packages", "ProjectSettings", "tools")
WECHAT_SETTINGS = ("Assets/Resources/GateConfig.asset",
                   "Assets/WX-WASM-SDK-V2/Editor/MiniGameConfig.asset")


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


def publish_update(project, destination):
    if (destination / "Temp/UnityLockfile").exists():
        raise RuntimeError("Close the WeChat Unity project before updating it.")
    if not destination.exists():
        project.rename(destination)
        return
    if not (destination / "Packages" / SDK_NAME / "package.json").is_file():
        raise RuntimeError(f"Expected an existing WeChat Unity project at {destination}")

    for setting in WECHAT_SETTINGS:
        if (destination / setting).is_file():
            shutil.copy2(destination / setting, project / setting)

    # Keep the previous directories outside the staging area until all swaps succeed.
    backup = Path(tempfile.mkdtemp(dir=destination.parent, prefix=".wechat-rollback-"))
    installed = []
    moved = []
    try:
        for name in MANAGED_DIRS:
            if (destination / name).exists():
                (destination / name).rename(backup / name)
                moved.append(name)
            (project / name).rename(destination / name)
            installed.append(name)
    except BaseException:
        for name in reversed(installed):
            (destination / name).rename(project / name)
        for name in reversed(moved):
            (backup / name).rename(destination / name)
        backup.rmdir()
        raise
    shutil.rmtree(backup)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path, help="Path for the new Unity project")
    parser.add_argument("--sdk", type=Path, help="Local Git checkout of the official SDK for offline setup")
    parser.add_argument("--update", action="store_true", help="Refresh the client's wx-unity-secure3 project")
    args = parser.parse_args()
    destination = args.destination.resolve()
    if args.update:
        if destination != CLIENT / "wx-unity-secure3":
            parser.error("--update requires the wx-unity-secure3 directory directly under the client.")
        if (destination / "Temp/UnityLockfile").exists():
            parser.error("Close the WeChat Unity project before updating it.")
    elif destination.exists() or destination.is_relative_to(CLIENT) or not destination.parent.is_dir():
        parser.error("Choose a new project outside the source tree in an existing directory.")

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
        shutil.copy2(SOURCE / "upload_cos.py", project / "tools/upload_cos.py")
        manifest = project / "Packages/manifest.json"
        settings = json.loads(manifest.read_text(encoding="utf-8"))
        # Match the shipping WeChat project's dependency set. The desktop AI tools
        # pull inference shaders into Resources, even when no scene uses them.
        for package in ("com.unity.ai.assistant", "com.unity.ai.inference", "com.unity.multiplayer.center"):
            settings["dependencies"].pop(package, None)
        settings["dependencies"][SDK_NAME] = "file:" + SDK_NAME
        manifest.write_text(json.dumps(settings, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        if args.update:
            # Serialize the short publish step across independent menu / CLI invocations.
            lock = destination.parent / ".wx-unity-secure3-publish.lock"
            lock.mkdir()
            try:
                publish_update(project, destination)
            finally:
                lock.rmdir()
        else:
            project.rename(destination)
    print(destination)


if __name__ == "__main__":
    main()
