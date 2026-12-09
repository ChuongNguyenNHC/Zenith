"""Measure source column/base contacts using placements parsed from build.py.

Run with Blender -b --factory-startup --python scripts/qa/validate_column_contacts.py.
This constructs the source architecture only; it does not export or modify the
delivery blend. Column Z placement and scale come from live example_scene AST.
"""
import ast
import bpy
import hashlib
import json
import math
import sys
from datetime import datetime
from pathlib import Path

BASE = Path(__file__).resolve().parents[2]
sys.path.insert(0,str(BASE/'scripts'))
import architecture
import shared

TOL = 1e-5


def numeric(node, values):
    if isinstance(node, ast.Constant) and isinstance(node.value,(float,int)):
        return node.value
    if isinstance(node, ast.Name) and node.id in values:
        return values[node.id]
    if isinstance(node,(ast.Tuple,ast.List)):
        return tuple(numeric(item,values) for item in node.elts)
    if isinstance(node,ast.UnaryOp) and isinstance(node.op,ast.USub):
        return -numeric(node.operand,values)
    if isinstance(node,ast.BinOp):
        a,b=numeric(node.left,values),numeric(node.right,values)
        if isinstance(node.op,ast.Add):return a+b
        if isinstance(node.op,ast.Sub):return a-b
        if isinstance(node.op,ast.Mult):return a*b
        if isinstance(node.op,ast.Div):return a/b
    raise ValueError('Unsupported placement expression: '+ast.dump(node))


def scene_placements():
    source=(BASE/'scripts/build.py').read_text(encoding='utf-8-sig')
    tree=ast.parse(source)
    function=next(n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name=='example_scene')
    z_assignment=next(n for n in function.body if isinstance(n,ast.Assign)
                      and any(isinstance(t,ast.Name) and t.id=='z' for t in n.targets))
    values={'z':numeric(z_assignment.value,{}),'x':0.0,'y':0.0}
    calls=[]
    for node in ast.walk(function):
        if not isinstance(node,ast.Call) or not isinstance(node.func,ast.Name) or node.func.id!='put':continue
        if not node.args or not isinstance(node.args[0],ast.Constant) or node.args[0].value not in ('A07','A08'):continue
        scale=next((k.value for k in node.keywords if k.arg=='scale'),None)
        calls.append({'asset_id':node.args[0].value,'source_line':node.lineno,
                      'location_at_common_xy_origin_m':numeric(node.args[1],values),
                      'scale':numeric(scale,values) if scale else (1,1,1)})
    return values['z'],calls


def world_points(obj):
    return [obj.matrix_world@v.co for v in obj.data.vertices]


def z_bounds(objects):
    z=[p.z for obj in objects if obj.type=='MESH' for p in world_points(obj)]
    return min(z),max(z)


def top_triangles(objects, top):
    triangles=[]
    for obj in objects:
        if obj.type!='MESH':continue
        obj.data.calc_loop_triangles()
        for tri in obj.data.loop_triangles:
            vertices=[obj.matrix_world@obj.data.vertices[i].co for i in tri.vertices]
            if all(abs(v.z-top)<=TOL for v in vertices):triangles.append(vertices)
    return triangles


def point_on_triangle_xy(point, triangle):
    a,b,c=triangle
    def cross(u,v):return u.x*v.y-u.y*v.x
    u,v,w=b-a,c-a,point-a
    denominator=cross(u,v)
    if abs(denominator)<1e-12:return False
    s,t=cross(w,v)/denominator,cross(u,w)/denominator
    return s>=-1e-7 and t>=-1e-7 and s+t<=1+1e-7


def support_footprint(supported, support):
    bottom=z_bounds(supported)[0]
    top=z_bounds(support)[1]
    feet=[p for obj in supported if obj.type=='MESH' for p in world_points(obj) if abs(p.z-bottom)<=TOL]
    surface=top_triangles(support,top)
    outside=[list(p) for p in feet if not any(point_on_triangle_xy(p,t) for t in surface)]
    return {'supported_bottom_z_m':bottom,'support_top_z_m':top,
            'vertical_gap_m':bottom-top,'bottom_vertices_checked':len(feet),
            'unsupported_bottom_vertices':outside,
            'pass':abs(bottom-top)<=TOL and not outside}


def named(code,prefix):
    return [o for o in shared.ASSETS[code]['objects'] if o.type=='MESH' and o.name.startswith(prefix)]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    architecture.build();shared.clean_geometry();bpy.context.view_layer.update()
    floor_z,calls=scene_placements()
    report={'test':'Source-generated column and wall-base contact measurements',
            'generated_at_local':datetime.now().astimezone().isoformat(),
            'blender_version':bpy.app.version_string,'source_generated':True,
            'delivery_blend_modified':False,'tolerance_m':TOL,
            'placement_source':'Live build.py example_scene AST; repeated X/Y column positions are translated together to (0,0) without changing contact',
            'floor_level_m':floor_z,'parsed_placement_call_sites':calls,
            'source_files':[{'path':str(p.relative_to(BASE)).replace('\\','/'),
                             'sha256':hashlib.sha256(p.read_bytes()).hexdigest()}
                            for p in (BASE/'scripts/architecture.py',BASE/'scripts/shared.py',BASE/'scripts/build.py',Path(__file__))],
            'column_contacts':[],'wall_contact_planes':[]}
    columns=[c for c in calls if c['asset_id']=='A07']
    bases=[c for c in calls if c['asset_id']=='A08']
    if not columns or len(columns)!=len(bases):raise RuntimeError('Column/base call sites do not pair')
    for index,(column,base) in enumerate(zip(columns,bases)):
        for code,placement in [('A07',column),('A08',base)]:
            root=shared.ASSETS[code]['root'];root.location=placement['location_at_common_xy_origin_m'];root.scale=placement['scale']
        bpy.context.view_layer.update()
        result=support_footprint(shared.ASSETS['A07']['objects'],shared.ASSETS['A08']['objects'])
        result['placement_call_pair']=index
        result['column_top_z_m']=z_bounds(shared.ASSETS['A07']['objects'])[1]
        report['column_contacts'].append(result)
    for code,footing_prefix,parts in [
        ('A01','Raised stone wall footing',['Timber upright','Warm lime plaster wall','Wall timber rail']),
        ('A02','Stone foundation',['Window jamb','Plaster apron']),
        ('A03','Door frame stone foot',['Door frame upright']),
        ('A06','Corner stone',['Corner upright','Corner wall'])]:
        top=z_bounds(named(code,footing_prefix))[1]
        for prefix in parts:
            items=named(code,prefix)
            # The lower of A01's two rails is the footing-contacting rail.
            if prefix=='Wall timber rail':items=[min(items,key=lambda o:z_bounds([o])[0])]
            for obj in items:
                bottom=z_bounds([obj])[0]
                report['wall_contact_planes'].append({'asset_id':code,'part':obj.name,
                    'stone_top_z_m':top,'part_bottom_z_m':bottom,'vertical_gap_m':bottom-top,
                    'pass':abs(bottom-top)<=TOL})
    report['corner_column_footprint']=support_footprint(named('A06','Corner upright'),named('A06','Corner stone'))
    report['pass']=all(r['pass'] for r in report['column_contacts']+report['wall_contact_planes']) and report['corner_column_footprint']['pass']
    report['scope_limit']='Measures named support planes and column bottom-vertex support on actual top-face triangles. Hidden construction joints and unrelated scene collisions are outside this focused check.'
    text=json.dumps(report,ensure_ascii=False,indent=2)
    (BASE/'qa/column_contact_audit.json').write_text(text,encoding='utf-8')
    Path(__file__).with_name('column_contact_audit.json').write_text(text,encoding='utf-8')
    print('COLUMN_CONTACT_AUDIT',report['pass'],'column_call_sites',len(columns),'wall_parts',len(report['wall_contact_planes']),flush=True)
    if not report['pass']:raise RuntimeError('Column/support contact measurement failed; inspect JSON')


if __name__=='__main__':main()
