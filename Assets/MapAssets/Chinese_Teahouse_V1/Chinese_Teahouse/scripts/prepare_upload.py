"""Stage actual final assets, PNGs and English copy locally. Never publishes."""
from pathlib import Path
import hashlib,json,shutil,struct,zipfile
BASE=Path(__file__).resolve().parents[1]
OUT=BASE/'Upload';OUT.mkdir(exist_ok=True)
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def png_size(p):
    data=p.read_bytes();assert data[:8]==b'\x89PNG\r\n\x1a\n'
    return struct.unpack('>II',data[16:24])
assert png_size(OUT/'cover_1260x1000.png')==(1260,1000)
review=json.loads((BASE/'qa/visual_review.json').read_text(encoding='utf-8'))
reviewed={r['file']:r for r in review['previews']}
cover_check=reviewed['qa/cover_review.png']
assert cover_check['reviewed'] and digest(OUT/'cover_1260x1000.png')==cover_check['sha256']
mapping=[('01_exterior.png','01_exterior.png'),('02_interior.png','02_interior.png'),
    ('00_asset_overview.png','03_all_77_assets.png'),('03_counter_detail.png','04_tea_counter.png'),
    ('08_inside_eye_level.png','05_inside_eye_level.png')]
staged=[{'file':'cover_1260x1000.png','role':'cover','width':1260,'height':1000,
    'source':'Actual final Blender example scene render','sha256':digest(OUT/'cover_1260x1000.png')}]
for source,dest in mapping:
    p=BASE/'previews'/source;v=reviewed['previews/'+source]
    assert v['reviewed'] and digest(p)==v['sha256']
    shutil.copy2(p,OUT/dest);w,h=png_size(OUT/dest)
    staged.append({'file':dest,'role':'screenshot','source':'previews/'+source,'width':w,'height':h,'sha256':digest(OUT/dest)})
for name,role in [('Chinese_Teahouse_V1.zip','full download'),('Chinese_Teahouse_Free_Sample_10.zip','free demo')]:
    src=BASE/'packages'/name
    with zipfile.ZipFile(src) as archive:assert archive.testzip() is None
    shutil.copy2(src,OUT/name)
    assert digest(src)==digest(OUT/name)
    staged.append({'file':name,'role':role,'source':'packages/'+name,'bytes':src.stat().st_size,'sha256':digest(src)})
assert (OUT/'product_page_EN.md').is_file()
staged.append({'file':'product_page_EN.md','role':'description and editor fields','sha256':digest(OUT/'product_page_EN.md')})
report={'local_only':True,'uploaded':False,'published':False,'cover_ratio':'315:250','screenshot_count':5,
    'source_blend_sha256':digest(BASE/'Chinese_Teahouse.blend'),
    'full_scene_glb_sha256':digest(BASE/'exports/Chinese_Teahouse_Example.glb'),'files':staged}
(OUT/'upload_manifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
(OUT/'README.md').write_text('''# Local storefront files / 本地建页材料

Nothing has been uploaded or published. / 尚未上传或发布。

- Cover: cover_1260x1000.png (315:250), directly rendered from the delivered model scene.
- Five screenshots: 01_exterior, 02_interior, 03_all_77_assets, 04_tea_counter, 05_inside_eye_level.
- Full download: Chinese_Teahouse_V1.zip.
- Free demo: Chinese_Teahouse_Free_Sample_10.zip (10 models from the 77-model pack).
- Copy, metadata and AI disclosure: product_page_EN.md.
- Hashes and source identity: upload_manifest.json.

Use Graphical Assets for the two files and the demo option for the free subset. The listing remains Draft until publication is separately authorized. Set the intended price and confirm URL availability when creating the page. License identity and support fields are already completed inside both downloads.

Source review and final checks: ../docs/STORE_REVIEW_FIXES.md. This Upload directory is excluded from the asset archives to prevent recursive packaging of staged downloads.
''',encoding='utf-8')
print('UPLOAD_PREPARED',len(staged),'files; cover1260x1000; screenshots5; zipcopies2')
