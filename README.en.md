[日本語](README.md) | English

# MISSILE CIRCUS — BEYOND THE SKY

![A white aircraft above the clouds with countless trails spreading behind it](Docs/Images/01_main.jpg)
*77 s, the end of "Breakthrough". Captured from the Windows build*

A 180-second megademo of the sky, and an app that lets you walk through that sky freely. Made with Unity 6 and HDRP.

Aircraft, clouds, smoke, sea, music and even the parts of the interface are computed by the program. Not a single external 3D model, image or recording is used.

- **Watch it as a film** — three minutes with music, in 7 chapters and 39 cuts
- **Stop and walk** — freeze any moment and move into a cloud or next to an aircraft
- **Two styles** — switch between the realistic "Cinematic" and the outlined "Cel" while it plays

**[Download for Windows](https://github.com/kumi0708/unity-missile-circus/releases/latest)** — unpack it and open `MissileCircus.exe`. The same page has the whole film as a video (MP4, 1080p60).

> The aircraft and projectiles are fictional and made for this film. Trails are drawn with the maths of curves. Nothing here reproduces the guidance or performance of real weapons.

## Seven chapters

![One picture from each of the seven chapters](Docs/Images/03_chapters.jpg)

| Seconds | Chapter | What happens |
|---|---|---|
| 0–20 | Prelude | One craft crosses the clouds at dawn |
| 20–50 | Swarm | Hundreds of trails take shape in the sky |
| 50–80 | Breakthrough | Through a corridor of fire and smoke |
| 80–110 | Counterpoint | Curves that cross, weave and part |
| 110–150 | Ascension | From blue to indigo, to the edge of the sky |
| 150–175 | Infinity | Trails become sculptures of light |
| 175–180 | Epilogue | A single light |

The intention behind each cut is in the [storyboard](Docs/STORYBOARD.md) (Japanese).

![Aircraft and flying carriers in a valley of clouds](Docs/Images/02_wide.jpg)
*16 s, "Prelude". The three craft in the distance are carriers 220 m long*

## Two styles

![Top: Cinematic. Bottom: Cel. Same time and viewpoint](Docs/Images/20_styles.jpg)
*66 s, 77 s and 101 s. Top: Cinematic. Bottom: Cel. Time, viewpoint and number of trails are identical*

## Three pages

| Page | What you can do |
|---|---|
| **FILM** | Watch. Play, pause, 0.03x to 2x speed, reverse, single frames, loop |
| **EXPLORE** | Walk through the sky with the free, follow, orbit, trail and overview cameras, and save bookmarks |
| **STUDIO** | Look inside: layers, sections and wireframes of the aircraft, quality, frame times |

![The EXPLORE page](Docs/Images/71_ui_explore_en.jpg)
*EXPLORE: choose a target and a view*

![The STUDIO page](Docs/Images/72_ui_studio_en.jpg)
*STUDIO: remove layers of the picture and inspect how things are made*

![Photo mode](Docs/Images/74_ui_photo_en.jpg)
*Photo mode: change the field of view, roll and exposure, and save at up to 8K (7680×4320)*

The top left corner always shows the measured frame rate, the Unity version, the graphics API, the quality and the resolution. Click it to open build information, the running environment and the architecture of the app.

![The architecture panel](Docs/Images/73_ui_about_en.jpg)
*The architecture tab of "About"*

## Playing with time

![Pausing and jumping around returns to the same picture](Docs/Images/41_time_control.jpg)
*Left: played and paused. Middle: jumped elsewhere and back. Right: the difference, amplified 8 times*

The whole state of the work is a function of time. No particle keeps a record of its past. Wherever you jump, and even in reverse, the same moment always shows the same sky.

## Controls

| Key | Action |
|---|---|
| Space | Play / pause |
| ← → | One frame (with Shift, one second) |
| [ ] | Previous / next chapter |
| - = | Slower / faster |
| Backspace | Reverse on / off |
| 1 – 6 | Director / free / follow / orbit / trail / overview |
| W A S D, Q E | Move, down / up (Shift for fast, Ctrl for slow) |
| Mouse drag, wheel | Look around, distance |
| R | Back to the film's view |
| B | Save the view |
| C | Cinematic / Cel |
| P | Photo mode |
| H | Hide the controls |
| F1 | Help |

A gamepad works as well. The interface is available in Japanese and English.

## Requirements

- Windows 10 / 11 (64-bit)
- A GPU with Direct3D 12 or 11; 6 GB of VRAM or more recommended
- Tested on: GeForce RTX 2060 6 GB, Core i7-9750H, 16 GB of memory, Windows 11
- No network connection needed

Version 1.0.0. The SHA256 of the ZIP is `4d2d3a6ff3257ed19caaf4bbf9f21f6e7c1d3fc68ed6aeff11069720c7e6178e`. The program is not signed, so Windows may ask before it starts.

**Please note** The film contains flashing lights and fast camera movement. "Calm mode" in the settings softens both.

## Performance

![Frame time by chapter](Docs/Images/80_performance_en.svg)

<!-- n:perfshort_en -->

| Quality | Resolution | Style | API | Avg fps | p95 ms | 1% low fps | GPU ms | Other load |
|---|---|---|---|---:|---:|---:|---:|---:|
| High | 1920×1080 | Cinematic | D3D12 | 117.0 | 12.16 | 58.3 | 7.31 | 4.0 |
| Medium | 1920×1080 | Cinematic | D3D12 | 119.2 | 11.30 | 59.0 | 5.95 | 4.3 |
| Low | 1920×1080 | Cinematic | D3D12 | 127.8 | 10.66 | 64.8 | 5.26 | 3.9 |
| Ultra | 1920×1080 | Cinematic | D3D12 | 91.2 | 17.57 | 36.1 | 9.71 | 4.1 |
| High | 2560×1440 | Cinematic | D3D12 | 73.6 | 21.17 | 33.1 | N/A | 3.2 |
| High | 3840×2160 | Cinematic | D3D12 | 36.6 | 42.52 | 16.4 | N/A | 3.3 |
| High | 1920×1080 | Cel | D3D12 | 109.3 | 13.11 | 51.3 | 7.13 | 4.6 |
| High | 1920×1080 | Cinematic | D3D11 | 124.1 | 11.01 | 53.8 | 6.67 | 2.9 |

GeForce RTX 2060, Core i7-9750H, Windows 11. The whole 180 s film at normal speed; rows with several runs show the median. Where a disturbed run was repeated, the one with the least other load is listed. "Other load" is the largest number of processor cores that other programs used during a run. Rows with a high value are slower than they would be on an idle PC.

The display of this PC is 1920×1080, so 2560×1440 and 3840×2160 were drawn at full size without being shown (commit `b336915`). GPU and CPU times are not available with this method. The same method gives 111.1 fps at 1920×1080, close to the result on the screen.
<!-- /n -->

The method and all conditions are in [section 15 of Techniques](Docs/TECHNIQUES.en.md#15-performance).

## Techniques at a glance

[Techniques](Docs/TECHNIQUES.en.md) explains everything in detail, with pictures.

| Area | Method |
|---|---|
| Time | A double-precision clock; the whole state follows from the time |
| Trails | Formulas and splines. The random seed is `708` |
| Aircraft | Lofts through superelliptic sections, and NACA airfoils |
| Sky | Scattering tables (after Hillaire), ray-marched clouds, cloud towers placed by the score |
| Smoke | Particles rebuilt by compute shaders every frame, radix sort, light from six directions, indirect drawing |
| Compositing | Clouds, smoke and air layered by depth in an HDRP custom pass |
| Sound | 72 bars of music synthesised with Burst, and spatial sound |
| Interface | UI Toolkit, built entirely in C# |

![How an aircraft is made](Docs/Images/30_craft_build.jpg)
*Making of an aircraft: section, wireframe, normals, UV, parts, panels, LOD and the finished craft*

![Layers of the composition](Docs/Images/50_smoke_layers.jpg)
*Layers of the picture: aircraft, clouds, smoke and light*

![Clouds from four directions](Docs/Images/61_clouds.jpg)
*The clouds are not a painted background. They are solid from above and from below*

## Compared with the original web version

This work started from [itano-circus](https://github.com/kumi0708/itano-circus), a WebGL piece published by the same author, and was rebuilt for Unity from scratch. No code or assets were carried over.

<!-- n:web_en -->

| 1920×1080, 44 seconds | Web version (realistic) | Unity version (Cinematic, High) |
|---|---:|---:|
| Average fps (frame interval) | 319.1 | 95.9 |
| Average fps (waiting until each frame is complete) | 148.3 | N/A |
| 1% low fps | 39.7 | 51.1 |
| p95 ms | 7.00 | 14.17 |
| GPU ms | 2.76 | 9.53 |
| Smoke puffs drawn (peak) | 52,630 | 75,690 |
| Length | 44 s | 180 s |
| Clouds and smoke | smoke always in front | sorted by depth, casting shadows on each other |
| Sound | none | music and effects |

<!-- /n -->
The web version is faster. The Unity version draws clouds and smoke in finer detail and computes the shadows they cast on each other, so each frame takes the GPU longer.

Conditions and differences in counting are in the [comparison record](Docs/COMPARISON_WEB.md) (Japanese). Nothing was measured in Unreal Engine 5, so those values are N/A.

## Build it yourself

With Unity 6000.6.9f1 and Git, everything runs from the command line. The Editor window is not needed.

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\doctor.ps1
```

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\setup.ps1
```

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\build.ps1 -Configuration Release
```

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\test.ps1
```

`Scripts\generate.ps1` recreates the contents of `Assets/MissileCircus/Generated` and `Settings`. All arguments and some troubleshooting are in the [build guide](Docs/BUILD.md) (Japanese).

## How it was made

[Claude Code](https://claude.com/claude-code) wrote the code, checked the pictures, took the measurements and wrote the documents, following the specification [MASTER_SPEC.md](MASTER_SPEC.md) (Japanese). The work went in rounds: look at captures from the real build, fix what is wrong, capture the same view again. The [quality review](Docs/QUALITY_REVIEW.md) records those rounds and the [implementation status](Docs/IMPLEMENTATION_STATUS.md) lists the state of each phase (both Japanese). Quality scores are self-assessments, not certification by anyone else.

## Documents

| Document | Content |
|---|---|
| [Techniques](Docs/TECHNIQUES.en.md) | Problems, design, implementation, results and limits |
| [Architecture](Docs/ARCHITECTURE.md) (Japanese) | Modules and data flow |
| [Storyboard](Docs/STORYBOARD.md) (Japanese) | 7 chapters, 39 cuts |
| [Build guide](Docs/BUILD.md) (Japanese) | Environment, scripts and arguments |
| [Quality review](Docs/QUALITY_REVIEW.md) (Japanese) | Before and after pictures, self-assessment |
| [Comparison with the web version](Docs/COMPARISON_WEB.md) (Japanese) | Conditions and results |
| [Implementation status](Docs/IMPLEMENTATION_STATUS.md) (Japanese) | State of each phase and open issues |

## Built with

Unity 6000.6.9f1, HDRP / Core RP 17.6.0, Input System 1.20.1, Burst 2.0.0, Collections 6.6.0, Mathematics 1.4.0 and Test Framework 1.8.0. Unity and its packages are subject to their own terms.

The atmosphere follows Sébastien Hillaire's "A Scalable and Production Ready Sky and Atmosphere Rendering Technique" (2020), and the approximation of multiple scattering in clouds follows ideas of Wrenninge et al. (2013). Both were implemented independently.

## Terms of use

[MIT License](LICENSE). Copyright (c) 2026 shiraiAtu

You may use, change and redistribute it, commercially too, as long as you keep the copyright notice and the licence text. This covers the code, documents and pictures in this repository, the exported film and the synthesised music. Unity itself, its packages and the Unity runtime files inside the ZIP are not covered; their own terms apply.
