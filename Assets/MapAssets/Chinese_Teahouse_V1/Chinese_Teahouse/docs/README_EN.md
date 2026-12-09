# Listening Rain · Chinese Teahouse Low-Poly Asset Pack

An original, editable set inspired by Jiangnan domestic architecture and Chinese tea culture. Grey roof tiles, warm plaster, dark timber, lattice windows, celadon ceramics and restrained red lanterns share one palette. The models were authored with procedural modelling and AI collaboration. No model, texture or building shape was copied from the reference product.

## Catalog and files

The catalog comprises 77 distinct designs: 20 architectural modules, 12 furniture pieces, 16 tea-service objects, 12 backroom and snack objects, and 17 signs and decorations. Scene instances, color variants, movable subparts and free samples are not counted as additional assets.

| Path | Contents |
| --- | --- |
| `Chinese_Teahouse.blend` | Editable library and assembled example teahouse |
| `exports/glb/` | Individual GLB assets; recommended game interchange format |
| `exports/fbx/` | Individual FBX exports; check the manifest for actual successful formats |
| `exports/obj/` | Individual OBJ and companion MTL files; check the manifest for actual formats |
| `exports/Chinese_Teahouse_Example.glb` | Complete example including exterior walls and roof |
| `exports/Chinese_Teahouse_Interior.glb` | Roof and ceiling removed for layout/game use |
| `asset_manifest.csv` / `asset_manifest.json` | IDs, bilingual names, category, dimensions, triangles, materials, formats and movable parts |
| `previews/` | Asset overview, facade, interior, counter close-up and top layout |
| `scripts/` | Reproducible Blender Python source |
| `qa/` | Actual build, geometry, reimport and engine validation evidence |
| `source_dependencies/` | Redistributable Noto CJK font and OFL for rebuilding lettering |
| `docs/` | Instructions, commercial-use asset license and third-party notices |

A complete delivery ZIP and a separate ten-model free sample pack are packaged locally. The ten sample models are a subset of the 77 designs and import independently.

## Scale, origins and articulation

- Units are metres. Blender uses Z up, with most object fronts facing -Y. The exporter converts GLB files to glTF's Y-up convention.
- Furniture, tea objects and ornaments generally use a bottom-center placement origin; architectural pieces use module anchors. Exact dimensions and bounds are in the manifest.
- The square tea table is approximately 1.05 × 1.05 × 0.76 m; the round table is about 1.15 m in diameter; the long table is approximately 1.80 × 0.75 × 0.76 m. Seating is around 0.43 m high and service counters around 1.05 m.
- Doors, cabinet doors, drawers, screen leaves and suitable vessel lids retain separate objects/pivots. Consult `movable_parts` for each asset. These structures have no supplied animation clips or interaction scripts.
- Hide `Roof_HIDE_FOR_INTERIOR`, `Ceiling_HIDE_FOR_INTERIOR` or directional wall collections in the Blender example. Use corresponding exported object hierarchies in GLB; Blender collection visibility features do not all transfer to GLB.
- Floor, wall and roof modules can be assembled manually. Roof pieces must follow the example's slope and corner orientation. No automatic building generator is included.

## Blender import

Open the source file and choose `01_Asset_Library` or `02_Teahouse_Example` in the scene selector. The library is laid out on a grid at real scale; individual exported roots are at their placement origins. `03_Asset_Overview` uses a separate normalized display arrangement. Its display sizes do not represent relative real-world scale.

To use one model, import its GLB into an empty scene through File → Import → glTF 2.0. Check the scale and bounding box, then place the root on the ground. Move the root to place an entire asset. Rotate child hinges to open doors; translate drawer pivots along local -Y. OBJ is a static mesh interchange format and does not preserve the same articulation hierarchy as GLB.

## Engine import

Prefer GLB. Copy the desired models or example scene into an independent engine project and retain embedded materials. Verify that one engine unit represents one metre; do not automatically apply a 100× scale adjustment. FBX axis/unit conversions vary by importer, so first check a table with known dimensions.

The shared palette has 20 PBR materials using base color, roughness and metallic values. There are no external textures, Blender-only procedural texture networks or required custom shaders. UVs use per-face planar projection and are not a unique non-overlapping lightmap unwrap. Generate lightmap UVs in your engine or DCC if using baked lighting.

Preview lighting, exposure and cameras are presentation settings; your engine may require its own lighting setup. Cutaway images hide walls/roof and leave mounted decorations visible to explain their placement. Collision shapes, navigation meshes, interaction logic, LODs, mobile performance optimization and store certification are not supplied. See `docs/QA_REPORT.md`: all 77 GLBs were reimported; seven representative models (A04, A05, A19, B06, C01, D10 and E01) also round-tripped in FBX and OBJ, with 14/14 checks passing; and the complete scene plus ten samples were tested in Godot 4.7.2. Exported file existence alone is not evidence of engine compatibility.

## Rebuild

The build environment is Blender 5.2. From the package root:

```text
blender --background --factory-startup --python scripts/build.py
```

The script overwrites generated source, exports, manifests and previews in the package directory. Back up custom edits elsewhere before rebuilding. Append `-- --skip-render` to skip preview rendering. Keep `source_dependencies/NotoSansCJKsc-Regular.otf` to rebuild Chinese lettering.

## License and provenance

The included [LICENSE.md](LICENSE.md) is the commercial-use license supplied by [MistyLake2077](https://mistylake2077.itch.io), effective 2026-09-18. Both the full pack and the ten free samples allow commercial use, modification, distribution in finished products and project-team collaboration. Standalone source-asset resale and redistribution are prohibited. For support, leave a comment on the product page.

The bundled font remains under SIL OFL 1.1; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and `source_dependencies/OFL.txt` at the package root. The asset license does not replace or restrict the font's open license. The sample pack has its own accurate notice: it contains mesh lettering and a root-level `FONT_OFL.txt`, but no font file for rebuilding.

The reference product was consulted only for public category coverage and packaging completeness. Its assets were not downloaded or reused. The horizontal plaque contains only “茶馆” (Teahouse). Other objects contain “清茶” (tea), “茶点” (tea snacks) and a pair of teahouse couplets.
