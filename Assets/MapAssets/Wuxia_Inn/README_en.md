# Qiqiao Inn
A walkable two-storey wuxia inn with a street porch, dining hall, switchback timber stair, gallery, two furnished guest rooms, service kitchen and well court.

## Package

| Path | Contents |
| --- | --- |
| Source/Qiqiao_Inn.blend | Editable Blender 5.2.1 scene with linked module meshes, named collections, lights and cameras. Make a mesh single-user for individual edits. |
| Exports/Qiqiao_Inn.glb | Complete inn with 264 placed modules and 240,317 triangles. |
| Exports/Qiqiao_Roofless.glb | Open main roof with exterior walls and porch canopy retained. |
| Exports/Qiqiao_Cutaway.glb | Open roof, front and east wall section for inspecting the stair and gallery. |
| Exports/GLB, FBX, OBJ | 57 standalone modules in each format. Keep each OBJ beside its MTL. |
| Godot_Demo/project.godot | Standalone walkable example tested in Godot 4.7.2. |
| manifest.csv and manifest.json | English and Chinese module names, dimensions, origins, source attribution, placement counts, triangle counts and relative export paths. |

The street banner reads from both directions and the entrance plaque reads 客栈 (inn). Upstairs, the 苇 (reed) and 鹭 (heron) room signs have 8 mm carved lettering. Inside the roof you can see the purlins, rafters and boards. Cool-grey well masonry contrasts with the warm courtyard paving.

## Walkthrough

Import the Godot project, wait for the initial import and press F5. Walk with WASD and look with the mouse. Escape releases the pointer. Click to capture it again. Press F6 during play for a continuous guided route through both bedrooms, behind the counter and out to the well. The character has a 1.78 m capsule with a 0.28 m radius and 1.65 m eye height.

## Assembly

The main footprint measures 12 × 10 m and the yard 12 × 5 m. The floor-to-floor height is 3.32 m. Standard walls are 3 m long and floor pieces are 3 × 2.5 m. Each stair flight has ten 0.166 m rises and 0.30 m treads. Set the landing at 1.66 m. Floor and landing anchors are at the walking surface. Door leaves rotate around their vertical hinge edges. The furnished example uses open, fixed leaves. The Blender scene uses metres and Z up. The GLB uses metres and Y up.

Use the Roof, UpperFloor, Rooms, Gallery and RoomFurniture collections to expose interior spaces. Corresponding Group_ nodes are present in the complete GLB. Select upper wall instances separately when removing a storey. The example uses stretched wall bays and resized lattice inserts where needed.

## Artwork and materials

49 original modules include the stair flights, keyed service counter, canopy bed, shared sleeping platform, lidded hearth and draw well. Eight adapted modules use the local Chinese Doors Windows Screens and Chinese Teahouse libraries. D01, W01 and S03 supply the hinged leaf, lattice window and static screen. The delivered leaf, window and screen have 756, 324 and 4,680 triangles respectively. The lantern, teapot, abacus, bucket and bamboo grouping use the teahouse forms with the shared inn palette. The manifest identifies each source. The sign and room tags use outlines from Noto Sans CJK SC. See the [asset notices](Notices/ASSET_NOTICES.md) for source and licensing details.

The assets use solid-colour PBR materials without external images. OBJ supplies mesh geometry and basic MTL colours. Use GLB or FBX for transform-aware placement. The Godot example provides static collision geometry, level floor colliders, continuous stair ramps and side barriers. The independent modules contain render meshes. Previews 01 through 08 use Cycles studio lighting. The in-engine images use the demo lighting. Walkthrough/godot_walk.mp4 records the continuous guided route, with the corresponding trajectory in walk.json.

## Buyer license

The Qiqiao Inn commercial asset license covers all 57 modules, including the eight adaptations. Buyers may modify them, use them in commercial or noncommercial projects, distribute finished products and share necessary files privately with project collaborators. Standalone redistribution of reusable assets, including modifications, is prohibited. The font retains its own license. [Commercial license](LICENSE.md) · [Font license](Notices/OFL.txt)
