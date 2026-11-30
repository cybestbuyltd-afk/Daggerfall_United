# Daggerfall United

Daggerfall United is an enhanced version of [Daggerfall Unity](https://github.com/Interkarma/daggerfall-unity). The same game, with mods built into the core instead of installed one by one. We keep folding more in, including mods of our own, and each one can be turned on or off from the launcher.

The program still calls itself Daggerfall Unity, so saves, settings, and the game files stay in the folder you already use.

![Winter wilderness under the live sky, outside Gothway Garden](docs/images/world.png)

## What is already in the game

The game opens on its own start screen. **Play** starts the game; the settings are sorted into **Gameplay settings**, **Controls & hotkeys**, and **Audio & video**; **Mod manager** lists the mods you installed yourself.

![The Daggerfall United start screen](docs/images/start-screen.png)

![The settings window: pages on the left, one setting per line](docs/images/settings.png)

Everything built into the game is under **Built-in add-ons**. Every add-on has its own page and is on by default.

![Built-in add-ons, with the core add-ons listed](docs/images/additionals.png)

### NPC Minds

Townsfolk can hold a real conversation, and the town keeps living while you are away: work, rumours, gifts, companions, and the society between visits. Nothing extra to install. Copy your OpenRouter or OpenAI key, then use **Replace key from clipboard** on its page. The key stays on your computer. In game, **G** talks and **F10** opens the rest of the settings.

![The NPC Minds page](docs/images/npc-minds.png)

### NPC Voices

People speak with offline neural voices (Piper), on a monitor and in a headset. Hold **Tab**, the middle mouse button, or the off-hand trigger in VR, speak, and let go. On the HUD, Tab while you face someone opens the talk first.

![The NPC Voices page](docs/images/npc-voices.png)

### Live sky

The sky is drawn live — clouds, haze, stars, and the hills and woods on the horizon — in the colours of Daggerfall's own sky. A headset always uses it. On a monitor it is on by default and can be switched off for the classic painted sky. The change applies at once.

![The Live Sky page](docs/images/live-sky.png)

### Virtual reality

OpenVR play with a body dressed in the art of what you have equipped, weapon and body collision, and a render-scale slider. SteamVR starts only when VR is enabled. Classic VR keeps the game screen in front of you. Immersive VR uses 3D weapons and a wrist display. Hold both thumbsticks to switch.

### Hotkey Bar

[Macadaynu](https://www.nexusmods.com/daggerfallunity/mods/202)'s Hotkey Bar is built in. Keys **1** to **9** use a slot. Open the inventory or the spell book, point at an item or highlight a spell, and press a number to assign it. Hold **Shift** with the number for a shield or a left-hand weapon. Press **0** for position and the rest of its settings. Size, slot count, rows, and the framed slot pictures are on its add-on page.

![The Hotkey Bar page](docs/images/hotkey-bar.png)

![The nine slots along the bottom of the screen](docs/images/hotkeys-in-game.png)

### Custom Class Library

**Saved Classes...** on the class list, and a prompt to keep a class you just made. The classes are stored as JSON next to your saves.

### Stat Roll Helper

On the attribute screen: total, best, and an automatic roll toward a target you set. On the skills screen: reroll and minimum roll.

### DREAM, in two styles

When the DREAM packs are present, **DREAM** under Built-in add-ons turns that art and sound on, and **Style** picks between **Remaster** (high resolution) and **90s** (the same art as pixel art close to the original game). The options of the paper doll backgrounds are on the same page.

![The DREAM page: on or off, and the style](docs/images/dream.png)

### Enemy Expansion

**Daggerfall Enemy Expansion** adds fifty new enemies to dungeons and the wilds. Its page turns it on or off, picks between the mod's own pictures and the DREAM art for them, and opens the mod's settings.

![The Enemy Expansion page](docs/images/enemy-expansion.png)

![A Skeletal Soldier, one of the new enemies, in Gothway Garden](docs/images/new-enemy.png)

### Expanded Textures

**Daggerfall Expanded Textures** gives buildings and interiors more variety by region and climate, with or without its DREAM art.

![The Expanded Textures page](docs/images/expanded-textures.png)

### Real Grass

**Real Grass** puts grass, flowers and water plants on the ground outdoors. They follow the climate and the season. Its page turns it on or off and opens the mod's own settings: style, density, colours and how far the grass is drawn. The default draws grass with the grass shader, which stays still in VR; the billboard option turns to face the camera.

![The Real Grass page](docs/images/real-grass.png)

These are other people's mods, loaded by the game itself from their own folders and in the load order their authors give. Their files are not part of this repository.

## More is on the way

The Built-in add-ons list is the place new work shows up. Further mods will be compiled into this same game, both community mods and ones we write, each with its own page. An installed `.dfmod` of the same name still wins, so a newer copy from Nexus is the one that runs.

## Credits

**The Elder Scrolls II: Daggerfall** is a game by Bethesda Softworks. Daggerfall United does not include its files. You need your own copy (the free release on [Steam](https://store.steampowered.com/app/1812390/The_Elder_Scrolls_II_Daggerfall/) is enough).

**Daggerfall Unity** is the open-source recreation this project is built on, by [Gavin Clayton (Interkarma)](https://github.com/Interkarma) and the contributors of [Daggerfall Workshop](http://www.dfworkshop.net/). It is released under the MIT license. The fixes, the mod support, and the engine this enhanced version stands on are their work. Follow the original project at [github.com/Interkarma/daggerfall-unity](https://github.com/Interkarma/daggerfall-unity).

**The modders.** Almost everything extra in Daggerfall Unity exists because people publish mods. This build thanks that community, and names the work already folded in:

- Hotkey Bar by Macadaynu
- Custom Class Library and Stat Roll Helper, community mods now part of the core
- DREAM and DREAM 90s, the Daggerfall Remaster Enchanted Art Mod, by King of Worms
- Daggerfall Enemy Expansion by Kamer and Kab, with DREAM art by King of Worms
- Daggerfall Expanded Textures by Ninelan-Ruinar, with DREAM art by King of Worms and Zoran
- Real Grass by Uncanny_Valley and TheLacus
- Everyone else on the [Nexus](https://www.nexusmods.com/daggerfallunity) whose mods this version will keep taking in

NPC Minds, NPC Voices, the VR body, the live sky, and the start screen and settings window are our own additions on top of that foundation.

## Play and build

Point the game at a DOS Daggerfall install the first time it starts. Build notes for this source tree are in [SETUP_BUILD.md](SETUP_BUILD.md). Unity **2019.4.40f1**. The two large voice models (whisper and Piper) are stored with Git LFS.

## License

Source code is MIT, copyright 2009–2023 Daggerfall Workshop. See [LICENSE](LICENSE). Daggerfall's own assets stay Bethesda's, and DREAM, Enemy Expansion, Expanded Textures and Real Grass stay with their authors.
