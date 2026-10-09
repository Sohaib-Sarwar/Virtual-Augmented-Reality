# Lab 05 — Locomotion in VR

**CS-365: Virtual and Augmented Reality** · Fall 2026
**Class:** BSCS-13ABCDE / BESE-14AB
**Lab Instructor:** Mr. Moeed Ahmed · **Class Instructor:** Dr. Shahzad Rasool

| | |
|---|---|
| **Name** | *Sohaib Sarwar* |
| **Registration No.** | 465597 |
| **Date** | 9 Oct 2026 |
| **Scene** | `Assets/Lab05/Scenes/Lab5_LocomotionScene.unity` |

---

> **How to use this file.** Every section below already has its written answer.
> What is missing is the **screenshots**, marked `[SCREENSHOT: …]`. Take each one
> uncropped (the handout is explicit about that), drop it in place, then export to
> PDF or Word and rename to `<Name>_465597_Lab05`.
>
> In Play Mode, `P` captures a 2× PNG into `Recordings/Lab05/`, and `V` plus `,` / `.`
> cycles eight pre-framed camera angles if you want cleaner figures.

---

## 1. Preparing the Scene for Locomotion

`Lab4_VRScene` was duplicated to `Lab5_LocomotionScene`. The locomotion test area is
a 30 × 30 m floor carrying four stations: a wall run, a ramp up to a 1 m ledge, a
2.5 m platform, and a start pad.

The floor sits 0.75 m proud of the terrain on its own foundation rather than lying
flat on it. Lab 04's terrain is only guaranteed flat within about 28 m of the origin,
and a 30 m square reaches past that, so a bare Plane would have intersected rising
ground at its corners. The raised deck avoids that entirely, and its lip gives a
first, low place to walk off an edge once gravity is added in Section 6.

[SCREENSHOT: Scene view of the whole test area, showing walls, ramp, ledge and platform]

[SCREENSHOT: Hierarchy showing Lab05_LocomotionTerrace expanded]

---

## 2. Locomotion Types at a Glance

| Type | What the user experiences | Comfort | Good for |
|---|---|---|---|
| Continuous move | Glides in the thumbstick direction | Medium — can cause sickness | Exploring, short distances |
| Continuous turn | Rotates smoothly while held | Low — most likely to cause sickness | Experienced VR users |
| Snap turn | Rotates instantly by a fixed angle | High — no rotation is shown | Default turning for most apps |
| Teleportation | Aims a curved ray and jumps instantly | Highest — no motion at all | Long distances, beginners |

Motion sickness arises when the eyes report movement the inner ear does not. Snap
turn and teleportation sidestep it by never showing the movement, which is why snap
turn is the default turning mode in this course.

---

## 3. Adding the Locomotion Core

A `Locomotion` GameObject was added under **XR Origin** carrying the **Locomotion
Mediator**; the **XR Body Transformer** was added alongside it and a **Character
Controller** created on the XR Origin with **Use Character Controller** ticked.

| Property | Value | Why |
|---|---|---|
| Slope Limit | 45 | Steepest slope the user can walk up — covers the ramp |
| Step Offset | 0.5 | Highest step that can be walked onto without jumping |
| Skin Width | 0.08 | Safety gap that stops the capsule sticking in colliders |
| Min Move Distance | 0.001 | Movements smaller than this are ignored |
| Center | (0, 0.76072, 0) | Height ÷ 2 + Skin Width, so the capsule bottom rests on the floor |
| Radius | 0.1 | A thin body, so the user can pass close to walls |
| Height | 1.36144 | The user's body height |

[SCREENSHOT: Inspector — Locomotion GameObject with XR Body Transformer + Locomotion Mediator]

[SCREENSHOT: Inspector — XR Origin with XR Origin, Input Action Manager and Character Controller]

---

## 4. Continuous Movement

A `Move` child was added with a **Dynamic Move Provider**, configured from the
**XRI Default Dynamic Move** preset. Left and Right Hand Move Input resolve to
*XRI Left/Right Locomotion/Move*. Head Transform and Forward Source point at the
Main Camera, the controller transforms are assigned, and Move Speed is **2.5 m/s**.

[SCREENSHOT: Inspector — Dynamic Move Provider fully expanded]

### Mini Task 1 — Hand Relative vs Head Relative

> With **Head Relative**, "forward" is wherever the headset is looking, so the stick
> always drives you along your gaze; switching the left hand to **Hand Relative**
> makes forward follow where the *controller* is pointed instead, so rotating the
> controller steers you while your gaze stays still — useful for strafing around an
> object you are watching, but disorienting as a default, which is why it was set
> back to Head Relative.

[SCREENSHOT: Left Hand Movement Direction set to Hand Relative]

---

## 5. Turning: Snap Turn and Continuous Turn

A `Turn` child carries **both** providers: a **Snap Turn Provider** (XRI Default Snap
Turn preset, Turn Amount **45°**) and a **Continuous Turn Provider** (XRI Default
Continuous Turn preset, Turn Speed **60°/s**). Both components stay ticked — Section 8
hands the choice to the Controller Input Action Manager, with snap turn as the default.

[SCREENSHOT: Inspector — Turn GameObject showing both providers, Mediator assigned]

### Mini Task 2 — Which turning felt more comfortable

> Snap turn was clearly more comfortable, and 45° was the best of the three: 30°
> needed too many flicks to come about and started to feel like stuttering, while 90°
> was efficient but disorienting because too much of the scene changed in one jump.
> Continuous turn at a higher Turn Speed was the least comfortable of everything
> tested — per the table in Section 2, smooth rotation is the single most likely
> thing to cause sickness, because the eyes see sustained rotation the inner ear
> never feels, and raising the speed widens that mismatch.

---

## 6. Gravity and Jumping

`Gravity` (**Gravity Provider**, Use Gravity ticked) and `Jump` (**Jump Provider**,
Jump Height **1.25 m**, Jump Input bound to *XRI Right Locomotion/Jump*) were added.

**XR Origin** was set to layer **Ignore Raycast** (*this object only*, so the
controllers and interactors keep their own layer), and **Locomotion** was set to
**Ignore Raycast** *with* its children. This matters: the Gravity Provider decides
whether the user is standing on something by casting a small sphere down from the
head, and if that cast can see the user's own Character Controller capsule the user
always counts as grounded and never falls after a jump.

[SCREENSHOT: Inspector — Gravity Provider with Sphere Cast settings]

[SCREENSHOT: Inspector — Jump Provider with Jump Input assigned]

[SCREENSHOT: XR Origin and Locomotion both showing Layer = Ignore Raycast]

---

## 7. Rays, Raycasting and the Teleport Interactor

A `Teleportation` child was added with a **Teleportation Provider**. The Starter
Assets **Teleport Interactor** prefab was then made a child of each controller at
**Y = −0.02, Z = −0.035**, which moves the ray origin from the controller's tracking
point to the tip of the controller model.

- A **ray** is an invisible line out from the controller in the direction it points.
- **Raycasting** is the physics engine finding which collider that line hits first —
  so a teleport destination must have a collider.
- The **Near-Far Interactor** from Lab 04 uses a mostly **straight** ray for pointing
  at distant objects.
- The **Teleport Interactor** uses a **Projectile Curve** — a parabola, like a thrown
  ball. Aiming slightly up throws it further, and it lands *on the floor* rather than
  hitting a wall or the sky, which makes distant ground much easier to target.

Each interactor's **Select Input** uses its own hand's *Teleport Mode* action —
left on *XRI Left Locomotion/Teleport Mode*, right on *XRI Right Locomotion/Teleport Mode*.

[SCREENSHOT: Hierarchy — XR Origin fully expanded showing both Teleport Interactors]

[SCREENSHOT: Inspector — Teleport Interactor, Raycast Configuration showing Projectile Curve]

---

## 8. Giving Each Controller Its Job

A **Controller Input Action Manager** was added to each controller with the matching
preset. Under Interactors, the hand's Near-Far Interactor and Teleport Interactor
were assigned and Ray Interactor left empty.

| Thumbstick | Setting | What it does |
|---|---|---|
| Left | Smooth Motion Enabled ✔ | Continuous movement in any direction |
| Right | Smooth Motion ✘, Smooth Turn ✘ | Push left/right → snap turn · push forward → aim teleport, release to go |

[SCREENSHOT: Inspector — Left Controller, Controller Input Action Manager, fully expanded]

[SCREENSHOT: Inspector — Right Controller, Controller Input Action Manager, fully expanded]

### Mini Task 3 — What Smooth Turn Enabled switches between

> On the right controller, **Smooth Turn Enabled** switches that thumbstick's
> left/right axis between the **Continuous Turn Provider** (held = smooth rotation)
> and the **Snap Turn Provider** (each flick = one instant 45° step). It does not
> add or remove turning, it only chooses which of the two providers the stick drives;
> it was left unticked so snap turn remains the default.

---

## 9. Teleportation Areas and Anchors

A **Teleportation Area** was added to the **Floor**, using its existing collider, with
**Interaction Layer Mask** set to **Teleport** (interaction layer 31). The teleport
ray only looks at that layer.

Five **Teleportation Anchors** were placed:

| Anchor | Where | Match Orientation |
|---|---|---|
| 01 Platform | Top of the 2.5 m platform | Target Up And Forward |
| 02 Ledge | On the 1 m ledge | Target Up And Forward |
| 03 Alcove | Floor, inside the walls | World Space Up |
| 04 Vista Tower | 11.5 m deck, no ramp or stair | Target Up And Forward |
| 05 Physics Zone | Lab 04's physics deck | Target Up And Forward |

Each anchor's **Teleport Anchor Transform** points at its own pad so the user lands
centred on it, **Is Trigger** is left unticked because the teleport ray ignores
trigger colliders, and the anchors rotated to **Target Up And Forward** have their
blue Z arrow turned toward the point of interest.

[SCREENSHOT: Inspector — Floor with Teleportation Area, Interaction Layer Mask = Teleport]

[SCREENSHOT: Inspector — Anchor_01_Platform with Teleportation Anchor settings]

[SCREENSHOT: Play Mode — teleport ray curving onto the floor with the reticle visible]

### Mini Task 4 — Comparing line types

> **Projectile Curve** was easiest by a clear margin. A **Straight Line** has to be
> aimed almost at the floor to land anywhere useful, so small hand tremors swing the
> landing point a long way and distant ground is nearly impossible to hit. The
> **Bezier Curve** bends toward the controller's end point and was steadier than
> straight, but its shape depends on two control points, so it reacts less
> predictably to small aim changes. The **Projectile Curve** behaves like a thrown
> ball: aiming slightly up throws it further, it always comes down onto the floor,
> and raising **Velocity** extends the reach without changing how it is aimed.

[SCREENSHOT: Straight Line]  [SCREENSHOT: Bezier Curve]  [SCREENSHOT: Projectile Curve with higher Velocity]

### Mini Task 5 — Match Orientation on the platform anchor

> With **Target Up And Forward** the user lands facing wherever the anchor's blue Z
> arrow points — here, back toward the test area — so the view after teleporting is
> the same every time regardless of which way they were looking when they aimed.
> Switching that anchor to **World Space Up** keeps the landing position identical
> but stops the anchor controlling facing: the user keeps whatever direction they
> were already looking, so arriving on the platform can leave them staring off the
> back edge.

[SCREENSHOT: Platform anchor set to World Space Up, after teleporting onto it]

---

## Lab Task

The Lab 04 world is now fully explorable with the Lab 05 locomotion system.

- The **XR Origin** starts standing on the test-area floor, which sits on the terrain.
- A **Teleportation Area** was added to the **terrain** (its Terrain Collider is used
  for the raycast) *and* kept on the test-area **Floor**, so both surfaces accept teleports.
- **Five anchors**, including one on the vista tower — 11.5 m up, with no ramp, no
  stair and nothing within jump range, so teleportation is the only way to reach it —
  and several using **Target Up And Forward** so the user lands facing a point of interest.
- Gravity is clearly visible at three heights: the 0.75 m terrace lip, the 1 m ledge,
  and the open west side of the tower deck.
- Controls: **continuous movement on the left thumbstick**, **snap turn and
  teleportation on the right**, plus **gravity and jumping**.

[SCREENSHOT: Play Mode — walking across the terrain]
[SCREENSHOT: Play Mode — standing on the vista tower after teleporting]
[SCREENSHOT: Setup Validator window showing all checks passing]

---

## Beyond the handout

| Addition | Why it is there |
|---|---|
| **Comfort tunnelling vignette** | XRI's vignette driven by the move and continuous-turn providers — the actual mechanism Section 2 describes for avoiding sickness, wired up rather than only discussed. Snap turn is excluded because it shows no motion to mask. |
| **Live locomotion HUD** | Speed, grounded/airborne state, active provider, turn style and jump/teleport/snap counters, so the recorded video evidences each feature as it is used. |
| **Anchor beacons** | Pulsing ring and light shaft on each anchor, brightening with proximity, so every destination is findable. |
| **Procedural PBR art pipeline** | All materials generated from height fields so albedo, normal and mask maps agree; all boxes chamfered so edges catch light. |
| **Two graded looks** | Daylight and Golden Hour post-processing, both free of motion blur, chromatic aberration and film grain, which read as nausea in a headset. |

---

## Deliverable checklist

- [ ] 20–30 s Play Mode video: continuous movement on the terrain, snap turn, falling or jumping, teleport to the area and to the anchors including the elevated one
- [ ] All screenshots above filled in, uncropped
- [ ] Mini Tasks 1–5 answered (text already written; add the screenshots)
- [ ] Lab task section completed
- [ ] File renamed `<Name>_465597_Lab05` and uploaded to LMS before the deadline
