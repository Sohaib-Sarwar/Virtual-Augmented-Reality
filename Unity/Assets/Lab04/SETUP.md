# Assets/Lab04 — setup notes (merged with Lab 03)

CS-365 Lab 04: VR Scene Setup, sitting on top of the existing Lab-03 project.

## How the two labs fit together

`Assets/Lab03` is unchanged. Lab 04 does not duplicate any of it — the physics zone is
assembled **from** the Lab-03 prefabs, physics materials, surface materials and the Lab-03
`PrefabSpawner` component.

```
Assets/
├── Lab03/                              untouched
│   ├── Editor/Lab03SceneBuilder.cs     Tools → Lab 03 → …
│   ├── Scripts/PrefabSpawner.cs        the only PrefabSpawner in the project
│   ├── Scripts/InputCompat.cs          legacy/new Input shim
│   ├── Scripts/CameraOrbit.cs          desktop camera — keep OUT of the VR scene
│   ├── Scripts/Lab03HUD.cs             OnGUI HUD — does not render in a headset
│   └── Scripts/…                       ScriptedShowcase, Billboard, MiniTasks
└── Lab04/
    ├── Editor/
    │   ├── Lab04TerrainBuilder.cs      generates Lab-02 content
    │   ├── Lab04PhysicsZoneBuilder.cs  places Lab-03 assets on the terrain
    │   └── Lab04SetupValidator.cs      read-only checklist
    ├── Scenes/                         Lab4_VRScene.unity goes here
    ├── Scripts/
    │   ├── TriggerColorChanger.cs      Section 10
    │   └── GripScaler.cs               Mini Task 3
    └── SETUP.md
```

**Lab 04 ships no spawner of its own.** An earlier draft did, and it collided with
`Lab03/Scripts/PrefabSpawner.cs` — same class name, same assembly, `CS0101`. Lab 03's version
is the better one anyway: keyboard controls, burst and stream modes, HUD integration. Lab 04
configures it rather than replacing it.

## Menus

| Menu | Does |
| --- | --- |
| Tools → Lab 03 → Build Lab Task Scene (Arena) | generates all Lab-03 textures, materials, physics materials, prefabs and the Arena scene |
| Tools → Lab 03 → Build Mini Tasks Scene | the Lab-03 mini-task scene |
| Tools → Lab 04 → Build Everything | terrain, then physics zone |
| Tools → Lab 04 → Build Lab-02 Terrain | heightmap, 3 ground textures, 3 terrain layers, 2 tree species, grass detail, procedural skybox, sun, VR start marker |
| Tools → Lab 04 → Build Lab-03 Physics Zone | ramps, deck, spawner and trigger target, using Lab-03 assets |
| Tools → Lab 04 → Setup Validator | checks everything against the lab sheet |

## Order of work

1. Lab sheet **Sections 1–7**: URP check, Android module, XR packages, OpenXR profiles, XRI
   samples, Project Validation, project-wide input actions.
2. **Tools → Lab 03 → Build Lab Task Scene (Arena)** — once. This is what writes
   `Assets/Lab03/Prefabs`, `/PhysicsMaterials` and `/Materials`. The Lab-04 zone builder reads
   them and refuses to run if they are missing.
3. Create and save `Assets/Lab04/Scenes/Lab4_VRScene.unity`.
4. **Tools → Lab 04 → Build Everything.**
5. **Section 8**: build the XR Origin rig by hand. Delete the default Main Camera first. This
   is what the rubric grades, so do it yourself.
6. Move the XR Origin onto the `Lab04_VR_StartPoint` marker, facing the physics zone.
7. **Section 9**: add and wire the XR Interaction Simulator.
8. **Tools → Lab 04 → Setup Validator**, clear every FAIL.
9. **Section 11**: disable the simulator, build the `.apk`, re-enable it.

Step 2 opens a new scene. Do it **before** step 3, or you will lose unsaved work.

## Three things to watch after the merge

**Build Scene List.** `Lab03SceneBuilder` adds `Lab03_Arena` and `Lab03_MiniTasks` to Build
Settings automatically. The Lab-04 build must ship `Lab4_VRScene` and nothing else — untick the
Lab-03 scenes in File → Build Profiles. The validator warns when more than one scene is enabled.

**CameraOrbit.** The Lab-03 arena puts `CameraOrbit` on its Main Camera, driven in
`LateUpdate()`. In a VR scene that overwrites the Tracked Pose Driver every frame and head
tracking stops dead. Never copy that camera into `Lab4_VRScene` — the rig brings its own. The
validator fails on it.

**Lab03HUD.** Drawn with `OnGUI()`, which renders to the flat Game view but not into a headset.
Fine in the simulator, misleading on hardware. The validator warns.

`InputCompat` needs no attention: it already falls back correctly, and Section 3.3 sets Active
Input Handling to **Both**, which is the configuration it prefers.

## What the terrain builder makes

| Asset | Where | Notes |
| --- | --- | --- |
| `Lab04_TerrainData.asset` | `Lab04/Generated/Terrain/` | 250 × 250 m, 45 m height range, 257 heightmap |
| 3 ground PNGs | `Lab04/Generated/Textures/` | grass, dirt, rock — tileable Perlin, 256² |
| 3 `.terrainlayer` assets | `Lab04/Generated/TerrainLayers/` | painted by slope and altitude |
| 2 tree prefabs | `Lab04/Generated/Prefabs/` | broadleaf and conifer, 260 instances |
| `Lab04_GrassBillboard.png` | `Lab04/Generated/Textures/` | grass detail, drawn blade by blade |
| `Lab04_Skybox.mat` | `Lab04/Generated/Materials/` | Skybox/Procedural, assigned to the scene |

A flat plateau of radius 28 m is carved around the world origin so the rig has level ground and
the ramps sit stably. Trees and grass are kept off it. Covers the Lab Task's *height variations,
at least two textures, vegetation and skybox*.

## What the physics zone builder makes

It creates **no new physics assets**. It loads these from `Assets/Lab03`:

| From Lab 03 | Used for |
| --- | --- |
| `P_BouncyBall`, `P_IceCube`, `P_WoodCrate`, `P_HeavyCapsule`, `P_GlowOrb`, `P_BouncyBall_Blue_Variant` | everything the spawner releases, plus the starting objects |
| `PM_Ice`, `PM_Rubber` | the two ramps, so friction differs on identical slopes |
| `PM_Wood`, `PM_Metal`, `PM_Bouncy` | deck, kerbs, bounce pad |
| `M_Ramp_Wood`, `M_Metal_Chrome`, `M_Hazard_Stripes`, `M_Emissive_Glow`, `M_Specular_Gold`, `M_Unlit_Marker` | surfaces |

In the scene it builds `Lab04_PhysicsZone`: a hazard-striped deck, a raised launch platform on
legs, two 20° ramps whose inner rails meet at the centre line and act as a divider, a bounce
pad, kerbs, a display shelf, a crate stack, a friction comparison (ice cube slides, wood crate
grips), the `Lab04_PrefabSpawner`, and `Lab04_TriggerTarget` carrying `TriggerColorChanger` and
`GripScaler`.

The only new asset is `Lab04_Mat_TriggerTarget`, a plain white Lit material so the
white → red blend reads clearly.

Spawner config: releases every 0.9 s from 5.2 m above the platform, 2 m scatter so objects split
between the two ramps, launched towards the user, 40 alive max, 20 s lifetime, `killHeight` set
10 m below the terrain. Play Mode controls are Lab-03's: **E** one, **B** burst, hold **Fire1**
stream, **P** pause, **R** clear.

## Script wiring

| Script | Field | Assign |
| --- | --- | --- |
| `TriggerColorChanger` | Trigger Action | `XRI Right Interaction/Activate Value` |
| `TriggerColorChanger` | Released Color | White |
| `TriggerColorChanger` | Pressed Color | Red |
| `GripScaler` | Grip Action | `XRI Right Interaction/Select Value` |
| `GripScaler` | Max Scale Multiplier | 1.5 |

The zone builder assigns both actions automatically if the XRI Starter Assets sample is
imported; otherwise it logs a warning and leaves the slots empty.

Neither script enables its own action. The **Input Action Manager** on XR Origin enables the
whole asset, which is why that component is not optional.

## What the validator checks

**Tools → Lab 04 → Setup Validator**, PASS / WARN / FAIL on:

- Default Render Pipeline and the active quality level's pipeline
- Active Input Handling (must be Both)
- Project-wide Input Actions (must be XRI Default Input Actions)
- Exactly one camera tagged MainCamera
- XROrigin with an Input Action Manager holding at least one action asset
- A Tracked Pose Driver on the camera
- Left and Right Controller drivers bound to `XRI Left` / `XRI Right`, each with a visual model
  child and a Near-Far Interactor child
- XR Interaction Manager present
- Rig start pose against the terrain, and camera clearance at frame zero
- XR Interaction Simulator present, both controller transforms assigned, and whether it is
  still enabled
- `TriggerColorChanger` and `GripScaler` attached with their actions assigned
- Terrain with at least two textures and vegetation; skybox assigned
- The Lab-03 `PrefabSpawner` present with a non-empty, non-null prefab array
- Colliders using physics materials
- **Lab-03 leftovers**: `CameraOrbit` in the VR scene (FAIL) and `Lab03HUD` (WARN)
- Android Scripting Backend, Target Architectures, Minimum API Level, Package Name
- Scene saved, and the only enabled entry in the build Scene List

**Copy as text** puts the report on the clipboard for your Testing and Results section.

XRI components are found **by type name**, so the window compiles before the XR packages are
installed and survives the XRI 2.x → 3.x namespace reshuffle. It never changes a setting.

## If the Editor folder shows compile errors

- `PrefabSpawner` ambiguous or duplicated → you have a second copy somewhere. There must be
  exactly one, at `Assets/Lab03/Scripts/PrefabSpawner.cs`.
- Anything about `PhysicsMaterial` or `linearVelocity` → the project is on Unity 2022 or older.
  Both labs target Unity 6.
- Anything about `InputActionReference` → the Input System package is missing. Every URP project
  has it; reinstall it, or delete `Assets/Lab04/Editor/` — nothing graded depends on these tools.
