# Lab 05 — Locomotion in VR · What You Need To Do

CS-365 Virtual and Augmented Reality · Sohaib Sarwar
Scene: `Assets/Lab05/Scenes/Lab5_LocomotionScene.unity`

> Everything in the handout is already built. This file is only the **actions left for
> you**: build it, record the video, grab the screenshots.
>
> The full figure list and capture steps live in
> `Assets/Lab05/Documentation/Lab05_Report_Template.md`.

---

## Step 1 — Build the scene (once)

Run these four menu items **in order**. Each is safe to re-run.

| Menu | Time |
|---|---|
| `Tools ▸ Lab 05 ▸ 1. Build Art Library` | 2–5 min (only needed once) |
| `Tools ▸ Lab 05 ▸ 2. Build Environment Assets` | seconds |
| `Tools ▸ Lab 05 ▸ 3. Build Locomotion Scene` | ~30 s |
| `Tools ▸ Lab 05 ▸ 4. Setup Validator` | instant — must read **43 pass, 0 warn, 0 fail** |

If the validator shows anything other than all-pass, run **3** again and re-check.

**Before submitting:** open `XR Origin (VR) ▸ Locomotion` and put your registration
number into the **Lab Identity** component. It appears in the Console banner and on
the HUD in your video.

---

## Step 2 — Record the 20–30 second video

1. Maximise the **Game** view (hover it, press **Space**).
2. Start your recorder (`Win + G`, OBS, or ShareX).
3. Press **Play**, then **click once inside the Game view** — nothing responds until it has focus.

### Controls

| Keys | Does |
|---|---|
| `[` then hold `I` `J` `K` `L` | **Left** stick — move forward / left / back / right |
| `]` then tap `J` / `L` | **Right** stick — snap turn |
| `]` then hold `I`, aim with mouse, release | Teleport |
| `]` then press `1` | **A** button — jump |
| Hold **Right Mouse** + move | Look around |
| `R` | Reset the headset |
| `H` | Hide / show the HUD |

> Never test walls with `W/A/S/D`. That moves the headset itself, like walking around
> your real room, and it passes through colliders by design. Only `[` + `I/J/K/L` is
> locomotion.

### Shot list

| Time | Do this | Keys |
|---|---|---|
| 0–3 s | Stand still — HUD shows **"Hi, this is Sohaib Sarwar"** | — |
| 3–8 s | Walk across the deck | `[` then hold `I` |
| 8–11 s | Snap turn three times | `]` then tap `L` `L` `J` |
| 11–15 s | Up the ramp, walk off the ledge — **gravity** | `[` then hold `I` |
| 15–18 s | Jump twice | `]` then `1`, `1` |
| 18–22 s | Teleport across the floor | `]` + hold `I`, aim low, release |
| 22–26 s | Teleport onto the **2.5 m platform** | `]` + hold `I`, aim at the glowing pad |
| 26–30 s | Teleport to the **vista tower**, look around | `]` + hold `I`, aim at the tower pad |

That covers every item the handout's deliverable 1 asks for.

---

## Step 3 — Screenshots

25 figures, listed in `Assets/Lab05/Documentation/Lab05_Report_Template.md`.

**Four are mandatory** — the handout names them explicitly:

1. **XR Origin hierarchy fully expanded** — select `XR Origin (VR)`, press `*` on the numpad
2. **Left Controller Input Action Manager** — every foldout open
3. **Right Controller Input Action Manager** — every foldout open
4. **Teleportation Area and Anchor settings**

**Never crop a screenshot.** Grab the whole Unity window.

---

## Where everything is, for the lab task

The handout's Lab Task asks for seven things. All are built; this is where to point in
your report.

| Lab task requirement | Where it is |
|---|---|
| Rig starts standing on the terrain | `XR Origin (VR)` on the start pad at the terrace's south edge |
| Teleportation Area on the **terrain** | `Lab04_Terrain` — uses its Terrain Collider |
| Teleportation Area on the **test-area floor** | `Lab05_LocomotionTerrace ▸ Floor` |
| ≥ 3 Teleportation Anchors | **5**, under `Lab05_Anchors` |
| One anchor only teleportation can reach | `Anchor_04_VistaTower` — 11.5 m deck, no ramp, no stair, nothing in jump range |
| ≥ 1 anchor using Target Up And Forward | `Anchor_01_Platform`, `_02_Ledge`, `_04_VistaTower`, `_05_PhysicsZone` |
| A slope or ledge where gravity is visible | Three: the 0.75 m terrace lip, the 1 m ledge, the open side of the tower deck |
| Left stick = continuous move | `Left Controller` → Smooth Motion **ticked** |
| Right stick = snap turn + teleport | `Right Controller` → Smooth Motion and Smooth Turn **unticked** |
| Gravity and jumping | `Locomotion ▸ Gravity` and `Locomotion ▸ Jump` |

### The five anchors

| Anchor | Where | Match Orientation |
|---|---|---|
| `Anchor_01_Platform` | Top of the 2.5 m platform | Target Up And Forward |
| `Anchor_02_Ledge` | On the 1 m ledge (Starter Assets visual) | Target Up And Forward |
| `Anchor_03_Alcove` | Floor, inside the walls | World Space Up |
| `Anchor_04_VistaTower` | 11.5 m tower — **teleport only** | Target Up And Forward |
| `Anchor_05_PhysicsZone` | Lab 04's physics deck | Target Up And Forward |

### The four test stations

| Station | Tests |
|---|---|
| 01 Walls | Walking into a collider and being stopped |
| 02 Ramp → Ledge | Slope limit, step offset, and a 1 m drop |
| 03 Tall platform (2.5 m) | Too high to walk or jump onto — teleport only |
| 04 Lab 03 props | The handout's Section 1e obstacles |

---

## If something looks wrong

| Symptom | Fix |
|---|---|
| Scene looks washed out or jagged | Run `Tools ▸ Lab 05 ▸ 5. Fix Quality + Switch to Windows`. The project must be on **Windows**, not Android — Android forces the Mobile quality tier |
| Nothing responds in Play Mode | Click once **inside** the Game view |
| You fall through the floor, or never fall | Check `XR Origin` **and** `Locomotion` are both on layer **Ignore Raycast** |
| Teleport ray shows but won't land | The target needs a collider **and** Interaction Layer = **Teleport** |
| Validator reports a failure | Re-run `3. Build Locomotion Scene`, then re-check |

---

## Submitting

- [ ] Registration number in the **Lab Identity** component and on the title page
- [ ] 25 figures, uncropped
- [ ] Mini Tasks 1–5: screenshot + one-line answer each (answers are pre-written in
      `Assets/Lab05/Documentation/Lab05_Report_Template.md`)
- [ ] Every setting changed for a Mini Task **set back**
- [ ] 20–30 s video
- [ ] Export as `Sohaib_Sarwar_465597_Lab05.pdf` → LMS
