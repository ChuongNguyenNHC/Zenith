"""Export just A05/A19 from current source for pre-build geometry verification.

Writes only qa/coplanar_candidates; never replaces deliverable exports.
Run with Blender --background --factory-startup --python this_file.py.
"""
import bpy
import hashlib
import json
import sys
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'scripts'))
import architecture
import shared
import build as B

OUT=ROOT/'qa/coplanar_candidates'
OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
architecture.build()
shared.clean_geometry()
summaries=[]
for code in ('A05','A19'):
    a=shared.ASSETS[code]
    objects=B.members(a['root'])
    meshes=[o for o in objects if o.type=='MESH']
    B.select(meshes)
    bpy.ops.object.join()
    bpy.context.object.name=code+'_Body'
    objects=B.members(a['root'])
    path=OUT/(a['root'].name+'.glb')
    B.export_glb(path,objects)
    lo,hi=B.bounds(objects)
    summaries.append({'id':code,'file':str(path),'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),
                      'bounds_min_m':lo,'bounds_max_m':hi})

# Only the exported files are used for the visual proof below.
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.name='A05_A19_Exported_Candidates'
B.setup(scene)
scene.cycles.samples=24
for code,offset in (('A05',(-1.35,0,0)),('A19',(1.50,-.2,0))):
    before=set(bpy.data.objects)
    path=next(OUT.glob(code+'*.glb'))
    bpy.ops.import_scene.gltf(filepath=str(path))
    added=set(bpy.data.objects)-before
    for o in added:
        if o.parent not in added:o.location.x+=offset[0];o.location.y+=offset[1];o.location.z+=offset[2]
B.area(scene,'Key',(1,-4,7),(0,0,1.0),1300,(1,.88,.73),5)
B.area(scene,'Rim',(-3,3,5),(0,0,1.3),850,(.76,.87,1),4)
cam=B.camera(scene,'Side and top inspection',(7,-9,6),(-.25,0,1.3),ortho=6.4)
scene.render.resolution_x=1400;scene.render.resolution_y=1000
scene.render.filepath=str(OUT/'A05_A19_exported_geometry.png')
bpy.ops.render.render(write_still=True)
(OUT/'candidate_build.json').write_text(json.dumps({'architecture_sha256':hashlib.sha256((ROOT/'scripts/architecture.py').read_bytes()).hexdigest(),'assets':summaries},indent=2),encoding='utf-8')
print('COPLANAR_CANDIDATES_COMPLETE',flush=True)
