"""Original Listening Rain Teahouse geometry helpers. Blender 5.x, metres."""
import bpy, bmesh, math, os
from math import pi, sin, cos
from mathutils import Vector
from pathlib import Path
BASE = Path(__file__).resolve().parents[1]
ASSETS = {}
CURRENT = None
FONT = None
PALETTE = {
 'wood':('#774C32',.68,0), 'darkwood':('#392B28',.72,0),
 'wood_light':('#B68855',.68,0), 'plaster':('#EFE5CE',.91,0),
 'tile':('#505F63',.79,0), 'stone':('#939C96',.9,0),
 'brick':('#B8B0A0',.92,0), 'celadon':('#79B8AC',.25,0),
 'porcelain':('#F3EAD8',.23,0), 'red':('#AF3C2F',.64,0),
 'brass':('#BB924C',.36,.65), 'ink':('#253A37',.78,0),
 'paper':('#F3D9A4',.83,0), 'bamboo':('#B5A66B',.76,0),
 'leaf':('#507D56',.86,0), 'tea':('#72402A',.33,0),
 'cloth':('#CCAF7C',.96,0), 'charcoal':('#252B2C',.95,0),
 'water':('#518D91',.17,.12),
 'steel':('#ACB6B6',.35,.7),
}
MATERIALS = {}
def srgb(v): return v/12.92 if v<.04045 else ((v+.055)/1.055)**2.4
def material(name):
    if isinstance(name,bpy.types.Material): return name
    if name in MATERIALS: return MATERIALS[name]
    h,rough,metal=PALETTE[name]
    rgb=tuple(srgb(int(h[i:i+2],16)/255) for i in (1,3,5))
    m=bpy.data.materials.new('TH_'+name); m.diffuse_color=(*rgb,1); m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF'); p.inputs['Base Color'].default_value=(*rgb,1)
    p.inputs['Roughness'].default_value=rough; p.inputs['Metallic'].default_value=metal
    MATERIALS[name]=m; return m
def asset(code,en,zh,category):
    global CURRENT
    c=bpy.data.collections.new(code+'_'+en.replace(' ','_')); bpy.context.scene.collection.children.link(c)
    r=bpy.data.objects.new(code+'_'+en.replace(' ','_'),None); c.objects.link(r)
    r['asset_id']=code; r['name_en']=en; r['name_zh']=zh; r['category']=category
    r['movable_parts']=''; r['units']='metres'; r['origin']='base centre / module anchor'
    CURRENT={'root':r,'collection':c,'objects':[r]}; ASSETS[code]=CURRENT
    return r
def attach(o,mat=None):
    for c in list(o.users_collection): c.objects.unlink(o)
    CURRENT['collection'].objects.link(o); o.parent=CURRENT['root']; CURRENT['objects'].append(o)
    if mat is not None and hasattr(o.data,'materials'): o.data.materials.append(material(mat))
    return o
def apply_transform(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
def cube(name,loc,size,mat,bevel=.01):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc); o=bpy.context.object; o.name=name; o.dimensions=size
    apply_transform(o); attach(o,mat)
    if bevel:
        mod=o.modifiers.new('Softened crafted edge','BEVEL'); mod.width=min(bevel,min(size)*.22); mod.segments=1
        bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier=mod.name)
    return o
def cyl(name,loc,radius,depth,mat,vertices=16,rotation=None):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=radius,depth=depth,end_fill_type='NGON',location=loc)
    o=bpy.context.object; o.name=name
    if rotation is not None:o.rotation_euler=rotation
    return attach(o,mat)
def mesh(name,verts,faces,mat):
    me=bpy.data.meshes.new(name); me.from_pydata(verts,[],faces); me.update()
    o=bpy.data.objects.new(name,me); return attach(o,mat)
def lathe(name,profile,mat,loc=(0,0,0),segments=20):
    vs=[]; rings=[]
    for r,z in profile:
        if abs(r)<1e-8:
            rings.append([len(vs)]); vs.append((loc[0],loc[1],loc[2]+z))
        else:
            ring=[]
            for j in range(segments):
                a=2*pi*j/segments;ring.append(len(vs));vs.append((loc[0]+r*cos(a),loc[1]+r*sin(a),loc[2]+z))
            rings.append(ring)
    fs=[]
    for a,b in zip(rings,rings[1:]):
        for j in range(segments):
            k=(j+1)%segments
            if len(a)==1 and len(b)>1:fs.append((a[0],b[k],b[j]))
            elif len(b)==1 and len(a)>1:fs.append((a[j],a[k],b[0]))
            elif len(a)>1 and len(b)>1:fs.append((a[j],a[k],b[k],b[j]))
    return mesh(name,vs,fs,mat)
def tube(name,points,radius,mat,cyclic=False):
    cu=bpy.data.curves.new(name,'CURVE');cu.dimensions='3D';cu.resolution_u=1
    sp=cu.splines.new('POLY');sp.points.add(len(points)-1)
    for p,co in zip(sp.points,points):p.co=(*co,1)
    sp.use_cyclic_u=cyclic;cu.bevel_depth=radius;cu.bevel_resolution=0;cu.resolution_u=1;cu.use_fill_caps=True
    o=bpy.data.objects.new(name,cu);attach(o,mat)
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.object.convert(target='MESH');return bpy.context.object
def beam(name,a,b,width,mat):
    va,vb=Vector(a),Vector(b);d=vb-va
    o=cube(name,(va+vb)*.5,(width,width,d.length),mat,min(width*.12,.01))
    o.rotation_euler=d.to_track_quat('Z','Y').to_euler();return o
def pivot(name,loc):
    o=bpy.data.objects.new(name,None);o.location=loc;return attach(o)
def reparent(o,p):
    bpy.context.view_layer.update();m=o.matrix_world.copy();o.parent=p;o.matrix_world=m;return o
def text(name,body,loc,size,mat,rotation=(pi/2,0,0),align='CENTER'):
    global FONT
    if FONT is None:
        fontpath=BASE/'source_dependencies'/'NotoSansCJKsc-Regular.otf'
        if not fontpath.exists():raise RuntimeError('OFL CJK font missing; acquire source dependency first')
        FONT=bpy.data.fonts.load(str(fontpath))
    cu=bpy.data.curves.new(name,'FONT');cu.body=body;cu.font=FONT;cu.size=size*3.08
    cu.align_x=align;cu.align_y='CENTER';cu.space_line=1.12;cu.extrude=.0006;cu.resolution_u=1
    o=bpy.data.objects.new(name,cu);o.location=loc;o.rotation_euler=rotation;attach(o,mat)
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.object.convert(target='MESH');return bpy.context.object
def clean_geometry():
    for a in ASSETS.values():
        for o in a['objects']:
            if o.type!='MESH':continue
            bm=bmesh.new();bm.from_mesh(o.data)
            bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=0.000001)
            bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free();o.data.update()
            if not o.data.uv_layers:
                uv=o.data.uv_layers.new(name='Planar_Base')
                for p in o.data.polygons:
                    axis=max(range(3),key=lambda i:abs(p.normal[i])); axes=[i for i in range(3) if i!=axis]
                    for li in p.loop_indices:
                        co=o.data.vertices[o.data.loops[li].vertex_index].co;uv.data[li].uv=(co[axes[0]],co[axes[1]])
