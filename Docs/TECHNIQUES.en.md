[日本語](TECHNIQUES.md) | English

# Techniques

[README](../README.en.md) | [Architecture (Japanese)](ARCHITECTURE.md) | [Storyboard (Japanese)](STORYBOARD.md) | [Quality review (Japanese)](QUALITY_REVIEW.md)

Each section goes from the problem to the design, the implementation, the result and the limits. Unless a caption says otherwise, every picture is a capture of the running Windows player. Diagrams that only explain an idea are labelled "concept diagram".

1. [A film as a function of time](#1-a-film-as-a-function-of-time)
2. [Trails](#2-trails)
3. [Aircraft shapes](#3-aircraft-shapes)
4. [Aircraft surfaces](#4-aircraft-surfaces)
5. [Atmosphere](#5-atmosphere)
6. [Clouds](#6-clouds)
7. [Smoke](#7-smoke)
8. [Layering clouds, smoke and aircraft](#8-layering-clouds-smoke-and-aircraft)
9. [Explosions, sparks and lines of light](#9-explosions-sparks-and-lines-of-light)
10. [Cinematic and Cel](#10-cinematic-and-cel)
11. [Cameras](#11-cameras)
12. [Sound](#12-sound)
13. [Interface and instruments](#13-interface-and-instruments)
14. [Automation](#14-automation)
15. [Performance](#15-performance)
16. [Limits](#16-limits)

---

## 1. A film as a function of time

![Playing, stopping and returning from another time give the same picture](Images/41_time_control.jpg)
*Left: played up to 101 s and paused. Middle: jumped elsewhere, then back to 101 s. Right: the difference between the two, amplified 8 times*

**Problem** The viewer can pause and move the camera, play backwards, or jump to any moment. If particles advance frame by frame, each of these means recomputing everything in between.

**Design** Give it a time `t`, and everything about that instant follows. The previous frame is never consulted.

**Implementation**

- [DemoClock](../Assets/MissileCircus/Runtime/Core/DemoClock.cs) holds seconds in double precision. It does not depend on the frame rate or the camera.
- At start-up, [Score](../Assets/MissileCircus/Runtime/Choreography/Score.cs) creates all paths, explosions and lights of the 180 seconds. The random seed is `708`. Every element derives its own random stream from its id, so the order of creation does not matter.
- A puff of smoke gets its position, size and colour from its track, its index and `t` alone (section 7).
- [TimeWarp](../Assets/MissileCircus/Runtime/Choreography/TimeWarp.cs) handles slow motion. It is a table from film time to the time of everything that flies. It is separate from the playback speed, so 0.25x playback of a slow-motion shot still works.

```csharp
/// Everything that depends on the demo time implements this. Evaluate must not depend on what was evaluated before.
public interface ITimeEvaluable { void Prepare(ChapterContext context); void Evaluate(double demoTime); void Release(); }
```

Only the temporal filter of the clouds and TAA keep a history. When time jumps, `DemoClock.Epoch` increases, and that is the signal to drop it.

**Result** Automated tests confirm that the state at a given time is the same after forward play, reverse play and random jumps ([ShowTests](../Assets/MissileCircus/Tests/PlayMode/ShowTests.cs), [ScoreTests](../Assets/MissileCircus/Tests/EditMode/ScoreTests.cs)).

**Limits** Pixels are not guaranteed to match exactly. TAA and the cloud filter need a few dozen frames to settle, and fine detail differs between GPUs.

---

## 2. Trails

![Trails of Swarm, Counterpoint and Ascension with their centre lines](Images/40_paths.jpg)
*The "Path categories" view of STUDIO. The coloured lines are the generated curves*

**Problem** Thousands of trails need a shape as a group and a character of their own.

**Design** A trail is a small function that returns a position for a time. There is no guidance and no flight physics, only curves drawn for the picture.

**Implementation**

- The corolla, lattice, double helix, rosette, three braided rings, trunk and chrysanthemum are each a few lines of maths.
- [Stage.Path](../Assets/MissileCircus/Runtime/Choreography/Stage.cs) samples a function about 30 times per second. Only the seconds in which it flies are stored, and the GPU interpolates with Catmull–Rom curves.
- Members of a group are spaced by the golden ratio. Wherever the sequence is cut off, the rest stays evenly spread. Lower quality levels therefore thin a figure without breaking it.

```csharp
/// Repeats f(i, u) with golden-ratio spacing: every prefix is evenly spread, so lower quality levels thin a figure without breaking it.
public void Many(int high, Action<int, float> f, float ultra = 1.85f)
{ int n = Mathf.RoundToInt(high * ultra); for (int i = 0; i < n; i++) { rank = i / (float)high; f(i, Mathf.Repeat(i * .6180339887f, 1)); } rank = 0; }
```

- The orientation along a curve comes from a frame that is carried along with minimal rotation. A cross product with the world's up direction would flip wherever the curve is close to vertical.

**Result** The film contains 4,285 trails in total, 2,414 of them at High quality. [Continuity](../Assets/MissileCircus/Editor/Continuity.cs) scans the whole film for sudden bends and flips of aircraft, trails and cameras. It found orientation flips in early versions, which are now gone.

---

## 3. Aircraft shapes

![Section, wireframe, normals, UV, parts, panels, LOD and the finished craft](Images/30_craft_build.jpg)
*Inspection views of STUDIO: the same craft from the same viewpoint*

**Problem** The aircraft have to hold up in close-ups, without any external model.

**Design** A fuselage is a row of cross-sections joined smoothly. A wing is an airfoil joined from root to tip. Everything is built from these two.

**Implementation** — [MeshBuilder](../Assets/MissileCircus/Runtime/Geometry/MeshBuilder.cs), [CraftFactory](../Assets/MissileCircus/Runtime/Geometry/CraftFactory.cs)

- Cross-sections are superellipses. An exponent of 2 gives an ellipse, less gives a sharp-edged diamond, more approaches a box. The upper and lower halves have their own exponents, so a back can be round and a belly flat.
- Sections are joined by Hermite interpolation that never overshoots. An ordinary spline makes the fuselage ripple where sections are sparse.
- Wing thickness follows the NACA four-digit airfoil formula.
- Normals come from differences between neighbouring grid points, which stay smooth on twisted surfaces.
- UVs are in metres. Across, they use the share of the girth at the widest section; along, the mean length from the front. Panel seams therefore follow the structure of the airframe.
- Levels of detail halve the number of divisions at each step.

![Five kinds of aircraft](Images/31_crafts.jpg)
*From the top left: Kestrel Zero, Vesper, Swift, Leviathan, Mote*

**Result** Five aircraft and three projectiles are built at start-up. [MeshTests](../Assets/MissileCircus/Tests/EditMode/MeshTests.cs) check for finite values, unit normals, UVs and unintended borders.

**A trap** Unity's `Vector3.normalized` returns zero for vectors shorter than 1e-5. Cross products of small faces fell below that and left vertices without a normal. Dividing by the length directly solved it.

---

## 4. Aircraft surfaces

![Close-ups of the nose, a wing and the engines](Images/32_craft_close.jpg)
*77 s, High quality: nose, wing and engines*

**Problem** Depending on the light, a white aircraft looks like a paper model.

**Design** Reflections of sky and clouds, seams and dirt are computed on top of HDRP's standard material. No textures are used.

**Implementation** — [HullSurface.hlsl](../Assets/MissileCircus/Shaders/HullSurface.hlsl)

- Panel seams are computed directly from the UVs in metres. Screen-space derivatives limit the line width, so seams do not shimmer at a distance.
- The clear coat and the canopy mirror the sky, the sunlit band of clouds and the cloud deck below, computed for the reflected direction. An environment probe updates too slowly to follow the attitude.
- The intakes darken towards the back and end in a fan.
- Cloud and smoke shadows reach the sunlight through a light cookie, so a craft darkens when it enters the shadow of a cloud.
- The four strongest nearby explosions light the craft as point lights.

**Limits** The reflections approximate sky and clouds. Other aircraft and smoke are not mirrored.

---

## 5. Atmosphere

**Problem** From dawn to the edge of space, the sky has to change with altitude and the position of the sun.

**Design** Scattering is baked into tables following Hillaire (2020), so the screen only needs to look them up.

**Implementation** — [Atmosphere.compute](../Assets/MissileCircus/ComputeShaders/Atmosphere.compute), [SkySystem](../Assets/MissileCircus/Runtime/Atmosphere/SkySystem.cs)

| Table | Updated | Content |
|---|---|---|
| Transmittance | At start-up | Loss of light by altitude and sun angle |
| Multiple scattering | At start-up | Approximation of light that scattered many times |
| Sky view | Every frame | The sky in all directions from the current altitude |
| Air volume | Every frame | 160×90×64: colour and shadow of the air in front of the camera |

- [CircusSky](../Assets/MissileCircus/Runtime/Atmosphere/CircusSky.cs) hands the same tables to HDRP, so the ambient light matches the visible sky.
- Altitude is exaggerated for the film. Above 5 km the air thins 3.2 times faster than in reality, so that a climb to about 17 km shows the whole change of colour up to the edge of space.
- The curvature of the earth is an approximation that lowers the ground with the square of the distance.

---

## 6. Clouds

![Clouds from above, inside a valley, below and straight above](Images/61_clouds.jpg)
*The same clouds seen from above, from the side, from below and straight down*

**Problem** The film flies above, below and between clouds. A painted background would not do.

**Design** Clouds are a density field that is integrated along each line of sight.

![Slices of the noises that shape the clouds](Images/60_noise.jpg)
*From left: shape noise, detail noise and the weather map. These are the actual textures generated on the GPU at start-up*

**Implementation** — [NoiseGen.compute](../Assets/MissileCircus/ComputeShaders/NoiseGen.compute), [Clouds.hlsl](../Assets/MissileCircus/Shaders/Clouds.hlsl), [CloudMarch.compute](../Assets/MissileCircus/ComputeShaders/CloudMarch.compute)

1. **Shape** — A 128³ Perlin–Worley noise makes the masses and a 64³ noise frays their edges. A 1024² weather map sets the height, the towers and the gaps over a square of about 49 km.
2. **Direction** — The score stamps "keep this clear" and "raise a tower here" into the weather map. The flight path stays free, and towers stand where a composition needs them.
3. **Stepping** — Empty space is crossed in long strides, using an estimate of the distance to the nearest cloud. On entering a cloud the march steps back once and continues finely. Without a random offset per pixel, that step would leave lines like a contour map.
4. **Light** — Occlusion towards the sun is computed every frame into a 176×72×144 volume. Multiple scattering is approximated by four terms with weaker and weaker extinction.
5. **Temporal filter** — Clouds are rendered at 0.6 times the screen resolution (High quality) and blended with the previous frame to remove noise.

### Removing the edge of the shadow

![A diamond-shaped dark area over the clouds before, gone after](Images/62_cloud_shadow.jpg)
*157 s, same viewpoint. Left: before. Right: after*

The occlusion volume only covers ±15 km. Seen from high above, that area was dark and its diamond-shaped border was visible.

Two changes fixed it. Outside the volume, clouds are treated as a height field that is probed five times towards the sun. Inside, occlusion is now forgotten after about 6 km, which also stands in for light that arrives sideways when the sun is low. The outside estimate is used where light enters the volume, so both sides match.

```hlsl
#define MC_SUN_LEAK 6000.0 // metres after which shade is forgotten: at grazing sun light also arrives sideways, between the cloud heads
float MCCloudODAll(float3 p) { float w; float od = MCCloudODIn(p, w); return w > .995 ? od : lerp(MCCloudODFar(p, 1.5), od, w); }
```

**Limits** The 6 km were chosen by eye. Clouds beyond 130 km are coloured directly from the weather map.

---

## 7. Smoke

![Layers of the composition](Images/50_smoke_layers.jpg)
*55 s. From the top left: aircraft only, clouds added, smoke added, light added (final)*

**Problem** Show hundreds of thousands of puffs at any moment, without having computed what came before.

**Design** The state of a puff is never stored. The CPU only passes the numbers of the puffs that are alive, in chunks of 32. The GPU rebuilds them every frame from their number and the time.

```mermaid
flowchart LR
  A[CPU: numbers of<br>living chunks] --> B[Expand<br>position, life, light]
  B --> C[Occlusion volume]
  C --> B
  B --> D[Radix sort<br>3 passes of 6 bits]
  D --> E[Indirect draw]
```
*Concept diagram: one frame of smoke*

**Implementation** — [Smoke.compute](../Assets/MissileCircus/ComputeShaders/Smoke.compute), [SmokeSystem](../Assets/MissileCircus/Runtime/Rendering/SmokeSystem.cs)

- **Expansion** — `Expand` runs twice per frame. The first run writes a volume of occlusion towards the sun (208×208×104). The second outputs puffs that are lit through that volume. Shadows come from the smoke of the same frame, so they never lag behind a jump in time.
- **Thinning** — Of puffs that are small on screen, only every second, fourth or eighth is kept, and it is stretched along the path to close the gap.
- **Sorting** — Puffs are drawn from far to near, sorted by an 18-bit logarithmic depth in three passes of 6 bits. Ranks come from bit masks instead of wave intrinsics, so it also runs on D3D11.
- **Light** — The picture of a puff is baked at start-up: 32 small volumes of 96³ smoke, each lit from six directions. They are mixed according to the direction of the sun and the explosions, which makes a flat card look solid.

![Age of the smoke shown as colour](Images/52_smoke_age.jpg)
*The "Smoke age" view of STUDIO. From young to old: red, purple, blue, green*

**Display smoke** The knots around 100 s looked dull on their shaded side. Smoke without soot scatters light rather than absorbing it. In these chapters the share of light that reaches deep inside was raised from 24% to 44%, which restored the whites and the colours.

**Result** At High quality, up to <!-- n:live_max -->255,720<!-- /n --> puffs are alive and up to <!-- n:drawn_max -->75,713<!-- /n --> are drawn.

**Limits** Puffs are cards, so slowly passing through smoke can reveal how they overlap. Puffs close to the eye fade out to soften this.

---

## 8. Layering clouds, smoke and aircraft

**Problem** Clouds, smoke and air are all translucent. If their order in depth is wrong, smoke behind a cloud appears in front of it.

**Design** HDRP draws the opaque aircraft. Everything else is composited in a single custom pass just before post-processing.

**Implementation** — [Composite.hlsl](../Assets/MissileCircus/Shaders/Composite.hlsl), [Composite.shader](../Assets/MissileCircus/Shaders/Composite.shader), [DemoWorld.RenderMedium](../Assets/MissileCircus/Runtime/Core/DemoWorld.cs)

1. The total colour and transmittance of the clouds come from the sharp ray march.
2. Their distribution in depth is kept in a 160×90×64 volume along the camera frustum.
3. Each puff receives the clouds and the air up to its own depth as layers in front of it. Smoke that passes through a cloud dissolves into it with depth.
4. Smoke is drawn at 0.65 times the resolution (High quality). Upsampling compares the depth of the four nearest texels and never mixes different depths. This removed the ragged edges of wings in front of smoke.
5. Clouds, sea and smoke have no geometry, so HDRP would treat them as infinitely far away. Motion vectors are rewritten from their representative depth to give TAA and motion blur the real movement.

**What was not used** HDRP's volumetric clouds and VFX Graph. They offer no way to blend clouds and smoke by depth, and do not fit a design in which the state follows directly from time.

---

## 9. Explosions, sparks and lines of light

![An explosion over time](Images/51_burst.jpg)
*One explosion, in order from the moment it starts*

- **Fireball** — Puffs spread in nine directional lobes instead of a sphere. Temperature follows from age and distance to the centre, and colour follows from temperature. Cooling turns it into soot, which finally tears into thin smoke.
- **Sparks** — A formula with air drag gives the position directly from the time. Sparks are drawn stretched along their velocity.
- **Vapour ring** — Its thickness and gaps vary, so it never looks like a mechanical circle.
- **Light** — Explosions are entries in one list of lights that lights clouds, smoke and aircraft with the same values.

![Four forms of Infinity](Images/53_infinity.jpg)
*The Infinity chapter: vortex, torus knot, braided rings and flower*

The lines of light in Infinity are drawn by a vertex shader directly from the equations of the curves ([LightForms.shader](../Assets/MissileCircus/Shaders/LightForms.shader)). A change of form is an interpolation between two equations.

---

## 10. Cinematic and Cel

![Two styles at the same time and viewpoint](Images/20_styles.jpg)
*66 s, 77 s and 101 s. Top: Cinematic. Bottom: Cel*

**Design** Paths, aircraft, cloud density and puffs are shared completely. Only the shading differs, so switching during playback never shifts the time.

| Element | Cinematic | Cel |
|---|---|---|
| Aircraft | HDRP material and reflections | Three flat tones |
| Outline | None | From creases in the normals and the curvature of depth |
| Clouds | Approximate multiple scattering | Three tones with firm edges |
| Smoke | Light from six directions | Three tones, nearly binary opacity |

Outlines use the curvature of depth rather than its difference. A difference would draw false lines on a flat wing seen at a shallow angle.

---

## 11. Cameras

| View | Description |
|---|---|
| Director | The film, 39 cuts |
| Free | Movement in six directions, taking over from the film without a jump |
| Follow | Flies along with the chosen aircraft |
| Orbit | Circles the target |
| Trail | Travels along a trail |
| Overview | Looks from where everything is in the frame |

- Cuts are functions of time too. Playing backwards across a cut restores the exact framing ([ShotList](../Assets/MissileCircus/Runtime/Cameras/ShotList.cs)).
- Controls run on real time. You can move through the sky while the show stands still ([CameraRig](../Assets/MissileCircus/Runtime/Cameras/CameraRig.cs)).
- If the target disappears, the camera stays where it is, changes to free flight and says so on screen.

---

## 12. Sound

**Problem** Three minutes of music in sync with the picture, without any recordings. It also has to follow pauses and reverse play.

**Implementation**

- [Composer](../Assets/MissileCircus/Runtime/Audio/Composer.cs) writes 72 bars as data: 96 BPM, from D minor to D major. Explosions and fly-bys take their times from the same `Score` as the picture.
- [Synth](../Assets/MissileCircus/Runtime/Audio/Synth.cs) computes the waveforms with Burst. A note depends only on its own start, so slices of 1.25 seconds can be computed in parallel. Reverb uses eight delay lines, and a look-ahead limiter comes last.
- [AudioDirector](../Assets/MissileCircus/Runtime/Audio/AudioDirector.cs) plays it on the audio thread. The read position follows the show clock, so changing the speed changes the pitch like a tape, and reverse play sounds backwards.
- In free view, aircraft, projectiles and explosions are mixed live according to distance and speed.

**Result** Synthesis takes about 7–9 seconds at start-up and runs alongside rendering. The peak is 0.890, with no clipped samples. The largest offset between sound and picture during the measurements was <!-- n:audio_sync -->25.3<!-- /n --> ms.

---

## 13. Interface and instruments

![The FILM page](Images/70_ui_film_en.jpg)
*FILM: frame rate and configuration at the top left, the timeline below. The height of the curve is the number of trails in the air*

![The EXPLORE page](Images/71_ui_explore_en.jpg)
*EXPLORE: choose a target and a view, and move through the sky*

![The STUDIO page](Images/72_ui_studio_en.jpg)
*STUDIO: layers, inspection views, quality and a graph of frame times*

- The interface is UI Toolkit, assembled in C#. Even the icons are drawn on the spot from line coordinates ([Kit](../Assets/MissileCircus/Runtime/UI/Kit.cs)).
- Mouse, keyboard, gamepad and the self test all call the same methods of `CircusApp`.

### The frame rate at the top left

[FrameMeter](../Assets/MissileCircus/Runtime/Diagnostics/FrameMeter.cs) counts frames that were really rendered, on a monotonic clock. It is independent of the show clock, so the value stays true while paused or in slow motion. Gaps that are not rendering, such as switching windows, are left out. Values that cannot be read are shown as "N/A", never estimated.

### Build information and architecture

![The architecture panel](Images/73_ui_about_en.jpg)
*The architecture tab of "About". It lists running parts from the state of the actual objects*

- [Build.cs](../Assets/MissileCircus/Editor/Build.cs) writes `BuildInfo.json` at every build and embeds it: version, date, commit, Unity version and graphics APIs.
- Facts about the running machine (GPU, driver, resolution) are read on that machine and shown separately.
- No user names, folder locations or device numbers are included.

---

## 14. Automation

The Unity Editor window was never operated by hand.

| Step | How |
|---|---|
| Setup | [Setup.cs](../Assets/MissileCircus/Editor/Setup.cs) creates the HDRP asset, player settings and scene. Repeating it gives the same result |
| Checks during development | [dev.sh](../Scripts/dev.sh) asks a resident batch-mode Editor to reload and take pictures |
| Build | [build.ps1](../Scripts/build.ps1) calls `BuildPipeline` |
| Tests | [test.ps1](../Scripts/test.ps1) runs EditMode, PlayMode and the self test inside the player. Zero tests count as a failure |
| Captures | Given a JSON plan, the player saves pictures while changing time, viewpoint and style. Black images, magenta and NaN count as failures |
| Film | [film.ps1](../Scripts/film.ps1) draws and stores the whole film frame by frame and joins it with the sound as MP4 |
| Pictures of the documents | [docs-images.ps1](../Scripts/docs-images.ps1) tiles the captures and writes the times on them. No retouching |
| Release | [package.ps1](../Scripts/package.ps1) makes the ZIP and its SHA256, unpacks it elsewhere and checks that it starts |

Every capture comes with a JSON file that records the time, camera, quality, GPU, internal resolutions and commit.

While the film is exported, the clock follows the frame number instead of real time. However many milliseconds a frame takes, none is dropped and nothing drifts. After each cut, 12 frames are drawn before the first one is kept, so that the temporal averages of clouds and smoke have settled.

```csharp
FilmTime = start + i / (double)fps;            // CircusApp follows with clock.Seek(FilmTime)
if (app.world.shotIndex != shot) { /* wait for 12 frames */ }
AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, r => { /* JPEG on a worker thread */ });
```

Nothing else was needed for recording, because every state is computed from the time (chapter 1).

**Traps**

- In a batch-mode Editor, `WaitForEndOfFrame` never returns. The PlayMode tests hung until they got their own way of waiting.
- One test that photographed every chapter took the same picture of the opening each time, and still passed. Looking at the images revealed it. The test now checks the camera position as well.
- Watching the exported film frame by frame showed that the first frame after a cut was heavily smeared and lit from the wrong side. The renderer was never told about the cut, so it took the jump between two viewpoints for fast motion. Stills could not reveal it. A test now checks every cut of the 39 shots ([before and after](QUALITY_REVIEW.md#第5回-通しの映像画面サイズ性能), in Japanese).
- With several players running at once, windows in the background discarded input and the self test failed. During the self test only, input is now accepted regardless of focus.

---

## 15. Performance

![Frame time by chapter](Images/80_performance_en.svg)
*GeForce RTX 2060, 1920×1080, High quality. Conditions are listed in the table below*

<!-- n:perf_en -->

| Quality | Resolution | Style | API | Runs | Avg fps | Avg ms | p95 ms | p99 ms | 1% low fps | GPU ms | CPU ms | Other load |
|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| High | 1920×1080 | Cinematic | D3D12 | 3 | 117.0 | 8.54 | 12.16 | 14.76 | 58.3 | 7.31 | 3.35 | 4.0 |
| Medium | 1920×1080 | Cinematic | D3D12 | 1 | 119.2 | 8.39 | 11.30 | 13.70 | 59.0 | 5.95 | 5.04 | 4.3 |
| Low | 1920×1080 | Cinematic | D3D12 | 1 | 127.8 | 7.83 | 10.66 | 12.47 | 64.8 | 5.26 | 5.10 | 3.9 |
| Ultra | 1920×1080 | Cinematic | D3D12 | 1 | 91.2 | 10.97 | 17.57 | 24.89 | 36.1 | 9.71 | 3.73 | 4.1 |
| High | 2560×1440 | Cinematic | D3D12 | 1 | 73.6 | 13.59 | 21.17 | 26.27 | 33.1 | N/A | N/A | 3.2 |
| High | 3840×2160 | Cinematic | D3D12 | 1 | 36.6 | 27.29 | 42.52 | 53.49 | 16.4 | N/A | N/A | 3.3 |
| High | 1920×1080 | Cel | D3D12 | 1 | 109.3 | 9.15 | 13.11 | 16.71 | 51.3 | 7.13 | 4.46 | 4.6 |
| High | 1920×1080 | Cinematic | D3D11 | 1 | 124.1 | 8.06 | 11.01 | 14.54 | 53.8 | 6.67 | 2.26 | 2.9 |

GeForce RTX 2060, Core i7-9750H, Windows 11. The whole 180 s film at normal speed; rows with several runs show the median. Where a disturbed run was repeated, the one with the least other load is listed. "Other load" is the largest number of processor cores that other programs used during a run. Rows with a high value are slower than they would be on an idle PC.

The display of this PC is 1920×1080, so 2560×1440 and 3840×2160 were drawn at full size without being shown (commit `b336915`). GPU and CPU times are not available with this method. The same method gives 111.1 fps at 1920×1080, close to the result on the screen.
<!-- /n -->

**Method** — [BenchmarkRunner](../Assets/MissileCircus/Runtime/Diagnostics/BenchmarkRunner.cs)

- Vertical sync, frame limit and automatic resolution are off.
- After a warm-up, the whole 180 seconds play at normal speed and every frame time is recorded.
- CPU and GPU times come from Unity's `FrameTimingManager`. Now and then it returns a broken value of more than a billion milliseconds; such samples are dropped and counted.
- The report records how many processor cores other programs used during the run ("Other load" in the table). Runs with a high value are slower than they would be on an idle PC.
- The 1% low is the average of the slowest 1% of frames, expressed as a frame rate.
- Windows keeps a window within the desktop. The first run that asked for 4K had really been drawn at 1920×1080. The script now rejects a report whose size differs from the one requested, and sizes larger than the display are drawn without being shown, with `--demo-size`.

**Where the time goes**

The picture at 66 s was held still and layers were left out with `--demo-hide`, measuring the GPU for 3 seconds each. High quality, 1920×1080.

| Drawn | GPU ms |
|---|---:|
| Everything | 10.19 |
| Without clouds | 9.90 |
| Without smoke | 6.13 |
| Without clouds, smoke, glow and crafts | 5.23 |
| Also without AO, motion blur and post-processing | 3.32 |

Smoke takes about 4 ms of this scene. The 3.3 ms that remain with nothing to draw are HDRP's basic work and the precomputation of atmosphere and cloud shadows. Lower quality settings do not reduce them.

These were short runs while other programs used 3 to 8 processor cores, so treat them as a guide. The run without clouds and smoke only was disturbed and is not listed.

**Thirty minutes without a break**

`--demo-soak` loops the film for 30 minutes while it switches style and quality, seeks, plays backwards and moves the camera with the film stopped. There were no errors, and the frame times of the same scenes stayed nearly the same to the end ([report](../Reports/soak/2026-12-24_8c4ec3d.json)).

Memory rose from 607 MB to 618 MB. Repeating the test for 12 to 15 minutes with one kind of move or one screen at a time showed no growth in some runs and 1 to 6 MB in others. Drawing a stopped scene for 44,000 frames showed no growth, so it is not a leak in every frame. No particular move matched the growth, and the cause has not been found.

**What helped**

- Clouds cross empty space in long strides.
- Smoke that is small on screen is thinned out.
- Clouds and smoke are drawn below the screen resolution. Aircraft are always drawn at full resolution.
- Sound mixing, listing the smoke and sorting are written to avoid allocating memory every frame.

---

## 16. Limits

- The release is for 64-bit Windows only.
- It is built with Mono, because the Unity installation used here does not include IL2CPP.
- The altitude of the sky is exaggerated for the film. It is not a physically accurate atmosphere.
- Cloud occlusion and reflections are approximations.
- Measurements were taken on one PC. Other GPUs have not been tested.
- A GeForce RTX 2060 does not reach an average of 60 fps at 4K with High quality.
