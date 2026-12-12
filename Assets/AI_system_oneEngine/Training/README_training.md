# Training the combat micro policy

Training files for the Python trainer. Recorded demonstrations go to `Training/Demos~`: the `~` keeps them out of Unity's importer and out of the package.

## Setup (once)
Python 3.10.12, from the project root:
```
uv venv .venv --python 3.10.12
.venv/Scripts/pip install -r Assets/AI_system_oneEngine/Training/requirements.txt
```

## 1. Record demonstrations (optional, speeds up early training)
1. Open `Demo/Training/TrainingArena.unity` and tick **Record Demonstrations** on the arenas.
2. Press Play. With no model and no trainer connected, the agents run the scripted policy, and every arena writes a
   `ScriptedCombat*.demo` file to `Training/Demos~` (3000 decisions each).
3. Untick the box again. To train without demos, delete the `behavioral_cloning` block in `combat_micro.yaml`.

## 2. Build the training environment
File > Build Profiles: Windows, only `Demo/Training/TrainingArena.unity`, output `Builds/TrainingArena/TrainingArena.exe`.

## 3. Train
```
.venv/Scripts/mlagents-learn Assets/AI_system_oneEngine/Training/combat_micro.yaml --run-id=micro_base ^
    --env=Builds/TrainingArena/TrainingArena.exe --num-envs=4 --no-graphics --time-scale=5
.venv/Scripts/tensorboard --logdir results
```
Watch `Combat/WinRate`, `Combat/Accuracy`, `Combat/DamageTaken` and `Environment/Lesson Number` in TensorBoard.
Keep `--time-scale` at 5 or lower: the AI ticks once per rendered frame, and higher scales make each step too coarse.
Resume a run with `--resume`.

## 4. Use the model
Copy `results/micro_base/CombatMicro.onnx` into the project (for example `Demo/Models/`). Then either:
- add a **Combat Micro Agent** to an enemy, set its Behavior Parameters model and leave Behavior Type on Default, or
- call `CombatMicroAgent.AddTo(enemy, "CombatMicro", model)` from code.

## Fallbacks
- ML-Agents not installed: the `OneEngine.HybridAI.ML` assembly does not compile, and enemies use the scripted policy.
- No model and no trainer: ML-Agents runs `Heuristic()`, which is the scripted policy.
- `AIManager.ForceScripted = true`: every brain skips its RL policy (low-end setting, debugging).

## Archetype fine-tuning
Give each archetype its own behavior name (`CombatMicro_Rusher`, ...) and start from the base run with
`init_path: results/micro_base/CombatMicro`. Override reward weights with environment parameters
`w_damage_dealt`, `w_miss`, `w_damage_taken` and `w_exposure`.
