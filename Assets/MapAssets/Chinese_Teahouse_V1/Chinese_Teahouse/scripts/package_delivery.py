"""Build inspectable paid/local delivery and ten-model sample archives."""
from pathlib import Path
import json,csv,zipfile,hashlib,shutil,datetime
BASE=Path(__file__).resolve().parents[1]
SAMPLES=['A02','A04','B06','B07','C01','C02','C09','D10','E01','E05']
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def archive(source,target,include=None):
    with zipfile.ZipFile(target,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
        for p in sorted(source.rglob('*')):
            rel=p.relative_to(source)
            if p.is_file() and (include is None or include(p,rel)):z.write(p,source.name+'/'+str(rel))
def main():
    rows=json.loads((BASE/'asset_manifest.json').read_text(encoding='utf-8'))
    assert len(rows)==77 and len({r['id'] for r in rows})==77
    reimport=json.loads((BASE/'qa/reimport_validation.json').read_text(encoding='utf-8'))
    engine=json.loads((BASE/'qa/godot_validation.json').read_text(encoding='utf-8-sig'))
    supplemental=json.loads((BASE/'qa/supplementary_validation.json').read_text(encoding='utf-8'))
    visual=json.loads((BASE/'qa/visual_review.json').read_text(encoding='utf-8'))
    placement=json.loads((BASE/'qa/revision_placement_audit.json').read_text(encoding='utf-8'))
    doors=json.loads((BASE/'qa/door_swing_audit.json').read_text(encoding='utf-8'))
    columns=json.loads((BASE/'qa/column_contact_audit.json').read_text(encoding='utf-8'))
    uv=json.loads((BASE/'qa/glb_uv_audit.json').read_text(encoding='utf-8'))
    coplanar=json.loads((BASE/'qa/exposed_coplanar_validation.json').read_text(encoding='utf-8'))
    assert reimport['completed'] and reimport['automated_pass'] and reimport['assets_passed']==77
    assert engine['completed'] and not engine['errors'] and supplemental['automated_pass']
    scene_hash=digest(BASE/'exports/Chinese_Teahouse_Example.glb')
    assert scene_hash==reimport['full_scene']['sha256'].lower()==engine['source_scene_sha256'].lower()
    assert digest(BASE/'Chinese_Teahouse.blend')==placement['source_blend_sha256']
    assert placement['measured_summary']['actionable_or_review_findings']==0
    assert doors['pass'] and columns['pass']
    assert uv['passed'] and uv['stage']=='final' and uv['summary']['inspected_files']==79
    assert coplanar['pass'] and coplanar['delivery_glbs_tested']
    for r in uv['files']:assert digest(BASE/r['file'])==r['sha256']
    for r in coplanar['assets']:assert digest(Path(r['file']))==r['sha256']
    for source in doors['source_files']:assert digest(BASE/source['path'])==source['sha256']
    for check in supplemental['samples']:
        row=next(r for r in rows if r['id']==check['id'])
        ext=check['format'].lower()
        assert check['pass'] and digest(BASE/'exports'/ext/(row['file_stem']+'.'+ext))==check['sha256']
    for r in reimport['assets']:assert digest(BASE/r['file'])==r['sha256']
    for r in visual['previews']:assert r['reviewed'] and digest(BASE/r['file'])==r['sha256']
    required=[BASE/'Chinese_Teahouse.blend',BASE/'exports/Chinese_Teahouse_Example.glb',BASE/'exports/Chinese_Teahouse_Interior.glb']
    required += [BASE/'previews'/n for n in ['00_asset_overview.png','01_exterior.png','02_interior.png','03_counter_detail.png','04_top_layout.png','05_reimport_scene.png','06_reimport_samples.png','07_godot_runtime.png','08_inside_eye_level.png','09_column_base_revision.png','10_door_pull_revision.png','11_stool_revision.png']]
    required += [BASE/'docs'/n for n in ['README_ZH.md','README_EN.md','LICENSE.md','THIRD_PARTY_NOTICES.md','THIRD_PARTY_NOTICES_SAMPLE.md','QA_REPORT.md','STORE_REVIEW_FIXES.md']]
    required += [BASE/'qa'/n for n in ['geometry_audit.json','reimport_validation.json','godot_validation.json','revision_placement_audit.json','door_swing_audit.json','column_contact_audit.json','glb_uv_audit.json','exposed_coplanar_validation.json']]
    required += [BASE/r['file'] for r in visual['previews'] if BASE/r['file'] not in required]
    for row in rows:
        for fmt in row['formats'].split(';'):
            ext=fmt.lower();required.append(BASE/'exports'/ext/(row['file_stem']+'.'+ext))
            if ext=='obj':required.append(BASE/'exports'/ext/(row['file_stem']+'.mtl'))
    missing=[str(p) for p in required if not p.exists() or p.stat().st_size==0]
    assert not missing,missing
    sample=BASE/'Free_Sample_10';sample.mkdir(exist_ok=True)
    chosen=[r for r in rows if r['id'] in SAMPLES]
    for row in chosen:
        for fmt in row['formats'].split(';'):
            ext=fmt.lower();d=sample/ext;d.mkdir(exist_ok=True)
            p=BASE/'exports'/ext/(row['file_stem']+'.'+ext);shutil.copy2(p,d/p.name)
            if ext=='obj':
                m=p.with_suffix('.mtl')
                if m.exists():shutil.copy2(m,d/m.name)
    (sample/'asset_manifest.json').write_text(json.dumps(chosen,ensure_ascii=False,indent=2),encoding='utf-8')
    shutil.copy2(BASE/'docs/LICENSE.md',sample/'LICENSE.md')
    shutil.copy2(BASE/'docs/THIRD_PARTY_NOTICES_SAMPLE.md',sample/'THIRD_PARTY_NOTICES.md')
    stale_license=sample/'LICENSE_DRAFT.md'
    if stale_license.exists():stale_license.unlink()
    shutil.copy2(BASE/'source_dependencies/OFL.txt',sample/'FONT_OFL.txt')
    shutil.copy2(BASE/'previews/06_reimport_samples.png',sample/'preview_six_representative_models.png')
    (sample/'README.md').write_text('''# Listening Rain Teahouse / 听雨茶馆 — 10 free samples\n\nThis is a subset of the 77-model collection, not 10 additional assets.\n免费样品为主包的10件子集，不额外计数。\n\nIncluded / 包含: lattice window wall, double doors, armchair, service counter, teapot, gaiwan, tea tray, bamboo steamer, horizontal plaque, round lantern.\n\nUnits: metres. GLB includes PBR materials and movable-part hierarchy. FBX and OBJ are supplementary; OBJ is a static flattened representation. Chinese lettering is mesh geometry. No image textures needed. Preview shows six representative reimported models; model scales are normalized for that image.\n\nSee asset_manifest.json for dimensions, triangles and moving parts. LICENSE.md grants the same commercial project-use permissions as the full pack. Standalone asset redistribution is prohibited. Publisher: MistyLake2077 (https://mistylake2077.itch.io); support: comments on the product page. FONT_OFL.txt records the separate Noto font license; no font software is included or required to display these mesh-lettered models.\n\nNo LODs, collision shapes, navigation, animation clips or interaction code are included. Unity and Unreal have not been tested. Generative AI assisted modelling, scripts and writing; previews show actual rendered models.\n''',encoding='utf-8')
    inv=[]
    for p in required:inv.append({'path':str(p.relative_to(BASE)),'bytes':p.stat().st_size,'sha256':digest(p)})
    (BASE/'qa/delivery_inventory.json').write_text(json.dumps({'files':inv,'asset_count':77,'sample_count':10,'missing':[]},indent=2),encoding='utf-8')
    out=BASE/'packages';out.mkdir(exist_ok=True)
    archive(sample,out/'Chinese_Teahouse_Free_Sample_10.zip',lambda p,r:'__pycache__' not in str(r))
    def keep(p,r):
        return str(r).replace('\\','/')!='qa/package_validation.json' and r.parts[0] not in ['packages','Free_Sample_10','Upload'] and not (r.parts[0]=='qa' and len(r.parts)>1 and r.parts[1] in ['store_review_before','coplanar_candidates']) and '.godot' not in r.parts and '.runtime' not in r.parts and '__pycache__' not in r.parts and p.suffix not in ['.blend1','.blend2','.tmp'] and p.name not in ['optix7cache.db','LICENSE_DRAFT.md']
    archive(BASE,out/'Chinese_Teahouse_V1.zip',keep)
    result={'required_files_checked':len(required),'unique_assets':77,'sample_assets':10,'archives_verified':[]}
    for n in ['Chinese_Teahouse_V1.zip','Chinese_Teahouse_Free_Sample_10.zip']:
        with zipfile.ZipFile(out/n) as z:assert z.testzip() is None;result['archives_verified'].append(n)
    (BASE/'qa/package_validation.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    with zipfile.ZipFile(out/'Chinese_Teahouse_V1.zip','a',zipfile.ZIP_DEFLATED) as z:
        z.write(BASE/'qa/package_validation.json',BASE.name+'/qa/package_validation.json')
    with zipfile.ZipFile(out/'Chinese_Teahouse_V1.zip') as z:assert z.testzip() is None
    print('ZIP_BYTES',[(p.name,p.stat().st_size) for p in out.glob('*.zip')])
    print(json.dumps(result,indent=2))
if __name__=='__main__':main()
