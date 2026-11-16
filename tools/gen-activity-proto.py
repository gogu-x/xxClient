"""Generate only the current actv protocol in a separate C# namespace.

The legacy UI still uses the older global activity messages. Keep both sets
separate until the legacy preview is migrated. Requires protoc on PATH.
"""
import importlib.util
import subprocess
import tempfile
from pathlib import Path

client = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('client_proto', client / 'tools' / 'gen-proto-csharp.py')
generator = importlib.util.module_from_spec(spec)
spec.loader.exec_module(generator)
with tempfile.TemporaryDirectory(prefix='activity-proto-', dir=client.parent) as temporary:
    stage = Path(temporary)
    files = generator.make_flat_proto_copy(client.parent / 'protocol' / 'cspb', stage)
    selected = [p for p in files if p.name.startswith('cspb_actv_') or p.name == 'cspb_common_error.proto']
    for path in selected:
        text = path.read_text(encoding='utf-8')
        text = text.replace('syntax = "proto3";', 'syntax = "proto3";\noption csharp_namespace = "XiuXian.Actv";', 1)
        path.write_text(text, encoding='utf-8')
    subprocess.run(['protoc', '--proto_path=' + str(stage), '--csharp_out=' + str(client / 'Assets/Scripts/Proto/Generated'), *map(str, selected)], check=True)
