<div align="center">

<p>
  <a href="https://unity.com"><picture><source media="(prefers-color-scheme: dark)" srcset="https://cdn.simpleicons.org/unity/ffffff" /><img src="https://cdn.simpleicons.org/unity/000000" height="72" alt="Unity" /></picture></a>
  &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;
  <a href="https://www.blender.org"><img src="https://cdn.simpleicons.org/blender/F5792A" height="72" alt="Blender" /></a>
</p>

<h1>Virtual & Augmented Reality</h1>

<h3>Immersive VR, mobile AR and 3D modelling with Unity 6.3 LTS and Blender 4.5 LTS</h3>

<p>Coursework for CS-365 Virtual and Augmented Reality at NUST SEECS: XR rigs, locomotion, interaction, gaze, image and face tracking, spatial audio and haptics in Unity, and hard-surface modelling in Blender. Every lab ships with its source, a report and, where it has one, a demo video.</p>

<p>
  <a href="#overview"><strong>Overview</strong></a> ·
  <a href="#semester-project-vr-aircraft-flight-simulator"><strong>Semester project</strong></a> ·
  <a href="#demo-clips"><strong>Demo</strong></a> ·
  <a href="#labs"><strong>Labs</strong></a> ·
  <a href="#blender-work"><strong>Blender</strong></a> ·
  <a href="#tech-stack"><strong>Tech stack</strong></a> ·
  <a href="#repository-layout"><strong>Layout</strong></a> ·
  <a href="#run-it-locally"><strong>Run locally</strong></a>
</p>

<p>
  <img src="https://img.shields.io/badge/Unity-6000.3.24f1%20LTS-000000?logo=unity&logoColor=white" alt="Unity 6000.3.24f1 LTS" />
  <img src="https://img.shields.io/badge/URP-17.3-1f2937?logo=unity&logoColor=white" alt="URP 17.3" />
  <img src="https://img.shields.io/badge/XR%20Interaction%20Toolkit-3.3.2-0f766e" alt="XR Interaction Toolkit 3.3.2" />
  <img src="https://img.shields.io/badge/OpenXR-1.16.1-5c2d91" alt="OpenXR 1.16.1" />
  <img src="https://img.shields.io/badge/AR%20Foundation-6.7.1%20%2B%20ARCore-1a73e8?logo=android&logoColor=white" alt="AR Foundation 6.7.1 + ARCore" />
  <img src="https://img.shields.io/badge/Blender-4.5%20LTS-F5792A?logo=blender&logoColor=white" alt="Blender 4.5 LTS" />
  <img src="https://img.shields.io/badge/Meta%20Quest-3-0467DF?logo=meta&logoColor=white" alt="Meta Quest 3" />
  <img src="https://img.shields.io/badge/C#-scripts-512BD4?logo=dotnet&logoColor=white" alt="C# scripts" />
  <img src="https://img.shields.io/badge/Platforms-Windows%20%7C%20Android-555555" alt="Platforms Windows | Android" />
  <img src="https://img.shields.io/badge/License-MIT-2ea44f" alt="License MIT" />
</p>

<a href="#demo-clips"><img src="docs/media/banner.jpg" alt="Scenes from the labs: VR rigs, XR interaction, AR, gaze and Blender renders" width="900" /></a>

<sub>Muhammad Sohaib Sarwar · BESE-14A · School of Electrical Engineering and Computer Science, NUST · Fall 2026</sub>

</div>

<table>
  <tr>
    <td align="center"><b>14 labs</b><br/><sub>scenes, scripts and a report for each</sub></td>
    <td align="center"><b>11 demo videos</b><br/><sub>recorded in Play mode and on a phone</sub></td>
    <td align="center"><b>VR and AR</b><br/><sub>XR Interaction Toolkit rig, gaze, haptics; ARCore image and face tracking</sub></td>
    <td align="center"><b>Unity and Blender</b><br/><sub>interaction in Unity, modelling and rendering in Blender</sub></td>
    <td align="center"><b>Flight simulator</b><br/><sub>team VR project for the Meta Quest 3</sub></td>
  </tr>
</table>

---

## Overview

One Unity project holds every Unity lab, each in its own folder with its own scene, so the whole course opens from a single place. The Blender labs are kept as their final renders, and every lab has its PDF report under [`Reports/`](Reports).

| Area | Labs |
|---|---|
| Unity foundations | 01 editor setup · 02 objects and terrain · 03 physics and scripting |
| Virtual reality | 04 walkthrough · 05 locomotion · 06 VR UI · 09 interaction · 10 ball game · 11 gaze · 13 sorting bay · 14 spatial audio and haptics |
| Augmented reality | 12 image tracking and face filter (Android, ARCore) |
| 3D modelling | 07 cottage and fruit basket · 08 robot helmet and aircraft (Blender) |
| Semester project | VR Aircraft Flight Simulator for the Meta Quest 3 (team of four) |

```mermaid
flowchart LR
  subgraph F["Unity foundations"]
    L01["01 · Editor setup"] --> L02["02 · Objects & terrain"] --> L03["03 · Physics & scripting"]
  end
  subgraph VR["Virtual reality"]
    L04["04 · VR walkthrough"] --> L05["05 · Locomotion"] --> L06["06 · VR UI"] --> L09["09 · XR interaction"]
    L09 --> L10["10 · VR ball game"] --> L14["14 · Spatial audio & haptics"]
    L09 --> L11["11 · Gaze"]
    L09 --> L13["13 · Sorting bay (OEL)"]
  end
  subgraph AR["Augmented reality"]
    L12["12 · Image tracking & face filter"]
  end
  subgraph B["3D modelling · Blender"]
    L07["07 · Cottage & basket"] --> L08["08 · Helmet & aircraft"]
  end
  subgraph P["Semester project"]
    PRJ["VR Aircraft Flight Simulator · Meta Quest 3"]
  end
  L09 --> PRJ
  L14 --> PRJ
  L03 --> L04
  L04 --> L12
```

---

## Semester project: VR Aircraft Flight Simulator

<div align="center"><img src="docs/media/project.gif" alt="Flying the F-22A over snow-capped terrain from the cockpit" width="720" /></div>

A VR flight trainer for the **Meta Quest 3**, built by a team of four in Unity 6 with the XR Interaction Toolkit and the Meta XR Audio SDK. The user walks around a fighter jet, climbs into the cockpit, starts the engines with real switches, takes off, flies a mission or a practice emergency, and lands.

| Feature | Description |
|---|---|
| Two jets | An F/A-18-inspired jet and the F-22A, each with its own cockpit and flight model |
| Guided walkthrough | 14 steps from the walk-around to the first roll, one instruction at a time |
| Cockpit start-up | Battery, APU, guarded engine switches, brake and nose-wheel steering |
| World | An airport with a 3.2 km runway inside 100 × 100 km of procedural terrain |
| Missions | Canyon strike, air superiority and free flight, with a wingman, enemy jets and a debrief |
| Failure training | Engine, hydraulic, electrical and control failures at three severity levels |

**My part: cockpit interaction.** Stick and throttle grabbed with each hand, switches and buttons pressed with a finger, engine switches behind lift-up safety covers, cockpit displays, button hints and haptic feedback.

| Measure | Target | Result |
|---|---|---|
| Frame rate on Meta Quest 3 | 72 FPS, never below 60 | 75–90 FPS with up to 7 aircraft |
| Draw calls beside the F-22A | 200 or fewer | 148, down from 488 (70% fewer) |
| Triangles in view | 750,000 or fewer | about 109,000 at most |
| Automated editor tests | all pass | 309 of 311 passed |

| Team member | Module |
|---|---|
| Mustafa Hamad | Flight systems: flight model, both jets, damage and failures, weapons, enemy jets, missions |
| **Muhammad Sohaib Sarwar** | **Cockpit interaction: grab and press controls, switches and safety covers, displays, hints, vibration** |
| Muhammad Sohaib Akhtar | Environments and performance: airport, terrain, clouds, lighting, draw-call reduction |
| Syed Muneeb Ur Rehman Bukhari | Audio and integration: spatial audio, walkthrough, menus, scene loading, testing |

**Source code:** [sbukhari23/VR-Aircraft-Flight-Simulator](https://github.com/sbukhari23/VR-Aircraft-Flight-Simulator) · **Report:** [PDF](Reports/semester-project-vr-aircraft-flight-simulator.pdf)

<sub>My commits in the source repository appear under Mustafa Hamad's name, because I worked on his computer when my laptop ran out of memory.</sub>

---

## Demo clips

<table>
  <tr>
    <td width="50%" align="center"><b>Lab 02 · Game objects and terrain</b></td>
    <td width="50%" align="center"><b>Lab 03 · Physics, collisions and scripting</b></td>
  </tr>
  <tr>
    <td align="center"><a href="Videos/lab02-game-objects-and-terrain.mp4"><img src="docs/media/lab02.gif" alt="Lab 02: Game objects and terrain" /></a></td>
    <td align="center"><a href="Videos/lab03-physics-and-collisions.mp4"><img src="docs/media/lab03.gif" alt="Lab 03: Physics, collisions and scripting" /></a></td>
  </tr>
  <tr>
    <td width="50%" align="center"><b>Lab 04 · VR walkthrough</b></td>
    <td width="50%" align="center"><b>Lab 05 · VR locomotion</b></td>
  </tr>
  <tr>
    <td align="center"><a href="Videos/lab04-vr-walkthrough.mp4"><img src="docs/media/lab04.gif" alt="Lab 04: VR walkthrough" /></a></td>
    <td align="center"><a href="Videos/lab05-vr-locomotion.mp4"><img src="docs/media/lab05.gif" alt="Lab 05: VR locomotion" /></a></td>
  </tr>
  <tr>
    <td width="50%" align="center"><b>Lab 06 · VR user interface</b></td>
    <td width="50%" align="center"><b>Lab 07 · 3D modelling in Blender</b></td>
  </tr>
  <tr>
    <td align="center"><a href="Videos/lab06-vr-user-interface.mp4"><img src="docs/media/lab06.gif" alt="Lab 06: VR user interface" /></a></td>
    <td align="center"><a href="Videos/lab07-blender-turntable.mp4"><img src="docs/media/lab07.gif" alt="Lab 07: 3D modelling in Blender" /></a></td>
  </tr>
  <tr>
    <td width="50%" align="center"><b>Lab 09 · XR interaction</b></td>
    <td width="50%" align="center"><b>Lab 10 · VR ball game: physics and scoring</b></td>
  </tr>
  <tr>
    <td align="center"><a href="Videos/lab09-xr-interaction.mp4"><img src="docs/media/lab09.gif" alt="Lab 09: XR interaction" /></a></td>
    <td align="center"><a href="Videos/lab10-vr-ball-game.mp4"><img src="docs/media/lab10.gif" alt="Lab 10: VR ball game: physics and scoring" /></a></td>
  </tr>
  <tr>
    <td width="50%" align="center"><b>Lab 11 · Gaze interaction</b></td>
    <td width="50%" align="center"><b>Lab 12 · Mobile AR: image tracking and face filter</b></td>
  </tr>
  <tr>
    <td align="center"><a href="Videos/lab11-gaze-interaction.mp4"><img src="docs/media/lab11.gif" alt="Lab 11: Gaze interaction" /></a></td>
    <td align="center"><a href="Videos/lab12-mobile-ar.mp4"><img src="docs/media/lab12.gif" alt="Lab 12: Mobile AR: image tracking and face filter" height="300" /></a></td>
  </tr>
  <tr>
    <td width="50%" align="center"><b>Lab 14 · Spatial audio and haptic feedback</b></td>
  </tr>
  <tr>
    <td align="center"><a href="Videos/lab14-spatial-audio-and-haptics.mp4"><img src="docs/media/lab14.gif" alt="Lab 14: Spatial audio and haptic feedback" /></a></td>
  </tr>
</table>

<sub>Each preview links to the full MP4 in <a href="Videos"><code>Videos/</code></a>. Labs 01, 08 and 13 have no video: their results are screenshots, renders and a written plan.</sub>

---

## Labs

| # | Lab | What was built | Source | Report | Video |
|:-:|---|---|---|:-:|:-:|
| 01 | **Unity installation and editor interface** | Installed Unity 6.3 LTS through Unity Hub, activated a student licence and documented each editor window (Scene, Game, Hierarchy, Project, Inspector, Console). | — | [PDF](Reports/lab01-unity-setup-and-interface.pdf) | — |
| 02 | **Game objects and terrain** | A multi-layer character assembled from primitives in a parent-child hierarchy, and a sculpted terrain with painted layers, vegetation and a skybox. | — | [PDF](Reports/lab02-game-objects-and-terrain.pdf) | [MP4](Videos/lab02-game-objects-and-terrain.mp4) |
| 03 | **Physics, collisions and scripting** | Rigidbodies and colliders, physics materials on a friction ramp (ice slides, wood holds), lit arena zones and C# scripts that change transforms, colours, colliders and Rigidbody settings at runtime. | [`Assets/Lab03`](Unity/Assets/Lab03) | [PDF](Reports/lab03-physics-and-collisions.pdf) | [MP4](Videos/lab03-physics-and-collisions.mp4) |
| 04 | **VR walkthrough** | The terrain and the physics zone combined under a self-built XR Origin rig, tested with the XR Interaction Simulator and validated for Android. | [`Assets/Lab04`](Unity/Assets/Lab04) | [PDF](Reports/lab04-vr-walkthrough.pdf) | [MP4](Videos/lab04-vr-walkthrough.mp4) |
| 05 | **VR locomotion** | Continuous move at 2.5 m/s, 45° snap turn and 60°/s continuous turn, gravity and jumping, teleportation areas and anchors. | [`Assets/Lab05`](Unity/Assets/Lab05) | [PDF](Reports/lab05-vr-locomotion.pdf) | [MP4](Videos/lab05-vr-locomotion.mp4) |
| 06 | **VR user interface** | World-space canvases with buttons, sliders, toggles and dropdowns wired to locomotion settings, a reusable XR Origin prefab and scene switching. | [`Assets/Lab06`](Unity/Assets/Lab06) | [PDF](Reports/lab06-vr-user-interface.pdf) | [MP4](Videos/lab06-vr-user-interface.mp4) |
| 07 | **3D modelling in Blender** | A cottage and a fruit basket built from primitive meshes, two original colour themes, a turntable render and FBX export. | [`Blender/lab07`](Blender/lab07) | [PDF](Reports/lab07-blender-3d-modelling.pdf) | [MP4](Videos/lab07-blender-turntable.mp4) |
| 08 | **Hard-surface modelling in Blender** | "Neon Ronin", a robot helmet with emissive trims, and "Arctic Petrel", an aircraft, each with materials, lighting and a final render. | [`Blender/lab08`](Blender/lab08) | [PDF](Reports/lab08-blender-hard-surface-modelling.pdf) | — |
| 09 | **XR interaction** | Grab interactables driven by Select and Activate events (a torch and an orb light), two-handed scaling, a socket lock that accepts a key, and a poke button. | [`Assets/Lab09`](Unity/Assets/Lab09) | [PDF](Reports/lab09-xr-interaction.pdf) | [MP4](Videos/lab09-xr-interaction.mp4) |
| 10 | **VR ball game: physics and scoring** | A throw-at-target game: the first collision after release decides hit or miss, three misses end the round, and a score board records the player name and best score. | [`Assets/Lab10`](Unity/Assets/Lab10) | [PDF](Reports/lab10-vr-ball-game.pdf) | [MP4](Videos/lab10-vr-ball-game.mp4) |
| 11 | **Gaze interaction** | An XR Gaze Interactor with the Gaze Input Manager (head-gaze fallback), a gallery of six objects at increasing distances and a head-locked read-out of the gazed object and its distance. | [`Assets/Lab11`](Unity/Assets/Lab11) | [PDF](Reports/lab11-gaze-interaction.pdf) | [MP4](Videos/lab11-gaze-interaction.mp4) |
| 12 | **Mobile AR: image tracking and face filter** | Image tracking that places the Apollo 11 Lunar Module on a printed NASA photograph, and a front-camera face filter with a hat and glasses, running on a Galaxy S24 Ultra with ARCore. | [`Assets/Lab12`](Unity/Assets/Lab12) | [PDF](Reports/lab12-mobile-ar.pdf) | [MP4](Videos/lab12-mobile-ar.mp4) |
| 13 | **Open-ended lab: parcel sorting bay** | Design for a VR sorting task: colour-coded parcels, trigger-zone bins, a wrong bin returns the parcel to the table, teleport anchors between the stations. | — | [PDF](Reports/lab13-oel-parcel-sorting-bay-plan.pdf) | — |
| 14 | **Spatial audio and haptic feedback** | 3D versus 2D audio with measured distance and direction attenuation, haptic impulses on grab, release, hit and poke, and a hit sound scaled by impact strength. | [`Assets/Lab14`](Unity/Assets/Lab14) | [PDF](Reports/lab14-spatial-audio-and-haptics.pdf) | [MP4](Videos/lab14-spatial-audio-and-haptics.mp4) |

<details>
<summary>Lab 01 screenshot: Unity 6.3 LTS editor</summary>

<img src="docs/media/lab01.jpg" alt="Unity 6.3 LTS editor with Hierarchy, Scene, Project and Console" width="800" />

</details>

### Measured: spatial audio and haptics (Lab 14)

Levels read from `AudioListener.GetOutputData` (RMS) while the listener moved and turned in Play mode.

| Audio source | Near | Far | Head turned 90° (left / right ear) |
|---|:-:|:-:|:-:|
| 2D, Spatial Blend 0 | −19.4 dB | −19.1 dB | equal in both ears |
| 3D, Spatial Blend 1 | −19.4 dB | −37.3 dB | −16.7 dB / −43.3 dB |

The hit sound follows impact strength through `AudioSource.PlayClipAtPoint(hitSound, hitPoint, hitAmplitude)`: amplitude 0.2 peaks at −32.5 dBFS and amplitude 1.0 at −18.5 dBFS. Every haptic impulse is mirrored by a short audio cue so it can be checked without a headset.

---

## Blender work

<table>
  <tr>
    <td width="50%" align="center"><img src="Blender/lab07/cottage-render.jpg" alt="Cottage, “Twilight Teal & Amber” theme" /><br/><sub><b>Lab 07</b> · Cottage, “Twilight Teal & Amber” theme</sub></td>
    <td width="50%" align="center"><img src="Blender/lab07/fruit-basket-render.jpg" alt="Fruit basket, “Sunset Orchard” theme" /><br/><sub><b>Lab 07</b> · Fruit basket, “Sunset Orchard” theme</sub></td>
  </tr>
  <tr>
    <td width="50%" align="center"><img src="Blender/lab08/neon-ronin-helmet-render.jpg" alt="“Neon Ronin” robot helmet" /><br/><sub><b>Lab 08</b> · “Neon Ronin” robot helmet</sub></td>
    <td width="50%" align="center"><img src="Blender/lab08/arctic-petrel-aircraft-render.jpg" alt="“Arctic Petrel” aircraft" /><br/><sub><b>Lab 08</b> · “Arctic Petrel” aircraft</sub></td>
  </tr>
</table>

Modelled in Blender 4.5 LTS from primitive meshes, finished with materials and lighting, rendered and exported as FBX. The reports record each modelling step.

---

## Tech stack

| Layer | Choices |
|---|---|
| Engine | Unity 6.3 LTS (6000.3.24f1), Universal Render Pipeline 17.3 |
| XR | XR Interaction Toolkit 3.3.2, OpenXR 1.16.1, XR Plug-in Management 4.7, XR Interaction Simulator |
| AR | AR Foundation 6.7.1, Google ARCore XR Plugin 6.7.1 |
| Input and UI | Input System 1.20, uGUI 2.0, TextMesh Pro |
| Scripting | C# MonoBehaviours, UnityEvents, Editor scripts that build and check each lab scene |
| Media | Unity Recorder 5.1, FFmpeg |
| 3D modelling | Blender 4.5 LTS: modelling, materials, lighting, rendering, FBX export |
| Targets | Windows (PC VR and the XR Interaction Simulator), Android (ARCore phone) |

---

## Repository layout

```text
Virtual-Augmented-Reality/
├── Unity/                     Unity 6.3 project "VirtualAugmentedReality" (Labs 03–14)
│   ├── Assets/
│   │   ├── Lab03 … Lab14/     one folder per lab: Scenes, Scripts, Materials, Audio …
│   │   ├── Lab09Tools/        editor builders and demo pilots for Labs 09–14
│   │   ├── Lab10Tools/
│   │   ├── AR Markers/        reference image library for Lab 12
│   │   ├── Samples/           XR Interaction Toolkit 3.3.2 samples
│   │   └── Settings/          URP pipeline assets for PC and mobile
│   ├── Packages/              package manifest and lock file
│   └── ProjectSettings/
├── Blender/                   final renders, Labs 07–08
├── Reports/                   PDF report for every lab and the semester project
├── Videos/                    demo videos (MP4)
├── Notes/                     lab exam and viva revision guide
└── docs/media/                README banner and previews
```

---

## Run it locally

1. Install **Unity Hub** and **Unity 6000.3.24f1**. Add *Android Build Support* if you want to build the AR app.
2. Clone the repository:
   ```bash
   git clone https://github.com/Sohaib-Sarwar/Virtual-Augmented-Reality.git
   ```
3. In Unity Hub choose **Add › Add project from disk** and select the `Unity/` folder. The first open rebuilds the `Library/` cache, which takes a few minutes.
4. Open a lab scene from `Assets/LabNN/Scenes` and press **Play**. Without a headset the **XR Interaction Simulator** drives the rig: hold **G** to grip and press **T** for the trigger.

**Lab 12 (AR):** switch the build profile to Android, enable ARCore under XR Plug-in Management, build `Lab12_MarkerAR` and `AR Scene`, and print `Assets/AR Markers/MarkerIcon.jpg` 20 cm wide as the tracking target.

---

## Author

**Muhammad Sohaib Sarwar** · BESE-14A, School of Electrical Engineering and Computer Science (SEECS), National University of Sciences and Technology (NUST) · CS-365 Virtual and Augmented Reality, Fall 2026.

Lab manuals and lecture material belong to the course instructors and are not included.

## License

Source code is released under the [MIT License](LICENSE). Reports, videos and renders © 2026 Muhammad Sohaib Sarwar. Unity samples and TextMesh Pro are covered by the Unity Companion License. The Lab 12 marker is NASA photograph AS11-40-5903 (public domain). Unity and Blender names and logos are trademarks of Unity Technologies and the Blender Foundation.
