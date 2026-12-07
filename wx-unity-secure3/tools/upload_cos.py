"""上传微信小游戏导出的启动资源和按需资源包。"""
import argparse
import hashlib
import json
import os
import re
import sys
from pathlib import Path


BUCKET = "game-1300190605"
REGION = "ap-chengdu"
PREFIX = "game/webgl"
DEFAULT_CACHE_SECONDS = 365 * 24 * 60 * 60


def field(text, pattern, name):
    match = re.search(pattern, text, re.MULTILINE)
    if not match:
        raise ValueError(f"导出配置缺少有效的 {name}")
    return match[1]


def plan(export, resources):
    game = (export / "minigame/game.js").read_text(encoding="utf-8-sig")
    loader = (export / "minigame/load-wechat-archive.js").read_text(encoding="utf-8-sig")
    archive = json.loads(field(loader, r"^const archive = (\{[^\n]+\});", "archive"))
    folder = archive["folder"]
    length, chunk_size = archive["length"], archive["chunkSize"]
    if not re.fullmatch(r"unity-archive-[0-9a-f]{16}", folder) or min(length, chunk_size) <= 0:
        raise ValueError("启动分片配置无效")
    digest = field(game, r"\bDATA_FILE_MD5:\s*'([0-9a-f]{16})'", "DATA_FILE_MD5")
    bootstrap = resources / (digest + ".webgl.data.unityweb.bin.txt")
    if hashlib.md5(bootstrap.read_bytes()).hexdigest()[:16] != digest:
        raise ValueError(f"启动文件内容与版本不符：{bootstrap}")

    paths = [bootstrap]
    archive_hash = hashlib.sha256()
    for index, offset in enumerate(range(0, length, chunk_size)):
        chunk = resources / folder / str(index)
        data = chunk.read_bytes()
        if len(data) != min(chunk_size, length - offset):
            raise ValueError(f"启动分片大小错误：{chunk}")
        archive_hash.update(data)
        paths.append(chunk)
    if folder != "unity-archive-" + archive_hash.hexdigest()[:16]:
        raise ValueError(f"启动分片内容与版本不符：{folder}")

    gameplay = resources / "StreamingAssets/gameplay"
    bundles = sorted(gameplay.glob("*.bundle"))
    if not bundles:
        raise ValueError(f"缺少按需资源包：{gameplay}")
    for bundle in bundles:
        if not re.fullmatch(r"[0-9a-f]{32}-.+\.bundle", bundle.name):
            raise ValueError(f"按需资源包缺少版本哈希：{bundle}")
        with bundle.open("rb") as stream:
            if stream.read(8) != b"UnityFS\0":
                raise ValueError(f"不是 Unity 资源包：{bundle}")
    return paths + bundles


def upload(client, resources, paths, cache_seconds=DEFAULT_CACHE_SECONDS):
    cache_control = f"public, max-age={cache_seconds}, immutable" if cache_seconds else "no-cache"
    for index, path in enumerate(paths, 1):
        key = PREFIX + "/" + path.relative_to(resources).as_posix()
        print(f"[{index}/{len(paths)}] {key}", flush=True)
        with path.open("rb") as stream:
            client.put_object(Bucket=BUCKET, Key=key, Body=stream, EnableMD5=True,
                              ContentType="application/octet-stream", CacheControl=cache_control)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("export", type=Path, help="包含 minigame/ 和 webgl/ 的微信导出目录")
    parser.add_argument("--resources", type=Path, help="交付包资源目录，例如 cos-upload/webgl")
    parser.add_argument("--cache-seconds", type=int, default=DEFAULT_CACHE_SECONDS,
                        help="资源缓存秒数，默认一年，0 表示每次重新验证")
    parser.add_argument("--dry-run", action="store_true", help="校验并列出待上传文件")
    args = parser.parse_args()
    if args.cache_seconds < 0:
        parser.error("--cache-seconds 必须大于或等于 0")
    resources = args.resources or args.export / "webgl"
    paths = plan(args.export, resources)
    size = sum(path.stat().st_size for path in paths)
    print(f"目标 cos://{BUCKET}/{PREFIX}/，共 {len(paths)} 个文件，{size / 1024**2:.2f} MiB")
    if args.dry_run:
        for path in paths:
            print(path.relative_to(resources).as_posix())
        return

    try:
        from qcloud_cos import CosConfig, CosS3Client
    except ImportError:
        raise SystemExit("请先安装腾讯云 SDK：python -m pip install cos-python-sdk-v5")
    if not os.getenv("COS_SECRET_ID") or not os.getenv("COS_SECRET_KEY"):
        raise SystemExit("请设置环境变量 COS_SECRET_ID 和 COS_SECRET_KEY；临时凭证还需 COS_SESSION_TOKEN")
    config = CosConfig(Region=REGION, SecretId=os.environ["COS_SECRET_ID"],
                       SecretKey=os.environ["COS_SECRET_KEY"], Token=os.getenv("COS_SESSION_TOKEN"))
    upload(CosS3Client(config), resources, paths, args.cache_seconds)
    print("COS 资源上传完成，可以上传配套的微信小游戏代码包。")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, OSError) as error:
        sys.exit(f"上传失败：{error}")
