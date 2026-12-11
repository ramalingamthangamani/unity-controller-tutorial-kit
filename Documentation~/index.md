# Controller Tutorial Kit

[![Unity 6](https://img.shields.io/badge/Unity-6000.0-000000?logo=unity&logoColor=white)](https://unity.com/releases/editor/archive)
[![UPM](https://img.shields.io/badge/UPM-com.ram.controller--tutorial--kit-2563eb)](package.json)
[![License: MIT](https://img.shields.io/badge/License-MIT-22c55e.svg)](LICENSE.md)
[![GitHub release](https://img.shields.io/github/v/release/ramalingamthangamani/unity-controller-tutorial-kit?label=release)](https://github.com/ramalingamthangamani/unity-controller-tutorial-kit/releases)

> **Controller Tutorial Kit** — a hands-on VR controller button, trigger, grab and practice tutorial for Unity 6.

A hands-on tutorial that teaches a VR wearer what the buttons on their controllers do, by
having them press each one. Out of the box it teaches the **trigger** and the **grab button**.

It is a standalone Unity package (`com.ram.controller-tutorial-kit`). Nothing under `Runtime/`
names an XR SDK, Input System, UGUI, or TextMeshPro.

## Install

Package Manager ▸ **Add package from git URL** (or **Add package from disk…** pointing at `package.json`), or add to `Packages/manifest.json`:

```json
"com.ram.controller-tutorial-kit": "https://github.com/ramalingamthangamani/unity-controller-tutorial-kit.git#v1.0.0"
```

You can also copy the package folder into `Assets/` or export a `.unitypackage` via **Tools ▸ Controller Tutorial Kit ▸ Export Package…**.

## What the wearer sees

A card in front of them, with **the rig's own controller models standing on it**: the same
models the camera rig would put in their hands, copied for display.

1. **The controllers.** Both models face the wearer, buttons up.
2. **The trigger.** Both models turn to a side view. The trigger itself turns blue on each, with
   its name on a line beside it.
3. **The grab button.** The same, for the grab button.
4. **Now you.** The card asks for the trigger with the left hand, then the right; then the grab
   button, held for a second, left then right. The control being asked for is blue on that
   hand's model, fills toward green as it is pressed, and the model's own trigger or grab
   button moves with the wearer's finger.
5. **Pick up the ball.** A ball appears within reach. Take it with the grab button, then let go.

Steps 1 to 3 are shown, not asked. Each waits for the wearer to press any button ("Press any
button to continue"), so it is read at their own pace. A press counts only once every button
has been let go and the card has been up for a moment, so one press cannot run through two
cards. Untick **Press To Continue** on the profile to have them move on by the clock instead. Every hands-on step ends with letting go. A short tick in the controller confirms each one.

- **Holding A or X for a second and a half skips it**, from any step, shown or hands-on.
- If a controller is not connected, the card asks for it by name instead of sitting silent.

### When there is no model to copy

With no controller model on the rig (or no adapter for the XR stack) the card draws both
controllers itself, as a flat diagram, and lights the control there instead. Nothing has to be
configured and nothing breaks. The same goes for the ball: with nothing able to supply one,
the grab lesson ends with its presses.

### Pointing at the controller in the hand instead

The profile's **In Hand Callouts** switch (off by default) also shows the real controllers in
the wearer's hands and puts the same blue ring and name on the actual button there. A rig that
hides its controllers in favour of hands has to lift that itself; see below.

## Using it

1. Copy the `ControllerTutorialKit` folder into `Assets/` (or use **Tools ▸ Controller Tutorial
   Kit ▸ Export Package…** in the project it is in, and import the package).
2. **Tools ▸ Controller Tutorial Kit ▸ Add Tutorial To Scene**.
3. Press Play. The card stands in front of the viewer and the tutorial begins.

That is all, for a project on Meta XR SDK with Unity UI and TextMesh Pro.

### As one screen of your own flow

The tutorial's arming is its `enabled` flag: enabling the component begins it, disabling it
stops and hides it.

```csharp
tutorial.Completed += outcome => ShowNextScreen();   // subscribe first
tutorial.enabled = true;                             // then begin
```

Author the component **disabled**, set **Placement** to *As Authored* if you have already put it
where you want it, and untick **Disable When Done** if your flow takes it down itself.
`Skip()` ends it at once. `Completed` is raised exactly once per run, for every way a run can
end, so a flow waiting on it is never left waiting.

| Outcome | Meaning |
|---|---|
| `Finished` | The wearer performed every step. |
| `Skipped` | Something called `Skip()`. |
| `NoInput` | No input adapter is registered, so no step could be performed. Logged as an error. |
| `AlreadyCompleted` | The profile remembers completion and this device has done it before. |

### Changing what it teaches

**Tools ▸ Controller Tutorial Kit ▸ Create Profile Asset**, and assign it to the component.
The profile holds everything that is content:

- **Showing before asking**: how long the opening and each demonstration stay up. Zero for
  either leaves it out; zero for both goes straight to the hands-on steps.
- **Lessons**: one per control. Each has a title, an instruction, the control
  (`IndexTrigger`, `Grip`, `PrimaryButton`, `SecondaryButton`, `Thumbstick`), which hands
  (`Either`, `Left`, `Right`, `EachInTurn`, `BothTogether`), how long it must be held
  (0 is a simple press), the short **callout label** that points at the real button, and an
  optional **practice** (`GrabObject` adds the pick-it-up step). A lesson for another button
  is a new entry in the list.
- **Words**: every line the card shows.
- **Press and release thresholds.**
- **Skipping**: which control, and how long it is held. Zero seconds removes the way out,
  which leaves a wearer who cannot perform a step stuck; not recommended.
- **Practice object**: where it appears, its size and colour.
- **Remember Completion**: off by default, so the tutorial is shown on every launch. That
  suits a shared training headset, which meets a new wearer most times. Switch it on to show
  the tutorial once per device.

Write instructions by **finger**, not by button. Many projects draw hands and hide the
controllers, and a wearer who cannot see a button can only feel for one.

### Changing how it looks

**Tools ▸ Controller Tutorial Kit ▸ Create Card Style Asset** (fonts, colours, size in the
room), assign it to the card, then **Rebuild Card On Selected Tutorial**.

**Tools ▸ Controller Tutorial Kit ▸ Preview ▸ Write Card (PNG)** photographs the card and
writes it to `Temp/ControllerTutorialKit/`, so the look can be checked with no headset.

## How it is built

```
ControllerTutorialKit/
  Runtime/                 no references; names no XR SDK and no UI framework
    ControllerTutorialSession  the rules: steps walked Press, Hold, Release (pure)
    ControllerTutorialProfile  lessons, words, thresholds (ScriptableObject)
    ControllerTutorial         the component: the loop around the rules
    IControllerTutorialInput        seam: where controller state comes from
    IControllerTutorialHaptics      seam: the controller's motor (optional)
    IControllerTutorialControllers  seam: the real controllers in the hands (optional)
    IControllerTutorialPractice     seam: an object to pick up (optional)
    IControllerTutorialView         seam: whatever draws it
  Adapters/
    Meta/                  OVRInput (buttons, vibration); shows the SDK's controller models
                           and finds the button a label points at
    MetaInteraction/       the practice ball (Meta Interaction SDK grab components)
    UGUI/                  the world-space card, the in-hand callout, the controller drawing
      Editor/              add to scene, rebuild card, previews
  Editor/                  profile asset, status, export
  Tests/                   the rules, the words, and the package boundary
```

The runtime knows nothing about Meta, Unity UI or TextMesh Pro. Each adapter is its own
assembly with a define constraint set by its package being installed, so in a project without
that package the adapter is skipped instead of failing to compile. Adapters register
themselves when the assemblies load; nothing has to be wired.

**The card is built by one routine**, `ControllerTutorialCard.Build`, in the editor and at
runtime. There is no prefab. A tutorial with no card under it builds one when it begins.

**The models on the card are the rig's own** (`IControllerTutorialModels`): the Meta adapter
picks the model for the headset that is on, by the SDK's own rule, and copies it. One control
is coloured by building a second mesh from only the triangles that follow that control's bone
(`ControllerPartHighlight`), so the trigger turns blue and still moves when pressed. The poses
(front view, side view), the model size and the highlight colour are on the card style.

**The fallback controller is drawn in code** (`ControllerDiagramPainter`), as a few shapes seen
from the side. The kit ships no texture and no picture of any vendor's controller. The drawn
sprites are made in memory and are not saved into the scene.

### If your project hides the controllers

Many projects draw hands and hide the controller models. The Meta adapter opens the SDK's own
two switches for the length of the tutorial (`OVRControllerHelper.m_showState` and
`showWhenHandsArePoweredByNaturalControllerPoses`) and puts them back afterwards. It cannot
know about a project's OWN way of hiding them. If yours switches the controller visual off
some other way, lift that when you enable the tutorial and restore it when the tutorial
completes, and consider hiding the hand meshes for the same stretch so they do not cover the
trigger. Until you do, the tutorial simply uses the drawn controllers on the card.

### Three rules worth knowing

- **A step arms only after its control has been seen released.** A tutorial often starts
  straight after a screen that used the same control, with the wearer still holding it.
- **A hold is unbroken.** Letting go early starts the time again.
- **The next step does not start under a held control.** Every step ends with letting go.

### Writing an adapter for another stack

Implement `IControllerTutorialInput` (is this hand's controller connected; how far is this
control pressed, 0 to 1) and register it:

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
private static void Register()
    => ControllerTutorialServices.RegisterInput(new MyInput(), "My XR stack");
```

Put it in its own assembly under `Adapters/` with a define constraint on its package. A view
for another UI system implements `IControllerTutorialView` and registers a factory the same
way. The boundary test in `Tests/` fails the build if the runtime ever names an SDK directly.

## What it does not do

- **It does not teach pointing.** The trigger lesson is a press. Aiming a ray at a button is
  left to the first screen of yours that needs it.
- **It reads controllers, not tracked hands.** With hand tracking and no controllers it asks
  for the controllers.
- **The in-hand labels are placed on the model's button bones.** A bone's pivot is near the
  button but not always on its visible face, so check the ring's position in a headset once
  per controller generation.
- **The fallback drawing is a generic controller.** It shows where the trigger and the grab
  button sit under the fingers; it is not a likeness of a particular model.
- **It has no voice.** `StepCompleted`, `LessonChanged` and `Completed` are there for a host
  to hang its own sound on.

## Tests

`ControllerTutorialKit.Tests`, EditMode: the session's rules, the status wording, and the
package boundary. The card, the in-hand callouts, the practice ball and the Meta adapters need
a running scene and a device, and are not covered by a test; use the card preview and one pass
in the headset.

### Checking a headset build

In `adb logcat -s Unity`, a healthy run logs nothing from `[ControllerTutorial]` at error
level. `No input source` means the Meta adapter is not in the build. `No controller models on
this rig` is information, not a fault: the card is drawing the controllers instead.

---

## Requirements

- Unity **6000.0** (Unity 6) or newer
- An XR rig with tracked controllers
- Meta XR SDK and Unity UI / TextMeshPro are optional - the included adapters auto-enable when present

## Documentation

- [Documentation~/index.md](Documentation~/index.md) - full package guide
- [CHANGELOG.md](CHANGELOG.md) - release history
- [LICENSE.md](LICENSE.md) - MIT license

## Contributing

Issues and pull requests are welcome. For larger changes, please open an issue first so the approach can be discussed.

## License

MIT License — Copyright (c) 2026 VR Knee Surgery. See [LICENSE.md](LICENSE.md).
