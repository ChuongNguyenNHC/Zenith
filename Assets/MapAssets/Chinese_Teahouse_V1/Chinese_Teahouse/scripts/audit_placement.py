"""Read-only world-vertex placement audit of the saved example scene.

Run: blender --background Chinese_Teahouse.blend --python scripts/audit_placement.py
Writes only qa/revision_placement_audit.json. AABB candidates are not treated as
collisions. BVH crossings and point-in-solid depths are evidence for review,
not an assertion that all joined/contacting parts are errors.
"""
import bpy, json, math, hashlib, datetime
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

BASE=Path(__file__).resolve().parents[1]
OUT=BASE/'qa'/'revision_placement_audit.json'
SCENE=bpy.data.scenes['02_Teahouse_Example']
bpy.context.window.scene=SCENE
bpy.context.view_layer.update()
DG=bpy.context.evaluated_depsgraph_get()
EPS=0.00001

def vec(v): return [round(float(x),6) for x in v]

def geometry(root):
    verts=[]; faces=[]
    for obj in [root]+list(root.children_recursive):
        if obj.type!='MESH':continue
        ev=obj.evaluated_get(DG); me=ev.to_mesh(); me.calc_loop_triangles()
        off=len(verts); verts.extend(ev.matrix_world@v.co for v in me.vertices)
        faces.extend(tuple(off+i for i in t.vertices) for t in me.loop_triangles)
        ev.to_mesh_clear()
    lo=Vector(tuple(min(p[i] for p in verts) for i in range(3)))
    hi=Vector(tuple(max(p[i] for p in verts) for i in range(3)))
    return {'root':root,'name':root.name,'id':root['asset_id'],
            'verts':verts,'faces':faces,'lo':lo,'hi':hi,
            'bvh':BVHTree.FromPolygons(verts,faces,all_triangles=True),
            'collection':','.join(c.name for c in root.users_collection)}

def inside(p,item):
    # Three skewed rays avoid horizontal faces and welded tessellation seams.
    votes=0
    for direction in (Vector((.937,.213,.274)).normalized(),
                      Vector((-.181,.964,.196)).normalized(),
                      Vector((.151,-.232,.961)).normalized()):
        origin=p+direction*0.0000004; count=0
        for _ in range(100):
            pos,normal,face,distance=item['bvh'].ray_cast(origin,direction,30.0)
            if pos is None:break
            count+=1;origin=pos+direction*0.000003
        votes+=count%2
    return votes>=2

def deep_points(first,second):
    # Exact transformed mesh vertices only; never use rotated bound_box corners.
    candidates=[]
    for p in first['verts']:
        if any(p[k]<=second['lo'][k]+EPS or p[k]>=second['hi'][k]-EPS for k in range(3)):
            continue
        nearest,normal,index,distance=second['bvh'].find_nearest(p)
        if distance is None or distance<0.001:continue
        if inside(p,second):candidates.append((distance,p))
    candidates.sort(key=lambda x:x[0],reverse=True)
    # Deduplicate coincident hard-edge vertices.
    unique={}
    for depth,p in candidates:
        key=tuple(round(c,5) for c in p)
        if key not in unique:unique[key]=(depth,p)
    vals=list(unique.values())
    return {'vertices_inside_beyond_1mm':len(vals),
            'maximum_surface_depth_m':round(vals[0][0],6) if vals else 0,
            'deepest_world_points':[{'depth_m':round(d,6),'point_m':vec(p)} for d,p in vals[:6]]}

def relation(a,b):
    ids={a['id'],b['id']}
    if ids=={'C06','C08'}:return 'expected cup resting within saucer; inspect only if deep wall penetration'
    if ids=={'C04','C05'}:return 'expected strainer supported in stand ring'
    if ids=={'D01','D02'}:return 'expected kettle supported on brazier grate'
    if ids=={'D08','D09'}:return 'expected cleaver resting on cutting board'
    if 'C09' in ids and bool(ids & {'C01','C02','C03','C06','C08'}):
        return 'expected tray-floor contact, but raised rail penetration is not expected'
    furniture=ids & {'B01','B02','B03','B07','B08','B09','B10','B11','D07'}
    props=ids & {f'C{i:02d}' for i in range(1,17)} | ids & {'D06','D08','D09','D10','D11','E04','E11','E13','E14'}
    if furniture and props:return 'expected furniture-top support; assess gap or surface penetration'
    return 'independent objects: review confirmed deep penetration as potentially unintended'

items=[geometry(o) for o in SCENE.objects if o.type=='EMPTY' and o.get('asset_id')]
relevant=[a for a in items if a['id'][0] in 'BCDE' or a['id'] in {'A04','A05'}]
records=[]; crossing_records=[]
for a in relevant:
    records.append({'name':a['name'],'id':a['id'],'collection':a['collection'],
       'root_world_position_m':vec(a['root'].matrix_world.translation),
       'world_vertex_bounds_min_m':vec(a['lo']), 'world_vertex_bounds_max_m':vec(a['hi'])})
for i,a in enumerate(relevant):
    for b in relevant[i+1:]:
        overlap=[min(a['hi'][k],b['hi'][k])-max(a['lo'][k],b['lo'][k]) for k in range(3)]
        if min(overlap)<-0.0001:continue
        if a['id'][0]=='E' and b['id'][0]=='E' and min(a['lo'].z,b['lo'].z)>2.2:continue
        pairs=a['bvh'].overlap(b['bvh'])
        if not pairs:continue
        ap=deep_points(a,b);bp=deep_points(b,a)
        crossing_records.append({'a':a['name'],'b':b['name'],'a_id':a['id'],'b_id':b['id'],
            'semantic_relation':relation(a,b),'aabb_overlap_extent_m':vec(overlap),
            'aabb_overlap_min_m':vec([max(a['lo'][k],b['lo'][k]) for k in range(3)]),
            'aabb_overlap_max_m':vec([min(a['hi'][k],b['hi'][k]) for k in range(3)]),
            'surface_triangle_crossings':len(pairs),'a_vertices_in_b':ap,'b_vertices_in_a':bp,
            'has_depth_above_1mm':bool(ap['vertices_inside_beyond_1mm'] or bp['vertices_inside_beyond_1mm'])})

# Rays beneath real base vertices detect unsupported feet and desktop objects.
# Wall-mounted shelves, hanging decor, and intended outdoors ground are excluded.
support_records=[]
support_ids={'B01','B02','B03','B07','B08','B09','B10','B11','D07','D08','D02','C09','C08','C05','A13'}
for a in relevant:
    if not (a['id'][0] in 'BCD' or a['id'] in {'E04','E11','E13','E14','E15','E16'}):continue
    if a['id']=='B09':continue
    if abs(a['root'].matrix_world.translation.x)>4.05:continue
    base=[p for p in a['verts'] if p.z<a['lo'].z+.0001]
    if not base:continue
    gaps=[];support_names=set()
    for p in base:
        nearest_gap=None; nearest_support=None
        for b in items:
            if b is a or b['id'] not in support_ids:continue
            if not(b['lo'].x-.001<=p.x<=b['hi'].x+.001 and b['lo'].y-.001<=p.y<=b['hi'].y+.001):continue
            pos,normal,face,distance=b['bvh'].ray_cast(p+Vector((0,0,.00005)),Vector((0,0,-1)),5)
            if pos is not None:
                gap=p.z-pos.z
                if nearest_gap is None or gap<nearest_gap:
                    nearest_gap=gap;nearest_support=b['name']
        if nearest_gap is not None:gaps.append(nearest_gap);support_names.add(nearest_support)
    if gaps:
        minimum=min(gaps); maximum=max(gaps)
        if minimum>.003:
            support_records.append({'name':a['name'],'id':a['id'],'base_z_m':round(a['lo'].z,6),
                'minimum_downward_support_gap_m':round(minimum,6),
                'maximum_downward_support_gap_m':round(maximum,6),
                'support_objects':sorted(support_names),
                'interpretation':'all tested base vertices are above their closest support; manual review required'})

report={'source_blend':bpy.data.filepath,'source_blend_sha256':hashlib.sha256(Path(bpy.data.filepath).read_bytes()).hexdigest(),
        'audited_utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),
        'audit_scope':'Static inter-asset placement of furniture, teaware, backroom items and decor, plus the entrance door and moon partition. Architectural assembly and moving-part swept volumes are separate checks.',
        'scene':SCENE.name,'method':'world transformed evaluated vertices; actual mesh triangle BVH intersection; 3-direction parity solid test with 1 mm threshold; downward base-vertex support rays',
        'limitations':['Joined, intersecting assembly shells can make parity tests ambiguous at intentional joints.',
                      'Surface intersections and AABB overlap alone are not automatically defects.',
                      'Support-ray misses can indicate overhang; only a positive minimum gap is reported.',
                      'This is a read-only geometric and semantic placement audit; visual acceptance and engine validation are separate.'],
        'objects':records,'surface_crossing_candidates':crossing_records,
        'base_support_gap_candidates':support_records,'reviewed_findings':[]}
reviewed=[]
for row in crossing_records:
    ids={row['a_id'],row['b_id']}
    if not row['has_depth_above_1mm']:continue
    if ids=={'C09','D11'}:
        reviewed.append({'severity':'fix','objects':[row['a'],row['b']],
           'finding':'糕点盘与茶盘边框真实相交；不是正常支承或茶具内部装配。',
           'maximum_measured_depth_m':max(row['a_vertices_in_b']['maximum_surface_depth_m'],row['b_vertices_in_a']['maximum_surface_depth_m']),
           'suggestion':'移开糕点盘与茶盘边框的重叠区域，并用实际桌面支承射线复核落地。'})
    elif ids=={'C09','C08'}:
        reviewed.append({'severity':'fix','objects':[row['a'],row['b']],
           'finding':'柜台杯托下沿穿入茶盘前侧加高边框。',
           'maximum_measured_depth_m':row['b_vertices_in_a']['maximum_surface_depth_m'],
           'suggestion':'杯托及其杯子同步移向茶盘内部，保留对底部格栅的正常接触。'})
    elif ids=={'C04','C05'}:
        reviewed.append({'severity':'minor_fix','objects':[row['a'],row['b']],
           'finding':'茶滤依靠外围架环支承，中央基底空隙不直接判为悬空；当前实测外围支承仍有超过1mm的实心相交。',
           'maximum_measured_depth_m':max(row['a_vertices_in_b']['maximum_surface_depth_m'],row['b_vertices_in_a']['maximum_surface_depth_m']),
           'suggestion':'调整茶滤相对架环的高度后重新检查外围支承。'})
for row in support_records:
    if row['id']=='C04':continue
    reviewed.append({'severity':'fix','objects':[row['name']],
        'finding':'真实基底顶点向下支承射线显示底面高于其支承面，属于放置高度误差。',
        'measured_minimum_gap_m':row['minimum_downward_support_gap_m'],
        'suggestion':'将底座落到射线实测的支承表面；勿直接采用整个家具的最高装饰边高度。'})
byid={}
for a in items:byid.setdefault(a['id'],[]).append(a)
if byid.get('D07') and byid.get('B10'):
    clearance=byid['B10'][0]['lo'].y-byid['D07'][0]['hi'].y
    report['backroom_clearance_m']=round(clearance,6)
    if clearance<.60:
        reviewed.append({'severity':'layout_review','objects':[byid['D07'][0]['name'],byid['B10'][0]['name']],
          'finding':'备餐台后侧到展示柜前侧的实测净距低于0.60m复核阈值；这是操作空间问题，不能当成实体相交。',
          'measured_clearance_m':round(clearance,6),
          'suggestion':'调整备餐台位置并同步移动其台面摆件，保留前后通道。'})
report['reviewed_findings']=reviewed
accepted=[]
for row in crossing_records:
    if row['has_depth_above_1mm']:continue
    ids={row['a_id'],row['b_id']}
    if ids in ({'B07','B08'},{'C06','C08'},{'D01','D02'},{'B10','C10'}):
        accepted.append({'objects':[row['a'],row['b']],
                         'decision':'依据当前实测：语义为预期支承/接头，未检出超过1mm的实心穿入。',
                         'measured_aabb_overlap_extent_m':row['aabb_overlap_extent_m']})
report['accepted_contacts']=accepted
report['open_support_checks']=[]
for a in byid.get('C04',[]):
    for b in byid.get('C05',[]):
        if (a['root'].matrix_world.translation-b['root'].matrix_world.translation).length>.30:continue
        nearest=min(b['bvh'].find_nearest(p)[3] for p in a['verts'])
        report['open_support_checks'].append({'objects':[a['name'],b['name']],
           'minimum_rim_or_handle_vertex_to_stand_surface_distance_m':round(nearest,6),
           'decision':'茶滤支承须检查外围架环或手柄，中心空隙不直接计为悬空。'})
        if nearest>.003:
            reviewed.append({'severity':'review','objects':[a['name'],b['name']],
                'finding':'茶滤到架环的最近顶点表面距离仍大于3mm，需要视觉或边面接触复核。',
                'nearest_measured_distance_m':round(nearest,6)})
report['measured_summary']={'inspected_asset_instances':len(records),
    'surface_crossing_pairs':len(crossing_records),
    'pairs_with_penetration_above_1mm':sum(r['has_depth_above_1mm'] for r in crossing_records),
    'base_gap_candidates_excluding_open_strainer_support':sum(r['id']!='C04' for r in support_records),
    'actionable_or_review_findings':len(reviewed)}
OUT.write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('PLACEMENT_AUDIT',len(records),'objects',len(crossing_records),'surface crossing pairs',
      sum(r['has_depth_above_1mm'] for r in crossing_records),'deep pairs',len(support_records),'support gaps',flush=True)
for r in crossing_records:
    if r['has_depth_above_1mm']:
        print('DEEP',r['a'],r['b'],r['aabb_overlap_extent_m'],
              r['a_vertices_in_b']['maximum_surface_depth_m'],r['b_vertices_in_a']['maximum_surface_depth_m'])
for r in support_records:print('GAP',r['name'],r['minimum_downward_support_gap_m'])
