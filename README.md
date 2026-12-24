# Hexpunk

A cozy cyberpunk city builder. Pick a hex tile, place it where it fits, and grow a neon city whose people need homes, jobs, food, goods, fun, parks and transit. You can't lose, but your city can end up anywhere between dystopia and utopia.

![A neon city at night, with goals on the right and people's posts on the left](Screenshots/9-interface.jpg)

| | |
|---|---|
| ![Streets at night](Screenshots/6-streets.jpg) | ![The city by day](Screenshots/4-day.jpg) |
| ![A huge city from above](Screenshots/8-huge-city.jpg) | ![The Hexfeed](Screenshots/10-feed.jpg) |

## Play

Get it from [Releases](https://github.com/dearlordlt/hexpunk/releases/latest).

- **Linux:** unpack the `.tar.gz` and run `./hexpunk.sh`.
- **Windows:** unpack the `.zip` and run `Hexpunk.exe`. The game is not signed, so Windows may warn you: choose **More info**, then **Run anyway**.
- **Mac (Intel and Apple Silicon, untested):** unpack the `.zip`. The game is not signed, so macOS blocks it at first. Open Terminal, type `xattr -dr com.apple.quarantine ` (with the space), drag `Hexpunk.app` into the window, press Enter, then open the game.

## How it works

- **Tiles:** hold three, place one, draw one. Roads must meet roads and maglev must meet maglev; everything else may differ, but only matching sides grow districts.
- **People** move in when their homes reach what they need, next door or along a road or maglev line. Point at a home district to see what it misses.
- **More tiles** come from goals, new people and perfect fits. Play well and the city never has to end.
- **Factions, upgrades and events** change your cards and your city.
- **Every city is kept.** The title screen lists them all, so a new one never replaces an old one.
- **The Hexfeed** tells you what people really think.

| Control | |
|---|---|
| Left click | Place the tile, press buttons |
| R or right click, Shift+R | Turn the tile, turn it back |
| 1 to 6 | Pick a card |
| WASD or arrows, middle drag | Move |
| Q and E, right drag | Look around |
| Wheel | Zoom |
| L, H, N | District names, hide the interface, next song |
| Esc | Menu |

## Build it yourself

Made with Unity 6000.7.1f1 (URP). Open the folder in Unity and play the scene `Assets/Game/Hexpunk.unity`, or use the scripts, which expect the Flatpak Unity Hub and an editor under `/mnt/saras/Unity/Editors`:

- `Tools/build.sh` builds for Linux without a window. Add `--setup` after changing models, sounds, scene or settings.
- `Tools/release.sh linux`, `windows` or `mac` packs a download. Windows and Mac need their build support modules in Unity.
- `Tools/Sim/sim.sh check` checks the rules without Unity; `sim.sh play 150` lets bots play and prints the balance.
- `Tools/shots.sh` plays a script of steps on a hidden screen and takes pictures.
- `Art/blender/kit.py` makes the models with headless Blender.
- `Tools/sound/make.py` makes the sounds with ElevenLabs (needs your own key and uses credits).

`Assets/Game/Core` holds the rules in plain C# (every balance number is in `Tuning`, in `City.cs`), `Assets/Game/View` the picture, sound and interface, and `Assets/Diorama` the city diorama it grew out of.

## License

[MIT](LICENSE). Fonts and sounds: see [CREDITS](CREDITS.md).
