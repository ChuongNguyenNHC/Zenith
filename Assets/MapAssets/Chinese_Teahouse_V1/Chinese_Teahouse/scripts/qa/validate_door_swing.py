"""Source-generated door/frame/threshold collision evidence, Blender background.

Run: blender -b --factory-startup --python scripts/qa/validate_door_swing.py

Builds original meshes from architecture.py in an independent empty process;
does not read, change, or certify the exported GLB or editable delivery blend.
"""
import bpy
import bmesh
import hashlib
import json
import math
import sys
import time
from datetime import datetime
from pathlib import Path
from mathutils.bvhtree import BVHTree

BASE = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(BASE/'scripts'))
import architecture
import shared

ANGLES = (0,10,20,30,40,45,50,60,68,70,80,90)
REPORT = BASE/'qa'/'door_swing_audit.json'
SCRIPT_EVIDENCE = Path(__file__).with_name('door_swing_bvh_validation.json')


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def triangles_bvh(obj):
    obj.data.calc_loop_triangles()
    return BVHTree.FromPolygons(
        [obj.matrix_world @ vertex.co for vertex in obj.data.vertices],
        [tuple(triangle.vertices) for triangle in obj.data.loop_triangles],
        all_triangles=True, epsilon=0.0)


def geometry_stats(code):
    stats = {'asset_id': code, 'triangles': 0, 'degenerate_faces': 0,
             'nonmanifold_edges': 0}
    for obj in shared.ASSETS[code]['objects']:
        if obj.type != 'MESH':
            continue
        obj.data.calc_loop_triangles()
        stats['triangles'] += len(obj.data.loop_triangles)
        stats['degenerate_faces'] += sum(p.area < 1e-12 for p in obj.data.polygons)
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        stats['nonmanifold_edges'] += sum(not edge.is_manifold for edge in bm.edges)
        bm.free()
    return stats


def main():
    started = time.time()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    architecture.build()
    shared.clean_geometry()
    door = shared.ASSETS['A04']
    frame = shared.ASSETS['A03']
    threshold = shared.ASSETS['A20']
    # Equivalent to the example's door/frame at (0,-5,.12) and the external
    # threshold at (0,-5.21,.12); common translation does not change overlap.
    threshold['root'].location.y = -.21
    hinges = [o for o in door['objects'] if o.type == 'EMPTY' and 'hinge' in o.name]
    excluded = [o for o in door['objects']
                if o.type == 'MESH' and o.name.startswith('Door hinge pin')]
    moving = [o for o in door['objects'] if o.type == 'MESH' and o not in excluded]
    fixed = [(category, o) for category, asset in [('A03_Frame',frame),('A20_Threshold',threshold)]
             for o in asset['objects'] if o.type == 'MESH']
    report = {
        'test': 'Source-generated A04 door leaves versus A03 frame and A20 threshold',
        'generated_at_local': datetime.now().astimezone().isoformat(),
        'blender_version': bpy.app.version_string,
        'source_files': [{'path': str(path.relative_to(BASE)).replace('\\','/'),
                          'sha256': sha256(path)}
                         for path in (BASE/'scripts/architecture.py', BASE/'scripts/shared.py', Path(__file__))],
        'source_generated': True,
        'exported_glb_validation': False,
        'editable_delivery_blend_modified': False,
        'method': 'BVHTree overlap of actual transformed vertices and triangulated polygon surfaces; epsilon=0 metres',
        'angles_degrees': list(ANGLES),
        'rotation_convention': 'Left hinge +angle, right hinge -angle; hinges retained from source asset',
        'example_scene_positions_m': {'A03_frame':[0,-5,.12], 'A04_door':[0,-5,.12],
                                      'A20_threshold':[0,-5.21,.12]},
        'test_coordinate_translation_m': [0,5,-.12],
        'excluded_objects': [o.name for o in excluded],
        'exclusion_reason': 'Six hinge attachment pins intentionally engage both frame and door leaf as mounting hardware. No wooden part, panel, lattice bar, handle plate, handle support pin, or pull ring is excluded.',
        'moving_mesh_count': len(moving),
        'fixed_mesh_count': len(fixed),
        'limitations': 'Checks discrete listed poses and triangle-surface intersections. This is not a continuous swept-volume collision proof and does not independently detect a mesh completely enclosed within another solid. Full exported-scene review and engine import are separate checks.',
        'poses': [],
    }
    for angle in ANGLES:
        for hinge in hinges:
            hinge.rotation_euler.z = math.radians(angle if hinge.location.x < 0 else -angle)
        bpy.context.view_layer.update()
        targets = [(category, obj, triangles_bvh(obj)) for category,obj in fixed]
        collisions = []
        for obj in moving:
            tree = triangles_bvh(obj)
            for category,other,other_tree in targets:
                pairs = tree.overlap(other_tree)
                if pairs:
                    collisions.append({'moving_object': obj.name, 'fixed_object': other.name,
                                       'fixed_asset': category, 'triangle_pair_intersections': len(pairs)})
        result = {'angle_degrees': angle, 'tested_object_pairs': len(moving)*len(fixed),
                  'colliding_object_pairs': len(collisions), 'collisions': collisions,
                  'pass': not collisions}
        report['poses'].append(result)
        print('DOOR_SOURCE_BVH', angle, 'PASS' if result['pass'] else 'FAIL',
              'colliding_object_pairs', len(collisions), flush=True)
    report['related_source_geometry'] = [geometry_stats(code)
                                         for code in ('A01','A02','A03','A04','A06','A08','A13')]
    report['pass'] = all(pose['pass'] for pose in report['poses'])
    report['elapsed_seconds'] = round(time.time()-started,3)
    evidence = json.dumps(report,ensure_ascii=False,indent=2)
    REPORT.parent.mkdir(parents=True,exist_ok=True)
    REPORT.write_text(evidence,encoding='utf-8')
    SCRIPT_EVIDENCE.write_text(evidence,encoding='utf-8')
    print('DOOR_SOURCE_BVH_REPORT', str(REPORT), 'PASS', report['pass'], flush=True)
    if not report['pass']:
        raise RuntimeError('Door/frame collision found; inspect source BVH report')


if __name__ == '__main__':
    main()
