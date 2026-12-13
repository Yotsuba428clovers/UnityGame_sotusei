# Astell: Unity character setup

Astell is the only player model used in `TitleScene`, deployment preparation, `battleScene` and `StormCourt`. No Unity-chan model or portrait is assigned in those scenes. Project assets used by existing battle clips are intentionally retained.

## Maya sources
- Mesh, skin and facial rig: `main_chara_rig.mb`. Scene files are never saved by the export or integration.
- Active textures: skin, hair, cloth, attachment and blade base color. The skin map comes from the path connected in Maya, not the alternate copy with the same filename.
- The URP shader `Astell/Maya Toon` recreates the primary Toon material's sRGB maps, linear base gain, face-light ramps and two-sided surfaces. Hair uses geometric normals because split imported normals caused bands. Maya viewport and URP are separate renderers; this is a validated visual match, not a copy of the Maya renderer or every optional effect pass.
- Running: `Astell_run_cycle.mb`, saved 2026-12-13 21:58 JST. Frames 1–17 at 30 fps, length 0.533 seconds. `AstellNativeRun.asset` stores the original local motion of the 169 deformation joints and two wrapper transforms. The existing controller sets the gameplay timing and applies the native pose only for the run visual. No Animator root motion drives the CharacterController. Idle, attack, dodge and hit timing are retained.
- Title and preparation stance: frame 0 of `rig/main_chara_rig_posing3.mb`, including the sword in its authored grip. The title uses the same prefab as battle, with a baked stance and independently animated facial shapes.

## Facial controls
- The compatible FBX contains 46 morph channels on 12 meshes, including the right lower-lash 50% intermediate shape. The two unconnected source targets remain unconnected.
- In the `AstellFace` component, animate the nine source sliders (0–1): `blink_L`, `blink_R`, `mouse_A/I/U/E/O`, `surprised`, and `Stinking`. They drive the 44 connected channels. Automatic blink and battle reactions can be disabled independently. This restores the authored facial controls; it does not add dialogue or lip sync.
- The HP portrait is rendered from the corrected Astell model. The old portrait is not referenced by the battle HUD.

## Verification
- Unity 2022.3.0f1: 49 skinned meshes, five materials, all 46 morph channels. Compared neutral and authored running frames with Maya, including skin, clothing, hands, boots and original sword. Title/prepare/both battles verified in Play Mode, including four consecutive run loops, 90-degree turn, return to idle, a light attack that damaged an enemy, and dodge.
- Test entry: open `TitleScene`, Play, then select Start and deploy. Use WASD to move, F to attack and Space to dodge. This does not publish or commit the project.


---

# Astell: battle presentation pass

Original Maya run poses and facial mapping are unchanged. The displayed character is 10% larger. Both battle scenes use a 4.65m third-person orbit at rest; close packs add up to 0.90m gradually, without changing movement, hitboxes, range, damage, or camera mode controls. Astell's toon shader uses luminance contrast and a narrow cool edge light; it still samples the original Maya textures.

## Element textures
- Fire = `flame`, Ice = `ice`, Lightning = `thander`, Wind = `window`.
- Source: the matching folders in `maya/projects/default/sourceimages`. Cloth, hair (including ornament colors), and attachment slots use the actual authored textures. The four skin maps are identical, so skin and facial shapes stay unchanged.
- `AstellWardrobe` reads the active element for each battle, including ordinary switches, shift-slash and special. Title/preparation show the currently previewed element. It uses renderer material-property overrides, with no per-swap texture loads or material clones.

## Native sword and effects
- Astell does not spawn the previous `MagicSword` cube or attach its blade/ultimate glints. The original skinned sword receives shader light and an elemental glint directly; the actual blade drives the short contact sweep.
- Decorative solid prop effects are replaced by the existing catalog's particles, thin cuts, contact flashes, mist, arcs and short sparks. Frost projectiles, the wind domain boundary, enemy attack tells and other gameplay-readable cues remain.
- Player and enemy damage, ranges, animation events, hit-stop and timing retain their previous rules.
- Start `TitleScene`, then deploy; Q/E select the first/second slot. Four sets are visible across loadouts. The scene files and assets are local, not published.

