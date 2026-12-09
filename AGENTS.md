# AGENTS.md

Shared project context and engineering guidelines for AI coding agents working in this repository (**Antigravity** loads this file automatically; **Claude Code** imports it from `CLAUDE.md`).

---

## 1. Project Overview

A 2D pixel-art platformer built with **Unity 6** (`6000.3.14f1`) in C#. The player runs, jumps, climbs ladders, swims underwater with a breath mechanic, collects three power-ups (**Snorkel**, **Shoes**, **Potion / Laser Eyes**), and defeats patrolling enemies and a boss to advance to the next level.

### Tech Stack & Packages (`Packages/manifest.json`)
- **Engine:** Unity `6000.3.14f1` (Unity 6)
- **Language:** C# (Unity MonoBehaviour architecture, no custom `.asmdef` assemblies yet)
- **Physics:** 2D Physics (`Rigidbody2D`, `BoxCollider2D`, trigger zones, `Physics2D.OverlapCircle` / `Raycast`)
- **Input:** Unity Input System `1.19.0` (`Assets/Input System/PlayerInputActions.inputactions`), invoked via `PlayerInput` **SendMessages** (`OnMove`, `OnJump`, `OnFire`)
- **Camera:** Cinemachine `2.10.7` (with `Assets/State-Driven Camera Blends.asset`)
- **UI:** Unity UI (`com.unity.ugui` `2.0.0`) + TextMeshPro
- **2D Suite:** `com.unity.feature.2d` `2.0.2` (Tilemaps, 2D Sprites, Animation)

---

## 2. Repository Layout

```text
Assets/
  _Animations/
    controllers/
      Player/          # Player.controller + OverrideControllers (Snorkel, Shoes, Complete)
      Enemies/         # Enemy_Small.controller, Boss_Enemy.controller
    Player/            # base/, snorkel/, shoes/, complete/ clips
    Enemies/           # Enemy_Small_Move.anim, Boss_Enemy.anim
  Characters/          # Character sprites
  ColorSkies/          # Sky/background art
  Input System/        # PlayerInputActions.inputactions, InputSystem.inputsettings.asset
  Materials/           # Physics/visual materials (e.g., death friction material)
  MusicAndSfx/         # Audio clips (royalty-free; preserve license files) + UI/ (retro pixel UI click & popup SFX; win = `SFX_Win_Fanfare`, lose = `SFX_Lose_FallThud`, original 8-bit synth)
  pixelArt/            # Pixel-art sprites
  PowerUps/            # Power-up sprites
  _Prefabs/            # Dylan, EnemySmall, BossEnemy, Laser, Snorkel, Shoes, Potion, WaterSplashEffect, UI/SettingsUI, UI/WinUI, UI/LoseUI
  _Scenes/             # HomeScene, LoadingScene, Level1, Level2, Level3
  _Scripts/            # Gameplay scripts (9 files) + UI/ (SceneLoader, LoadingScreenController, HomeMenuController, SettingsManager, SettingsPopupController, WinPopupController, LosePopupController, UIAudioPlayer, LevelProgress, UITime)
  _DemoCapture/        # Editor-only demo-video recorder: DemoDirector.cs (#if UNITY_EDITOR) + Editor/DemoVideoMenu.cs
  Tiles/               # Tilemap palettes & tile assets (e.g., Vania)
  UI/                  # Pixel-art UI sprites (Sprites/)
ProjectSettings/       # EditorBuildSettings.asset, TagManager.asset, Physics2DSettings.asset, etc.
Packages/              # manifest.json, packages-lock.json
```

### Build Scene Order (`ProjectSettings/EditorBuildSettings.asset`)
0. `Assets/_Scenes/HomeScene.unity`
1. `Assets/_Scenes/LoadingScene.unity`
2. `Assets/_Scenes/Level1.unity`
3. `Assets/_Scenes/Level2.unity`
4. `Assets/_Scenes/Level3.unity`

When a boss dies, `PlayerMovement.Win()` pauses for `0.55s` and opens `WinPopupController` (`WinUI.prefab`) showing Clear Time, collected Power-Ups, and actions (`NEXT LEVEL` / `PLAY AGAIN` via `LoadingScene`, `REPLAY`, `HOME`). If no `WinPopupController` is in the scene, it falls back to `winText` and auto-loads the next scene after 5 seconds.

When Dylan dies (`PlayerMovement.Die()` on layers `Enemy`/`Hazards`, or `Drown()`), `HandleDeath(DeathCause)` waits `1.2s` for the Dying animation and opens `LosePopupController` (`LoseUI.prefab`). The cause is read from contacts before the death collider shrinks: a contact with `BossMovement` → `Boss`, any other `Enemy` → `Slime`, otherwise `Hazards` → `Spikes`; drowning → `Drowned`. If no `LosePopupController` is in the scene, it falls back to reloading the scene after 3 seconds. Always register newly added playable scenes in `EditorBuildSettings.asset`.

---

## 3. Gameplay Architecture (`Assets/_Scripts`)

All scripts live directly under `Assets/_Scripts/` in the global namespace (no namespaces currently used).

| Script | Attached To | Responsibility |
| :--- | :--- | :--- |
| `PlayerMovement.cs` | `Dylan` prefab | Core player controller: horizontal movement, jumping, ladder climbing, underwater physics/gravity, breath/drowning, power-up states & `AnimatorOverrideController` swapping, laser firing, moving-platform parenting, water splash FX, death & win coroutines. |
| `WaterDetector.cs` | `Dylan/WaterDetector` child | Trigger collider checking layer `Water`; calls `playerMovement.SetUnderwater(bool)`. |
| `MouthWaterDetector.cs` | `Dylan/MouthWaterDetector` child | Trigger collider checking layer `Water`; calls `playerMovement.SetMouthUnderwater(bool)` to drive breath drain/refill. |
| `PowerUp.cs` | `Snorkel`, `Shoes`, `Potion` prefabs | Defines `PowerUpType` enum (`Snorkel`, `Shoes`, `Potion`). On trigger with tag `"Player"`, calls `SetInfiniteBreath`, `SetJumpMultiplier`, or `EnableLaserEyes` on `PlayerMovement`, then destroys itself. |
| `Laser.cs` | `Laser` prefab | Fired from `Dylan/LaserEyes`. Reads `player.transform.localScale.x` on `Start()`, moves horizontally, damages tag `"Enemy"` via `EnemyHealth.TakeDamage(1)` (guarded by `hasHit`), then destroys itself on any trigger hit. |
| `EnemyMovement.cs` | `EnemySmall` prefab | Patrols horizontally via `linearVelocity.x`; flips direction and `localScale.x` on `OnTriggerExit2D`. |
| `BossMovement.cs` | `BossEnemy` prefab | Same patrol logic as `EnemyMovement`, except `OnTriggerExit2D` ignores colliders tagged `"Laser"` so projectiles do not make the boss turn around. |
| `EnemyHealth.cs` | `EnemySmall` (`maxHealth: 1`), `BossEnemy` (`maxHealth: 15`, `isBoss: true`) | Tracks HP, flashes `SpriteRenderer` red on hit, calls `PlayerMovement.Win()` when `isBoss` dies, then destroys the GameObject. |
| `MovingPlatform.cs` | Moving platform GameObjects | Coroutine moving horizontally between `leftX` and `rightX` with `pauseTime` at each end. Player sticks to it via parenting on collision with tag `"MovingPlatform"`. |
| `UI/SceneLoader.cs` | Static utility | Stores target scene/stage label and routes transitions through `LoadingScene.unity` with safe fallback (`HomeScene` → `Level1SceneName` → first non-loading scene in Build Settings). |
| `UI/LoadingScreenController.cs` | `LoadingCanvas` in `LoadingScene` | Async scene loading with animated Dylan power-up progression (`Base → Snorkel → Shoes → Complete`), progress bar, pickup FX, ambient bubbles, and rotating gameplay tips. |
| `UI/HomeMenuController.cs` | `HomeCanvas` in `HomeScene` | Symmetrical pixel-art main menu (`PLAY`, `LEVELS` modal for `Level1`–`Level3`, `SETTINGS` opening `SettingsUI` in non-gameplay mode, `QUIT`, Controls bar) with live idle animations for Dylan, Slime, floating Power-Ups, and rising bubbles. Level lock (via `LevelProgress`): `PLAY` starts the first uncleared level (label `CONTINUE  LEVEL n`), the `LEVELS` modal greys out locked cards (`LOCKED` + `UI_IconLock`, `Clear Level n first`, click = shake + red hint in the Controls bar) and adds a yellow `CLEARED` badge; a runtime `CLEARED ■■□ n / 3` row sits under the menu card. `lockIconSprite` is wired in `HomeScene`. |
| `UI/LevelProgress.cs` | Static utility | Level unlock progress in `PlayerPrefs` (`LevelProgress.ClearedCount`, 0–3). `PlayerMovement.Win()` calls `MarkCleared(activeScene)` when the boss dies; Level N+1 unlocks after Level N. `ResetProgress()` clears it. |
| `UI/SettingsManager.cs` | Static utility (`AutoInitialize`) | Persists and applies Master/Music/SFX volumes (`AudioListener` + scene `AudioSource` scaling) and Fullscreen toggle via `PlayerPrefs` across scene loads. |
| `UI/SettingsPopupController.cs` | `_Prefabs/UI/SettingsUI.prefab` | Reusable top-right Settings gear button + pause/settings modal (`Esc` toggle, non-stretching segmented sliders, mute buttons, Fullscreen, Reset, Controls reference, Resume/Restart/Home). |
| `UI/WinPopupController.cs` | `_Prefabs/UI/WinUI.prefab` | Symmetrical level-clear / final victory modal (`sortingOrder: 110`) triggered by `PlayerMovement.Win()`: animated Dylan celebration, Clear Time, 3 Power-Up slots (`Snorkel`/`Shoes`/`Potion`), and `NEXT LEVEL` (or `PLAY AGAIN` on final stage) / `REPLAY` / `HOME` actions. |
| `UI/LosePopupController.cs` | `_Prefabs/UI/LoseUI.prefab` (in Level1–3) | Game-over modal paired with WinUI (`sortingOrder: 120`, red `#EF233C` accent): `LEVEL N FAILED`, `STAGE n / total  \|  ATTEMPT k` (static per-scene attempt counter), fallen-Dylan sprite matching the power-up state with dizzy stars (bubbles when drowned), `CAUSE` chip + per-cause `TIP`, Time Survived (`Time.timeSinceLevelLoad`), 3 Power-Up slots, `TRY AGAIN` (reload scene) / `HOME`. Enter = retry, Esc = home; pauses with `timeScale 0`. Defines the `DeathCause` enum. Wired with `SFX_Lose_FallThud` (lose) & `UI_ButtonClick` (click). |
| `UI/UIAudioPlayer.cs` | Runtime `DontDestroyOnLoad` singleton | Persistent 2D `AudioSource` (`ignoreListenerPause = true`, scales linearly by `SettingsManager.SfxVolume`) so button clicks and popup SFX (`Assets/MusicAndSfx/UI/`) never cut off across scene transitions. |
| `UI/UITime.cs` | Static utility | Pause-proof UI time (`DeltaTime`, `Now`, `Wait(s)`). Equals `Time.unscaledDeltaTime`/`unscaledTime` in normal play; while `Time.captureDeltaTime > 0` (demo recording) it advances by the capture step. **Use it instead of `Time.unscaledDeltaTime` / `WaitForSecondsRealtime` in UI animation code** so recorded videos keep correct UI speed. |
| `_DemoCapture/DemoDirector.cs` + `Editor/DemoVideoMenu.cs` | Editor only (`Tools > Demo Video > Record Full Demo`) | Scripted demo video: forces a 1920×1080 Game view, locks `Time.captureFramerate = 30`, drives the real menus/popups (fake pixel cursor + `ExecuteEvents`), gameplay (sets `PlayerMovement.moveInput` / calls `OnFire` via reflection), lose, boss fight, win, Level 2, then a title end card. Encodes `Recordings/DylansAdventure_Demo.mp4` with `UnityEditor.Media.MediaEncoder`; audio is mixed offline from WAVs in `Temp/DemoAudio/` (create with macOS `afconvert -f WAVE -d LEI16@48000 -c 2`: `music`, `jump`, `powerup`, `shoot`, `UI_ButtonClick`, `UI_PopupOpen`, `UI_PopupClose`, `SFX_Lose_FallThud`, `SFX_Win_Fanfare`). Backs up and restores PlayerPrefs (level progress, settings). Preview JPGs go to `Temp/DemoFrames/`, progress to `Temp/demo_status.txt`. Depends on Level1 coordinates (slime platform, power-ups, boss arena), so re-check it after editing Level1. |

### Key Prefab Hierarchy (`Dylan.prefab`)
- Root `Dylan` (Tag: `Player`, Layer: `Player` [8]) — `PlayerMovement`, `PlayerInput` (`SendMessages`), `Rigidbody2D`, `BoxCollider2D`, `Animator`
  - `GroundCheck` — Transform used with `Physics2D.OverlapCircle` against `groundLayer`
  - `LaserEyes` — Spawn transform for `Laser` prefab
  - `WaterDetector` — Body water trigger (`WaterDetector.cs`)
  - `MouthWaterDetector` — Mouth/breath water trigger (`MouthWaterDetector.cs`)
  - `SFX` — Audio source holder

---

## 4. Tags, Layers, Sorting Layers & Animator Parameters

Exact names from `ProjectSettings/TagManager.asset` and code — **do not typo or rename without updating both scripts and scene/prefab assets**:

- **Tags:** `Player` (built-in), `Enemy`, `Laser`, `MovingPlatform`, `Water`, `LadderEnter`
- **Physics Layers:**
  - `4`: `Water`
  - `6`: `Ground`
  - `7`: `Climbing`
  - `8`: `Player`
  - `9`: `Background`
  - `10`: `Enemy`
  - `11`: `PowerUps`
  - `12`: `Hazards`
  - `13`: `Lasers`
- **Sorting Layers (back → front):** `Default`, `Background`, `PowerUps`, `Water`, `Climbing`, `Hazards`, `Player`, `Enemies`, `WaterOverlay`, `Platforms`
- **Player Animator Parameters:**
  - `isRunning` (`bool`)
  - `isJumping` (`bool`)
  - `isClimbing` (`bool`)
  - `climbSpeed` (`float`)
  - `Dying` (`trigger`)
- **Input Actions (`Player` map):** `Move` (`Vector2`), `Look` (`Vector2`), `Fire` (`Button`), `Jump` (`Button`)

---

## 5. Unity 6 & Codebase Conventions

### API & Coding Standards
- **Use Unity 6 Physics2D APIs:** Always use `Rigidbody2D.linearVelocity` (not the obsolete `.velocity`).
- **Prefer `FindFirstObjectByType<T>()`** for new scene lookups instead of obsolete `FindObjectOfType<T>()` (note: existing `EnemyHealth.cs` and `Laser.cs` still use `FindObjectOfType<PlayerMovement>()`).
- **Preserve serialized field names:** Existing `[SerializeField]` fields are wired in `Level1.unity`, `Level2.unity`, `Level3.unity`, and prefabs (`Dylan.prefab`, `BossEnemy.prefab`, etc.). Never rename a `[SerializeField]` field without adding `[FormerlySerializedAs("oldName")]` or updating all referencing assets.
- **Avoid per-frame allocations and `Debug.Log` spam** in `Update()`/`FixedUpdate()`.
- **Keep scripts modular:** Prefer small focused components rather than adding unrelated systems into `PlayerMovement.cs` (which is already ~490 lines).

### UI Changes — Mandatory Preview & Approval Gate
- **Always preview UI before applying to the game:** Whenever creating or modifying UI (HUD, menus, popups, overlays, layout, styling, or UI art/assets), **do NOT apply changes directly to Unity scenes, prefabs, or UI scripts first**.
- First, generate and present a **UI preview** (e.g., visual mockup, rendered image, or interactive preview) to the user for review.
- **Wait for explicit user approval** before integrating the UI into the Unity project. If the user asks for adjustments, revise and re-present the preview until approved.
- **Preview format:** use the game's real character/power-up sprites and palette. Claude Code: a self-contained interactive `.html` (no blocked CDNs, assets inlined). Antigravity: the built-in `generative_ui` skill (`<agent-embed>`).

### uGUI Pixel-Art Standards
- uGUI `Canvas` (Screen Space - Overlay) + `CanvasScaler` (Scale With Screen Size, `1920×1080`, Match `0.5`) + TextMeshPro + `InputSystemUIInputModule`.
- Fully qualify `UnityEngine.UI.Image`, `UnityEngine.UI.Button`, `UnityEngine.UI.Slider` to avoid clashes with `UIElements`.
- Pixel-art UI sprites live in `Assets/UI/Sprites/`: `FilterMode.Point`, Uncompressed, no mipmaps; `spritePixelsPerUnit = 50` for 9-slice/tiled sprites so borders stay crisp.
- Segmented progress bars/sliders use `Image.Type.Filled` (`Horizontal`, origin `Left`) over a fixed segmented sprite — never stretch `anchorMax.x` (it distorts segments).
- No Unicode emoji/symbols (`⚙`, `🔊`, `✕`…) in TextMeshPro — `LiberationSans SDF` lacks the glyphs; draw 16×16 pixel-art PNG icons (`FilterMode.Point`) instead.
- Turn off `raycastTarget` on decorative images/text.

### UI Self-Verification After Integration
1. Compile and confirm the Unity Console shows 0 errors.
2. Enter Play Mode and capture real Game View screenshots of several states (e.g. 18% / 52% / 100%, popup open/closed). Note: camera renders do not include Screen Space - Overlay canvases; use `ScreenCapture.CaptureScreenshot` in Play Mode. Play Mode only advances while the Unity Editor window is focused (agents driving it over MCP from another app get ~1 frame per command); when it can't advance, render the prefab instead: instantiate it into an `EditorSceneManager.NewPreviewScene()`, switch its Canvas to Screen Space - Camera on a camera with a 1920×1080 `RenderTexture`, drive the controller's public `Show…` method, and `ReadPixels` to a PNG in `Temp/`.
3. Review them against the `ui-visual-design.md` checklist (alignment, contrast, no clipped/broken text, no stretching) and do at least 1–2 fix passes before reporting done.
4. Update this file after adding scenes/prefabs/scripts.

### Agent Tooling
- Unity skills: official `unity-agent-plugin` (`using-unity` index + `references/create-ui/` → `create-ui.md`, `ugui-skill.md`, `ui-visual-design.md`, `uitk-skill.md`; also `2d-pixel-perfect`, `optimize-text-mesh-pro`, `sprite-editor`, `craft-game-floors`). Installed for Claude Code at `~/.claude/skills/using-unity/` (UI guides in `references/create-ui/`).
- Editor bridge: the `unity-mcp` MCP server (Unity AI Assistant) — `Unity_RunCommand` (run editor C#: scenes, prefabs, PNG import, Build Settings, Play Mode), `Unity_GetConsoleLogs`, `Unity_Camera_Capture`, `Unity_SceneView_Capture2DScene`.

### Git & Version Control — User Approval Required
- **Never push on your own.** Do not run `git push` (or publish branches, open PRs, or send any change to a remote) unless the user explicitly asks in that conversation. By default, leave pushing to the user (e.g. via GitHub Desktop).
- **Never commit or create branches without asking.** Do not commit, amend, rebase, reset, or create/switch/delete branches without the user’s explicit approval. Leave changes uncommitted in the working tree and tell the user what changed.
- **Single branch:** this repo uses only `main`. Do not create feature branches.
- When a git action seems useful, ask the user first and wait for a clear yes.

### Asset, Prefab & `.meta` Safety
- **Never delete, move, or create files in `Assets/` without respecting Unity `.meta` files.** If creating a new `.cs` script outside Unity Editor, let Unity generate its `.meta` file on next import (do not fabricate GUIDs unless required).
- **Avoid hand-editing `.unity` scenes or `.prefab` YAML** for complex hierarchy/component changes unless you verify exact `fileID` and `guid` references; prefer editing scripts or documenting exact Inspector steps for the user when scene wiring is needed.
- **Never commit generated folders:** `Library/`, `Temp/`, `Obj/`, `Build/`, `Builds/`, `Logs/`, `UserSettings/`, `*.csproj`, `*.sln` (already covered by `.gitignore`).

---

## 6. Known Codebase Quirks & Gotchas

Be aware of these existing behaviors before modifying related systems:
1. **Power-up Animator order (`PlayerMovement.UpdateAnimations`):** Currently checks `(Snorkel && Shoes && Potion)` → `(Snorkel && Shoes)` → `(Snorkel)` → `base`. Picking up Shoes or Potion before Snorkel falls back to `baseController`.
2. **Velocity in `Update()`:** `PlayerMovement`, `EnemyMovement`, and `BossMovement` currently set `myRigidbody.linearVelocity` inside `Update()` rather than `FixedUpdate()`. Keep physics edits consistent or test carefully if refactoring to `FixedUpdate()`.
3. **Breath debug log:** `PlayerMovement.HandleBreath()` logs breath every frame (`Debug.Log`). Do not add further per-frame logs; clean it up if touching breath logic.
4. **Enemy trigger flips:** `EnemyMovement.OnTriggerExit2D` flips on *any* trigger exit (unlike `BossMovement`, which filters `!other.CompareTag("Laser")`).
5. **No automated test suite yet:** `com.unity.test-framework` is installed, but there is no `Tests/` folder or `.asmdef` yet.
6. **Tilemap collider geometry is serialized in the scene:** `Platforms Tilemap` uses `TilemapCollider2D` merged into a `CompositeCollider2D`, whose generated paths are saved in the `.unity` file. If tiles are changed outside the Editor (YAML/script edits, e.g. how `Level2.unity` was made by mirroring `Level1`, formerly `SampleScene`), the old collider shape stays and causes invisible walls/floors. Fix in the Editor: `Tilemap.RefreshAllTiles()`, toggle the `TilemapCollider2D` off/on, `CompositeCollider2D.GenerateGeometry()`, then save the scene.
7. **Level2 layout:** a horizontal mirror of `Level1` (formerly `SampleScene`) (world `X' = 20 - X`), with faster enemies (`moveSpeed 1.6`), faster boss (`3`), faster moving platform (`speed 3`), `maxBreathTime 4`, and two extra small enemies (`EnemySmall (L2-1)`, `EnemySmall (L2-2)`).
8. **Level3 layout:** an original 84×40 cave level built from the TileVania tileset (`Assets/Tiles/Vania/SPA_Rock_Grass_Water_*`, auto-tiled by exposed sides, some tiles flipped via tile matrix), purple-tinted dungeon background, `Sky_1` skybox, teal water overlay. Route (left → right): spike-pit gauntlet with 2 slimes → flooded tunnel that requires the Snorkel → 5-tile wall that requires the Shoes → moving platform over a 12-tile spike pit → shaft down to the Potion → floating boss platform over spikes. Tuning: slimes `moveSpeed 1.8`, boss `3.5`, `maxBreathTime 3.5`. `Water Pit1` BoxCollider2D was set to size (1,1) so the trigger covers every water tile. Enemies only turn at ledges (their front trigger leaves the ground), so give them platforms with drop-off ends, not walls. Slime platforms in the opening gauntlet are 8 and 7 tiles wide: a 5-wide platform with a patrolling slime left almost no safe landing window. Power-up prefabs have their pickup collider below the pivot (`Shoes` collider bottom is 1.5 below the transform, `Snorkel`/`Potion` about 1.0), so place them so the collider bottom sits on the floor surface (e.g. Shoes at floor + 1.55), otherwise they sink into the tiles and cannot be picked up.

---

## 7. Verification Workflow

Because C# compilation and scene serialization are managed by the Unity Editor:
1. Double-check C# syntax, `using` directives, Unity 6 API compatibility, and exact Tag/Layer/Animator parameter names after every script edit.
2. Verify no serialized Inspector bindings were broken.
3. Ask or remind the user to test in **Unity Editor** (check Console for compile warnings/errors and verify gameplay in Play Mode across `Level1.unity`, `Level2.unity` and `Level3.unity`).
4. When changing architecture, scripts, scenes, tags, layers, or conventions, **update this `AGENTS.md` file** so both Claude and Antigravity stay in sync.
