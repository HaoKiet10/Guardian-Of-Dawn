# Squad sprite stills – Google Flow prompts

Design reference: `Assets/Art/_ArtDirection/sheets/squads_concept_final.png` (locked 2026-11-27).

The squads are not drawn frame by frame. Each soldier gets a few **still poses** in 3 directions; Unity
animates them (bob, lean, recoil, fall, fade) and adds effects on top.

## Stills needed

| Soldier | Sheet 1 | Sheet 2 | Sheet 3 | Sheet 4 |
|---|---|---|---|---|
| Warden | idle | fire | skill: Hold | – |
| Hunter | idle | fire | skill: Execute | – |
| Engineer | idle | fire (pistol) | skill: Emergency Build | repair |

Each sheet = one image with the same pose in 3 directions, left to right: **S** (toward camera),
**E** (facing right), **N** (facing away). W is E flipped in Unity. Walk, attack and death have their own drawn frames (see "Drawn frames" below).

Total: 13 images. Start with **Warden – idle** and check it before making the rest.

## How to generate in Flow

1. Attach `squads_concept_final.png` **and** `Assets/Art/_ArtDirection/refs/style_anchor_towers.png`.
2. Paste the **shared block**, then the **pose block** for the sheet.
3. Generate a fresh image (do not edit an earlier one: edits keep the old camera and pose).
4. Save the image as it comes from Flow into `Assets/Art/_ArtDirection/squad_raw/<soldier>_<pose>.png`
   (e.g. `warden_idle.png`). Do **not** put it in `Assets/Art/Squads/`: the sprite importer there would
   slice it into 128 px cells. A script cuts the 3 figures, removes the magenta and the watermark, scales
   them to the 128 px cell and writes the game sprites into `Assets/Art/Squads/`.

### Shared block (paste first, every time)

```
Character turnaround sprite sheet for a 2D top-down tower defense game. ONE soldier, drawn THREE times in a single row, evenly spaced, same size, same pose, feet on the same baseline:
1) left: facing toward the camera (front),
2) middle: facing right (side profile),
3) right: facing away from the camera (back).

Copy the soldier design EXACTLY from the attached concept image: chunky proportions about 3 heads tall, steel-blue-grey fatigues, gunmetal plate carrier, orange stripe on the helmet, cool white sun cloak #eef2f5 with blue-grey shadows, small yellow-amber visor #ffc94a flipped UP on the helmet so the face is visible.

Match the attached tower art style: flat cel shading, 3 tones per colour, one soft highlight max, thick dark-violet outline #2c2240, broad flat colour areas, few small details, one light from the top-left.

Camera looks down from above at about 40 degrees, the same angle as the attached towers: tops of helmet and shoulders visible, body foreshortened. Each figure has a small soft dark contact shadow under the feet.

Background: one flat solid pure magenta #FF00FF, no gradient, no floor, no texture, nothing else in the image. No text, no labels, no watermark.
```

### Warden – older man, dark skin, short grey beard, long cloak to the knees, big rectangular shield with a yellow-black hazard border, short rifle

**idle**
```
Pose: WARDEN standing guard, calm and planted, feet wide. Shield held upright at his side, resting on the ground, rifle held low in the other hand. Cloak hanging still. From the back: the cloak covers most of the body, the shield edge visible at the side.
```

**fire**
```
Pose: WARDEN firing from behind cover: shield planted on the ground in front of him, crouched slightly, rifle resting across the top edge of the shield and aimed forward. Same pose turned for each direction (in the back view we see him aiming away, shield in front of him).
```

**skill_hold** (Hold: the whole wall takes no damage for a few seconds)
```
Pose: WARDEN in his defining moment: shield slammed down hard into the ground in front of him, both hands bracing it, body leaning into it, head down, cloak blown back. The shield face glows with a soft warm yellow light (flat glow shape, hard edge, no bloom).
```

### Hunter – young man, light skin, short shoulder cape, long rifle with an injector spike under the barrel, small acid-green #a6ff4d solvent canister on the hip with a hose into the rifle

**idle**
```
Pose: HUNTER alert and ready, weight on the front foot, rifle held diagonally across the body pointing down-forward, head turned slightly as if scanning for targets.
```

**fire**
```
Pose: HUNTER aiming down the sights, rifle raised to the shoulder and pointed forward, legs braced, leaning in.
```

**skill_execute** (Execute: one big hit, extra damage on healing wax)
```
Pose: HUNTER mid-lunge, stabbing forward with the injector spike under the barrel, rifle thrust out at full arm length, front knee bent deep, cape flying behind. The spike tip and the hose glow acid green #a6ff4d.
```

### Engineer – woman in her thirties, tan skin, short ponytail, short shoulder cape, big backpack with a folding mechanical arm, oversized wrench, teal #2fa39a tool accents, small pistol on the thigh

Lessons from the Hunter and Warden: draw every hold as a real-life carry with no hand hanging free (a free
hand is what swings in the walk video), do not draw muzzle flashes (Unity adds them), and keep the shadow
centred under the feet. Save as `squad_raw/engineer_idle.png`, `engineer_fire.png`, `engineer_skill.png`,
`engineer_repair.png`.

**idle**
```
Pose: ENGINEER standing relaxed but ready, feet shoulder-width apart, weight even. The oversized wrench rests on her right shoulder, her RIGHT hand gripping its handle near the head. Her LEFT hand holds the left shoulder strap of her backpack at chest height. Both hands are busy; no hand hangs free. The small pistol stays holstered on her right thigh. The mechanical arm is folded up tight above the backpack, claw closed. From the back the backpack, tool rack and folded arm are the main shape, the wrench head showing above her right shoulder. Contact shadow centred under her feet.
```

**fire**
```
Pose: ENGINEER firing her small pistol in a real two-handed grip: arms extended forward at shoulder height, right hand on the grip, left hand wrapped around it, sights at eye level, feet apart and knees slightly bent, leaning in. The wrench hangs clipped to the side of her backpack. The mechanical arm stays folded. No muzzle flash, no smoke. In the back view we see her aiming away, both elbows out at her sides. Contact shadow centred under her feet.
```

**skill_build** (Emergency Build: instantly rebuilds a destroyed structure). Five options to test; save each as
`squad_raw/engineer_skill_<option>.png`, then copy the one you pick to `engineer_skill.png`.

Option `drone` – Build drone throw
```
Pose: ENGINEER mid-throw like a grenade toss: back foot pushing off, body twisting forward, her LEFT arm stretched forward at shoulder height having just released a small teal #2fa39a quad-drone, which hangs in the air just past her hand with its four rotors unfolding and a glowing teal eye. Her RIGHT hand keeps the wrench on her right shoulder. The mechanical arm stays folded on the backpack. Ponytail and cape swing with the throw. In the back view she throws away from the camera, the drone small beyond her arm. Contact shadow centred under her feet.
```

Option `foam` – Foam cannon
```
Pose: ENGINEER spraying construction foam: a thick hose runs from her backpack to a chunky nozzle held in BOTH hands at hip height like a fire hose, legs braced wide, leaning back against the push. A thick curved arc of teal #2fa39a fast-setting foam shoots forward from the nozzle and hardens into lumpy blocks at its end (flat cel-shaded shapes, hard edges, no glow blur). The wrench hangs clipped to the side of her backpack; the mechanical arm stays folded. In the back view the foam arc goes away from the camera. Contact shadow centred under her feet.
```

Option `blueprint` – Hologram blueprint
```
Pose: ENGINEER directing a build: she holds a rugged tablet up in her LEFT hand, and a flat teal #2fa39a wireframe of a small wall section projects forward from it in the air in front of her (thin straight lines, hard edges, no glow blur). Her RIGHT hand points at the wireframe. The mechanical arm is unfolded over her shoulder, its claw reaching toward the wireframe as if placing it. The wrench hangs clipped to the side of her backpack. In the back view the wireframe floats beyond her, away from the camera. Contact shadow centred under her feet.
```

Option `weld` – Power-tool weld
```
Pose: ENGINEER welding at full power: the mechanical arm swings forward over her right shoulder holding a big welding torch, and she braces the arm with BOTH hands like a jackhammer, legs wide, leaning in. A short sharp teal #2fa39a flame shoots forward from the torch and a spray of small flat teal and white sparks bursts back around it (flat shapes, hard edges, no glow blur). The wrench hangs clipped to the side of her backpack. In the back view the torch points away from the camera. Contact shadow centred under her feet.
```

Option `rally` – Rally signal
```
Pose: ENGINEER rallying the squad: her RIGHT fist thrusts the wrench straight up overhead, her LEFT fist clenched at her chest, mouth open shouting, feet planted wide. The mechanical arm is raised high beside the wrench and a teal #2fa39a flare pops from its open claw (a flat star-burst shape, hard edges, no glow blur). Cape flicked back. In the back view the wrench and the arm rise above her helmet. Contact shadow centred under her feet.
```

**repair** (stands next to the wall and heals it; no code uses it yet, so this sheet can wait)
```
Pose: ENGINEER working: leaning forward, wrench held in both hands turning a bolt in front of her at waist height, the mechanical arm reaching forward beside her holding a small welding torch with a tiny teal #2fa39a spark (flat shape, no glow blur). Contact shadow centred under her feet.
```

## Drawn frames: walk cycle and death

For real leg movement the walk is drawn, not faked: **4 drawings per direction**, the same cycle the
wax sprites use (`Tools/ArtGen/build_wax_from_poses.py`). Unity still adds the bob, lean and timing.

| Soldier | Images | File names in `squad_raw/` |
|---|---|---|
| Warden | 3 walk (S, E, N) + 1 death | `warden_walk_s.png`, `warden_walk_e.png`, `warden_walk_n.png`, `warden_death.png` |
| Hunter | 3 walk + 1 death | `hunter_walk_s.png` … `hunter_death.png` |
| Engineer | 3 walk + 1 death | `engineer_walk_s.png` … `engineer_death.png` |

Make **one direction per image** (4 figures in a row): one image with all 12 drifts more between frames.
Generate the **E row first**: the side view shows the leg swap most clearly, so it is the one to judge.

### Walk block (paste after the shared block, replacing its "three times" layout line)

```
Layout override: ONE soldier drawn FOUR times in a single row, evenly spaced, identical size, feet on the
same baseline: a 4-frame walk cycle, left to right:
1) CONTACT: right leg forward with heel touching the ground, left leg back on its toes, body at its lowest,
   left arm forward, right arm back.
2) PASSING: right leg straight under the body carrying the weight, left knee lifted and passing forward,
   body at its highest, arms close to the body.
3) CONTACT (opposite): left leg forward heel down, right leg back on its toes, body lowest, right arm forward.
4) PASSING (opposite): left leg straight under the body, right knee lifted passing forward, body highest.
The two contact frames are mirror steps, not copies; legs must clearly swap. The upper body, helmet,
gear and weapon stay the same in all four, only a small cloak sway following the step.
Direction for all four: <DIRECTION>.
```
`<DIRECTION>` is one of:
- `walking toward the camera (front view)`
- `walking to the right (side profile)`
- `walking away from the camera (back view)`

Per soldier, add one line:
- Warden: `Shield carried upright at his side, rifle held low; heavy, steady steps.`
- Hunter: `Rifle held at low ready across the body, leaning forward; quick, light steps.`
- Engineer: `Wrench resting on her shoulder, backpack and folded mechanical arm bouncing slightly.`

### Walk from a video (image-to-video)

The video keeps whatever grip the start frame shows, so the start frame must already hold the weapon the
right way. Two steps:

**Step 1: fix the start frame (image edit).** In Flow, edit
`Tools/ArtGen/source/squad_video/hunter_walk_e_start.png` (frame 1 of the approved walk sheet, alone on
magenta) with:
```
Edit only his arms, hands and rifle; keep everything else identical (pose of the legs, helmet, face,
cape, canister, colours, outline, size, position, magenta background).
He carries the rifle at a real military LOW READY, side view facing right:
- the stock butt tucked into his right shoulder,
- his right hand wrapped around the pistol grip, index finger straight along the side of the gun above
  the trigger guard (not on the trigger),
- his left hand under the handguard, in the middle of the barrel, palm up, clearly BEHIND the injector
  spike; nothing at all in front of the hand except the barrel and the spike,
- elbows tucked in close to the body, rifle angled about 30 degrees down, muzzle pointing at the ground
  a few steps ahead,
- the green hose still runs from the canister on his hip into the rifle.
Exactly two hands, five fingers each, both on the rifle. No hand or fingers near the muzzle.
```
Save it as `hunter_walk_e_start_v2.png` next to the original and check it before step 2.

**Step 2: the video.** In Flow use **Frames to Video**, set the fixed image as the first **and** last
frame (so the clip loops), 16:9, 8 s, sound off if offered. Save the clip as
`Assets/Art/_ArtDirection/squad_raw/<soldier>_walk_<dir>.mp4`. Pick one stride by hand (8 evenly spaced
frames, skipping any with ghost limbs), list them in `WALKS` in `Tools/ArtGen/build_squad_walk_from_video.py`
and run it: it writes `Assets/Art/Squads/<Soldier>/squad_<soldier>_walk_<dir>.png` (one row of 8 cells),
which goes into the squad asset's `poses.walkS / walkE / walkN`.

Hunter, facing right:
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame
exactly. The soldier walks IN PLACE in a steady looping walk cycle, facing right, like a sprite on a
treadmill: he stays in the centre of the frame and never moves across it.

ONLY THE LEGS AND THE CAPE MOVE. His legs alternate step after step: front heel down, back leg pushing
off, back knee lifting and passing forward, then the other leg. Quick, light, alert steps, a small
up-and-down bounce on each step. The short white cape sways slightly behind him.

The upper body is locked: torso, both arms, both hands and the rifle are one rigid piece that only rides
the small bounce. He holds the rifle at military low ready exactly as in the start frame: stock in the
right shoulder, right hand on the pistol grip with the finger straight off the trigger, left hand under
the middle of the handguard, rifle angled down at the ground ahead. The hands never slide, never let go,
never change position along the gun, and the arms never swing. The acid-green canister on his hip and
the green hose into the rifle stay attached. Head and helmet steady, eyes forward.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip, only the soft dark oval
shadow, centred right under his body and staying in that exact spot the whole clip. Style, colours, outline thickness and size identical in every frame.

Avoid: arm swinging, a free hand, extra hands or fingers, fingers on the muzzle or the spike, hands
sliding along the rifle, the rifle changing length or angle, other characters, text, motion blur,
lighting changes.
```
Other directions: replace "facing right" with "facing toward the camera" or "facing away from the camera"
and use that direction's still as the start frame (fixed the same way first). The front and back start
frames are cut from the idle sheet: `hunter_walk_s_start.png`, `hunter_walk_n_start.png`. Their step-1
edits:

Hunter, toward the camera (`hunter_walk_s_start.png` → `hunter_walk_s_start_v2.png`):
```
Edit only his legs, arms, hands and rifle; keep everything else identical (helmet, visor, face, cape,
vest, canister, colours, outline, size, magenta background). He faces straight toward the camera.
Legs: mid-step of a walk, his right foot a short step forward, left foot behind, both boots on the ground.
Rifle at a real military LOW READY across his body: stock tucked into his right shoulder, right hand on the
pistol grip with the index finger straight off the trigger, LEFT hand under the middle of the handguard,
rifle diagonal across the front of his body, muzzle pointing down at the ground in front of his left foot,
the spike tip ending above his boots. Elbows tucked in. The green hose still runs from the canister on
his hip into the rifle.
Exactly two hands, both on the rifle; no hand hanging free at his side.
Shadow: move the soft dark oval shadow so it is centred exactly under his body, its middle halfway
between his two boots and right under the centre of his helmet; same size, softness and colour as now.
```

Hunter, away from the camera (`hunter_walk_n_start.png` → `hunter_walk_n_start_v2.png`):
```
Edit only his legs, arms and rifle; keep everything else identical (helmet with the orange stripe,
cape, colours, outline, size, magenta background). He faces straight away from the camera.
Legs: mid-step of a walk, his right foot a short step forward, left foot behind, both boots on the ground.
Rifle at a real military LOW READY, held in front of him and mostly hidden by his body and cape: only the
stock at his right shoulder and the muzzle end with the spike showing low beside his left hip, pointing
down and forward, away from the camera. Both elbows tucked in, both hands in front of him on the rifle
(not visible); no hand hanging free at his side. Nothing sticks up above his shoulders.
Shadow: move the soft dark oval shadow so it is centred exactly under his body, its middle halfway
between his two boots and right under the centre of his helmet; same size, softness and colour as now.
```

Hunter video, toward the camera (start and end frame: `hunter_walk_s_start_v2.png`):
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame
exactly. The soldier walks IN PLACE in a steady looping walk cycle, facing toward the camera, like a
sprite on a treadmill: he stays in the centre of the frame, never moves across it, never comes closer
and never grows or shrinks.

ONLY THE LEGS AND THE CAPE MOVE. His legs alternate step after step: one boot steps forward toward the
camera while the other pushes off behind, knee lifting and passing forward, then the other leg. Quick,
light, alert steps, a small up-and-down bounce on each step. The short white cape sways slightly at his
sides.

The upper body is locked: torso, both arms, both hands and the rifle are one rigid piece that only rides
the small bounce. He holds the rifle at military low ready exactly as in the start frame, diagonally
across the front of his body: stock in the right shoulder, right hand on the pistol grip with the finger
straight off the trigger, left hand under the middle of the handguard, muzzle and spike pointing down
beside his left boot. The hands never slide, never let go, never change position along the gun, and the
arms never swing. The acid-green canister on his hip and the green hose into the rifle stay attached.
Head and helmet steady, face looking straight at the camera.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip, only the soft dark oval
shadow, centred right under his body and staying in that exact spot the whole clip. Style, colours,
outline thickness and size identical in every frame.

Avoid: arm swinging, a free hand, extra hands or fingers, fingers on the muzzle or the spike, hands
sliding along the rifle, the rifle changing length or angle, the spike hitting the boots, turning to the
side, other characters, text, motion blur, lighting changes.
```

Hunter video, away from the camera (start and end frame: `hunter_walk_n_start_v2.png`):
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame
exactly. The soldier walks IN PLACE in a steady looping walk cycle, facing away from the camera, like a
sprite on a treadmill: he stays in the centre of the frame, never moves across it, never walks away into
the distance and never grows or shrinks.

ONLY THE LEGS AND THE CAPE MOVE. Below the cape his legs alternate step after step: one boot steps
forward away from the camera while the other pushes off, the heel of the back boot lifting toward the
camera, then the other leg. Quick, light, alert steps, a small up-and-down bounce on each step. The short
white cape on his back sways gently from side to side with each step.

The upper body is locked: torso, both arms, the helmet and the rifle are one rigid piece that only rides
the small bounce. He holds the rifle at military low ready in front of him exactly as in the start frame:
mostly hidden by his body and cape, only the stock end at his right shoulder and the muzzle with the spike
showing low beside his left hip, pointing down. The rifle never moves, never rises, never swings, and no
hand or arm ever comes out from behind the cape. Helmet steady, facing straight ahead, away from the
camera.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip, only the soft dark oval
shadow, centred right under his body and staying in that exact spot the whole clip. Style, colours,
outline thickness and size identical in every frame.

Avoid: arm swinging, a hand appearing at his side, the rifle moving or rising onto his shoulder, the
rifle stock rising above his shoulder, the spike swinging, turning around or showing his face, other
characters, text, motion blur, lighting changes.
```

Warden start frames are cut by `python Tools/ArtGen/cut_walk_start_frames.py warden` (S, E and N from
his idle sheet). A real riot-shield carry for the walk: shield on the LEFT forearm by its arm strap,
held upright and lifted off the ground, the gun in the RIGHT hand at low ready. Step-1 edits:

Warden, facing right (`warden_walk_e_start.png` → `warden_walk_e_start_v2.png`):
```
Edit only his legs, arms, hands, shield and gun; keep everything else identical (helmet, goggles, face and beard, cape, vest, colours, outline, size,
magenta background). He faces right.
Legs: mid-step of a walk, front (right-hand) boot a short step forward, back boot behind, both on the ground.
Shield: on his LEFT forearm (the far side), held upright in front of him and slightly forward, its top
edge at chin height and its bottom edge at knee height, lifted clear of the ground, so both lower legs and
boots show below it. His left hand is hidden behind the shield on its handle; no hand on the top edge.
Gun: compact rifle in his RIGHT hand (the near side) at low ready, stock against his right shoulder,
index finger straight off the trigger, muzzle angled down at the ground ahead, past the shield's edge.
Shadow: move the soft dark oval shadow so it is centred exactly under his body, its middle halfway
between his two boots and right under the centre of his helmet; same size, softness and colour as now.
```

Warden, toward the camera (`warden_walk_s_start.png` → `warden_walk_s_start_v2.png`):
```
Edit only his legs, arms, hands, shield and gun; keep everything else identical (helmet, goggles, face and beard, cape, vest, colours, outline, size,
magenta background). He faces straight toward the camera.
Legs: mid-step of a walk, his right foot a short step forward, left foot behind, both boots on the ground.
Shield: on his LEFT forearm, held upright in front of his left side (screen right), its top edge at
shoulder height and its bottom edge at knee height, lifted clear of the ground, so both boots show. His
left hand is hidden behind the shield on its handle; no hand on the top edge.
Gun: compact rifle in his RIGHT hand at low ready across his body, stock in his right shoulder, index
finger straight off the trigger, muzzle pointing down, resting against the shield's inner edge.
Exactly two hands; no hand hanging free.
Shadow: move the soft dark oval shadow so it is centred exactly under his body, its middle halfway
between his two boots and right under the centre of his helmet; same size, softness and colour as now.
```

Warden, away from the camera (`warden_walk_n_start.png` → `warden_walk_n_start_v2.png`):
```
Edit only his legs, arms, shield and gun; keep everything else identical (helmet with the orange stripe,
cape, colours, outline, size, magenta background). He faces straight away from the camera.
Legs: mid-step of a walk, his right foot a short step forward, left foot behind, both boots on the ground.
Shield: on his LEFT forearm (screen left), held upright beside and slightly in front of him, we see its
back with the arm straps and handle; top edge at shoulder height, bottom edge at knee height, lifted
clear of the ground. His left forearm goes through the strap; no hand on the top edge.
Gun: in his RIGHT hand in front of him, mostly hidden by his body and cape; at most the muzzle shows low
beside his right hip, pointing down. No hand hanging free. Nothing sticks up above his shoulders.
Shadow: move the soft dark oval shadow so it is centred exactly under his body, its middle halfway
between his two boots and right under the centre of his helmet; same size, softness and colour as now.
```

Warden videos: Frames to Video, the v2 frame as both the first and the last frame, 16:9, 8 s. Save as
`squad_raw/warden_walk_e.mp4`, `warden_walk_s.mp4`, `warden_walk_n.mp4`.

Warden video, facing right (`warden_walk_e_start_v2.png`):
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame
exactly. The heavy shield soldier walks IN PLACE in a steady looping walk cycle, facing right, like a
sprite on a treadmill: he stays in the centre of the frame, never moves across it and never grows
or shrinks.

ONLY THE LEGS AND THE CAPE MOVE. His legs alternate step after step: front heel down, back leg pushing
off, back knee lifting and passing forward, then the other leg. Steady, heavy, deliberate steps of a
man carrying a shield, a small up-and-down bounce on each step. The short white cape sways slightly
behind him.

The upper body is locked: torso, both arms, the shield and the gun are one rigid piece that only rides
the small bounce. The shield stays on his left forearm in front of him exactly as in the start frame,
upright, its bottom edge at knee height, never touching the ground, never tilting, his left fist on its
handle. The compact rifle stays in his right hand exactly as in the start frame, finger straight off
the trigger. The hands never let go, never slide, and the arms never swing. Head and helmet steady,
eyes forward, goggles on the helmet.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip, only the soft dark oval
shadow, centred right under his body and staying in that exact spot the whole clip. Style, colours,
outline thickness and size identical in every frame.

Avoid: arm swinging, a free hand, a hand on the top edge of the shield, the shield swinging, tilting,
changing size or touching the ground, the gun moving, extra hands or fingers, other characters, text,
motion blur, lighting changes.
```

Warden video, toward the camera (`warden_walk_s_start_v2.png`):
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame
exactly. The heavy shield soldier walks IN PLACE in a steady looping walk cycle, facing toward the camera, like a
sprite on a treadmill: he stays in the centre of the frame, never moves across it, never comes closer and never grows
or shrinks.

ONLY THE LEGS AND THE CAPE MOVE. Below the shield his legs alternate step after step: one boot steps
forward toward the camera while the other pushes off behind, knee lifting and passing forward, then the
other leg. Steady, heavy, deliberate steps, a small up-and-down bounce on each step. The short white
cape sways slightly at his sides.

The upper body is locked: torso, both arms, the shield and the gun are one rigid piece that only rides
the small bounce. The shield stays on his left forearm in front of his left side exactly as in the start
frame, upright, its bottom edge above his boots, never touching the ground, never tilting; his left
hand stays hidden behind it. The compact rifle stays in his right hand across his body exactly as in
the start frame, finger straight off the trigger. The hands never let go, never slide, and the arms
never swing. Head and helmet steady, face looking straight at the camera.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip, only the soft dark oval
shadow, centred right under his body and staying in that exact spot the whole clip. Style, colours,
outline thickness and size identical in every frame.

Avoid: arm swinging, a free hand, a hand on the top edge of the shield, the shield swinging, tilting,
changing size, covering his boots or touching the ground, the gun moving, turning to the side, extra
hands or fingers, other characters, text, motion blur, lighting changes.
```

Warden video, away from the camera (`warden_walk_n_start_v2.png`):
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame
exactly. The heavy shield soldier walks IN PLACE in a steady looping walk cycle, facing away from the camera, like a
sprite on a treadmill: he stays in the centre of the frame, never moves across it, never walks away into the distance and never grows
or shrinks.

ONLY THE LEGS AND THE CAPE MOVE. Below the cape his legs alternate step after step: one boot steps
forward away from the camera while the other pushes off, the heel of the back boot lifting toward the
camera, then the other leg. Steady, heavy, deliberate steps, a small up-and-down bounce on each step.
The short white cape on his back sways gently from side to side with each step.

The upper body is locked: torso, both arms, the helmet, the shield and the gun are one rigid piece that
only rides the small bounce. The shield stays on his left forearm beside and in front of him exactly as
in the start frame, its back with the handle facing us, upright and lifted off the ground, never
tilting. The gun muzzle stays low beside his right hip, pointing down. Nothing swings, and no hand or
arm moves. Helmet steady, facing straight ahead, away from the camera.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip, only the soft dark oval
shadow, centred right under his body and staying in that exact spot the whole clip. Style, colours,
outline thickness and size identical in every frame.

Avoid: arm swinging, a hand appearing at his side, the shield swinging, tilting, changing size or
touching the ground, the gun moving or rising, anything rising above his shoulders, turning around or
showing his face, other characters, text, motion blur, lighting changes.
```

Engineer start frames: `python Tools/ArtGen/cut_walk_start_frames.py engineer`. Her idle already carries
the wrench on her left shoulder; the edit gives her free right hand the backpack strap and puts her mid-step.

Engineer, facing right (`engineer_walk_e_start.png` → `engineer_walk_e_start_v2.png`):
```
Edit only her legs, arms and hands; keep everything else identical (helmet, visor, face, ponytail, cape, backpack, folded mechanical arm,
colours, outline, size, magenta background). She faces right.
Legs: mid-step of a walk, front boot a short step forward, back boot behind with the heel lifting.
The wrench stays exactly where it is, resting on her LEFT shoulder with her LEFT hand gripping the handle.
Her RIGHT hand grips the right shoulder strap of her backpack at chest height, elbow tucked in.
Both hands are busy; no hand hangs free at her side. The mechanical arm stays folded, claw closed.
Shadow: keep the soft dark oval shadow centred exactly under her body, its middle halfway between her
two boots and right under the centre of her helmet; same size, softness and colour.
```

Engineer, toward the camera (`engineer_walk_s_start.png` → `engineer_walk_s_start_v2.png`). Her idle front
view is turned three-quarters to the side; this edit squares her up to the camera like the Hunter and Warden:
```
Redraw her turned to face STRAIGHT toward the camera, square and symmetric like a front view: shoulders
level and square to the camera, chest and plate carrier facing us head-on, face centred and looking straight
at the camera, both boots pointing toward the camera. The backpack shows equally on both sides behind her
shoulders, the folded mechanical arm rising straight up behind her head. Keep her design identical (helmet,
visor, face, ponytail, cape, backpack, folded mechanical arm, colours, outline, size, magenta background).
Legs: mid-step of a walk toward the camera, her right foot a short step forward, left foot behind, both
boots on the ground.
The wrench rests on her LEFT shoulder (screen right), her LEFT hand gripping the handle, the wrench head
just behind her shoulder.
Her RIGHT hand (screen left) grips the right shoulder strap of her backpack at chest height, elbow tucked in.
Both hands are busy; no hand hangs free at her side. The mechanical arm stays folded, claw closed.
Not turned to the side, not three-quarter view.
Shadow: keep the soft dark oval shadow centred exactly under her body, its middle halfway between her
two boots and right under the centre of her helmet; same size, softness and colour.
```

Engineer, away from the camera (`engineer_walk_n_start.png` → `engineer_walk_n_start_v2.png`):
```
Edit only her legs, arms and hands; keep everything else identical (helmet with the orange stripe,
ponytail, cape, backpack with its tool pockets, folded mechanical arm, colours, outline, size, magenta
background). She faces straight away from the camera.
Legs: mid-step of a walk, her right foot a short step forward, left foot behind, both boots on the ground.
The wrench stays exactly where it is, resting on her LEFT shoulder with her LEFT hand gripping the handle.
Her RIGHT hand grips the right shoulder strap in front of her chest, hidden by her body; only the right
elbow shows, tucked against her side. No hand hangs free. The mechanical arm stays folded, claw closed.
Shadow: keep the soft dark oval shadow centred exactly under her body, its middle halfway between her
two boots and right under the centre of her helmet; same size, softness and colour.
```

Engineer videos: Frames to Video, the v2 frame as both the first and the last frame, 16:9, 8 s. Save as
`squad_raw/engineer_walk_e.mp4`, `engineer_walk_s.mp4`, `engineer_walk_n.mp4`.

Engineer video, facing right (`engineer_walk_e_start_v2.png`):
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame
exactly. The engineer walks IN PLACE in a steady looping walk cycle, facing right, like a sprite on a
treadmill: she stays in the centre of the frame, never moves across it and never grows or shrinks.

ONLY THE LEGS, THE CAPE AND THE PONYTAIL MOVE. Her legs alternate step after step: front heel down, back
leg pushing off, back knee lifting and passing forward, then the other leg. Brisk, light, purposeful
steps, a small up-and-down bounce on each step. The short white cape sways slightly behind her and the
ponytail bobs a little with each step.

The upper body is locked: torso, both arms, both hands, the wrench and the backpack are one rigid piece
that only rides the small bounce. The wrench stays resting on her LEFT shoulder with her LEFT hand gripping
the handle, exactly as in the start frame. Her RIGHT hand stays gripping the backpack shoulder strap at
her chest, exactly as in the start frame. The hands never let go, never slide, and the arms never swing.
The mechanical arm stays folded above the backpack, claw closed, rigid; it never unfolds or waves.
Head and helmet steady, eyes forward.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip, only the soft dark oval
shadow, centred right under her body and staying in that exact spot the whole clip. Style, colours,
outline thickness and size identical in every frame.

Avoid: arm swinging, a free hand, the right hand letting go of the strap, the wrench moving, sliding or
changing shoulder, the mechanical arm unfolding, moving or waving, extra hands or fingers, other
characters, text, motion blur, lighting changes.
```

Engineer video, toward the camera (`engineer_walk_s_start_v2.png`):
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame
exactly. The engineer walks IN PLACE in a steady looping walk cycle, facing toward the camera, like a sprite on a
treadmill: she stays in the centre of the frame, never moves across it, never comes closer and never grows or shrinks.

ONLY THE LEGS, THE CAPE AND THE PONYTAIL MOVE. Her legs alternate step after step: one boot steps
forward toward the camera while the other pushes off behind, knee lifting and passing forward, then the
other leg. Brisk, light, purposeful steps, a small up-and-down bounce on each step. The short white cape
sways slightly at her sides.

The upper body is locked: torso, both arms, both hands, the wrench and the backpack are one rigid piece
that only rides the small bounce. The wrench stays resting on her LEFT shoulder with her LEFT hand gripping
the handle, exactly as in the start frame. Her RIGHT hand stays gripping the backpack shoulder strap at
her chest, exactly as in the start frame. The hands never let go, never slide, and the arms never swing.
The mechanical arm stays folded above the backpack, claw closed, rigid; it never unfolds or waves.
Head and helmet steady, face looking straight at the camera, square to the camera the whole clip.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip, only the soft dark oval
shadow, centred right under her body and staying in that exact spot the whole clip. Style, colours,
outline thickness and size identical in every frame.

Avoid: arm swinging, a free hand, the right hand letting go of the strap, the wrench moving, sliding or
changing shoulder, the mechanical arm unfolding, moving or waving, extra hands or fingers, other
characters, text, motion blur, lighting changes, turning to the side.
```

Engineer video, away from the camera (`engineer_walk_n_start_v2.png`):
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame
exactly. The engineer walks IN PLACE in a steady looping walk cycle, facing away from the camera, like a sprite on a
treadmill: she stays in the centre of the frame, never moves across it, never walks away into the distance and never grows or shrinks.

ONLY THE LEGS, THE CAPE AND THE PONYTAIL MOVE. Below the backpack and cape her legs alternate step after
step: one boot steps forward away from the camera while the other pushes off, the heel of the back boot
lifting toward the camera, then the other leg. Brisk, light, purposeful steps, a small up-and-down bounce
on each step. The cape sways gently from side to side and the ponytail swings a little.

The upper body is locked: torso, both arms, both hands, the wrench and the backpack are one rigid piece
that only rides the small bounce. The wrench stays resting on her LEFT shoulder with her LEFT hand gripping
the handle, exactly as in the start frame. Her RIGHT hand stays in front of her on the strap, hidden, the right elbow
tucked at her side. The hands never let go, never slide, and the arms never swing.
The mechanical arm stays folded above the backpack, claw closed, rigid; it never unfolds or waves.
Helmet steady, facing straight ahead, away from the camera.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip, only the soft dark oval
shadow, centred right under her body and staying in that exact spot the whole clip. Style, colours,
outline thickness and size identical in every frame.

Avoid: arm swinging, a free hand, the right hand letting go of the strap, the wrench moving, sliding or
changing shoulder, the mechanical arm unfolding, moving or waving, extra hands or fingers, other
characters, text, motion blur, lighting changes, turning around or showing her face.
```

### Death (one image per soldier, side view only)

One row of **4 frames in the side view, facing right**. Unity plays it for every facing: flipped for W,
and S and N pick a side. After the last frame the body lies still for a moment, then fades out. Without
the sheet, the code fallback still tips the idle still over.

In Flow, attach `squads_concept_final.png`, `style_anchor_towers.png` **and** the soldier's own
`squad_raw/<soldier>_idle.png`, so the gear matches. Do **not** paste the shared block: the prompt below
replaces it (the shared block asks for a front/side/back turnaround). Generate a fresh image and save it
as `squad_raw/<soldier>_death.png`.

```
2D game sprite sheet for a top-down tower defense game: a short DEATH animation of ONE soldier, drawn
FOUR times in a single row, evenly spaced, same size, all in SIDE VIEW FACING RIGHT. Left to right:
1) HIT: struck in the chest, still on his feet but already leaning BACK about 15 degrees, head thrown
   back, mouth open, one foot lifting off the ground, arms flung out, the weapon loosening in the hands.
2) STAGGER: LOWER than frame 1 and tilted FURTHER back, about 35 degrees: knees buckling, hips dropping,
   the weapon slipping out of the hands, the cloak lifting. Never upright, never standing straight.
3) FALLING: in the air, body about 70 degrees back, almost horizontal, legs folding up, the weapon falling
   away behind him, the cloak flaring up.
4) DOWN: lying flat on his back on the ground, head to the LEFT, boots to the right, eyes closed, arms
   loose, the weapon on the ground beside him, the cloak spread flat under him.
Each frame tilts further back than the one before: about 15, 35, 70, then 90 degrees (flat).
He always falls BACKWARD, to the LEFT, away from the way he faces. The feet stay on the same spot in
frames 1 to 3; in frame 4 the body lies across that spot. Frames 1 to 3 use the same baseline as frame 4.
The SAME soldier with the SAME gear in all four frames: same face, same skin tone, same helmet with the
visor, same cloak, same weapon and kit; nothing appears, disappears or changes design between frames.

Copy the soldier design EXACTLY from the attached concept and idle images: chunky proportions about
3 heads tall, steel-blue-grey fatigues, gunmetal plate carrier, orange stripe on the helmet, cool white
sun cloak #eef2f5 with blue-grey shadows, small yellow-amber visor #ffc94a flipped up on the helmet.
<SOLDIER LINE>

Match the attached tower art style: flat cel shading, 3 tones per colour, one soft highlight max, thick
dark-violet outline #2c2240, broad flat colour areas, few small details, one light from the top-left.
Camera looks down from above at about 40 degrees, the same angle as the attached towers. Each figure has
a small soft dark contact shadow on the ground under it.

Background: one flat solid pure magenta #FF00FF, no gradient, no floor, no texture, nothing else in the
image. No text, no labels, no watermark. No blood, no gore, no wounds: a cartoon knock-down.
```
`<SOLDIER LINE>` per soldier:
- Warden: `Older man with DARK BROWN skin (exactly as in the attached idle image, not light skin), short trimmed grey beard, long cloak to the knees. His modern dark-grey short rifle with a black stock (no wood). His big tall rectangular shield with the yellow-black hazard border is as tall as his chest: in frames 1 and 2 it is still in his left hand, tipping away; in frame 3 it falls; in frame 4 it lies flat on the ground beside him with the rifle.`
- Hunter: `Young man, light skin, short shoulder cape, acid-green #a6ff4d solvent canister on the hip with a hose into the long rifle. The rifle with the injector spike falls beside him; the hose stays attached.`
- Engineer: `Woman in her thirties, tan skin, short ponytail, short shoulder cape. Her BIG BACKPACK with the folded mechanical arm on top is strapped on her back in ALL FOUR frames and never comes off; teal #2fa39a tool accents. She falls onto her backpack, so in frame 4 she lies slightly propped up on it, the mechanical arm folded beside her head; the oversized wrench drops beside her.`

Check frame 4 first: the body must lie flat with the head on the left. If a frame turns him to face the
camera or away, generate again.

### Attack (3 frames per direction)

The fire still becomes a short shot: **3 frames**, played once per shot at 12 fps (0.25 s; the fastest
squad shoots every 0.6 s). Unity still adds the muzzle flash on frame 1; the drawn kick replaces the
code recoil. Without the frames the fire still and the code recoil stay.

| Soldier | Images in `squad_raw/` |
|---|---|
| Warden | `warden_fire_s.png`, `warden_fire_e.png`, `warden_fire_n.png` |
| Hunter | `hunter_fire_s.png`, `hunter_fire_e.png`, `hunter_fire_n.png` |
| Engineer | `engineer_fire_s.png`, `engineer_fire_e.png`, `engineer_fire_n.png` |

One direction per image. Make the **E** one first and check it. In Flow, attach `squads_concept_final.png`,
`style_anchor_towers.png` **and** the soldier's `squad_raw/<soldier>_fire.png`, so the pose and gear match
the still. Do **not** paste the shared block; paste this instead:

```
2D game sprite sheet for a top-down tower defense game: ONE soldier FIRING ONE SHOT, drawn THREE times in
a single row, evenly spaced, identical size, feet on the same baseline and in the same spot, all
<DIRECTION>. Left to right:
1) SHOT: the moment of the shot: the weapon kicked UP about 15 degrees and BACK toward the shoulder,
   head and shoulders pushed back a little, the cloak flicking back.
2) RECOVER: halfway back: the weapon about 7 degrees up, the body settling forward again.
3) AIM: steady aim, exactly the pose of the attached fire image for this direction.
Only the arms, weapon, head and cloak move between frames; the legs and feet stay planted and
identical. No muzzle flash, no smoke, no shell casings, no bullets: the game adds those.

Copy the soldier design and the firing pose EXACTLY from the attached fire image (the figure in the same
direction): chunky proportions about 3 heads tall, steel-blue-grey fatigues, gunmetal plate carrier,
orange stripe on the helmet, cool white sun cloak #eef2f5 with blue-grey shadows, small yellow-amber
visor #ffc94a flipped up on the helmet.
<SOLDIER LINE>

Match the attached tower art style: flat cel shading, 3 tones per colour, one soft highlight max, thick
dark-violet outline #2c2240, broad flat colour areas, few small details, one light from the top-left.
Camera looks down from above at about 40 degrees, the same angle as the attached towers. Each figure has
a small soft dark contact shadow under the feet.

Background: one flat solid pure magenta #FF00FF, no gradient, no floor, no texture, nothing else in the
image. No text, no labels, no watermark.
```
`<DIRECTION>` for the side view (`<soldier>_fire_e.png`): `facing right (side profile), aiming to the right`.
Front and back views have their own full prompts below.

`<SOLDIER LINE>` per soldier:
- Warden: `Older man, dark skin, short grey beard, long cloak to the knees. The big shield with the yellow-black hazard border stays planted on the ground and does NOT move; only the short rifle resting on its top edge kicks up.`
- Hunter: `Young man, light skin, short shoulder cape, the long rifle with the injector spike held to the shoulder; the acid-green #a6ff4d canister on the hip and its hose into the rifle stay attached. A heavy kick: the rifle butt shoves his shoulder back.`
- Engineer: `Woman in her thirties, tan skin, short ponytail, short shoulder cape, big backpack with the folded mechanical arm, teal #2fa39a tool accents. A small pistol in a two-handed grip: a light snap of both wrists upward, the ponytail flicks. The wrench stays clipped to the backpack, the mechanical arm stays folded.`

### Attack – front and back views (full prompts)

The template above is for the side view. Front and back need their own prompts, because the kick reads
differently when the gun points at the camera or away from it. Attach the same 3 images as for the side view.

**Warden – front view** → `squad_raw/warden_fire_s.png`
```
2D game sprite sheet for a top-down tower defense game: ONE soldier FIRING ONE SHOT, drawn THREE times in
a single row, evenly spaced, identical size, feet on the same baseline and in the same spot.
All three in FRONT VIEW: the WARDEN faces the camera and shoots TOWARD the camera. He crouches slightly
behind his big shield, which stands planted on the ground in front of him and hides most of his body; his
short rifle rests across the top edge of the shield, the muzzle pointing straight at the camera
(foreshortened, we look down the barrel). Left to right:
1) SHOT: the muzzle jerks UP (toward the top of the image) so we see the underside of the barrel, the
   rifle slides back toward his shoulder, his head and shoulders behind the shield rock back away from
   the camera, his beard and the top of his helmet tip back.
2) RECOVER: halfway back: the muzzle a little up, the head and shoulders settling forward again.
3) AIM: steady aim over the shield, exactly the front-view pose of the attached fire image.
The SHIELD does NOT move at all in any frame: same position, same angle, same size. The legs and feet
stay planted and identical. No muzzle flash, no smoke, no shell casings, no bullets: the game adds those.

Copy the soldier design and the firing pose EXACTLY from the attached fire image: use the figure that
faces the camera (the LEFT figure). Chunky proportions about 3 heads tall, steel-blue-grey fatigues, gunmetal plate
carrier, orange stripe on the helmet, cool white sun cloak #eef2f5 with blue-grey shadows, small
yellow-amber visor #ffc94a flipped up on the helmet.
Older man, dark skin, short grey beard, long cloak to the knees, big rectangular shield with a yellow-black hazard border, short rifle.

Match the attached tower art style: flat cel shading, 3 tones per colour, one soft highlight max, thick
dark-violet outline #2c2240, broad flat colour areas, few small details, one light from the top-left.
Camera looks down from above at about 40 degrees, the same angle as the attached towers. Each figure has
a small soft dark contact shadow under the feet.

Background: one flat solid pure magenta #FF00FF, no gradient, no floor, no texture, nothing else in the
image. No text, no labels, no watermark.
```

**Warden – back view** → `squad_raw/warden_fire_n.png`
```
2D game sprite sheet for a top-down tower defense game: ONE soldier FIRING ONE SHOT, drawn THREE times in
a single row, evenly spaced, identical size, feet on the same baseline and in the same spot.
All three in BACK VIEW: the WARDEN faces away from the camera and shoots AWAY from it. We see his back,
the long cloak, the back of the helmet and both elbows. He crouches slightly behind his big shield, which
stands planted on the ground on the far side of him; his short rifle rests across the top edge of the
shield, pointing away. Left to right:
1) SHOT: the rifle kicks: its front end jumps UP above the top edge of the shield, the butt drives back
   into his shoulder, his shoulders and both elbows rock back toward the camera, his head tips back,
   the cloak flicks.
2) RECOVER: halfway back: the rifle a little above the shield edge, the shoulders settling forward.
3) AIM: steady aim over the shield, exactly the back-view pose of the attached fire image.
The SHIELD does NOT move at all in any frame: same position, same angle, same size. The legs and feet
stay planted and identical. Never show his face. No muzzle flash, no smoke, no shell casings, no
bullets: the game adds those.

Copy the soldier design and the firing pose EXACTLY from the attached fire image: use the figure that
faces away from the camera (the RIGHT figure). Chunky proportions about 3 heads tall, steel-blue-grey fatigues, gunmetal plate
carrier, orange stripe on the helmet, cool white sun cloak #eef2f5 with blue-grey shadows, small
yellow-amber visor #ffc94a flipped up on the helmet.
Older man, dark skin, short grey beard, long cloak to the knees, big rectangular shield with a yellow-black hazard border, short rifle.

Match the attached tower art style: flat cel shading, 3 tones per colour, one soft highlight max, thick
dark-violet outline #2c2240, broad flat colour areas, few small details, one light from the top-left.
Camera looks down from above at about 40 degrees, the same angle as the attached towers. Each figure has
a small soft dark contact shadow under the feet.

Background: one flat solid pure magenta #FF00FF, no gradient, no floor, no texture, nothing else in the
image. No text, no labels, no watermark.
```

**Hunter – front view** → `squad_raw/hunter_fire_s.png`
```
2D game sprite sheet for a top-down tower defense game: ONE soldier FIRING ONE SHOT, drawn THREE times in
a single row, evenly spaced, identical size, feet on the same baseline and in the same spot.
All three in FRONT VIEW: the HUNTER faces the camera and shoots TOWARD the camera. He aims down the
sights, the long rifle raised to his right shoulder with his cheek on the stock, the muzzle and the
injector spike under it pointing straight at the camera (foreshortened, we look down the barrel), legs
braced, leaning in. Left to right:
1) SHOT: a heavy kick: the muzzle jerks UP (toward the top of the image) so we see the underside of the
   barrel and the spike, the rifle butt shoves his right shoulder back, his head and upper body rock
   back away from the camera, the short cape flicks out to the sides.
2) RECOVER: halfway back: the muzzle a little up, the upper body leaning in again.
3) AIM: steady aim, exactly the front-view pose of the attached fire image.
The acid-green canister on his hip and the hose into the rifle stay attached in every frame. The legs
and feet stay planted and identical. No muzzle flash, no smoke, no shell casings, no bullets: the game
adds those.

Copy the soldier design and the firing pose EXACTLY from the attached fire image: use the figure that
faces the camera (the LEFT figure). Chunky proportions about 3 heads tall, steel-blue-grey fatigues, gunmetal plate
carrier, orange stripe on the helmet, cool white sun cloak #eef2f5 with blue-grey shadows, small
yellow-amber visor #ffc94a flipped up on the helmet.
Young man, light skin, short shoulder cape, long rifle with an injector spike under the barrel, small acid-green #a6ff4d solvent canister on the hip with a hose into the rifle.

Match the attached tower art style: flat cel shading, 3 tones per colour, one soft highlight max, thick
dark-violet outline #2c2240, broad flat colour areas, few small details, one light from the top-left.
Camera looks down from above at about 40 degrees, the same angle as the attached towers. Each figure has
a small soft dark contact shadow under the feet.

Background: one flat solid pure magenta #FF00FF, no gradient, no floor, no texture, nothing else in the
image. No text, no labels, no watermark.
```

**Hunter – back view** → `squad_raw/hunter_fire_n.png`
```
2D game sprite sheet for a top-down tower defense game: ONE soldier FIRING ONE SHOT, drawn THREE times in
a single row, evenly spaced, identical size, feet on the same baseline and in the same spot.
All three in BACK VIEW: the HUNTER faces away from the camera and shoots AWAY from it. We see his back,
the short cape, the back of the helmet, his right elbow raised out to the side and the long rifle at his
right shoulder, its barrel pointing away past the right side of his head. Legs braced, leaning in. Left
to right:
1) SHOT: a heavy kick: the barrel jumps UP above his helmet, the rifle butt shoves his right shoulder
   back toward the camera, both elbows rock back, his head tips back, the cape flicks.
2) RECOVER: halfway back: the barrel a little up, the upper body leaning in again.
3) AIM: steady aim, exactly the back-view pose of the attached fire image.
The acid-green canister on his hip and the hose into the rifle stay attached and visible in every frame.
The legs and feet stay planted and identical. Never show his face. No muzzle flash, no smoke, no shell
casings, no bullets: the game adds those.

Copy the soldier design and the firing pose EXACTLY from the attached fire image: use the figure that
faces away from the camera (the RIGHT figure). Chunky proportions about 3 heads tall, steel-blue-grey fatigues, gunmetal plate
carrier, orange stripe on the helmet, cool white sun cloak #eef2f5 with blue-grey shadows, small
yellow-amber visor #ffc94a flipped up on the helmet.
Young man, light skin, short shoulder cape, long rifle with an injector spike under the barrel, small acid-green #a6ff4d solvent canister on the hip with a hose into the rifle.

Match the attached tower art style: flat cel shading, 3 tones per colour, one soft highlight max, thick
dark-violet outline #2c2240, broad flat colour areas, few small details, one light from the top-left.
Camera looks down from above at about 40 degrees, the same angle as the attached towers. Each figure has
a small soft dark contact shadow under the feet.

Background: one flat solid pure magenta #FF00FF, no gradient, no floor, no texture, nothing else in the
image. No text, no labels, no watermark.
```

**Engineer – front view** → `squad_raw/engineer_fire_s.png`
```
2D game sprite sheet for a top-down tower defense game: ONE soldier FIRING ONE SHOT, drawn THREE times in
a single row, evenly spaced, identical size, feet on the same baseline and in the same spot.
All three in FRONT VIEW: the ENGINEER faces the camera and shoots TOWARD the camera. She holds her small
pistol in a two-handed grip, both arms extended toward the camera at shoulder height, the pistol at eye
level pointing straight at the camera (foreshortened), feet apart, knees slightly bent, leaning in. Left
to right:
1) SHOT: a light snap: both wrists flick UP so the pistol tips up (toward the top of the image) and we see
   its underside, the elbows bend a little, her head tips back slightly, the ponytail flicks out to the
   side.
2) RECOVER: halfway back: the pistol a little up, the arms straightening again.
3) AIM: steady aim, exactly the front-view pose of the attached fire image.
The backpack, the folded mechanical arm and the wrench clipped to the backpack do NOT move. The legs and
feet stay planted and identical. No muzzle flash, no smoke, no shell casings, no bullets: the game adds
those.

Copy the soldier design and the firing pose EXACTLY from the attached fire image: use the figure that
faces the camera (the LEFT figure). Chunky proportions about 3 heads tall, steel-blue-grey fatigues, gunmetal plate
carrier, orange stripe on the helmet, cool white sun cloak #eef2f5 with blue-grey shadows, small
yellow-amber visor #ffc94a flipped up on the helmet.
Woman in her thirties, tan skin, short ponytail, short shoulder cape, big backpack with a folded mechanical arm, oversized wrench clipped to the side of the backpack, teal #2fa39a tool accents, small pistol.

Match the attached tower art style: flat cel shading, 3 tones per colour, one soft highlight max, thick
dark-violet outline #2c2240, broad flat colour areas, few small details, one light from the top-left.
Camera looks down from above at about 40 degrees, the same angle as the attached towers. Each figure has
a small soft dark contact shadow under the feet.

Background: one flat solid pure magenta #FF00FF, no gradient, no floor, no texture, nothing else in the
image. No text, no labels, no watermark.
```

**Engineer – back view** → `squad_raw/engineer_fire_n.png`
```
2D game sprite sheet for a top-down tower defense game: ONE soldier FIRING ONE SHOT, drawn THREE times in
a single row, evenly spaced, identical size, feet on the same baseline and in the same spot.
All three in BACK VIEW: the ENGINEER faces away from the camera and shoots AWAY from it. We see her big
backpack with the folded mechanical arm, the short cape, the ponytail and the back of the helmet; both
elbows stick out at her sides because her arms are extended forward in a two-handed pistol grip, the
pistol mostly hidden in front of her. Feet apart, knees slightly bent. Left to right:
1) SHOT: a light snap: the pistol pops UP into view just above her helmet line, both elbows bend and
   rock back toward the camera, her head tips back slightly, the ponytail flicks.
2) RECOVER: halfway back: the tip of the pistol barely visible, the arms straightening again.
3) AIM: steady aim, exactly the back-view pose of the attached fire image.
The backpack, the folded mechanical arm and the wrench clipped to the backpack do NOT move. The legs and
feet stay planted and identical. Never show her face. No muzzle flash, no smoke, no shell casings, no
bullets: the game adds those.

Copy the soldier design and the firing pose EXACTLY from the attached fire image: use the figure that
faces away from the camera (the RIGHT figure). Chunky proportions about 3 heads tall, steel-blue-grey fatigues, gunmetal plate
carrier, orange stripe on the helmet, cool white sun cloak #eef2f5 with blue-grey shadows, small
yellow-amber visor #ffc94a flipped up on the helmet.
Woman in her thirties, tan skin, short ponytail, short shoulder cape, big backpack with a folded mechanical arm, oversized wrench clipped to the side of the backpack, teal #2fa39a tool accents, small pistol.

Match the attached tower art style: flat cel shading, 3 tones per colour, one soft highlight max, thick
dark-violet outline #2c2240, broad flat colour areas, few small details, one light from the top-left.
Camera looks down from above at about 40 degrees, the same angle as the attached towers. Each figure has
a small soft dark contact shadow under the feet.

Background: one flat solid pure magenta #FF00FF, no gradient, no floor, no texture, nothing else in the
image. No text, no labels, no watermark.
```

### Death and attack from a video (image-to-video)

Video keeps the soldier the same from frame to frame, so it is the recommended way to make death and
attack. Start frames are in `Tools/ArtGen/source/squad_video/`.

- **Death:** Frames to Video with `<soldier>_walk_e_start.png` (the side-view idle) as the **first frame
  only**, no last frame. 16:9, 8 s, sound off. Save as `squad_raw/<soldier>_death.mp4`.
- **Attack:** Frames to Video with `<soldier>_fire_<s|e|n>_start.png` as the first **and** last frame.
  16:9, 8 s, sound off. Save as `squad_raw/<soldier>_fire_<s|e|n>.mp4`. Several shots are fired; one
  clean shot is picked from the clip (3 frames: kick, recover, aim).
  Start frames are cut by `python Tools/ArtGen/cut_walk_start_frames.py <soldier> fire`.

**Warden – death** → start `warden_walk_e_start.png` (first frame only) → save `warden_death.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The WARDEN, an older man with dark brown skin and a short grey beard, standing in side view facing right,
is struck in the chest and dies in a cartoon knock-down. In one continuous motion: his upper body
jerks backward, head thrown back; his knees buckle; he topples BACKWARD to the LEFT, away from the way
he faces, and lands flat on his back with his head to the left and his boots to the right. His big
shield with the yellow-black hazard border slips from his left hand, tips over and falls flat on the
ground beside him; the short rifle drops beside it. The long cloak flares up as he falls and settles
flat under him. Then he lies completely STILL, eyes closed, for the rest of the clip.
His feet start on the spot where he stands; when he lies down his body lies across that spot. He never
slides across the frame. The soft dark oval shadow stays under him and stretches as he lies down.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: blood, gore, wounds, the warden getting up again, turning to face the camera, the gear changing
design or vanishing, extra limbs or hands, other characters, text, motion blur, lighting changes.
```

**Hunter – death** → start `hunter_walk_e_start.png` (first frame only) → save `hunter_death.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The HUNTER, a young man with light skin, standing in side view facing right, is struck in the chest and
dies in a cartoon knock-down. In one continuous motion: his upper body jerks backward, head thrown
back; his knees buckle; he topples BACKWARD to the LEFT, away from the way he faces, and lands flat on
his back with his head to the left and his boots to the right. The long rifle with the injector spike
slips from his hands and falls beside him, the green hose from the acid-green canister on his hip
still attached to it. The short cape flares up as he falls and settles under him. Then he lies
completely STILL, eyes closed, for the rest of the clip.
His feet start on the spot where he stands; when he lies down his body lies across that spot. He never
slides across the frame. The soft dark oval shadow stays under him and stretches as he lies down.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: blood, gore, wounds, the hunter getting up again, turning to face the camera, the gear changing
design or vanishing, extra limbs or hands, other characters, text, motion blur, lighting changes.
```

**Engineer – death** → start `engineer_walk_e_start.png` (first frame only) → save `engineer_death.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The ENGINEER, a woman in her thirties with tan skin and a short ponytail, standing in side view facing
right, is struck in the chest and dies in a cartoon knock-down. In one continuous motion: her upper
body jerks backward, head thrown back; her knees buckle; she topples BACKWARD to the LEFT, away from
the way she faces, and lands on her back on top of her big backpack, so she lies slightly propped up
on it, head to the left, boots to the right. The backpack and the folded mechanical arm stay strapped
on her back the whole time and never come off; the arm stays folded. The oversized wrench slips from
her hand and drops beside her. The short cape flares up as she falls. Then she lies completely STILL,
eyes closed, for the rest of the clip.
Her feet start on the spot where she stands; when she lies down her body lies across that spot. She
never slides across the frame. The soft dark oval shadow stays under her and stretches as she lies
down.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: blood, gore, wounds, the engineer getting up again, turning to face the camera, the gear changing
design or vanishing, extra limbs or hands, other characters, text, motion blur, lighting changes.
```

**Warden – attack, side** → start and end `warden_fire_e_start.png` → save `warden_fire_e.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The WARDEN, side view facing right, crouched behind his big shield planted on the ground, his short
rifle resting on the top edge of the shield aimed to the right, exactly as in the start frame. He fires
a steady series of single shots, about one shot per second: on each shot the rifle kicks UP and BACK
toward his shoulder and his head and shoulders jolt back a little, then he settles back into the exact
aim of the start frame before the next shot. The cloak flicks back slightly on each shot.
The SHIELD never moves. His legs and feet stay planted and never move.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: muzzle flash, smoke, sparks, bullets, shell casings, the feet moving, walking, turning, the
weapon changing hands or shape, extra hands or fingers, other characters, text, motion blur, lighting
changes.
```

**Warden – attack, front** → start and end `warden_fire_s_start.png` → save `warden_fire_s.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The WARDEN, front view, facing the camera, crouched behind his big shield planted on the ground in front
of him, his short rifle resting on the top edge of the shield and aimed straight at the camera, exactly
as in the start frame. He fires a steady series of single shots, about one shot per second: on each
shot the muzzle jerks UP and the rifle slides back toward his shoulder, his head and shoulders rock back
away from the camera, then he settles back into the exact aim of the start frame before the next shot.
The SHIELD never moves. His legs and feet stay planted and never move.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: muzzle flash, smoke, sparks, bullets, shell casings, the feet moving, walking, turning, the
weapon changing hands or shape, extra hands or fingers, other characters, text, motion blur, lighting
changes.
```

**Warden – attack, back** → start and end `warden_fire_n_start.png` → save `warden_fire_n.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The WARDEN, back view, facing away from the camera, crouched behind his big shield planted on the ground
on the far side of him, his short rifle resting on the top edge of the shield aimed away, exactly as in
the start frame. We only see his back, the long cloak and the back of his helmet. He fires a steady
series of single shots, about one shot per second: on each shot the front of the rifle jumps UP above
the shield edge, his shoulders and elbows rock back toward the camera and his head tips back, then he
settles back into the exact aim of the start frame before the next shot.
The SHIELD never moves. His legs and feet stay planted and never move. He never turns around.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: muzzle flash, smoke, sparks, bullets, shell casings, the feet moving, walking, turning, the
weapon changing hands or shape, extra hands or fingers, other characters, text, motion blur, lighting
changes.
```

**Hunter – attack, side** → start and end `hunter_fire_e_start.png` → save `hunter_fire_e.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The HUNTER, side view facing right, aiming down the sights, the long rifle with the injector spike
raised to his shoulder and aimed to the right, legs braced, leaning in, exactly as in the start frame.
He fires a steady series of heavy single shots, about one shot per second: on each shot the rifle kicks
UP and the butt shoves his shoulder BACK, his head and upper body rock back, then he leans in again
into the exact aim of the start frame before the next shot. The short cape flicks on each shot.
The acid-green canister on his hip and its hose into the rifle stay attached. His legs and feet stay
planted and never move.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: muzzle flash, smoke, sparks, bullets, shell casings, the feet moving, walking, turning, the
weapon changing hands or shape, extra hands or fingers, other characters, text, motion blur, lighting
changes.
```

**Hunter – attack, front** → start and end `hunter_fire_s_start.png` → save `hunter_fire_s.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The HUNTER, front view, facing the camera, aiming down the sights, the long rifle at his shoulder with
the muzzle and injector spike pointing at the camera, legs braced, exactly as in the start frame. He
fires a steady series of heavy single shots, about one shot per second: on each shot the muzzle jerks
UP, the rifle butt shoves his shoulder back and his head and upper body rock back away from the camera,
then he leans in again into the exact aim of the start frame before the next shot. The short cape
flicks out on each shot.
The acid-green canister on his hip and its hose into the rifle stay attached. His legs and feet stay
planted and never move.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: muzzle flash, smoke, sparks, bullets, shell casings, the feet moving, walking, turning, the
weapon changing hands or shape, extra hands or fingers, other characters, text, motion blur, lighting
changes.
```

**Hunter – attack, back** → start and end `hunter_fire_n_start.png` → save `hunter_fire_n.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The HUNTER, back view, facing away from the camera, the long rifle at his shoulder aimed away past the
side of his head, legs braced, exactly as in the start frame. We only see his back, the short cape and
the back of his helmet. He fires a steady series of heavy single shots, about one shot per second: on
each shot the barrel jumps UP, the butt shoves his shoulder back toward the camera, his elbows rock back
and his head tips back, then he leans in again into the exact aim of the start frame before the next
shot. The cape flicks on each shot.
His legs and feet stay planted and never move. He never turns around.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: muzzle flash, smoke, sparks, bullets, shell casings, the feet moving, walking, turning, the
weapon changing hands or shape, extra hands or fingers, other characters, text, motion blur, lighting
changes.
```

**Engineer – attack, side** → start and end `engineer_fire_e_start.png` → save `engineer_fire_e.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The ENGINEER, side view facing right, firing her small pistol in a two-handed grip, arms extended at
shoulder height, feet apart, knees slightly bent, exactly as in the start frame. She fires a steady
series of light single shots, about one shot per second: on each shot both wrists snap UP so the pistol
tips up, her elbows bend a little and her head tips back slightly, then she settles back into the exact
aim of the start frame before the next shot. The ponytail and the short cape flick on each shot.
The backpack, the folded mechanical arm and the wrench stay exactly where they are. Her legs and feet
stay planted and never move.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: muzzle flash, smoke, sparks, bullets, shell casings, the feet moving, walking, turning, the
weapon changing hands or shape, extra hands or fingers, other characters, text, motion blur, lighting
changes.
```

**Engineer – attack, front** → start and end `engineer_fire_s_start.png` → save `engineer_fire_s.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The ENGINEER, front view, facing the camera, firing her small pistol in a two-handed grip, arms extended
toward the camera at shoulder height, feet apart, exactly as in the start frame. She fires a steady
series of light single shots, about one shot per second: on each shot both wrists snap UP so the pistol
tips up, her elbows bend a little and her head tips back slightly, then she settles back into the exact
aim of the start frame before the next shot. The ponytail flicks on each shot.
The backpack, the folded mechanical arm and the wrench stay exactly where they are. Her legs and feet
stay planted and never move.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: muzzle flash, smoke, sparks, bullets, shell casings, the feet moving, walking, turning, the
weapon changing hands or shape, extra hands or fingers, other characters, text, motion blur, lighting
changes.
```

**Engineer – attack, back** → start and end `engineer_fire_n_start.png` → save `engineer_fire_n.mp4`
```
A 2D cartoon game sprite animation, flat cel-shaded with thick dark outlines, matching the start frame exactly.

The ENGINEER, back view, facing away from the camera, arms extended forward in a two-handed pistol grip,
both elbows out at her sides, feet apart, exactly as in the start frame. We only see her big backpack
with the folded mechanical arm, the short cape, the ponytail and the back of her helmet. She fires a
steady series of light single shots, about one shot per second: on each shot the pistol pops UP just
into view, both elbows bend and rock back toward the camera and her head tips back slightly, then she
settles back into the exact aim of the start frame before the next shot. The ponytail flicks.
The backpack and the folded mechanical arm stay exactly where they are. Her legs and feet stay planted
and never move. She never turns around.

Camera completely locked: no zoom, no pan, no rotation, no shake. Same viewing angle from above as the
start frame. Background: one flat solid pure magenta #FF00FF the whole clip. Style, colours, outline
thickness, face, skin tone, gear and size identical to the start frame in every frame.

Avoid: muzzle flash, smoke, sparks, bullets, shell casings, the feet moving, walking, turning, the
weapon changing hands or shape, extra hands or fingers, other characters, text, motion blur, lighting
changes.
```

## Skill effects

Four effect sheets, one per skill moment. Everything else reuses effects that already exist (muzzle flash
`vfx_hit_flash`, hit burst `vfx_attack_impact`, acid on the target `vfx_status_solvent`, tar
`vfx_status_tar`, step dust `vfx_step_dust`, rank badge `squad_rank`).

| Sheet | Plays | Frames | Loop | Cell | Where |
|---|---|---|---|---|---|
| `vfx_warden_hold` | Hold: the wall takes no damage | 6 (Flow draws 4) | yes, while Hold lasts | 128×128 | over the wall, scaled to its length |
| `vfx_hunter_execute` | Execute: the big injector hit | 6 | no | 128×128 | on the target, drawn toward +x, rotated to the hit |
| `vfx_engineer_build` | Emergency Build: the structure snaps back | 6 | no | 128×128 | on the rebuilt structure, scaled to its size |
| `vfx_engineer_weld` | repair: sparks at the wrench | 4 | yes, while repairing | 64×64 | at the wrench tip in the repair pose |

Colours: Hold uses the visor amber `#ffc94a` (pale yellow `#fff6d8` is kept for boss warnings). Execute uses
the solvent acid green `#a6ff4d`, which is reserved for solvent and fits the Hunter's canister. The Engineer
uses her teal `#2fa39a`, never the healing green `#58dd7c`, so a repair can't be mistaken for wax healing.

### How to generate in Flow

1. Attach `Assets/Art/_ArtDirection/refs/style_anchor_towers.png` and, as a sample of the effect style,
   `Assets/Art/VFX/Shared/vfx_attack_impact.png`.
2. Paste the **effect shared block**, then the block for the sheet.
3. Save it as it comes into `Assets/Art/_ArtDirection/squad_raw/<sheet name>.png`
   (e.g. `vfx_warden_hold.png`). `python Tools/ArtGen/build_squad_vfx.py` keys out the magenta and the
   watermark, groups the shapes into frames, scales each sheet once and writes the game sheet next to the
   soldier's sprites (`Assets/Art/Squads/<Soldier>/vfx_<soldier>_<effect>.png`, centred pivot).

### Effect shared block (paste first, every time)

```
2D game visual effect sprite sheet for a top-down tower defense game: ONE effect animation drawn as
<N> frames in a single horizontal row, left to right in time order. Every frame sits centred in its own
equal-width square slot, all the same scale, with clear empty space between frames; no part of one frame
touches the next.

Match the attached tower art style: flat cel shading, 3 tones per colour, one soft highlight max, thick
dark-violet outline #2c2240 around every shape, broad flat colour areas, crisp hard edges, light from the
top-left. Effects are SOLID shapes: no soft glow, no blur, no bloom, no gradients, no transparency, no
smoke haze. Brightness comes from light flat tones inside the outline, like the attached effect sample.

Camera looks down from above at about 40 degrees, like the attached towers: ground shapes are flattened
ellipses.

Background: one flat solid pure magenta #FF00FF, no gradient, no floor, no shadow, nothing else in the
image. No characters, no text, no frame numbers, no watermark.
```

### Warden – `vfx_warden_hold` (N = 4, loop)

Flow tends to draw the band as blotchy patches in some frames, which reads as a glitch. The script keeps
only the panel of the cleanest frame (`RESWEEP` in `build_squad_vfx.py`) and redraws the band itself:
whole hexagons lit column by column, 6 frames. So what matters in the Flow image is one clean panel
with crisp hexagon outlines.

```
Effect: WARD, a protective barrier standing over a defensive wall. A tall flat upright panel of warm
amber light #ffc94a (light tone #ffe7a3, dark tone #c98a1e), shaped like a wide riot-shield face with
slightly rounded top corners, made of a honeycomb of hexagon cells. Along its bottom edge a short
yellow-and-black hazard stripe band, like the Warden's shield border. The panel is seen at the same
3/4 angle as the towers. The 4 frames form a seamless loop: a brighter band of hexagons sweeps from left
to right across the panel, frame 4 leads back into frame 1. Same panel size and position in every frame,
only the bright band moves. Two or three tiny amber sparks drift up from the top edge.
```

### Hunter – `vfx_hunter_execute` (N = 6, one-shot, aimed to the right)

```
Effect: EXECUTE, an injector spike strike hitting a target on the right, the hit point at the centre of
each frame. Acid green #a6ff4d (light tone #d4ff9a, dark tone #5fa82a).
1) a sharp narrow white-green spike flash pointing right, thin and long;
2) a hard star-shaped burst at the tip, 6 jagged points, white core;
3) the burst at full size: green splash crown spraying forward to the right, chunky droplets;
4) the crown breaks into thick drips and round bubbles, white core gone;
5) fewer, smaller drips falling, a few bubbles rising;
6) two or three last tiny bubbles, almost gone.
The effect always points right; the game rotates it toward the target.
```

### Engineer – `vfx_engineer_build` (N = 6, one-shot)

```
Effect: EMERGENCY BUILD, a destroyed structure snapping back into place, centred on the ground.
Teal #2fa39a (light tone #7fe0d4, dark tone #1c6a63) with white sparks and grey-brown dust.
1) a flat teal square outline appears on the ground, like a blueprint frame, with crosshair lines;
2) the blueprint frame rises into a thin teal wireframe box, bright corner sparks;
3) a hard white-teal flash fills the box, star sparks shooting out from the corners;
4) the flash is gone, a ring of chunky grey-brown dust puffs bursts outward along the ground ellipse,
   teal sparks flying;
5) the dust puffs drift outward and shrink, a few sparks falling;
6) two or three small dust puffs and one last spark, almost gone.
Nothing is drawn where the structure itself stands except the blueprint lines and flash: the game shows
the building on top.
```

### Engineer – `vfx_engineer_weld` (N = 4, loop, small)

```
Effect: WELD SPARKS, a tiny welding spark burst at one point, small and simple to read at 64 pixels.
A white-hot core point with a teal #2fa39a and pale yellow #ffe7a3 spray of short straight spark lines
and 3-4 chunky square sparks falling down and to the sides. The 4 frames form a seamless loop of
flickering bursts: each frame the sparks point in different directions, the core changes size slightly,
frame 4 leads back into frame 1.
```

## How Unity plays them

The frames play through a Unity **Animator**. After cutting a sheet and assigning it to the squad's
`poses` (in `Assets/_Game/Data/Squads/<Soldier>.asset`), run **Guardian Of Dawn > Art > Build Squad
Animations**. It writes the clips to `Assets/_Game/Animation/Squads/<Soldier>/`, one override controller
per soldier on top of the shared `Soldier.controller` (states Idle, Walk, Fire, Skill as blend trees on
Facing, and Death), and assigns it to the squad. A new sheet does nothing in game until this is run.
Frame rates live in `SquadAnimationBuilder`; `SoldierAnimator` adds the code motion below.

| Action | Clip | Code on top |
|---|---|---|
| idle | idle still | slow up-down breathing bob |
| walk | walk loop, 8 fps | none (the frames carry the bounce) |
| fire | aim, then 3 frames at 12 fps, 0.35 s | muzzle flash on the aim frame |
| skill | skill still, held while the skill lasts | a short scale pop, plus its effect sheet |
| repair | repair still | small rhythmic nudge + `vfx_engineer_weld` (not coded yet) |
| die | death sheet (side view), 10 fps | lies still 0.4 s, fades 0.3 s; W flips it, S and N pick a side |

A squad with no controller falls back to the stills, with a code recoil and a tip-over death.
