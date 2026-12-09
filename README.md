# Dylan's Adventure

**Dylan's Adventure** is a small 2D pixel-art platformer made with **Unity 6**. You run, climb and swim through a single level, grab three power-ups, and use them to defeat the boss at the end.

## Gameplay

The level mixes dry platforming with a flooded section. Swimming changes how the character feels (slower, floatier), and staying under for too long is deadly, so the power-ups are what let you take on the harder parts.

**Goal:** collect the power-ups, fight your way to the boss, and take it down with your laser eyes.

### Controls

| Action | Input |
|--------|-------|
| Move | Arrow keys / WASD |
| Jump | Space |
| Climb ladders | W / S or Up / Down while on a ladder |
| Shoot laser | Left mouse button (needs the Potion) |

Gamepad bindings exist too (left stick to move, South button to jump). Bindings are defined in `Assets/Input System/PlayerInputActions.inputactions` and can be changed there.

### Power-ups

| Item | Effect |
|------|--------|
| Snorkel | You no longer run out of breath underwater |
| Shoes | Higher jump |
| Red Potion | Unlocks laser eyes, so you can shoot enemies and the boss |

The character's animations change as you pick up each item.

### Hazards and enemies

- **Drowning:** the breath bar drains while your mouth is underwater and refills in the air.
- **Enemies and hazards:** touching one triggers the death animation and the scene restarts.
- **Patrolling enemies:** they walk back and forth along their platform and turn around at the edge. One hit from a laser takes them out.
- **Boss:** it patrols the same way but has much more health and flashes red when hit. Defeating it shows the win message and then restarts the level.
- **Moving platforms:** they slide between two points and carry the player with them.

## Project overview

| | |
|---|---|
| Engine | Unity 6 (`6000.3.14f1`) |
| Language | C# |
| Physics | 2D (Rigidbody2D, colliders, trigger zones) |
| Input | Unity Input System |
| Camera | Cinemachine |
| UI | Unity UI sliders and TextMeshPro |

### Scripts (`Assets/Scripts`)

| Script | Role |
|--------|------|
| `PlayerMovement` | Movement, jumping, climbing, swimming, breath, power-up state, death and win |
| `WaterDetector`, `MouthWaterDetector` | Tell the player when the body or the mouth is in water |
| `PowerUp` | Pickup that applies Snorkel, Shoes or Potion on contact |
| `Laser` | Projectile fired from the eyes; damages enemies on hit |
| `EnemyMovement`, `BossMovement` | Patrol movement and direction flip |
| `EnemyHealth` | Hit points, red hit flash, and the win trigger when a boss dies |
| `MovingPlatform` | Back-and-forth platform with a short pause at each end |

## Running the project

1. Install **Unity Hub** and **Unity 6000.3.14f1** (or a compatible Unity 6 version).
2. Clone this repository:
   ```
   git clone https://github.com/logxhl/Dylans-Adventure.git
   ```
3. Add the folder in Unity Hub and open it. The first import takes a few minutes.
4. Open `Assets/Scenes/SampleScene.unity` and press **Play**.

## Credits

Sound effects and music come from free, royalty-free sources. Check the files in `Assets/MusicAndSfx` for their original licenses before reusing them.
