# Third-Party Notices

This package contains no third-party code. Its demo uses two third-party assets:

- `Demo/Art/StarterBot/Armature.fbx` (the robot model) comes from Unity Technologies' Starter Assets, Standard Unity
  Asset Store EULA. Unity lets Asset Store packages include Starter Assets for demonstration only. The model is
  included unmodified and is only the demo enemies' body.
- `Demo/Art/Animations/*.anim` (locomotion, crouch, roll, pistol, throw, hit, knockback and death clips) come from the
  Universal Animation Library and Universal Animation Library 2 by Quaternius (https://quaternius.com), CC0 1.0 Universal (public domain,
  https://creativecommons.org/publicdomain/zero/1.0/). The clips were extracted from the FBX with their root motion
  baked into the pose.

It integrates with these Unity packages, which you install through the Package Manager and which are covered by their
own licences:

- AI Navigation (`com.unity.ai.navigation`): required, Unity Companion License.
- ML-Agents (`com.unity.ml-agents`): optional, Apache License 2.0.
- Inference Engine (`com.unity.ai.inference`): pulled in by ML-Agents, Unity Companion License.
- Input System (`com.unity.inputsystem`): optional, used by the demo player, Unity Companion License.
- Starter Assets (player controller): optional and not included; used only by `Integrations/StarterAssets`.

The trained model in `Demo/Models` was produced for this package with ML-Agents.
