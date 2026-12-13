# UnityGame_sotusei 改善・再採点記録

Unity 2022.3.0f1 · Base: `efec244` · Windows, Direct3D 11

This evaluation uses a new, stricter 100-point rubric. It is not directly comparable to earlier chat scores. Gameplay used Unity Play Mode with virtual keyboard/gamepad inputs and deterministic probes; scripted kills were used for progression checks where noted.

## Independent grade: 81.5 → 90.5 / 100

| Category | Before | Final |
| --- | ---: | ---: |
| Combat input | 15/20 | 18/20 |
| Camera and VFX | 16.5/20 | 18/20 |
| HUD | 12/15 | 14/15 |
| Encounters | 13/15 | 13.5/15 |
| Goals and replay | 12.5/15 | 13.5/15 |
| Stability | 12.5/15 | 13.5/15 |

Stock Unity editor settings/third-party package references in the project are unchanged. Graphics/rendering checks ran in a test copy with separate save data. Exact final source: 39 checks passed, no runtime errors or warnings observed. No Git commit or push.

Remaining deductions: no physical-controller latency check, standalone build or long soak. Some inactive key labels are small, Lightning still intentionally pulls back during the rush, and clustered enemies can obscure individual silhouettes. Result rank criteria and the first-run goal can still be clearer.

## Changes and evidence

- **Combat input (20):** preserve the direction tapped during hit-stop; a later attack cannot overwrite a queued dodge. A fresh light/heavy tap in the last 100 ms of a non-ultimate recovery can start the next action. An existing just-dodge counter, damage and cancel windows are unchanged. 30/54 baseline, 42/54 after the first fix, and 99/99 expanded regression checks at simulated 30/60/120 Hz. Light contact remains 25 HP and 32 ms of local stop in the test setup.
- **VFX and camera (20):** avoid cutting off Astell's hair, keep the lightning rush clear of the large Storm pedestal, prevent lingering effects from preceding elements from invading new portraits, soften square ambient motes, and remove the redundant world announcement during the wind domain. Crown crop 104/392→0/392 probe samples. Previous effects visible during Ice/Wind wind-up: 117/152→0/152. At Lightning frame 72, the final body height proxy is 16.8% of the viewport (baseline 9.2%, initially behind the pedestal).
- **HUD (15):** one prompt set at a time, based on the active input device. Use F/G/Space/Z/Q/E on keyboard in place of pad glyphs; correct the five tutorial prompts and keep the Astell portrait and numeric-free HP gauge. During 16 real hits the sampled shot changed from 14 overlapping numbers to 4 spaced numbers, while HP, kills and gauge matched the baseline. Numeric popups are capped at eight, with priority for highlighted hits. At 960×540, skill keys rose from 9 to 12 px and element labels from 7 to 10 px.
- **Encounters (15):** clamp the wolf bite to the previewed route and restore ground height even when interrupted. Hits outside the preview 2→0 in six frame-rate cases (24–120 Hz). In 24 seeded wave transitions on a flat test arena, reaching an unwarded target before the 2.5 s combo timeout rose from 17/24 to 24/24; close rear spawns fell 18→0. These are geometry and AI probes, not player sentiment scores.
- **Goals and replay (15):** use the same arena names in loadout and loading, make “25 × 4 waves → boss” explicit, and preserve the last mode/arena in the lobby. Verified Standard victory, loss and retry and Storm Endless loss, retry, stored records, and re-opening the prior stage without polluting the normal-mode record.
- **Stability (15):** independent final replay from Title → Meadow Waves 1–4 → boss → save, then Storm Endless → loss → retry. Scripted keyboard/pad contact happened at tick 7; South tap during the stop waited for legal attack frame 9 (tick 22) instead of being lost. Scripted damage assisted progression and boss clear. In one local Editor sample, 243 crowd frame intervals measured a median of 6.13 ms and p95 of 7.68 ms, which are not standalone benchmarks.

## Verify from the project

Open `Assets/Scenes/TitleScene.unity`, enter Play, start and deploy. In the arena, try F/G/Space/Z/Q/E, connect a controller and press a combat button to see the prompt set change, then re-use the keyboard. Use an Endless run and retry to confirm the best stays visible while the current score resets. Check the four elements across two separate loadouts. Do not treat Editor frame times as an FPS promise or virtual inputs as a measurement of physical controller latency.

