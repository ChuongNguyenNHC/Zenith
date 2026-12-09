# V1 delivery QA / 交付验收

Date: 2026-09-18. Blender 5.2.1 LTS; Godot 4.7.2 Steam, Windows Compatibility renderer, NVIDIA RTX 3060.

## Actual completion status

| Stage / 阶段 | Result / 实际结果 | Evidence / 证据 |
| --- | --- | --- |
| Modelling / 建模 | 77 distinct assets complete, no substitutions; 20 architecture + 12 furniture + 16 teaware + 12 backroom + 17 decorations | `asset_manifest.json`, `qa/geometry_audit.json` |
| Source / 源文件 | Editable library, complete teahouse and normalized overview scenes saved | `Chinese_Teahouse.blend` |
| Export / 导出 | 77 GLB + 77 FBX + 77 OBJ with 77 MTL; complete and roofless example GLB | `exports/`, manifest, delivery inventory |
| GLB reimport / GLB回导 | 77/77 dimensions, origin bounds, triangles and materials match; no missing images, degenerate faces, invalid normals or nonfinite vertices | `qa/reimport_validation.json` |
| Complete scene / 完整场景 | Independently reimported and rendered; default GLB scene and imported statistics both 274 meshes / 169,762 triangles. Full and roofless exports each contain exactly one scene | `qa/reimport_validation.json`, `qa/Reimport_Validation.blend` |
| FBX/OBJ round trip / 补充格式回导 | A04, A05, A19, B06, C01, D10, E01 checked in both formats: 14/14 numeric checks pass | `qa/supplementary_validation.json` |
| Engine / 引擎 | Complete scene + ten representative GLBs imported; real non-headless Windows runtime screenshot after 35 frames; no missing materials or model-validation errors | `qa/godot_validation.json`, `previews/07_godot_runtime.png` |
| Visual / 目视 | All twelve final previews opened and checked: the original nine views plus column-base, door-pull and stool close-ups | `qa/visual_review.json` |
| Local packaging / 本地打包 | Required-file inventory, ten-model sample subset, ZIP integrity checks | `qa/delivery_inventory.json`, `qa/package_validation.json` |

## Geometry, budgets and placement

The 77 unique models total **64,218 triangles**. The assembled example totals **169,762 triangles**, including repeated floor modules, furniture instances, gable infills and small lamp supports. Gable/support assembly geometry is not counted as additional catalog assets. Each asset's triangle and material counts are in the bilingual manifest. Static parts are joined per parent to reduce object count; moving parts retain separate hinge/slide/lid parents.

The collection uses **20 shared basic PBR materials**, **0 texture images**, **0 external runtime image dependencies**, and no Blender-only procedural texture network. Lettering is mesh geometry derived from the bundled unmodified OFL Noto font. Per-face planar UVs exist; no unique lightmap unwrap, packed texture atlas or texture bake is required for the supplied solid-color materials.

Scale is metres. Walls and floors use 2 m modules. The main interior footprint is 8 × 10 m; the entrance, four seating groups, service counter, tea station and compact backroom are present. Roof, ceiling and directional walls have named groups. A16/A17 use explicit roof installation anchors, so their local bounds extend below zero. Bounds in the manifest are conservative transformed mesh boxes; rotated components can enlarge these boxes. For example, E17's box minimum is approximately −0.0856 m, while its actual vertex minimum after GLB import is −0.000000031 m (numerical zero). It is planted at the intended root plane.

Source audit has no degenerate faces or negative-scale objects. One recorded topology exception remains: **E10 lettering has 12 nonmanifold contact edges**. Its reviewed visible surfaces render correctly; it is not claimed to be a completely manifold solid. The reimport diagnostic that welds all coincident positions also reports contact edges in some multi-part objects; this destructive diagnostic is not applied to delivered meshes. Normal, finite-coordinate, triangle, material and visible-surface checks passed. See the full per-asset diagnostic fields rather than assuming every geometric test is zero.

## Visual corrections made

Corrected the blocked entrance, small Chinese lettering, floating cups/filter/kettle/steamer/display jars, intersecting backroom cabinets, overlapping counter tops, missing exterior-lamp supports, elevated outdoor props, a wall-to-roof gap and the fold-screen hinge positions. The ten free samples are existing catalog models, not new counted assets. Overview and sample-board images normalize display scale; scene images retain real scale. Cutaway renders intentionally hide enclosing architecture while retaining attached decor.

## Screenshot-requested revision / 截图问题修订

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

The final full-scene GLB SHA-256 is:

`25b313456ca9f67cde808545f7b87f42fb38aa6d80c81824ceafb88dfe219afd`

Both independent Blender and Godot reports bind to this file. The exporter now explicitly uses the active scene; a preliminary extra library scene was removed before final validation. No source or export changes were made after these final model validations.

## Scope limits and environment messages

This is completed local model/source/export/preview delivery with the import and drawing checks listed above. Collision generation, navigation, door interaction code, LODs, mobile performance profiling, Unity/Unreal validation and store publication were not performed. FBX/OBJ were sampled rather than reimporting all 154 supplemental files. The supplied LICENSE.md identifies publisher MistyLake2077 and is effective 2026-09-18; the full and sample packs carry the same project-use permission and separate OFL exception. No online publication or legal-review certification is implied.

The logs retain non-blocking host messages: Blender's optional HIP initialization and thumbnail-cache write, and Godot's restricted Windows root-certificate-store read. CUDA renders, Blender saves, export/import checks and graphical Godot capture all completed. `.runtime` and `.godot` are local validation caches and are excluded from delivery ZIPs.

## Reproduction

From the package root, use Blender 5.2:

```text
blender --background --factory-startup --python scripts/build.py
blender --background --factory-startup --python scripts/validate_exports.py
blender --background --factory-startup --python scripts/validate_supplementary.py
```

For Windows engine checks, run `scripts/validate_godot.ps1 -GodotExe <your Godot executable>`. After inspecting newly generated previews, run `python scripts/package_delivery.py`. Rebuilding overwrites generated outputs and invalidates previous hash-bound visual acceptance; recheck the regenerated images before publishing.

## Store-review follow-up

A05/A19 external duplicate faces and the two gable UV omissions are corrected. All 79 GLBs passed the exported UV audit. The 315:250 real-render cover, five storefront images and English copy are prepared locally. See `docs/STORE_REVIEW_FIXES.md` for the before/after areas, checks, license synchronization and final hashes. No upload or publication was performed.
