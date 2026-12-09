# Dylan's Adventure

**Dylan's Adventure** is a 2D pixel-art platformer made with **Unity 6**. Dylan runs, jumps, climbs ladders and swims through three levels. In each level he collects three power-ups and uses them to defeat the boss at the end.

[![Watch the demo video on YouTube](https://img.youtube.com/vi/JDSASyuBusU/maxresdefault.jpg)](https://youtu.be/JDSASyuBusU)

▶ **Demo video:** [https://youtu.be/JDSASyuBusU](https://youtu.be/JDSASyuBusU)

## Gameplay

**Goal:** collect the 3 power-ups, then defeat the boss with your laser eyes to clear the level.

Each level mixes dry platforming with flooded tunnels. Swimming is slower and floatier, and Dylan drowns if he stays underwater too long. The power-ups are what let you get through the harder parts of the route.

### Controls

| Action | Keyboard / mouse | Gamepad |
|--------|------------------|---------|
| Move | A / D or Left / Right | Left stick / D-pad |
| Jump | Space | South button |
| Climb ladders | W / S or Up / Down while on a ladder | Left stick up / down |
| Shoot laser | Left mouse button (needs the Potion) | Right trigger |
| Pause / settings | Esc or the gear button (top right) | - |

On the Game Over popup, **Enter** retries and **Esc** goes back Home.

The bindings are defined in `Assets/Input System/PlayerInputActions.inputactions` and can be changed there.

### Power-ups

| Item | Effect |
|------|--------|
| Snorkel | Infinite breath underwater |
| Shoes | Jump 1.5x higher |
| Red Potion | Laser eyes, so you can shoot slimes and the boss |

Dylan's sprite and animations change as he picks up each item.

### Hazards and enemies

- **Air meter:** an oxygen bar drains while Dylan's mouth is underwater and refills when he surfaces. If it runs out, he drowns.
- **Slimes:** they patrol their platform and turn around at the edges. One laser hit kills them, and touching one kills Dylan.
- **Spikes:** touching them kills Dylan.
- **Moving platforms:** they slide between two points and carry Dylan across spike pits.
- **Boss:** it patrols its arena, takes 15 laser hits, and flashes red when hit. Defeating it clears the level.

### Levels

| Level | Description |
|-------|-------------|
| Level 1 | The original level: platforming, a flooded section, and the boss arena |
| Level 2 | A mirrored version of Level 1 with faster slimes, boss and platform, less air, and two extra slimes |
| Level 3 | An original cave level with a spike gauntlet, a flooded tunnel that needs the Snorkel, a high wall that needs the Shoes, a moving platform over a spike pit, and a floating boss platform |

Levels unlock in order: clearing Level N unlocks Level N+1. Progress is saved between sessions.

## Menus and popups

- **Loading screen:** shown between scenes. It has a progress bar, an animated Dylan who picks up the power-ups as the bar fills, and rotating gameplay tips.
- **Home menu:** has the buttons below, plus a controls bar and a cleared-levels counter.
  - **PLAY** continues from the first uncleared level.
  - **LEVELS** opens level select, where locked levels are greyed out and cleared ones get a badge.
  - **SETTINGS** opens the settings popup.
  - **QUIT** exits the game.
- **Settings / pause popup:** Master, Music and SFX volume sliders with mute buttons, a Fullscreen toggle, Reset to defaults, and a controls reference. In a level it also offers Resume, Restart and Home. Settings are saved between sessions.
- **Win popup:**
  - shows the clear time and the power-ups collected;
  - offers **NEXT LEVEL** (or **PLAY AGAIN** after the last level), **REPLAY** and **HOME**.
- **Game Over popup:**
  - shows the level, the attempt number, the cause of death (slime, boss, spikes or drowning) with a matching tip, the time survived and the power-ups collected;
  - offers **TRY AGAIN** and **HOME**.

## Project overview

| | |
|---|---|
| Engine | Unity 6 (`6000.3.14f1`) |
| Language | C# |
| Physics | 2D (Rigidbody2D, colliders, trigger zones) |
| Input | Unity Input System |
| Camera | Cinemachine |
| UI | uGUI + TextMeshPro, pixel-art UI sprites |
| Levels | Tilemaps (2D feature set) |

### Scenes (`Assets/_Scenes`, in build order)

1. `HomeScene`: main menu
2. `LoadingScene`: loading screen used for every scene change
3. `Level1`
4. `Level2`
5. `Level3`

### Gameplay scripts (`Assets/_Scripts`)

| Script | Role |
|--------|------|
| `PlayerMovement` | Movement, jumping, climbing, swimming, breath, power-up state, lasers, moving platforms, death and win |
| `WaterDetector`, `MouthWaterDetector` | Tell the player when the body or the mouth is in water |
| `PowerUp` | Pickup that applies Snorkel, Shoes or Potion on contact |
| `Laser` | Projectile fired from the eyes; damages enemies on hit |
| `EnemyMovement`, `BossMovement` | Patrol movement and direction flip |
| `EnemyHealth` | Hit points, red hit flash, and the win trigger when the boss dies |
| `MovingPlatform` | Back-and-forth platform with a short pause at each end |

### UI scripts (`Assets/_Scripts/UI`)

| Script | Role |
|--------|------|
| `SceneLoader` | Sends every scene change through the loading screen |
| `LoadingScreenController` | Async loading with the animated progress bar and tips |
| `HomeMenuController` | Main menu, level select and level locks |
| `LevelProgress` | Saves which levels are cleared (`PlayerPrefs`) |
| `SettingsManager` | Saves and applies volume and fullscreen settings |
| `SettingsPopupController` | Settings / pause popup and the gear button |
| `WinPopupController` | Level-clear popup |
| `LosePopupController` | Game Over popup and death causes |
| `UIAudioPlayer` | Persistent player for button and popup sounds |
| `UITime` | Pause-proof UI timing helper |

### Prefabs (`Assets/_Prefabs`)

- **Gameplay:** `Dylan`, `EnemySmall`, `BossEnemy`, `Laser`, `Snorkel`, `Shoes`, `Potion`, `WaterSplashEffect`
- **UI:** `UI/SettingsUI`, `UI/WinUI`, `UI/LoseUI`

## Running the project

1. Install **Unity Hub** and **Unity 6000.3.14f1** (or a compatible Unity 6 version).
2. Clone this repository:
   ```bash
   git clone https://github.com/logxhl/Dylans-Adventure.git
   ```
3. Add the folder in Unity Hub and open it. The first import takes a few minutes.
4. Open `Assets/_Scenes/HomeScene.unity` and press **Play**.

To test a single level, you can also open `Level1`, `Level2` or `Level3` directly and press Play.

## Demo video

The project includes an editor-only recorder in `Assets/_DemoCapture`. In the Unity Editor, choose **Tools > Demo Video > Record Full Demo**.

It plays through the whole game automatically:
- the loading screen and Home menu;
- level select and settings;
- gameplay with each power-up;
- a Game Over, the boss fight and the Win popup;
- a title card at the end.

The result is saved to `Recordings/DylansAdventure_Demo.mp4` (1080p, 30 fps). The `Recordings/` folder is not tracked by git. Watch the published video on YouTube: [https://youtu.be/JDSASyuBusU](https://youtu.be/JDSASyuBusU).

## Credits

Music and sound effects come from free, royalty-free sources (`Assets/MusicAndSfx`). The UI click, popup, win and lose sounds in `Assets/MusicAndSfx/UI` are original 8-bit synth sounds. Check the original sources' licenses before reusing any audio.
