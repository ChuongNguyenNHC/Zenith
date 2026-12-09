"""Independently reopen delivered GLBs and produce evidence, never source meshes.

Run AFTER build.py has finished exporting:
  blender --background --factory-startup --python scripts/validate_exports.py

The 77 catalog GLBs are imported one at a time into factory-empty files. Two
additional clean scenes retain the delivered full GLB and six representative
single-asset GLBs. Sample-display scaling is presentation only and is recorded.
Automated rendering is not recorded as human/agent visual acceptance.
"""
import bpy
import bmesh
import hashlib
import json
import math
import re
import struct
import time
import traceback
from pathlib import Path
from mathutils import Vector

BASE = Path(__file__).resolve().parents[1]
SAMPLE_IDS = ('A02', 'B06', 'C01', 'C02', 'D10', 'E01')
IMPORT_DIAGNOSTICS = {}


def checksum(path):
    h = hashlib.sha256()
    with path.open('rb') as handle:
        for data in iter(lambda: handle.read(1024*1024), b''):
            h.update(data)
    return h.hexdigest()


def fresh_file(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.name = name
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    return scene


def glb_scene_summary(path):
    """Count mesh instances by the GLB scene graph, independently of Blender.

    Blender imports every glTF scene into collections in the current scene.
    A glTF engine normally instantiates the document's default scene only.
    Keeping this distinction explicit prevents an auxiliary catalog scene
    from being mistaken for duplicate geometry in the delivered example.
    """
    with path.open('rb') as handle:
        header = handle.read(12)
        if len(header) != 12 or header[:4] != b'glTF':
            raise ValueError('Not a binary glTF file: '+str(path))
        chunk_length, chunk_type = struct.unpack('<II', handle.read(8))
        if chunk_type != 0x4E4F534A:
            raise ValueError('GLB JSON chunk is missing')
        document = json.loads(handle.read(chunk_length))
    scene_stats = []
    for scene_index, scene in enumerate(document.get('scenes', [])):
        nodes = []
        visited = set()
        def walk(index):
            if index in visited:
                return
            visited.add(index)
            nodes.append(index)
            for child in document['nodes'][index].get('children', []):
                walk(child)
        for root in scene.get('nodes', []):
            walk(root)
        mesh_nodes = [document['nodes'][index] for index in nodes
                      if 'mesh' in document['nodes'][index]]
        triangles = 0
        for node in mesh_nodes:
            for primitive in document['meshes'][node['mesh']]['primitives']:
                accessor = primitive.get('indices', primitive['attributes']['POSITION'])
                count = document['accessors'][accessor]['count']
                mode = primitive.get('mode', 4)
                if mode == 4:
                    triangles += count//3
                elif mode in (5,6):
                    triangles += max(0,count-2)
        scene_stats.append({'index': scene_index, 'name': scene.get('name', ''),
                            'node_count': len(nodes), 'mesh_objects': len(mesh_nodes),
                            'triangles': triangles,
                            'root_node_names': [document['nodes'][i].get('name','')
                                                for i in scene.get('nodes',[])]})
    default_index = document.get('scene', 0)
    if not scene_stats or default_index >= len(scene_stats):
        raise ValueError('No valid default glTF scene')
    return {'scene_count': len(scene_stats), 'default_scene_index': default_index,
            'default_scene': scene_stats[default_index], 'scenes': scene_stats}


def import_file(path):
    if not path.is_file():
        raise FileNotFoundError(str(path))
    raw = glb_scene_summary(path)
    before = set(bpy.data.objects)
    before_collections = set(bpy.data.collections)
    result = bpy.ops.import_scene.gltf(filepath=str(path))
    if 'FINISHED' not in result:
        raise RuntimeError('glTF import did not finish: %r' % result)
    bpy.context.view_layer.update()
    obs = [o for o in bpy.data.objects if o not in before]
    excluded = []
    if raw['scene_count'] > 1:
        # The Blender importer merges all glTF scenes into current-scene
        # collections. Keep only the actual default scene that engines use.
        default_name = raw['default_scene']['name']
        imported_collections = [c for c in bpy.data.collections if c not in before_collections]
        candidates = [c for c in imported_collections
                      if c.name == default_name or material_base_name(c.name) == default_name]
        if len(candidates) != 1:
            raise RuntimeError('Cannot unambiguously isolate default GLB scene '+repr(default_name))
        active_objects = set(candidates[0].all_objects)
        excluded = [o.name for o in obs if o not in active_objects]
        for obj in [o for o in obs if o not in active_objects]:
            bpy.data.objects.remove(obj, do_unlink=True)
        obs = [o for o in bpy.data.objects if o not in before and o in active_objects]
        for collection in imported_collections:
            if collection != candidates[0] and not collection.all_objects:
                bpy.data.collections.remove(collection)
        bpy.context.view_layer.update()
    IMPORT_DIAGNOSTICS[str(path)] = {'raw_glb': raw,
                                    'excluded_nondefault_scene_objects': excluded}
    if not any(o.type == 'MESH' for o in obs):
        raise RuntimeError('Import contains no mesh objects')
    if sum(o.type == 'MESH' for o in obs) != raw['default_scene']['mesh_objects']:
        raise RuntimeError('Imported default-scene mesh count does not match raw GLB graph')
    return obs


def object_bounds(objects):
    bpy.context.view_layer.update()
    points = [o.matrix_world @ Vector(corner)
              for o in objects if o.type == 'MESH'
              for corner in o.bound_box]
    if not points:
        raise ValueError('No mesh bounds')
    lower = [min(p[i] for p in points) for i in range(3)]
    upper = [max(p[i] for p in points) for i in range(3)]
    return lower, upper


def material_base_name(name):
    return re.sub(r'\.\d{3,}$', '', name)


def missing_images(materials):
    missing = []
    seen = set()
    for mat in materials:
        if not mat or not mat.use_nodes:
            continue
        for node in mat.node_tree.nodes:
            if node.type != 'TEX_IMAGE':
                continue
            img = node.image
            if img is None:
                missing.append({'material': mat.name, 'reason': 'image node has no image'})
                continue
            if img.name in seen:
                continue
            seen.add(img.name)
            loaded = img.size[0] > 0 and img.size[1] > 0
            packed = bool(img.packed_file or img.packed_files)
            file_ok = bool(img.filepath) and Path(bpy.path.abspath(img.filepath)).is_file()
            if not loaded or (img.source == 'FILE' and not packed and not file_ok):
                missing.append({'image': img.name, 'filepath': img.filepath,
                                'loaded': loaded, 'packed': packed})
    return missing


def inspect_objects(objects, topology=True):
    meshes = [o for o in objects if o.type == 'MESH']
    tris = degenerate = invalid_indices = invalid_coordinates = 0
    normal_failures = nonmanifold_after_merge = 0
    negative_volume_meshes = []
    materialless = []
    materials = set()
    for obj in meshes:
        data = obj.data
        data.calc_loop_triangles()
        tris += len(data.loop_triangles)
        degenerate += sum(p.area < 1e-12 for p in data.polygons)
        normal_failures += sum(p.normal.length < .5 for p in data.polygons)
        invalid_coordinates += sum(not all(math.isfinite(c) for c in v.co) for v in data.vertices)
        available = [m for m in data.materials if m is not None]
        materials.update(available)
        if not available:
            materialless.append(obj.name)
        invalid_indices += sum(p.material_index >= len(data.materials) for p in data.polygons)
        if topology:
            # glTF intentionally splits vertices at UV and normal seams.
            # Test positional topology after welding a temporary BMesh only.
            bm = bmesh.new()
            bm.from_mesh(data)
            bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-6)
            nonmanifold_after_merge += sum(not e.is_manifold for e in bm.edges)
            if bm.faces and all(e.is_manifold for e in bm.edges):
                if bm.calc_volume(signed=True) < -1e-10:
                    negative_volume_meshes.append(obj.name)
            bm.free()
    lower, upper = object_bounds(objects)
    return {
        'objects': len(objects),
        'mesh_objects': len(meshes),
        'empty_objects': sum(o.type == 'EMPTY' for o in objects),
        'triangles': tris,
        'dimensions_m': [upper[i]-lower[i] for i in range(3)],
        'bounds_min_m': lower,
        'bounds_max_m': upper,
        'material_count': len(materials),
        'materials': sorted(material_base_name(m.name) for m in materials),
        'missing_images': missing_images(materials),
        'meshes_without_materials': materialless,
        'invalid_material_indices': invalid_indices,
        'degenerate_faces': degenerate,
        'invalid_face_normals': normal_failures,
        'nonfinite_vertices': invalid_coordinates,
        'nonmanifold_edges_after_positional_weld': nonmanifold_after_merge if topology else None,
        'negative_signed_volume_meshes': negative_volume_meshes if topology else None,
        'negative_world_scale_objects': [o.name for o in objects if o.matrix_world.determinant() < 0],
    }


def compare_manifest(row, observed):
    dims = row['dimensions_m']
    errors = [abs(observed['dimensions_m'][i]-dims[i]) for i in range(3)]
    tolerance = [max(1e-4, abs(d)*1e-4) for d in dims]
    bound_errors = []
    for key in ('bounds_min_m', 'bounds_max_m'):
        if key in row:
            bound_errors.extend(abs(observed[key][i]-row[key][i]) for i in range(3))
    expected_materials = sorted(row['materials'])
    result = {
        'dimensions_error_m': errors,
        'dimensions_tolerance_m': tolerance,
        'dimensions_match': all(errors[i] <= tolerance[i] for i in range(3)),
        'origin_bounds_match': all(e <= max(tolerance) for e in bound_errors),
        'triangles_expected': row['triangles'],
        'triangles_difference': observed['triangles']-row['triangles'],
        'triangles_match': observed['triangles'] == row['triangles'],
        'materials_expected': expected_materials,
        'materials_match': sorted(observed['materials']) == expected_materials,
        'material_count_match': observed['material_count'] == row['material_count'],
    }
    result['pass'] = all(result[k] for k in (
        'dimensions_match', 'origin_bounds_match', 'triangles_match',
        'materials_match', 'material_count_match')) and not any((
            observed['missing_images'], observed['meshes_without_materials'],
            observed['invalid_material_indices'], observed['degenerate_faces'],
            observed['invalid_face_normals'], observed['nonfinite_vertices'],
            observed['negative_world_scale_objects']))
    # Nonmanifold surfaces and signed volume remain explicit evidence rather
    # than inferred failures: some intentionally thin decorative planes can
    # be valid game geometry. Source geometry QA remains a separate report.
    return result


def setup_render(scene):
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 32
    scene.cycles.use_denoising = True
    scene.cycles.device = 'CPU'
    try:
        prefs = bpy.context.preferences.addons['cycles'].preferences
        prefs.compute_device_type = 'CUDA'
        prefs.get_devices()
        available = [d for d in prefs.devices if d.type == 'CUDA']
        if available:
            for dev in prefs.devices:
                dev.use = dev.type == 'CUDA'
            scene.cycles.device = 'GPU'
    except Exception:
        pass
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 1200
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.view_settings.view_transform = 'AgX'
    scene.world = bpy.data.worlds.new(scene.name+'_World')
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes['Background']
    bg.inputs[0].default_value = (.65, .73, .76, 1)
    bg.inputs[1].default_value = .45


def camera(scene, name, location, target, ortho):
    data = bpy.data.cameras.new(name)
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    obj.location = location
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat('-Z', 'Y').to_euler()
    data.type = 'ORTHO'
    data.ortho_scale = ortho
    data.clip_end = 200
    scene.camera = obj
    return obj


def area(scene, name, location, target, energy, color, size):
    data = bpy.data.lights.new(name, 'AREA')
    data.energy = energy
    data.color = color
    data.shape = 'DISK'
    data.size = size
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    obj.location = location
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat('-Z', 'Y').to_euler()


def display_material(name, color):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*color, 1)
    mat.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = .85
    return mat


def backdrop(scene, z, material):
    bpy.context.window.scene = scene
    bpy.ops.mesh.primitive_plane_add(size=150, location=(0, 0, z))
    obj = bpy.context.object
    obj.name = 'VALIDATION_PRESENTATION_ONLY_Ground'
    obj.data.materials.append(material)
    obj['excluded_from_asset_audit'] = True


def verify_png(path):
    if not path.is_file() or path.stat().st_size < 1024:
        raise RuntimeError('Render output missing or empty: '+str(path))
    with path.open('rb') as handle:
        header = handle.read(24)
    if header[:8] != b'\x89PNG\r\n\x1a\n':
        raise RuntimeError('Render is not PNG: '+str(path))
    w, h = struct.unpack('>II', header[16:24])
    if (w, h) != (1600, 1200):
        raise RuntimeError('Unexpected render dimensions: %r' % ((w, h),))
    return {'path': str(path.relative_to(BASE)).replace('\\', '/'),
            'width': w, 'height': h, 'bytes': path.stat().st_size,
            'sha256': checksum(path), 'visual_review': 'pending_actual_image_inspection'}


def render(scene, filename):
    bpy.context.window.scene = scene
    path = BASE/'previews'/filename
    scene.render.filepath = str(path)
    try:
        result = bpy.ops.render.render(write_still=True)
    except RuntimeError:
        if scene.cycles.device == 'CPU':
            raise
        scene.cycles.device = 'CPU'
        result = bpy.ops.render.render(write_still=True)
    if 'FINISHED' not in result:
        raise RuntimeError('Render operator did not finish')
    verified = verify_png(path)
    print('REIMPORT_RENDER_VERIFIED', filename, verified['bytes'], flush=True)
    return verified


def full_scene_preview(report):
    scene = fresh_file('01_Full_GLB_Reimport')
    path = BASE/'exports'/'Chinese_Teahouse_Example.glb'
    objects = import_file(path)
    observed = inspect_objects(objects, topology=False)
    report['full_scene'] = {
        'file': str(path.relative_to(BASE)).replace('\\', '/'),
        'sha256': checksum(path), 'bytes': path.stat().st_size,
        'inspection': observed,
        'scene_import_diagnostics': IMPORT_DIAGNOSTICS[str(path)],
        'source': 'imported deliverable GLB only; no source asset meshes loaded',
        'pass': not any((observed['missing_images'], observed['meshes_without_materials'],
                         observed['invalid_material_indices'], observed['nonfinite_vertices'],
                         observed['degenerate_faces'], observed['invalid_face_normals']))
    }
    raw_default = IMPORT_DIAGNOSTICS[str(path)]['raw_glb']['default_scene']
    report['full_scene']['raw_default_scene_matches_import'] = (
        observed['triangles'] == raw_default['triangles'] and
        observed['mesh_objects'] == raw_default['mesh_objects'])
    report['full_scene']['pass'] = (report['full_scene']['pass'] and
                                   report['full_scene']['raw_default_scene_matches_import'])
    setup_render(scene)
    neutral = display_material('VALIDATION_Ground', (.37, .39, .35))
    backdrop(scene, -.3, neutral)
    area(scene, 'Validation daylight', (0,-7,10), (0,0,0), 2200, (1,.89,.70), 8)
    area(scene, 'Validation window fill', (-6,0,6), (0,0,1), 1800, (.79,.9,1), 7)
    area(scene, 'Validation interior', (0,1,5), (0,1,0), 1400, (1,.82,.6), 6)
    area(scene, 'Validation rear bounce', (2,5,5), (0,0,1), 1000, (1,.93,.81), 5)
    camera(scene, 'Validation Exterior Camera', (13,-18,11), (0,0,1.6), 18.8)
    report['previews'].append(render(scene, '05_reimport_scene.png'))
    return scene


def sample_preview(report, lookup):
    scene = bpy.data.scenes.new('02_Six_Sample_GLB_Reimports')
    bpy.context.window.scene = scene
    setup_render(scene)
    plinth_mat = display_material('VALIDATION_Plinth', (.48,.45,.38))
    text_mat = display_material('VALIDATION_Label', (.04,.07,.065))
    ground_mat = display_material('VALIDATION_Samples_Ground', (.70,.70,.63))
    backdrop(scene, -.12, ground_mat)
    entries = []
    for index, code in enumerate(SAMPLE_IDS):
        row = lookup[code]
        path = BASE/'exports'/'glb'/(row['file_stem']+'.glb')
        imported = import_file(path)
        lower, upper = object_bounds(imported)
        dims = [upper[i]-lower[i] for i in range(3)]
        factor = min(2.35/max(dims[0], .001), 1.7/max(dims[1], .001), 1.9/max(dims[2], .001))
        x = (index%3-1)*3.35
        y = 1.7 if index < 3 else -1.75
        holder = bpy.data.objects.new('DISPLAY_ONLY_'+code, None)
        scene.collection.objects.link(holder)
        imported_set = set(imported)
        roots = [o for o in imported if o.parent not in imported_set]
        for obj in roots:
            transform = obj.matrix_world.copy()
            obj.parent = holder
            obj.matrix_world = transform
        holder.scale = (factor, factor, factor)
        holder.location = (x-factor*(lower[0]+upper[0])/2,
                           y-factor*(lower[1]+upper[1])/2,
                           .10-factor*lower[2])
        holder['presentation_scale_only'] = factor
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x,y,.02))
        platform = bpy.context.object
        platform.name = 'VALIDATION_PRESENTATION_ONLY_Plinth_'+code
        platform.dimensions = (2.95,2.7,.16)
        platform.data.materials.append(plinth_mat)
        curve = bpy.data.curves.new('Label_'+code, 'FONT')
        curve.body = code+'  '+row['name_en']+'\nDisplay '+format(factor,'.2f')+'x | delivered in metres'
        curve.size = .135
        curve.align_x = 'CENTER'
        curve.space_line = 1.2
        label = bpy.data.objects.new('VALIDATION_PRESENTATION_ONLY_Label_'+code, curve)
        scene.collection.objects.link(label)
        label.location = (x,y-1.18,.109)
        curve.materials.append(text_mat)
        entries.append({'id': code, 'file': str(path.relative_to(BASE)).replace('\\','/'),
                        'sha256': checksum(path), 'display_scale': factor,
                        'delivered_dimensions_m': dims, 'mesh_objects': sum(o.type=='MESH' for o in imported)})
    area(scene, 'Samples key', (0,-5,10), (0,0,0), 1700, (1,.91,.76), 8)
    area(scene, 'Samples fill', (6,3,7), (0,0,1), 1200, (.79,.9,1), 7)
    camera(scene, 'Sample Review Camera', (8,-13,14), (0,0,.65), 12.0)
    bpy.context.view_layer.update()
    report['representative_samples'] = entries
    report['previews'].append(render(scene, '06_reimport_samples.png'))
    return scene


def write_report(report):
    path = BASE/'qa'/'reimport_validation.json'
    path.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')


def main():
    started = time.time()
    (BASE/'qa').mkdir(exist_ok=True)
    (BASE/'previews').mkdir(exist_ok=True)
    manifest = BASE/'asset_manifest.json'
    rows = json.loads(manifest.read_text(encoding='utf-8-sig'))
    lookup = {row['id']: row for row in rows}
    if len(rows) != 77 or len(lookup) != 77:
        raise RuntimeError('Expected exactly 77 distinct manifest entries')
    report = {
        'blender_version': bpy.app.version_string,
        'manifest_sha256': checksum(manifest),
        'method': 'Factory-empty independent glTF reimports; source construction modules are not imported',
        'expected_asset_count': 77, 'assets': [], 'previews': [],
        'engine_validation': 'not performed by this Blender validation script',
        'visual_acceptance': 'pending actual inspection of 05_reimport_scene.png and 06_reimport_samples.png',
        'completed': False,
    }
    try:
        for row in rows:
            code = row['id']
            path = BASE/'exports'/'glb'/(row['file_stem']+'.glb')
            record = {'id': code, 'file': str(path.relative_to(BASE)).replace('\\', '/'), 'pass': False}
            try:
                fresh_file('Audit_'+code)
                objects = import_file(path)
                observed = inspect_objects(objects)
                comparison = compare_manifest(row, observed)
                record.update({'sha256': checksum(path), 'bytes': path.stat().st_size,
                               'inspection': observed, 'manifest_comparison': comparison,
                               'pass': comparison['pass']})
            except Exception as exc:
                record['error'] = str(exc)
                record['traceback'] = traceback.format_exc()
            report['assets'].append(record)
            print('REIMPORT_ASSET', code, 'PASS' if record['pass'] else 'FAIL', flush=True)
        report['assets_passed'] = sum(r['pass'] for r in report['assets'])
        report['assets_failed'] = [r['id'] for r in report['assets'] if not r['pass']]
        write_report(report)
        main_scene = full_scene_preview(report)
        sample_scene = sample_preview(report, lookup)
        bpy.context.window.scene = main_scene
        blend = BASE/'qa'/'Reimport_Validation.blend'
        saved = bpy.ops.wm.save_as_mainfile(filepath=str(blend))
        if 'FINISHED' not in saved or not blend.is_file() or blend.stat().st_size < 1024:
            raise RuntimeError('Validation blend save did not produce a valid file')
        report['validation_blend'] = {'path': str(blend.relative_to(BASE)).replace('\\','/'),
                                     'bytes': blend.stat().st_size, 'sha256': checksum(blend)}
        report['completed'] = True
        report['automated_pass'] = report['assets_passed'] == 77 and report['full_scene']['pass']
        report['elapsed_seconds'] = round(time.time()-started,2)
        write_report(report)
        print('REIMPORT_VALIDATION_COMPLETE', json.dumps({'passed': report['assets_passed'],
              'failed': report['assets_failed'], 'full_scene_pass': report['full_scene']['pass'],
              'automated_pass': report['automated_pass'], 'elapsed_seconds': report['elapsed_seconds']}), flush=True)
        if not report['automated_pass']:
            raise RuntimeError('Reimport validation detected asset failures; inspect JSON report')
    except Exception as exc:
        report['fatal_error'] = str(exc)
        report['fatal_traceback'] = traceback.format_exc()
        report['elapsed_seconds'] = round(time.time()-started,2)
        write_report(report)
        raise


if __name__ == '__main__':
    main()
