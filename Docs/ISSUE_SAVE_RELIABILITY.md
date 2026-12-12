# Campaign save reliability

## Scope

Strengthen the existing v1 campaign save without changing scenes, combat, inventory costs,
the campaign format, or the training mode. Existing valid v1 saves remain readable.

## Gaps addressed

- Copy-overwrite could truncate the only campaign save if interrupted.
- Equip, unequip, upgrade and consumable changes were not autosaved.
- Skill purchase events could persist the gold deduction before the learned skill.
- The scene-loaded write discarded the checkpoint immediately after Continue restored it.
- Existence alone allowed an unreadable file to look like an available Continue.

## Implementation

- Write UTF-8 JSON to a sibling `.tmp`, flush to disk, then use `File.Replace` for an
  existing primary or a same-directory `File.Move` for the first save. An unsupported
  replacement fails without falling back to destructive copy.
- A valid replaced primary becomes `.bak`. Recovery reads a valid backup if the primary
  is missing or invalid; an invalid primary never overwrites the good backup.
- Validate v1 metadata, campaign scene, collections and finite checkpoint coordinates.
  Do not import unreadable/unsupported data into the current session.
- `ZenithSaveLifecycle` commits inventory/skill/quest events once in LateUpdate,
  including when timeScale is zero. Application pause and quit flush current campaign
  state. Automatic writes are excluded from menu/training scenes and load/reset operations.
- Queue scene-loaded persistence until startup/teleport completes, keeping the checkpoint
  available for another Continue.

## Verification

- Focused PlayMode fixtures: `SaveReliabilityPlayModeTests` and
  `QuestSaveAndMasterStoryPlayModeTests`.
- Failure injection uses an isolated temp-file path occupied by an empty directory;
  primary and backup must remain byte-identical after the failed write.
- Cover backup recovery, corrupt/unsupported JSON, equip/upgrade/consume/unequip,
  coalesced skill purchase, paused autosave, suspend callback and training exclusion.
- All fixtures in Zenith.PlayModeTests now inherit a temporary campaign-save path, with individual
  fixture overrides preserved. Test teardown removes only those isolated save files.
- Logs and continuation checkpoint: `Logs/Save-Reliability/` (gitignored).

## Manual check

1. Open MainMenu and choose Continue or New Game.
2. Obtain/equip a relic, upgrade it, then consume an item. Wait one rendered frame.
3. Return to MainMenu and Continue; verify equipment, level, resources and item count.
4. Continue again and verify the checkpoint still works.
5. Enter Training, change inventory there and return to Continue; campaign progress
   should be unchanged by training autosaves.

## Limits

- Backup recovery restores the previous successful save, not unsaved actions.
- The first save has no previous version to recover until the next successful replacement.
- Durability still depends on OS/filesystem/storage guarantees. No power-loss test on
  physical hardware is claimed.
- Windows Editor batchmode checks do not replace an exported-player playthrough.

## Integration blockers found during the full suite

- The Stage 2 native TerrainData blob was already truncated in HEAD and both earlier
  revisions: 3,583,007 actual bytes versus 3,583,084 declared in its binary header.
  This is consistent with binary newline normalization before the existing Git binary
  attribute fix. Both earlier versions are unusable as recovery sources.
- Rebuilt only that asset from the existing deterministic Stage2TerrainRecipe and seed
  202602, preserving its original `.meta` and GUID. The staged repair asset is removed
  immediately. Scene files, terrain layers and map placement remain untouched.
- Added a byte-length/header assertion to the existing persisted-terrain EditMode gate.
  The repair command refuses to rebuild a readable valid-length asset.
- Updated old locomotion assertions to main's 3ab79e1 tuning: NewMC_Rigged,
  UAL1_Sprint_Tuned, 2.7m/s walk and the scene's -11-degree NewMC pose compensation
  (which overrides the source's +4-degree default). Recovery still must accelerate on the
  cancel frame and reach half walking speed within 100ms with the new 16m/s² acceleration.
  Keep guard/rig/stride, run speed, stopping distance and recovery-window assertions.
- The remaining sprint failure was genuine: the imported player Animator used
  CullUpdateTransforms. Measured foot travel was 0m; switching only to AlwaysAnimate
  restored 1.135m (raw clip 1.177m), without changing the clip or Foot IK algorithm.
  PlayerController now sets AlwaysAnimate for the local player. A regression test hides
  the renderers and compares IK-enabled stride with the raw animated stride.

## Final verification (2026-12-12)

| Run | Result |
| --- | --- |
| Focused02: persistence + existing quest/save tests | 18/18 passed, 0 skipped |
| FullPlayMode03: entire discovered PlayMode suite | 140/140 passed, 0 skipped, exit 0 |
| TerrainEditMode01: world audit | 5/6 passed, 1 existing Stage1 collider failure |

Reports are in `Logs/Save-Reliability/` (gitignored). The full PlayMode run includes
139 main-assembly cases and one pre-existing local playtest. The final stride measures
1.134m with hidden renderers and IK, versus 1.177m without IK; the normal sprint test
measures 1.13m. No screenshot capture flags were enabled.

Known separate issue: Gate6 reports Stage1 `Temple_MeditationBench` collider width
1.259m versus aggregate renderer width about 0.443m (allowed 1.093m). The Stage1 scene
was not changed. Keep this audit failure visible for the map owner to review.

## Intentional files

- `Assets/Scripts/Inventory/ZenithSaveService.cs`
- `Assets/Scripts/Inventory/ZenithSaveLifecycle.cs` and its Unity-generated `.meta`
- `Assets/Scripts/Player/PlayerController.cs` (player Animator culling policy only)
- `Assets/Editor/Stage2SunburnWorldBuilder.cs` (terrain-only recovery entry point)
- `Assets/Materials/Stage2/Stage2_SunburnTerrainData.asset` (original `.meta` unchanged)
- `Assets/Tests/PlayMode/SaveReliabilityPlayModeTests.cs` and its Unity-generated `.meta`
- `Assets/Tests/PlayMode/QuestSaveAndMasterStoryPlayModeTests.cs`
- `Assets/Tests/PlayMode/ZenithPlayModeTests.cs`
- `Assets/Tests/EditMode/Stage2SunburnWorldEditModeTests.cs`
- `Docs/ISSUE_SAVE_RELIABILITY.md`

Unity-generated TMP font/settings changes and auto-deleted orphan QA metas were restored
to their clean pre-session state. Scenes, team controller, FBX files, packages, original
untracked work and Unity Cloud project settings remain untouched. Nothing was staged,
committed or pushed.
