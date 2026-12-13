"""Validate the GLB emitted by the MOTE-01 Blender pipeline.

Usage from the repository root:
    python Tools/Blender/verify_mote.py [path/to/model.glb]

With no path, Blender is invoked in background mode to produce the default GLB.
Only Python's standard library is used to inspect the resulting binary.
"""
from __future__ import annotations

import argparse
import json
import math
import shutil
import struct
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_GLB = ROOT / "Assets" / "Wrenchkin" / "Art" / "MOTE-01" / "MOTE-01_v1.glb"
BUILD_SCRIPT = ROOT / "Tools" / "Blender" / "build_mote01.py"
MAGIC = 0x46546C67
JSON_CHUNK = 0x4E4F534A
BIN_CHUNK = 0x004E4942


class ValidationError(Exception):
    pass


def fail(message: str) -> None:
    raise ValidationError(message)


def read_glb(path: Path) -> tuple[dict, bytes]:
    data = path.read_bytes()
    if len(data) < 12:
        fail("file is shorter than the GLB header")
    magic, version, declared_length = struct.unpack_from("<III", data)
    if magic != MAGIC:
        fail("invalid GLB magic")
    if version != 2:
        fail(f"expected GLB version 2, got {version}")
    if declared_length != len(data):
        fail(f"header length {declared_length} does not match file length {len(data)}")

    offset = 12
    json_chunk = None
    binary_chunk = None
    while offset < len(data):
        if offset + 8 > len(data):
            fail("truncated chunk header")
        length, kind = struct.unpack_from("<II", data, offset)
        offset += 8
        end = offset + length
        if end > len(data):
            fail("chunk extends beyond file")
        chunk = data[offset:end]
        if kind == JSON_CHUNK:
            if json_chunk is not None:
                fail("multiple JSON chunks")
            json_chunk = chunk
        elif kind == BIN_CHUNK:
            if binary_chunk is not None:
                fail("multiple BIN chunks")
            binary_chunk = chunk
        offset = end
    if offset != len(data):
        fail("chunk boundaries do not end at file length")
    if json_chunk is None or binary_chunk is None:
        fail("GLB must contain one JSON chunk and one BIN chunk")
    try:
        document = json.loads(json_chunk.decode("utf-8").rstrip(" \t\r\n\0"))
    except (UnicodeDecodeError, json.JSONDecodeError) as exc:
        fail(f"invalid JSON chunk: {exc}")
    if not isinstance(document, dict) or document.get("asset", {}).get("version") != "2.0":
        fail("JSON asset.version must be 2.0")
    return document, binary_chunk


def validate(path: Path) -> tuple[int, int, int]:
    doc, binary = read_glb(path)
    meshes = doc.get("meshes", [])
    names = [m.get("name") for m in meshes if isinstance(m.get("name"), str) and m["name"].strip()]
    if len(names) < 20:
        fail(f"expected at least 20 named meshes, found {len(names)}")

    buffers = doc.get("buffers", [])
    if len(buffers) != 1:
        fail(f"expected one embedded buffer, found {len(buffers)}")
    declared_buffer = buffers[0].get("byteLength")
    if not isinstance(declared_buffer, int) or declared_buffer < 0 or declared_buffer > len(binary):
        fail("buffer byteLength is invalid or exceeds the BIN chunk")
    views = doc.get("bufferViews", [])
    for i, view in enumerate(views):
        if view.get("buffer") != 0:
            fail(f"bufferView {i} does not reference the embedded buffer")
        start = view.get("byteOffset", 0)
        length = view.get("byteLength")
        if not isinstance(start, int) or not isinstance(length, int) or start < 0 or length < 0 or start + length > declared_buffer:
            fail(f"bufferView {i} is out of buffer bounds")

    accessors = doc.get("accessors", [])
    triangles = 0
    primitive_count = 0
    for mesh_index, mesh in enumerate(meshes):
        for primitive in mesh.get("primitives", []):
            primitive_count += 1
            attrs = primitive.get("attributes", {})
            position_index = attrs.get("POSITION")
            if not isinstance(position_index, int) or not 0 <= position_index < len(accessors):
                fail(f"mesh {mesh_index} primitive has no valid POSITION accessor")
            accessor = accessors[position_index]
            if accessor.get("type") != "VEC3" or accessor.get("componentType") != 5126:
                fail(f"POSITION accessor {position_index} must be FLOAT VEC3")
            count = accessor.get("count")
            if not isinstance(count, int) or count <= 0:
                fail(f"POSITION accessor {position_index} has invalid count")
            mins, maxs = accessor.get("min"), accessor.get("max")
            if (not isinstance(mins, list) or not isinstance(maxs, list) or len(mins) != 3 or len(maxs) != 3
                    or not all(isinstance(v, (int, float)) and math.isfinite(v) for v in mins + maxs)):
                fail(f"POSITION accessor {position_index} must declare finite 3D min and max bounds")
            if any(lo > hi for lo, hi in zip(mins, maxs)):
                fail(f"POSITION accessor {position_index} has inverted bounds")
            view_index = accessor.get("bufferView")
            if not isinstance(view_index, int) or not 0 <= view_index < len(views):
                fail(f"POSITION accessor {position_index} has invalid bufferView")
            view = views[view_index]
            stride = view.get("byteStride", 12)
            accessor_offset = accessor.get("byteOffset", 0)
            view_offset = view.get("byteOffset", 0)
            if not all(isinstance(v, int) and v >= 0 for v in (stride, accessor_offset, view_offset)) or stride < 12:
                fail(f"POSITION accessor {position_index} has invalid byte layout")
            last_end = view_offset + accessor_offset + (count - 1) * stride + 12
            if last_end > view_offset + view.get("byteLength", 0) or last_end > declared_buffer:
                fail(f"POSITION accessor {position_index} exceeds its bufferView")
            for axis in range(3):
                observed_min = math.inf
                observed_max = -math.inf
                for vertex in range(count):
                    value = struct.unpack_from("<f", binary, view_offset + accessor_offset + vertex * stride + axis * 4)[0]
                    if not math.isfinite(value):
                        fail(f"POSITION accessor {position_index} contains a non-finite value")
                    observed_min = min(observed_min, value)
                    observed_max = max(observed_max, value)
                tolerance = max(1e-6, abs(observed_min) * 1e-6, abs(observed_max) * 1e-6)
                if abs(observed_min - mins[axis]) > tolerance or abs(observed_max - maxs[axis]) > tolerance:
                    fail(f"POSITION accessor {position_index} bounds do not match binary vertex data")

            mode = primitive.get("mode", 4)
            if mode != 4:
                fail(f"mesh {mesh_index} primitive is not TRIANGLES mode")
            indices_index = primitive.get("indices")
            if indices_index is None:
                triangles += count // 3
            else:
                if not isinstance(indices_index, int) or not 0 <= indices_index < len(accessors):
                    fail(f"mesh {mesh_index} primitive has invalid index accessor")
                index_accessor = accessors[indices_index]
                if index_accessor.get("type") != "SCALAR" or index_accessor.get("componentType") not in (5121, 5123, 5125):
                    fail(f"index accessor {indices_index} has unsupported format")
                index_count = index_accessor.get("count")
                if not isinstance(index_count, int) or index_count < 0 or index_count % 3:
                    fail(f"index accessor {indices_index} count is not a valid triangle list")
                index_view_index = index_accessor.get("bufferView")
                if not isinstance(index_view_index, int) or not 0 <= index_view_index < len(views):
                    fail(f"index accessor {indices_index} has invalid bufferView")
                index_view = views[index_view_index]
                index_size = {5121: 1, 5123: 2, 5125: 4}[index_accessor["componentType"]]
                index_offset = index_accessor.get("byteOffset", 0)
                index_view_offset = index_view.get("byteOffset", 0)
                index_bytes = index_count * index_size
                if (not isinstance(index_offset, int) or not isinstance(index_view_offset, int)
                        or index_offset < 0 or index_view_offset < 0
                        or index_offset + index_bytes > index_view.get("byteLength", 0)
                        or index_view_offset + index_offset + index_bytes > declared_buffer):
                    fail(f"index accessor {indices_index} exceeds its bufferView")
                if index_count:
                    index_format = {5121: "<B", 5123: "<H", 5125: "<I"}[index_accessor["componentType"]]
                    for item in range(index_count):
                        value = struct.unpack_from(index_format, binary, index_view_offset + index_offset + item * index_size)[0]
                        if value >= count:
                            fail(f"index accessor {indices_index} references vertex {value} outside POSITION count {count}")
                triangles += index_count // 3
    if primitive_count == 0 or triangles == 0:
        fail("GLB contains no triangle primitives")
    return len(names), primitive_count, triangles


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("glb", nargs="?", type=Path, help="GLB file to validate; if omitted, run Blender export first")
    parser.add_argument("--blender", help="Blender executable (defaults to PATH lookup)")
    args = parser.parse_args()
    path = (args.glb or DEFAULT_GLB).resolve()
    try:
        if args.glb is None:
            blender = args.blender or shutil.which("blender")
            if not blender:
                fail("Blender executable not found; pass a GLB path or use --blender")
            result = subprocess.run(
                [blender, "--background", "--python", str(BUILD_SCRIPT)],
                cwd=ROOT, check=False,
            )
            if result.returncode:
                fail(f"Blender export exited with status {result.returncode}")
        if not path.is_file():
            fail(f"GLB file not found: {path}")
        mesh_count, primitive_count, triangles = validate(path)
    except (OSError, ValidationError) as exc:
        print(f"FAIL: {exc}", file=sys.stderr)
        return 1
    print(f"OK: {path}")
    print(f"Named meshes: {mesh_count}; primitives: {primitive_count}; triangles: {triangles}")
    print("GLB v2 chunks, embedded buffer ranges, and POSITION bounds verified.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
