"""Rebuild source, exports and previews. Run with Blender --background --python."""
import bpy, sys, math, json, csv, time, os
from pathlib import Path
from mathutils import Vector
sys.path.insert(0,str(Path(__file__).resolve().parent))
import shared as S
from shared import BASE, ASSETS
ARGS=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
START=time.time()
def collection(name,scene):
    c=bpy.data.collections.new(name);scene.collection.children.link(c);return c
def activate(scene):bpy.context.window.scene=scene
def members(root):return [root]+list(root.children_recursive)
def select(objects):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.hide_set(False);o.select_set(True)
    if objects:bpy.context.view_layer.objects.active=objects[0]
def clone(code,loc=(0,0,0),rz=0,scale=(1,1,1),group=None,label=''):
    src=ASSETS[code]; mapping={}
    for o in src['objects']:
        n=o.copy();n.data=o.data;group.objects.link(n);mapping[o]=n
        n.name=(label or code)+'__'+o.name
    for o,n in mapping.items():
        if o.parent:n.parent=mapping.get(o.parent)
    r=mapping[src['root']];r.location=loc;r.rotation_euler.z=rz;r.scale=scale
    return r
def camera(scene,name,loc,target,lens=48,ortho=None):
    d=bpy.data.cameras.new(name);o=bpy.data.objects.new(name,d);scene.collection.objects.link(o)
    o.location=loc;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
    d.lens=lens;d.clip_end=200
    if ortho:d.type='ORTHO';d.ortho_scale=ortho
    scene.camera=o;return o
def area(scene,name,loc,target,power,color,size):
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.color=color;d.shape='DISK';d.size=size
    o=bpy.data.objects.new(name,d);scene.collection.objects.link(o);o.location=loc
    o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();return o
def setup(scene):
    scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
    try:
        pref=bpy.context.preferences.addons['cycles'].preferences;pref.compute_device_type='CUDA';pref.get_devices()
        for dev in pref.devices:dev.use=(dev.type=='CUDA')
        scene.cycles.device='GPU'
    except Exception:scene.cycles.device='CPU'
    scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG'
    scene.view_settings.view_transform='AgX'
    scene.world=bpy.data.worlds.new(scene.name+'_Sky');scene.world.use_nodes=True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.65,.73,.76,1)
    scene.world.node_tree.nodes['Background'].inputs[1].default_value=.45
def render(scene,path,cam,w=1600,h=1200,output_dir=None):
    activate(scene);scene.camera=cam;scene.render.resolution_x=w;scene.render.resolution_y=h
    destination=output_dir or BASE/'previews';destination.mkdir(parents=True,exist_ok=True)
    scene.render.filepath=str(destination/path);bpy.ops.render.render(write_still=True)
    print('RENDER_OK',path,flush=True)
def bounds(objects):
    bpy.context.view_layer.update();vs=[o.matrix_world@Vector(p) for o in objects if o.type=='MESH' for p in o.bound_box]
    lo=[min(v[i] for v in vs) for i in range(3)];hi=[max(v[i] for v in vs) for i in range(3)]
    return lo,hi
def export_glb(path,objects):
    select(objects);bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,use_active_scene=True,export_apply=True,export_texcoords=True,export_normals=True,export_materials='EXPORT',export_cameras=False,export_lights=False)
def source_assets():
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    catalog=bpy.context.scene;catalog.name='01_Asset_Library';setup(catalog)
    import architecture,tea_backroom,furniture_decor
    architecture.build();tea_backroom.build();furniture_decor.build();S.clean_geometry()
    # Join static components by their parent. Retain independent movable pivots.
    for code,a in ASSETS.items():
        byparent={}
        for o in a['objects']:
            if o.type=='MESH':byparent.setdefault(o.parent,[]).append(o)
        for parent,obs in byparent.items():
            if len(obs)>1:
                select(obs);bpy.ops.object.join();bpy.context.object.name=code+'_'+('Body' if parent==a['root'] else parent.name+'_Mesh')
        a['objects']=members(a['root'])
    assert len(ASSETS)==77, f'Expected 77 assets, found {len(ASSETS)}'
    return catalog
def export_assets(catalog):
    activate(catalog);rows=[];audit=[]
    for code,a in sorted(ASSETS.items()):
        r=a['root'];obs=a['objects'];lo,hi=bounds(obs);tri=0;mats=set();bad=0;nonman=0;uv=0
        for o in obs:
            if o.type!='MESH':continue
            o.data.calc_loop_triangles();tri+=len(o.data.loop_triangles)
            mats.update(m.name for m in o.data.materials if m);uv+=bool(o.data.uv_layers)
            bad+=sum(1 for p in o.data.polygons if p.area<1e-12)
            import bmesh
            bm=bmesh.new();bm.from_mesh(o.data);nonman+=sum(1 for e in bm.edges if not e.is_manifold);bm.free()
        stem=code+'_'+r['name_en'].replace(' ','_').replace('/','_')
        formats=[]
        export_glb(BASE/'exports'/'glb'/(stem+'.glb'),obs);formats.append('GLB')
        if '--glb-only' not in ARGS:
            select(obs)
            try:
                bpy.ops.export_scene.fbx(filepath=str(BASE/'exports'/'fbx'/(stem+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,axis_forward='-Z',axis_up='Y',bake_anim=False,add_leaf_bones=False)
                formats.append('FBX')
            except Exception as exc:print('FBX_FAILED',code,str(exc))
            try:
                bpy.ops.wm.obj_export(filepath=str(BASE/'exports'/'obj'/(stem+'.obj')),export_selected_objects=True,forward_axis='NEGATIVE_Z',up_axis='Y',export_materials=True,export_triangulated_mesh=True)
                formats.append('OBJ')
            except Exception as exc:print('OBJ_FAILED',code,str(exc))
        row={'id':code,'name_en':r['name_en'],'name_zh':r['name_zh'],'category':r['category'],'formats':';'.join(formats),'file_stem':stem,'dimensions_m':[round(hi[i]-lo[i],5) for i in range(3)],'bounds_min_m':[round(v,5) for v in lo],'bounds_max_m':[round(v,5) for v in hi],'triangles':tri,'material_count':len(mats),'materials':sorted(mats),'movable_parts':r.get('movable_parts',''),'origin':r['origin']}
        rows.append(row);audit.append({'id':code,'degenerate_faces':bad,'nonmanifold_edges':nonman,'mesh_objects':sum(o.type=='MESH' for o in obs),'uv_objects':uv,'negative_scale_objects':sum(any(v<0 for v in o.scale) for o in obs),'external_texture_dependencies':0})
        print('ASSET_EXPORTED',code,tri,flush=True)
    (BASE/'asset_manifest.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2),encoding='utf-8')
    with (BASE/'asset_manifest.csv').open('w',newline='',encoding='utf-8-sig') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
    (BASE/'qa'/'geometry_audit.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
    return rows
def example_scene():
    scene=bpy.data.scenes.new('02_Teahouse_Example');activate(scene);setup(scene)
    groups={n:collection(n,scene) for n in ['Floor','Walls_Front','Walls_Back','Walls_Left','Walls_Right','Structure','Roof_HIDE_FOR_INTERIOR','Ceiling_HIDE_FOR_INTERIOR','Furniture','Tea_Service','Decor','Backroom']}
    def put(code,loc=(0,0,0),rz=0,scale=(1,1,1),g='Furniture',label=''):
        return clone(code,loc,rz,scale,groups[g],label)
    def scene_box(name,loc,size,mat,g='Structure'):
        bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name='Assembly_'+name;o.dimensions=size
        for c in list(o.users_collection):c.objects.unlink(o)
        groups[g].objects.link(o);o.data.materials.append(S.material(mat));return o
    z=.12
    # Foundation supports the wall and pedestal footprints without stretching
    # the brick joints vertically. Side bands meet, rather than overlap, tiles.
    scene_box('Foundation_Core',(0,0,-.15),(8,10,.30),'stone','Floor')
    for side in [-1,1]:
        scene_box('Foundation_Front_Back',(0,side*5.12,-.09),(8.48,.24,.42),'stone','Floor')
        scene_box('Foundation_Side',(side*4.12,0,-.09),(.24,10,.42),'stone','Floor')
    for x in [-3,-1,1,3]:
        for y in [-4,-2,0,2,4]:put('A13',(x,y,0),g='Floor')
    for x in [-3,-1,1,3]:put('A02' if abs(x)==3 else 'A01',(x,5,z),g='Walls_Back')
    for y in [-4,-2,0,2,4]:
        put('A02' if y in [-2,2] else 'A01',(-4,y,z),math.pi/2,g='Walls_Left')
        put('A02' if y in [-2,2] else 'A01',(4,y,z),math.pi/2,g='Walls_Right')
    for x in [-3,3]:put('A02',(x,-5,z),g='Walls_Front')
    # Main entrance is two metres wide, with flanking half-width panels.
    put('A03',(0,-5,z),g='Walls_Front');doors=put('A04',(0,-5,z),g='Walls_Front')
    for p in doors.children_recursive:
        if p.type=='EMPTY' and ('hinge' in p.name.lower() or 'pivot' in p.name.lower()):p.rotation_euler.z=math.radians(68 if p.location.x<0 else -68)
    for x in [-1.5,1.5]:put('A01',(x,-5,z),scale=(.5,1,1),g='Walls_Front')
    put('A20',(0,-5.21,z),g='Structure');put('A19',(0,-5.41,-.3),scale=(1,1,.42/.45),g='Structure')
    for x in [-4,-2,0,2,4]:
        for y in [-5,5]:
            if x==0 and y==-5:continue
            put('A07',(x,y,z+.34),scale=(1,1,2.68/3.02),g='Structure');put('A08',(x,y,z),g='Structure')
    for x in [-4,4]:
        for y in [-1,3]:
            put('A07',(x,y,z+.34),scale=(1,1,2.68/3.02),g='Structure');put('A08',(x,y,z),g='Structure')
    for y in [-5,5]:
        for x in [-3,-1,1,3]:put('A09',(x,y,2.94),g='Structure')
    for x in [-4,4]:
        for y in [-4,-2,0,2,4]:
            put('A09',(x,y,2.94),math.pi/2,g='Structure')
            put('A09',(x,y,3.2),math.pi/2,g='Roof_HIDE_FOR_INTERIOR')
    for x in [-3,-1,1,3]:
        for y in [-4,-2,0,2,4]:put('A15',(x,y,3.12),g='Ceiling_HIDE_FOR_INTERIOR')
    for y in [-4.4,-2.2,0,2.2,4.4]:
        put('A16',(0,y,3.34),math.pi/2,scale=(1.1,4.5/2.6,1.6),g='Roof_HIDE_FOR_INTERIOR')
        put('A16',(0,y,3.34),-math.pi/2,scale=(1.1,4.5/2.6,1.6),g='Roof_HIDE_FOR_INTERIOR')
        put('A18',(0,y,5.43),math.pi/2,scale=(1.1,1,1),g='Roof_HIDE_FOR_INTERIOR')
    # Gable end infills are scene assembly geometry, not counted catalog assets.
    for y in [-5,5]:
        profile=[(-4,3.12),(4,3.12)]+[(x,3.34+1.6*(.06+1.24*((2.6-abs(x)*2.6/4.5)/2.6)**1.12-.095)+.022) for x in [4-i*.5 for i in range(17)]]
        n=len(profile);verts=[(x,yy,zz) for yy in [y-.08,y+.08] for x,zz in profile]
        faces=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        me=bpy.data.meshes.new('Gable_Infill');me.from_pydata(verts,[],faces)
        import bmesh
        bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
        me.update()
        # Basic face-planar UV0 for the scene-only infills. Units stay in metres;
        # this is not a packed atlas or a unique lightmap unwrap.
        uv=me.uv_layers.new(name='Planar_Base')
        for polygon in me.polygons:
            dominant=max(range(3),key=lambda axis:abs(polygon.normal[axis]))
            axes=[axis for axis in range(3) if axis!=dominant]
            for loop_index in polygon.loop_indices:
                co=me.vertices[me.loops[loop_index].vertex_index].co
                uv.data[loop_index].uv=(co[axes[0]],co[axes[1]])
        o=bpy.data.objects.new('Scene_Only_Gable',me);groups['Roof_HIDE_FOR_INTERIOR'].objects.link(o);me.materials.append(S.material('plaster'))
    # Four distinct seating groups; centre aisle remains clear.
    seatgroups=[('B01',(-2.3,-2.6,z)),('B01',(-2.3,.25,z)),('B02',(2,-2.7,z)),('B03',(-2.0,2.8,z))]
    for idx,(code,loc) in enumerate(seatgroups):
        put(code,loc,label='Seating_'+str(idx+1))
        x,y,_=loc
        for dx,dy,rot in [(0,-.95,math.pi),(0,.95,0)]:
            put('B06' if idx==0 else 'B05',(x+dx,y+dy,z),rot)
        if idx==2:
            for dx,rot in [(-.95,-math.pi/2),(.95,math.pi/2)]:put('B05',(x+dx,y,z),rot)
        if idx==3:put('B04',(x-1.10,y,z),math.pi/2)
        tz=z+{'B01':.767,'B02':.769,'B03':.767}[code]
        put('C09',(x,y,tz),scale=(1.6,1.6,1),g='Tea_Service');put('C01',(x-.13,y+.065,tz+.033),g='Tea_Service')
        put('C03',(x+.17,y+.065,tz+.033),g='Tea_Service')
        for dx in [-.17,.17]:put('C06',(x+dx,y-.13,tz+.033),g='Tea_Service')
        put('E04',(x+.32,y+.31,tz),g='Tea_Service')
        if idx==0:put('D11',(x-.18,y+.34,tz),scale=(.85,.85,.85),g='Tea_Service')
        if idx==3:put('D11',(x-.64,y+.20,tz),g='Tea_Service')
    put('B07',(1.925,1.55,z),scale=(.925,1,1));put('B08',(3.35,1.75,z))
    put('B10',(2.7,4.5,z));put('B11',(1.35,4.55,z));put('B09',(2.5,4.82,2.0))
    put('B12',(-3.05,4.37,z));put('A05',(.55,3.0,z),math.pi/2,g='Backroom')
    put('D07',(2.45,3.20,z),g='Backroom');put('D04',(3.45,2.55,z),g='Backroom')
    put('D05',(3.5,3.6,z),g='Backroom');put('D03',(3.55,4.5,z),g='Backroom')
    put('D02',(1.15,2.35,z),g='Backroom');put('D01',(1.15,2.35,z+.231),g='Backroom')
    for code,x,y in [('D06',2.83,3.14),('D08',2.20,3.15)]:put(code,(x,y,z+.878),g='Backroom')
    put('D10',(1.35,4.5,z+.863),g='Backroom')
    put('D09',(2.20,3.16,z+.902),math.pi/8,g='Backroom')
    # Full gongfu service on the customer counter.
    cz=z+1.05
    put('C09',(1.85,1.55,cz),scale=(1.9,1.7,1),g='Tea_Service')
    for code,x,y,zz in [('C02',1.61,1.63,cz+.033),('C01',1.89,1.63,cz+.033),('C03',2.16,1.63,cz+.033),('C05',1.24,1.54,cz),('C04',1.24,1.54,cz+.076),('C10',2.53,1.72,cz),('C11',2.39,1.36,cz),('C12',2.50,1.48,cz),('C13',2.72,1.41,cz),('C14',2.74,1.73,cz),('C16',1.07,1.57,cz),('C15',3.55,1.50,cz),('C07',3.12,2.04,cz),('E11',3.11,1.55,cz)]:put(code,(x,y,zz),g='Tea_Service')
    for x in [1.66,1.85,2.04]:put('C08',(x,1.41,cz+.033),g='Tea_Service');put('C06',(x,1.41,cz+.04),g='Tea_Service')
    for x in [2.1,2.3,2.5,2.7,2.9]:put('C10',(x,4.76,2.1175),g='Tea_Service')
    for x in [2.3,2.6,2.9]:put('C10',(x,4.49,z+1.4525),g='Tea_Service')
    put('E01',(0,-5.18,2.55),g='Decor');put('E02',(3.55,-5.22,1.18),g='Decor')
    put('E10',(0,-5.145,.52),g='Decor');put('E03',(1.88,-5.72,-.3),-.15,g='Decor')
    for x in [-1.45,1.45]:
        put('E05',(x,-5.47,2.47),g='Decor')
        scene_box('Lantern_Bracket',(x,-5.26,3.40),(.045,.5,.045),'darkwood','Decor')
        scene_box('Lantern_Hook',(x,-5.47,3.2925),(.016,.016,.215),'brass','Decor')
    for x,y in [(-2.4,-1.1),(2.3,-1.2),(-2.2,1.8)]:put('E06',(x,y,2.3),g='Decor')
    put('E07',(-3.86,.4,1.8),math.pi/2,g='Decor');put('E08',(-3.5,4.8,1.1),g='Decor')
    put('E09',(-3.88,1.6,1.05),math.pi/2,g='Decor');put('E12',(2.70,1.22,cz-.68146),g='Decor')
    put('E13',(-2.57,2.65,z+.767),g='Decor');put('E14',(-1.45,2.8,z+.767),g='Decor')
    put('E15',(-3.3,3.9,z),g='Decor');put('E16',(-3.33,-4.35,z),g='Decor')
    put('E17',(-4.72,-4.7,-.3),g='Decor');put('E16',(4.72,-4.7,-.3),g='Decor')
    for name,c in groups.items():
        parent=bpy.data.objects.new(name,None);c.objects.link(parent)
        for o in list(c.objects):
            if o is not parent and o.parent is None:o.parent=parent
    area(scene,'Daylight',(0,-7,10),(0,0,0),2200,(1,.89,.70),8)
    area(scene,'Window fill',(-6,0,6),(0,0,1),1800,(.79,.9,1),7)
    area(scene,'Interior softbox',(0,1,5),(0,1,0),1000,(1,.82,.6),6)
    area(scene,'Rear bounce',(2,5,5),(0,0,1),1000,(1,.93,.81),5)
    exterior=camera(scene,'Camera_Exterior',(13,-18,11),(0,0,1.6),ortho=18.8)
    interior=camera(scene,'Camera_Interior',(9,-13,9),(0,0,1),ortho=14.2)
    detail=camera(scene,'Camera_Tea_Detail',(3.6,-.7,2.5),(1.95,1.55,1.22),lens=57)
    top=camera(scene,'Camera_Layout',(0,-.001,17),(0,0,0),ortho=12.3)
    eye=camera(scene,'Camera_Inside_Eye_Level',(2.8,-4.3,2.0),(-.5,1.7,1.25),lens=25)
    foot=camera(scene,'Camera_Column_Base_Revision',(-.85,-6.6,1.03),(-2,-5,.36),lens=63)
    door=camera(scene,'Camera_Door_Revision',(1.05,-5.9,1.3),(-.44,-4.36,.98),lens=75)
    stool=camera(scene,'Camera_Stool_Revision',(3.5,-4.1,.83),(2,-3.65,.38),lens=60)
    return scene,groups,{'exterior':exterior,'interior':interior,'detail':detail,'top':top,'eye':eye,'foot':foot,'door':door,'stool':stool}
def presentation_ground(scene):
    activate(scene);bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.3));o=bpy.context.object;o.name='RENDER_ONLY_Backdrop'
    o.data.materials.append(S.material('brick'));return o
def render_example(scene,g,cams):
    activate(scene);ground=presentation_ground(scene)
    render(scene,'01_exterior.png',cams['exterior'],1800,1400)
    render(scene,'cover_1260x1000.png',cams['exterior'],1260,1000,output_dir=BASE/'Upload')
    render(scene,'09_column_base_revision.png',cams['foot'],1600,1100)
    render(scene,'10_door_pull_revision.png',cams['door'],1600,1100)
    for n in ['Roof_HIDE_FOR_INTERIOR','Ceiling_HIDE_FOR_INTERIOR','Walls_Front','Walls_Right']:g[n].hide_render=True
    render(scene,'02_interior.png',cams['interior'],1800,1400)
    render(scene,'03_counter_detail.png',cams['detail'],1800,1200)
    render(scene,'11_stool_revision.png',cams['stool'],1600,1100)
    g['Walls_Front'].hide_render=False;g['Walls_Right'].hide_render=False
    render(scene,'08_inside_eye_level.png',cams['eye'],1800,1200)
    render(scene,'04_top_layout.png',cams['top'],1500,1700)
    for n in ['Roof_HIDE_FOR_INTERIOR','Ceiling_HIDE_FOR_INTERIOR']:g[n].hide_render=False
    bpy.data.objects.remove(ground,do_unlink=True)
def library_layout(catalog,rows):
    activate(catalog)
    for i,row in enumerate(rows):
        code=row['id'];r=ASSETS[code]['root'];r.location=((i%11)*3.4,(i//11)*4.0,0)
    bpy.context.view_layer.update()
def overview(rows):
    scene=bpy.data.scenes.new('03_Asset_Overview');activate(scene);setup(scene)
    g=collection('Catalog Display',scene)
    # Display only: each model independently normalized; exports stay at real scale.
    for i,row in enumerate(rows):
        d=row['dimensions_m'];s=min(2.15/max(d[0],d[1],.001),1.8/max(d[2],.001))
        x=(i%11)*2.85;y=-(i//11)*3.05
        lo=row['bounds_min_m'];hi=row['bounds_max_m'];cx=(lo[0]+hi[0])*.5;cy=(lo[1]+hi[1])*.5
        r=clone(row['id'],(x-s*cx,y-s*cy,-s*lo[2]),scale=(s,s,s),group=g)
        cu=bpy.data.curves.new('Label_'+row['id'],'FONT');cu.body=row['id']+'  '+row['name_en'];cu.align_x='CENTER';cu.size=.15
        o=bpy.data.objects.new('Label_'+row['id'],cu);g.objects.link(o);o.location=(x,y-1.08,.03);o.data.materials.append(S.material('ink'))
    area(scene,'Catalog key',(9,-7,18),(12,-8,0),3500,(1,.9,.75),15)
    area(scene,'Catalog fill',(25,-10,12),(12,-8,0),2200,(.8,.9,1),12)
    cam=camera(scene,'Catalog_Camera',(14.25,-27,30),(14.25,-9,0),ortho=34)
    ground=presentation_ground(scene);ground.location.z=-.04
    render(scene,'00_asset_overview.png',cam,3300,2400)
    return scene
def main():
    catalog=source_assets();print('MODELING_OK',len(ASSETS),flush=True)
    rows=export_assets(catalog)
    scene,g,cams=example_scene();activate(scene)
    objects=[o for c in g.values() for o in c.objects]
    export_glb(BASE/'exports'/'Chinese_Teahouse_Example.glb',objects)
    # Also provide ready-cut roofless version for top-down projects.
    cut=[o for name,c in g.items() if name not in ['Roof_HIDE_FOR_INTERIOR','Ceiling_HIDE_FOR_INTERIOR'] for o in c.objects]
    export_glb(BASE/'exports'/'Chinese_Teahouse_Interior.glb',cut)
    if '--skip-render' not in ARGS:render_example(scene,g,cams);overview(rows)
    library_layout(catalog,rows);activate(scene);scene.camera=cams['exterior']
    for n in ['Roof_HIDE_FOR_INTERIOR','Ceiling_HIDE_FOR_INTERIOR']:g[n].hide_viewport=False;g[n].hide_render=False
    for mat in list(bpy.data.materials):
        if mat.users==0:bpy.data.materials.remove(mat)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Chinese_Teahouse.blend'))
    info={'asset_count':len(rows),'unique_asset_triangles':sum(r['triangles'] for r in rows),'materials':len(S.MATERIALS),'texture_images':0,'scene_mesh_objects':sum(o.type=='MESH' for o in objects),'scene_triangles':sum(len(o.data.loop_triangles) for o in objects if o.type=='MESH'),'elapsed_seconds':round(time.time()-START,1),'blender_version':bpy.app.version_string}
    (BASE/'qa'/'build_summary.json').write_text(json.dumps(info,indent=2),encoding='utf-8');print('BUILD_COMPLETE',info,flush=True)
if __name__=='__main__':main()
