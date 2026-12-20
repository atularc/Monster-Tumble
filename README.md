<p align="center">
  <img src="Marketing/CrazyGames/cover_landscape_1920x1080.png" alt="Monster Tumble" width="100%">
</p>

<h1 align="center">Monster Tumble</h1>

<p align="center">
  <b>Aim. Fire. Watch them tumble.</b><br>
  A portrait physics puzzle game for the web, built with Unity.
</p>

<p align="center">
  <img alt="Unity" src="https://img.shields.io/badge/Unity-6000.3.17f1-222?logo=unity">
  <img alt="Platform" src="https://img.shields.io/badge/platform-WebGL-4a7bd1">
  <img alt="Build size" src="https://img.shields.io/badge/web%20build-8.4%20MB-2f9a5c">
  <img alt="Levels" src="https://img.shields.io/badge/levels-75-ff962a">
</p>

---

## About the game

Cheeky monsters have built wobbly towers on floating islands. Your log cannon can't hurt them, but it can smash the blocks they stand on. Pick the right block, set off the TNT, and let real physics do the rest. A monster only counts once it falls off the island.

- **75 levels** in 3 worlds, each one checked to be winnable
- **Real physics:** wood, ice, stone and steel blocks, posts, planks, see-saws and TNT
- **Limited balls** per level: look first, then shoot
- **Undo** a bad shot and try another plan
- **Progress saves automatically**
- **Tiny download:** the whole web build is about 8.4 MB

<p align="center">
  <img src="Marketing/CrazyGames/cover_portrait_800x1200.png" alt="Portrait cover" width="32%">
  &nbsp;
  <img src="Marketing/CrazyGames/cover_square_800x800.png" alt="Square cover" width="40%">
</p>

### Worlds

| # | World | Levels |
|---|-------|--------|
| 1 | Jungle Cliffs | 1 – 25 |
| 2 | Snowy Peaks | 26 – 50 |
| 3 | Desert Canyon | 51 – 75 |

## Controls

| | Aim | Fire | Cancel |
|---|---|---|---|
| **Mouse** | Press and drag | Release | Release at the bottom edge, press `Esc` or right-click |
| **Touch** | Drag anywhere; the target moves like a trackpad, so your finger never covers it | Lift your finger | Slide to the bottom edge, or just tap |

Buttons: **Restart** (bottom left) and **Undo last shot** (bottom right).

The game is portrait. On wide screens (desktop, CrazyGames' player, a sideways phone) it stays portrait in the middle with dark side bars, so nothing ever stretches.

## Repository layout

```
.
├── MonsterTower/                 Unity project (open this folder in Unity Hub)
│   ├── Assets/_Game/Scripts/     Game code (Game, Board, Monsters, Ui, Sfx, Data …)
│   ├── Assets/_Game/Resources/   Art, fonts and level data loaded at runtime
│   ├── Assets/WebGLTemplates/    Web page template (loading screen, portrait column)
│   ├── Build/Web/                Release web build (any static host, e.g. Vercel)
│   └── Build/CrazyGames/         CrazyGames upload files (.br)
├── monster-tower-art/            Art pipeline
│   ├── tools/                    Image generation, cut-out, logo and cover scripts
│   ├── raw/                      Raw renders (sources for every sprite)
│   ├── hud/                      Logo, HUD and button work
│   └── covers/                   Cover compositions
└── Marketing/CrazyGames/         Store covers and preview videos
```

## Building

1. Open `MonsterTower/` in **Unity 6000.3.17f1** with the Web build module installed.
2. Build with the project's editor tool, `MonsterTower.EditorTools.Setup.BuildWeb()`. It applies the player settings (Brotli, no splash screen, the `Monster` web template) and writes to `MonsterTower/Build/Web`.

Settings that matter:

- **Compression:** Brotli with decompression fallback, so it runs on any static host without special headers.
- **Exceptions:** caught without stack traces, so a stray error is logged and the game keeps running instead of halting.
- **Textures:** sizes are multiples of 4 and crunch-compressed, which keeps the build under 10 MB.

## Deploying

**Vercel / any static host.** Upload the contents of `MonsterTower/Build/Web`.

**CrazyGames.**
- Upload the `MonsterTower/Build/CrazyGames` files as the `Build` folder. This build is made with decompression fallback off, so the files are plain `.br`.
- Answer the form:
  - Progress save: *PlayerPrefs*
  - Mobile: supported
  - Orientation: portrait or both
- Covers and preview videos are in [`marketing/crazygames`](Marketing/CrazyGames):

| File | Size |
|---|---|
| `cover_landscape_1920x1080.png` | 1920 × 1080 |
| `cover_portrait_800x1200.png` | 800 × 1200 |
| `cover_square_800x800.png` | 800 × 800 |
| `preview_landscape_1920x1080.mp4` | 1920 × 1080, 20 s |
| `preview_portrait_1080x1620.mp4` | 1080 × 1620 (2:3), 20 s |

## Testing

- **Win check:** `MonsterTower.ShotRecorder.PlayAll(from, to)` plays each level with its stored winning shots and writes `Logs/play/result.txt`.
- **Stress test:** open a web build with `?stress&from=1&to=75&runs=3` in the address. It plays every level by itself with random shots and finger drags, and logs any error.
- **Gameplay video:** `MonsterTower.ShotRecorder.Video(levels, dir, seconds)` records frames at 30 fps.

## Art pipeline

The art was rendered locally with ComfyUI (Qwen-Image), then cut out and sized by the scripts in `monster-tower-art/tools`:

- `gen.py <jobs.json>` renders the jobs in a JSON file into `raw/`. It waits for an idle queue and skips files that already exist.
- `process.py` cuts renders off their backdrop and fits them to the sizes the game draws.
- `covers.py` and `cover_wide.py` build the store covers from the key art, the logo and cut-out game pieces.

Style: cute chunky cartoon toys with a soft clay-and-vinyl look. No realistic fur, no realistic metal.
