# Lab 06 — User Interface in VR · What You Need To Do

CS-365 Virtual and Augmented Reality · Sohaib Sarwar
Scenes: `Assets/Lab06/Scenes/Lab6_UIScene.unity` · `Lab6_SecondScene.unity`

> Everything in the handout is built. This file is only the **actions left for you**.
> The 26-figure list and the full capture steps are in
> `Lab Manual/Lab06_Report_Brief_and_Capture_Guide.md`.

---

## Step 1 — Build (once)

Run in order. All are safe to re-run.

| Menu | Does |
|---|---|
| `Tools ▸ Lab 06 ▸ 0. Ensure TextMeshPro Ready` | Imports TMP Essentials if missing |
| `Tools ▸ Lab 06 ▸ 1. Build UI Scene` | `Lab6_UIScene` + the XR Origin prefab |
| `Tools ▸ Lab 06 ▸ 2. Build Second Scene` | `Lab6_SecondScene` (dusk colonnade) |
| `Tools ▸ Lab 06 ▸ 3. Register Scenes in Build List` | Both scenes into Build Profiles |
| `Tools ▸ Lab 06 ▸ 4. Setup Validator` | Should read **41 pass, 0 warn, 0 fail** |

**Step 0 is not optional.** Lab 06 is built from TMP widgets. Without a font asset
every label renders as *nothing* — a correctly structured panel with invisible text,
which fails silently and is maddening to diagnose.

**Before submitting:** put your registration number into the **Lab Identity**
component on `XR Origin (VR) ▸ Locomotion`.

---

## Step 2 — Record the 20–30 second video

1. Open `Lab6_UIScene`. Maximise the **Game** view (hover, press **Space**).
2. Tick **Lazy Follow** on the Settings Panel if you want it to trail you.
3. Start recording, press **Play**, then **click once inside the Game view**.

### Controls

| Keys | Does |
|---|---|
| `]` then move mouse | Point the **right** ray at UI (`[` = left) |
| `T` | Trigger — press a button / toggle / open a dropdown |
| Hold `T` + move mouse | Drag a slider handle |
| Left Mouse Button | Fallback if `T` is unresponsive |
| `[` then hold `I` `J` `K` `L` | Move |
| `]` then tap `J` / `L` | Snap turn |
| `R` | Reset the headset |

### Shot list

| Time | Do this |
|---|---|
| 0–5 s | Read the Welcome Panel, press **Next** until it hides itself |
| 5–11 s | Drag the **Size Slider** — cube grows, label tracks it |
| 11–15 s | Open **Color Dropdown**, pick Red |
| 15–19 s | **Hide Cube**, then **Show Cube** |
| 19–24 s | Tick **Smooth Turn**, drag **Move Speed**, then move and turn to show the difference |
| 24–28 s | **Go to Second Scene** |
| 28–30 s | **Back to Main Scene** |

Covers all four items in deliverable 1: welcome messages, resize **and** recolour,
settings **and their effect on locomotion**, scene switch **and back**.

---

## Step 3 — Screenshots

26 figures, listed in the capture guide. **Nine are named explicitly by the handout**
and must not be skipped:

1. Hide Cube Button **On Click**
2. `CubeController` script
3. Size Slider **On Value Changed** (Dynamic float)
4. Color Dropdown **On Value Changed** (Dynamic int)
5. Smooth Turn Toggle **On Value Changed**
6. Move Speed Slider **On Value Changed**
7. `MessageCycler` script + its messages and **On Complete**
8. `SceneLoader` script + both scene-switch **On Click** events
9. **Build Profiles Scene List** with both scenes ticked

**Expand every event row** (click the ▸) so target, function and argument all show.
A collapsed row proves nothing. **Never crop.**

---

## Where everything is, for the lab task

| Lab task requirement | Where |
|---|---|
| Panels in the terrain world near the start point | `Lab06_UI` root — all three, 1.9–2.6 m from the rig |
| Welcome Panel, ≥3 messages, Next, hides itself | `Welcome Panel` → `MessageCycler` |
| Object Panel: slider + size label + dropdown | `Object Panel` → drives `UI Target Cube` |
| Settings Panel: turning mode + move speed | `Settings Panel` |
| Button to `Lab6_SecondScene` | `Settings Panel ▸ Go Button` |
| Button back to the main scene | `Lab6_SecondScene ▸ Travel Panel ▸ Back Button` |
| Locomotion still works when not pointing at UI | Lab 05 rig intact; UI only takes the stick while the ray is on a panel |

### The panels

| Panel | Size | Holds |
|---|---|---|
| Welcome | 800×500 px = 1.6 × 1.0 m | Message text, progress, Next |
| Object | 1000×750 px = 2.0 × 1.5 m | Hide/Show Cube, Size Slider, Size Label, Color Dropdown |
| Settings | 600×620 px = 1.2 × 1.24 m | Smooth Turn, Smooth Movement, Comfort Vignette, Move Speed, Go to Second Scene |
| Travel *(scene 2)* | 760×440 px = 1.52 × 0.88 m | Back to Main Scene |

---

## Beyond the handout

| Addition | Why |
|---|---|
| **Persistent event bindings** | Written as real serialised calls, so the Inspector rows are populated — which is what deliverable 2 asks you to screenshot. A runtime `AddListener` would leave them empty. |
| **Show Cube button** | The handout only hides the cube, leaving the demo a dead end. |
| **Build-list guard in `SceneLoader`** | `LoadScene` silently fails for scenes outside the Build List. It now checks first and logs the exact fix. |
| **MaterialPropertyBlock in `CubeController`** | The handout's `.material.color` clones the material on first access and leaks it every scene load. |
| **Oversized hit targets** | 46 px slider handles, 44 px toggles. A ray at arm's length is far less precise than a mouse. |
| **Dusk colonnade second scene** | A scene switch only reads if the destination looks like somewhere else. |
| **Your name on screen** | Welcome Panel header, Travel Panel subtitle, and a Console line on every scene load. |

---

## If something looks wrong

| Symptom | Fix |
|---|---|
| Panels are there but have **no text** | TMP has no font. Run `Tools ▸ Lab 06 ▸ 0.` |
| Ray passes through a panel | Canvas is missing its **Tracked Device Graphic Raycaster** |
| Nothing responds to `T` | Check there is exactly **one** EventSystem and it has the **XR UI Input Module** and nothing else |
| Scene-switch button does nothing | Both scenes must be in **File ▸ Build Profiles ▸ Scene List**. The Console says so explicitly. |
| An event row is empty in the Inspector | Re-run `1. Build UI Scene`, then the validator |
| Settings Panel drifts over the others | That's **Lazy Follow**. Untick it while building; tick it for the video. |

---

## Submitting

- [ ] Registration number in **Lab Identity** and on the title page
- [ ] 26 figures, uncropped, event rows expanded
- [ ] All three scripts screenshotted in full
- [ ] Build Profiles Scene List with both scenes
- [ ] Mini Task screenshot + one-line answer (written for you in the capture guide)
- [ ] 20–30 s video
- [ ] Export as `Sohaib_Sarwar_465597_Lab06.pdf` → LMS
