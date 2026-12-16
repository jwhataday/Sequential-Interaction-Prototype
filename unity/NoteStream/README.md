# Note Stream (Unity)

Two scripts that spawn a continuous stream of clickable notes. Clicking a note plays a
success sound and animates it out (by default it grows 50% and disappears in 0.3 s).

| File | What it does |
| --- | --- |
| `NoteSpawner.cs` | The one you add to your scene. Holds every setting, spawns notes, handles clicks and sound. |
| `RecordingStudioBuilder.cs` | Editor tool: *Tools > Recording Studio > Build Studio Around Main Camera* builds a vocal booth around the camera and a studio control room behind the window. |
| `NoteMover.cs` | Added to each note automatically. Moves it, despawns it when missed, plays the hit animation. |

Works in Unity 2021.3 or newer, in the Built-in, URP and HDRP render pipelines, with either the
old Input Manager or the new Input System.

## Setting up your scene

1. **Copy the scripts.** Put `NoteSpawner.cs` and `NoteMover.cs` anywhere under your project's
   `Assets/` folder (for example `Assets/Scripts/Notes/`).
2. **Make the note.** Make a sprite (for example one of the arrows), a quad or a 3D model, and drag
   it from the Hierarchy into the Project window to make it a prefab. You can delete it from the
   scene afterwards, or leave it there: a note in the scene is hidden and used as a template.
   - It needs a collider so it can be clicked. If it has none, the spawner adds a trigger
     sphere collider sized to it.
   - To fade a 3D note, its material's Surface Type must be **Transparent**. Sprites fade as they are.
3. **Make the origin.** Create an empty GameObject (*GameObject > Create Empty*), name it
   `Note Origin`, and place it where the notes should come from. Rotate it to aim the stream if you
   use the Origin Forward direction mode or a relative direction.
4. **Add the spawner.** Create another empty GameObject named `Note Spawner` and click
   *Add Component > Note Spawner*.
5. **Fill in the three references:**
   - **Player**: your player object, or the Main Camera. The spawner clicks through the camera
     on or under the player, falling back to the Main Camera.
   - **Note Prefab**: the prefab from step 2.
   - **Origin**: `Note Origin`.
6. **Add the sound.** Drag an audio file (.wav, .mp3 or .ogg) into the Project window, then onto
   **Success Sound**.
7. **Press Play** and click the notes. Select the spawner to see its direction and spread drawn in
   the Scene view (cyan: spawn area and main direction; yellow: spread cone). You can change any
   setting while in Play mode, but Unity resets changes made in Play mode when you stop it, so note
   down the values you like.

If clicks don't register, check that the scene has a camera tagged **MainCamera** (or set
**Click Camera**), and that **Click Layers** includes the note's layer.

## Settings

**Scene References:** Player, Note Prefab, Origin, plus optional Click Camera.

**Stream**
- **Direction Mode**: *Custom Direction* (the Direction vector), *Origin Forward* (the origin's blue
  axis), or *Toward Player*.
- **Direction**, **Direction Relative To Origin**, **Player Aim Offset** (aim above the player's feet).
- **Speed** and **Speed Variation** (units per second, randomized +/-).
- **Spread Angle** (cone of directions, in degrees) and **Spawn Radius** (notes start at random
  points in a disc around the origin).
- **Notes Per Second** and **Frequency Jitter** (0 = metronome-even, 1 = irregular).
- **Play On Start**, **Start Delay**.

**Note Colors**
- **Color Mode**: *Prefab Color*, *Cycle Through Palette* (default), *Random From Palette*, *Random Rainbow*.
- **Note Palette**, **Rainbow Saturation / Brightness**, **Glow Matches Note Color**.
- The color multiplies the note's own color, so use a white or light grey note for clean colors.

**Notes**
- **Facing**: *Face Player* (billboard, best for sprites), *Face Move Direction*, *Keep Prefab Rotation*;
  **Rotation Offset** to correct a model that faces the wrong way.
- **Spin Speed**, **Spin Axis**.
- **Note Scale**, **Scale Variation**, **Spawn Scale In Duration** (notes grow in instead of popping).
- When a note counts as missed: **Note Lifetime**, **Max Travel Distance**,
  **Despawn When Past Player** with **Past Player Distance**.
- **Max Active Notes**, **Use Pooling** (reuses notes for better performance).

**Clicking**
- **Click Mode**: *Mouse Pointer*, or *Player Forward* (center of the screen: for a crosshair, a
  locked cursor or VR gaze).
- **Click Radius**: how forgiving a click is. **Max Click Distance**, **Click Layers**,
  **Auto Add Collider**, **Ignore Clicks Over UI**.

**Click Order**
- **Require Order**: notes only count when clicked in the order they come at you. Clicking a later
  note doesn't hit it: it shakes, and the optional **Wrong Note Sound** plays.
- **Note Order**: *Spawn Order* (oldest note first) or *Nearest To Player* (use this if Speed
  Variation lets notes overtake each other).
- **Hover Only Next Note**: only the note that is next in order glows.
- **Wrong Note Volume**, **Wrong Shake Duration**, **Wrong Shake Amount**.

**Hover Glow** (the note under the mouse, or under the crosshair in *Player Forward* mode)
- **Hover Enabled**, **Glow Color** (alpha = strength), **Glow Size** (1.6 = 60% larger than the note).
- **Hover Fade Time**, **Glow Pulse Amount** and **Glow Pulse Speed** (a gentle "ready" pulse; 0 = steady).
- **Hover Scale Multiplier** (1 = off; try 1.1 for a slight grow on hover).
- **Glow Sprite**: optional custom image, for example a blurred copy of your arrow, so the glow
  follows the arrow's shape instead of being round.
- **Glow Material**: optional, for example an additive material for a brighter glow. If the glow
  looks dark or doesn't appear (possible with the URP 2D Renderer), set this to an unlit sprite material.

**Click Feedback**
- Sound: **Success Sound**, **Sound Volume**, **Pitch Variation**, **Spatial Blend** (2D to 3D),
  **Output Mixer Group**.
- Animation: **Effect Duration** (0.3 s), **Hit Scale Multiplier** (1.5 = +50%), **Hit Scale Curve**
  (the easing), **Fade Out**, **Stop Moving On Hit**, **Hit Effect Prefab** (for example a
  particle burst) and **Hit Effect Lifetime**.

**Events:** On Note Spawned, On Note Hit, On Note Missed, On Empty Click, On Note Hover Enter, On Note Hover Exit, On Wrong Note. Hook up other objects in the
Inspector, for example to update a score text or play a miss sound.

## Sounds included

`Audio/WonderfulChristmastime_FirstChord_Bmaj7.wav`: the song's opening chord (B major 7: B, D#,
F#, A#), synthesized as a short synth chord. Drag it onto **Success Sound** and set **Pitch
Variation** to 0 so the chord stays in tune.

## Using it from other scripts

```csharp
public NoteSpawner spawner;

spawner.StartStream();         // or StartStream(2f) to wait 2 seconds first
spawner.StopStream();
spawner.ClearAllNotes();
spawner.SpawnNote();           // one note right now
spawner.TryHitWithRay(ray);    // e.g. from a VR controller
spawner.SetHoveredNote(spawner.FindNoteAlongRay(ray)); // hover glow from custom input
int score = spawner.HitCount;  // also MissCount, ActiveNoteCount, ResetScore()
spawner.NoteHit += note => Debug.Log("Hit " + note.name);
```
