#!/usr/bin/env python3
"""Red-team checks for MOTE-01 V1.2 modular GLB + Combinations.csv."""
import csv, json, struct, sys
from pathlib import Path

glb_path = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("Art/MOTE-01/v12/Modular/MOTE-01_v1.2_Modular.glb")
csv_path = Path(sys.argv[2]) if len(sys.argv) > 2 else Path("Art/MOTE-01/v12/Modular/Combinations.csv")
raw = glb_path.read_bytes()
assert raw[:4] == b"glTF"
version, total = struct.unpack_from("<II", raw, 4)
assert version == 2 and total == len(raw)
json_length, chunk_type = struct.unpack_from("<I4s", raw, 12)
assert chunk_type == b"JSON"
doc = json.loads(raw[20:20 + json_length])
nodes = doc["nodes"]
by_name = {node["name"]: node for node in nodes}
assert len(nodes) == 46
assert len(doc["meshes"]) == 36
assert len(doc["materials"]) == 8
assert nodes[0]["name"] == "MOTE01_ROOT"
assert by_name["FRONT_SENSOR"]["translation"][2] > .5

parents = {}
for i, node in enumerate(nodes):
    for child in node.get("children", []):
        parents[child] = i

def world_position(name):
    index = next(i for i, node in enumerate(nodes) if node["name"] == name)
    chain = []
    while True:
        chain.append(index)
        if index not in parents:
            break
        index = parents[index]
    result = [0.0, 0.0, 0.0]
    for index in reversed(chain):
        translation = nodes[index].get("translation", [0, 0, 0])
        for axis in range(3):
            result[axis] += float(translation[axis])
    return result

assert world_position("CORE_SOCKET_MAST")[2] < -.3
assert world_position("CORE_SOCKET_CRADLE")[2] < -.3
for name in ("WHEELS_COMPACT", "WHEELS_RIDGE", "MOTOR_ECO", "MOTOR_CLIMB",
             "CARRIER_MAST", "CARRIER_CRADLE", "BATTERY_LEFT_LIGHT",
             "BATTERY_LEFT_LONG", "BATTERY_RIGHT_LIGHT", "BATTERY_RIGHT_LONG"):
    assert name in by_name

with csv_path.open(newline="", encoding="utf-8") as stream:
    rows = list(csv.DictReader(stream))
assert len(rows) == 16
assert len({(r["wheel"], r["motor"], r["battery"], r["carrier"]) for r in rows}) == 16

for row in rows:
    assert row["wheel"] in ("COMPACT", "RIDGE")
    assert row["motor"] in ("ECO", "CLIMB")
    assert row["battery"] in ("LIGHT", "LONG")
    assert row["carrier"] in ("MAST", "CRADLE")
    for key, expected in {"chassisCount": 1, "wheels": 4, "motors": 1,
                          "batteries": 2, "carriers": 1, "links": 4, "guards": 4}.items():
        assert int(row[key]) == expected, (key, row)

    radius, track = ((.32, .73) if row["wheel"] == "COMPACT" else (.46, .99))
    nominal = radius + .09
    assert abs(float(row["nominalRootHeight"]) - nominal) < 1e-6
    mesh_min = float(row["meshRootHeight"])
    if row["wheel"] == "COMPACT":
        assert abs(mesh_min - .449) < 1e-5
        assert abs(mesh_min - nominal - .039) < 1e-5
    else:
        assert abs(mesh_min - .5498871) < 1e-5

    for corner, sx, sz in (("FL", -1, 1), ("FR", 1, 1), ("RL", -1, -1), ("RR", 1, -1)):
        position = by_name[f'{row["wheel"]}_{corner}'].get("translation", [0, 0, 0])
        assert abs(position[0] - sx * track) < 1e-6
        assert abs(position[1] + .09) < 1e-6
        assert abs(position[2] - sz * .64) < 1e-6
    assert int(row["triangles"]) > 0

print("PASS: GLB header, 46 nodes, 36 meshes, 8 materials")
print("PASS: front +Z, cargo sockets -Z, eight alternatives")
print("PASS: 16 combinations, wheel pivots and Compact 39 mm hitch correction")
print("LIMIT: source GLB/CSV validation only; Unity FBX import and WheelCollider runtime remain untested")
