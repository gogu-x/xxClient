"""Extract walk/run poses from the Mixamo Xbot in the three.js examples.

Usage: python tools/export_locomotion.py Xbot.glb
Then use Tools/Battle/Bake Locomotion in Unity. Only the animation curves ship.
Source: https://github.com/mrdoob/three.js/blob/dev/examples/models/gltf/Xbot.glb
"""
import json
from pathlib import Path
import struct
import sys
import tempfile


def multiply(q, r):
    x, y, z, w = q
    a, b, c, d = r
    return (w*a+x*d+y*c-z*b, w*b-x*c+y*d+z*a, w*c+x*b-y*a+z*d, w*d-x*a-y*b-z*c)


def inverse(q):
    return (-q[0], -q[1], -q[2], q[3])


def extract(path):
    buf = path.read_bytes()
    length = struct.unpack_from("<I", buf, 12)[0]
    doc = json.loads(buf[20:20+length])
    binary = memoryview(buf)[28+length:]
    nodes = doc["nodes"]
    parents = {child: i for i, n in enumerate(nodes) for child in n.get("children", [])}
    joints = [i for i, n in enumerate(nodes) if n["name"].startswith("mixamorig:")]
    hips = next(i for i in joints if nodes[i]["name"] == "mixamorig:Hips")

    def values(index):
        acc = doc["accessors"][index]
        view = doc["bufferViews"][acc["bufferView"]]
        size = {"SCALAR": 1, "VEC3": 3, "VEC4": 4}[acc["type"]]
        assert acc["componentType"] == 5126
        start = view.get("byteOffset", 0) + acc.get("byteOffset", 0)
        stride = view.get("byteStride", size * 4)
        return [struct.unpack_from("<" + "f"*size, binary, start+k*stride) for k in range(acc["count"])]

    def poses(local):
        world = {}
        def rotation(i):
            if i not in world:
                q = local.get(i, nodes[i].get("rotation", (0, 0, 0, 1)))
                world[i] = multiply(rotation(parents[i]), q) if i in parents else q
            return world[i]
        return [rotation(i) for i in joints]

    rest = poses({})
    for motion in doc["animations"]:
        if motion["name"] not in ("walk", "run"):
            continue
        tracks = {}
        times = None
        for channel in motion["channels"]:
            sampler = motion["samplers"][channel["sampler"]]
            keys = values(sampler["input"])
            assert times is None or times == keys
            times = keys
            dst = channel["target"]
            tracks[dst["node"], dst["path"]] = values(sampler["output"])
        result = {"bones": [nodes[i]["name"] for i in joints], "frames": []}
        base = nodes[hips]["translation"]
        hip_keys = tracks[hips, "translation"]
        for k, (time,) in enumerate(times):
            animated = poses({i: track[k] for (i, prop), track in tracks.items() if prop == "rotation"})
            delta = [multiply(q, inverse(r)) for q, r in zip(animated, rest)]
            # Convert glTF to Unity handedness and remove linear root travel for in-place playback.
            t = time / times[-1][0]
            x, y, z = [(v - base[d] - (hip_keys[-1][d]-hip_keys[0][d])*t) / base[1]
                       for d, v in enumerate(hip_keys[k])]
            result["frames"].append({"time": time, "hips": dict(x=-x, y=y, z=z),
                "rotations": [dict(x=x, y=-y, z=-z, w=w) for x, y, z, w in delta]})
        out = Path(tempfile.gettempdir()) / ("g1-locomotion-" + motion["name"] + ".json")
        out.write_text(json.dumps(result, separators=(",", ":")), encoding="utf-8")
        print(motion["name"], len(times), times[-1], out)


if __name__ == "__main__":
    extract(Path(sys.argv[1]))
