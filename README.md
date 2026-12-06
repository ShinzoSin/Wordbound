# Wordbound Unity prototype

A small desktop 3D RPG prototype built in C#. The ink-drawn clearing is assembled when you press Play. The Assets folder is intended for import into a Unity project.

## Open in Unity

1. Extract the ZIP. Open a Unity 2022.3 LTS or Unity 6 3D project. A new 3D project with a blank scene is the simplest setup.
2. Copy the extracted `Assets/Wordbound` folder into your project's `Assets` folder. Wait for Unity to import the scripts.
3. Open a blank scene and choose **GameObject → Wordbound → Add Prototype**. Save the scene if you want to keep it.
4. Press **Play** and focus the Game view. In an existing scene that already contains the Wordbound Prototype component, go directly to Play. Use a desktop Game view around 960 × 540 or larger.

The code supports the legacy Input Manager and the Input System when enabled in the host project. The prototype uses the scene's main camera if present and positions it above the player.

## Play

| Control | Action |
| --- | --- |
| W, A, S, D | Move |
| Mouse | Aim at the ground or training dummy |
| Left click | Cast the active spell again, aimed at the cursor |
| E | Read the magic spellbook on the rock to learn a random word |
| Q | Open the spell wheel and lock the current aim |
| 1–5 or click | Add a word shown on the wheel |
| Tab | Next word page (Shift + Tab goes back) |
| Space or Cast | Cast the current combination and make it the active spell |
| Escape or Q | Cancel |

- The magic spellbook on a rock beside the trail is the testing source for words. Press **E** in reach to learn a random word you have not learnt permanently. Repeat to test more combinations.
- Aim at the dummy, open the wheel and append **Cube**, **Fire** and **Throw** as needed to launch a burning cube. Use **B** to choose which known words appear in the casting cloud. The spellbook saves your choices. Use **Tab** to page through the enabled words, then click a word or press its number to add it.
- Try **Chase** to steer a spell towards the dummy, **Freeze** to restrain it on impact, or **Guard** to build a ward. Go near the dummy to test protection and healing. **Build** creates a temporary field that grants ward when approached, and **Trap** restrains the dummy when it is in range.
- The wheel opens with 30 seconds for testing. Each successful addition halves what is still on the clock. Confirm before expiry. The starting word is active when you begin. Confirming a new combination replaces the active spell for the current session. Cancelling or letting the wheel expire keeps the previous spell active.

- **Teleport** blinks to the aim point when cast alone, or moves you to the impact or end point of a combined projectile. Aim at an existing summon with Teleport alone to swap places. **Teleport + Summon** swaps you with the creature as it appears.
- **Lightning** strikes from above the aim point. Add **Arc** to connect the player and target with an electric arc instead.
- An animal word gives the travelling spell that animal?s shape. **Lava + Wolf** launches a lava wolf and **Water + Shark** launches a water shark. Adding **Summon** to an animal spell still launches the animal. **Summon** without an animal calls a familiar. If the chain has several animal words, the last animal supplies the only shape. **Rain + an animal** drops a wide shower of that animal around the aim point. **Swarm + an animal** launches multiple copies of the last animal.

## Prototype scope

All 266 words can be assigned as a starter, discovered during play and used in the spell wheel. The interaction catalogue in `Assets/Wordbound/Resources/Wordbound_Interactions.txt` records each word's discovery site, visual theme, action and strength. Related words can share an underlying action. Shape words use their own geometry, while other words modify spell travel, impact, protection, perception or temporary constructs. Each noun has an ink illustration in the spellbook. For travelling spells, the first shape word supplies the main form and additional shapes appear as layers. Without a shape or animal, the last object, plant or terrain noun supplies the illustration. Element words can colour a form or supply their own drawing when cast on their own.

Each session randomly selects a starter word different from the previous session. Learned words and spellbook filters persist through Unity's PlayerPrefs. This is a single local save slot. The dummy and player position reset when Play starts.

Follow the woodland trail across the creek to the log cabin. Crafting and the beekeeper quest are paused in this testing build.
