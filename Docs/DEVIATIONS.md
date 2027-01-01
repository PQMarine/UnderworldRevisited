# Where Underworld Revisited deliberately differs from the original

Underworld Revisited aims at the original's rules. Its rules are checked against the original
game's code and, where that leaves a question, by playing the original side by side. A few
differences are kept on purpose. They are listed here with their reasons, so that nobody
mistakes them for bugs, or "fixes" them back.

Everything the original does not have at all - the modern control scheme, the interface
presets, the Remastered render mode, the help window, the setup bar, the music devices - is an
addition and is not listed. Anything not listed here and not an addition is meant to behave as
in the original; if it does not, please report it.

## Rules

**Stacks stop at 511.** In the original, joining two stacks to a total between 512 and 998 sets
a bit that turns the stack into something else - 300 and 250 arrows become a single arrow
(seen in the original). Ours stops the stack at 511 and puts the rest in a free place. The
same limit holds where a trade joins piles: a drop on the player's trade slot, the coins paid to
a partner, and an item a conversation creates.

**Nothing in the rules depends on the frame rate.** Some of the original's rules run once per
drawn frame, so they run faster on a faster machine: standing on lava rolls for a point of fire
damage at 1 in 5 every frame. Ours rolls at a fixed rate, 32 times a second, about what the
original reaches in DOSBox (10 seconds on lava took about 70 of 78 hit points in both). The same
rate holds for a missile the player presses against, which the original strikes him with on
every frame (one held by Freeze Time kills fast), and the screen shake counts its rounds 20
times a second of game time. The player's noise, which the original lets die down one step every eight
frames, steps down every eight of those 32 a second, a quarter of a second per step, counted in
game time, so it rests while a conversation or a menu is open. The text cursor in the message scroll, which the original blinks by counting
passes of its input loop, blinks at 0.4 seconds on and 0.4 off in both interface schemes.

**Attribute points can be dealt by hand at character creation.** An option in the Game menu,
off by default: instead of rolling, the player distributes the class's bonus points. For those
who do not want their character to depend on luck.

**A new maximum of mana on level 7 is held back only while Tybal's orb stands.** The original
holds it back on level 7 whether the orb stands or not, so after breaking the orb a gain on
that level vanishes until the next recomputation. Taken as a bug.

**Garamon's bones leave the inventory before the burial conversation.** The original removes
them only afterwards, through a pointer to the object in hand. Closing their container during
the conversation, or putting them on the trade area, lets them survive the burial, and a
second attempt then only says the bones do not seem at rest. Seen in the original.

**Gate Travel looks for the moonstone before it moves the player.** The original moves first
and searches the target level afterwards. Ours searches first and leaves the player in place
when there is no stone, instead of landing in the middle of another level.

**Picking up still works in a level filled to the last object slot.** In the original the object
in hand needs a slot of its own, so in a completely full level nothing can be picked up.

**The last map note of a level can be deleted on the note pages beyond level 9.** In the
original it comes back when the map is reopened. Levels 1 to 9 behave as in the original.

**Bugs in conversation scripts are fixed.** The trolls' news conversation (number 288) tests
its counter of untold news against the wrong value, so its "no new news" answer and its reset
never come. Goldthirst (number 3) takes a large gold nugget given as a first gift without
handing over the jeweled axe, which only a later gift gives; and one way of offering a gift
gives the password to his treasure chamber without looking at the trade area. Ranthru (number 191)
takes the first thing laid out instead of his book. In the second game Felix (number 8) repeats one
line without end after "'twas merely my duty", and his reward cannot be had when Freemis was dead
before he asked for it, although the answer for that is in his script. The game runs a corrected
copy; the loaded data and every export keep the original words.

**Killorn Keep falls with the last of its two brain creatures.** The original counts their deaths in
the byte that also keeps the password of the Prison Tower. Once a goblin guard has given the password
out, the first death is enough. Ours looks whether another one lives. The password is still lost when
the keep falls: the countdown uses the same byte.

**A script's call that leaves an argument out does nothing.** Five calls in the two games' conversations give
a function fewer arguments than it takes: a bribed goblin guard's (UW2, 1, twice), one in conversation 9, Altara's after
Relk's head (UW2, 45) and Sseetharee's (UW1, 15). The original takes a word of its stack nobody has written for
the missing one, so which quest is set or who turns is left to chance. Ours leaves such a call without effect.

**A gift arrives with something in hand.** While the player holds something on the pointer, the
original's characters hand nothing over: the thing stays with them, but their conversation notes it
as given and never offers it again. The Shield of Valor, the Standard of Honor and, in the second
game, Dupre's key to the sewers can be lost that way, and a first gift still on the pointer refuses
a second. Ours puts the gift into a free slot of the trade area, or on the floor when all are
taken, as the original does with one too heavy to carry.

**The delgnigzator and Altara's rod cannot be lost.** The second game protects its quest things from
blows, water and lava with a bit in their record or by their kind, but forgot these two. There is one
delgnigzator, and Altara makes her rod once. Broken, or put down in water or lava, they are gone and
the quest with them. Ours sets the bit on both, as the original does on the others; it is kept in
the save.

**A Rune of Warding cast at a wall lies before the wall.** The original lays the rune a good square
ahead without looking what is there. Close to a wall it ends up inside the wall, where no creature
reaches it: the message says it is placed, the mana is spent and the rune never goes off. Ours lays
it on the last open square before the wall, at the nearest the player's own.

**Judy cannot be pushed into the lava.** She stands guard on level 5 at the edge of her ledge,
lava right below. In the original one push, by the player walking into her or by a creature,
carries her over the edge in a single step at a speed where her edge check no longer holds,
and she burns; with her the way to the Key of Love is gone. Ours lets her take no push at all.
The list of such characters is the rule set's (story.unpushableNpcs).

**A save with a leaked object is healed.** Taking part of a stack from the floor, the original
cuts the stack before it weighs the part; when the part is too heavy the cut is undone, but the
record made for the rest stays allocated, in no tile and on no free list. Loading such a save the
original reports "Problems in object list". Ours never makes such a copy (it weighs first), and
saving frees a copy an original save carries: a slot neither reachable nor free that holds a
stack of a kind lying in the level as well. Any other such slot stays as it is.

**Levitate and Fly change nothing on the ground of the second game's ice.** Under either spell
the original moves the player as a flyer even while he stands on ice: he slides along a wall
instead of bouncing off it, and walking at a wall head-on he sticks there, on ice that does not
let him steer away. Rising there with the spell kills him within seconds: the ice keeps his
speed, every step into the wall counts it as a blow, and while he rises the blow counts double,
above what hurts, every frame, while he does not rise at all. Ours bounces him off the walls as
without the spell while he stands on the ice; in the air the spell works as in the original.

**Flat ice in the second game does not push.** Coming off an ice slope onto flat ice, the
original keeps pushing the player in the slope's direction, with a strength it never sets there:
whatever happens to be in memory. Ours does not push on flat ice.

**Every enter or exit trigger of a square goes off in the second game.** When the player or a thing
steps onto a square, the original asks only the first trigger in the square's list whether it is an
enter (or exit) trigger; after it, the rest are only asked as pressure plates. Six enter or exit
triggers in the shipped levels lie behind another trigger and never go off. Two of them carry
content: the Guardian's speech at a square of Killorn Keep (level 17), and on Britannia's third
level a pair that sets the variable the castle's schedule reads to choose where Miranda meets the
player; one of her places is never chosen so. The other four lose nothing. Ours asks every
trigger of the square.

**A misplaced writing in the second game is drawn where it was meant to be.** On level 12, over
a door at 28/33, the level data puts a writing three eighths in front of the lintel, facing it, so
from the corridor it floats under the ceiling and shows only when looking right up. Ours draws it
on the lintel's outside, over the door, facing the room to the west. The level data and the save keep the
original's values.

**Waking from the second game's Ethereal Void on the bridge you slept on.** The Void remembers
only the square and the heading to return to, and the original puts the waking player on that
square's floor. One who fell asleep on a bridge wakes under it. Ours remembers the sleeper's height
as well (in the save's UWR.json, the original's files untouched) and stands the player there on
waking, on his own square. If nothing is there any more, he falls.

These, and the other fixes of the original's bugs that can cost the game, follow the option
"Fix bugs of the original" in the Game window (on by default, settings.json FixOriginalBugs).
A rules.json key decides a single one against it: deviations.conversationPatches,
deviations.unpushableNpcs, deviations.tidyLeakedObjects, deviations.groundedFlightBouncesOnIce,
deviations.everyEnterExitTrigger, deviations.misplacedObjectsMoved, deviations.voidWakesAtSleepHeight,
deviations.giftsNeedNoFreeHand, deviations.questThingsProtected, deviations.wardRuneStaysOutOfWalls,
deviations.keepFallsWithLastBrain.

**The debris of a broken potion or scroll can be made to cast nothing.** A thing destroyed by a
fireball, a trap or its own impact on a wall becomes a pile of debris that keeps the thing's fields.
A potion or an enchanted scroll carries its spell in those fields, so its pile keeps the spell, and
using the pile casts it without ever spending a charge: in the first game a potion a fireball
breaks, in the second also one thrown at a wall until it breaks, heals for ever. A wand keeps its
spell apart from itself, which is lost when it breaks. This harmless exploit stays as in the
original unless the option "Remove exploits of the original" in the Game window is on (off by
default, settings.json RemoveExploits); then such a pile has no spell. The rules.json key is
deviations.debrisLosesSpell.

**A thing held on the pointer can be kept out of the second game's Ethereal Void.** In the original
a thing held on the pointer stays there when the player goes to sleep. After eating a dream plant
the night's dream takes the sleeper into the Ethereal Void with it, and the thing can be let go
there and stays. A moonstone can be put down at the Shrine of Spirituality that way long before the
game means it to be. Only waking drops what is still held. This harmless exploit stays as in the
original unless the option "Remove exploits of the original" in the Game window is on. Then the
dream first puts the held thing into the pack, or at the sleeper's feet when the pack is full. The
rules.json key is deviations.dreamStowsCursorThing.

**A save moves a creature off a wall.** Our creatures walk by our own motion and may stand closer
to a wall than the original's creature radius allows. A creature saved that close is stuck
when the save is loaded in the original, so when a game is saved it is moved into the band the
original allows, within its square. In the running game it keeps its place.

**Something put down lies on the floor.** The original puts a dropped thing at the height of the
player's feet, a little ahead of him, and then tests where it lies: a floor higher than the
thing's radius above it counts as lying inside the floor, and the thing is deleted unless the
culling test finds it valuable. Standing on a slope and dropping uphill, onto floor up to four
units higher than the feet, so deletes almost anything: ale, food, weapons, now and then even a
key (level 2, 54/60 facing east, measured in the GOG original and in ours with the original's
rule; also at the very start, on the ramp out of the first hall facing back into it). Ours puts it on the floor of the spot, or on the bridge or table it stands on there, and has no such test; this is not behind the
option. A thrown thing still meets the original's test where it comes to rest.

**Every open trigger of a door fires.** When a door opens, the first game looks only at the first
trap or trigger in the door's chain and sets it off. Ours sets off every open trigger in the
chain, one after the other, and passes over one that a trigger before it removed. In the first
game this changes nothing: each of its six doors with an open trigger has exactly one. The second
game needs it, since its doors carry several triggers in a row (two open triggers, open and close
triggers, an unlock trigger) and its own code walks the chain the same way; and a mod can give a
door more than one.

**Gifts are never lost.** The Key of Truth from the shrine and the seed of the silver tree go
onto the pointer, else into the pack, else to the floor. In the original they are only given
when the hand is empty; with something held nothing is given, and the mantra can be chanted
again.

**A follower that jumps to the player lands only where it can stand.** A creature following the
player (goal 3) that has fallen far behind jumps close to him; the original puts it down without
a test, on any floor height, even in rock or in the wrong medium. Ours refuses a solid tile or
water for a walker, and a flier keeps its height.

**Typed mantras and names lose spaces at their ends.** In the original " MU " with a space is not
a mantra, and the spaces belong to a name.

**A night does not touch objects flying through the air.** After an undisturbed night the
original also lands or removes the moving objects of the level; ours lets them fly on.

**What still falls when a level is left is not lost.** When the player leaves a level, the original
puts every moving object that is not a creature through its culling test: most ordinary things are
deleted, valuable ones are put on the floor. This also takes the thing on the pointer of a player who
dies in the air and comes back on another level: it is still falling when the level changes, so a
dagger is always gone and most keys stay (seen in the original of the second game). Ours has no
such test: the thing on the pointer lies on the floor at once, the bones of the first game fall and
stay, and anything else in flight stays in its level. Where a player who dies on the ground has no
room around him for the thing, the culling test decides in ours as in the original.

**Arriving where nothing fits kills on the arrival tile.** When no free tile is found around the
arrival and even clearing the tiles does not help, the original leaves the player at his old
place with no hit points left; ours puts him on the arrival tile first.

**A creature's death cry comes from the creature that dies.** The original reads the sound and
the place from whichever creature its creature loop handled last, so a death cry can be missing
or sound somewhere else. Taken as a bug.

**Tybal's lair takes the mana after Armageddon too.** As long as the orb stands, entering level
7 takes the mana away and leaving gives the maximum back from a stored value. After Armageddon
the original skips the taking on arrival but still gives back the stored value on leaving, which
may be an old one. Ours does both as without Armageddon.

**A missile lying on the floor does not strike the player who uses it.** In the original one
routine is both the player's use of a thing and a collision in flight, and its branch for arrows,
bolts and other missiles is the missile's strike. Using an arrow on the floor runs that branch
with the player as the one hit: he takes the arrow's damage and can kill himself that way (seen in
the original). A weapon used on the floor does nothing, and a missile used from the pack does
nothing either, so this is the throwing path taken by mistake. Ours leaves it out: a missile used
on the floor does nothing.

## Interface and controls

**Roaming Sight can be steered with the keys in the classic scheme too.** The original steers it
by the pointer alone. Ultima Underworld II also steers it with the keys, but in steps as with its
easy movement (a turn of 5.6 degrees or a step ahead at a time, no step back); ours glides, turns
and goes back on the keys in both games (per user, 2026-11-12).

**Ultima Underworld II's inventory drags with either mouse button.** The original moves things in
the inventory only by dragging with the right button; the first game takes either. Ours keeps
either button for the second game too, so both games handle their items the same way (per user,
2026-11-18).

**In the modern scheme a conversation's answers come back at once after "Move how many?".** In both originals the
answered line stands for about two seconds, or until a key or a click. The classic scheme does the same.

**A save game's name takes no backslash.** The originals accept one in the typed name. In our message scroll a
backslash starts a colour code, so it is refused while typing, in both games.

**There is no keyboard pointer.** In both originals Tab and Shift+Tab jump the pointer between the view, the
panel and the bottom right, the keypad's 1 to 9 slide it towards that edge or corner, INS and DEL are the left
and right mouse button, and Alt+H swaps the two buttons. Ours leaves this out on purpose, in both games: Tab
opens the help, and a gamepad drives the pointer instead (per user, 2026-11-25).

**F9 and F10 are refused during Roaming Sight.** The original still tracks and makes camp there;
sleeping then leaves the spell gone and the view stuck.

**The footsteps and Ultima Underworld II's swim strokes are not panned, and the strokes keep a fixed rate.** Both
originals put the left foot a little to the left and the right foot a little to the right; no sound of ours is
panned. It counts a swim stroke every 15 drawn frames; ours counts at a fixed 20 a second, whatever the frame rate.
The original's count goes on from where it stopped, so at its fast frame rate the first stroke is heard almost as soon
as the player is in the water; ours sets the count when the player enters the water, so the first stroke comes after
0.15 seconds, even right after a footstep. In both games the speed the footsteps go by is measured from the
distance the player really travelled, not the speed the motion wants, so turning on the spot or walking into a wall
makes no footsteps.

**A save game with Roaming Sight running starts with the view raised.** The original only notes the
spell when it loads: the view stays with the body, and the keys and the mouse steer a camera that
is not shown, so nothing moves until the spell's icon is clicked away (Ultima Underworld II, seen
by the user on 2026-11-12).

**A thing too heavy to pick up is tried once.** In both originals the button is not let go after "That is too
heavy for you to pick up.", unlike after "That is too far away to take." or "You cannot reach that.". As long as
it is held, every new input takes whatever lies under the pointer and tries to pick it up again - in the Get mode
with the right button held, and in the normal mode by dragging, with a look at it first: the same thing once more,
or another one the pointer is dragged over, until the pointer comes over floor or wall, where nothing is found and
the button is let go. So the original often picks up
a thing the player never meant to take. Ours tries once per press and says it once (per user, 2026-11-25).

**A swap in an open bag counts the thing that comes out.** When a thing is put on an occupied place of an open
bag, the original tests whether it fits with the bag's weight as it was, the thing that is swapped out still in it
(Ultima Underworld II's SwapItemsInBag takes it onto the pointer first, but ItemFitsSlot reads the open bags' kept
weight, which changes only after the swap). So it refuses a swap that would fit once the two have changed places.
Ours weighs the bag without the thing that comes out and swaps when the result fits (per user, 2026-11-25).

**Ultima Underworld II's scroll keeps its first text colour.** The original writes the scroll's plain text in one
colour until the first colour code that means "back to plain" comes (after the list of saved games, a game saved,
or a coloured message), and that code is a shade lighter, so the text stays lighter for the rest of the run. Ours
keeps the first, darker colour throughout, as the first game does, which is better to read (per user, 2026-11-25).

**A blow does not start dragging an inventory item.** In the original, a blow charged with the
button held keeps charging while the pointer moves over the inventory, and passing over an item
starts dragging it at the same time.

**Ultima Underworld's command icon also ends a begun strike.** In both originals a click on the weapon
hand drops a strike that is being drawn back; the command icon does so only in the second game, in the
first the strike stays noted. In ours every change of the fight mode ends it, so that no old strike can
come out when the weapon is drawn again.

**A failed save says why.** The originals only say that the save failed. Ours adds the cause below the
line, for example a folder that cannot be written.

**The use-mode pointer stays after a drop into the trade area.** In the original the pointer
turns back to the normal one while the use mode stays lit.

**A click during a cutscene's spoken line goes on.** The original takes a key or a click only
while no recording plays; ours lets it skip on with speech as well, and the next line's recording
replaces the one that was playing. A click also ends the final death's blinking skulls, which
the original ignores there. Kept on purpose (2026-10-24).

**A map note does not start exactly where the original starts it.** The note is placed from the
quill's tip, its first letter at the tip's column with its top four rows above the tip's row, as
the original's rule reads; the original's quill and its hot spot do not quite match that rule, so
a note written in ours may sit about a letter's width beside one written in DOSBox at the same
click. Kept on purpose (2026-10-23).

## Presentation

**The view does not jolt on the second game's ice.** When the speed changes sharply while the
player slides on ice, the original jerks the view's heading for a few frames. Ours keeps the view
steady; the slide itself is the original's.

**The map piece shows its picture without the animation.** The piece of the map on level 7 plays
a short cutscene in the view window in the original; ours shows its first picture.

**Far objects are drawn fine, not coarse.** In the original a far sprite looks blocky; a flying
fireball grows from a single pixel to a block to its picture.

**Objects and creatures shrink no further than at the original's steepest look.** The original
looks up and down 22.5 degrees at most and draws a sprite's height times the cosine of the view's
pitch, 92 percent there; so do we in the classic scheme. The modern scheme looks further, up to
60 degrees, and there a sprite keeps the 92 percent instead of shrinking to half its height, and
leans no further than it does at 22.5 degrees - leaning with the view all the way, a creature
looked up at came at the face.

**The dither pattern on walls, floors and ceilings.** Their shade is the original's: taken at the
corners of each polygon in its own view space, by its own arithmetic, and stepped across on the
screen. Three things differ. The corners are pulled to the edges of the view instead of being
clipped along the polygon's edges, so a band can lie elsewhere when a corner comes out one level
off. A four-cornered face is two triangles here. And the checker lies on a grid over the screen,
where the original starts it anew at the left end of every span, which turns it into stripes on a
slanted polygon. Sprites, models and doors keep a shade by distance per pixel.

**Edges can lie a row higher than in the original.** The camera follows the original's rules: the
eye 0xA4 above the feet, the view's own offset from it, the projection centred where the original
centres it, the same angle. The original's own rounding of a projected point to a whole pixel row is
not copied, as with the dither pattern, so an edge can lie up to a row higher, near the bottom of the
view up to two. In screenshots side by side it shows only when measured.

**The fades have a fixed length.** The original dims the view in twelve steps as fast as the
machine can copy the picture, with no timer and no wait for the screen, so the fade takes as long
as the processor needs: under a fast DOSBox hardly any time. Ours takes 0.3 seconds each way, for
a night, a move by stairs, teleport or Gate Travel and the return after a death, in the second
game as a soft fade around the black. In the first game passing out shows 0.6 seconds of plain
black, shorter than a night's 1.5, which is the original's timed wait. The world stands while
the view is black, as in the original.

**The left half of the view lies one column further left.** The original projects every point
with whole numbers, and its division rounds towards zero: right of the view's middle that is our
projection, left of it everything lands a column nearer the middle. So the original shows one
column more at the view's left edge, and the left half of its picture sits a column to the right
of ours. A projection matrix has no such step in the middle; kept (measured 2026-11-05 in a
straight corridor against the original).

**Walls show their textures in perspective.** The original lays the textures of walls, floors and
ceilings on without perspective correction, so on a near wall the joints between the stones bend.
Ours stay straight. The edges of walls, floors and ceilings and the places of objects are the
same.

**A splash sits on the water.** A thing thrown into water splashes where it comes to rest. The
original places the splash at the thing's height one step before, so after a bounce off a wall,
when the thing drops more slowly, the splash hangs a little above the water. Ours always sits on
the water's surface (per user 2026-11-14, seen in the second game; both games).

## Bugs of the original that are kept

**The Garamon of the burial conversation.** The conversation at the grave runs with a stand-in
partner, and what it changes stays with the stand-in, not with the ghost that appears
afterwards. A player who already answered up to "I shall think on it." meets a friendly
Garamon; only a second conversation with the ghost settles it. Kept as the original has it.
