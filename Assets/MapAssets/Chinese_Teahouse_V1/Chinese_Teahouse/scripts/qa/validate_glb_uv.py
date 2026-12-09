"""Validate actual exported UV0 streams in 77 assets and both example GLBs.

Standard-library only; no Blender state or model changes. This checks UV0
presence, VEC2 shape, POSITION count equality and finite decoded values. It does
not certify a unique unwrap, non-overlapping islands, texel density or UV1.
"""
from __future__ import annotations

import argparse
import base64
import datetime
import hashlib
import json
import math
import struct
import sys
from pathlib import Path

COMPONENTS = {
    5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2),
    5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4),
}
EXPECTED_IDS = [f"{group}{i:02d}" for group, count in
                (("A", 20), ("B", 12), ("C", 16), ("D", 12), ("E", 17))
                for i in range(1, count + 1)]


def reject_constant(value):
    raise ValueError(f"Non-finite JSON constant is not permitted: {value}")


def load_glb(path):
    raw = path.read_bytes()
    if len(raw) < 20:
        raise ValueError("File is too short for a GLB header and JSON chunk")
    magic, version, length = struct.unpack_from("<4sII", raw, 0)
    if magic != b"glTF" or version != 2 or length != len(raw):
        raise ValueError("Invalid GLB magic, version or declared file length")
    offset = 12
    document = None
    binary = None
    while offset < len(raw):
        if offset + 8 > len(raw):
            raise ValueError("Truncated GLB chunk header")
        size, kind = struct.unpack_from("<II", raw, offset)
        offset += 8
        if size % 4 or offset + size > len(raw):
            raise ValueError("Invalid or truncated GLB chunk")
        chunk = raw[offset:offset + size]
        if kind == 0x4E4F534A:
            if document is not None:
                raise ValueError("Multiple JSON chunks")
            document = json.loads(chunk.decode("utf-8"), parse_constant=reject_constant)
        elif kind == 0x004E4942:
            if binary is not None:
                raise ValueError("Multiple BIN chunks")
            binary = chunk
        offset += size
    if document is None:
        raise ValueError("Missing GLB JSON chunk")
    buffers = []
    for index, item in enumerate(document.get("buffers", [])):
        uri = item.get("uri")
        if uri is None and index == 0 and binary is not None:
            data = binary
        elif isinstance(uri, str) and uri.startswith("data:") and ";base64," in uri:
            data = base64.b64decode(uri.split(",", 1)[1], validate=True)
        else:
            raise ValueError(f"Unsupported external or missing buffer {index}")
        declared_length = item["byteLength"]
        if declared_length < 0 or declared_length > len(data):
            raise ValueError(f"Buffer {index} exceeds its actual bytes")
        buffers.append(data[:declared_length])
    return document, buffers, hashlib.sha256(raw).hexdigest()


def read_elements(document, buffers, view_index, byte_offset, count,
                  component_type, dimensions, use_stride=True):
    if component_type not in COMPONENTS:
        raise ValueError(f"Unsupported accessor componentType {component_type}")
    component_format, component_size = COMPONENTS[component_type]
    view = document["bufferViews"][view_index]
    if "EXT_meshopt_compression" in view.get("extensions", {}):
        raise ValueError("Meshopt-compressed bufferView is not decoded by this audit")
    data = buffers[view["buffer"]]
    start = view.get("byteOffset", 0)
    length = view["byteLength"]
    element_size = component_size * dimensions
    stride = view.get("byteStride", element_size) if use_stride else element_size
    if (count < 0 or start < 0 or length < 0 or byte_offset < 0 or
            stride < element_size or stride % component_size):
        raise ValueError("Invalid accessor count, offset, length or stride")
    last_byte = byte_offset + (count - 1) * stride + element_size if count else byte_offset
    if start + length > len(data) or last_byte > length:
        raise ValueError("Accessor stream is outside bufferView or buffer bounds")
    unpacker = struct.Struct("<" + component_format * dimensions)
    return [unpacker.unpack_from(data, start + byte_offset + i * stride)
            for i in range(count)]


def decode_uv(document, buffers, index):
    accessor = document["accessors"][index]
    if accessor.get("type") != "VEC2":
        raise ValueError("TEXCOORD_0 accessor is not VEC2")
    count = accessor["count"]
    if not isinstance(count, int) or count <= 0:
        raise ValueError("TEXCOORD_0 accessor count must be a positive integer")
    component_type = accessor["componentType"]
    if component_type not in COMPONENTS:
        raise ValueError("Unsupported UV accessor component type")
    if "bufferView" in accessor:
        values = read_elements(document, buffers, accessor["bufferView"],
            accessor.get("byteOffset", 0), count, component_type, 2)
    else:
        # The glTF accessor default is an all-zero stream before sparse updates.
        values = [(0, 0)] * count
    sparse = accessor.get("sparse")
    if sparse:
        sparse_count = sparse["count"]
        if not isinstance(sparse_count, int) or not 0 < sparse_count <= count:
            raise ValueError("Invalid sparse accessor count")
        indices = sparse["indices"]
        if indices["componentType"] not in (5121, 5123, 5125):
            raise ValueError("Invalid sparse index component type")
        destinations = [v[0] for v in read_elements(document, buffers,
            indices["bufferView"], indices.get("byteOffset", 0), sparse_count,
            indices["componentType"], 1, use_stride=False)]
        if any(i < 0 or i >= count for i in destinations) or any(
                a >= b for a, b in zip(destinations, destinations[1:])):
            raise ValueError("Sparse accessor indices are invalid or not strictly increasing")
        sparse_values = sparse["values"]
        replacements = read_elements(document, buffers, sparse_values["bufferView"],
            sparse_values.get("byteOffset", 0), sparse_count, component_type, 2,
            use_stride=False)
        for destination, replacement in zip(destinations, replacements):
            values[destination] = replacement
    return accessor, values


def audit_file(path, root):
    record = {"file": path.relative_to(root).as_posix(), "passed": False,
              "errors": [], "primitives": []}
    try:
        document, buffers, digest = load_glb(path)
        record["sha256"] = digest
        nodes_by_mesh = {}
        for index, node in enumerate(document.get("nodes", [])):
            if "mesh" in node:
                nodes_by_mesh.setdefault(node["mesh"], []).append(node.get("name", f"node_{index}"))
        primitive_instances = 0
        for mesh_index, mesh in enumerate(document.get("meshes", [])):
            node_names = nodes_by_mesh.get(mesh_index, [])
            for primitive_index, primitive in enumerate(mesh.get("primitives", [])):
                primitive_instances += len(node_names)
                result = {"mesh_index": mesh_index,
                    "mesh_name": mesh.get("name", f"mesh_{mesh_index}"),
                    "primitive_index": primitive_index, "node_names": node_names,
                    "material_index": primitive.get("material"),
                    "uv0_present": "TEXCOORD_0" in primitive.get("attributes", {}),
                    "uv0_vec2": None, "count_matches_position": None,
                    "values_finite": None, "passed": False, "errors": []}
                attributes = primitive.get("attributes", {})
                try:
                    if not result["uv0_present"]:
                        raise ValueError("Missing TEXCOORD_0")
                    if "POSITION" not in attributes:
                        raise ValueError("Missing POSITION accessor")
                    if "KHR_draco_mesh_compression" in primitive.get("extensions", {}):
                        raise ValueError("Draco-compressed primitive is not decoded by this audit")
                    position = document["accessors"][attributes["POSITION"]]
                    uv_index = attributes["TEXCOORD_0"]
                    accessor = document["accessors"][uv_index]
                    result.update({"uv0_accessor": uv_index,
                        "position_count": position["count"], "uv0_count": accessor["count"],
                        "uv0_vec2": accessor.get("type") == "VEC2",
                        "count_matches_position": accessor["count"] == position["count"],
                        "uv_component_type": accessor["componentType"],
                        "uv_normalized": accessor.get("normalized", False)})
                    if not result["count_matches_position"]:
                        result["errors"].append("UV0 count differs from POSITION count")
                    _, values = decode_uv(document, buffers, uv_index)
                    invalid = [(i, axis) for i, pair in enumerate(values)
                               for axis, value in enumerate(pair) if not math.isfinite(value)]
                    result["values_finite"] = not invalid
                    result["decoded_uv0_count"] = len(values)
                    if invalid:
                        result["errors"].append("UV0 contains non-finite values")
                        result["non_finite_locations"] = invalid[:10]
                    else:
                        result["stored_component_min"] = [min(v[i] for v in values) for i in range(2)]
                        result["stored_component_max"] = [max(v[i] for v in values) for i in range(2)]
                    result["passed"] = not result["errors"]
                except (ValueError, KeyError, IndexError, TypeError, struct.error) as error:
                    result["errors"].append(str(error))
                record["primitives"].append(result)
        record["mesh_count"] = len(document.get("meshes", []))
        record["unique_mesh_primitives"] = len(record["primitives"])
        record["node_primitive_instances"] = primitive_instances
        record["failed_primitives"] = sum(not p["passed"] for p in record["primitives"])
        if not record["primitives"]:
            record["errors"].append("No mesh primitives were found")
        record["passed"] = not record["errors"] and record["failed_primitives"] == 0
    except (OSError, ValueError, KeyError, IndexError, TypeError, struct.error) as error:
        record["errors"].append(str(error))
    return record


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--stage", choices=("baseline", "final"), default="baseline")
    args = parser.parse_args()
    root = args.root.resolve()
    report_path = root / "qa" / "glb_uv_audit.json"
    files = sorted((root / "exports" / "glb").glob("*.glb"))
    inventory_errors = []
    found_ids = [p.name.split("_", 1)[0] for p in files]
    if len(files) != 77 or sorted(found_ids) != sorted(EXPECTED_IDS):
        inventory_errors.append("Expected exactly one GLB for each of the 77 catalog asset IDs")
    files += [root / "exports" / "Chinese_Teahouse_Example.glb",
              root / "exports" / "Chinese_Teahouse_Interior.glb"]
    records = [audit_file(path, root) for path in files]
    primitives = [p for record in records for p in record["primitives"]]
    summary = {"expected_files": 79, "inspected_files": len(records),
        "passed_files": sum(r["passed"] for r in records),
        "failed_files": sum(not r["passed"] for r in records),
        "unique_mesh_primitives_checked": len(primitives),
        "node_primitive_instances_covered": sum(r.get("node_primitive_instances", 0) for r in records),
        "missing_uv0_primitives": sum(not p["uv0_present"] for p in primitives),
        "mismatched_uv0_count_primitives": sum(p["count_matches_position"] is False for p in primitives),
        "non_finite_uv0_primitives": sum(p["values_finite"] is False for p in primitives),
        "failed_primitives": sum(not p["passed"] for p in primitives)}
    generated = datetime.datetime.now(datetime.timezone.utc).isoformat()
    prior = json.loads(report_path.read_text(encoding="utf-8")) if report_path.exists() else {}
    baseline = prior.get("baseline")
    if baseline is None and args.stage == "baseline":
        baseline = {"generated_utc": generated, "summary": summary,
                    "failed_files": [r for r in records if not r["passed"]]}
    report = {"stage": args.stage, "generated_utc": generated,
        "passed": not inventory_errors and all(r["passed"] for r in records),
        "scope": "Every primitive in all 77 catalog GLBs and the full and roofless example GLBs",
        "checks": ["TEXCOORD_0 exists", "UV0 accessor is VEC2",
                   "UV0 count equals POSITION count", "Decoded UV0 values are finite"],
        "limitations": ["Does not certify unique/lightmap UVs, texel density or non-overlapping UV islands.",
                        "Primitive counts distinguish unique mesh primitives from node instances.",
                        "No models are changed and no Blender source UV claims substitute for exported streams."],
        "inventory_errors": inventory_errors, "summary": summary, "files": records,
        "baseline": baseline}
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False), encoding="utf-8")
    print("GLB_UV_AUDIT", args.stage, json.dumps(summary), "passed=", report["passed"])
    for record in records:
        if not record["passed"]:
            print("FAIL", record["file"], "; ".join(record["errors"]))
            for primitive in record["primitives"]:
                if not primitive["passed"]:
                    print("  ", primitive["mesh_name"], primitive["primitive_index"],
                          "; ".join(primitive["errors"]))
    return 0 if report["passed"] else 1


if __name__ == "__main__":
    sys.exit(main())
