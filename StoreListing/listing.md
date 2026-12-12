# Asset Store listing: Tactica: Hybrid Enemy AI (v1.0)

Paste each section into the matching Publisher Portal field. Not part of the package.

## Title
Tactica: Hybrid Enemy AI

## Short description (summary line)
Shooter enemy AI that thinks in tactics: utility AI, behaviour trees, cover queries, squads and optional ML-Agents combat.

## Category
Tools > Behavior AI

## Description
Tactica gives first- and third-person shooters enemies that fight like a team. They take cover, flank, suppress, push a weakened player and change their tactics between fights based on how the player plays.

Every enemy thinks in two layers:
- **Tactics (macro):** utility AI scores tactics, a behaviour tree runs the winner, and an environment query picks the best position from baked cover points.
- **Gunfight (micro):** strafing, aim lead, trigger discipline, crouching and reloading, from a scripted policy or an optional trained ML-Agents model.

**Features**
- 8 tactics: Patrol, Investigate, Engage, Hold Cover, Suppress, Flank, Retreat, Squad Push
- Vision cones (central and peripheral), hearing through walls, memory of the last known position
- One-click cover baking: low and high cover, peek sides, reservations so squadmates never share a spot
- Squads: shared target knowledge, roles (Suppressor, Flanker, Sniper, Rusher), callouts with subtitles
- Player adaptation: counters players who sprint, crouch a lot, or fight at a favourite range, between encounters
- Grenades, dodge rolls, knockback, headshot reactions
- Enemy Archetype ScriptableObjects: tune everything with curves and numbers, no code
- 4 ready archetypes: Grunt, Rusher, Heavy, Sniper
- Live debugger window: tactic scores, blackboard, frame cost
- Works with any player controller through small interfaces; Starter Assets adapter included
- Animator-ready: drives Speed, MoveX/MoveZ, AimPitch, Crouch, Fire, Reload, Hit, Roll, Throw, Dead
- Optional ML-Agents layer with a full training pipeline: training arena, curriculum, evaluation tool, and a step-by-step fine-tuning guide

**Performance**
One manager ticks all enemies. About 0.1 ms per frame for 30 enemies in combat in the editor, with zero garbage per frame.

**Included**
- Showcase and Sandbox demo scenes with a playable demo player and HUD
- Training arena scene and training configuration
- 23-page PDF user guide with inspector screenshots, plus a Markdown manual
- Full C# source

**About the ML model**
The included trained model performs on par with the scripted combat policy; it does not beat it. The scripted policy is the default and needs no ML-Agents. The ML layer is a working pipeline for training policies for your own game.

## Technical details
- Unity 6000.7 or newer
- Requires AI Navigation (com.unity.ai.navigation)
- Optional: ML-Agents 4.x for the trained combat layer; Input System for the demo player
- AI runtime is render-pipeline independent; demo scenes use URP
- Hitscan weapons (projectile support through IWeaponHandler)

## Third-party content
- Demo animations: Universal Animation Library 1 and 2 by Quaternius, CC0 1.0
- Demo enemy body: robot model from Unity Starter Assets (demonstration use)
See "Third-Party Notices.md" in the package.

## AI disclosure (required by the Asset Store)
The source code and documentation of this package were written with the help of an AI coding assistant (Claude by Anthropic), then tested and reviewed by the publisher. The combat model in Demo/Models was trained with Unity ML-Agents reinforcement learning. All images and screenshots are real captures from the Unity Editor and the demo scenes; no generative-AI images are used.

## Media files (this folder)
- icon_160x160.png (icon_512x512.png if a larger one is asked), card_420x280.png, cover_1950x1300.png, social_1200x630.png: marketing images
- screenshot_1..5 (1920x1080): screenshots, in this order
- Check the sizes against the Media tab in the Publisher Portal before uploading.

Shooter enemy AI that thinks in tactics: utility AI, behaviour trees, cover queries, squads and optional ML-Agents combat.
## Category
Tools > Behavior AI
## Description
Tactica gives first- and third-person shooters enemies that fight like a team. They take cover, flank, suppress, push a weakened player and change their tactics between fights based on how the player plays.
Every enemy thinks in two layers:
- **Tactics (macro):** utility AI scores tactics, a behaviour tree runs the winner, and an environment query picks the best position from baked cover points.
- **Gunfight (micro):** strafing, aim lead, trigger discipline, crouching and reloading, from a scripted policy or an optional trained ML-Agents model.
**Features**
- 8 tactics: Patrol, Investigate, Engage, Hold Cover, Suppress, Flank, Retreat, Squad Push
- Vision cones (central and peripheral), hearing through walls, memory of the last known position
- One-click cover baking: low and high cover, peek sides, reservations so squadmates never share a spot
- Squads: shared target knowledge, roles (Suppressor, Flanker, Sniper, Rusher), callouts with subtitles
- Player adaptation: counters players who sprint, crouch a lot, or fight at a favourite range, between encounters
- Grenades, dodge rolls, knockback, headshot reactions
- Enemy Archetype ScriptableObjects: tune everything with curves and numbers, no code
- 4 ready archetypes: Grunt, Rusher, Heavy, Sniper
- Live debugger window: tactic scores, blackboard, frame cost
- Works with any player controller through small interfaces; Starter Assets adapter included
- Animator-ready: drives Speed, MoveX/MoveZ, AimPitch, Crouch, Fire, Reload, Hit, Roll, Throw, Dead
- Optional ML-Agents layer with a full training pipeline: training arena, curriculum, evaluation tool, and a step-by-step fine-tuning guide
**Performance**
One manager ticks all enemies. About 0.1 ms per frame for 30 enemies in combat in the editor, with zero garbage per frame.
**Included**
- Showcase and Sandbox demo scenes with a playable demo player and HUD
- Training arena scene and training configuration
- 23-page PDF user guide with inspector screenshots, plus a Markdown manual
- Full C# source
**About the ML model**
The included trained model performs on par with the scripted combat policy; it does not beat it. The scripted policy is the default and needs no ML-Agents. The ML layer is a working pipeline for training policies for your own game.
## Technical details
- Unity 6000.7 or newer
- Requires AI Navigation (com.unity.ai.navigation)
- Optional: ML-Agents 4.x for the trained combat layer; Input System for the demo player
- AI runtime is render-pipeline independent; demo scenes use URP
- Hitscan weapons (projectile support through IWeaponHandler)
## Third-party content
- Demo animations: Universal Animation Library 1 and 2 by Quaternius, CC0 1.0
- Demo enemy body: robot model from Unity Starter Assets (demonstration use)
See "Third-Party Notices.md" in the package.
## AI disclosure (required by the Asset Store)
The source code and documentation of this package were written with the help of an AI coding assistant (Claude by Anthropic), then tested and reviewed by the publisher. The combat model in Demo/Models was trained with Unity ML-Agents reinforcement learning. All images and screenshots are real captures from the Unity Editor and the demo scenes; no generative-AI images are used.
## Media files (this folder)
- icon_160x160.png (icon_512x512.png if a larger one is asked), card_420x280.png, cover_1950x1300.png, social_1200x630.png: marketing images
- screenshot_1..5 (1920x1080): screenshots, in this order
- Check the sizes against the Media tab in the Publisher Portal before uploading.

## Support
Support email : oneenginedev@gmail.com
