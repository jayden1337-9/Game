# UNTAMED

**A procedural voxel survival sandbox for Android, built with Unity.**

UNTAMED replaces the old Forgotten World game direction. The active Unity project is in `unity/`.

## Current foundation
- First-person 3D controller with keyboard and touchscreen controls.
- Procedurally generated terrain using seeded Perlin noise.
- Streamed 8×8 terrain chunks around the player.
- Grass, dirt, stone, wood and leaf blocks.
- Mining and block placement with a reach-limited camera raycast.
- Trees and rolling terrain.
- Local world edits and player-position saves.
- Android landscape build configuration.

## Controls
- PC: WASD to move, mouse right button to look, left click to mine, right click to place, I for inventory.
- Android: on-screen movement, jump, mine, place and inventory controls; drag the right side of the screen to look.
- Select the block type in the inventory before placing.

## Android APK
GitHub Actions builds `UNTAMED.apk` when Unity files change or when the workflow is manually started. Open **Actions → UNTAMED Android APK → latest successful run → Artifacts → UNTAMED-Android-APK** to download it.

The repository must have a valid Unity Personal/Plus/Pro license stored as the GitHub Actions secret `UNITY_LICENSE`. The workflow cannot build until that secret is configured. The artifact is a debug-signed APK for testing, not a Play Store release.

## Unity
- Unity 2022.3.50f1
- Android target: ARM64
- Package ID: `com.jayden1337.untamed`

## Roadmap
Crafting, tools, health and survival, water, caves, richer biomes, improved voxel lighting/materials, sound, settings, and multiplayer are planned. This is an early playable foundation, not a finished Minecraft-scale game.
