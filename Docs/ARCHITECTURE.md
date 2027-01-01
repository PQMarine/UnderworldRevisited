# How the source is built

The rules for the source of [Underworld Revisited](../README.md): where new code goes, so that the game stays free of
the engine, serves both games and keeps each feature in one place. They hold for every new feature and for every old
one that is taken up again. How to build it all is in [BUILDING.md](BUILDING.md), names and comments are in
[CONTRIBUTING.md](../CONTRIBUTING.md#code).

- [The layers](#the-layers)
- [Out of Unity](#out-of-unity)
- [Both games from the start](#both-games-from-the-start)
- [One home for a feature](#one-home-for-a-feature)
- [A new feature, step by step](#a-new-feature-step-by-step)
- [What the self-check watches](#what-the-self-check-watches)

## The layers

| Layer | Where | Knows |
|---|---|---|
| The core: data, rules, state, texts and what a window shows | `Assets/UWDataImport` | no engine (`noEngineReferences`) |
| The Unity side: pictures, sound output, input devices, drawing | `Assets/UWScripts`, by area | the core and Unity |
| The tools and the self-check | `Tools` | the core alone |

One game in play is one `UWGameSession`. Everything that belongs to a running game hangs on it, and it is handed in,
never looked up.

## Out of Unity

- **The question to ask:** would another front end, or the self-check, need this too? Then it belongs in the core. That
  holds for rules, state, numbers, conditions, the choice and order of what is shown, and the words.
- The Unity side draws what the core has worked out and hands on what the player does. A component has no rule in it and
  no `if` about the story.
- Where the core needs the engine (a picture, a sound, a place in the view) it asks through a port, an interface
  `IUW...Port` declared in the core and filled by the Unity side.
- What happens in the game is noted where it happens, in the core. If a fact is known only on the Unity side, the code
  that knows it is in the wrong layer: move that code, do not report from there.
- Our own data in a save goes through one object that the feature gives and takes (as `UWQuestLogRecord`). The Unity
  side only writes the file.

## Both games from the start

- A feature is planned for Ultima Underworld I **and** II before the first line is written, also when only one of them
  gets it at first. Write down what differs; that list is the seam.
- The shared part names no game: no `isUw2`, no comparison of the game's id, no type ending in `Uw1` or `Uw2`, no
  person, thing or place of one story.
- What differs comes from the game's profile (`IUWGameProfile`):
  - a number or a yes and no: a fact (`Game.Facts`);
  - a table: one class or instance for each game;
  - a step that runs differently: a variant (`IUW...Variant`) or a method the game's class overrides.
- Code of one game stands in a file ending in `Uw1` or `Uw2`, beside the shared one.
- A game that does not have the feature yet says so in its own class (an empty table with a comment why). Nothing is
  left out silently.
- Ultima Underworld II uses the mechanisms of the first game - windows, input, timing - unless a reason is written down.

## One home for a feature

- All files of a feature are in one folder, `Assets/UWDataImport/UWData/<Topic>`.
- It has one way in: one object on the session. What it keeps hangs on that object, not beside it on the session.
- State is held by instances. Static is only what keeps nothing: helper functions and fixed tables.
- No second copy of a rule, and no forwarder left behind when something moves. A convenience calls the rule that is
  already there.

## A new feature, step by step

1. What does the original do, in both games? Where we differ on purpose, a line in [DEVIATIONS.md](DEVIATIONS.md).
2. The seam: what is the same, what differs by game, and what really needs the engine.
3. The core part, with its cases in the self-check.
4. The games' parts behind the profile, both of them.
5. The port and the Unity side: drawing and input alone.
6. The automatic runs that go through it: the smoke test, and the play-through where the story is touched.
7. The texts in the text table, the option with its hint, the changelog.

**An example, the quest log** (`UWData/Quests`): `UWQuestLog` is the one object on the session and holds the lines
shown, the notes and the player's marks. `UWQuest`, `UWQuestFacts` and `UWQuestTable` are shared and know no story.
`UWQuestTableUw1` and `UWQuestFactsUw1` are the first game's tasks and questions, `UWQuestTableUw2` and
`UWQuestFactsUw2` the second's. The
conversations, cutscenes, books and traps report from the core with one call, `UWGameSession.SawLine`. In Unity there
is the help's tab, which draws, and the save's file.

## What the self-check watches

| Group | Rule |
|---|---|
| `GameIds` | no comparison with the game's id outside the readers of the games' files |
| `GameLinks` | a shared file of the core that names a type of one game; today's are recorded, a new one fails |
| `UnityAreas` | which area of the Unity side may use which |
| `PortNames`, `SceneObjects`, `SceneStatics`, `ChangeableStatics`, `SessionStatics`, `CurrentSession` | ports, and no state in statics |
| `UnityTime`, `DeviceReads`, `Determinism` | time, devices and chance only where they belong |
| `Naming`, `Comments`, `NullTests` | names, comments, null |

The recorded links in `Tools/UWSelfCheck/Pins/game-links.txt` are from before the rule. The list may get shorter; a new
line needs a reason.
