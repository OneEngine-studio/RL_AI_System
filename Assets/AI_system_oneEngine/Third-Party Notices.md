# Third-Party Notices

This package contains no third-party code. Its demo uses one Unity asset:

- `Demo/Art/StarterBot` (Armature.fbx, the idle, walk and run clips) comes from Unity Technologies' Starter Assets,
  Standard Unity Asset Store EULA. Unity lets Asset Store packages include Starter Assets for demonstration only. The
  files are included here unmodified and only drive the demo enemies.

It integrates with these Unity packages, which you install through the Package Manager and which are covered by their
own licences:

- AI Navigation (`com.unity.ai.navigation`): required, Unity Companion License.
- ML-Agents (`com.unity.ml-agents`): optional, Apache License 2.0.
- Inference Engine (`com.unity.ai.inference`): pulled in by ML-Agents, Unity Companion License.
- Input System (`com.unity.inputsystem`): optional, used by the demo player, Unity Companion License.
- Starter Assets (player controller): optional and not included; used only by `Integrations/StarterAssets`.

The trained model in `Demo/Models` was produced for this package with ML-Agents.
