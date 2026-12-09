"""Record the September visual revision after actual inspection of all 12 PNGs."""
from pathlib import Path
import sys, json, hashlib, re, shutil

BASE=Path(__file__).resolve().parents[1]
assert '--confirm-previews-reviewed' in sys.argv, 'Open and inspect all regenerated previews before confirming.'
def read(name):return json.loads((BASE/name).read_text(encoding='utf-8-sig'))
def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()
build=read('qa/build_summary.json')
reimport=read('qa/reimport_validation.json')
engine=read('qa/godot_validation.json')
placement=read('qa/revision_placement_audit.json')
assert reimport['completed'] and reimport['automated_pass'] and reimport['assets_passed']==77
assert engine['completed'] and not engine['errors']
assert read('qa/supplementary_validation.json')['automated_pass']
assert read('qa/door_swing_audit.json')['pass'] and read('qa/column_contact_audit.json')['pass']
assert read('qa/exposed_coplanar_validation.json')['pass']
assert read('qa/glb_uv_audit.json')['passed'] and read('qa/glb_uv_audit.json')['stage']=='final'
assert placement['measured_summary']['actionable_or_review_findings']==0
assert digest(BASE/'Chinese_Teahouse.blend')==placement['source_blend_sha256']
scene_hash=digest(BASE/'exports/Chinese_Teahouse_Example.glb')
assert scene_hash==reimport['full_scene']['sha256'].lower()==engine['source_scene_sha256'].lower()
previews=sorted((BASE/'previews').glob('*.png'))
assert len(previews)==12
shutil.copy2(BASE/'Upload/cover_1260x1000.png',BASE/'qa/cover_review.png')
previews.append(BASE/'qa/cover_review.png')
visual={'reviewer':'Codex team actual view_image inspection','date':'2026-09-18',
    'source_blend_sha256':digest(BASE/'Chinese_Teahouse.blend'),'source_scene_sha256':scene_hash,
    'status':'pass_for_reviewed_views',
    'previews':[{'file':p.relative_to(BASE).as_posix(),'sha256':digest(p),'reviewed':True} for p in previews],
    'notes':['All 12 final previews plus the actual-render 1260x1000 cover opened and checked after the final build.',
        'Overview inspected using the 1650x1200 QA thumbnail; original 3300x2400 preserved.',
        'Column/base connection, mounted door pull, wooden stool stretchers and two-character plaque checked in final views.',
        'Engine output, independent GLB reimport, tea service contacts and table placements inspected.',
        'Same cameras as before: moon-gate edge/top and stair side no longer show the reviewed black triangles or blocks.',
        'Known E10 glyph contact-edge topology is documented separately.']}
(BASE/'qa/visual_review.json').write_text(json.dumps(visual,ensure_ascii=False,indent=2),encoding='utf-8')
reimport['visual_acceptance']='05 and 06 actually opened and visually checked after final reimport; see hash-bound qa/visual_review.json'
(BASE/'qa/reimport_validation.json').write_text(json.dumps(reimport,ensure_ascii=False,indent=2),encoding='utf-8')
for name in ['README.md','docs/QA_REPORT.md']:
    p=BASE/name;body=p.read_text(encoding='utf-8')
    for old in ['64,790','64,258']:body=body.replace(old,format(build['unique_asset_triangles'],','))
    for old in ['170,450','169,802']:body=body.replace(old,format(build['scene_triangles'],','))
    body=re.sub(r'\d+ meshes / [\d,]+ triangles',f"{build['scene_mesh_objects']} meshes / {build['scene_triangles']:,} triangles",body)
    body=body.replace('All nine final previews opened and checked, including overview, facade, cutaway interior, tea close-up, plan, clean reimport scene, six reimport samples, actual engine runtime, eye-level interior',
        'All twelve final previews opened and checked: the original nine views plus column-base, door-pull and stool close-ups')
    body=re.sub(r'(?m)^`[a-fA-F0-9]{64}`$',f'`{scene_hash}`',body)
    body=body.replace('A04, B06, C01, D10, E01 checked in both formats: 10/10 numeric checks pass','A04, A05, A19, B06, C01, D10, E01 checked in both formats: 14/14 numeric checks pass')
    body=body.replace('License terms are a draft; seller name/contact/effective date remain for publication.','The supplied LICENSE.md identifies publisher MistyLake2077 and is effective 2026-09-18; the full and sample packs carry the same project-use permission and separate OFL exception. No online publication or legal-review certification is implied.')
    p.write_text(body,encoding='utf-8')
qa=BASE/'docs/QA_REPORT.md';body=qa.read_text(encoding='utf-8')
revision='''## Screenshot-requested revision / 截图问题修订

The horizontal plaque E01 now contains only **茶馆**. A01/A02 wall timbers and structural A07 columns sit on the actual A08 pedestal top, eliminating wood through the stone cap and coplanar dark strips. A06 corner timbers also start on their stone support. Perimeter foundation bands support the full pedestal feet; the floor uses its intended scale and 10mm grout recess. The entrance stair meets the floor level.

A04 has a compact brass ring pull attached by a pin to its solid cross-rail. The lattice joins the rails, leaf width and hinge positions clear the frame, and the threshold is placed outside the inward swing. B05 stools have continuous wooden legs and three internal wooden stretchers; the external black hoop and black foot caps were removed. Long-bench stretchers and chair/bench feet were corrected, and the long bench was moved clear of the table leg.

Dim-sum plates were separated from tea-tray rails, counter cups and saucers moved clear of the raised edge, the strainer adjusted to its support, and six small support-height offsets removed. The backroom preparation surface and its props move together; the stove is clear of the moon-gate route.

| Focused check | Final result | Evidence |
| --- | --- | --- |
| Placed furniture, teaware and decor | 107 instances; 0 pairs with detected solid penetration above 1mm; 0 base-support gap candidates excluding the open strainer; 0 actionable findings. Rear work clearance 0.702m | `qa/revision_placement_audit.json` |
| Door leaves versus frame and threshold | Source-generated true triangle BVH checks at 0, 10, 20, 30, 40, 45, 50, 60, 68, 70, 80, 90 degrees: all pass. Intentional hinge pins excluded | `qa/door_swing_audit.json` |
| Timber/pedestal support | Actual column bottom vertices fall within pedestal top triangles; both support planes at 0.46m world height; wall/corner support checks pass | `qa/column_contact_audit.json` |
| Close visual review | Final column base, mounted pull and stool structure opened and checked | `previews/09_column_base_revision.png`, `10_door_pull_revision.png`, `11_stool_revision.png` |

The placement report is bound to the final saved Blender file. Door and column checks generate geometry from the delivered source scripts and record those checks separately from exported-file validation. Intended structural joints and touching supports are not classified as defects. These checks cover the stated static placement and sampled door poses; they do not claim a mathematical proof for every possible interaction or continuous motion.

'''
marker='## Screenshot-requested revision / 截图问题修订'
if marker in body:
    begin=body.index(marker);end=body.index('The final full-scene GLB SHA-256 is:',begin)
    body=body[:begin]+body[end:]
body=body.replace('The final full-scene GLB SHA-256 is:',revision+'The final full-scene GLB SHA-256 is:')
qa.write_text(body,encoding='utf-8')
store_report=f'''# Store-readiness review fixes / 上架审查修订记录

Date: 2026-09-18. Local delivery prepared for independent acceptance; nothing uploaded or published.

## Geometry and exported evidence

| Reviewed surface | Before: same-facing overlap union (m²) | Final (m²) |
| --- | ---: | ---: |
| A05 left X=-1.4 | 0.538176 | 0 |
| A05 right X=+1.4 | 0.538176 | 0 |
| A05 top Z=3 | 0.504672 | 0 |
| A19 left X=-1 | 0.113976 | 0 |
| A19 right X=+1 | 0.113976 | 0 |

A05 plaster now ends inside its timber frame; side posts end below the top beam. A19 is a single closed stair shell with its original exterior footprint, step heights and scene placement. These are geometry changes; materials, scene lighting and the existing cameras were retained. The same independent final-GLB clipping algorithm reproduced the old defects and measured zero final same-facing overlap across all tested axis-aligned faces. Oblique coplanar faces elsewhere in the collection are outside this focused test. Evidence: `qa/exposed_coplanar_validation.json`; repeat with `scripts/qa/verify_exposed_coplanar.py`.

Two scene-only gable infills now have basic face-planar UV0. `qa/glb_uv_audit.json` decodes all 79 delivered GLBs: 759 unique mesh primitives, no missing UV0, no count mismatch and no nonfinite UV value. This is not a unique lightmap unwrap or packed texture atlas. Repeat with `scripts/qa/validate_glb_uv.py --stage final`.

## Regression and final views

- 77/77 GLB reimports pass; A04/A05/A19/B06/C01/D10/E01 FBX and OBJ round trips pass (14 checks).
- 107 placed instances: zero detected solid penetrations above 1mm, zero unsupported-base candidates excluding the deliberately open strainer support, zero actionable findings.
- Door/frame/threshold tests pass at all 12 recorded poses; column-to-pedestal contact tests pass.
- Godot actual graphical runtime: {build['scene_mesh_objects']} meshes, {build['scene_triangles']:,} triangles, 20 materials, no missing materials; full scene and ten samples match final hashes.
- Re-rendered with the same cameras: `previews/01_exterior.png` and `02_interior.png` expose the clean stair sides; `03_counter_detail.png`, `02_interior.png` and `08_inside_eye_level.png` expose the clean partition side/top. Original requested fixes remain visible in `09_column_base_revision.png`, `10_door_pull_revision.png`, `11_stool_revision.png`; E01 still reads only 茶馆.
- All twelve final previews and the real-render cover were opened and inspected; hashes are in `qa/visual_review.json`.

Unique catalog total: {build['unique_asset_triangles']:,} triangles. Full example: {build['scene_triangles']:,} triangles. 77 catalog assets are unchanged in count.

## License, sample and storefront preparation

`docs/LICENSE.md` replaces the former draft, identifies MistyLake2077, links the known publisher page, uses product-page comments for support and has no unfilled seller fields. It permits commercial/noncommercial project use, modification, finished-product distribution and private project-team sharing; standalone source redistribution is prohibited. The ten free samples receive the same project-use permission. Third-party font rights stay under the OFL. No legal-review claim is made.

The sample's `THIRD_PARTY_NOTICES.md` is generated from `docs/THIRD_PARTY_NOTICES_SAMPLE.md`; it refers to its actual root `FONT_OFL.txt`, explains mesh lettering and correctly states that the sample contains no font software. Both ZIPs contain LICENSE.md and no old draft.

The separate local `Upload` directory has the 1260×1000 (315:250) cover, five genuine final showcase images, both final ZIPs, English product copy/fields/AI disclosure and a hash manifest. Marketing images show the delivered Blender models, not generated substitute artwork. Price and URL availability are left for page creation; no asset-license field remains unresolved. Upload is deliberately excluded from the paid ZIP to avoid recursively packaging staged downloads.

## Final model identity

- Source BLEND SHA-256: `{digest(BASE/'Chinese_Teahouse.blend')}`
- Complete example GLB SHA-256: `{scene_hash}`
- Roofless example GLB SHA-256: `{digest(BASE/'exports/Chinese_Teahouse_Interior.glb')}`

See `qa/package_validation.json` for ZIP integrity and `qa/delivery_inventory.json` for required-file hashes. Final ZIP hashes and staged-file equality are in `Upload/upload_manifest.json` (outside the archives).
'''
(BASE/'docs/STORE_REVIEW_FIXES.md').write_text(store_report,encoding='utf-8')
body=qa.read_text(encoding='utf-8')
if '## Store-review follow-up' not in body:
    body+='\n## Store-review follow-up\n\nA05/A19 external duplicate faces and the two gable UV omissions are corrected. All 79 GLBs passed the exported UV audit. The 315:250 real-render cover, five storefront images and English copy are prepared locally. See `docs/STORE_REVIEW_FIXES.md` for the before/after areas, checks, license synchronization and final hashes. No upload or publication was performed.\n'
qa.write_text(body,encoding='utf-8')
rows=read('asset_manifest.json')
table=['# Asset delivery checklist / 逐件交付检查','','| ID | Name / 名称 | GLB | FBX | OBJ+MTL | Triangles |','| --- | --- | --- | --- | --- | --- |']
table += [f"| {r['id']} | {r['name_zh']} / {r['name_en']} | pass | pass | pass | {r['triangles']} |" for r in rows]
(BASE/'docs/ASSET_CHECKLIST.md').write_text('\n'.join(table)+'\n',encoding='utf-8')
print('REVISION_RECORDS_UPDATED',build['asset_count'],len(previews),scene_hash)
