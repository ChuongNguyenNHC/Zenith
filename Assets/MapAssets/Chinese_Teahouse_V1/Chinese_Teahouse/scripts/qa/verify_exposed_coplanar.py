"""Verify A05/A19 exposed coplanar surfaces from exported GLB triangles.

Defaults to final deliverables, never generates source geometry or modifies models.
The baseline is the independent pre-repair final-GLB review, saved next to this file.
Adapted from the read-only review measure_teahouse_coplanar.py (2026-09-18).
Requires Python with NumPy; Blender's bundled Python is sufficient.
"""
from pathlib import Path
import argparse
import collections
from datetime import datetime
import hashlib
import json
import math
import struct
import numpy as np
EPS=1e-7
ROOT=Path(__file__).resolve().parents[2]
TARGETS={'A05': [('X',-1.4),('X',1.4),('Z',3.0)], 'A19':[('X',-1.0),('X',1.0)]}
def cross(a, b):
    return float(a[0]*b[1]-a[1]*b[0])

def area(poly):
    return abs(sum(cross(poly[i],poly[(i+1)%len(poly)]) for i in range(len(poly))))/2 if len(poly)>2 else 0.

def ccw(poly):
    if sum(cross(poly[i],poly[(i+1)%len(poly)]) for i in range(len(poly))) < 0:
        return list(reversed(poly))
    return list(poly)

def intersect(a,b):
    result=ccw(a)
    for i,p in enumerate(ccw(b)):
        q=ccw(b)[(i+1)%len(b)]; edge=q-p; old=result;result=[]
        if not old:break
        previous=old[-1]; prev_side=cross(edge,previous-p)
        for current in old:
            side=cross(edge,current-p)
            if (side>=-1e-10)!=(prev_side>=-1e-10):
                result.append(previous+(current-previous)*(prev_side/(prev_side-side)))
            if side>=-1e-10:result.append(current)
            previous=current;prev_side=side
    return result

def union_area(polys):
    # Exact piecewise-linear vertical sweep. Include all segment crossings so
    # interval union length is linear between consecutive sweep coordinates.
    if not polys:return 0.
    edges=[(p[i],p[(i+1)%len(p)]) for p in polys for i in range(len(p))]
    cuts=[float(v[0]) for p in polys for v in p]
    for i,(a,b) in enumerate(edges):
        r=b-a
        for c,d in edges[i+1:]:
            s=d-c;den=cross(r,s)
            if abs(den)<1e-12:continue
            t=cross(c-a,s)/den;u=cross(c-a,r)/den
            if -1e-10<=t<=1+1e-10 and -1e-10<=u<=1+1e-10:cuts.append(float((a+t*r)[0]))
    cuts=sorted(set(round(x,10) for x in cuts));total=0.
    for a,b in zip(cuts,cuts[1:]):
        if b-a<1e-10:continue
        x=(a+b)/2;intervals=[]
        for p in polys:
            ys=[]
            for i,u in enumerate(p):
                v=p[(i+1)%len(p)]
                if min(u[0],v[0])<x<max(u[0],v[0]):ys.append(float(u[1]+(v[1]-u[1])*(x-u[0])/(v[0]-u[0])))
            if len(ys)>=2:intervals.append((min(ys),max(ys)))
        intervals.sort();length=0.;end=-math.inf
        for lo,hi in intervals:
            length+=max(0.,hi-max(lo,end));end=max(end,hi)
        total+=(b-a)*length
    return total

def read_triangles(path):
    raw=path.read_bytes();assert raw[:4]==b'glTF';chunks={};offset=12
    while offset<len(raw):
        length,kind=struct.unpack_from('<II',raw,offset);offset+=8;chunks[kind]=raw[offset:offset+length];offset+=length
    d=json.loads(chunks[0x4e4f534a]);buf=chunks[0x004e4942]
    def accessor(i):
        a=d['accessors'][i];v=d['bufferViews'][a['bufferView']]
        dtype=np.dtype({5123:'<u2',5125:'<u4',5126:'<f4'}[a['componentType']]);n={'SCALAR':1,'VEC3':3,'VEC2':2}[a['type']]
        return np.ndarray((a['count'],n),dtype=dtype,buffer=buf,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',n*dtype.itemsize),dtype.itemsize))
    def matrix(n):
        if 'matrix' in n:return np.array(n['matrix']).reshape(4,4,order='F')
        x,y,z,w=n.get('rotation',[0,0,0,1]);m=np.eye(4)
        m[:3,:3]=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])@np.diag(n.get('scale',[1,1,1]));m[:3,3]=n.get('translation',[0,0,0]);return m
    triangles=[]
    def visit(i,parent):
        n=d['nodes'][i];world=parent@matrix(n)
        if 'mesh' in n:
            m=d['meshes'][n['mesh']]
            for pi,p in enumerate(m['primitives']):
                v=accessor(p['attributes']['POSITION']).astype(float)@world[:3,:3].T+world[:3,3]
                v=np.stack([v[:,0],-v[:,2],v[:,1]],axis=1)  # Blender X,Y,Z metres
                for ti,idx in enumerate(accessor(p['indices']).reshape(-1,3)):
                    vs=v[idx];normal=np.cross(vs[1]-vs[0],vs[2]-vs[0]);length=np.linalg.norm(normal)
                    if length>1e-12:triangles.append({'id':len(triangles),'mesh':m.get('name'),'node':n.get('name'),'primitive':pi,'triangle_in_primitive':ti,'material':d['materials'][p['material']]['name'],'v':vs,'normal':normal/length})
        for child in n.get('children',[]):visit(child,world)
    for i in d['scenes'][d.get('scene',0)]['nodes']:visit(i,np.eye(4))
    return triangles,hashlib.sha256(raw).hexdigest()


def measure(path, code):
    triangles,digest=read_triangles(path)
    groups=collections.defaultdict(list)
    for t in triangles:
        for axis in range(3):
            if np.ptp(t['v'][:,axis])<=1e-6 and abs(t['normal'][axis])>.99999:
                groups[(axis,round(float(t['v'][:,axis].mean()),6))].append(t)
                break
    planes=[]
    for (axis,level),ts in groups.items():
        projected=[a for a in range(3) if a!=axis]
        same_polys=[];opposed_polys=[];pairs=[]
        for i,a in enumerate(ts):
            av=a['v'][:,projected]
            for b in ts[i+1:]:
                bv=b['v'][:,projected]
                if (av.max(axis=0)<bv.min(axis=0)-EPS).any() or (bv.max(axis=0)<av.min(axis=0)-EPS).any():continue
                poly=intersect(av,bv);ar=area(poly)
                if ar<=1e-8:continue
                same=float(np.dot(a['normal'],b['normal']))>0
                (same_polys if same else opposed_polys).append(poly)
                pairs.append({'triangle_ids':[a['id'],b['id']],'node_names':[a['node'],b['node']],
                              'materials':[a['material'],b['material']],'same_facing':same,
                              'intersection_area_m2':ar,'intersection_polygon_projected_m':[v.tolist() for v in poly]})
        if pairs:
            planes.append({'axis':'XYZ'[axis],'plane_coordinate_m':level,'projected_axes':['XYZ'[a] for a in projected],
                           'same_facing_union_overlap_area_m2':union_area(same_polys),
                           'opposed_facing_union_contact_area_m2':union_area(opposed_polys),
                           'same_facing_pair_count':len(same_polys),'opposed_facing_pair_count':len(opposed_polys),
                           'pairs':pairs})
    targets=[]
    for axis,level in TARGETS[code]:
        plane=next((p for p in planes if p['axis']==axis and abs(p['plane_coordinate_m']-level)<1e-6),None)
        ar=plane['same_facing_union_overlap_area_m2'] if plane else 0.0
        targets.append({'axis':axis,'plane_coordinate_m':level,'same_facing_union_overlap_area_m2':ar,'pass':ar<=1e-8})
    vertices=np.concatenate([t['v'] for t in triangles])
    same_area=sum(p['same_facing_union_overlap_area_m2'] for p in planes)
    return {'asset_id':code,'file':str(path),'sha256':digest,'triangle_count':len(triangles),
            'bounds_min_m':vertices.min(axis=0).tolist(),'bounds_max_m':vertices.max(axis=0).tolist(),
            'target_exposed_planes':targets,'target_exposed_planes_pass':all(p['pass'] for p in targets),
            'all_axis_aligned_same_facing_union_overlap_area_sum_m2':same_area,
            'all_axis_aligned_same_facing_pass':same_area<=1e-8,
            'coplanar_overlap_planes':sorted(planes,key=lambda p:(p['axis'],p['plane_coordinate_m']))}

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--glb-dir',type=Path,default=ROOT/'exports/glb')
    parser.add_argument('--output',type=Path,default=ROOT/'qa/exposed_coplanar_validation.json')
    parser.add_argument('--stage',choices=['candidate','final'],default='final')
    args=parser.parse_args()
    baseline_path=Path(__file__).with_name('exposed_coplanar_baseline.json')
    baseline=json.loads(baseline_path.read_text(encoding='utf-8'))
    reports=[]
    for code in TARGETS:
        paths=list(args.glb_dir.glob(code+'_*.glb'))
        if len(paths)!=1:raise RuntimeError(f'Expected one {code} GLB in {args.glb_dir}: {paths}')
        result=measure(paths[0],code)
        old=next(a for a in baseline['assets'] if a['asset_id']==code)
        result['baseline_glb_sha256']=old['sha256']
        result['baseline_triangle_count']=old['triangle_count']
        result['baseline_bounds_min_m']=old['bounds_min_m']
        result['baseline_bounds_max_m']=old['bounds_max_m']
        result['bounds_max_error_from_baseline_m']=max(abs(result[k][axis]-old[k][axis]) for k in ('bounds_min_m','bounds_max_m') for axis in range(3))
        result['bounds_preserved']=result['bounds_max_error_from_baseline_m']<=1e-6
        result['baseline_exposed_planes']=[p for p in old['coplanar_overlap_planes'] if any(p['axis']==axis and abs(p['plane_coordinate_m']-level)<1e-6 for axis,level in TARGETS[code])]
        result['glb_changed_from_baseline']=old['sha256']!=result['sha256']
        result['pass']=result['target_exposed_planes_pass'] and result['all_axis_aligned_same_facing_pass'] and result['glb_changed_from_baseline'] and result['bounds_preserved']
        reports.append(result)
    result={'test':'Exported GLB A05/A19 exposed coplanar regression',
            'generated_at_local':datetime.now().astimezone().isoformat(),'stage':args.stage,
            'source_generated':False,'delivery_glbs_tested':args.stage=='final',
            'method':'Parse GLB binary POSITION/index accessors and active-scene node transforms; convert Y-up to Blender XYZ metres; clip same-plane triangle pairs; exact piecewise-linear union area. Same-facing overlaps are failures; opposite-facing internal butt joints are recorded separately.',
            'scope':'All axis-aligned face pairs in exported A05/A19, with explicit assertions for reviewed external X/Y/Z planes. Not a whole-package intersection audit and not a test of arbitrary oblique coplanar faces.',
            'plane_tolerance_m':1e-6,'minimum_overlap_area_m2':1e-8,
            'baseline_file':str(baseline_path),'baseline_file_sha256':hashlib.sha256(baseline_path.read_bytes()).hexdigest(),
            'source_files':[{'path':str(p.relative_to(ROOT)),'sha256':hashlib.sha256(p.read_bytes()).hexdigest()} for p in (ROOT/'scripts/architecture.py',ROOT/'scripts/shared.py',Path(__file__))],
            'assets':reports,'pass':all(a['pass'] for a in reports)}
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'report':str(args.output),'stage':args.stage,'pass':result['pass'],'assets':[{k:a[k] for k in ('asset_id','sha256','triangle_count','target_exposed_planes_pass','all_axis_aligned_same_facing_union_overlap_area_sum_m2','pass')} for a in reports]},ensure_ascii=False,indent=2))
    if not result['pass']:raise SystemExit(1)

if __name__=='__main__':main()
