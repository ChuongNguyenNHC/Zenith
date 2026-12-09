# Store-readiness review fixes / 上架审查修订记录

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
- Godot actual graphical runtime: 274 meshes, 169,762 triangles, 20 materials, no missing materials; full scene and ten samples match final hashes.
- Re-rendered with the same cameras: `previews/01_exterior.png` and `02_interior.png` expose the clean stair sides; `03_counter_detail.png`, `02_interior.png` and `08_inside_eye_level.png` expose the clean partition side/top. Original requested fixes remain visible in `09_column_base_revision.png`, `10_door_pull_revision.png`, `11_stool_revision.png`; E01 still reads only 茶馆.
- All twelve final previews and the real-render cover were opened and inspected; hashes are in `qa/visual_review.json`.

Unique catalog total: 64,218 triangles. Full example: 169,762 triangles. 77 catalog assets are unchanged in count.

## License, sample and storefront preparation

`docs/LICENSE.md` replaces the former draft, identifies MistyLake2077, links the known publisher page, uses product-page comments for support and has no unfilled seller fields. It permits commercial/noncommercial project use, modification, finished-product distribution and private project-team sharing; standalone source redistribution is prohibited. The ten free samples receive the same project-use permission. Third-party font rights stay under the OFL. No legal-review claim is made.

The sample's `THIRD_PARTY_NOTICES.md` is generated from `docs/THIRD_PARTY_NOTICES_SAMPLE.md`; it refers to its actual root `FONT_OFL.txt`, explains mesh lettering and correctly states that the sample contains no font software. Both ZIPs contain LICENSE.md and no old draft.

The separate local `Upload` directory has the 1260×1000 (315:250) cover, five genuine final showcase images, both final ZIPs, English product copy/fields/AI disclosure and a hash manifest. Marketing images show the delivered Blender models, not generated substitute artwork. Price and URL availability are left for page creation; no asset-license field remains unresolved. Upload is deliberately excluded from the paid ZIP to avoid recursively packaging staged downloads.

## Final model identity

- Source BLEND SHA-256: `b2053cd47ce206cf513aee904c22d893e000fc6b00e9d756be1a98d9aa80dacf`
- Complete example GLB SHA-256: `25b313456ca9f67cde808545f7b87f42fb38aa6d80c81824ceafb88dfe219afd`
- Roofless example GLB SHA-256: `f5dad7bd397c02ec852ed4b2bc8e5eebc3e009da920392cab3933112b47476c5`

See `qa/package_validation.json` for ZIP integrity and `qa/delivery_inventory.json` for required-file hashes. Final ZIP hashes and staged-file equality are in `Upload/upload_manifest.json` (outside the archives).
