# Hexpunk

A cozy cyberpunk city builder: pick a hex tile, place it where it fits, keep the people happy.

- Play: `./play.sh`
- Build: `Tools/build.sh` (no window; close the Unity editor first). Add `--setup` after changing models, sounds, scene or settings.
- Rules only: `Tools/Sim/sim.sh check` runs the rule checks, `Tools/Sim/sim.sh play 150` lets bots play and prints the balance.
- Pictures and control tests on a hidden screen: `Tools/shots.sh` with steps from `Assets/Game/View/Shots.cs`.
- Models: `Art/blender/kit.py` (command in its header) writes `Assets/Game/Models/kit.fbx`.
- Sounds: `Tools/sound/make.py` (ElevenLabs, uses credits; keeps files that exist). Any `music_*.ogg` in `Resources/Sound` joins the shuffle.

`Assets/Game/Core` holds the rules in plain C# (every balance number is in `Tuning`, City.cs), `Assets/Game/View` the picture,
sound and interface, `Assets/Diorama` the earlier city diorama. Fonts: Gabarito and JetBrains Mono (OFL).
