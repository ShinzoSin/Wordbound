# Wordbound Unity prototype

A small desktop 3D RPG prototype built in C#. The clearing is assembled from Unity primitives when you press Play. The Assets folder is intended for import into a Unity project.

## Open in Unity

1. Extract the ZIP. Open a Unity 2022.3 LTS or Unity 6 3D project. A new 3D project with a blank scene is the simplest setup.
2. Copy the extracted `Assets/Wordbound` folder into your project's `Assets` folder. Wait for Unity to import the scripts.
3. Open a blank scene and choose **GameObject → Wordbound → Add Prototype**. Save the scene if you want to keep it.
4. Press **Play** and focus the Game view. Use a desktop Game view around 960 × 540 or larger.

The code supports the legacy Input Manager and the Input System when enabled in the host project. The prototype uses the scene's main camera if present and positions it above the player.

## Play

| Control | Action |
| --- | --- |
| W, A, S, D | Move |
| Mouse | Aim at the ground or training dummy |
| Left click | Fire a basic projectile shaped by your starter word |
| E | Use the nearest marked object or talk to the beekeeper |
| Q | Open the spell wheel and lock the current aim |
| 1–5 or click | Add a word shown on the wheel |
| Tab | Cycle word pages |
| Enter or Cast | Release a valid spell |
| Escape or Q | Cancel |

- Gather wood at the oak and iron ore at the outcrop. Each can reveal one of two source-specific words on a successful discovery roll.
- Speak to the beekeeper and bring two wood to learn **Honey** and **Swarm**. Gather two more wood for the workbench chair. Walk to the chair and press **E** to sit.
- Use the campfire to learn **Fire**, the throwing range marker to learn **Throw**, and the square-carved stone to learn **Cube**. If one is your starter word, it is already part of every spell.
- Aim at the dummy, open the wheel and append **Cube**, **Fire** and **Throw** as needed to get a thrown cube of fire. **Bounce** characters retain their ricochet behaviour. The order of appended modifiers is flexible.
- The wheel opens with eight seconds. Each successful addition halves what is still on the clock. Confirm before expiry. A basic spell can also be confirmed with the starting word alone.

## Prototype scope

The original 256-word list is bundled unchanged in `Assets/Wordbound/Resources`. Three words are implemented as starters: **Cube**, **Bounce** and **Throw**. The prototype offers a handful of contextual discoveries, all drawn from the bundled vocabulary. Projectile combinations resolve Cube, Bounce, Throw, Fire and Iron. Other learned words can be linked and previewed as incomplete. Fire and Iron are mutually exclusive material choices in this prototype.

The starter word, learned words, resources, quest progress and crafted chair persist through Unity's PlayerPrefs. This is a single local save slot. The dummy and player position reset when Play starts.

The clearing uses placeholder primitive visuals and simple movement. It is designed for an isolated scene while testing the word system.
