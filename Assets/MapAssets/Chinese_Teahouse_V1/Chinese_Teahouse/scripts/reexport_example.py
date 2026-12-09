"""Re-export saved example with only its active scene, without rebuilding geometry."""
import bpy,sys,json
from pathlib import Path
BASE=Path(__file__).resolve().parents[1];sys.path.insert(0,str(Path(__file__).resolve().parent))
from build import export_glb
bpy.ops.wm.open_mainfile(filepath=str(BASE/'Chinese_Teahouse.blend'))
scene=bpy.data.scenes['02_Teahouse_Example'];bpy.context.window.scene=scene
groups=list(scene.collection.children)
obs=[o for c in groups for o in c.objects]
export_glb(BASE/'exports/Chinese_Teahouse_Example.glb',obs)
cut=[o for c in groups if c.name not in ['Roof_HIDE_FOR_INTERIOR','Ceiling_HIDE_FOR_INTERIOR'] for o in c.objects]
export_glb(BASE/'exports/Chinese_Teahouse_Interior.glb',cut)
print('CLEAN_SCENE_EXPORTS_COMPLETE',flush=True)
