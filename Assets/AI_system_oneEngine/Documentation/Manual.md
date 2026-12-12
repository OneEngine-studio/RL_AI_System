# Tactica: Hybrid Enemy AI (v1.0): Manual

Enemy AI for shooters in Unity 6. A **macro layer** decides what to do: utility AI picks a tactic, a behaviour tree runs
it, and an environment query picks the position. A **micro layer** handles the fight itself: strafing, aim lead,
trigger discipline, crouching and reloading. The micro layer is a scripted policy by default, or a trained
ML-Agents policy (`.onnx`) when you install ML-Agents.

Everything is under `Assets/AI_system_oneEngine`. The code lives in the `OneEngine.HybridAI` namespace.

## Requirements
- Unity 6000.7 or newer. Not tested on older Unity 6 versions.
- **Required:** AI Navigation (`com.unity.ai.navigation`).
- **Optional:** ML-Agents 4.x (`com.unity.ml-agents`) for the trained micro layer. Without it, that assembly is skipped
  and every enemy uses the scripted policy.
- **Optional:** Input System, used by the demo player. Without it, the demo falls back to the legacy Input Manager.
- **Render pipeline:** the runtime is pipeline-independent. The demo scenes and materials use URP.

## Quick start
1. Open `Demo/Scenes/Showcase.unity` and press Play. Controls:

   | Key | Action |
   |---|---|
   | WASD | move |
   | mouse | look |
   | Shift | sprint |
   | Ctrl or C | crouch |
   | Space | jump |
   | left mouse | fire |
   | R | reload |
   | Esc | free the cursor |

2. `Demo/Scenes/Sandbox.unity` adds a spawner:

   | Key | Action |
   |---|---|
   | 1–4 | spawn Grunt, Rusher, Heavy or Sniper where you aim |
   | K | remove every spawned enemy |
   | F | toggle scripted-only micro |

3. **Tools > OneEngine > Hybrid AI > Debugger** shows the selected enemy live: tactic scores, squad role, blackboard,
   AI frame cost and active adaptation.

## Adding enemies to your scene
1. Add a **NavMeshSurface** and bake it.
2. **GameObject > OneEngine > Hybrid Enemy** creates a ready enemy. It has a NavMeshAgent, a capsule hitbox, Health,
   a HitscanWeapon, a NavMeshAIController and an AIBrain.
3. Assign an **Enemy Archetype** to the AI Brain. Ready-made ones are in `Demo/Archetypes`.
4. Optional: add patrol points to the AI Brain.
5. For cover, add a **Cover Registry** anywhere in the scene, then run **Tools > OneEngine > Hybrid AI > Bake Cover In
   Scene**. Re-bake whenever the level geometry changes.
6. For squads, put enemies under a GameObject with a **Squad Coordinator**. They join it automatically. Add
   **Callout Subtitles** to show their callouts.

To use your own character model, keep the components and replace the `Body` child with your model. Then:
- Add **Enemy Animator** to the enemy root. It finds the Animator in the children and turns root motion off.
- Set the NavMeshAIController's **Crouch Visual** to the model, or clear it if your controller has a crouch animation.
  Crouching always lowers the hitbox, so shots over a crouched enemy miss.
- In code, `HybridEnemyFactory.Create(position, archetype, material, modelPrefab)` does this for you.
  The demo bot is `Demo/Prefabs/EnemyBot.prefab`.

To use your own locomotion, implement `IAIController` instead of using NavMeshAIController.

### Optional combat components
Add these to the enemy root. The demo bots have both.
- **Hit Reactions:** a single hit that removes at least 25% of max health (a grenade, a sniper round) knocks the body
  back. A hit in the open sometimes triggers a sideways dodge roll (30% chance, 6 s cooldown, never from cover or
  while crouched). Both move the body with `NavMeshAIController.Dash`.
- **Grenade Thrower:** when the target has been out of sight for 1.5–8 s, at 6–22 m, the enemy throws a grenade at
  its last known position to flush it out of cover. It calls "Grenade out!" and marks the landing zone on the DangerMap
  so squadmates keep clear, and it won't throw if a squadmate is inside the blast. The blast does 60 damage, falling
  off over 5 m, and anything solid between the blast and a victim blocks it. The cooldown is 15 s.

The weapon flags hits in the top 0.3 m of a collider as headshots (`DamageInfo.IsHeadshot`).

### Animator parameters
Enemy Animator writes only the parameters your controller has:

| Parameter | Type | Value |
|---|---|---|
| `Speed` | float | ground speed in m/s (walk about 2, run about 5) |
| `MoveX`, `MoveZ` | float | local velocity in m/s, for a directional (2D) blend tree |
| `AimPitch` | float | weapon pitch in degrees, up positive |
| `MotionSpeed` | float | always 1 (Starter Assets controllers) |
| `Grounded` | bool | always true |
| `Crouch` | bool | the AI is crouched behind low cover |
| `Reload` | bool | the weapon is reloading |
| `Fire` | trigger | each shot |
| `Hit` | trigger | took damage and survived |
| `HitHead` | trigger | headshot and survived (falls back to `Hit` when missing) |
| `FullBody` | bool | a roll or knockback owns the body; empty the upper-body layer |
| `Roll`, `Knockback` | trigger | fired by Hit Reactions |
| `Throw` | trigger | fired by Grenade Thrower |
| `Dead` | bool | died; without it the Animator is frozen and the body tips over |

### Animations a full enemy needs
The demo bot (`Demo/Art/Animations/EnemyPistol.controller`) has:
- directional locomotion (idle, walk, jog, sprint; backwards plays walk and jog in reverse)
- crouch idle and walk
- roll, knockback and death
- on an upper-body layer: pistol aim blended from down to up, shoot, reload, chest and head hits, and a grenade throw

All of these are CC0 clips from Quaternius' Universal Animation Library. It has no strafe clips, so it plays the
forward walk while moving sideways, and it carries a pistol rather than a rifle. A full enemy should have humanoid
clips for:
- **Locomotion, rifle held:** idle, walk and run in 8 directions (forward, back, left, right and the diagonals), for
  the `MoveX`/`MoveZ` strafe blend tree. The micro layer strafes and backs off while it keeps aiming.
- **Crouch:** crouch idle plus crouch walk in 8 directions, for low cover.
- **Upper-body aim:** aim poses (or an aim offset blend for pitch), on a masked layer so they work while moving.
- **Fire and reload:** fire recoil (additive) and a reload clip, upper body.
- **Cover:** peek left and right from high cover, and pop up from low cover.
- **Reactions:** hit react front/back/left/right, plus 2–3 death clips or a ragdoll.
- **Optional:** turn in place (90° and 180°), throw a grenade, and a hand signal for squad callouts.

## Connecting your player
Enemies see, hear and shoot anything that implements these interfaces from `Runtime/Interfaces`:
- `ITargetable`: aim point, velocity, look direction, crouched, damageable. Register it with
  `PerceptionSystem.RegisterTarget(this)` in `OnEnable` and unregister it in `OnDisable`.
- `IDamageable`: the built-in `Health` component already implements it.
- `ISoundEmitter` (optional): footsteps and gunshots. Register it with `SoundStimulusBus.Register(this)`.

Two references to copy:
- `Demo/Scripts/DemoPlayer.cs`, a complete minimal player.
- `Integrations/StarterAssets/StarterAssetsPlayerAdapter.cs`, a thin adapter for Unity's Starter Assets first-person
  controller. It compiles only when you add the scripting define `HYBRIDAI_STARTERASSETS`.
  `Integrations/StarterAssets/StarterAssetsDemo.unity` uses it, so that scene needs Starter Assets installed.

To make your player's shots put enemies under pressure, call `DangerMap.ReportShot(origin, end, gameObject)` for each shot.

## Enemy Archetypes
Create one with **Create > OneEngine > Hybrid AI > Enemy Archetype**. Its sections:
- **Movement:** walk, run and strafe speeds, turn rate.
- **Stats:** max health and weapon damage, rate and spread. 0 keeps the component's own value.
- **Combat:** preferred and maximum range; aim error in degrees, which grows with distance and is applied outside the
  micro policy so a trained policy can't learn to remove it; fire cone; leash radius (how far the micro layer may
  strafe around its move goal).
- **Positioning:** environment queries for cover, flanking and retreating. Weights cover protection, line of sight,
  distance, travel cost, flank angle and danger.
- **Squad:** role affinity. A Sniper role needs 0.5 or more.
- **Awareness:** sight, hearing and memory. Tactic timing curves are scaled by `MemorySeconds`.
- **Decision making:** tactic list, inertia and minimum commit time.

### Tactics and utility
Every tactic entry has a weight and a list of considerations. Each consideration maps an input (health, ammo, target
visible, time since seen, cover available, suppression, squad role and so on) through a curve. A tactic's score is
the product of its considerations times its weight, with a compensation factor so that tactics with many
considerations aren't penalised. The best score wins, and the current tactic gets a small inertia bonus.

The available tactics:

| Tactic | What it does |
|---|---|
| Patrol | walks its patrol points or wanders |
| Investigate | goes to check a heard sound or a last-known position |
| Engage | fights from its current position |
| HoldCover | finds protecting cover; peeks and fires |
| Suppress | fires at the target's last known position |
| Flank | moves to a position with an angle on the target |
| Retreat | falls back to distant cover |
| SquadPush | rushes a weakened target |

Several entries for the same tactic are allowed. For example, the defaults add role-specific entries that only score
for the squad member holding that role.

The four demo archetypes:

| Archetype | Character |
|---|---|
| Grunt | balanced rifle |
| Rusher | fast, close range, pushes and flanks |
| Heavy | 250 HP, sustained suppression |
| Sniper | long range, precise, holds cover |

## Squads
The Squad Coordinator:
- shares target knowledge, so one member's sighting updates everyone;
- assigns roles every second (Suppressor, Flanker, Sniper, Rusher), using affinity, health and a bonus for keeping the
  current role;
- prevents two members from taking the same cover;
- pushes when the target's health drops below 40%;
- raises callouts. `SquadCoordinator.CalloutRaised` is a static event; hook it to your voice lines. A **Callout Set**
  asset holds the lines.

## Player adaptation
Add an **Encounter Manager** to the scene, assign your player, and add **Adaptation Rule** assets
(**Create > OneEngine > Hybrid AI > Adaptation Rule**).

How it works:
- An encounter starts when any enemy fights the player. It ends after the player has gone a few seconds with no enemy
  in combat with them.
- During an encounter, the tracker records how often the player sprints and crouches, and how far away they fight.
- When the encounter ends, those numbers are blended into a running average.
- Each rule checks one of those stats against a threshold and multiplies tactic scores. Behaviour never changes
  mid-fight.
- Sample rules are in `Demo/Archetypes/Adaptation`. Counter_Sprinter, for example, raises Suppress and HoldCover
  against players who sprint more than 40% of the time.

## The ML micro layer (optional)
Install ML-Agents, then add **Combat Micro Agent (ML-Agents)** to an enemy and assign a model. With no model and no
trainer connected, it runs the scripted policy through ML-Agents' heuristic path. `AIManager.ForceScripted = true`
switches every enemy to scripted, for low-end settings or debugging.

Observations, actions, rewards and the full training workflow are documented in `Training/README_training.md`.

**Status of the included model.** `Demo/Models/CombatMicro_v2_1M.onnx` matches the scripted policy at the evaluation
difficulty: a 33.5% vs 33.0% win rate, with slightly better accuracy. It does not beat it. Treat the ML layer as a
working pipeline for training your own policies, not as a stronger enemy out of the box. The scripted policy remains
the default.

## Performance
- One manager ticks every enemy; there is no Update per enemy.
- Perception runs at 10 Hz, staggered, with batched raycasts.
- Utility runs at 4 Hz and decisions at 10 Hz.
- Measured in the editor with 30 enemies in combat: about 0.1 ms per frame, with no managed allocations in steady
  state. `Tests/PlayMode/PerformanceBudgetTests` enforces a 2 ms limit and 0 bytes allocated.
- Live numbers: `AIManager.LastTickMilliseconds` and `LastTickAllocatedBytes`, or the profiler marker `HybridAI.Tick`.
- Profile a player build for your own target hardware.

## Known limitations
- The cover bake samples one NavMesh level per column. Stacked floors need separate registries, each limited to an
  area.
- Hitscan weapons only. Projectile weapons need an `IWeaponHandler` that reports a projectile speed, which `AimSolver`
  already uses.
- Player adaptation tracks three statistics. There is no headshot rate and no persistence between sessions. The
  tracker is `[Serializable]`, so `JsonUtility` can save it.
- The demo bot has no strafe animations and shoots with the straight-ahead pistol pose. See
  "Animations a full enemy needs".
- One included ML model. Per-archetype fine-tuning is described in the training guide but no models for it are
  included.
