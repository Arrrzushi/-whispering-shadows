# Floor 1 Ghost Stuck at End of Hall — Incident & Fix

**Date:** 2026-05-28
**Affected:** Floor 1 NoiseHunter ghost (`Demo_Ghost` + `CodexGhostBrain`)
**Severity:** Game-breaking — ghost freezes mid-chase against an invisible wall, kill never triggers.
**Root cause:** Three coupled changes made while building the Floor 2 kid ghost broke Floor 1's pathing.

---

## 1. Symptom

While playtesting Floor 1, the player runs down the main hallway. The ghost gives chase, accelerates, then **stops dead at the end of the hall** as if hitting an invisible wall. It stays frozen there. No kill, no recovery, no patrol resume — the chase state is held but the agent makes no further movement.

Floor 2 (kid ghost) was unaffected and behaving correctly.

---

## 2. Diagnosis Summary

Three changes had been committed to working files between the last "Floor 1 works" state and the bug report:

| File | Line(s) | Change | Effect |
|------|---------|--------|--------|
| `Assets/Editor/NavMeshBakeTool.cs` | 25 | `useGeometry`: `PhysicsColliders` → `RenderMeshes` | NavMesh is now carved from visible mesh geometry, not physical colliders. Any prop/wall whose collider doesn't have a matching render mesh (or is a non-static renderer) is **no longer carved out** of the NavMesh. The ghost gets a "valid" NavMesh path that physically runs through a wall. |
| `Assets/Editor/NavMeshBakeTool.cs` | 28 | `agentRadius`: `0.3f` → `0.1f` | NavMesh is carved for a 10 cm agent. Runtime agents are larger, so they don't actually fit in the "walkable" corners the NavMesh allows. |
| `Assets/Scripts/Codex/CodexGhostBrain.cs` | 69-70 | `agent.radius`: `0.5f` → `0.15f`<br>`obstacleAvoidanceType`: `HighQualityObstacleAvoidance` → `NoObstacleAvoidance` | Floor 1 ghost can no longer steer around dynamic colliders. When the NavMesh path hits a physical obstacle (because of change #1), the agent has no recovery — it simply freezes at the collision. |

These three changes had been made together to help the Floor 2 kid ghost path around new bed colliders. The unintended consequence was that Floor 1's ghost, which was tuned for a 0.5 m radius + obstacle avoidance + collider-based NavMesh, was now running on a fundamentally different navigation environment.

### Why the chase, specifically, hangs forever

`CodexGhostBrain.CheckDoorBlocking()` *does* have a "wall-blocking recovery" branch (`CodexGhostBrain.cs:425`) — but it only fires in `Patrolling` or `Returning` states. During `Chasing`, there is no analogous re-route logic. Combine that with `NoObstacleAvoidance` and the agent has no path-level *or* steering-level escape.

---

## 3. Why Floor 2 Was Unaffected

The kid ghost is a **separate script** (`CodexChildGhost.cs`) and its NavMeshAgent setup at lines 75-77 was never modified:

```csharp
agent.radius = 0.3f;
agent.height = 1.8f;
agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
```

So even with the broken NavMesh bake settings, the kid ghost still had obstacle avoidance to steer around physical blockers — masking the underlying NavMesh problem.

---

## 4. The Fix

### 4.1 `Assets/Editor/NavMeshBakeTool.cs`

Revert the bake geometry source and agent radius to the values that produced the working Floor 1 NavMesh. Keep the new door-by-name disable logic — that part is an improvement over the previous `HingedDoorInteractable`-based lookup (the runtime component isn't present at bake time).

```csharp
// Use physics colliders so walls/props actually block the NavMesh
// (RenderMeshes caused floor-1 ghost to compute paths through walls)
surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

var settings = surface.GetBuildSettings();
settings.agentRadius = 0.3f;
settings.agentHeight = 1.8f;
settings.agentSlope  = 45f;
settings.agentClimb  = 0.4f;
surface.overrideVoxelSize = true;
surface.voxelSize = 0.1f;
```

### 4.2 `Assets/Scripts/Codex/CodexGhostBrain.cs`

Restore the original NavMeshAgent tuning for Floor 1:

```csharp
agent.radius = 0.5f;
agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
```

### 4.3 Re-bake the NavMesh

After the script edits compile in Unity:

1. Focus the Unity window so the assembly reloads.
2. Menu: **Tools → NavMesh → Bake Scene NavMesh**
3. Confirm the console prints:
   `[NavMeshBake] SUCCESS — NavMesh baked with doorways open. Ghosts can pathfind through doors.`

The bake script automatically disables every collider whose Transform name ends in `_Hinge` or starts with `Door` for the duration of the bake, so doorways stay walkable.

---

## 5. Verification Checklist

- [ ] Floor 1: spawn at start, run down the main hall. Ghost should chase and reach you (kill triggers at ≤1.6 m if facing).
- [ ] Floor 1: walk into a closed-door room. Ghost should `LingerAtDoor` (not freeze in the hall).
- [ ] Floor 1: hide in a HideZone. Ghost should give up chase after ~4 s and resume patrol.
- [ ] Floor 2: kid does Counting → Turn → Chase → Bedside-peek loop. No regression.
- [ ] Floor 2: kid walks to a bed, stops ~1.8 m short, looks left-right for ~5.5 s, then moves to next bed. (Bed colliders are NavMesh obstacles again, but the kid's bedside-stop logic at `CodexChildGhost.cs:418-431` keeps it well outside the bed footprint, so this works without any bake-time exclusion.)

---

## 6. If the Kid Ghost Has Trouble Approaching Beds

If, after the rebake, the kid ghost gets stuck approaching a bed (because the bed collider now carves NavMesh too aggressively), the fix is to **extend the door-disable trick in `NavMeshBakeTool.cs` to also temporarily disable bed colliders during bake**. Find beds the same way doors are found — by Transform name pattern (e.g., names starting with `Bed` or having a `CodexBedHideInteractable` component) — disable their colliders, bake, re-enable. Scoped to bake only, so it has no runtime effect on Floor 1.

This was *not* needed at the time of writing because the kid's bedside-stop distance (1.8 m) is comfortably larger than typical bed half-width.

---

## 7. Project Status — What's Complete vs Pending

Snapshot as of this incident. The authoritative source is `CONTEXT.md` at the repo root; this section is for quick "future-me, what state was the project in when this fix landed?" reference.

### 7.1 Cross-floor systems — DONE

| System | File(s) | Status |
|--------|---------|--------|
| Player movement + camera | `Assets/PlayerController.cs` | ✅ Working. Internal rotation tracking — never override `transform.rotation`. |
| Interaction (E key, raycast + sphere-cast r=0.18 d=3.0) | `Assets/Scripts/Interaction/PlayerInteractor.cs` | ✅ Working |
| Runtime bootstrap (adds all missing components on play) | `CodexRuntimeSanity.cs` | ✅ Working, fixes nearClipPlane to 0.03, enables URP post-FX, sets black bg |
| Elevator (4 floors, button gating, armature doors) | `Assets/Scripts/Elevator/*.cs` | ✅ Working, teleports POSITION only |
| Evidence/photo system (5 per floor × 4 = 20 pieces) | `CodexHauntEvent.cs`, `CodexPhotoTarget.cs`, `CodexPhotoObjectiveDirector.cs`, `DecalDemoSpawner.cs` | ✅ Working — decals pre-placed via editor tool, validated via viewport + LOS raycast |
| Floor gating (need 5 evidence to unlock next elevator floor) | `CodexFloorGateSystem.cs` | ✅ Working |
| Camera/photo controller (C or RMB, 30 film, B&W viewfinder, film grain) | `CodexPhotoCameraController.cs` | ✅ Working |
| Kill sequence (jumpscare + "YOU DIED" + R to restart) | `CodexKillSequence.cs` | ✅ Working — single shared sequence (no per-floor variants yet) |
| Hide system (`E` in HideZone or under bed; ghosts lose interest after ~4s) | `CodexHideZone.cs`, `CodexPlayerHide.cs`, `CodexBedHideInteractable.cs` | ✅ Working |
| Player stance (Left Ctrl crouch — reduces detection) | `CodexPlayerStance.cs` | ✅ Working |
| Noise system (global event bus for sounds that draw Floor 1 ghost) | `CodexNoiseSystem.cs` | ✅ Working |
| Journal UI (TAB overlay — floor progress, keys, objectives) | `CodexJournalUI.cs` | ✅ Working |
| Floor lighting director | `CodexFloorDirector.cs` | ⚠️ Partial — only Floor 2 (red) + Floor 3 (flicker) implemented; Floors 1 & 4 still on scene defaults |
| NavMesh bake (Tools → NavMesh → Bake Scene NavMesh) | `Assets/Editor/NavMeshBakeTool.cs` | ✅ Working (post-fix) — PhysicsColliders + 0.3 m agent radius + door-by-name disable |
| Terrace helicopter escape (3-step ignition: Fuel→Battery→Ignition, 3.5 s each) | `CodexTerraceEscape.cs` | ✅ Code exists for Floor 4 outro |
| Floor 3 crossbow weapon | `CodexCrossbowController.cs` | ✅ Code exists |

### 7.2 Per-floor status

| Floor | Lift Y | Y-range | Ghost | Lighting | Evidence | Verdict |
|-------|--------|---------|-------|----------|----------|---------|
| **1 — "The Presence"** | -8.82 | `Y < -7` | ✅ `horror_ghost.fbx` + `CodexHorrorGhostGlide` (rigless bob) + `CodexGhostBrain` NoiseHunter behavior. Speeds 2.0/3.8. Sound-driven detection, reacts to doors, has `LingeringAtDoor` state, gives up chase after hide. | ⚠️ Scene defaults only (should be warm amber dim — pending) | ✅ 5 evidence placed | **Polished, working** |
| **2 — "Mind Games"** | -5.94 | `-7 ≤ Y < -4` | ✅ `HorrorKid_Floor2` + `horror_kid.fbx` (Mixamo humanoid rig, scale 0.65) + `CodexChildGhost`. Hide-and-seek state machine (Counting→Turning→Chasing→CheckingBed→Returning + Stunned via photo). Demo_Ghost (2) **disabled, not deleted**, so a revert is one toggle away. | ✅ Red tint (1.0, 0.15, 0.15), intensity ≥ 1.6, shadows off on non-directional | ✅ 5 evidence placed | **Polished, working — most feature-rich floor** |
| **3 — "The Stalker"** | -3.01 | `-4 ≤ Y < -1` | ⚠️ Currently reuses `horror_ghost.fbx` in CloseRangeStalker mode (3 m sight + LOS required). Wants a distinct **shadow figure** — dark, semi-transparent stalker model. | ⚠️ Flicker DONE (`CodexLightFlicker`, Perlin × sine, 25-115% intensity at 18× speed). Cold blue tint MISSING. | ✅ 5 evidence placed | **Functional, needs distinct character + blue tint** |
| **4 — "The Terrace"** | 0.06 | `Y > -1` | ⚠️ Currently reuses `horror_ghost.fbx` in Aggressive mode (teleports behind player when not looked at, 8-15 s cooldown). Wants a distinct aggressive entity (crawler/wraith). | ⚠️ No near-darkness pass yet — player should rely on flashlight + chopper spotlight only | ✅ 5 evidence placed | **Code exists, needs distinct character + darkness pass** |

### 7.3 Outstanding work (priority order from `CONTEXT.md §13`)

1. **Floor 3 shadow-figure ghost** — dark/translucent stalker variant
2. **Floor 4 aggressive entity** — crawler/wraith (could reuse `horror_kid.fbx` + `anim_crawl.fbx`)
3. **Floor 1 lighting** — warm amber dim applied at runtime
4. **Floor 3 lighting** — add cold-blue tint to existing flicker
5. **Floor 4 lighting** — near-total darkness, flashlight + chopper spotlight only
6. **Per-floor kill variations** — currently all share `CodexKillSequence`
7. **Main menu**, multiple endings, sanity meter

---

## 8. Floor 2 Deep Dive — The Kid Ghost

This is the floor in the most polished state, and the one that triggered the Floor 1 incident. Documenting in full so future-me can reproduce or extend without re-reverse-engineering anything.

### 8.1 What you experience playing it

You step out of the lift on Floor 2 into a red-lit corridor. Somewhere on this floor, a child is **facing a wall, counting out loud on a loop**. If you look at the kid (camera frustum + line-of-sight within 20 m), they freeze for a beat, then **slowly turn around with a scream** and **sprint at you at 5.5 m/s**. You can outrun them only briefly — chase ends one of three ways:

- They touch you (≤ 1.6 m) → kill.
- You **hide in a HideZone or under a bed** → they stop, **start walking from bed to bed** in the nearby area (15 m radius), stopping ~1.8 m away from each bed, looking left and right for ~5.5 s while scanning under it. If you're under the bed they're currently inspecting, they kill you when they look down. If you stay hidden long enough (8 s total give-up), they walk back to spawn, turn to the wall, and resume counting.
- You **photograph them** while the camera is aimed at them → they stun for 4 s (cry sound), then return to spawn and resume counting.

The kid is **weak to your camera**: while you're aiming the camera at them, their speed drops to 10% (`cameraSlowMultiplier = 0.1f`), so the camera is both your evidence tool and a defensive tool against them.

### 8.2 Files involved

| Purpose | File |
|---------|------|
| Runtime AI / state machine | `Assets/Scripts/Codex/CodexChildGhost.cs` |
| Bed hide spot (player interactable, E to hide) | `Assets/Scripts/Codex/CodexBedHideInteractable.cs` |
| Editor build pipeline (5-step setup menu) | `Assets/Editor/CodexChildGhostSetup.cs` |
| Floor 2 red lighting | `Assets/Scripts/Codex/CodexFloorDirector.cs` (`ApplyLighting()` Floor 2 branch) |
| Fear effects (LateUpdate blur/shake near kid) | `Assets/Scripts/Codex/CodexFearEffects.cs` |
| Animator | `Assets/Prefabs/HorrorKid.controller` |
| Prefab | `Assets/Prefabs/HorrorKid.prefab` |
| Model | `Assets/Resources/Models/Mixamo/horror_kid.fbx` |
| Animations | `Assets/Resources/Models/Mixamo/anim_run.fbx`, `anim_turn.fbx`, `anim_crawl.fbx`, `anim_crawl_stand.fbx` |
| Audio | `Resources/Audio/Scares/kid_counting`, `kid_footsteps`, `kid_scream`, `kid_cry` (each with fallback to generic scares) |

### 8.3 The 6-state machine (`CodexChildGhost.State`)

```
                  Player looks at kid
        Counting ─────────────────► Turning ──(1.3s turn anim)──► Chasing
           ▲                                                         │
           │ (timer 0)                                               │
           │                                                         ├──► player ≤ 1.6m, not hidden ──► KILL
           │                                                         │
           │                                                         ├──► player hides + had LOS ──► CheckingBed
           │                                                         │                                  │
           │                                                         │                                  ├── walk to bed (stop 1.8m short)
           │                                                         │                                  ├── stand at bedside, look L/R ±55° for 5.5s
           │                                                         │                                  ├── at t≈2.5s: if player within 3m of THIS bed → KILL
           │                                                         │                                  └── else: next bed
           │                                                         │
           │                                                         └──► player out of range (1.5× see) OR hidden 8s ──► Returning
           │                                                                                                                  │
           │                                                                                                                  │
           └──────────────────  (arrives at spawn) ◄──────────────────────────────────────────────────────────────────────────┘

  Any state with `IsCameraAimedAtMe()` + photo taken (except Counting/Stunned) ─► Stunned (4s) ─► Returning
```

State enum order in code: `Counting, Turning, Chasing, Stunned, CheckingBed, Returning`.

### 8.4 Tuning constants (current values in `CodexChildGhost.cs:11-26`)

| Constant | Value | Meaning |
|----------|-------|---------|
| `seeDistance` | 20 m | Max distance for kid to register that player is looking at them, and for chase to break |
| `frustumDot` | 0.35 | Dot-product threshold for "player camera is aimed at kid" (≈ within a ~70° cone) |
| `killDistance` | 1.6 m | Touch range that triggers `CodexKillSequence` |
| `giveUpSeconds` | 8 s | How long kid stays in Chasing while player is hidden before going Returning |
| `walkSpeed` | 1.8 m/s | Counting (idle) + Returning + bedside approach |
| `chaseSpeed` | 5.5 m/s | Chase — faster than player run, so you can't outpace forever |
| `turnDuration` | 1.3 s | Length of the dramatic turn-around before chase starts |
| `cameraSlowMultiplier` | 0.1 | When camera is aimed at kid, multiply their speed by this (10%) |
| `stunDuration` | 4 s | Stunned state length after being photographed |
| `bedCheckRadius` | 15 m | Radius scanned for `CodexBedHideInteractable` when entering CheckingBed |

### 8.5 NavMesh setup (the relevant bits — this is what the Floor 1 incident touched)

`CodexChildGhost.cs:72-78`:

```csharp
agent.speed = walkSpeed;
agent.angularSpeed = 360f;
agent.acceleration = 12f;
agent.radius = 0.3f;          // matches the post-fix NavMesh bake agentRadius
agent.height = 1.8f;
agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
agent.autoBraking = false;
```

This file was **never edited during the Floor 1 incident** — that's why Floor 2 kept working even while Floor 1 was broken.

### 8.6 Hybrid NavMesh / direct-movement (`MoveTo`, lines 203-252)

This is the kid ghost's defining trick. Plain `NavMeshAgent.SetDestination` isn't enough because:

- A bed has a collider, so a strict NavMesh might carve a gap around it that the agent can't fit through.
- The kid sometimes needs to push through a closed door (which has a physical collider during gameplay even though it was disabled at bake time).

So `MoveTo(target, speed)` does:

1. **Try NavMesh first.** If `agent.isOnNavMesh` and a path exists, let the agent drive.
2. **If no NavMesh path** → fall back to direct movement: ray-cast 0.5 m forward.
   - If the ray hits a **HingedDoorInteractable** → call `door.Toggle()` to open it, then move.
   - If the ray hits a **wall** → project movement vector onto the wall surface (slide).
   - Otherwise → step forward.
3. Sync agent position via `agent.Warp(newPos)` so NavMesh and transform don't fight.

The Floor 1 ghost (`CodexGhostBrain`) does **not** have this fallback — it relies purely on NavMesh, which is why the broken NavMesh bake hit it so hard.

### 8.7 Camera weakness — chain of effects

When `IsCameraAimedAtMe()` returns true (camera mode active + within 20 m + frustum dot > 0.35):

- **Speed:** multiplied by 0.1 in `TickChasing` (`CodexChildGhost.cs:366`).
- **Photo:** if a photo is taken (`OnPhotoTaken` event from `CodexPhotoCameraController.OnPhotoTakenGlobal`) → enters `Stunned` for 4 s, then `Returning`.
- The kid is **immune to photo-stun during `Counting` and `Stunned`** themselves (line 280) — you can't preemptively stun them and you can't re-stun a stunned kid.

### 8.8 Hide-and-seek bed inspection — `TickCheckingBed`

Triggered when, during chase, the player goes from "not hidden" → "hidden" while the kid has line of sight (line 340). The kid:

1. Calls `GatherNearbyBeds()` — scans `bedCheckRadius` (15 m) for `CodexBedHideInteractable` components, sorts by distance.
2. For each bed in turn:
   - Walks toward a stop position 1.8 m short of the bed.
   - When within 0.4 m of that stop position, sets `atBedside = true`, `bedLookTimer = 5.5f`, `StopMoving()`.
   - For 5.5 s: ping-pongs head left/right via `Mathf.Sin(bedLookTimer * 1.8f) * 55°`, slerps rotation toward that.
   - At `bedLookTimer ≤ 2.5 && > 2.3` (the midpoint look-down moment): if `playerHide.IsHidden && distance(player, bed) < 3 m` → KILL.
   - At `bedLookTimer ≤ 0`: `atBedside = false`, `currentBedIndex++`.
3. When out of beds → `Returning`.

This is intentionally a "kill window" rather than continuous — the player has a fair chance to hold their breath through a few bedside inspections.

### 8.9 Per-floor isolation guardrails

These are the bits that keep the kid from interfering with other floors and vice versa:

- **`differentFloor` gate** (`CodexChildGhost.cs:164`): if `|player.Y − kid.Y| > 2.0`, the kid mutes its audio and short-circuits all behavior. So when you're on Floor 1, the Floor 2 kid is effectively asleep.
- **Same-floor warp restriction** (`CodexChildGhost.cs:131`): when warping to NavMesh at startup, only accept the sample if its Y is within 1.5 m. Prevents the kid from teleporting down to Floor 1's NavMesh on first frame.
- **Separate brain script**: kid uses `CodexChildGhost`, other floors use `CodexGhostBrain` — no shared NavMeshAgent tuning. This is why the Floor 1 incident's agent-radius changes had zero effect on the kid.

### 8.10 Editor setup pipeline

`Tools → Codex → Horror Kid → 1..5` in `Assets/Editor/CodexChildGhostSetup.cs` runs the kid through:

1. Build/refresh the `HorrorKid.prefab` from `horror_kid.fbx`.
2. Generate the `HorrorKid.controller` AnimatorController with **Speed (float)** and **Turn (trigger)** parameters.
3. Wire imported animations (`anim_run`, `anim_turn`) into Idle/Run/Turn states.
4. Place the prefab in the scene at the Floor 2 ghost spawn (and disable the old `Demo_Ghost (2)`).
5. Audit the result via `Tools → Codex → Horror Kid → Audit Ghosts In Scene`.

Beds in the scene must have `CodexBedHideInteractable` for the kid's bed-check radius scan to find them, and for the player to hide under them with E.

### 8.11 Why the bed colliders didn't have to be excluded from the NavMesh bake

This was the actual decision point during the Floor 1 fix. The post-fix bake uses `PhysicsColliders`, which means bed colliders are now NavMesh obstacles again. That's fine because:

- The kid's bedside-stop logic (`CodexChildGhost.cs:418-431`) stops it **1.8 m short** of the bed centre. Typical bed half-width is well under 1.8 m, so the kid never tries to enter the bed footprint.
- The look-down kill check uses player-to-bed-position distance (3 m), not kid-to-player distance, so the kid doesn't need to physically reach the bed to detect a hidden player.

If a future bed is large enough that 1.8 m bedside-stop puts the kid inside its NavMesh-carved footprint, the escape hatch in §6 (extend the door-disable pattern to beds) is the fix.

---

## 9. Lessons / Guard-rails

- **Per-floor ghost code is per-floor.** Never tune `CodexGhostBrain.cs` (Floor 1/3/4) to fix a Floor 2 problem — Floor 2 is `CodexChildGhost.cs`, a separate script. The two were intentionally split for exactly this reason.
- **NavMesh bake settings are global.** Any change to `NavMeshBakeTool.cs` affects every floor simultaneously. Before changing bake source (`PhysicsColliders` vs `RenderMeshes`) or agent radius, audit every existing ghost's agent radius and steering settings for compatibility.
- **`NoObstacleAvoidance` is a footgun for chase AI.** Without obstacle avoidance, any physical collider that isn't in the NavMesh becomes a permanent trap. If you ever want it off, also add chase-state wall-recovery logic (currently only `Patrolling`/`Returning` recover, see `CodexGhostBrain.CheckDoorBlocking()` line 425).
- **The bake script's door-disable pattern is the right shape** for any "this object has a collider for runtime but must not block NavMesh" problem (doors, beds, hide-spots, breakable furniture). Extend it by name pattern or component lookup rather than changing the global `useGeometry` source.
