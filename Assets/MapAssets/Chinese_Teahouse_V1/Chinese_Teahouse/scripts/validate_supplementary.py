"""Round-trip representative FBX/OBJ exports; GLB remains primary delivery."""
import bpy,json,sys,hashlib
from pathlib import Path
from mathutils import Vector
BASE=Path(__file__).resolve().parents[1]
rows=json.loads((BASE/'asset_manifest.json').read_text(encoding='utf-8'))
out=[]
for row in rows:
    if row['id'] not in ['A04','A05','A19','B06','C01','D10','E01']:continue
    for ext in ['fbx','obj']:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        path=BASE/'exports'/ext/(row['file_stem']+'.'+ext)
        if ext=='fbx':bpy.ops.import_scene.fbx(filepath=str(path))
        else:bpy.ops.wm.obj_import(filepath=str(path))
        bpy.context.view_layer.update()
        obs=[o for o in bpy.context.scene.objects if o.type=='MESH'];verts=[o.matrix_world@Vector(c) for o in obs for c in o.bound_box]
        dims=[max(v[i] for v in verts)-min(v[i] for v in verts) for i in range(3)]
        tris=0
        for o in obs:o.data.calc_loop_triangles();tris+=len(o.data.loop_triangles)
        error=max(abs(dims[i]-row['dimensions_m'][i]) for i in range(3))
        entry={'id':row['id'],'format':ext.upper(),'dimensions_m':dims,'dimension_max_error_m':error,'triangles':tris,'triangles_match':tris==row['triangles'],'materials':sorted(set(m.name for o in obs for m in o.data.materials if m)),'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'pass':error<.0001 and tris==row['triangles']}
        out.append(entry)
(BASE/'qa/supplementary_validation.json').write_text(json.dumps({'samples':out,'automated_pass':all(r['pass'] for r in out),'scope':'7 representative assets each in FBX and OBJ, including revised A05/A19. All 77 files in each format separately checked for presence.'},indent=2),encoding='utf-8')
print('SUPPLEMENTARY_VALIDATION',all(r['pass'] for r in out),flush=True)
if not all(r['pass'] for r in out):raise RuntimeError('See supplementary_validation.json')
