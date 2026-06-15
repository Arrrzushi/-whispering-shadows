# Floors 3 & 4 — Creepy Progression Plan

**Date:** 2026-05-31 (plan) · **Last updated:** 2026-06-16 (as-built)
**Status:** BUILT. Floors 3 & 4 are implemented and playable. §14 below is the authoritative "as-built" record — where §1–§13 (the original plan) and §14 disagree, **§14 wins**.
**Companion doc:** [`floor1-ghost-stuck-at-hall-fix.md`](floor1-ghost-stuck-at-hall-fix.md) for current project state.

> **Jump to the current truth:** [§14 As-Built](#14-as-built-state-2026-06-16) · [§14.4 Spider saga + ceiling problem](#144-the-f4-spider-saga--why-it-ended-as-a-floor-chaser)

---

## 1. Narrative Flow (player-facing experience)

The moment the player photographs the 5th evidence on Floor 2, the elevator panel for **both Floor 3 and Floor 4 unlocks at once**. The player thinks "okay, Floor 3 next." That's the misdirection.

| # | Beat | Where | What the player does | What the player feels |
|---|------|-------|----------------------|------------------------|
| 1 | All F2 evidence captured | Floor 2 | Photographs the 5th piece | Relief — "halfway done" |
| 2 | F3 + F4 buttons unlock | Elevator panel | Sees two new buttons light up at once | Confused — why both? |
| 3 | **Slow ride to F3** | Elevator interior (~15 s) | Stands still while elevator descends/ascends slowly. Lights flicker. | Dread builds, helpless |
| 4 | **Note on the elevator floor** | Elevator interior | Picks up + reads a handwritten note: *"Go to the 4th floor first. The torch is on 2."* | "Wait, what?" — plan inverted |
| 5 | Goes to F4 first | Floor 4 | Steps out. **Pitch black.** All rooms locked. | Genuine fear — can't see |
| 6 | Realises they need light | Player decision | Goes back down to F2 to grab the torch | Tension keeps building |
| 7 | **Torch on F2** | Floor 2 (one fixed prop) | Picks up torch → **camera auto-drops** (one-hand rule) | Trade-off pressure |
| 8 | Returns to F4 with torch | Floor 4 | Sweeps torch beam, **finds a gun + ammo** in one of the empty rooms (rooms are emptied — only the gun is there) | "Why does an empty floor have a gun?" |
| 9 | Picks up gun | Floor 4 | Torch drops, gun equipped | Armed for first time in the game |
| 10 | Goes to F3 | Floor 3 | Elevator delivers them to F3 | "Now what's the gun for?" |
| 11 | **Nurse encounter** | Floor 3 halls | A nurse with a tray roams halls + rooms. No restrictions, no boundaries. **No escape.** | Pure panic |
| 12 | Enters rooms for evidence | Floor 3 rooms | Each room has a **patient** (in bed? on floor? TBD) that becomes hostile | Shoot-or-die |
| 13 | Kills patient | Floor 3 room | Uses gun bullets to kill the patient blocking the evidence | Resource-pressure (limited ammo) |
| 14 | Captures evidence | Floor 3 rooms | After patient is down, photographs evidence (gun↔camera swap, see §6.2) | Brief relief, room by room |
| 15 | All 5 F3 evidence captured | Floor 3 | F4 doors unlock + F4 lighting changes from pitch-black to flickering | Slight relief |
| 16 | **Spider on F4** | Floor 4 | A haunted spider patrols. Sees player → follows. | New threat type |
| 17 | Throws meat | Floor 4 | Player finds meat hidden around, throws it; spider stops to eat for 1.5 min | Brief windows of safety |
| 18 | Captures F4 evidence | Floor 4 rooms (now unlocked) | Standard photo loop, just under spider pressure | Pacing back to capture-loop |
| 19 | All F4 evidence | Floor 4 | Helicopter escape via existing `CodexTerraceEscape.cs` | Climax |

---

## 2. Floor 3 — "St. Veronica's" (working title)

### 2.1 Setting & atmosphere
- Lighting already has **flicker** (`CodexFloorDirector.cs` + `CodexLightFlicker.cs`). Add cold blue tint (was already on the to-do list — see existing doc §7.3).
- Floor 3 evidence is **inside rooms**, not in halls. Patients block them.

### 2.2 The Nurse (new entity)

| Property | Value |
|----------|-------|
| Source script | `CodexNurseGhost.cs` (NEW) |
| Model | Nurse rig (user will provide) |
| Held prop | Tray (parented to right hand or chest bone) |
| Movement | NavMesh, **free roam — no DoorRoom restriction** (unlike Floor 1's `CodexGhostBrain` Floor 2 mode). Can enter rooms even while player is inside. |
| Speed | Walk ~2.4 m/s, "chase" ~3.5 m/s (slower than kid — she's relentless, not fast) |
| Detection | Constant — she always roughly knows where you are (light footstep direction + you make noise with gun). Implement as: target updated every ~2 s to a noisy waypoint near you, not raw player pos. |
| Kill distance | 1.6 m (same as other ghosts) |
| Weakness | **TBD — flag for design decision.** Candidates: she's slowed by camera flash; she's stunned by gunshots (but bullets are precious); she avoids a specific room/zone; she fears the light from the torch (but torch swapped for gun — could create choice tension). |
| Special | Walks slowly. Tray clinks (audio anchor — player hears her coming). Never says anything. |

### 2.3 The Patients (in-room hostiles)

| Property | Value |
|----------|-------|
| Source script | `CodexPatientNPC.cs` (NEW) |
| Model | Patient body, gowned or wrapped (multiple variations welcome) |
| Per room | 1 patient (5 rooms × 1 = 5 patients on F3) |
| Spawn state | Lying on bed / slumped on floor — **non-hostile, motionless** |
| Trigger | Player enters room (trigger collider on threshold) OR raises camera/gun → patient stands up + screams + lunges |
| Behavior | Lunge at player ~3 m/s, short-range only (doesn't leave room) |
| Kill condition | Bullets from gun (e.g. 2-3 hits to drop) |
| Drops | Optional: spent shell decal where they fall |
| Behavior pattern (TBD) | Could be uniform across all 5, or one variation per room (climbing, crawling, screaming, twitching, etc.) — user said "I have to add some patients behaviour" so this is a placeholder. |

### 2.4 Gating dependencies — what unlocks what

| State | Requires |
|-------|----------|
| Elevator button F3 lights up | All 5 F2 evidence captured |
| Elevator button F4 lights up | All 5 F2 evidence captured (same trigger as F3) |
| F3 rooms enterable | Player has gun **OR** rooms always enterable but patients always hostile inside (simpler — go with this) |
| F4 dark mode → flicker mode + F4 rooms unlocked | All 5 F3 evidence captured |
| Helicopter escape (`CodexTerraceEscape`) | All 5 F4 evidence captured |

---

## 3. Floor 4 — "The Web" (working title)

### 3.1 Setting & atmosphere
- **Phase 1 (pre-gun, pre-F3-clear):** pitch black. Player needs torch to see anything. Rooms locked. Only the gun is reachable in one specific accessible room.
- **Phase 2 (post-F3-clear):** lights come on but flicker hard. Rooms unlock. Spider is the threat.

### 3.2 The Spider (new entity)

| Property | Value |
|----------|-------|
| Source script | `CodexSpiderGhost.cs` (NEW) |
| Model | Large arachnid (Sketchfab has free CC-BY options — e.g. "Giant Spider" rigged) |
| Movement | NavMesh agent. Speed ~3.0 m/s when chasing. |
| Detection | Line-of-sight required (8 m vision cone, 90° FOV). Player on the same floor + LOS → chase begins. |
| Kill distance | 1.4 m (slightly less than the others — gives a beat to throw the meat) |
| Behavior states | `Patrolling`, `Chasing`, `EatingMeat`, `Returning` |
| Eating meat | When meat is thrown within 4 m of spider → spider stops, walks to meat, plays eat animation for **90 s** (1.5 min). Player is invisible to it during eat. |
| After eating | Returns to patrol; if it sees player → chase resumes. |
| Weakness | The meat distraction itself IS the weakness. No other kill mechanic. |

### 3.3 The Meat (consumable)

| Property | Value |
|----------|-------|
| Source script | `CodexMeatPickup.cs` + `CodexMeatThrowable.cs` (NEW) |
| Spawns | 3-4 meat chunks hidden around F4 (player must find them while spider patrols) |
| Pickup | E-key, goes into a small slot (separate from camera/torch/gun — see §6.2 inventory model) |
| Throw | Right-click or dedicated key, arcs forward ~6 m, lands, spider can sense it within 4 m |
| Visual | Bloody meat chunk prop, juicy material |

---

## 4. Required NEW Scripts

| File (proposed) | Purpose | Approx. complexity |
|---|---|---|
| `CodexSlowElevator.cs` | Wraps `ElevatorSystem.Travel` with a 15 s ride animation + interior interactable state (note pickup). Hooks the existing elevator system rather than replacing it. | Medium |
| `CodexElevatorNote.cs` + `CodexReadableNoteUI.cs` | E-key interactable, opens fullscreen note overlay with the hint text + close on E again. | Small |
| `CodexTorchPickup.cs` | E-key pickup that triggers inventory swap (camera → torch). | Small |
| `CodexTorchController.cs` | Held torch — toggles a spotlight on the camera, drains battery (optional), click to toggle on/off. | Small |
| `CodexFloor4DarkDirector.cs` | On F4, force-disables all lights *except* directional/skybox until either (a) player has torch, or (b) F3 cleared. Switches to flicker mode when F3 cleared. | Small |
| `CodexFloor4RoomLock.cs` | Locks all `P_Module_DoorRoom_*` doors on F4 until F3 cleared; one specific room stays unlocked so the gun is findable. | Small |
| `CodexGunPickup.cs` + `CodexGunController.cs` | Pickup (swap with current held), held gun (raycast shoot, fire rate, ammo count, fire/reload animations + SFX). | Medium |
| `CodexBulletAmmoUI.cs` | Small bottom-right "12 / 24" counter when gun is held. | Tiny |
| `CodexShootableTarget.cs` | Receives bullet hits, exposes `OnHit(damage)` event. Patients, nurse, spider subscribe. | Small |
| `CodexNurseGhost.cs` | F3 nurse AI: free-roam patrol, hears gun shots, no DoorRoom restriction, kills on touch. | Medium-large |
| `CodexPatientNPC.cs` | In-room hostile: idle → triggered → lunge → die. | Small |
| `CodexSpiderGhost.cs` | F4 spider AI: patrol → LOS chase → meat distraction → return. | Medium |
| `CodexMeatPickup.cs` | Pickup-and-add-to-meat-slot. Stacked count. | Tiny |
| `CodexMeatThrowable.cs` | Throw projectile from camera, lands, becomes a `CodexMeatBait` trigger that spider seeks. | Small |
| `CodexMeatBait.cs` | World-space meat after throw. Spider checks for these every ~0.5 s within 4 m. | Tiny |
| `CodexHeldItemSwap.cs` | Central single-slot inventory logic for the **main hand**: camera ↔ torch ↔ gun. Picking one up drops the previous to the world (or stores it). Existing `Inventory.cs` may already cover this — verify before writing new. | Medium |

---

## 5. Modifications to EXISTING Scripts

| File | Change |
|------|--------|
| `CodexFloorGateSystem.cs` | Add sub-objectives beyond "5 photos per floor": `hasTorch`, `hasGun`, `f3RoomsCleared` (5 patients down), `f4DarkPhaseCleared`. Add events `OnF3UnlockedF4Unlocked` to wire F4 dark transition. |
| `ElevatorSystem.cs` | Add a "slow ride" mode triggered when destination is F3 (or any subset you choose). Calls `CodexSlowElevator` instead of instant teleport. |
| `CodexFloorDirector.cs` | Add F4 logic: pre-F3-clear → kill all non-directional lights; post-F3-clear → enable lights + add `CodexLightFlicker`. Keep F3 cold-blue tint (already on roadmap). |
| `CodexJournalUI.cs` | New objective lines: "Find the torch on Floor 2", "Find the gun on Floor 4", "Kill the patients", "Avoid the nurse", "Feed the spider". |
| `CodexFloorCuller.cs` | Add the nurse, patient, spider, torch, gun, meat keywords to the always-visible list so they don't get culled when crossing floors mid-chase. |
| `CodexPhotoCameraController.cs` | Add a "stowed" state (camera disabled, not just inactive) for when the held-item slot swaps to torch/gun. |
| `CodexRuntimeSanity.cs` | Auto-attach `CodexHeldItemSwap` to player; auto-attach `CodexFloor4DarkDirector` and `CodexFloor4RoomLock` somewhere global. |

---

## 6. Open Design Questions (your call)

### 6.1 Nurse weakness
What stops her, even briefly? Options:
- **(a)** Camera flash slows her for 4 s (but player gave up camera for torch/gun — only works if camera comes back somehow)
- **(b)** Gunshots stun for 2 s (costs precious bullets — tactical choice)
- **(c)** She doesn't enter a specific "broken floor" tile / blood-marked threshold — environmental safe zones
- **(d)** No weakness, only avoidance — player must time movement between her patrols
- **Recommended:** **(b)** — uses existing gun resource, creates "shoot her or shoot patients" dilemma

### 6.2 Held-item inventory model — how do you photograph F3 evidence?
The chain you described has the player give up the camera for the torch on F2. On F3, they have the gun. **They need the camera back to photograph evidence.** Options:
- **(a)** Dropped items remain on the world floor as physical objects — player can swap back at any pickup point. Camera dropped on F2 → player has to go back to F2 to grab it before photographing F3.
- **(b)** Camera auto-returns to player once gun is acquired (handwave: "your other hand")
- **(c)** Holster system — player has THREE slots (camera, light source, weapon) and switches between them via number keys. Drop-mechanic becomes "this slot is now full so the old one falls."
- **Recommended:** **(a)** for survival horror feel — forces backtracking, increases tension, fits the "trade-off" theme you set up. But (c) is the path of least friction if you want to keep the player moving.

### 6.3 Patient behavior pattern
You said you'll handle this. Suggestions:
- Patient 1 — bedridden, sits up + lunges
- Patient 2 — under bed, crawls out
- Patient 3 — strapped to chair, breaks free
- Patient 4 — standing in corner facing wall (Floor 2 kid callback)
- Patient 5 — already roaming the room, runs at player on door open

### 6.4 Elevator note — what does it actually say?
Suggestion: `"FOURTH FLOOR FIRST. TORCH ON 2. DON'T LOOK BACK."` — short, urgent, all-caps handwriting style on stained paper.

### 6.5 15 s elevator ride — is it really 15 s?
That's *long* in horror time. Suggestions:
- **8-10 s** with audio escalation + lights flickering off then on at the end is plenty.
- 15 s only feels right if there's a scripted event (silhouette in the door reflection, a bang, etc.) — flag this as a beat to design later.

### 6.6 Spider eating time — 90 s?
1.5 min is a *very* long distraction window. Suggestions:
- 30-45 s is enough to find an evidence + retreat. 90 s lets player clear most of the floor while spider munches. Up to you which pacing you want; recommend **45 s** with multiple meat pickups.

---

## 7. Required ASSETS — what you need to source/import

### 7.1 3D Models (GLB/FBX) — Sketchfab CC-BY is fine

| Asset | Where to source | Notes |
|-------|-----------------|-------|
| **Nurse character (rigged)** | User-provided ("I'll get you the [model] for that nurse") | Needs Mixamo-compatible rig OR existing animator. Tray as separate sub-mesh or parented prop. |
| **Tray prop** | Sketchfab "hospital tray" (free) | Static mesh, parented to nurse's right hand bone. |
| **Patient body** | Sketchfab "patient", "hospital patient", "dead body rigged" | Ideally 2-3 variants. Mixamo rig preferred for reuse with `anim_run`/`anim_crawl`. |
| **Spider (rigged)** | Sketchfab "giant spider rigged" | Needs walk + idle + eating animation. CC-BY. |
| **Torch / flashlight (FPS hand model)** | Sketchfab "flashlight FPS" | Held by player — left-hand or arm-rigged. |
| **Pistol (FPS hand model)** | Sketchfab "pistol fps" | With reload animation if possible. |
| **Bullet shell** | Free model or Unity primitive | Tiny, optional. |
| **Note paper (crumpled)** | Sketchfab or modeled cube + texture | Quad with paper texture works. |
| **Meat chunk** | Sketchfab "raw meat" | Small, bloody. |

### 7.2 Animations (FBX) — Mixamo for human-like

| Animation | For | Source |
|-----------|-----|--------|
| Nurse walk | Nurse | Mixamo "Walking" or "Walking with tray" |
| Nurse attack/lunge | Nurse | Mixamo "Standing 2H Magic Attack 03" or similar reach-out animation |
| Patient idle on bed | Patient | Custom or Mixamo "Sitting" |
| Patient sit-up | Patient | Mixamo "Sitting Disbelief" → wakeup animation |
| Patient lunge | Patient | Mixamo "Zombie Attack" |
| Patient death | Patient | Mixamo "Death From Front" / "Falling Back Death" |
| Spider walk | Spider | Should come with the rigged GLB |
| Spider eat | Spider | Should come with the rigged GLB |
| Spider attack | Spider | Should come with the rigged GLB |
| Player gun-hold idle | Player FPS arm | Comes with FPS pistol pack |
| Player gun-fire | Player FPS arm | Comes with FPS pistol pack |
| Player torch-hold | Player FPS arm | Comes with FPS flashlight pack |
| Player throw | Player FPS arm | Mixamo "Throw Object" |

### 7.3 Audio (place under `Assets/Resources/Audio/`)

| Sound | Folder | Source |
|-------|--------|--------|
| `elevator_slow_descend_loop` | `Audio/Elevator/` | Freesound — slow mechanical hum |
| `elevator_creak` | `Audio/Elevator/` | Freesound — metal creak |
| `paper_pickup` | `Audio/Player/` | Freesound — paper rustle |
| `note_open` | `Audio/Player/` | Freesound — paper unfold |
| `torch_click_on` / `torch_click_off` | `Audio/Player/` | Freesound — flashlight click |
| `torch_battery_low` (opt.) | `Audio/Player/` | Freesound — buzzing |
| `gun_cock` / `gun_fire` / `gun_empty` / `gun_reload` | `Audio/Player/` | Freesound — pistol pack |
| `bullet_impact_flesh` / `bullet_impact_wall` | `Audio/Combat/` (new folder) | Freesound — impact pack |
| `nurse_footsteps_tile` | `Audio/Scares/` | Freesound — hard heels on tile |
| `nurse_tray_clink` | `Audio/Scares/` | Freesound — metal tray rattle |
| `nurse_breathing` | `Audio/Scares/` | Freesound — slow raspy breath |
| `nurse_scream` (on kill) | `Audio/Scares/` | Freesound — woman scream |
| `patient_idle_moan` | `Audio/Scares/` | Freesound — pained moan loop |
| `patient_scream` (on wake) | `Audio/Scares/` | Freesound — sharp scream |
| `patient_lunge_growl` | `Audio/Scares/` | Freesound — guttural growl |
| `patient_death` | `Audio/Scares/` | Freesound — death gurgle |
| `spider_skitter_loop` | `Audio/Scares/` | Freesound — chitin-on-floor scuttle |
| `spider_attack_hiss` | `Audio/Scares/` | Freesound — insect hiss |
| `spider_eat_wet` (90 s loop) | `Audio/Scares/` | Freesound — wet chewing loop |
| `meat_thump` (lands) | `Audio/Scares/` | Freesound — wet thump |
| `meat_pickup` | `Audio/Player/` | Freesound — squelch |
| `f4_dripping_ambient` | `Audio/Ambient/` (new folder) | Freesound — dripping water |
| `f4_distant_screams` | `Audio/Ambient/` | Freesound — distant horror screams |
| `f4_flicker_buzz` | `Audio/Ambient/` | Freesound — fluorescent buzz |

### 7.4 Materials / Textures

| Asset | Purpose |
|-------|---------|
| Stained-paper texture | Note in elevator |
| Bloody meat texture | Meat chunk |
| Blood decal pack | Patient death drops, F3 walls, F4 floor |
| Claw marks decal | F4 walls |
| Cold-blue post-process LUT | F3 atmosphere |
| Pitch-black skybox | F4 phase 1 |
| Flicker fluorescent material | F4 phase 2 (might just reuse existing F3 flicker setup) |

---

## 8. Manual Work YOU Do in the Editor

Itemized so you can tick off:

### Scene setup (`Assets/CA3.unity`)
- [ ] Place the note prop inside `lift_model (2)` interior (or wherever the F2→F3 ride happens). One fixed spawn point.
- [ ] Place the torch prop on Floor 2 — somewhere distinct (e.g. on a desk in one of the rooms). One fixed spawn point.
- [ ] On Floor 4, identify which ONE room stays unlocked for Phase 1 (gun room). Place the gun + ammo box prop inside.
- [ ] On Floor 4, identify the other ~4 rooms that stay locked Phase 1.
- [ ] On Floor 3, place 5 patient prefabs — one per room. Set their initial state (bed / floor / chair / wall / wandering).
- [ ] On Floor 3, place 5 evidence pieces — one per room, behind/under/near the patient so the patient must be killed first to reach.
- [ ] On Floor 3, place the nurse spawn point + patrol waypoints (or leave empty for free-roam pathfinding).
- [ ] On Floor 4, place 5 evidence pieces in the now-unlocked rooms.
- [ ] On Floor 4, hide 3-4 meat pickup spawn points in non-obvious spots.
- [ ] On Floor 4, place the spider spawn point.

### Audio import
- [ ] Drop the audio files from §7.3 into their folders. Existing fallback patterns in `CodexChildGhost.cs` etc. will use them by name lookup.

### Model import
- [ ] Drop nurse FBX into `Assets/Resources/Models/`. Set rig type → Humanoid if Mixamo-compatible.
- [ ] Drop spider FBX into `Assets/Resources/Models/`. Likely Generic rig.
- [ ] Drop patient FBX(s) into `Assets/Resources/Models/`. Humanoid preferred.
- [ ] Drop torch/gun FPS models into `Assets/Resources/Models/FPS/`.

### Prefab building (Editor menu — I'll provide these once we start coding)
- [ ] `Tools/Codex/Nurse/Build Prefab` (analogue of `Horror Kid` pipeline)
- [ ] `Tools/Codex/Spider/Build Prefab`
- [ ] `Tools/Codex/Patient/Build Prefab`
- [ ] `Tools/Codex/Weapons/Build Gun Prefab`
- [ ] `Tools/Codex/Weapons/Build Torch Prefab`

### NavMesh
- [ ] After every model placement, **re-bake the NavMesh** (`Tools/NavMesh/Bake Scene NavMesh`). The fixed bake settings (PhysicsColliders + 0.3 m radius — see [`floor1-ghost-stuck-at-hall-fix.md`](floor1-ghost-stuck-at-hall-fix.md) §4.1) work for all of these.
- [ ] Verify the nurse can path-find INTO rooms — Floor 1's ghost can't (per `CodexGhostBrain` Floor 2 behavior). For the nurse, no DoorRoom restriction means she just uses the raw NavMesh — should work as long as the bake covers room interiors.

---

## 9. Suggested Build Order (so we can ship in stages)

Each stage is a playable checkpoint. Don't move to the next until the previous one works end-to-end.

| Stage | Build | Verifiable test |
|-------|-------|-----------------|
| **S1 — Held-item swap foundation** | `CodexHeldItemSwap`, `CodexTorchPickup`, `CodexTorchController`. No floor logic, just place a test torch in current scene. | Pick up torch → camera drops, torch in hand, light turns on/off. |
| **S2 — Floor 4 dark mode + room locks** | `CodexFloor4DarkDirector`, `CodexFloor4RoomLock`. | Step onto F4 → pitch black except torch beam. All but one room locked. |
| **S3 — Gun pickup + shooting + ammo UI** | `CodexGunPickup`, `CodexGunController`, `CodexBulletAmmoUI`, `CodexShootableTarget`. Test on dummy cubes. | Pick up gun → shoot wall, see hit decal + sound, ammo counter goes down. |
| **S4 — Patients on F3** | `CodexPatientNPC`. Wire to `CodexShootableTarget` for damage. | Walk into F3 room → patient wakes + lunges → shoot 2 bullets → patient dies → walk to evidence → photograph. |
| **S5 — Nurse AI** | `CodexNurseGhost`. | Enter F3 → nurse patrols halls + rooms → catches and kills player. With chosen weakness (§6.1). |
| **S6 — Slow elevator + note** | `CodexSlowElevator`, `CodexElevatorNote`, `CodexReadableNoteUI`. Modify `ElevatorSystem.cs`. | F2→F3 ride is slow + atmospheric + note pickup mid-ride. |
| **S7 — Floor 4 phase 2 (post-F3-clear)** | `CodexFloorGateSystem` sub-objectives + `CodexFloorDirector` F4 lighting transition + F4 room unlock. | After F3 cleared, F4 lights come on + flicker + rooms open. |
| **S8 — Spider AI + meat** | `CodexSpiderGhost`, `CodexMeatPickup`, `CodexMeatThrowable`, `CodexMeatBait`. | F4 spider patrols, chases on LOS, eats thrown meat for N seconds, then resumes. |
| **S9 — Polish pass** | F3 cold-blue tint, F4 ambient audio loops, journal UI lines, fail-state checks (no meat + spider on you = death). | Full F2-evidence-capture → F3-clear → F4-evidence-capture → helicopter escape playthrough. |

---

## 10. Risks & Things I'd Flag Now

- **Floor culler interaction** (`CodexFloorCuller.cs`): the nurse roams freely so she'll cross between F3 corridors and F3 rooms. As long as the room renderers are tagged as F3 (their bounds should be), she stays visible — but flag this for re-verification once she's in.
- **NavMesh size after rebake with patients in rooms**: rebaking with many new colliders may expose holes. Use the existing door-disable trick (`NavMeshBakeTool.cs`) extended to patient beds if patients block paths.
- **Gun balancing**: how much ammo? If too tight, can't kill patient → can't get evidence → soft-lock. Suggest starting with 12 bullets + 1 spare clip; tune from playtest.
- **Soft-lock risk #2**: player drops the camera on F2, gets stuck on F3 with gun, has no way to photograph evidence. Address this in §6.2 before implementing.
- **Pitch-black F4** can feel broken vs. atmospheric. Add at least *some* moonlight / window glow so the player can see the door silhouette and the torch beam reveal feels rewarding rather than disorienting.
- **15-s elevator** without on-rails content can feel like the game froze. Either fill it (the note discovery, a shadow flicker, a bang on the door) or shorten to 8-10 s.
- **Patient lunge inside a tight room**: NavMesh might not give the patient enough space to swing the lunge animation. Test early — if it fails, switch lunge to a direct-Translate hop (similar to kid ghost's fallback movement in `CodexChildGhost.MoveTo`).

---

## 11. DECISIONS LOCKED IN (2026-05-31)

| # | Decision | Implication |
|---|----------|-------------|
| 1 | **Nurse has no weakness — pure stealth/avoidance only** | Gun bullets do nothing to her. She is a constant pressure entity. Player must time movement between her patrols. Need clear audio tell (tray clink + heels on tile) so she's beatable. |
| 2 | **Physical drops, must backtrack** for camera/torch/gun swaps | Items drop as world props where you swap. Player chains F2→F4→F2→F3, etc. Need world-prop versions of every held item. No 3-slot hotbar. Tutorial UI must explain "you can only hold one thing." |
| 3 | **Elevator ride = 15 s** | Must fill with scripted beats or it feels broken. Plan: 0-3 s normal hum, 3 s flicker out (1 s blackout), 4 s lights back, 6-7 s note becomes interactable, 9 s loud bang on door, 12 s lights dim red, 15 s doors open onto F3. |
| 4 | **Spider eats meat for 45 s** | Tight pacing — player grabs 1-2 evidence per meat throw. Need 3-4 meat pickups on F4. |
| 5 | **5 distinct patient variants** | More animation work but maximum variety. Per-room assignments locked: R1 bedridden, R2 under-bed crawler, R3 chair-strapped, R4 wall-facing standing, R5 already-roaming. |
| 6 | **Build order: manual scene work FIRST, then coding** | User does all asset import + placement + audio drops before any new script is written. After that we revisit build order. |
| 7 | **Note interaction = world prop + E to read + fullscreen overlay** | Note already exists in elevator. Player approaches → E-key prompt → press E → fullscreen template overlay (user will provide template art) → press E/Esc to close. Re-readable any time. |

### 11.1 What these decisions mean for the design

**Pure-stealth nurse changes everything on F3.** She's not a "fight her" boss, she's a "don't get seen" puzzle. The gun becomes purely a patient-clearer. The "shoot her or shoot patients" tension dissolves — instead the tension is "she's roaming AND patients are screaming AND your camera is on F2." Add clear directional audio so she can be tracked from outside the line of sight.

**Physical drops add ~3 extra elevator rides per playthrough.** F2 (drop camera, pickup torch) → F4 (drop torch, pickup gun) → F2 (drop gun, pickup torch? Or skip — needs decision when you implement) → F4 (… etc.) → F3 (no camera, can't photograph) → F2 (drop gun, pickup camera) → F3 (photograph evidence) → F4 (spider, need gun back? or unarmed?). **Flag for re-decision when we get to coding:** does the player need the gun for the spider or only meat? My read: only meat — gun does nothing to spider. So once gun is no longer needed (after F3 patients dead), it can stay dropped on F3 and player swaps to camera.

**15-s ride needs a working scripted-events timeline.** Drafted above. Each beat is its own line of code in `CodexSlowElevator`.

**5 patient variants = 5 different animator setups.** Mixamo has all five — list updated in §7.2.

### 11.2 Pending / Deferred

- **Note text** — exact wording deferred. User will provide template art + final text once manual work begins. Placeholder text in code will say `"<NOTE TEXT TBD>"` until then.
- **Patient HP / bullet count balance** — defer to playtest. Initial guess: each patient = 2 bullets to drop; player starts with 12 + 1 spare clip (24 total).
- **Nurse patrol routes / detection radius** — defer until we see her in-scene. Initial guess: free roam between waypoints (one per room + each hall junction), 6 m hearing radius, 8 m sight cone at 80° FOV, kill at 1.6 m.
- **Gun's role after F3 cleared** — see "physical drops" note above. Decide when implementing S7.

---

## 12. MANUAL CHECKLIST — do these first (no code from me until done)

Order roughly by dependency. Tick as you go. The instant any of these is in place, ping me and I can write the coupled script.

### 12.1 Models — drop into `Assets/Resources/Models/` (or wherever fits)

- [ ] **Nurse FBX** (user-provided). Set rig → Humanoid. Note the file path so I can spin up `Tools/Codex/Nurse/Build Prefab`.
- [ ] **Tray** prop (Sketchfab "hospital tray" free). Parent to nurse hand bone after rigging.
- [ ] **Spider FBX** (Sketchfab "giant spider rigged" CC-BY). Rig type → Generic. Should include walk + eat + attack animations.
- [ ] **Patient bodies** — at least 1 humanoid model that all 5 variants share. Mixamo characters work. Different positions are achieved with different animations, not different models.
- [ ] **Torch / flashlight FPS model** (Sketchfab — search "flashlight FPS" or "tactical flashlight rigged").
- [ ] **Pistol FPS model** (Sketchfab — search "pistol fps view"). Should include fire + reload + hold animations.
- [ ] **Ammo box prop** (any small box model — pickup visual).
- [ ] **Meat chunk prop** (Sketchfab "raw meat" — small bloody model).
- [ ] **Note paper prop** — already in elevator per your message. Leave as-is.

### 12.2 Animations — drop into model's folder; configure import settings

- [ ] Nurse: `anim_nurse_walk` (Mixamo "Walking"), `anim_nurse_idle` (Mixamo "Idle"). No attack anim needed (she touch-kills via collision).
- [ ] Patient R1 bedridden: `anim_patient_bed_idle`, `anim_patient_sit_up`, `anim_patient_lunge`.
- [ ] Patient R2 under-bed: `anim_patient_crawl_out` (Mixamo "Crawl Forward"), `anim_patient_stand_from_crawl` (Mixamo "Stand From Crawl").
- [ ] Patient R3 chair-strapped: `anim_patient_struggle` (custom or Mixamo "Standing Idle While Tied") then `anim_patient_break_free`.
- [ ] Patient R4 wall-facing: re-use the existing `anim_turn.fbx` from the kid ghost — same callback animation. Then `anim_patient_lunge`.
- [ ] Patient R5 roaming: `anim_patient_walk` (Mixamo "Walking"), `anim_patient_charge` (Mixamo "Run Forward").
- [ ] Shared patient death: `anim_patient_death` (Mixamo "Falling Back Death").
- [ ] Spider: walk + eat + attack should come with the rigged GLB. If not, source from Mixamo equivalent.
- [ ] Player FPS arms: `anim_arm_gun_hold`, `anim_arm_gun_fire`, `anim_arm_gun_reload`, `anim_arm_torch_hold`, `anim_arm_throw`. Sourced from FPS asset packs.

### 12.3 Audio — drop into the listed folders (filenames match `Resources.Load` patterns)

Folders to create if missing: `Assets/Resources/Audio/Combat/`, `Assets/Resources/Audio/Ambient/`. Existing folders for everything else.

- [ ] `Audio/Elevator/elevator_slow_descend_loop.wav`
- [ ] `Audio/Elevator/elevator_creak.wav`
- [ ] `Audio/Elevator/elevator_bang.wav` (the 9-s door bang)
- [ ] `Audio/Elevator/elevator_lights_buzz.wav`
- [ ] `Audio/Player/paper_pickup.wav`
- [ ] `Audio/Player/note_open.wav`
- [ ] `Audio/Player/torch_click_on.wav`
- [ ] `Audio/Player/torch_click_off.wav`
- [ ] `Audio/Player/gun_cock.wav`
- [ ] `Audio/Player/gun_fire.wav`
- [ ] `Audio/Player/gun_empty_click.wav`
- [ ] `Audio/Player/gun_reload.wav`
- [ ] `Audio/Combat/bullet_impact_flesh.wav`
- [ ] `Audio/Combat/bullet_impact_wall.wav`
- [ ] `Audio/Scares/nurse_footsteps_tile.wav` (clean, walking-on-tile rhythm — directional cue)
- [ ] `Audio/Scares/nurse_tray_clink.wav` (intermittent — every 4-6 footsteps)
- [ ] `Audio/Scares/nurse_breathing.wav` (loop — heard within ~5 m)
- [ ] `Audio/Scares/nurse_scream.wav` (on kill)
- [ ] `Audio/Scares/patient_idle_moan.wav`
- [ ] `Audio/Scares/patient_scream.wav`
- [ ] `Audio/Scares/patient_lunge_growl.wav`
- [ ] `Audio/Scares/patient_death.wav`
- [ ] `Audio/Scares/spider_skitter_loop.wav`
- [ ] `Audio/Scares/spider_attack_hiss.wav`
- [ ] `Audio/Scares/spider_eat_wet.wav` (must loop cleanly — plays for 45 s)
- [ ] `Audio/Scares/meat_thump.wav` (when meat lands)
- [ ] `Audio/Player/meat_pickup.wav`
- [ ] `Audio/Ambient/f4_dripping_loop.wav`
- [ ] `Audio/Ambient/f4_distant_screams.wav`
- [ ] `Audio/Ambient/f4_flicker_buzz.wav`

### 12.4 Materials / Textures

- [ ] Stained-paper texture for the note prop's material.
- [ ] Bloody meat texture (probably comes with the meat model).
- [ ] Blood decal pack for patient death drops. Existing `Resources/Decals/` already has 20 blood textures — reuse what fits.
- [ ] Cold-blue post-process LUT for F3 (URP volume profile).
- [ ] Pitch-black skybox for F4 phase 1 (or just disable skybox and use solid black ambient).
- [ ] Note template image (your design — overlay art for the fullscreen note UI).

### 12.5 Scene placements in `Assets/CA3.unity`

- [ ] **Torch on F2:** pick one room or desk on Floor 2. Place the torch prop. Note its world position.
- [ ] **Gun + ammo on F4:** pick the ONE room on F4 that stays unlocked during Phase 1 (dark mode). Place gun + ammo box. Note world positions.
- [ ] **F4 room locks:** identify the other ~4 rooms on F4 that stay locked Phase 1. Make a list of their GameObject names (`P_Module_DoorRoom_F4_XX` or whatever they're called). I'll need this list to wire `CodexFloor4RoomLock`.
- [ ] **5 patients on F3:** one per room. For each, note: room name, patient variant (R1/R2/R3/R4/R5 from §11.1), spawn transform.
- [ ] **5 evidence pieces on F3:** one per room, positioned so the patient blocks/guards it. Use existing evidence prefab system (`Tools/Evidence/Spawn All 20 Evidence Pieces` already places these — verify F3 placements are inside rooms not in halls).
- [ ] **5 evidence pieces on F4:** one per room (the unlocked-after-F3 rooms). Verify placements.
- [ ] **3-4 meat pickups on F4:** hide in non-obvious spots — under a bed, behind a sink, in a vent, etc.
- [ ] **Spider spawn point on F4:** one fixed point (or two, for roaming variation).
- [ ] **Nurse spawn point on F3:** one fixed point at the far end of the corridor. She wanders from there.
- [ ] **Note in F2→F3 elevator:** already placed per your message. Verify it has an interactable collider + clear sightline.

### 12.6 NavMesh

- [ ] After all the above placements, re-bake: `Tools/NavMesh/Bake Scene NavMesh`. Confirm `[NavMeshBake] SUCCESS` log.
- [ ] Walk through F3 in editor: verify NavMesh covers ALL room interiors (not just halls). If holes exist inside rooms, flag — we may need to add `NavMeshModifier` components to interior walls.

---

## 12.7 ASSETS RECEIVED (2026-05-31) — what's actually in-project now

| File | Status | Notes |
|------|--------|-------|
| `Assets/Resources/Models/Nurse_Walk.fbx` | ✅ in repo | Used for both walk + "running" (animator speed-up, no separate run anim) |
| `Assets/Resources/Models/Spider_Crawl.fbx` | ✅ in repo | Humanoid spider with crawl animation |
| `Assets/Resources/Models/Patient.fbx` | ✅ in repo | Laying-seizure animation — all 5 patients reuse this |
| Patient walk-chase animation | ✅ reuses `Assets/Resources/Models/Mixamo/anim_run.fbx` (kid ghost's) | Per user instruction — they chase using the kid's walking animation |
| Patient dying animation | ⏳ user said "added to new assets folder" but file path not yet confirmed | Will use Mixamo death fallback until path provided |
| Torch model | ⏳ same | HUD-only — no FPS hand. Held torch = Light spot on Main Camera + battery % overlay. World prop version = sphere/box primitive placeholder until model arrives. |
| Gun model | ⏳ same | HUD-only — crosshair + ammo count + reload bar overlay. World prop placeholder. |
| Ammo box / pickup | ⏳ same | Bundled with gun — when player picks up gun, ammo comes with it. World prop placeholder. |
| Meat model | ⏳ same | World prop placeholder until model arrives. |

**Status:** I'll proceed with scripts now using HUD-only design + primitive world-prop placeholders. When you confirm the new-assets folder path, I'll swap placeholders for the real models in one pass.

---

## 12.8 DESIGN UPDATES (2026-05-31) — overrides earlier sections

These take priority over §1-§11 where they conflict:

### Patients — UNIFIED behavior (overrides §2.3 + §6.3)
- **All 5 patients identical** — no variants. Same model (`Patient.fbx`), same animation (seizure), same AI.
- **Initial state:** all 5 are laying on beds across the 5 F3 rooms, seizing (looping seizure animation).
- **Trigger:** the moment the nurse sees the player and screams, **all 5 patients on F3 stand up and start chasing the player simultaneously**.
- **Chase animation:** patients use `anim_run.fbx` (the kid ghost's walking animation), not a custom patient run.
- **No room boundary:** once triggered they roam the whole floor following the player.
- **Death:** only bullets kill them. Each takes 2 bullets.

### Nurse — sees → screams → speed-up + summon (overrides §2.2)
- **Detection:** standard sight cone (8 m, 80° FOV) + line of sight on player.
- **On detection:** play scream audio one-shot, multiply animator `speed` parameter on Nurse_Walk by ~2.0 (no separate run animation — the existing walk just plays faster, which reads as a stiff run).
- **On detection broadcasts `CodexNurseSummonEvent`** → every `CodexPatientNPC` subscribed wakes up and starts chasing.
- **Movement speed:** 2.4 m/s walk → 3.8 m/s after scream (matches animator speed-up).
- **No weakness still confirmed** — gunshots do nothing to her.
- **Kill:** touch (1.6 m).

### No FPS — held items are HUD-only (overrides §4 gun/torch entries + §7.1/§7.2 FPS-arm rows)
- **Pattern matches existing `CodexPhotoCameraController`** — no visible hand model. Effects are global.
- **Torch held** = `Light` (spot) component on the Main Camera + OnGUI overlay showing battery %.
- **Gun held** = OnGUI overlay showing crosshair + ammo "X / Y" + reload bar when reloading. Bullet = `Physics.Raycast` from camera. No muzzle flash on a hand because there is no hand.
- **World prop versions** (when dropped/before pickup) are still 3D meshes in the scene — small primitives until the real models arrive.
- **No FPS arm animations needed.** Removes the FPS-asset rows from §7.2.

### Audio (overrides §7.3 / §12.3)
- **Elevator audio** — use the existing files in `Resources/Audio/Elevator/` (`elevetorbuttonpress`, `elevetording`, `elevetoropen`, `motorloop`). No new elevator audio needed.
- **All other audio** — user is sourcing.

### Floor 1 + Floor 2 — ABSOLUTE NO-TOUCH (NEW HARD RULE)
- **Scene backup committed at:** `backups/CA3_pre_f3f4_20260601.unity` (copy of `Assets/CA3.unity`)
- No NavMesh rebake involving F1/F2 geometry. The NavMesh asset stays as it was post-fix.
- No edits to `CodexGhostBrain.cs` (Floor 1 ghost), `CodexChildGhost.cs` (Floor 2 kid), `CodexBedHideInteractable.cs`, `CodexHorrorGhostGlide.cs`, or any Floor 2 lighting/audio logic.
- Floor culler entries for new entities (nurse/patient/spider/torch/gun/meat) are added but the culler's F1/F2 behaviour is not changed.
- `CodexRuntimeSanity` gets new auto-attachments but no removals or reorderings.
- **Verification gate:** before declaring done, diff `Assets/CA3.unity` against `backups/CA3_pre_f3f4_20260601.unity` — any change to F1/F2 sub-trees must have a justification.

---

## 13. WHEN YOU'RE DONE WITH MANUAL WORK — ping me with:

1. **Nurse model file path** (so I can build the prefab pipeline).
2. **List of F4 room names** that should stay locked Phase 1 + the one that's the gun room.
3. **Patient variant per F3 room** — confirm R1/R2/R3/R4/R5 → which `P_Module_DoorRoom_XX`.
4. **Note template image** drop path (so I can wire the fullscreen UI).
5. **Any audio that's missing** from §12.3 — I'll suggest concrete Freesound links if you want.
6. **Anything that broke / surprised** during manual placement — NavMesh holes, mis-scaled models, audio that didn't import, etc.

Once that's in, we'll pick up the build order conversation and start writing scripts.

---

## 14. AS-BUILT STATE (2026-06-16)

Everything below reflects what is actually in the project now. This supersedes the plan above wherever they differ.

### 14.1 Scene layout
- **Floor 4 is now its own scene: `Assets/F4.unity`.** It was split out of `Assets/CA3.unity`. F4 entities (spider, feeding bowl, meat packs, gun/crossbow pickups) live in `F4.unity`. When something "isn't carrying over," it's almost always because it was placed in the wrong one of these two scenes.
- F1–F3 remain in `CA3.unity`.

### 14.2 Floor 4 weapons & items (final)
- **Gun = Floor 3 weapon. Crossbow = Floor 4 weapon.** (Reversed from earlier confusion.)
- **Crossbow** (`CodexCrossbowController` + `CodexArrowProjectile`): HUD-only (crosshair + "loaded" + bolt count + reload bar), left-click fires a **visible flying bolt** that sticks on impact. Spawns on the F4 floor near the lift (was wrongly spawning on the ceiling — fixed by casting down from just above the F4 floor band). Bolt → spider takedown (see §14.4).
- **Two distinct meat models — do not mix them up:**
  - `Assets/Resources/Models/meat_pack.glb` — the **pickup** meat the player collects (`MeatPack_F4_1..4`).
  - `Assets/Resources/Models/Meat.glb` — the **in-bowl** "fed" meat that appears in the bowl.
- **Feeding bowl** (`CodexFeedingBowl`): bring meat, press **E** near the bowl → 3 s feed (code-generated radial ring; do NOT use Unity's `Knob.psd` — it's missing here and froze the feed) → meat appears in the bowl → bowl lures the spider. **The 15 s safe window starts when the spider actually reaches the bowl and bites** (`NotifyEating`), not when you feed.
- **HUD:** carrying meat shows a bold top-left "MEAT PACKS xN (take to the bowl, press E to feed)".
- **Interact hit-zones must be sized in WORLD space.** Models are scaled down (~0.12–0.24), so a local-size collider becomes a sub-5cm speck the interact ray can't hit → no prompt. Bowl/pack/torch hit-zones are all world-sized now.

### 14.3 F4 lighting & doors
- **F4 is bright** (user lit it manually). `CodexFloor4DarkDirector.enableDirector = false` by default so it never blacks out the hand-lit floor. (The original "pitch-black until F3 cleared" idea is abandoned.)
- **Locked F4 doors stay SOLID with a "Locked" prompt** (`HingedDoorInteractable.Locked`), not collider-disabled pass-throughs. `CodexFloor4RoomLock` flips that flag and keeps colliders enabled.

### 14.4 The F4 spider saga — why it ended as a floor chaser

The Floor-4 enemy is `CodexWallCrawlerGhost` on `HorrorSpider_F4` (built from `HorrorSpider.prefab` / `Spider_Crawl.fbx`). Its behavior went through several iterations; this records what worked and what didn't so we don't repeat it.

**Animation (resolved):**
- The spider's character is the original textured `Spider_Crawl` model.
- It plays the new **`spider_crawling.fbx`** clip via **Humanoid retargeting** — BOTH the character and the clip FBX are set to `animationType = Human` with their OWN avatar (`CreateFromThisModel`). Retargeting bridges the bone-path difference (`Armature/mixamorig:Hips` vs `mixamorig:Hips`) that made the plain (Generic) attempt freeze.
- **Lesson:** a Mixamo clip only plays on a model with a matching rig OR via Humanoid retargeting. `CopyFromOther` (copying the character's avatar onto the clip) silently dropped the clip — use `CreateFromThisModel` on the clip instead.
- Always build the spider from `HorrorSpider.prefab` (textured + correct collider), NOT the raw `Spider_Crawl.fbx` (the raw FBX instance came in **white/untextured** and with the wrong collider, which also broke wall adherence).
- `wolf_spider.glb` was a brief experiment (a properly-rigged spider with its own anims) — **unused**, kept in the repo for now.

**The ceiling problem (the big one):**
- The original design wanted the spider to **crawl on walls/ceiling** and only descend to attack/eat. This was implemented as raycast surface-adherence (down-cast to stay glued, forward-cast for inner corners, feeler-cast to wrap outer corners).
- It was **never reliable.** Failure modes we hit, in order: crawled out a window/over a wall-top and **fell out of the building**; got **stuck oscillating at wall edges / doorways**; **clung to door panels**; and — the recurring one — **ate from the ceiling / wouldn't come down.**
- Root cause of "eats from the ceiling": a spider on the *ceiling* has no "down" along its surface, so the crawl-down step couldn't move it; and the floor-snap raycast started *above* the spider (`+up*0.5`), so from the ceiling it hit the ceiling and "landed" right back up top.
- Anti-escape recovery made it worse: it teleported the spider to `player.position + up` (**spawned on top of the player**), and its horizontal player-distance leash could **loop forever** (teleport to spawn → spawn still far from player → teleport again).

**What it is NOW (the compromise that's reliable):**
- `CodexWallCrawlerGhost.groundMode = true` (default) → the spider is a **pure NavMesh hallway chaser**: runs the halls, chases the player, opens unlocked doors, comes to the bowl **on the floor**, eats on the floor. It physically cannot get stuck on walls/ceiling because it never leaves the NavMesh.
- A **hybrid ceiling-stalk** was built (`useCeilingStalk`) — stalk the ceiling, drop only to kill/eat, climb back up — but the ceiling-eating issue resurfaced through the lure path, so **`useCeilingStalk = false` by default.** The ceiling code remains in the file, dormant, behind that one toggle if anyone wants to revisit it.
- Anti-escape (`EnforceBounds`/`RecoverIntoBounds`) now: **skipped entirely in ground mode** (NavMesh contains the spider); in wall mode it only triggers on genuine geometry escape (through the roof / below the floor), recovers to **spawn** (never onto the player), and is debounced to ≤ once/second.
- **Crossbow takedown:** a bolt → `HitByBolt()` → spider **drops to the floor, plays `spider_ded.fbx` (Humanoid, non-looping, held pose) for 30 s, then revives** and resumes hunting. New "Dead" state on `SpiderChar.controller`. It can't chase/lure/kill while downed. Meat remains the longer/safer distraction; the crossbow is the quick temporary takedown.
- **Eating = a pause** (animator `Speed`→0 freezes the crawl pose), not a separate eat clip.

### 14.5 Key reusable lessons (so we stop re-hitting them)
1. **Sketchfab/Mixamo FBX & GLB bake hidden Lights AND Cameras.** Always disable `importLights`/`importCameras`; strip stray `Light`/`Camera` components from instances. (A baked Camera on the dropped torch literally rendered a second viewpoint over the screen; a 1000-intensity baked light lit the whole room.) See memory `feedback_sketchfab_imports`.
2. **World-size interact colliders.** Down-scaled models need their pickup/interact box sized by world dimensions, or the prompt never appears.
3. **Two scenes exist (`CA3.unity` + `F4.unity`).** Place F4 content in `F4.unity`. Editor placement menus auto-save the active scene — run them in **Edit mode**, never Play (Play-mode placement is discarded).
4. **Code-driven AI behavior is independent of the animation clip** — swapping/adding an animation never changes behavior; only the visible motion.
5. **Transform-driven adherence (wall-crawl) is fragile; NavMesh is reliable.** When in doubt for "must always work," prefer NavMesh ground movement.

### 14.6 Editor tooling (all under `Tools/Codex/F34/…`, in `Assets/Editor/CodexF34Diag.cs` + `CodexF34Setup.cs`)
- **Place Feeding Bowl On F4**, **Place Meat Packs On F4**, **Finalize: Remove F3 Test Pickups + Place Gun Near F4 Lift**, **Light: Brighten F4 + Disable Dark Director**.
- **Spider:** Restore My Character + New Crawl (Humanoid), Wire Crossbow Takedown (dead anim), Restore Original Crawl, Use New Crawl, Rebuild From Wolf Spider (experiment), Inspect Spider Models + Anims.
- **Diag:** WHAT IS BLOCKING THE CAMERA, Dump All Pickup Transforms, Find/Kill Rogue Lights, Fix: Disable Light+Camera Import.

### 14.7 Still open / possible polish
- F3 cold-blue lighting tint; slow-elevator note prop placement verification; per-floor kill variations; journal sub-objective lines. None block playability.
- The dormant ceiling-stalk could be revived if the lure-from-ceiling descent is made as bulletproof as the ground path.
