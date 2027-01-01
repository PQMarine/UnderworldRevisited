# Changelog

What changed from release to release, in the player's terms. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Releases up to 0.7.0 are described on
the [releases page](https://github.com/PQMarine/UnderworldRevisited/releases).

"Closer to the original" lists rules that now behave as the original game does, checked
against its code and, where noted, by playing the original. The deliberate exceptions are in
[Docs/DEVIATIONS.md](Docs/DEVIATIONS.md).

## [Unreleased]

## [0.34.0] - 2027-01-02

### Added

- A quest log in the help, switched on with "Quest log in the help" in the Gameplay window, off by default. It shows the tasks you have heard of, in the words you were told, and which are done or no longer possible. You can write a note to each task, and tick off those the game cannot tell are done. A warning appears when the game can no longer be won. In an older save the tasks the game knows are done are listed too, mostly without the lines. Both games.

### Closer to the original

- Ultima Underworld II, classic scheme: F1 to F6 are the original's: fight, use, get, talk, look, options. F6 also closes the options. Keys you have changed stay. The modern scheme keeps F1 for the game menu.
- Classic scheme: in a conversation the answered "Move how many?" stands for a moment before the answers come back, and a key ends a text shown there as a click does. Both games.
- Ultima Underworld: the hand on the weapon has your character's skin colour.
- Creatures that go home after a night or when you leave a level do so only where they have room. Both games.

### Fixed

- Ultima Underworld II: a goblin guard you have bribed no longer turns hostile, and Relk's head no longer counts as the death of the spy beneath the castle.
- Ultima Underworld II, bugs of the original: a conversation with Felix no longer gets stuck in one line, he gives his reward also when Freemis was dead before he asked for it, and Killorn Keep falls only when both brain creatures are dead.
- Ultima Underworld, a bug of the original: Ranthru takes his book, not the first thing you offer.
- Ultima Underworld II: F switches the font over the open map too.
- Modern scheme: a click on a flask no longer acts on the world behind it, and the click that ends a text in a conversation no longer marks a trade slot. Both games.

## [0.33.0] - 2026-12-31

### Added

- Ultima Underworld, modern scheme: a Rune of Warding you have laid glows on the floor until a creature sets it off. "Show laid Runes of Warding" in the Gameplay window switches it, on by default.
- Ultima Underworld II: tracking, with F9 or the button in the modern scheme's character panel.

### Closer to the original

- Using, looking at, taking and putting down things follow the original's routines. Both games.
- Missiles, shots and throws start where the player stands and need a free place among the level's moving objects. In the classic scheme screen shake and swimming no longer move the aim. Both games.
- Questions hold the game until the button that answered is let go. Partway through an action the command icons do nothing, and options and saving are refused. Both games.
- Conversations: pauses, [MORE], text colours, typed answers and the trade slots work as in the original. Both games.
- Classic scheme: many details of the mouse buttons, waiting spells, things in use, dragging and the panels. Both games.
- A thing on the pointer always falls near the player at a death. The fight music goes on or ends as in the original when the weapon is put away. Both games.
- Ultima Underworld: Armageddon is noted in the saved game, the bones of a player who dies in the air fall to the floor, and the gargoyle's eyes move in steps after a hit.
- Ultima Underworld II: what the light does not reach can be neither used nor taken, long look texts wait with [MORE], and a container cannot be traded.

### Fixed

- Bugs of the original, with "Fix bugs of the original" on: a gift is no longer lost when you hold something on the pointer (both games), a Rune of Warding cast at a wall no longer lies inside it (Ultima Underworld), the delgnigzator and Altara's rod can no longer be destroyed, and waking from the Ethereal Void puts you back on the bridge you slept on (Ultima Underworld II).
- Remastered: the Ethereal Void is drawn bright in full colour. It was dark without a light. Both games.
- General MIDI music: Ultima Underworld II plays with all its instruments, and the levels match the MT-32 in both games.
- Ultima Underworld, classic scheme: dying with a thing on the pointer no longer leaves it stuck there.
- Ultima Underworld II, modern scheme: shots, spells and wands go through the crosshair with every layout, and the final death's sequence plays in the middle of the screen.
- Ultima Underworld: a save without a readable PLAYER.DAT is refused. It started and ran into the ending.
- Main menu: switching from Ultima Underworld II back to Ultima Underworld starts its own music.
- Debug tools: a jump to a tile without room turns noclip on, it killed the player. Typing no longer triggers the noclip keys.

### Changed

- Ultima Underworld II, modern scheme: keys, menus and the gamepad behave as in Ultima Underworld.
- Modern scheme: where windows overlap, only the topmost takes the click and the mouse wheel. Both games.
- Escape closes the map in every scheme of both games. In Ultima Underworld II, M opens it only with a map in the pack, and Ctrl+O is gone.
- Controls window: the button or key pressed as the new binding no longer operates the window as well.
- "Remove exploits of the original" also keeps a thing held on the pointer out of Ultima Underworld II's Ethereal Void.
- The code cleanup is finished: the rules of both games run once in an engine-free core that also plays without Unity. For forks and mods with code of their own: nearly all names, folders and namespaces are new, and the game's assembly is `UnderworldRevisited.dll`.

## [0.32.0] - 2026-12-16

### Added

- Quick save and quick load, in both games and both control schemes. They have no keys of their own. Give each a key or a gamepad button in the Controls window. The quick save goes into a fifth slot, the folder SAVE5 beside the original's four, and shows in no list of saved games. It is refused where saving from the options is refused. The quick load loads at once without asking, in the game and in the main menu. Steam Cloud does not sync the quick save.

### Closer to the original

- A melee attack lands at the same moment of the swing for every weapon and attack kind. Thrusts used to land a frame later than slashes.
- Holding an attack charges in the original's steps, about 13 per cent faster than before, in both games.
- Only holding a charged melee attack makes noise. Winding up, and aiming a bow or a sling, are quiet.
- The weapon's swing moves in the original's steps, one each eighth of a second of game time. In Ultima Underworld the swing is about 6 per cent faster than before, no longer depends on the frame rate, and its pictures follow the original's steps (it went a step past the hold and past the last picture). In Ultima Underworld II the first step waits for the clock's next eighth like the others. Both games.
- Ultima Underworld: whether an attack shoots or strikes is decided when the button goes down, as in the original. A weapon swapped during the swing no longer changes it, and a shot that cannot be made no longer turns into a melee strike. The strike's noise comes when it lands, not when the button is let go.
- Ultima Underworld II: conversations and bartering notice a drawn weapon, as in the original. They took every weapon as put away. In Ultima Underworld a weapon that is being sheathed already counts as put away.
- Whether magic works on the player's square, where Roaming Sight starts, and how far the player reaches to use or take a thing or to aim a target spell are measured from where the player stands, not from the view. The view of Ultima Underworld II stands a little beside the body, and that of Ultima Underworld could be between two steps, so near a square's edge or at the end of the reach the answer could differ from the original's. Both games.
- Ultima Underworld: a spell trap's missile is heard when it is launched, as in the original. The fireball trap on level 5 was silent.
- Ultima Underworld II: using an open door closes it whatever its lock, as in both originals. It used to say the door is locked.
- Ultima Underworld II: a bag destroyed by fire or a strike sets off its use triggers before its contents spill, as in both originals.
- A change of level ends a swing under way, and a thing waiting for its target such as a key or a lockpick, as in the original. Both games.
- Ultima Underworld: the stairs, a teleport trap and Gate Travel show the original's short black, about 0.6 seconds. Both games fade to black before the return after a death, where Ultima Underworld showed no black.
- The world stands while the view is black for a move, a night or the return after a death: no creature moves while it lasts, as the original's fades hold the game. The creatures used to walk on meanwhile. Both games.
- Ultima Underworld: a teleport within a level no longer builds the level anew, so things in flight and the creatures' alarm carry on and there is no short pause. A teleport trap stepped on right after an arrival, such as the way back at the foot of a stair, now takes the player at once. A short lock after every move used to drop it without a word.
- Ultima Underworld II: a teleport by a trap or a spell is made at the start of the next frame, as in the first game and the original. Its refusals (asleep in the Void, the jail, the pits) are decided when it is asked for, in the original's order. Going into the Void in a dream and waking from it fade like a teleport, with one black.
- Ultima Underworld II: two teleports up to the castle's first level end on the square of a door. The door now opens and the player arrives on that square, as in the original, instead of beside the shut door. A change of level now runs the schedules before the player is placed, so a due closing of doors can shut that door again at once, as the original does.
- Ultima Underworld II: a change of level brings mana above the maximum (left by a conversation, for example) down to the maximum, as in the original. This does not happen in the parts of the Academy where mana does not come back.
- Ultima Underworld: a Rune of Warding takes the direction it names from the two squares, as the original does (a creature one square east reads north-east). Its line ends with a full stop and shows before the creature is struck.
- Ultima Underworld: footsteps follow the original's rule on the game's clock. They are heard on lava too, the first one after a pause no longer waits 0.2 seconds, and their pace comes from the motion itself, not the drawn picture. Turning on the spot or walking into a wall still makes none.
- Ultima Underworld: after a death the player is first taken to the silver tree, and the resurrection scene plays there, as in the original. It used to play where the player died. If the tree is gone from its level, the final death's scene plays.
- Ultima Underworld: the bones left at a death lie exactly where the player fell, at the same height, and carry the original's owner. Ultima Underworld II: the spot by the gem where the player wakes after a death, and the stain left there, are rolled as the original rolls them.
- No death is noticed while a faded move is asked for or under way. In Ultima Underworld II, dying in the Void now takes the player back to where they fell asleep and then to the gem, as in the original. The second death could be lost and leave the player standing there. Both games.
- Ultima Underworld II: when Killorn Keep crashes during a night, it crashes right after the first hours of sleep, as in the original. If that kills the player, the night ends there with no ambush, rest or dream. It used to crash after the whole night.
- Ultima Underworld II: being put in the jail fades to black, and the move comes after the guards, the cell's trigger and the weapon being put away, as in the original. The thing in hand is no longer dropped, and an open bag in the classic panel closes.
- Ultima Underworld: stepping through the moongate at the end fades to black after the flight, and the moongate is taken away, as in the original.
- Ultima Underworld: the main menu and its list of saved games answer the original's keys. The arrow keys and Ctrl+F, Ctrl+N, Ctrl+B and Ctrl+P move the light, Home, End, Page Up and Page Down go to the first or the last entry, and Enter chooses. Only the mouse and the gamepad worked there.

### Fixed

- Ultima Underworld: after loading a game saved with the weapon drawn, the fighting music no longer plays on. A walking theme starts, as in the original.
- With the debug keys on, in Ultima Underworld: a hit's red flash stayed on the screen until a load if noclip was switched on while it showed.
- Ultima Underworld, classic scheme: the pictures and sequences in the view (windows, the anvil, the deaths) now have black around them, as in the original. A narrow edge of the world showed beside and below them, and with Classic Wide a wide one. With Classic Wide a fade to black also covers the whole widened view, and the sequences stand in its middle.
- A creature bashing a door no longer makes the hit sound, the original plays nothing there. In Ultima Underworld II's jail it rang now and then while the player stood still. Both games.
- The main menu's button that switches to the other game can be reached with the keys, after the last entry. It took only the mouse and the gamepad. Both games.

### Changed

- The rule `combat.player.chargeStepMilliseconds` is now `combat.player.chargeStepTicks` (game clock ticks, 256 a second; the original's 16).
- The sixth part of the second code cleanup: the attack, the spells, using things, travel between and within levels, death, sleep, the game's end and the save's world each run once in the engine-free core for both games. Only each game's own rules and its screen stay beside them. Apart from the entries above nothing plays differently.
- The seventh part of the second code cleanup: the second game's classic screen is built from parts like the first game's and uses the shared models for the message scroll, inventory, runes, statistics, flasks and compass. Both games share one view window, and the start, main menu, opening and help ask a front end per game. Nothing plays differently.
- The eighth part of the second code cleanup: the keyboard, the mouse and the gamepad are read in one place. The layout editor's rules, the settings pages and the modern windows' character rows, spell list and conversation history belong to the engine-free core. Apart from the entries above nothing plays differently.
- One save path for both games. The saved files are the same as before.
- One player host for both games. Nothing plays differently.
- One save for both games. Before a saved game is saved over for the first time, each of its files gets a backup copy (.bak) once: the player, the levels, the conversation memory and, in Ultima Underworld II, the schedules. Ultima Underworld II made none, and Ultima Underworld made none of the conversation memory. A slot that was empty gets none, where Ultima Underworld left copies of the loaded game's files there.
- Ultima Underworld II: an error while saving names the file that could not be written.

## [0.31.2] - 2026-12-09

### Added

- A combat log, off at first (*Interface*, *Combat log*). Switched on it records every attack with its hit or miss,
  the body part, a critical, the damage that landed, a death and the experience, and the numbers behind them (the
  roll, attack and defence, armour, the hit points left). The modern scheme shows it in a window of its own, opened
  from the game menu, and it stays open until you close it with its X; its title bar, buttons and scroll bar show
  only while the pointer is on it. The help has a *Combat* tab with the same lines in both schemes. Four switches
  choose what is shown: your attacks, attacks on you, other damage and the detail numbers. In the window they fold
  away under a button, beside a *Background* setting that makes the window more see-through. A save keeps its log,
  and a loaded log reads in the language the game shows now. In the second game it also notes when a special
  weapon's power works (a paralysing or healing sword, for example). Repeated damage of one kind, such as standing
  in lava, is one line with the damage added up and how many times it struck.
- A line under the black screen says what the game is doing while it may take a while: *Loading* for a load, a new
  character or a switch of game, and at the start the search for the game, the unpacking of `game.gog` (with its
  share done), the mods and the search for save games. The start does these in the background, so the window stays
  responsive, and the Game window searches for other installations in the background too (the button says *Searching...*).

### Closer to the original

- The game time kept in the save runs with the game's clock, frame by frame. Until now it moved only with the
  player's tick, every 21 seconds (20 in the second game), so a conversation's sense of time and the second game's
  pocket watch could be behind by up to that, and a save dropped the time since the last tick. Both games.
- Ultima Underworld II: a step or turn with the step keys moves the game time on by a quarter of a second. These
  steps were lost for the game time until now.
- The rules take the player's place and heading from where the player stands, as the original takes them from the
  player object, and no longer from the view. The view is drawn a little beside the body and, looking up or down, a
  little before or behind it, so the search of a trespass, the spot of a summoned creature or thing and the second
  game's gem facets could be an eighth of a tile off. With the motion Original and its even picture the rules see
  the step the player is on, not the picture between two steps. At a tile's very edge an explosion on the
  neighbouring tile could hurt the player and one on the player's own tile could not. The glowing rocks are
  gathered at the player's feet, and the automap, swimming, lava and the second game's experience for exploring
  follow the player's step as well. Both games.
- A frame of the game runs its parts in the original's order. Doors and animated things move first, then the player,
  then creatures and things in flight take their turns mixed, in the order the original keeps them in. Then come
  water and lava, the attack, the test for death, the player's timed effects (hunger, poison, spells running out,
  the second game's paralysis) and last the input: a click, a key or a use acts at the end of a frame, and the world
  answers in the next. An attack lands after the creatures moved, and in Ultima Underworld II a death from the
  frame's attack or a creature is noticed in that frame. Both games.
- A teleport trap takes the player away at the start of the next frame, as in the original; what the frame did around
  the trap finishes at the old place. Both games. In Ultima Underworld Gate Travel and the game's end (the last
  talisman's moongate, the victory) begin at the start of the next frame too, and the Void's drain comes at the end
  of a frame.

### Fixed

- Ultima Underworld II: on the first level of the Academy one of the three gates stood open from the start, so its
  corridor could be walked through and its pressure plate and lever did nothing. The level data hold that gate in the
  middle of closing, and the original lets it finish as the level is entered. The game does so now with every door a
  level holds in motion, in both games, and a save in which the gate still stands open is mended the same way.
- A game started without an installation of its own (the second game from the first game's `game.gog`) saved into
  the cache of extracted game files, which is deleted when the files are extracted again (another installation, a
  reinstall, a change of mods). Its saves now go into `UNDEROM1` or `UNDEROM2` in the user folder, beside
  `settings.json`, and saves already in the cache move there once, nothing overwritten. A new extraction keeps a
  save it finds in the cache, and *Make portable* copies these saves along.
- The Game window no longer lists the user folder as an *Other* installation in use when the saves are there,
  and the log says how long the window took to show.
- Ultima Underworld II: guards called out in the castle could stand inside each other and not move. A created
  creature now looks for room the way the original does (creatures may stand a little closer to each other), so
  far fewer end up on one spot; this applies to the first game's creature generators as well.

### Changed

- The frame's time is measured once, as the frame begins, and counted in the original's timer ticks (256 a second)
  by one clock of the session. The creatures, the game's waits, the player's tick of both games (spell durations,
  burning lights, hunger) and the second game's paralysis read that clock, no longer the engine's time later in
  the frame. Two small differences follow: the game's waits (the pause between two spells for one) see the frame's
  own time and not the last frame's, and a frame longer than a quarter of a second counts as a quarter for the
  player's tick, where it counted as a third.
- The player's motion steps, the doors, the lockout after a level change and the lifetime of explosions and other
  one-time animations read the session's clock as well. The frame's time reaches the motion and the doors in 256ths
  of a timer tick, so nothing is rounded away between frames. A frame longer than a quarter of a second moves the
  doors by a quarter, where it moved them by a third.
- The charge of a held attack and the weapon's frames in both games, the second game's footstep calls and the
  swimming view's roll count the session's clock as well, exactly, at any frame rate. With this no rule of the
  game reads the engine's time any more, only the one place that feeds the clock. One difference follows:
  Ultima Underworld II's weapon (drawing, sheathing, the swing) counted real time and now stands while the game
  is held, as the first game's does.
- With the debug keys on: in noclip the game sees the character where it was left, no longer at the free camera.
  Creatures do not follow the camera and no plate fires as it flies over. N again puts the character where the
  camera is, as before. The sounds are heard from the character too: in noclip every sound of the level played at
  full volume.
- Creatures see the character and sounds are measured from the character's own place, not from the view, which
  stands a small step beside it. As in the original. Both games.
- The fifth part of the second code cleanup: the player and the game's loop belong to the engine-free core. One
  session clock, one player for both games with its save record kept up to date, and one game tick that runs every
  rule of a frame. Apart from the entries above nothing plays differently.

## [0.31.1] - 2026-12-05

### Fixed
- The *Game* window could still freeze, after the second game had been started from the first game's installation
  ([issue 49](https://github.com/PQMarine/UnderworldRevisited/issues/49)). With no save folder of the second game
  there, every ask for the save folder searched the common folders on every drive, and the *Game* window asked once
  a second. Now the second game's saves are looked for once per run. The *Game* window searches no drive when it
  opens: it shows the installation in use and the one found before, and *Search for other installations* searches
  the common folders of the running game when you want it.

### Changed
- Fewer disk accesses while menus are open. The second game's main menu looks for saves once when it shows, not
  several times a frame. The *Game* window works out the save folder when it opens, not once a second. The *Sound*
  and *Mods* windows look at their files when they open and when the program gets the focus back, not every frame or
  every two seconds. A slider writes the settings once it is let go, not in every frame of the drag. The manual tab
  of the help looks only in the running game's folders. The list of games the installation holds is read once per
  run and again when a folder is chosen, not at every main menu.
- The packages carry Docs/DEVIATIONS.md, the deliberate differences from the originals that README.md and
  README.txt point to. Up to 0.31.0 it was only on GitHub.

## [0.31.0] - 2026-12-05

### Added
- The modern scheme has turn keys: *Turn left* and *Turn right (modern)* under *Controls* have no keys at first. Given
  keys, they turn the view at a steady pace, with the pointer locked or free. A and D stay the side steps. Both games.
- G casts the runes in the hollow in the modern scheme, with the rune panel open or closed, as a click on the hollow
  does. F8 stays the classic scheme's cast key, and is listed as such under *Controls*. In Ultima Underworld II F8
  cast in the modern scheme too; there it is G now as well. Both games.
- Remastered: a carried light shines from the side it is carried on. A torch or a candle in the left hand or on the
  left shoulder lights from the left, a lantern hangs at the belt on that side, a light on the pointer shines from
  the main hand and a light spell from the other hand. Until now a torch was always on the right, the lantern in the
  middle and the spell on the left. Both games.
- A right-click on an entry under *Controls* leaves it empty, for keys and gamepad buttons alike. Until now an entry
  could only get another key, or every entry went back to its default.
- The main menu shows the other game's title picture in its bottom left corner, where the installation holds both
  games, read from that game's own files. A click or the gamepad's A switches to it.
  Until now the switch was only in the *Game* window of the menu bar, which shows with the mouse at the top edge.

### Closer to the original
- The game's clock counts as the original's does: a frame gives it at most a quarter of a second, and every step or
  turn with the step keys adds a quarter of a second. The pause between two spells, the wait after a spell from a
  wand, a potion or a scroll and the second game's timers read this one clock. Until now a long frame (a hitch) let
  these waits run ahead of the creatures, and the step keys counted for the spells from things only. Both games.
- A thrown thing or a missile spell aimed with the view tilted three steps down flies as steep as in the original.
  It flew one step of the aim flatter, the view's angle was read a hair short. Both games.
- Facing exactly south-west, the game read the heading one 256th of a turn short. A thrown thing or a missile spell
  flew that much to the left, and the second game's rules that ask which way the player faces got south. Both games.

### Fixed

- After a switch of game the pointer stays where it was. Switching to the first game put it in the middle of the
  screen in the modern scheme, and switching to the second showed the system arrow over the black for a moment.
- The save and load pages of the modern interface and the Game window of the start menu could freeze or stutter
  on some computers. They looked for the save folder and the installations again and again, every frame, and on a
  computer with a slow or sleeping drive each look waited for it. Now the drives are searched once per run and a
  page reads its slots once when it opens
  ([issue 49](https://github.com/PQMarine/UnderworldRevisited/issues/49)). Both games.
- A start searches no drive when the game's folder is known. The Game window's list of installations is made when the
  window first opens, not at every start, and an installation the game found by itself is remembered, so the next
  start looks there first. Only when that folder is gone are the common folders searched again
  ([issue 49](https://github.com/PQMarine/UnderworldRevisited/issues/49)). Both games.

### Changed

- A switch to the other game goes straight to its main menu. With the opening switched on, every switch to the first
  game played its logos and title again.
- The first game's main menu comes up as quickly as the second's, at the start and after a switch from the second
  game. Until now it built the world's textures before the menu showed, about two seconds on a fast computer. They are
  built with the first game started or loaded now, behind the loading screen, as the second game always did.
- The engine's physics simulation is switched off, for 3D and 2D. The game has asked it nothing since 0.30.2, but it
  still ran an empty step. Its modules stay in the build, the interface's packages need them. Nothing plays
  differently.

## [0.30.2] - 2026-12-03

Melee attacks, doors and putting things down follow the original's own calculation, the night's ambush reaches the
sleeper over a bridge, and the fourth part of the second code cleanup: the world's creatures, flights, doors and the
pointer's pick are the engine-free core's, and the engine's physics is asked nowhere any more.

### Closer to the original
- A creature's melee attack looks for its target as the player's does: in a box five eighths in front of it, at one
  third of its body's height, rolled once. The nearest in the box is hit - the player, another creature, a thing or a
  door - and with nothing in it a wall in the way gives the spark. A capsule over the whole body searched before, with
  a test of its own for doors, and the third was rolled twice. Both games.
- A melee attack that hits nothing sparks on a wall as the original finds it: only when the attack's box touches a
  wall, and then in steps of an eighth from the player. The spark sits on the eighth before the wall, a little above
  the attack's height, no longer on the wall's face; a walk that does not reach the wall gives the sound of a miss
  alone. Classic and modern scheme, both games.
- Putting a thing down from the pointer asks the original's rule whether it fits, a little before the player and three
  eighths further: it knows walls, steps, things in the way and things to stand on. So a thing can be put down on a
  slope and into the open half of a diagonal wall tile where the rule allows it. As before the thing lies on the floor
  of the spot, on a bridge or on a table, and is not lost. Both games.
- Doors and portcullises run on the original's clock: four steps a second for all doors together, a door with 5
  pictures at rest after 1.5 seconds, a portcullis with 4 after 1.25 (1.5 before). The picture glides between the
  steps. A closing door asks at every step whether somebody stands in the doorway, and opens again by as many steps as
  it was shut. During the night moving doors run to their end at once, in Ultima Underworld II at the end of a
  conversation too. Both games.
- A closed door keeps the player five eighths from its own spot and no longer from its whole tile: a door at the edge
  of its tile closes while the player stands in the far part of the tile, where it sprang open again. Both games.
- Ultima Underworld: the world stands while the map is open, as it does in Ultima Underworld II. A creature could
  strike while the map was read.
- Barrels, chests and benches keep their damage through a level change and a save, as doors did already: every hit
  that lands goes into the thing's quality at once. Both games.
- The night's ambush comes over a bridge: the creature is set down at the height its way to the sleeper found and
  where the original's rule lets it stand. Ours took the floor under the bridge, a chasm or water, and nobody ever
  came that way. Both games.
- The pointer finds a creature wherever its current picture is drawn - an outstretched arm, a wing, the top of its
  head - for looking, talking and aiming a spell. It had to meet a narrow box in the picture's middle first. Both
  games.
- A creature a creation trap puts down stands and counts on the tile it was put on, not on its template's; and a trap,
  an area spell or the search before the sleep finds a walking creature on the tile it has stepped onto, not on the
  one its picture is still leaving. Both games.
- Saves: a thing that comes to lie in the level - put down, landed, created - takes its number there at that moment
  and keeps it when it is picked up, a destroyed thing's number goes to the next new thing - as the original numbers
  its objects, where ours numbered on saving. In Ultima Underworld a block of map notes that grew moves to the end of
  LEV.ARK, as the original writes it. A level nothing happened in is saved byte for byte as before, and saves go to
  the original and back as before.

### Fixed
- Ultima Underworld, the modern scheme: a melee attack missed a creature standing behind or in one of the invisible
  boxes the game still built around its move triggers. The boxes are gone.

### Changed
- The modern scheme's melee attack uses the attack box of the classic scheme and the original: in front of the player
  along the view, its height from the kind of attack and the view's pitch, its reach the original's. The nearest in
  the box is hit, which need not be what the crosshair points at. A ray through the crosshair decided before. Both
  games.
- Where two things lie exactly as far under the pointer, the one made later counts, and a thing counts before a frame
  or a wall as far away as it. The engine's physics answered that by chance.
- The fourth part of the second code cleanup: creatures, flights, doors and the things' bodies belong to the
  engine-free core, as do the level's geometry, the shapes of doors and models, the place a thing is drawn at and the
  pointer's pick. The engine's physics is asked nowhere: no collider is left in the world and the player's capsule is
  gone. Most of the moves ran beside the old code for one step and were compared over every level of both games before
  the old code went. Apart from the entries above nothing plays differently.

## [0.30.1] - 2026-12-01

A start that could hang from the desktop icon, walking through peaceful people in both games and on every level, and
the third part of the second code cleanup.

### Fixed
- On some PCs the game hung at the start when it was started from a desktop shortcut: its process ran, but no window
  ever came. While Windows loaded its gamepad interface (Windows.Gaming.Input), it asked the Explorer about the
  shortcut and never got an answer. The game now talks to gamepads through XInput, which asks nothing of the kind.
  Xbox controllers and XInput pads work as before (at most four at once); other pads go through Unity's own support.
  Both games.

### Changed
- Walk through peaceful people (Gameplay window, aids) has a switch for each game now, both off by default, and works
  on every level: in Ultima Underworld II no longer only in the castle (Killorn Keep and Talorus have passages one tile
  wide that people stand in too), and in Ultima Underworld as well. A switch set before stays the second game's.
- The third part of the second code cleanup: the rules a port to another engine would mirror build as an assembly of
  their own (Core/Rules/UWRules.csproj, checked with the self-check), without sound, art, installation and the
  interface's models; roundings, random rolls and ties are written the same way everywhere; the rules' state that
  lived in static fields belongs to the game or to the program run; the modern motion's motor stays each engine's own.
  Nothing plays differently.

## [0.30.0] - 2026-11-29

Fixes from players' reports, most of them for the modern motion in Ultima Underworld II, a vertical sync switch and a
frame limit, and the second part of the second code cleanup.

### Added
- The Display window has a Vertical sync switch (on by default, as before) and a Frame limit of 30, 60, 120, 144 or
  None (144 by default), which counts while vertical sync is off. Both games.
- The modern scheme: the world menu offers Split for a stack lying in the world, so a stack too heavy as a whole can
  be taken in part. The take's rules hold as for the whole stack. Both games.

### Closer to the original
- Both games: after a night, a creature whose home is the sleeper's spot stays where it is. It was set down on the
  player, who could not move any more.
- Both games: looking at a thing with a found trap asks about the trap first and sets off the look trigger after the
  answer.
- Ultima Underworld II, classic scheme: a click on the rune page's top edge takes the rune there, and the chain of the
  panel's slide covers the frame's chain as in the original.
- The weapon's jitter, the swimming view's roll, the second blood splat and the talisman's flames no longer draw from
  the game's dice, so the frame rate cannot change what a blow rolls. Both games.

### Fixed
- Ultima Underworld II: storage crystals never stack. Two of them could merge into one with a mixed code, and the
  plot in Talorus could no longer be finished.
- Ultima Underworld II: moving lifts no longer make the game stutter. A change of the terrain is built once a frame
  and only where tiles changed, the levers of Ultima Underworld too.
- The modern motion, Ultima Underworld II: a trap floor that opens under a standing player teleports him, as on the
  third level; arriving at the ice caves by the stairs, a first step south no longer sends him back; a yeti's
  snowball hits once instead of killing in a moment; on an ice slope the player slides down and on across the flat
  ice. The modern motion of Ultima Underworld meets triggers in a fall too.
- Ultima Underworld: going to the main menu ends the game; it no longer stays loaded behind the menu. Also after the
  victory and the final death.
- Ultima Underworld: in an older save, a creation trap whose creature had died in the template brings its creature
  again (the giant rat of the first level).
- The modern scheme: the character panel's skill names follow a language switch; E on a lockpick or key in the shut
  backpack starts the use mode; the use mode's click no longer opens the world menu of what it clicked. Both games.
- The modern scheme, Ultima Underworld II: the pointer follows the modern interface's scale, a thing taken in the bags
  no longer shows at full size for a moment, and the bags' tooltip names identified things in full.

### Changed
- The second part of the second code cleanup: rules both games had in two copies now have one, among them the panel
  slide, the compass, the save name, the area spells, the conversation input and the music. A smoke mode
  (`UR.exe -smoke uw1|uw2` with `-smoke-save`, `Tools/Smoke/RunSmoke.ps1`) runs a copy of a save through the game's
  own calls and reports what failed.

## [0.29.0] - 2026-11-28

The second batch of the cleanup, finished: the rules of Ultima Underworld's play checked again against the original,
its footsteps as quiet as there, and the waits of wands and potions on the game's clock in both games.

### Closer to the original
- Ultima Underworld: footsteps are faint when walking slowly and a little louder at a run, as in the original, and
  every step or turn with the easy-movement keys makes one.
- Ultima Underworld: a blow released just before the map, a yes/no question or a window picture waits until it is
  gone instead of landing behind it.
- Ultima Underworld: a bow or a sling shoots only when the button comes up with the pointer in the view.
- Ultima Underworld: during Roaming Sight no rune and no spell of the action bar can be cast.
- Ultima Underworld: a locked door says "The door is locked." with its own name and a full stop.
- Ultima Underworld: Open and Remove Trap work on carried things too. Open on anything without a lock says "The spell
  has no discernable effect.", and Remove Trap takes the poison out of a poisoned potion.
- Both games: the wait between two spells from things (a wand, a potion, a scroll) runs on the game's clock: the
  easy-movement steps count towards it and a loaded game starts without one, as in the original.
- Ultima Underworld: a fall that ends on a teleport does no fall damage, as in the second game.
- Ultima Underworld: the swimming view on "Original" rises and sinks as fully as in the original.
- Ultima Underworld: Paralyze, Confusion and Ally go through the original's goal change: a guard that is hit after
  it returns to guarding. The spells also take a creature in its death throes. Mass Confusion in the second game too.
- Ultima Underworld: each bolt of Sheet Lightning starts on a frame of its own, and a drop without room thuds a little
  more quietly.
- Ultima Underworld: when a walking theme ends, a new one is picked even if the same was asked for.
- Ultima Underworld, rules no shipped place shows: True Sight finds a look trigger anywhere in a thing's chain, a
  carried container sets off its use trigger and its spell when it is opened, a pick-up trigger fires before the thing
  leaves the floor, a spell trap casts from its own place, the victory music plays for every kill, a switch moves
  before its trigger fires, the weapon hand takes no stack of melee weapons, and several trap and conversation rules
  follow the original's tests.

### Fixed
- The water's rushing no longer goes on behind the main menu. Both games.
- Greek capitals turn the final sigma into Σ ("ΤΕΧΝΙΤΗΣ", not "ΤΕΧΝΙΤΗς"), by @kzagoris
  ([#45](https://github.com/PQMarine/UnderworldRevisited/pull/45)).

## [0.28.0] - 2026-11-27

The second batch of the cleanup, its first part: the interface of Ultima Underworld checked again against the
original, the conversations' waits rebuilt in both games, and capitals in Greek without the accent.

### Closer to the original
- Conversations, both games: the original's waits. The text pauses briefly before each line of the partner (now in
  the first game too, so a typed answer stands before the partner answers), a pause written into a text waits about
  two and a half seconds instead of asking for [MORE], and a look over the answers stays about two seconds. A key or a
  click cuts each short.
- Conversations, both games: while the partner's text waits with [MORE] or in a pause, the panels take no click and a
  right click looks at nothing, as in the original. The click that ends the wait does nothing else either.
- Ultima Underworld, typed answers: a click ends the typing as Enter does, Escape leaves ">-", and the line stays until
  the next answers. The history shows only what the conversation repeats, "???" for an empty answer.
- Ultima Underworld: what is said or looked at in a conversation goes into its answer scroll and pages there with
  [MORE] in white, a book's text included.
- Ultima Underworld: a long text that pages with [MORE] takes a single last line onto its last page instead of asking
  once more.
- Ultima Underworld: the click that pages [MORE] must come up before the game goes on, and it neither walks nor
  strikes.
- Ultima Underworld: partway through an action (a thing on the pointer or used on another, a target spell or a
  missile's aim waiting) the command icons take no click, and a click on options gives no line. The keys still say
  "You cannot select options partway through an action.".
- Ultima Underworld: the compass turns step by step towards the heading instead of jumping.
- Ultima Underworld: the active-spell icons take no click partway through an action either.
- Ultima Underworld: the questions for a count, a yes or no and a mantra stop the game's clock while they wait.
- Ultima Underworld, character creation: arrows, Home, End, Page Up and Page Down and Enter choose, a click follows the
  pointer until the button comes up, Escape goes back to the first question, and Escape in the name ends it as Enter
  does.
- Ultima Underworld II: after every use in the world the game checks the spells that end on it, not only after some.
- Ultima Underworld II, conversations: the press that showed a look text does not cut it short, and the active-spell
  icons take no click.
- Ultima Underworld II, the classic map: Escape leaves a note and the map as the other windows do, and the eraser
  reaches half its width to the left of the pointer.

### Fixed
- Translations: a whole text set in capitals follows the language's rule. Greek drops the accent (tonos) and keeps the
  dialytika ([#44](https://github.com/PQMarine/UnderworldRevisited/issues/44)). A capital at a word's start is
  untouched, and the system's own language no longer changes the capitals.
- The modern message box: a long text pages by the box's own lines, not seven and nine at a time. Both games.
- After the last page of a long text, a held mouse button no longer walks the player off. Both games.

### Added
- The README lists community translations of the games' texts, starting with Greek for both games. The translators
  publish them on their own pages.

## [0.27.0] - 2026-11-26

The first batch of a second cleanup: rules of Ultima Underworld II read again in the original and corrected, its
hand's reach measured as the original measures it, and Underworld Revisited in Greek.

### Added
- Greek (Ελληνικά) for Underworld Revisited's own texts - menus, settings, help and the modern interface - by
  @kzagoris ([#42](https://github.com/PQMarine/UnderworldRevisited/issues/42),
  [#43](https://github.com/PQMarine/UnderworldRevisited/pull/43)). The game's own texts in Greek are published by the
  translator.

### Closer to the original
- Ultima Underworld II: the player's tick comes every 20 seconds, not 21. Regeneration, hunger, spell durations and
  light sources ran about 5 % slow.
- Ultima Underworld II: when Lore rises, the identification tries are reset as in the first game. In both games the
  carried things are reset too, bags included, not only those on the level.
- Ultima Underworld II: Roaming Sight lights the view as in the first game. In both games the level's minimum light
  counts when it is higher.
- Ultima Underworld II, Remastered: the level's minimum light counts for exploring the map, so every graphics mode
  explores as far.
- Ultima Underworld II: a level change looks for room as the original does, first strictly, then clearing the way,
  and without any room the player dies. A teleport within a level without room at the target does not happen.
- Ultima Underworld II: the eight-position switch works - it raises or lowers a floor or sets a thing's height.
- Ultima Underworld II: a spell trap with a targeted spell does nothing, a creature's Summon Monster puts the monster
  nine eighths ahead, and creatures on level 10 do not open doors.
- Ultima Underworld II: during Freeze Time nobody answers Talk.
- Ultima Underworld II: the dream plant's night ends without "You feel rested.", and sleeping while Killorn Keep falls
  ends it at once.
- Ultima Underworld II: a bag that burns or is smashed spills what it holds; a chest or a barrel is opened first.
- Ultima Underworld II: the stealth of worn things counts at once, not from the next tick.
- Ultima Underworld II: the hand's reach is measured as in the original - distance, height and the ground between: a
  wall, a floor too far down, water or lava (unless a bridge carries the line). Using says "You are unable to use that
  from here.", taking "That is too far away to take." or "You cannot reach that.", and swimming reaches deeper.
- Ultima Underworld II: the fireball that floats to and fro in the Ethereal Void strikes on every pass; the original
  exempts it and the resilient sphere from striking only once.

### Fixed
- Ultima Underworld II: thrown things no longer vanish on level 9, the Prison Tower
  ([issue 41](https://github.com/PQMarine/UnderworldRevisited/issues/41)).
- Ultima Underworld II: the lines of runes and spell traps ("You feel your limbs stiffen.") reach the scroll.
- Ultima Underworld II, conversations: F and Tab no longer page [MORE] or end a wait, no key counts while the help's
  notes have the keyboard, and a typed answer ends with B on the pad too. In the modern scheme answers take the left
  button and the keys 1 to 9, as in the first game.
- Ultima Underworld II: choosing to fight while swimming or paralysed leaves no command lit.
- Ultima Underworld II, the modern scheme: a targeted spell or a missile with the free pointer says "Choose the target
  with the left button.", as in the first game.
- Ultima Underworld II, the modern conversation: the speakers' heads show in the original look too, and after a font
  switch they stand where they belong.
- Ultima Underworld II: the main menu plays its theme again after the introduction that runs by itself without a save.
- The active spells' hover text stays on the screen (Classic Wide and 4:3 at narrow resolutions).
- Translations: a character drawn from the language's font keeps at most two free columns to its right (the Greek
  "χαρακτήρα" had a gap). Chinese, Japanese and Korean characters keep their width.
- Ultima Underworld II, the main menu in a translation: the captions take the buttons' own colours, dark grey and
  light lavender when lit, instead of green.

### Changed
- Runes laid by the help's spell list count as a whole spell: the next rune clicked by hand starts a new shelf, as after
  a cast. Both games.
- Ultima Underworld II, the modern scheme: the crosshair names what it is on as far as one sees, as in the first game,
  and E talks to a creature in sight. Using keeps its reach, and the crosshair offers "Use" only within it.
- The log records the state of the audio now and then, to find occasional sound dropouts.

## [0.26.1] - 2026-11-26

### Fixed
- Ultima Underworld II, the modern conversation: in the original font the small head of a new speaker no longer
  covers the lines below it ([issue 39](https://github.com/PQMarine/UnderworldRevisited/issues/39)).

### Changed
- Ultima Underworld II, the modern conversation: it waits with [MORE] where the text asks for a page, as the classic
  scroll does - in a group conversation before each new speaker - until a key, a click or a pad button. The new
  portrait comes with the click, the text after the short pause. A group conversation no longer runs by itself
  ([issue 39](https://github.com/PQMarine/UnderworldRevisited/issues/39)).

## [0.26.0] - 2026-11-26

Ultima Underworld II is in beta: played through to the end, its classic interface checked against the original, the
modern interface the same as the first game's. Bug reports are welcome.

### Added
- Ultima Underworld II's own texts can be translated: its game-text pack is
  `Languages/UW2/<code>.strings.tsv`, and `uwdump strings-template`, `validate-tsv` and `strings-checksums`
  make and check it with `--game uw2` ([Docs/TRANSLATING.md](Docs/TRANSLATING.md)). The second game no
  longer takes the first game's pack.
- A rule-set template for Ultima Underworld II: `uwdump rules-template --game uw2`, in the packages as
  `Docs/rules-template-uw2.jsonc`, every key at the second game's value (for `UW2/rules.json`). Not every
  key changes the second game yet; the file says so.
- Ultima Underworld II: the gamepad reaches all of its screens as in the first game - Start and B step back through
  the menus and the map, View opens the map (tapped) or the help (held), the pad steps a conversation's answers and
  pages [MORE], the letter grid comes up for typing, and the stick scrolls over the classic panels.
- Documentation for both games: the README, the new [Docs/INSTALLING.md](Docs/INSTALLING.md), the package README,
  CONTROLS, BUILDING, TRANSLATING and MOD-TOOLS, and screenshots of the second game.

### Closer to the original
- A name without a plural of its own takes an "s" ("You see 10 arrows."), and a name is cut short only where it has an
  article ("Of bread" stood under the crosshair for a loaf).
- Two bridges in one tile at the same height: the later one lies on top, by the original's draw order (they
  flickered).
- Ultima Underworld II: a bridge's sides take the original's colours (grey in the Ethereal Void).

### Fixed
- Doors and portcullises close fully; depending on the frame time one could stop a few degrees short.
- Remastered: a thing behind an open door in the next tile no longer shows over the door's leaf.
- Ultima Underworld II: the bed's long sides no longer show a grey triangle.
- The crosshair's pad hints stand at the view's middle in Classic Wide and the 4:3 frame; with a thing's menu open the
  d-pad no longer uses the action bar or steps a conversation's answers.
- Ultima Underworld II: any pad button ends a conversation's waits, as in the first game.
- Ultima Underworld II: our options and the game menu show the game's pointer in the modern scheme, not the system
  arrow.
- The modern scheme: a hallucination's colours reach the flasks, the power gem and the minimap too, as on the classic
  screen.

### Changed
- Remastered: the second game's lava glows and gives light like the first game's, on floors and walls.
- Remastered and the Palette effects: the relief of flowing water now moves with its colours, one normal map
  per step of the palette rotation, in both games. Lava stays flat.
- Ultima Underworld II's texts in the game say beta, and the main menu's note is "Beta (i)".

## [0.25.0] - 2026-11-25

### Added
- Ultima Underworld II: a click on a wall or the floor right beside a small thing takes the thing, as in the original
  (it looks up to nine pixels round the pointer).
- Ultima Underworld II: holding the button on an arrow under the skill list scrolls on, as in the original.
- Ultima Underworld II: the flasks bubble now and then, as in the original.

### Closer to the original
- Palette colours: on an unlit level nothing is drawn beyond the reach of the light; a thing goes whole, by the tile
  it stands on (the Ethereal Void showed far too much).
- The flasks rise and fall one step each quarter of a second and bubble by the original's rule, about every ten
  seconds a flask and also while their level moves. Until now they followed a reconstruction (an eighth of a second
  a step, bubbles more often).
- "Move how many?" with a typed 0 takes nothing.
- The scroll's rolled edges turn with every line that comes into the full scroll - also for the same line once more
  and while a long text is read.
- Map notes sit on the original's row; they were one row too low (the second game's own notes showed it). Notes you
  wrote yourself stay where they were.
- Ultima Underworld II: the view stands at the first game's eye height with its offset, and the picture is centred
  where the original centres it (it stood several rows too high).
- Ultima Underworld II: the compass turns to the heading step by step and stands still in the Ethereal Void.
- Ultima Underworld II: the gargoyle's eyes and the compass take the original's time (they were four times too fast).
- Ultima Underworld II: the pulse of the full power gem starts with its first picture.
- Ultima Underworld II: the paperdoll draws the helmet last, so a mail cowl hangs over the vest.
- Ultima Underworld II: a thing a bag or the pack refuses says why - "The pack is too full.", "That item does not
  fit.", "There is no place to put that.".

### Fixed
- Ultima Underworld II: the F key switches the game's texts between the original and the modern font, in both
  schemes (it only worked in the first game).
- Ultima Underworld II: the Interface window's "Original" font for the modern interface shows the second game's
  letters (it kept the modern font).

### Changed
- [Docs/DEVIATIONS.md](Docs/DEVIATIONS.md) lists what the check of the second game's classic interface against the
  original decided to keep different: edges of the picture may lie up to a row higher, a thing too heavy to pick up is
  tried once, a swap in an open bag counts the thing that comes out, the second game's scroll keeps its first text
  colour, and there is no keyboard pointer.

## [0.24.0] - 2026-11-25

### Added
- Ultima Underworld II: the modern interface is now the first game's, drawn from the second game's own art - the bags
  with dragging, splitting, their menu and trade, the action bar, the rune panel and casting, the crosshair with look,
  use and talk, the minimap and the map, the active spells, the flasks, the power gem and the heading strip. The
  stopgap interface of the earlier versions is gone.
- Ultima Underworld II: the character and stats pages and the rune tablet, from the second game's panels.
- Ultima Underworld II: the interface presets Classic Modular and Classic Wide, built from the second game's frame
  (in Classic Wide the hollows on the ledge spread over the width, the command bar stays at the bottom right), and the
  layout editor. An arrangement of your own is kept per game.
- Ultima Underworld II: in Classic Wide a conversation lies over the wide view as in the first game, with the second
  game's portraits, parchment and answer scroll.
- Ultima Underworld II: "Classic screen widescreen" on the Graphics page widens the second game's classic screen
  too, its clicks and the scroll's text included; the conversation screen and the map keep the original's width.

### Fixed
- Ultima Underworld II: the colour help's preview shows the game's own flasks (the mana flask was drawn wrong).
- Ultima Underworld II: a change of the colour help shows on the classic screen at once, not only after the game
  is loaded again.
- Ultima Underworld II: "Hatch the health flask while poisoned" works, as in the first game.
- Ultima Underworld II: cutscenes hide the pointer and take every input, as in the original (during the ending
  the pointer showed and the map button took clicks).
- Ultima Underworld II: the final stats screen shows "A level N ... freed Castle British" and the days spent in
  the Jewel.
- Ultima Underworld II: the drawn weapon sways while walking, as in the original and in the first game.
- Ultima Underworld II: the active spell icons move with the palette rotation, as in the original (the daylight
  icon flickers).
- Ultima Underworld II: using a wall panel (a secret wall) says nothing, as in the original, instead of describing it.
- Ultima Underworld II: using a wall or the floor says "You cannot use that.", as in the original, instead of a
  placeholder text.
- 3D models (boulders, the shrine) no longer show thin cracks: only faces that lie over another one are moved to
  keep the original's painting order, and corners lying on another face's edge are joined to it.
- Remastered and Palette colours: items in a diagonal tile no longer show through its diagonal wall seen from the
  closed side.
- The tip of the Wine of Compassion no longer shows above its floor plate from a distance, and the crosshair no
  longer names it there.
- Modern scheme: the crosshair label no longer names a bridge that looks like the floor around it (the plate over
  the Wine of Compassion), which gave it away.
- Ultima Underworld II: a bridge with a floor texture is named after that floor when looked at, as in the original
  ("You see a trapdoor." instead of "You see a bridge.").
- Ultima Underworld II: identified items that are talismans in the first game (the copper ring, an iron ring, a
  sword, ...) are no longer named as talismans, which gave sentences like "You see You put the instrument away."
- The creatures of the Ethereal Void are named when looked at, as in the original ("You see an eyeball."), instead
  of "You see ."; looking at a force field says nothing, as in the original.
- 3D models draw a face that the original tests for its back from that side only: the inner sides of a bridge's
  side walls are see-through, as in the original (the bridges of the Ethereal Void).
- In Palette colours and Remastered the blood or flash of a hit shows in front of the creature, not behind
  it or half inside it: animations sort one step nearer than the rest of their tile, as in the original and the
  Palette mode.
- Moongates are shaded dark at the corners and light in the middle and shimmer with the clock, as in the original,
  instead of one still colour: the Void's gates and the gate at the end of the first game. Other shaded models keep
  their shading on unlit levels too.
- Doors stand at their own height as in the original, not always on the floor of their tile: the doors on the
  bridges of the Ethereal Void in Ultima Underworld II were hidden under the bridges.

### Changed
- Remastered effects window: the two xBR switches are one row, "Textures", for everything drawn from the game's
  pictures - walls, floors, ceilings, pictures on walls, doors, things, creatures and the weapon in the hand: Pixels,
  Smooth or xBR. Smooth filters the pictures bilinear, as the earliest version of this project did in 2012 (it was
  asked for, even though it looks soft); the outlines of things and creatures stay hard. A settings file with
  xBR on keeps xBR. xBR on things and creatures still takes effect from the next load of a game on.

## [0.23.0] - 2026-11-22

### Added
- Remastered effects window: "xBR texture scaling (4x)" scales walls, floors and ceilings to four times their size
  with the pixel art scaler xBR, which rounds their edges and gives them a painted look. For both games.
- Remastered effects window: "xBR creatures, things and weapons (4x, next load)" does the same for creatures, things
  and the weapon in the hand, with rounded outlines and a hard edge, from the next load of a game on. Translucent
  pictures such as ghosts stay as they are, and the palette modes draw the original's pixels.
- Ultima Underworld II: the help's Stats tab lists the worn magic among the hidden values, as for the first game:
  every enchanted thing you wear and what they do together. In both games a wand or another charged thing in a
  hand is left out of that list, as it casts when used, not when worn.
- Ultima Underworld II, Remastered and Palette colours: the ice's relief has a depth of its own, the slider "Ice
  relief" in the effects window - from smooth to as deep as the walls.

### Changed
- Modern with a quick start (the ramp "at once" or short): a jump into a wall right after starting to run hurts as
  much as in the original after the same run up, not as after a long run. The original's own speed-up takes about
  half a tile; longer run ups hurt as before.
- Ultima Underworld II, Remastered: the relief of brick and stone walls follows their joints. The second game's
  joints are fainter than the first game's, and only pieces of them were found, so the shadows fell across the
  bricks. On the red brick wall with light joints and a few black bricks the light joints are the joints now; its
  black bricks were sunk as hollows.
- Ultima Underworld II, Remastered: the light some levels always have, the castle above all, is even ambient light
  now. Until now it acted as a lantern you carry, falling off with distance and casting your shadow. A torch or a
  lantern you carry still adds its own light.

### Fixed
- Remastered and Palette colours: things and creatures on a raised floor no longer show through the step up to it.
- Conversations of both games: a list a character reads out entry by entry names every entry. Miranda named only
  one of two cut lines of power; the placeholders with an index now read it as the original does.
- Conversations of both games: a line that ends in a line break leaves an empty line after it, as in the original
  (Miranda's list of cut lines of power, the Dialogician on Talorus). Answers stay as they were.
- Ultima Underworld II: recharging the light spheres on Talorus flashes lightning over each sphere, as in the
  original.
- Ultima Underworld II: typing in the help's notes during a conversation no longer chooses an answer with a digit,
  as in the first game. A typed answer waits until the notes let go of the keyboard.
- Ultima Underworld II: cutting a line of power with Altara's wand sparkles on the spot and shakes the view, as in
  the original. Until now only the sounds came.
- Modern: a fall into water does no damage, as in the original and in Classic. You stop with a splash.
- Ultima Underworld II: a fall onto a teleport does no fall damage, as in the original.
- Modern: a fall onto a trap on the floor, a teleport above all, sets it off on landing, as in the original and in
  Classic. You had to take a small step first.
- A lever, button or plaque on a wall with stone panels stays in front of them. In the second game's ice caves the
  panels covered a lever.
- Ultima Underworld II: a teleport puts you onto its square without setting off what lies there for whoever steps
  on it, as in the original. A drain in the ice caves sent you back at once.
- Ultima Underworld II: the yeti throws its snowballs and the acid slug and the despoiler spit their acid, as in
  the original. They went through the motion and nothing came.
- Ultima Underworld II: a thing thrown or dropped onto ice comes to rest, as in the original. It kept moving, made its
  landing sound again and again and could get lost.
- Ultima Underworld II: a smashed chest or barrel spills what it holds, as in the original. Its contents went with it.
- Conversations: a line put into another line has its own placeholders filled in, as in the original. Nelson in the
  second game said "Ah, @GS8, ..." instead of your name.
- Ultima Underworld II: talking reaches as far as you see, with the Talk command and with a right drag, as in the
  original; it stopped at the reach of using.
- An open bag or box no longer shows the invisible things inside it, as in the original. In Ultima Underworld II the
  enchanted box Felix gives showed its spell as "SPEL", and opening it now conjures food, as there.
- A chest or other container emptied onto the floor no longer shows its lock lying there. The second game removes the
  locks first; in the first game the lock falls out unseen, as in the original.
- Ultima Underworld II: a writing the level data put on the wrong side of a door's lintel on level 12 hangs over the
  door, where it was meant to be (Fix bugs of the original; off, it stays as in the original).
- Modern movement: a running jump onto a bench or another low object lands on it, as with the classic movement. Meeting
  the object's side in the air with the feet still below its top stopped the jump there.
- Modern movement: pressing against a solid object sets off the move triggers ahead of you, as the classic movement
  does. In Ultima Underworld II the force field the fraznium gauntlets open stayed shut in Modern, because the trigger
  that lowers it behind you was met last.

## [0.22.1] - 2026-11-20

### Changed
- Ultima Underworld II: a new aid, "Walk through peaceful people" (Gameplay, Aids, off by default), lets you pass
  through the castle's people who are not hostile instead of waiting for them to step aside, in both schemes and
  every motion mode. You can still strike anyone, and someone who turns hostile blocks your way again.
- Character creation: the name box stands in the middle of the page as in the original, and moves up only while
  the gamepad's letter grid is shown (in the first game it always stood at the top). The second game's creation and
  main menu take the gamepad's A, show the game's own pointer, and cutscenes end on the gamepad's B too.
- A thing under a table, or standing on a shelf in the second game, can be looked at and taken again: a 3D model
  counts where the pointer really meets its shape, not anywhere behind it.
- Dropping a thing right in front of a barrel or another 3D object says "There is no space to drop that." as in the
  original; it is put down only on something underfoot, such as a bridge one stands on.

### Fixed
- Ultima Underworld II: the goblin guard of the prison tower accepts the food delivery voucher. Conversations read
  an item's special property the way the first game does, which hid the voucher's text from his check.
- Ultima Underworld II: looking at a scroll or book during a conversation shows its whole text in the answer scroll,
  as in the original, not only "You read the scroll...". A long text waits with [MORE] there. A look at a thing in the
  trade area gives the game's full look, with the scroll's text too.
- Ultima Underworld II: the help's list of teachers no longer says Dupre teaches the sword. His script holds a sword
  lesson that nothing in the conversation leads to; only the axe and the mace are offered.

## [0.22.0] - 2026-11-19

Ultima Underworld II is now a playable alpha: every rule of the game is built and was checked step by step against
the original, and the classic interface is complete. It has not yet been played through from start to end, and its
modern interface is a provisional one for now. Its main menu still says "Work in progress"; the "(i)" beside it says
this.

### Changed
- A door or portcullis that has shut makes its sound, as in the original (Ultima Underworld II: the portcullis its
  own). Doors that shut together sound one after the other, as the original's animation list makes them.
- Modern scheme: a click on the health flask with the free pointer says how poisoned you are, as the classic flask
  does.
- Modern scheme: the automatic key on a locked door can be switched off (Gameplay, Aids), then the key is used by
  hand as in the original.
- Modern scheme: freeing the pointer can open the character panel, the rune panel and the bags, each chosen in the
  Interface window, and locking it closes them again (with "hold to look around": open while the pointer is free,
  closed while the button is held).
- Modern scheme: with the character panel open and the bags shut, the first click on a container in the backpack opens
  the bags with it instead of getting lost.
- Modern scheme: a click on a thing in the shut backpack opens the bags and takes the thing at once; only a click on a
  container is spent on opening it.
- The modern interface's font (modern or original) moved from the layout editor to the Interface window, so every
  preset can use it.
- A new Interface window in the settings bar: the game's texts in the modern font, the modern pointer's mode, the
  windows that come with the free pointer, and the windows' theme and background (until now under Colours). The
  pointer's mode left the modern game menu, and holding the right button to look around no longer applies to the
  gamepad: its right stick button frees and locks the pointer as before. Windows opened by the free pointer are there
  at once instead of sliding in, so the gamepad's pointer lands on the backpack and not on the character panel.
- The narrow sides of door leaves have the original's colour (in the second game a lighter brown), those of secret doors
  the flat colour of their wall as in the original.
- Remastered: the orbs cast shadows like torches and fires, and their sphere glows; fire elementals glow the same way.
- Remastered: 3D models (bridges, pillars, tables, chests and the rest), doors and portcullises cast torch shadows like
  the walls.
- A blow at a portcullis lands on it instead of the wall behind it: it takes no damage, and the weapon wears as in the
  original.
- Ultima Underworld II: looking at a carried item rolls the Lore skill against the original's 8 (the first game's 10 until now).
- Ultima Underworld II: a creature held by Paralyze or a special weapon stays held when struck, as in the original.
- Ultima Underworld II: the special weapons' powers work as in the original (draining life, smiting undead, a fireball,
  holding the foe, opening doors).
- 3D models (bridges, tables, pillars and the like) stand where the original draws them, a quarter of an original unit
  further: a bridge resting on a pillar no longer flickers at its edge (it covers the floor of its square, and the wall
  beside it covers its edge, as in the original), and none reaches into the next tile.
- Remastered: an item or creature behind a pillar, table or other 3D object of its square is hidden by it, as in the
  palette mode.
- A sequence in the view window, such as the death, stays in the window when the help closes and the frame slides
  back.
- Classic scheme: a held button starts a drag after the same distance as in the original, measured in the original's
  pixels instead of screen pixels, so a slight wobble on a large window stays a click.
- Chests, chairs, tables, barrels and the other 3D objects show their painted parts as the original layers them,
  such as the broad metal bands of a chest.
- A creature striking a wall makes only the sound of the missed blow; the wall's own sound belongs to the player's
  blows.
- Ultima Underworld II preview: with "Fix bugs of the original" every enter trigger of a square goes off, so the
  Guardian speaks in Killorn Keep and Miranda can meet the player at one more place, which the original never
  managed.
- Ultima Underworld II preview: portcullises are grey as in the original, and door frames dark inside.
- Ultima Underworld II preview: a recorded sound grows fainter while it plays as the player walks away, and a
  launch sound follows its missile; a blow that lands on a creature or a thing sounds by the player's last weapon,
  as in the original.
- Ultima Underworld II preview: the help's Mantras tab lists the teachers met instead, with the skills each can
  train, read from the conversations.
- Ultima Underworld II preview: the help window slides the picture aside as in the first game instead of covering it.
- Ultima Underworld II preview: the mouse as in the original. A right click with a thing on the pointer only puts it
  down, even in combat mode, a click on the weapon in the weapon hand draws or sheathes it, and a right click that
  jumps while walking by the pointer no longer looks as well.
- Ultima Underworld II preview: missiles, the key gems and the cutting of a line of power sound as loud as in the
  original.
- Ultima Underworld II preview: the trainers raise a skill for a skill point by the second game's rules, conversations
  give experience, ask for the Guardian's signet ring and recharge wands.
- Ultima Underworld II preview: a conversation shows the inventory on the right, and the page before it comes back
  afterwards with its numbers drawn anew.
- Ultima Underworld II preview: conversations can send the speaker elsewhere, turn it into another creature, let it die
  before the player's eyes and make a creature stand apart from its kind.
- Ultima Underworld II preview: the world's schedules run. The castle's people keep their day, doors close in the
  night, the goblins of the tower turn hostile together, and the schedules are saved with the game.
- Ultima Underworld II preview: the story's deaths. The castle's people cannot be killed and call the guards, some
  foes yield and talk, others speak their last words, and the Listener falls only to Altara's dagger.
- Ultima Underworld II preview: killed by the castle's guards, the player wakes in jail instead.
- Ultima Underworld II preview: the view flashes again, red on a creature's critical hit and for traps and spells.
- Ultima Underworld II preview: the Pits of Carnage. Jospur arranges fights and pays the winner, the pit record
  counts, and running away ends the fight.
- Ultima Underworld II preview: traps that make a creature talk open the conversation.
- Ultima Underworld II preview: the levels' own rules on coming and going: the Prison Tower's alarm, Killorn's
  fall, the Academy's telekinesis wand that stays behind, the Tombs freed of the undead after Loth's death.
- Ultima Underworld II preview: the dream plant leads into the Ethereal Void and back, and Killorn Keep counts down
  to its fall.
- Ultima Underworld II preview: with a thing on the pointer the command icons wait, as in the original.
- Ultima Underworld II preview: death outside Britannia fades to black before the blackrock gem, and a level change
  no longer lets the old picture show through the black.
- Ultima Underworld II preview: a creature held by Paralyze stays a creature when the game is saved and loaded.
- Ultima Underworld II preview: the second game's music plays. The main menu has its theme, each world its walking
  themes, the drawn weapon its own, and the map, conversations and sleep choose as the original does. AdLib, General
  MIDI and MT-32 play the second game's pieces with its own AdLib timbres.
- Ultima Underworld II preview: combat has its music (the foe nearly dead, the player in danger), a kill its victory
  theme, death its theme, and jail, the blackrock gem and waking from the Void their own; dying creatures cry by
  their kind.
- Ultima Underworld II preview: the second game's cutscenes play. The title before the menu, the introduction and the
  acknowledgements, with their wide panning backgrounds, palette fades, colour cycling and the subtitle bar.
- Ultima Underworld II preview: the story's cutscenes. The dreams by the castle's clock, the Guardian's taunts after
  a conversation and his speeches on entering new worlds, the final death's skulls in the view, and the ending
  with its two end screens and the credits.
- Ultima Underworld II preview: the music plays on while a saved game loads and changes once the world is there.
- Modern movement: a trigger that lies just inside a wall fires when walking against the wall, as in the classic
  movement (in Ultima Underworld II the way down from level 5 at a dead end).

### Fixed
- Ultima Underworld II: the hint of "Music from recordings" in the Sound window names the second game's folder
  (UW2/Music) and its pieces instead of the first game's.

## [0.21.0] - 2026-11-16

### Changed
- Ultima Underworld II preview: wands and potions used from the pack cast their spells, with the wait between casts,
  the charges and the cracking wand of the original, and eating and drinking make their sounds.
- Ultima Underworld II preview: leeches, the mandolin and flute, the fishing pole, the oil flask and the rock hammer
  can be used from the pack, and fountains in the world, with the second game's own rules and lines.
- Ultima Underworld II preview: containers used in the world are emptied onto the floor, taking someone's property or
  trespassing angers the owners who see it, and the stoppered bottle, the horn and the key gems can be used.
- Ultima Underworld II preview: the vending machines sell for coins, a sleep trap lays the player down, and put-down and
  taken moonstones are remembered for Gate Travel.
- A features.json beside the game tells mod managers and other tools its version and what it supports, and
  Docs/MOD-TOOLS.md describes the Mods folder, order.json and the editor packages for them. The start
  option -mods with a folder reads the mods of that folder for one start, so a tool can try a mod without
  touching the player's own, and the Mods window names that folder. The guide also shows how uwdump
  (in the TranslationKit) checks an editor package the way the game does.

### Fixed
- Ultima Underworld II preview: an open bag's arrows, and the mouse wheel over the modern bags, scroll its contents
  with a thing on the pointer too, as in the original.

## [0.20.2] - 2026-11-16

### Changed
- Ultima Underworld II preview: an Ice grip option under Gameplay, Aids. Off slides as the original, Half lets
  you steer with a drift of about two seconds, Full makes flat ice grip like ground. Icy slopes always push as
  in the original. For every motion mode.
- Ultima Underworld II preview: its own footsteps, other on ice, and swim strokes in the water.
- Ultima Underworld II preview: move triggers set off their traps on the second game's own rules, for creatures and
  thrown things as well: teleports, hidden ones included, damage and poison, arrows and the variables the story
  counts with, doors, changing terrain, created and removed objects, the inventory check and spell traps. Traps behind
  levers, looks and pick-ups and the special traps follow.
- Ultima Underworld II preview: traps are found when looking with the Look icon lit and can be disarmed after the
  question, as are Remove Trap and Detect Trap on a real trap; Open sets off what hangs on unlocking.
- Ultima Underworld II preview: its own trap kinds - jumps, sounds and shaking, skill checks, experience, changing
  floors and walls, oscillating platforms, pits and bridges.
- Ultima Underworld II preview: the triggers on looking, picking up, using doors, opening and closing them, entering
  and leaving squares, pressure plates under the weight on them, and timers.
- Ultima Underworld II preview: wandering monsters, the castle's random ones among them, and the creatures moving on
  while the player is on another level or asleep.
- Ultima Underworld II preview: the first of its special traps - visions, hidden things appearing, force fields,
  thin ice, cycling floors; invisible things are no longer drawn.
- Ultima Underworld II preview: the blackrock gem takes the player to the worlds it opens, and more of the special
  traps: rising and falling pillars, a standing wave, switches flipped by traps, recharged light spheres, graffiti,
  bottle returns, spoiled cure potions, the castle courtyard drying up, Bliy Skup's chamber and the Ethereal Void's
  colour pyramid.
- Ultima Underworld II preview: switches and levers can be used, keys and lockpicks work on doors and chests (a
  fumbled pick can break), and in the default mode a right-click drag takes, talks or uses as in the original.
  A door whose lock sits behind a trap in its chain is locked again (16 doors in the second game).
- Ultima Underworld II preview, modern scheme: a click on the pack cells shown with the bags shut opens the bags and
  is taken there; the use key applies a waiting key or lockpick.
- Ultima Underworld II preview, classic scheme: Use, Look and Get show the red X pointer, as in the original.
- Ultima Underworld II preview: beds, shelves and the large blackrock gem are drawn as the original's 3D models, from
  the game's own table of which object has which model.
  The gem's facets glow for the worlds it has opened, the one it shows stands out, and its body pulses.
- A 3D model reaching into the next square no longer shows its far parts through its near ones (a table's leg
  through its top).
- Things standing on a shelf or beside another 3D model at a wall are no longer cut by that wall when seen along it.
- Ultima Underworld II preview: Telekinesis works switches and other things from afar, as it already took things.
- What can be picked up follows the game's own data in both games, as in the original: plants, fountains, campfires
  and the like stay where they are, and in the second game the key ring and other things can be taken again.
- Modern movement: a move trigger the player only touches while leaning on a solid object fires, as in the other
  modes; the blackrock gem's northern facets could not be entered.
- A floor that rises or sinks under a player standing still takes him along, as in the original: in the first
  game when the bullfrog puzzle is reset, in the second on its oscillating platforms. Before, a rising floor let a
  still player fall through the level, and a sinking one left him hanging in the air.
- Debug panel: the trap log names the square the trigger lies on and who set it off, and keeps a few more lines;
  numbered test marks from a test-focus.json beside the settings stand over their squares.
- Ultima Underworld II preview: the first swim stroke comes right after entering the water.
- Ultima Underworld II preview: the djinn quest's first step, the oil that goes into the mud, thrown or put down.
- Ultima Underworld II preview: things put down in water splash, and things thrown in sound by their weight.
- Ultima Underworld II preview: turning in water and on lava is as fast as on land, as in the original.
- Ultima Underworld II preview: the djinn bottle can be broken, with the daemon's three outcomes, and the view
  flashes where the original flashes it.
- Ultima Underworld II preview: creatures with a bow or crossbow shoot instead of standing in the shooting pose.
- Ultima Underworld II preview: people who want to talk, such as Lord British at the start, open the conversation
  themselves when you face them.
- Ultima Underworld II preview: a new character's game can be saved once something is carried ("Save Game Failed").

### Fixed
- Ultima Underworld II preview: on ice the Smooth and Modern motion can no longer steer at full speed, the slide
  goes on as in the original. On ice the Modern motion bounces off walls as the original does.
- Classic scheme: the icons of the active spells sit where the original draws them, a little higher and spaced
  wider, and the third lies behind the left dragon as there. The modern scheme's Classic frame puts them there too.
- Ultima Underworld II preview: standing on ice under Levitate or Fly the player no longer sticks to walls, he bounces
  off them as without the spell. A bug of the original, fixed under Fix bugs of the original.
- Ultima Underworld II preview: the castle armoury's door turns the weapon behind it into one for the player's best
  skill, as in the original.
- Ultima Underworld II preview, Modern: jump traps throw the player; they did nothing there.
- Ultima Underworld II preview: the levels of the Ethereal Void that have no lighting have no ceiling either, black
  above as in the original.
- A square that a trap closes and opens again no longer shows its things twice (Ultima Underworld II's moving floors
  on level 72 left a copy hanging in the air).
- Ultima Underworld II preview: sounds from effect 100 on, its recorded laughs and voices, play (the effect trap on
  level 72 laughs again).
- Ultima Underworld II preview: the options Fix bugs of the original and Remove exploits of the original, and a
  rules.json in the UW2 folder, now take effect in the second game too.
- A potion with a spell or a scroll with writing put down in water or lava no longer stays there for good: it is
  taken like other things, as in the original.
- A thing thrown into water after bouncing off a wall splashes on the water, not above it.
- A loose thing with a body, such as a fountain, takes a blow like a chest or a pillar instead of letting it through.
- Modern movement: an easy-movement step while levitating or flying high keeps the player in the air instead of
  counting as a step on the floor (in the second game it made footsteps).

## [0.20.1] - 2026-11-13

### Changed
- Ultima Underworld II preview: Create Food, and Summon Demon, whose demon turns on its caster as in the original.
  Rune of Flame and Rune of Stasis lay their runes, which burn or paralyse whoever walks into them, the player
  included. Magic Satellite sends a small missile circling its caster that strikes the first creature it meets.
- Ultima Underworld II preview: its own colour cycling, so what it animates through the palette moves, the runes
  among them.
- Ultima Underworld II preview: swimming, sinking and drowning in water, and lava's burn, as in the first game.

### Fixed
- In the modern scheme the automatic key follows the original's rule: a lockpick is no key, and no key fits a lock
  of number 0. Such doors opened at once, whatever the Picklock skill (GitHub issue 37).
- Create Food and Summon Monster find no room in front of a closed door, as in the original; they placed the thing
  there before.

## [0.20.0] - 2026-11-12

### Added
- The EA app's release is supported: the same game files as GOG's, found in its `DATA` folder.
- The game finds GOG (Galaxy and the offline installer) and EA installations wherever they were put,
  by the folder the stores record in the Windows registry - a GOG Galaxy library on another drive
  included.
- The Game window lists every installation found for the game with its store (GOG, Steam, EA app)
  and shows the save folder in use; a click takes another installation. "Other folder..." replaces
  the buttons "Game folder..." and "Folder of Ultima Underworld II...".
- With the debug keys on, the noclip camera names the level at the top; in Ultima Underworld II the world by its
  name and the level in it.

### Changed
- Saves in a GOG installation with `cloud_saves` are read the way the original's DOSBox sees them: a slot comes
  from `cloud_saves`, and where that has none, from the installation's own save folder beneath it. Saving always
  goes to `cloud_saves`, as in the original. Older saves a GOG Galaxy cloud restore put into the installation's
  folder stay visible. Automatic now chooses the folder the original last played from.
- Settings texts no longer call the project a port, and the Ultima Underworld II note in the Game window matches the
  preview.
- A settings window too tall for its usual place stands in the middle of the screen instead of on its bottom edge.
- Ultima Underworld II preview: the missile spells Magic Arrow, Lightning, Fireball and Deadly Seeker, aimed with
  the aiming pointer as in the original; Deadly Seeker's dart seeks the nearest creature ahead. The target spells on a
  creature - Cause Fear, Bleeding, Smite Undead, Charm, Paralyze, Smite Foe - wait for the target pointer, and their
  mana is paid only when they take; a held creature is drawn grey as in the original. The spells on a thing - Study
  Monster, Mending, Name Enchantment, Open, Detect Trap, Remove Trap, Dispel Rune, Gate Travel, Enchantment - take a
  thing in the world or in the inventory; Enchantment raises a weapon's or armour's tier, recharges a wand, or blows the
  thing up. Roaming Sight lifts the view off the body as in the first game. The mana is paid when the missile
  leaves, a fireball or lightning bolt hurts the whole square it strikes. In the modern scheme the right button frees
  and locks the pointer, as in the first game.

### Fixed
- A wand just picked up now shows its spell and charges when looked at or named with Name Enchantment; until it was
  saved and loaded again it looked like a plain wand.

## [0.19.3] - 2026-11-11

### Added
- *Check for new versions* in the Game window, off by default: the main menu asks GitHub at most once a day
  for the newest release and names a newer one above the version, a click opens its page. Nothing is
  downloaded or installed (GitHub issue 36).

### Changed
- Ultima Underworld II preview: the area spells - Sheet Lightning, Flame Wind, Mass Confusion, Shockwave, Frost,
  Repel Undead and Reveal - by the second game's own table and rules.
- Effects such as explosions, splashes and the sparkle of a spell hang on their point as in the original: every
  object picture is drawn from a fixed point 16 pixels above and 8 to the left, so a picture taller than an
  item's hangs below its point. A spell's sparkle on a creature sits at seven eighths of its height, as the
  original puts it; ours stood above the creatures' heads.
- Motion Modern: a save stores the nearest place the original accepts, and switching from Modern to Original
  or Smooth moves you there. Modern's round body may stand closer to a diagonal wall, a rock corner or a solid
  thing than the original's square body fits, and the original loaded such a save with the player stuck in the
  wall. The difference is usually an eighth or two of a tile.
- Modern scheme: the message scroll can also be made narrower than the original's, to about half its width.
  The plain paper between the rollers is taken out, the rollers and the compass's pedestal keep their shape,
  and the inspector's *Width* shows the scroll's own width now, 320 for the original's (GitHub issue 29).

## [0.19.2] - 2026-11-11

### Added
- Modern scheme: a bag opened again opens the bags inside it that were open when it was closed.

### Changed
- Portable: a copy made portable with `portable.txt` or `-portable` takes your settings, game folders,
  MT-32 ROMs and mods along at its first start, as *Make portable* does. An empty `UserData` folder made by
  hand starts fresh (GitHub issue 32).
- The music remake is credited as Pieces of 8-Bit's HQ Remakes, with links to their YouTube channel and
  Nexus Mods page.

### Fixed
- Modern scheme: after closing every bag window one by one, Escape opens the menu at the first press again
  (GitHub issue 27).

## [0.19.1] - 2026-11-11

### Added
- Modern scheme: the original's scroll for the messages can be made wider in the layout editor, by dragging
  its right edge or with the scroll's *Width*. The paper between the rollers grows to the right, the rollers
  keep their shape, and the text wraps at the new width (GitHub issue 29).
- Modern scheme: beside a locked door's name under the crosshair a small key shows - the picture of the key
  in your bags that fits it, or a plain key with a red X where none does. When the key opens the door by itself, the
  scroll names it (GitHub issue 30).

### Changed
- Modern scheme: the crosshair no longer names a closed secret door, nor shows a gamepad hint for it - it
  looks like a wall, and in the original only a deliberate Look reveals it. Looking at it and using it work
  as before (GitHub issue 31).
- The program no longer asks Unity to send hardware statistics (a Unity player setting that had been left
  on; in a test no connection was seen either way).
- The README lists what the Unity engine itself still writes outside the `UserData` folder of a portable
  copy (its log, window settings in the registry, crash reports) and how the log can be moved.

### Fixed
- Bow, crossbow and sling shoot as fast as in the original: after a shot the next draw can start at once.
  Until now the hidden follow-through of a blow ran first, three quarters of a second per shot.
- The title music no longer loops for ever: its loop ends where the piece says so, as in the original, after
  about two minutes. In the game a random level theme follows, in the main menu the fourth theme
  (GitHub issue 34).
- Classic scheme: holding 1 or 3 keeps tilting the view, as in the original, instead of one step a press
  (GitHub issue 26).
- Modern scheme: a bag window lying over the character panel or the rune panel takes the pointer, so the panel's
  handle no longer lights up or opens through it (GitHub issue 25).
- Modern scheme: freeing the pointer after the full map no longer shows the map's quill for a moment
  (GitHub issue 28).
- Modern movement: a jump from against a wall no longer carries the run's speed into it, so it goes up
  instead of hurting. A wall only brushed in the air, more than 60 degrees off head-on, counts only the
  speed into it; a jump more head-on hurts as in the original (GitHub issue 33).

## [0.19.0] - 2026-11-09

### Added
- A Mods window in the bar: every mod in the folder `Mods` in its load order, each with a switch and Up
  and Down, and beside the list the chosen mod's description or readme, its authors, credit and
  licence, and whether it is loaded or why not. The order and the switches are kept in
  `Mods/order.json`, which another program may write too; changes take effect at the next start or
  load. It replaces the mods line of the Game window.
- Mods made with the Underworld Editor (Avalonia), its `.uwmod` packages (mod format 2), work as they are:
  put the file into the folder `Mods`. Their changes are applied to a copy of the game's files that the
  game then reads, never to your installation; each file is checked against the original it was made
  for, so a mod for another release, a damaged one or two mods changing the same file are refused, with
  the reason in the log. A new start square the mod sets is followed.
  `uwdump uwmod-check` in the Translation Kit says whether a package fits your game and what it changes.
- Widescreen weapon pictures: a picture pack in `Mods` paints the weapon on where the original ends at
  the edge of the old 4:3 view, in the modern scheme and Classic Wide. A pack holds only the painted
  pixels; the original's come from your own game. The left hand mirrors the right. A pack lying there as
  a folder is read anew at every load, so a painter sees a saved picture at once.
- For painting such a pack, the Translation Kit has the folder `Widescreen weapons` with two files to
  double-click on Windows: one makes a folder with the pictures to paint, guides that show where each
  picture lies on a wide screen and where it is cut off, and the game's palette; the other turns the
  painting into a checked pack. The same steps as commands: `uwdump weapon-guide`, `pack-strip` and
  `pack-check` (GitHub issue 16).
- A save game remembers the editor's mods it was made with; loaded with other ones, the message window
  says which are missing and which are new. The original's save files stay as they were.
- With music from recordings, a piece that a mod changed plays on the music device instead, so the mod's
  music is heard.
- The control scheme at the right end of the menu bar: *Original* and *Modern*, each with a small
  picture, the one in force lit. A click switches at once, as Shift+F2; the keyboard and the gamepad
  reach it as the other items of the bar. It replaces the Scheme row of the Game window.
- Game-text packs can carry a checksum line (`#@`) before each entry, made from the English text the
  entry translates. Where the English is different - a mod changed it, or another release of the game
  has it - the game keeps the English instead of a translation that no longer fits. Packs without
  checksums work as before; `uwdump strings-checksums` adds them, and `uwdump strings-template` writes
  them. Docs/TRANSLATING.md explains it.

### Fixed
- A new character at a start square other than the original's stands on that square's floor, as the
  original puts it, instead of falling from the original start's height.
- The title music starts with the first company logo, as in the original, not only at the title screen.
- Settings changed after *Make portable* in the same session were lost at the next start.

## [0.18.0] - 2026-11-09

### Added
- Portable: with an empty file `portable.txt` beside the program, or "Make portable" in the Game window,
  the settings, the extracted game files and the mods live in a folder `UserData` beside the program.
  Paths to the installation on the same drive are kept relative, so a USB stick may change its letter.
  The save games stay in the game's installation.
- A mod folder: `Mods` beside the settings, with a line in the Game window that says what it holds and
  buttons for the folder and, where a mod was not loaded, for the log that says why. Mods are folders or
  zips with a `mod.json`; the `.uwmod` packages of the Underworld Editor (Avalonia) are recognised. Nothing reads the
  mods yet - the first pack, the widescreen weapons, comes next.
- `uwdump weapon-frames` in the Translation Kit: the weapon pictures sorted by weapon and move for
  painting, each still named after its picture (GitHub issue 16).
- A new game starts at the square the program holds, so an editor that moves the start is followed.
- The layout editor: a collapsed character or rune panel's handle can be dragged up and down; the panel
  stays docked and opens there, and an outline shows how large it will be.

### Changed
- The modern interface makes room: in the Modern preset the character panel stands at the bottom edge;
  the backpack moves aside only where the panel reaches down to it, and climbs over the action bar when
  pushed onto it; the bag windows start a new column at the bottom where the panel is in the way; the
  minimap and the active spells move beside an open character panel instead of hiding; the flasks and
  the message box move beside a low rune panel; a docked panel starts below an action bar placed over it.
- The classic font's choice is kept in the settings file, no longer in the Windows registry.

## [0.17.0] - 2026-11-08

### Added
- The help's Mantras and Spells tabs show what your character has learned in the game: a mantra or a spell the
  manual does not name appears once a book, a writing or a conversation has told of it, or once it is chanted
  or cast, with where it came from, and the tabs count what is still to find. Some spells are only half known
  until cast; the incense visions' letters are noted in the order seen. The modern rune panel's spell list
  follows what is known (GitHub issue 19).
- A Gameplay window beside Game: the bug fixes, the exploit option, choosing the attributes, and "Show every
  mantra and spell in the help" for those who want all of them at once.
- "Lizard words" in the Gameplay window: the lizardmen's words with their meanings in brackets, in their
  conversations - "Bica [hello, goodbye], sor'click [stranger]." Learned shows the words Murgo has mimed for
  you (or his name, guessed right) and lists them in the help's Mantras tab, kept with the save game; All shows
  every word; Off is the original (GitHub issue 20).
- "Skill raises" in the Gameplay window: a skill's mantra at a shrine raises it by one to six points, partly by
  chance. Highest always gives the most the attribute allows, so there is no need to reload before a shrine;
  Fixed rolls once for each chant, so reloading brings the same result; Off is the original. Trainers in the
  second game work the same way.
- Subtitles in cutscenes: with a translation chosen (Auto), or always (On), the intro's spoken lines show their
  text too, held until it can be read. Where the recording says something else than the written line, the
  subtitle gives what is said.
- For translations: the words painted into the game's pictures - the options panel's buttons, the stats page's
  labels, the map's Level, ERASE and CLOSE - are written anew in the language, or a translator brings pictures
  of their own (`uwdump picture-template`). Without a picture of the main menu's captions they are written as
  text over it. A Chinese, Japanese or Korean translation sets its classic texts in the modern font, with the
  system's input method. The Language row names each language in its own words; English stays English.

### Changed
- The stats page's labels (STR to EXP) follow the modern font where it is chosen, and its lines from the left
  keep their edge in it.
- The modern Character panel no longer shows the classic page's empty weight stone, which looked like a missing
  number: the modern scheme shows the weight above the backpack (GitHub issue 22). The panel's right circles
  no longer get doubled edges on a wide panel.
- The music recordings play on an audio source of their own, no longer beside the synthesizers' one, which
  Unity warned about - a possible cause of rare crashes.

### Fixed
- Trisch on level 4 no longer repeats "I beg of thee, let me but look at it." a dozen times when you refuse to show
  him the Taper: one plea a refusal, as in the original.
- Using a wall writing no longer casts a spell from its text number (the ORA writing on level 3 played an incense
  vision): it shows its text, as the original does.
- The map's level number sits where the original puts it; it was two pixels too high and one to the right.

## [0.16.7] - 2026-11-07

### Added
- H hides the whole interface and the weapon in the modern scheme for a clear view, and shows it again; a
  window, the menu or a conversation brings it back too. Not in Classic Wide, where the view is the frame's
  hole. On a gamepad the menu button held does it, tapped it opens the menu as before. The key can be
  changed in the Controls window.
- The modern message box can fade its lines out a few seconds after they appear: "Fade out" for the
  Messages part in the layout editor, never by default (GitHub issue 18). The second game's modern lines
  follow it as well; they used to vanish after six seconds.
- "Remove exploits of the original" in the Game window, off by default: with it on, the debris of a broken
  potion or scroll no longer casts the potion's spell for ever, a known exploit of the original.

### Changed
- A thing that breaks on hitting a wall or the floor, or burns in lava, becomes a pile of debris that
  flies on, as in the original; it simply vanished. A fireball's pile keeps what the original keeps.
- Ultima Underworld II preview: a thrown thing keeps the wear of every hard impact, so it can break after
  enough throws, as in the original; its debris starts at the original's quality.

## [0.16.6] - 2026-11-07

### Added
- uwdump palette writes the game's palettes from your own game folder as a GIMP palette (.gpl) and an
  Adobe Color Table (.act), the same colours as its PNGs, for painting new pictures (GitHub issue 16).

### Changed
- Ultima Underworld II preview: worn armour, light and motion items act the moment they are put on, and
  a cursed worn item strikes then, down to 3 hit points as in the original; they waited for the next tick.
- Ultima Underworld II preview: Acrobat softens falls, creatures turn to a drawn weapon, mushrooms make
  one hallucinate (the first after starting the program scrambles the walls, as in the original), and
  swimming, lava and floating make the player louder; these read the first game's idle character.
- Ultima Underworld II preview: F7 turns the panel and F8 casts in the classic scheme, as in the original;
  F1 to F6 only act without Shift, Alt or Ctrl, and Ctrl+M opens the music page.
- Ultima Underworld II preview: the menu bar offers every page over the options panel and the main menu,
  and only there, as in the first game.
- Ultima Underworld II preview: the help's Map tab shows the level's map with its notes, and the Stats
  tab lists the unspent skill points with the skills, as the original's panel does.
- Ultima Underworld II preview: past 9600 experience no level comes any more, as in the original (only
  exactly 9600 reaches level 16); the help says so instead of "0.0 to go".

### Fixed
- The Controls window's keyboard tab ran slowly, the pointer lagging: it named every key anew each
  frame; it now keeps the names and draws as fast as the other windows (GitHub issue 17).
- A game saved high above the floor (on a bridge, in mid-air) loaded on the floor below; the player now
  stands at the saved height, as in the original.
- The help's note on skill points said one every 3000 experience; it is 300 (150 in the second game).
- Ultima Underworld II preview: typing in the debug tools' search or the help's notes walked the player.
- Ultima Underworld II preview: switching to the modern scheme over the options panel lost the pointer.

## [0.16.5] - 2026-11-06

### Changed
- Ultima Underworld II preview, modern scheme: R draws and puts away the weapon, as in the first game;
  it was always out.
- Ultima Underworld II preview, modern scheme: the active spells show at the top right, as in the first
  game; with the bags or the rune page open a left click names one, a right click ends it.
- Ultima Underworld II preview: the help's spell list shows which runes are in the bag and lays a spell
  into the hollow with a click, as in the first game.
- Ultima Underworld II preview: the motion spells work on the walk (Leap, Slow Fall, Levitate, Water
  Walk, Fly), and Bouncing makes every landing bounce back up as in the original; their icons show.
- Ultima Underworld II preview: a fall onto ice or snow no longer stops dead as in water; one bounces
  there as on any floor, as in the original.
- Ultima Underworld II preview: falls and jumps into a wall hurt, as in the original; they were only
  counted.
- Ultima Underworld II preview: the view bobs while walking and while floating with Levitate or Fly, as
  in the first game.

### Fixed
- The modern scheme's Classic preset in a window narrower than 4:3: the frame shrinks to fit, black above
  and below, as the classic scheme does; it ran off at the right.
- In the modern scheme's Classic preset at 4:3, the dragons covered the conversation's answers; they
  now lie behind the conversation while it is open (GitHub issue 15).
- Classic Wide and the classic screen in widescreen: a few black pixels of the view's rim stood in the
  view near its bottom corners since 0.16.2.

## [0.16.4] - 2026-11-05

### Fixed
- The help's document buttons wrap into a second row when the help is narrow, as beside the classic
  screen; every name was cut there.
- Closer to the original: Tremor tests the spot where a boulder is made, and where it does not fit (in a
  diagonal wall) the boulder is usually not made; one could hang in the wall above the floor.

## [0.16.3] - 2026-11-05

### Added
- The Steam version of Ultima Underworld, out since 5 November 2026, works as well: it carries the
  same game files as GOG's, its CD image named `game.bin`. The game finds it in your Steam
  libraries by itself, the game folder dialog takes a folder with `game.bin`, the manual is found
  in its Extras folder, and the save games are those of its `UNDEROM1` and `UNDEROM2`. Started from Steam
  through the game's launch options (see the README), Steam Cloud keeps the saves in step.
- The help's Manual tab shows all of the running game's documents it finds: the manual, the reference
  card, the map, the Memoirs of Cabirus (UW1) or A Safe Passage Through Britannia (UW2), and the
  cluebook - the Steam version brings them in its Extras folder. A row of buttons picks one, each keeps
  its page, and the cluebook asks once before it opens.
- Ultima Underworld II, still a preview: more spells - Speed, Portal, Restoration, Locate, Cure Poison,
  Telekinesis, Tremor, Freeze Time, Armageddon, Dispel Hunger and Map Area -, the Scintillus Academy
  where mana does not come back, and Iron Flesh glazing the djinn's mud. In the modern scheme Z opens
  the rune page; a click on the hollow below it, or F8, casts. Not yet: missiles, area and target
  spells, creating, Roaming Sight. See Docs/UW2-PLAN.md.

### Fixed
- A trap that creates a creature puts each new one beside the last when the spot is taken, as the
  original does; pressed several times (the switch near the ankh on level 3), the giant rats or
  skeletons all stood in one spot and could not move.
- The debug keys Shift+F7 (jump) and Shift+F10 (spell list) work at once again; since 0.16.2 they
  did nothing until the debug panel's Tools tab had been opened.
- Ultima Underworld II's modern scheme: the cross pointer over the rune page, and no blow while it
  is open; the flasks' values, the lines and the action bar are sharp at any size.

## [0.16.2] - 2026-11-05

### Added
- The Classic preset of the modern scheme comes at 4:3 too: in the game menu "Classic" has
  "Wide" and "4:3" beside it. "Wide" is Classic Wide as before, "4:3" keeps the original's frame
  in the middle of a wide screen with the modern controls - no need to set the desktop to 4:3
  for it.

### Fixed
- A container inside a container taken from the floor kept its things only on that level: opened
  or saved on another level, it held whatever lay there instead, such as a lever or a mist cloud
  (reported on the forum: the ingredients of a stew in a bowl in a bag became a lever). Everything
  in a container now comes along when it is picked up or given to you.
- The widened classic frame (Classic Wide, and the classic screen with "Classic screen
  widescreen") keeps the original's one-pixel black rim round the view and its outlines at the
  vines and the ledge; the view showed through there. In the modern scheme's Classic preset the
  view now has the original's centre, as the classic screen: it stood two rows lower. Its
  message scroll keeps the chains behind the upper rollers.
- Closer to the original: the backpack's and an open container's things are drawn at their full
  16 by 16 pixels on the classic screen, as the original draws them; they were squeezed into 14.
  The third of the second row sits a pixel further left, as in the original, in both schemes.
- A change of the colour help in the Colours window now reaches the whole game picture at once:
  the classic screen, the panels, compass, map, flasks and the mouse pointer kept their old
  colours until a restart.

### Changed
- In the modern scheme's Classic preset F switches between the original and the modern font, as on
  the classic screen: the message scroll and the texts of the pieces follow it. The interface font
  of the layout editor stays for the other presets.
- The rune hollow in Classic Wide has no outline any more; the black rim around it is gone.
- The debug keys (noclip, the level keys, the debug display and its tools) are off by default
  now, so a key of your own on N or Page Down no longer flies the camera as well. "Debug keys on"
  at the end of the keyboard tab under Controls switches them on, and there they can be changed
  like every other key; a debug key whose key you already use is left empty. They are listed at
  the end of Docs/CONTROLS.md. P, which moved the character to a fixed test spot without asking,
  is gone; in noclip Page Down now goes a level deeper and Page Up back up.
- The Controls window no longer reports Shift+F2 as clashing with F2.

## [0.16.1] - 2026-11-04

### Added
- The main menu shows the version in its bottom right corner, so you can name it in a report.
- Two new rows in the Remastered effects window: Ambient light, how bright the world is without a
  light of your own, in Remastered and Palette colours; and Light colour for Remastered, warm as
  before, cooler or white.
- Translations: sound tags for the articles that change with the next sound (French "l'homme",
  Italian "lo zaino"), given by a word's first letters in the language file and corrected per name,
  and "named" in a creature's look can agree with the kind ("nommée"). TRANSLATING.md now also
  explains how the creature names of block 7 join the look. Asked for by the French translator.

## [0.16.0] - 2026-11-04

### Fixed
- Bugs of the original that can cost you the game, behind a new option "Fix bugs of the
  original" in the Game window, on by default: Goldthirst gives the jeweled axe for a gold nugget
  as a first gift too, and no longer hands out the password to his treasure chamber without a
  gift; Judy can no longer be pushed into the lava next to her, by you or a creature, which
  ended the way to the Key of Love; and a save in which the original lost an object when you
  tried to pick up part of a stack that was too heavy ("Problems in object list") is repaired the
  next time it is saved. All three are known bugs of the original, listed in a wiki.
- The jailor on level 7 no longer leaves the game stuck in the conversation after you bribe him
  to open the inner gate, and a conversation that runs into an error now ends instead of hanging.
  Reported on Reddit.
- Cutscene subtitles no longer run off the sides of a 3:2 screen with the 4:3 pixel shape on, and
  in a tall window they stand under the picture instead of at the bottom edge. Reported on Reddit.

### Changed
- Built with Unity 6000.6.8f1, which fixes a security issue in the Brotli decoder
  (CVE-2026-111497). The game never used that decoder.

## [0.15.2] - 2026-11-03

### Fixed
- Palette colours is no longer black without a light of your own, which hid the start of the game
  and left Gamma without effect. You now see about as far and as dimly as in the original.
  Reported on Reddit.
- A click on the help window no longer reaches the world behind it.

### Closer to the original
- Passing out shows a short black.

### Added
- Ultima Underworld II, still a preview, has come a long way again: the player's death, food,
  sleep and drink, carrying, the day clock and the compass report; blows with sword, mace and fist
  with their blood, wear and sounds; bows, slings and throwing; torches and lanterns that burn down;
  the look with conditions, owners and walls; the original's sound effects; the rune shelf and the
  first spells: light, motion, armour, protection and healing. Not yet: the other spells, potions
  and scrolls, the traps. See Docs/UW2-PLAN.md.

## [0.15.1] - 2026-11-01

### Fixed
- The modern conversation stopped showing new lines once its history passed about 2100 letters, for
  the rest of that conversation, in both games. Reported on Reddit with Vernix.

## [0.15.0] - 2026-11-01

### Added
- The layout editor has a Save button: it keeps the layout as it stands and the editor stays open.
  Leaving still asks about changes that were not saved. Asked for on Reddit.
- Translations: a letter the classic fonts lack now shows as its plain letter instead of vanishing
  (e for e-acute, oe for the ligature, ' for the curly apostrophe), and a text field that does not
  take a typed letter takes its plain form. A language's own font still goes first. Asked for on
  Reddit.
- Ultima Underworld II, still a preview, now says so in its main menu, and has come a long way: its
  map with notes and map scraps, its conversations and trading, the modern interface with the action
  bar and one modern conversation for both games, its creatures with their rules, and first
  fights with them. Not yet: magic, the player's death, the traps. See Docs/UW2-PLAN.md.

### Changed
- The setup windows stay on the screen with long texts. Game, Sound and Colours move up and then
  scroll above their buttons, the Game window is wider, a row of choices, a switch and a label in the
  key lists wrap, the menu bar takes a second row, and a tab of the Controls window scrolls as a whole.
- The game menu of the modern interface grows with its longest text.
- The test language `-language pseudo` is twice as long, the extreme case.

### Closer to the original
- A jump does nothing while swimming, by key or by mouse, as in the original. Issue 11.
- Water walking stands on the water: no swimming, the view stays up and the fight mode can be
  used. Cast in the water, it takes you up at once. Issue 11.
- A conversation's trade: a side worth nothing counts as the original counts it.
- At [MORE], Shift, Ctrl and Alt alone are no key any more, and a text ending at a [MORE] leaves its
  line empty as in the original.

### Fixed
- The E key of the modern interface could fill a bag inside a bag past the outer bag's limit. Issue 13.
- After a loaded game, switching to the other game showed an empty main menu, and switching back led
  into the old game.

## [0.14.0] - 2026-10-30

### Added
- Palette colours, a third way of drawing the world beside Palette and Remastered: the real light
  and shadows of the Remastered mode, drawn only in the original's colours and with its dither. The
  light decides how bright a pixel is, the original's light table its colour. Fires and torches
  throw their shadows here, which the Palette mode's own effects cannot. Asked for on Reddit.
- Dither grain, a slider in the Graphics window: the size of the dither in pixels of the picture, or
  the original's 320x200 pixel. At 1 px it follows the world's resolution. Asked for on Reddit.
- Shadow brightness, a slider in the effects window: how dark the player light's shadows get.

### Changed
- The Graphics window has two rows instead of the four detail levels, which mixed what is drawn with
  how many effects: Mode (Palette, Palette colours, Remastered) and Effects (Off, Subtle, Full,
  Own), set alike in every mode, with one Effects... button. It can be moved by its title row, to see
  the view while choosing. Low, Medium, High and Very High stay in the classic options: Palette,
  Palette colours, Remastered, Remastered with your own values. A file of settings is taken over.

### Closer to the original
- Walls, floors and ceilings in the Palette mode are shaded as the original shades them: by the
  corners of each polygon, in its own view space, stepped across on the screen. The round circles
  around the player are gone. The dither itself lies a little differently, see Docs/DEVIATIONS.md.

### Fixed
- A light's shadows went out as soon as you stepped out of its reach, with the lit wall in full view.
- The chosen save slot in the classic options stayed dark while its name was typed.

## [0.13.1] - 2026-10-30

### Added
- Gamma, a slider in the Graphics window under View: lifts the dark tones of the 3D view while
  black and white stay where they are, so small objects in dark corners show. It works in both
  render modes; above Low the Remastered lighting leaves much of a level dark, and there was no
  way to brighten it. The interface keeps its colours; 1.00 is the picture as drawn, Orig. puts it
  back there. Asked for in issue 9 by TinkerNightmare - thank you.

## [0.13.0] - 2026-10-29

### Added
- Ultima Underworld II, an early preview. With the second game in the same GOG installation, the
  Game window (menu bar on the main menu) switches to it. What there is: its main menu, its
  character creation, Journey Onward with the saves of the DOS game, and a walk through
  Britannia on its own motion (doors, stairs and teleports between levels, ice and currents)
  with its game screen - the scroll, the compass, the command bar, the flasks, the inventory with
  its containers and runes, the statistics page, and the options with saving and restoring; the
  saves load in the DOS game and back. What there is not yet: its rules (creatures stand, no
  fighting, no spells), conversations, the map, sound and music, the cutscenes, and the modern
  interface (the modern scheme walks without one). Ultima Underworld I is unchanged by it.
- Save folder, a row in the Game window: Automatic, GOG's cloud_saves, or the installation's own.
  GOG's current installers have DOSBox write the saves to a cloud_saves folder beside the game;
  Automatic takes the folder with the newest save and finds those, as the DOS game does.

### Closer to the original
- Items and creatures keep their height when the view looks down; they were squashed. The
  original draws a sprite as a flat picture facing the screen. Found by Reddit user
  Realistic_Koala5531 - thank you.
- Looking up and down in the classic scheme: four steps of 5.6 degrees each way, up to 22.5 (was
  three of 15), and sprites a little smaller the further the view tilts, as in the original.
- Items and creatures in the original's proportions: a sprite's pixel is a quarter taller than it is
  wide (4 to 5), as the original scales them; items stood too wide, creatures a little too tall.
- The view from where the original sees: the eye at the original's height, and the camera a little
  left of and above it, as the original's camera offsets it; the picture centred where the
  original centres it. Close up, creatures and walls had stood too high and too far left - Drog on
  level 1 by a tenth of the view.
- Sound effects last as long as in the original: the length was read the wrong way round, so
  some sounds held until the program ended and others were cut to a twelfth of a second.
- Dice roll as the original rolls them (the random number scaled to the sides, not the
  remainder); the spread is the same, the single throws are the original's.
- A save's PLAYER.DAT is enciphered with the key DOS takes from the character's name; older saves
  of ours carry a fixed key until saved again (both load either way).

## [0.12.0] - 2026-10-28

### Added
- Modern motion, a third choice under *Motion* beside Original and Smooth: you slide along walls
  and round corners, posts and doors instead of sticking, the view no longer turns when you run
  into a wall, and backwards and sideways run at three quarters of the forward speed (the slow
  walk slows them too). Jumps, steps, ledges, falls and their damage, bouncing off a wall in a
  jump, water, lava, the spells of motion, move triggers and doors work as in the original - a
  hard jump stays as hard as it was. It has its own *Response*, at once by default, and works in
  both control schemes. It is a motion of its own, checked against the original's on all nine
  levels before it was played.

## [0.11.0] - 2026-10-27

### Added
- Music from recordings: your own recordings of the music, one file per piece in the folder
  UW1/Music the Sound window opens, play in place of the AdLib, General MIDI or the MT-32. Each file
  is named by the number of the game's piece (01.ogg the introduction, 15.ogg Maps and Legends;
  Ogg Vorbis or WAV); a piece without a recording plays on the device as before. The remake by
  Pieces of 8-bit on Nexus Mods uses these names and can be copied in as it is. Suggested on Reddit.
- Steam Deck button names and glyphs for the gamepad (Controls, Gamepad tab): A B X Y, L1 R1,
  L2 R2, as the Deck prints them.

### Changed
- A folder per game beside settings.json, for Ultima Underworld II later: what belongs to the
  game lies in UW1 - the rules.json and the music recordings. A rules.json from an earlier version
  moves there by itself on the next start (if UW1 holds none yet). settings.json, graphics.json
  and the MT-32 ROMs stay where they are, for both games.

### Closer to the original
- Remastered: a pillar or chest standing in a tile with a diagonal wall is no longer covered by
  that wall; the original paints the wall with its tile, before what stands in it.
- Land creatures keep stopping at lava edges after a fire elemental or another lava-proof
  creature has moved; only fliers keep the original's quirk (they count lava as costly on their
  paths once Tyball has moved).
- A container that holds something valuable at any depth, not only one level down, is spared
  when it lands in water or lava, burns, or is cleared away for room.
- Creatures searching for a path give up where the original does (a search wave stops at 64
  tiles).
- Cutscenes: Escape on the title counts as a key, as in the original's script; a repeat plays once more, as in the original (the
  final death's skulls flash 11 times), and the lines and fades before it are not run again on
  each pass; the intro's erase command takes the subtitle away.
- A creature's alarm after the player's blow ends one tick earlier, as in the original.

## [0.10.0] - 2026-10-26

### Added
- Languages: the Language row in the Game window chooses the language, and the change takes effect
  at once - menus, windows, the HUD and the game's messages switch without a restart (lines already
  in the message scroll stay as they were written).
- German for the port's own texts: menus, settings, help, the modern interface and the sentence
  frames (`Languages/de.tsv`).
- The game's own texts can be translated too: a language file `Languages/<code>.strings.tsv` beside
  the game is laid over the texts of your own copy of the game. The project ships no such file -
  the game's texts belong to their rights holders, and a translator publishes a translation of
  them on their own.
- Grammar for translations: articles, cases, genders and plurals per language, names placed inside
  a sentence where the language needs it, and plural rules for many languages.
- The classic fonts draw ä ö ü Ä Ö Ü ß in the original's style, and they can be typed in names,
  map notes, save names, mantras and conversation answers; the gamepad's letter grid gets a row
  of them when the language uses them.
- For translators: `Docs/TRANSLATING.md` and a Translation Kit beside every release
  (`uwdump` without installing .NET, templates and the German file as an example), with
  `uwdump text-template`, `strings-template`, `validate-tsv`, `fit` (labels that would be clipped
  in the classic look), `looks` and `typed-words`.
- Prepared for other scripts: a language can name a fallback font (a system font, e.g. for
  Cyrillic or Chinese) and turn on the system's input method; such a language still needs a font of
  its own for the classic look.

### Fixed
- Looking at the ceiling says so instead of "a stone floor".
- The modern E and the pad's A use a decoration that cannot talk (the double door on level 1)
  instead of offering to talk to it.

## [0.9.2] - 2026-10-26

### Closer to the original
- Hit points and mana are whole numbers, as the original keeps them.
- What a conversation sets for hit points, mana, hunger and poison is kept as it is, even above the
  maximum, as the original stores it; until now it was cut to the maximum.
- Creatures measure distances with the original's square root and aim casters and archers by its
  angle table: a follower catching up and a shot from close by may land a little differently.
- The pause between two spells runs on the game's clock: time in a conversation or a menu no
  longer counts.
- The player's noise dies down at a fixed rate in game time, a quarter of a second per step - after
  stopping, a sneaking player is quiet again after about four seconds (Docs/DEVIATIONS.md).

### Added
- The rule set: an optional rules.json beside settings.json changes the game's numbers - combat,
  magic, experience, vitals, sleep, creatures, respawn, motion, trade, inventory, lights, the
  original's quirks and our deviations as switches (`uwdump rules-template` lists every key with
  its default). Without the file the game plays as before; a bad entry is reported and skipped.
- A second look for the game's windows: Colours - Window theme Stone, in the colours of the game's
  icon - the rune stone's grey-brown with a faint torchlight, ember-coloured highlights, lit edges -
  with the background as a gradient or a cloud pattern. Stone is the default; Plain, the look so
  far, is one click away.
  The HUD's panels and bags keep their own colours.

### Changed
- The Remastered effects window is a window like the others (and follows the window theme) instead
  of the marbled options picture. Graphics shows Custom, the own values, as the current level; the
  new button Remastered effects... beside Palette effects... opens the window and switches to
  Custom. In the classic options Very High opens the menu bar with the window.
- The Controls window is taller and shows more of the keys at once.
- With F10 and the arrow keys, Left and Right now change a selected slider (by its step, held to
  repeat), and a list scrolls along with the selection.

### Fixed
- Remastered: a creature behind a door or portcullis in the same tile - Urgo in his cell on level 3 -
  no longer stands in front of the bars.

## [0.9.1] - 2026-10-25

### Closer to the original

- Cutscenes take a click as the original does: it jumps to the scene's next mark, with the pictures
  in between run unseen, or ends a pause. In the dreams the picture now moves on with the subtitle.
  The intro skips three frames the original skips too.

### Fixed
- Clicking on through the intro no longer lays the spoken lines over each other.
- Night Vision turns the world grey in the Remastered mode too.
- Changing the colour help during a hallucination takes effect at once.
- The open Sound dialog no longer writes the settings file over and over.
- The modern scheme's right Ctrl+R no longer draws or sheathes the weapon besides opening Restore:
  while Ctrl holds a shortcut, its letter does nothing else (both schemes, rebound keys too).
- One press of Escape, Start or the pad's B closes only the topmost thing; Escape that cancels a
  key rebind no longer closes the game menu, and no hotkey fires while a key is being rebound.
- Shift+F11 no longer changes the brightness as well.
- In the classic count prompt the pad's RT takes one and LT all, as the mouse buttons do.

### Changed
- The menu bar's Game and Graphics items open windows like the other items instead of drop-down
  menus. Graphics: the detail level, Palette effects..., widescreen, view angle and the world at the
  original's resolution. Game: the game folder, the control scheme, the three switches and Quit.
- In the Remastered mode the Light spell shines yellowish like a torch; Daylight stays white.
- A click during a cutscene's spoken line still moves on, and it also ends the final death's
  blinking skulls - the original takes neither (Docs/DEVIATIONS.md).
- The menu bar's windows, the help window, the layout editor, the game menu and the gamepad's
  letter grid are drawn by the game's own interface instead of Unity's immediate-mode GUI. They look
  as before; labels and buttons size themselves by their text, and the notes, the folder path and
  the save name are typed in fields of their own (paste works, selecting and copying does not yet).
- THE GAME'S OWN MOUSE POINTER: in the running game the pointer is the game's, moved by the mouse
  as under DOS, with the system pointer captured and hidden; the menus and setup windows free the
  system pointer. New setting Controls - Pointer speed (25 to 400 %; 100 % is one mouse step per
  screen pixel, without acceleration). Alt+Tab lets the mouse go; the click that comes back does
  nothing in the game.
- The easy movement (Shift or Alt with the walk keys) follows the walk and turn keys when they are
  rebound; X stays its own key.
- The pad's A, X and B in the count prompt, the split box, the yes/no question, the main menu and
  character creation follow a rebind of the pad's click, right button and back.
- The debug display (Shift+F1) is clearer: sections that fold, values that light up when they
  change, and the Shift+F7/Shift+F10 tools as its second tab.
- Internal: rendering, audio, input, menus, settings, the help window and the cutscene player are
  restructured (code cleanup phases 6, 7, 8, 8b and 8c). Underworld
  Revisited's own texts are in one table and can be translated with a language file beside the
  game (Languages/<code>.tsv).

## [0.9.0] - 2026-10-24

### Closer to the original

The view and the pointer
- The classic view has the original's field of view: 74.7 degrees across its 113-row window, from
  the numbers the original sets up its window with. Walls no longer look a little too far away.
- While the left button is held in the classic view, the pointer stays inside the original's view
  window and no longer runs past its edge or into the rune hollow below it.
- The rune shelf takes a click anywhere in its cells, without gaps between the runes, as the
  original's (both schemes).

Combat
- The power gem pulses as the original's: for a bow or a sling from the moment the shot is ready,
  for a blow once it is fully charged.
- With no arrows or sling stones the attack is refused at once, without a wind-up.
- Walking into water in the middle of a charged blow puts the weapon away with its own animation.

Things
- A trapped thing that was carried and dropped keeps its trap: searching for it finds it.
- An open container on the paperdoll shows its open picture.

The map
- A note the original wrote keeps every byte of it when the save comes back from this game.

### Fixed
- Classic scheme: the pointer no longer shows up while a map note is typed, during a yes/no
  question (the anvil) or the count prompt.
- Gamepad: answering the count prompt or a yes/no question with a button no longer clicks
  again at the pointer.
- Classic Wide and Classic Modular: Tab opens the help, and the frame closes up for it as the
  classic widescreen frame does; the split box works on the original's page; the page, the rune
  tablet and the stats take no clicks while the panel turns; the inventory page shows during a
  conversation; the frame and the eyes follow the colour help; "There is no place to put that."
  shows as in the classic frame.
- Modern scheme: the Character tab shows a stack's count in the hand, shoulder and ring slots;
  the right button closes a container (its window's badge, the original page's open-container
  icon); a container on the original page shows its open picture; the mantra shows only its box,
  not a running line among the messages.
- Modern conversation: the gamepad's walk stick scrolls the history while the pointer is on it, a
  glyph shows it; a name or answer with angle brackets shows as typed.
- Messages page by the lines the scroll or box shows, with [MORE] where the classic box has it,
  and the cursor blinks at the same rate in both schemes. The Classic Wide scroll uses its width.
- Map notes can be typed on Linux.
- The classic weight number no longer stands on the big map in the modern scheme.
- The paperdoll and the power gem follow the colour help; dragged icons show no black lines.
- Memory: level changes, map rebuilds, icons and runes no longer leave pictures and meshes
  behind.

### Changed
- The pointer is drawn by the game in both schemes, at the size of the frame's pixels (classic)
  or of the crosshair (modern); Windows drew it smaller than asked.
- A map note starts at the quill's tip, its letters ending on the row above it. That comes close
  to the original, but at the same click a note may sit about a letter's width beside the
  original's (Docs/DEVIATIONS.md).
- Internal: the interface is restructured for both schemes - the classic and the modern one are
  drawn from shared, engine-free descriptions of what they show, and the game asks one interface
  object instead of testing the scheme in many places (code cleanup phase 5). The classic layout's values moved out of the Inspector into one table.

## [0.8.4] - 2026-10-21

### Added

- Modern scheme: a slow-walk key (Left Shift by default, changeable under Controls). Held, the
  walk keys go at the original's walking pace instead of running; a checkbox in the Controls
  dialog makes the key switch the slow walk on and off instead (not while the pointer is on a
  window). Requested in issue #4.
- Modern scheme: the easy movement moved from Shift to Left Alt (changeable under Controls), so
  Shift can walk. The classic scheme keeps Shift, as the original.
- The modern scheme's E, R, the action bar keys 1 to 0 and its fly keys can now be changed under
  Controls (issue #4).
- The modern message box has a "Lines" setting in the layout editor (2 to 8); Shift and the mouse
  wheel on the box, or dragging its top edge, set it too, for the message scroll as well. Issue #4.

## [0.8.3] - 2026-10-19

### Closer to the original

The end
- The journey through the moongate into the Void starts whenever no talisman is left to destroy,
  also right after loading such a save, as in the original.

Creatures
- The golem keeps the 125 hit points his conversation gives him, also after saving and loading.
  A creature saved with 0 hit points keeps them.
- An explosion is charged to whoever launched it: a creature caught in its own fireball, or killed
  by another creature's, gives the player no experience and raises no alarm against him.
- Creatures cast through the same spell path as the player and the traps. Nothing a creature
  casts works in the Void or on a tile without magic, and its area spells lie along its own facing.
- Flame Wind and other blasts strike everyone on their tiles, whatever their height (a bat flying
  high is hit too), and objects in wall squares: a secret door can be burst open.
- A creature that dies far away or during Freeze Time finishes its death when it moves again, with
  its special death (Tybal, the golem) and its loot exactly once; before, it vanished after three
  seconds. Killed during Freeze Time, it shows its first death picture at once.
- Blows, missiles, blasts, Poison and Smite Undead still land on a falling creature, and the
  player's blow on it alerts its kin. A falling body blocks a summoning. A drowning creature keeps
  its hit points.
- A creature's loot is rolled and scattered in the original's order. A conversation partner's goods
  are rolled when the conversation starts and show newest first in the trade window.
- A creature walking into a missile is hit by it and pushes it on.

Combat
- Blows, weapon wear and missiles roll their dice in the original's order. A missile rolls its damage
  when it hits and takes armour and blood from the same body part.
- Walking into a missile hurts, whoever shot it, and the hit is charged to the shooter. Pressing
  against one held by Freeze Time hurts again and again, and fast; the arrow keeps its direction
  until it flies on.
- The player's own missile starts the combat music when it hits him. A trap's missile belongs to
  nobody: no experience, no alarm, no music.
- Every missile hit shakes the view, a trap's included. The shake runs as in the original: a light
  hit gives a short jolt, and every shake ends with one.
- Sleeping while poisoned respects Poison Resistance.
- Jumping into water splashes.

### Fixed
- Things in flight are saved: an arrow in the air was lost when saving, and one in a save of the
  original hung in the air for good and pointed the wrong way. Saves with an arrow in the air now
  load in both games, and it flies on.

### Changed
- Walking into a missile and the screen shake run at fixed rates, not once per drawn frame as in the
  original (Docs/DEVIATIONS.md).
- The F1 overlay shows whether the last hit shook the view, and how hard.
- Internal: the player's damage, death, terrain and movement, and the creatures' game side, their
  attacks, spells and death, are restructured into engine-free rules (code cleanup phase 4).

## [0.8.2] - 2026-10-18

### Fixed
- Create Food shows the food again; since 0.8.0 it was made but not drawn.

### Changed
- Traps fire at a fixed 16 times a second at every frame rate (before, slightly fewer at
  60 frames a second). The flight through the moongate at the end takes the same time at
  every frame rate and pauses behind a menu.
- Internal: traps, spells, conversations and sleep reach the world through one interface, every
  blow on a creature or a thing takes one road, and timed events run on the game's clock
  (code cleanup phase 3). Nothing else should change in play.

## [0.8.1] - 2026-10-17

### Closer to the original
- A stack of things shows its condition when looked at, as in the original: "5 day-old ears of
  corn".
- A large pile of coins offered to a partner who likes coins is worth its full value again;
  before, it could count as almost nothing and the partner refused.
- Water, lava or a deep drop between the player and a thing keeps the hand from it, as in the
  original: "You cannot reach that."; a bridge carries the reach across.
- Creatures alarmed by a blow stay alarmed in a game saved right after it, as in the original:
  after loading, the victim's kin attack at once.
- A falling creature can still be struck, as in the original. A drifting creature of the
  Ethereal Void that is slain drifts on in its death throes instead of vanishing.
- A blood splash or other short effect caught in a save plays out once after loading and goes,
  as in the original; before, it looped for ever.
- Water at the lowest floor height cannot be fished, as in the original.
- The silver seed finds no room for roots where a barrel, bench, boulder or creature stands in the
  way, as in the original; before, it grew a tree right inside furniture.
- An item a conversation puts down on a tile lies at the original's spot in it, not in the middle.

### Changed
- Docs/DEVIATIONS.md: no rule depends on the frame rate. Standing on lava burns at a fixed rate
  instead of once per drawn frame as in the original.

## [0.8.0] - 2026-10-17

### Closer to the original

Magic
- Paralyze and the other spells aimed at one creature ahead choose it as the original does, by
  its search over the area, not always the farthest one.
- Cancelling Levitate or Fly leaves a Slow Fall that is nearly done and ends at the next tick.
- While a spell waits for its target, an item is being used on something or an item hangs on the
  pointer, no spell can be cast and the runes cannot be clicked. In the modern scheme every panel
  waits too while a spell waits; only a spell meant for an item takes the item clicked.
- Casting checks the Casting skill plus 5 against twice the spell's circle. A short pause
  follows every successful cast, and a cast within it is refused.
- Mana is paid before the test for a place where magic does not work, so casting there costs
  it. The cast sound plays only when the spell takes.
- A backfire hurts the caster by (circle / 2) dice of 8, never below three hit points.
- A weapon's Accuracy or Damage enchantment adds to the attack or to the base damage.
- An area spell cast by a creature is aimed and sorted from the creature, not from the player.
- The oil flask on something it cannot be used on says "You cannot use oil on that.".
- The Key of Infinity works only on the one door it is made for, and is used up there.
  Anywhere else: "It seems to have no effect.".
- Active spells last as long as in the original: Light, Night Vision and Daylight much longer,
  Thick Skin and its kin a little longer. Each lasts its full time, and "is nearly done" shows
  on its last two ticks. When one ends, the last spell moves into its place.
- After a cast, the first rune clicked starts a new shelf.
- "Not experienced enough" and "not enough mana" play the fizzle sound.
- A potion, scroll or wand of a lasting spell stays silent when three spells are already active.
- Levitate and Fly give a small hop when cast.
- Spell 50 does nothing in UW1; there is no Dispel Hunger. Its charge is still spent.
- Open, Name Enchantment and Remove Trap need the object within reach ("You cannot reach
  that."), and a click on nothing keeps the spell waiting.
- Strengthen Door shows the target cursor.
- A spell missile's damage type comes from the game's tables: acid does nothing to a ghost,
  Missile Protection stops a magic missile.
- An area spell's centre and its count follow the original; it stops at the creature that uses
  the count up.
- The spell picture shows only where a spell took; Smite Undead shows none.
- Flame Wind and Sheet Lightning show one picture per struck tile, in the air.
- A fireball's impact shows the explosion with three to five flames around it.
- Create Food lands where the original puts it and needs room there.
- Roaming Sight cast with three spells active still detaches the view, without an icon, as in
  the original.

Sleep
- A comfortable night needs the bedroll and enough food. Every night heals hit points and
  mana by a share of their maximum, a comfortable one about twice as much.
- Passing out brings no dream and no "You make camp.". At night every open door of the level
  may shut, three times in ten, and so may a raised portcullis or an opened secret door.
- An undisturbed night lets time pass for the level: wounded creatures heal half way to their
  kind's average, creatures go back to their posts, allies stop being allies, summoned and
  wandering ones are gone, a race the player angered grows colder, and far odds and ends
  are cleared away.
- Only a creature that knows where the player is keeps him awake; a friendly guard nearby, or
  one that never noticed him, no longer does.
- A sleep ambush finds its way as the original's creatures do, closed doors included.
- Passing out drunk in water, at the shore or on lava is deadly. A night without a dream is
  1.5 seconds of black.

Creatures
- Leaving a level settles its creatures at once: half way to their average hit points, never
  above it, facing a random way, forgetting what they had noticed.
- An ally stops being one three times in four every five minutes, as in the original.
- A Rune of Warding, a damage trap or lava hurts a creature without making it the player's
  enemy, and a kill there gives no experience.
- A creature that wants to talk keeps waiting for the player after a conversation that does not
  change its goal.
- Creatures walk instead of gliding in their combat pose, guards fall when the floor under them
  sinks and burn on lava, lost attackers become guards again, and fliers hold their height to
  where they are going.
- Creatures find their ways as the original's do: the same order of search, at most sixteen
  stored paths at once, leaps over pits on the way, and no sight line beyond ten tiles.
- A creature that picks a lock opens the door on its next push, silently.
- A creature dying while the game is saved finishes its death after loading, with its loot.

Combat
- A blow in the classic scheme finds its target as in the original, from the objects' extents in
  the level data: it reaches a creature just round a corner and an open door's frame instead of
  striking the wall.
- A blow at a door, a chest or any other thing always lands, never critical, and does more from
  the side or behind, as in the original.
- A blow at a pillar, a bench, a shrine, a boulder or a gravestone hits it with the sound and the
  flash, as in the original; a bench wears down to debris, the others take no harm.
- A critical hit multiplies the base damage before the minimum of 2 is applied.
- Toughness on a ring or a shield protects the body twice, not the hands.
- A blocked blow sounds at the target: metal on metal or a dull thud.
- A blow at a wall in reach sparks on the wall at the blow's height.
- Every blow on a spiked door strikes the spike first, from creatures and spells too.
- A door or portcullis does not close on a creature or a barrel in the doorway; it swings back
  open, as it already did for the player.
- A blow charges only after the wind-up; a blow released right then strikes with the weapon's
  minimum. Bows, slings and crossbows do not charge: after the wind-up the crosshair appears,
  and only a release after that shoots.
- Where a blow lands follows the blow: a stab mostly hits the legs, an overhead bash often the
  head, and the right column of the view raises the blow by a third. A creature's blow lands at
  a random third of the player's height.
- On easy, every missile does half damage to the player, a mage's fireball too, and the player's
  own rebounding missile meets the armour.
- A door spike takes a blow only after the door's sturdiness has reduced it; it lasts longer on
  wooden doors and never breaks on metal ones.
- A creature's miss, and its missile, start the combat music.
- What lies in a smashed nightstand is lost. A smashed chest or barrel loses one lock; a second,
  locked lock keeps it shut.
- The player's blow passes over an ally when something else is in reach.
- A creature's eyes compare its hit points with the average of its kind.
- Boots and helmets held in the off hand cast their enchantment; dragon skin boots held there
  protect from lava.
- A torch or lantern at quality 1 no longer reads "burned out".
- A critical that draws blood leaves a second splat; a missile hit sounds twice and bleeds at
  its own height.
- A thrown bow, sling or crossbow does its plain damage; only thrown ammunition is scaled.
- A torch, wand or other non-weapon in the hand reaches only as far as the fist.

Health and the character
- Only blows and missiles shake the view; poison, falls, lava, traps, drowning and leeches do not.
- A worn curse strikes whenever the inventory changes, a spell begins or ends, a light goes out,
  on sleep, mantra and level arrival, after a crystal ball's vision and when the pole is taken up
  or put to something - every time, with a flash - and never while standing still.
  At 3 hit points or less it does nothing.
- Poison is kept in a saved game, and hurts on the same tick as the mana roll.
- Leeches always say they remove the poison and never shake the view.
- The flasks have 12 steps and bubble only at the lower steps.
- A Mana lesson at a trainer raises the maximum mana only at the next level or mantra.
- A mantra at a shrine recomputes the maximum vitality from level and strength as well, and a
  level-up no longer cuts the current vitality.
- Every Lore lesson lets items be examined again, even when the skill does not rise.
- Names can have up to 29 characters.
- A skill picked a second time at character creation gains as in the original.
- Swimming, lava, levitating and flying make the player louder, not only water.
- Dreams 8 and 9 are remembered in a saved game.

Doors
- The player can open a spiked door; the spike comes off. (Checked in the original.)
- Looking at a spiked door describes the door first, then says it is spiked.
- A broken door can still be struck: closed, it bursts open at the next blow.
- Looking at a key tells about its lock, looking at bones whose they are.
- A door trap and the Gronk conversation open and close doors by the same rule, a moving door
  included.
- A creature walking through a door no longer sets off the trap meant for the player who
  opens it, such as the storeroom doors on level 1.

Containers and objects
- Using a container in the world empties all of it, hidden things included. The pouch on
  level 3 that summons a headless when picked up can be emptied first, and then nothing
  comes. (Checked in the original.)
- A bag burnt by fire stays where it lies, worn out, when it holds something valuable;
  otherwise it spills and becomes debris. A destroyed chest or bag never smokes; a nightstand
  burnt by fire smokes one time in four, as other burnt objects do.
- New objects start in the original's condition: remains, bones, a caught fish, the pieces of
  a broken boulder, the Key of Truth.
- A fish, the Cup of Wonder, the silver tree's seed and the Key of Truth go into the hand,
  else into the pack, else to the floor - never refused, never lost.
- A trap that creates a creature copies only the first thing it carries.
- A creature placed over water or lava by a trap or a spell never vanishes on placement.
- An item put down lands where the original puts it within the tile.
- Things scattered around a point (loot, a spilled barrel) follow the original's search for a
  free spot; there is no random spot within a tile any more.
- A respawned creature keeps its mark through a save, so no second one appears on top of it.
- A creature the player summons is not temporary: it stays when the player leaves the level.
- A creature from an ambush trap stays on its level when the player leaves; only wandering
  creatures vanish then.
- A pack without room says the original's "There is no place to put that.".
- The anvil destroys an item on a bad failure only when the roll beats quality and skill, as in
  the original, where it ate good items far too often before. Slings, bows and crossbows cannot
  be repaired.
- A rock hammer splits a boulder into several rocks of one or two sizes smaller; a small
  boulder yields stones only half the time.
- A thing dropped on a bag in a hand or shoulder slot goes into the bag. Bags opened inside each
  other all have to have room.
- Stacks cannot be combined; a combination makes a new object.
- Spikes, keys, lockpicks, bones and the pole answer with the original's own words when used on
  the wrong thing, carried things included.
- A torch made from wood keeps the wood's condition; the seed of the silver tree is never
  cleared away.
- Charges show only on charged items, never on cursed ones. A bandit, a guard or a golem named in
  lower case is called by that name when looked at.
- Using a sceptre or ruby lying in the world spends one of its charges on its spell, as in the
  original (the spell has nothing to act on there).
- A glowing rock used from the floor joins the carried one; burning incense on the floor shows
  its vision.
- Fishing needs water no higher than the player. A window shows its picture only from close by.
- Name Enchantment on a book, key or bones in the world reads its second line too.
- On the flute the cup's appearance stands alone, a note is shorter and Alt raises the octave.

Traps
- A floor that a lever, a trap or the bullfrog raises or lowers carries the things lying on it
  and the creatures standing on it, instead of leaving them in the air or in the floor.
- The pit trap on level 3 no longer opens a hole in the wall; in UW1 it does nothing.
- A Rune of Warding goes off once and is then gone. Casting it says "The Rune of Warding is
  placed.", even facing a wall, and a monster wandering up while the player sleeps does not set
  it off.
- Poison resistance protects from poison traps and poisoned potions.
- The fireball trap on level 5 flies flat along its own heading instead of homing in.
- Only buttons and switches click when pressed, with or without anything attached.
- A one-time ambush always appears; it failed once in 64 before.
- The inventory check on level 7 does not count the item held on the pointer.
- The troll of level 7 is found by his conversation, and walks home after talking.
- The bullfrog puzzle's tiles rise only to height 13.
- Disarming a poisoned potion names a "damage trap".
- A used-up trap inside a door is removed from it.

Trading and conversations
- A partner hands nothing over while the player holds something on the pointer. With the
  trade area full, the item goes down at the partner's feet.
- A conversation that puts an item at the player's feet now does so.
- In the classic trade, "That is too heavy to take." appears on the parchment.
- A partner with more goods than the four trade slots passes over each further item five times
  in eight, as in the original (five in seven before). He keeps his first weapon or bag, looks
  at up to forty things, and his goods leave his pack while they are laid out.
- An accepted offer leaves the player's worthless or disliked things in his slot, and coins paid
  join the partner's coin pile.
- The player's own trade slot: like piles join and keep the slot's quality, a bag in the slot
  takes nothing, and taking an offer back checks the weight.
- A partner naming an item for repair or appraisal says its plain name ("this longsword"), and
  his price carries his own guesswork.
- A conversation ending on the partner's line, or leaving him hostile, waits for a key.
- Typed answers are kept as typed, up to 50 characters.
- A conversation changes the attitude of the one creature it names, or of the partner's race
  around him; loners keep theirs. A refused demand makes the partner attack as before, and a
  guard talked to returns to guarding.
- A hostile creature started by a trap answers "You get no response.".
- In the classic scheme the number keys choose answers 1 to 4, as in the original.

World
- Armageddon frees every object slot of the level.
- Blood, smoke, splashes and flashes need a free object slot, as in the original, and show
  over water and lava too.
- A planted silver tree looks right and stays animated after loading, in the original as well.
- The flash of a blow on a chest, barrel or sack sits on the object at the blow's height.
- The silver tree and a fountain's water cannot be reached through to take what is behind
  them.
- The compass needle turns at the original's points.
- A lit taper stays lit when put down or thrown.
- Stacks join by quality band and average their quality.
- The Void is drawn unlit in the Palette mode.
- Arriving by stairs, trap, Gate Travel or the silver tree on a tile that is taken puts the
  player on the nearest free tile.
- Roaming Sight and the crystal ball's vision see as in good light.
- Map notes: at most 100 a level, they end at the parchment's edge, and the eraser takes the
  nearest note.
- The compass's time, mantra results, Track and repair lines end with a full stop.

### Added
- The menu bar and its dialogs can be used with the keyboard: F10 shows the bar, the arrow keys
  move, Enter or Space chooses, Escape or F10 leaves. The modern game menu takes the arrow keys
  too.
- [Docs/DEVIATIONS.md](Docs/DEVIATIONS.md): where the game deliberately differs from the original.
- Controls: the modern scheme's mouse look can be inverted up and down, as the gamepad's stick
  already could (idea and first version by krispit-dev).
- Motion: the view while swimming follows the original (it jitters, more when swimming fast); a
  switch beside the head bob sets it to Original, Smooth (the gentle sway of before, with a
  strength slider) or Off.

### Fixed
- A Rune of Warding laid in a save of an earlier version is set off by creatures again.
- Classic conversation: a long player name is no longer cut off above the portrait.
- Classic scheme: an item being used on something replaces the pointer; the normal pointer no
  longer shows beside it.
- Using an item on something out of reach says "You cannot reach that.", as the original does.
- Modern scheme: Escape during Roaming Sight ends the spell; the view no longer comes back a
  moment later.
- The player's arrow, bolt or spell missile leaves one blood splat on a creature, not two.
- An explosion no longer flashes on everything it damages (the original shows hit effects only
  for direct hits), and a missile's flash on an object appears at the missile's height.
- Modern scheme: looking at a trapped object can find the trap and offer to disarm it again.
- Cancelling a dream or another sequence with Escape no longer opens the game menu as well.
- Modern Character tab: a long name no longer runs into the class line below 100 % interface
  scale, and no longer flickers at some window sizes. When it does not fit, the class line drops
  the word "level", then the class name, and only then is the name shortened with "...".
- Levitate and Fly gave no hop, the quake trap never threw the player up, and sleeping did not
  see levitation or water walking: these looked for the player's movement in the wrong place.
- After restoring a game, the first rune clicked empties the hollow again when a cast came
  before, as in the original.
- A save keeps how many runes lie in the hollow; in the original the next rune overwrote the
  first one of a hollow loaded from our save.
- Palette mode: the flash of a blow on a door flickered against the door.
- A creature summoned or created during play stood frozen in the original after loading our
  save: it was missing from the level's list of moving creatures. Saving again repairs an
  older save.
- Linux: the menu bar and its dialogs ignored mouse clicks in borderless fullscreen below the
  desktop's resolution (for example 1920x1080 on a 4K screen).
- The options open in the Void; only saving is refused there, as in the original.
- Switching the control scheme with a menu open left the game stuck.
- Remastered: a creature behind a door could show through the door's lintel and frame.
- The modern scheme's anvil sequence showed only its frame every second time.
- A light lit from a stack could carry an unrelated object along into the save.
- A chain of traps that counts down was saved with a wrong count after the eighth step.
- The dragged item follows the pointer after switching from the modern to the classic scheme.
- The setup bar's dialogs open one at a time.
- Using an item from the modern action bar in Classic Wide aims at the middle of the view.
- Landing and splash sounds are as loud as the original makes them for the object's weight.
- The modern crosshair names a single item in the singular, a stack in the plural.
- Modern conversation: a number typed into the split box no longer chooses an answer, and Q
  looks at the thing under the pointer in the bags during a conversation.

### Changed
- A large code cleanup (phases 0 to 2 of the cleanup plan): rules
  that existed several times now have one home, and the self-check covers them. Each game is
  its own session, so nothing of one game carries over into the next after New Game or Load,
  and its random numbers come from the original's own generator.
