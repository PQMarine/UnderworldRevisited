#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Interprets already parsed UWObject fields (Owner/Quantity/Flags/Quality) for
    /// doors/locks/keys/triggers - according to uw-formats.txt (vividos/
    /// UnderworldAdventures) these are not separate binary fields but additional
    /// meanings of the existing generic word fields, just like the
    /// container sp_link (see UWObject.Contents).
    /// </summary>
    public sealed class UWObjectMechanics
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ObjectMechanics).</summary>
        public UWObjectMechanics(UWGameSession session)
        {
            _session = session;
        }

        // ------------------------------------------------- The wall controls' state

        /// <summary>The lever with eight positions (a_lever, 353), both games.</summary>
        public const int LeverId = 0x161;

        /// <summary>The buttons and switches, class 0x17 (0x170-0x17F): bit 8 of the id is the pressed image.</summary>
        private const int ButtonClassMask = 0x1F0;

        private const int ButtonClassBase = 0x170;

        private const int ButtonPressedBit = 0x8;

        /// <summary>The lever's three position bits; UseRect writes (flags + 1) &amp; 7 into the four-bit field, so bit 3
        /// goes with the first use.</summary>
        private const int LeverPositions = 0x7;

        public static bool IsButton(int objectId)
        {
            return (objectId & ButtonClassMask) == ButtonClassBase;
        }

        /// <summary>
        /// THE WALL CONTROL'S STATE IS THE RECORD'S: a use steps the lever's flags
        /// ((flags + 1) &amp; 7, UseRect, uw1/uw2 obj/USEITEMS.C) - the caller decides which thing steps (uw1 0x161 only, uw2
        /// 0x161 and 0x162). The state is kept in the record, so it advances even without a drawn picture.
        /// The host then draws the record (IUWTrapHost.WallControlMoved).
        /// </summary>
        public static void StepLever(UWObject lever)
        {
            lever.Flags = (ushort)((lever.Flags + 1) & LeverPositions);
        }

        /// <summary>A button's or switch's use flips its id between the image of the lower and the upper half (the
        /// switch case of the use routine writes (index + 8) &amp; 0xF, flip_switch the same). Until G-c1 the first game's
        /// picture (UWSwitchVisual) kept the state and wrote it back.</summary>
        public static void FlipButton(UWObject button)
        {
            if (IsButton(button.ID))
                button.ID = (ushort)(button.ID ^ ButtonPressedBit);
        }

        /// <summary>a_rune bag (143, category Containers). It is an exception: clicking
        /// it opens NO container window but turns the panel to the rune shelf.
        /// The ID comes from string block 4, entry 144 - with the
        /// project's usual offset of one that is object 143. The numbers several systems share
        /// live in UWObjectIds; the names here stay as aliases.</summary>
        public const int RuneBagId = UWObjectIds.RuneBag;

        /// <summary>The player's object number WHILE PLAYING: 127, "an adventurer" - see
        /// UWObjectIds.Adventurer for the saved 63.</summary>
        public const int AdventurerObjectId = UWObjectIds.Adventurer;

        /// <summary>
        /// Books and scrolls (304-319, category BooksAndScrolls) do not carry their text
        /// themselves: the quantity field points into string block 3, index equal to quantity minus
        /// 0x200.
        ///
        /// Block 3 holds 512 strings, 32 of which belong to each level - and every
        /// index found in the books and scrolls of the game falls into the block of its own level.
        ///
        /// On top of that comes the project's usual offset of one, just like with the wall writings
        /// (see GetWritingTextIndex): the calculation is quantity minus 511.
        ///
        /// Evidence: index 0 is empty, index 1 holds "The pages are blank." - so the counting is
        /// one-based. Without the offset several scrolls
        /// land on empty entries (0, 8, 32), with it on real texts. In addition, in
        /// the original a scroll with quantity 619 shows the text of index 108.
        ///
        /// Some scrolls still point to an empty string. Those are the picture parchments
        /// and the map - they have no text but a presentation of their own.
        /// </summary>
        public const int BookStringOffset = 0x200 - 1;

        /// <summary>a_map (315). An exception among the scrolls: it does not show its
        /// entry from block 3 (that would be "The pages are blank.") but a fixed
        /// message, and a click in the original opens the overview map.
        /// </summary>
        public const int MapObjectId = 315;

        /// <summary>"Enscribed upon the scroll is your map." in string block 1. The spelling mistake
        /// is in the original.</summary>
        public const int MapMessageIndex = 152;

        /// <summary>Book or scroll? According to string block 4, 304-311 are books and 312-319
        /// scrolls, among them 315 the map. Only decides the reading hint.
        /// </summary>
        public static bool IsBookId(int id)
        {
            return id >= 304 && id <= 311;
        }

        public static int GetBookStringIndex(UWObject book)
        {
            return book.Quantity - BookStringOffset;
        }

        /// <summary>Word 0 bit 10 (ID_FLAG10, Flags bit 1): the readable plays a cutscene instead
        /// of its text - the map piece.</summary>
        public const int BookCutsceneFlag = 0x2;

        /// <summary>The first view-window cutscene; a flagged readable plays this plus its text
        /// number (UseBook, BookLook).</summary>
        public const int FirstBookCutscene = 0x100;

        /// <summary>Text numbers from here on are not read with "You read the ...": on use they are
        /// the stew recipe (UWStewRules), on look their text stands alone (BookLook).</summary>
        public const int FirstHeaderlessTextNumber = 0x100;

        /// <summary>The readable's text number in the original's numbering: the link field's low
        /// nine bits (OBJ_LINK & 0x1FF).</summary>
        public static int GetBookTextNumber(UWObject book)
        {
            return book.Quantity & 0x1FF;
        }

        /// <summary>
        /// Whether a readable plays a cutscene instead of its text, and which: UseBook and BookLook
        /// (UnderworldExhumed obj/USEITEMS.C, obj/LOOK.C) decide by ID_FLAG10 and
        /// play 0x100 + the text number in the view window (runcutscene, gfx/CUTS.C). UW1 has one
        /// such scroll, the map piece on level 7 at 24/62 with text 8: cutscene 0x108, CS410.N01,
        /// a plan labelled LOCKED, TRAP and TELEPORT (ours shows its first image, the original plays it).
        /// -1 when the readable plays none.
        /// </summary>
        public static int GetBookCutscene(UWObject book)
        {
            if ((book.Flags & BookCutsceneFlag) == 0)
                return -1;

            return FirstBookCutscene + GetBookTextNumber(book);
        }

        /// <summary>Whether reading prints "You read the &lt;name&gt;..." before the text: text
        /// numbers below 0x100 only (BookLook prints a higher one alone - the recipe).</summary>
        public static bool ReadsWithHeader(UWObject book)
        {
            return GetBookTextNumber(book) < FirstHeaderlessTextNumber;
        }

        /// <summary>a_door trap - opens/closes the door on the target tile of the
        /// firing trigger (see UWTrapRules).</summary>
        public const int DoorTrapId = 0x0188;

        /// <summary>a_text string trap - prints a message when fired (see
        /// GetTextTrapStringIndex).</summary>
        public const int TextStringTrapId = 0x0190;

        /// <summary>some_writing (358, 0x0166) - wall writing/plaque/sign/rune. Shows its text
        /// directly on look AND on use, not "You see some writing."</summary>
        public const int WritingObjectId = 358;

        /// <summary>Index of the actual writing text in string block 8. The field
        /// "quantity" holds no quantity here but a string number with an offset of
        /// 512; together with the project's usual +1 on string access (see
        /// GetTextTrapStringIndex) that gives quantity - 511.
        ///
        /// On all nine writings on level 1: 576 -> "We attacked the
        /// entrance..." (as in the original), 577 -> fountain text, 580 -> Silver
        /// Sapling, 581 -> "Keep Out", 582-584 -> the three mantras. All nine land on
        /// real texts, none on an empty entry.</summary>
        public static int GetWritingTextIndex(UWObject writing)
        {
            return writing.Quantity - 511;
        }

        /// <summary>Index of the introduction in string block 8 - depending on appearance "The
        /// writing reads: ", "The plaque reads: ", "The sign reads: ", "An ancient rune: "
        /// or "The runes read: " (block 8, 370-384). Selected via the flags field,
        /// the same field that also determines the TMOBJ graphic (see
        /// UWLevel.load_object_list) - fitting, since both describe the same appearance.
        ///
        /// Example: the writing on tile 30/2 has flags 8 and shows "The writing
        /// reads:" in the original, which gives index 378 here. The fountain text on 30/61 has
        /// flags 0 and therefore gets "The plaque reads: ".</summary>
        public static int GetWritingPrefixIndex(UWObject writing)
        {
            return 370 + writing.Flags;
        }

        /// <summary>a_use trigger - attached to an object and fires its trap when the
        /// player USES the object. This is how both switches and the double door on
        /// level 1 (tiles 31/1 and 32/1) are attached to their traps.</summary>
        public const int UseTriggerId = 0x01A2;

        /// <summary>a_look trigger - the same, but on LOOKING at the object. On level 1
        /// the orb (tile 58/13) is attached to its text trap this way: right-click look shows
        /// first "You see an orb.", then the crystal ball vision.
        ///
        /// So the trigger type decides WHICH interaction fires the chain - which is why
        /// no special cases per object are needed (firing traps on THE SAME tile
        /// would only happen to fit for the orb).</summary>
        public const int LookTriggerId = 0x01A3;

        /// <summary>String index of an a_text string trap in block 9: quality &lt;&lt; 5 | owner, as
        /// TRAP_TEXT_STRING reads it (UnderworldExhumed TRIGGER.C). This agrees with
        /// uw-formats.txt's "(64*level + owner)" with a 0-based level on every shipped trap (each one's quality is twice
        /// its 0-based level), but uses the trap's own field.
        ///
        /// The ADDITIONAL +1 is not part of the original formula but compensates for the
        /// known offset of this project on string access: the parsed blocks
        /// sit one entry higher than the original numbering. That is exactly why
        /// this project also always calls GetObjectDescription with "ObjectId + 1" (see
        /// UWObjectSpawner.SpawnBillboard and UWArmorItemMap) - block 9 behaves like
        /// block 4.
        ///
        /// The two level 1 traps in the original:
        /// - tile 58/13, owner 1 -> index 2: the crystal ball vision with the green path
        ///   to Britannia, fired by the orb on the same tile.
        /// - tile 34/1, owner 3 -> index 4: "The doors are securely locked.", the same
        ///   text the double door sprite shows when used.</summary>
        public static int GetTextTrapStringIndex(UWObject trap)
        {
            return (((trap.Quality & 0x3F) << 5) | (trap.Owner & 0x3F)) + 1;
        }

        /// <summary>a_pole (216, 0x00D8): in use mode the pole extends the reach instead of having
        /// an effect of its own, as in the original. On level 1 exactly that solves a puzzle - the
        /// switch on tile (55,49) is behind a portcullis and can only be reached from the neighbouring tile
        /// (56,49) with the pole (see UWReachRules). It is in
        /// the category SceneryAndJunk, so it cannot be recognised by category - hence this
        /// ID constant.</summary>
        public const int PoleObjectId = 216;

        /// <summary>The anvil - repairs are done at it (see UWAnvilRepair).
        /// </summary>
        public const int AnvilObjectId = 215;

        /// <summary>a_do trap [uw1] - multi-purpose trap, "quality" selects the action. According to
        /// uw-formats.txt only partially documented (action 0x2a = start conversation,
        /// 0x18 = "bullfrog puzzle", action 0x03 itself WITHOUT description in the docs).
        /// As in the original, action 3 together with an
        /// a_lever (ID 353) raises its own tile by "zpos" per use and advances the
        /// lever position (0-7, visible via TMOBJ_4..TMOBJ_11) in a cycle - see
        /// UWTrapRules.</summary>
        public const int DoTrapId = 0x0183;

        /// <summary>Action of the a_do trap (its "quality" field) for the height levers.</summary>
        public const int DoTrapRaiseTileAction = 3;

        /// <summary>a_do trap 2: the remote camera. Two instances, levels 2 and 4. Location
        /// and heading are in the trap's OWN fields (xpos, ypos, zpos and
        /// heading), not in those of the trigger.</summary>
        public const int DoTrapCameraAction = 2;

        // ------------------------------------------------- further a_do trap actions
        //
        // ALL REACHABLE a_do traps in uw1, counted across all nine levels:
        //
        //   quality  3  height lever        4x level 1
        //   quality  5  trespass            2x level 1
        //   quality  2  camera              levels 2 and 4
        //   quality 24  bullfrog            4x level 4
        //   quality 40  emerald puzzle      level 6
        //   quality 42  talking door        level 6, only reachable via the door chain
        //   quality 50  conversation        level 7
        //   quality 63  endgame sequence    level 9
        //
        // quality 62 (earthquake) has NO reachable instance: object slot 261 holds
        // byte-identical free-slot garbage on seven levels, which happens to read as such a trap.
        // Deliberately not built for that reason.

        /// <summary>a_do trap 5: trespass. Owner is the race that feels
        /// disturbed.</summary>
        public const int DoTrapTrespassAction = 5;

        /// <summary>a_do trap 24: the bullfrog puzzle on level 4. Owner is the
        /// sub-action.</summary>
        public const int DoTrapBullfrogAction = 24;

        /// <summary>a_do trap 40: the emerald puzzle on level 6.</summary>
        public const int DoTrapEmeraldPuzzleAction = 40;

        /// <summary>a_do trap 42: the talking door on level 6.</summary>
        public const int DoTrapConversationAction = 42;

        /// <summary>a_do trap 50: starts the conversation with the troll guard on level 7.
        /// </summary>
        public const int DoTrapStartConversationAction = 50;

        /// <summary>a_do trap 63: the endgame sequence on level 9.</summary>
        public const int DoTrapEndgameAction = 63;

        /// <summary>a_do trap 41: the exploding book, see UWExplodingBook (see
        /// ExplodingBook_ovr107_1259).</summary>
        public const int DoTrapExplodingBookAction = 41;

        /// <summary>The orb rock, which is good for one thing: smashing Tyball's orb
        /// (TybalsOrb_seg040_A12).</summary>
        public const int OrbRockObjectId = 0x112;

        /// <summary>Tyball's orb, the thing the rock is for.</summary>
        public const int TyballOrbObjectId = 0x117;

        /// <summary>a_do trap 57: Arial is freed (ArialTalking_ovr107_1373) - cutscene 3 and
        /// nothing else.</summary>
        public const int DoTrapArialAction = 57;

        /// <summary>a_do traps 60 to 62: the quake (QuakeTrap_seg008_DE7). Quality MINUS 59 is a
        /// bit mask - bit 0 shakes the screen with the intensity from the trap's owner field,
        /// bit 1 bounces the player - so 60 shakes, 61 bounces, 62 does both.</summary>
        public const int DoTrapQuakeFirstAction = 60;

        public const int DoTrapQuakeLastAction = 62;

        /// <summary>What the quake's quality is measured from - see DoTrapQuakeFirstAction.
        /// </summary>
        public const int DoTrapQuakeBase = 59;


        /// <summary>The emerald - four of them solve the puzzle on level 6.</summary>
        public const int EmeraldObjectId = 167;

        /// <summary>How far the four pedestals of the emerald puzzle lie from the trigger tile,
        /// in tiles - on both axes, in both directions.</summary>
        public const int EmeraldPuzzleOffset = 4;

        /// <summary>Conversation slot of the talking door. The trap does NOT carry it in a
        /// field - all its fields are zero; the number is hard-coded in uw.exe.</summary>
        public const int TalkingDoorConversationSlot = 25;

        /// <summary>Cutscene of the endgame sequence - CUTS\CS001, file names in octal.</summary>
        public const int EndgameCutscene = 1;

        /// <summary>The bullfrog field lies on level 4 (zero-based 3) and spans 48 to 55 on both
        /// axes - UWLevelIds and UWQuestPlaces hold the numbers.</summary>
        public const int BullfrogLevelIndex = UWLevelIds.Bullfrog;

        public const int BullfrogGridOrigin = UWQuestPlaces.BullfrogGridOrigin;

        public const int BullfrogGridSize = UWQuestPlaces.BullfrogGridSize;

        /// <summary>Game variables of the bullfrog puzzle, see UWQuestPlaces.</summary>
        public const int BullfrogVarX = UWQuestPlaces.BullfrogVarX;

        public const int BullfrogVarY = UWQuestPlaces.BullfrogVarY;

        public const int BullfrogVarRetries = UWQuestPlaces.BullfrogVarRetries;

        public const int BullfrogRetriesAtStart = UWQuestPlaces.BullfrogRetriesAtStart;

        public const int BullfrogRetriesOnReset = UWQuestPlaces.BullfrogRetriesOnReset;

        /// <summary>a_lock (0x010F, last element of KeysLockpickLock). Doors resolve their lock
        /// via Contents (UWLockRules.FindLock); the constant also
        /// keeps the lock itself out of the key search (see FindMatchingKey).</summary>
        public const int LockObjectId = 0x010F;

        /// <summary>
        /// The lockpick (0x0101). It sits right among the keys - object 256 is a
        /// key, 257 the lockpick, 258 a key again - and can therefore
        /// only be recognised by its number, not by the object class.
        /// </summary>
        public const int LockpickObjectId = 257;

        /// <summary>
        /// Quest items occupy their own ID range (uw-formats.txt 6:
        /// "0110-011f Quest items"). For the question of what is lost in water and lava,
        /// however, this range is NOT the rule: the user has seen items outside of it
        /// lying in the original, and with the resilient sphere one inside it
        /// that sinks. What counts is SinksInLiquid from COMOBJ.DAT.
        /// </summary>
        public const int QuestItemFirstId = 0x0110;

        public const int QuestItemLastId = 0x011F;

        public static bool IsQuestItem(int objectId)
        {
            return objectId >= QuestItemFirstId && objectId <= QuestItemLastId;
        }

        /// <summary>
        /// Bit 0 of the "owner" field: the door is spiked.
        ///
        /// uw-formats.txt says bit 1. That is wrong, and the reference
        /// shows it in two places independently: it checks "owner &amp; 1" when
        /// looking at a door (door.LookAt) and, when striking a spiked
        /// door, uses "owner >> 1" as the DURABILITY OF THE SPIKE (damage.cs). The spike itself
        /// sets owner to 63 - that is exactly bit 0 plus the highest possible durability
        /// 31. With bit 1 as the marker this calculation would not work out.
        /// </summary>
        public static bool IsDoorSpiked(UWObject door)
        {
            return (door.Owner & 0x1) != 0;
        }

        /// <summary>How much the spike can still take - the upper five bits of the
        /// "owner" field. Whoever strikes a spiked door hits the spike, not
        /// the door.</summary>
        public static int GetDoorSpikeStrength(UWObject door)
        {
            return door.Owner >> 1;
        }

        /// <summary>
        /// Sets the durability of the spike. AT ZERO THE SPIKED BIT STAYS (damage_object,
        /// UnderworldExhumed combat/DAMAGE.C, keeps owner bit 0 and writes the strength above it):
        /// the spike takes no more, so the next blows wear the door again, but the door still
        /// reads "spiked" (LOOK.C tests bit 0) and still keeps creatures out (UseRect) until it is
        /// opened, which clears the bit (OpenDoor).
        /// </summary>
        public static void SetDoorSpikeStrength(UWObject door, int strength)
        {
            if (strength < 0)
                strength = 0;

            door.Owner = (ushort)(0x1 | ((strength > 31 ? 31 : strength) << 1));
        }

        /// <summary>What a freshly placed spike can take - the reference simply writes
        /// 63 into the field, i.e. marker plus full durability.</summary>
        public const int FreshDoorSpikeOwner = 63;

        /// <summary>Bit 0 of the lock object's "flags" field (= absolute bit 9 of the raw word -
        /// our already masked flags nibble starts there at bit 0): locked (1)
        /// or open (0).</summary>
        public static bool IsLockLocked(UWObject lockObject)
        {
            return (lockObject.Flags & 0x1) != 0;
        }

        /// <summary>Locks or unlocks a lock object directly. A DOOR keeps its state in
        /// UWDoor (UWLockState) and writes it through as it changes; a barrel or chest has no such
        /// component, so key and lockpick change its lock object itself.</summary>
        public static void SetLockLocked(UWObject? lockObject, bool locked)
        {
            if (lockObject == null)
                return;

            lockObject.Flags = (ushort)(locked ? lockObject.Flags | 0x1 : lockObject.Flags & ~0x1);
        }

        /// <summary>Bit 1 of the lock object's "flags" field. The docs call it "use once";
        /// the original reads it the other way round (see UWLockRules.Unlock): SET,
        /// the lock stays when it is opened and can be locked again; CLEAR, it is taken off and
        /// gone. 81 of the 84 locks in the nine levels carry it.</summary>
        public static bool IsLockKeptWhenOpened(UWObject? lockObject)
        {
            return lockObject != null && (lockObject.Flags & 0x2) != 0;
        }

        /// <summary>Lower 6 bits of the lock object's "quantity/special link" field = lock ID.
        /// Must match GetKeyId of a key.</summary>
        public static int GetLockId(UWObject lockObject)
        {
            return lockObject.Quantity & 0x3F;
        }

        /// <summary>"owner" field of a key object = key ID.</summary>
        public static int GetKeyId(UWObject key)
        {
            return key.Owner;
        }

        /// <summary>Whether a trap or trigger leads to something: its link in a level, the target it holds when carried
        /// (UWObject.LinksToTarget).</summary>
        public static bool HasTarget(UWObject trap) => trap.Contents.Count > 0 || trap.Quantity > 0;

        /// <summary>
        /// What the special link of an object names: the first thing it holds, and for a trap or trigger of a level, which
        /// holds nothing, the record of its index. The quantity bit is not asked there: many shipped triggers carry it
        /// although the field is a link (313 in the first game, 1488 in the second). Only the ONE directly linked object,
        /// not the chain behind it.
        /// </summary>
        public static UWObject? GetLinkedObject(UWObject source, List<UWObject?>? masterlist)
        {
            if (source.Contents.Count > 0)
                return source.Contents[0];

            int index = source.LinksToTarget ? source.Quantity : 0;

            if (index <= 0 || masterlist == null || index >= masterlist.Count)
                return null;

            return masterlist[index];
        }

        /// <summary>Searches recursively (also in containers, nested to any depth) for
        /// a key whose key ID matches the given lock ID. Only for
        /// Modern (automatic check on an attempt to open, see UWDoorUse) - Original instead requires
        /// explicitly applying a specific key to the door in use mode (see UWUseOn), no search
        /// needed.
        ///
        /// NOT THE LOCKPICK (GitHub issue 37): it sits among the keys (257, see
        /// LockpickObjectId) and its owner field - the key id of a key - is mostly 0, so it would "fit" every lock with
        /// id 0 and the modern scheme would open such a door at once, whatever the Picklock skill. A lockpick is never a
        /// key; it is used on a lock with its skill roll (UWItemTargetRules).
        ///
        /// AND THE KEY RULE OF THE ORIGINAL (UnlockDoor, UWLockRules.Unlock): a lock of id 0 takes no key, and a key of id
        /// 0 opens nothing. The modern path searches by itself, so it applies that rule too: otherwise a lock 0 would open
        /// for anything of id 0 - the lockpick above all.</summary>
        public static UWObject? FindMatchingKey(IEnumerable<UWObject?> items, int lockId)
        {
            if (lockId <= 0)
                return null;

            foreach (UWObject? item in items)
            {
                if (item == null)
                    continue;

                if (item.GetCategory() == UWObject.ObjectCategoryEnum.KeysLockpickLock && item.ID != LockObjectId
                    && item.ID != LockpickObjectId)
                {
                    if (GetKeyId(item) == lockId)
                        return item;
                }
                else if (item.GetCategory() == UWObject.ObjectCategoryEnum.Containers)
                {
                    UWObject? found = FindMatchingKey(item.Contents, lockId);

                    if (found != null)
                        return found;
                }
            }

            return null;
        }

        /// <summary>Target tile coordinates of a trigger (Quality/Owner), analogous to the already
        /// verified teleport trap pattern (there the TRAP itself carries
        /// Quality/Owner as target X/Y). For the door trap the target coordinates, according to
        /// the wording of the docs, are on the TRIGGER instead - not yet verified live, can be
        /// corrected by testing.</summary>
        public static (int X, int Y) GetTriggerTargetTile(UWObject trigger)
        {
            return (trigger.Quality, trigger.Owner);
        }



        /// <summary>Blood splatter on a hit: "some_blood", the first class-7 animation
        /// (0x1C0 = 448; SpawnClass7Object_seg044_A33 adds 0x1C0 to the offset, and
        /// AttackerAppliesFinalDamage spawns the blood with offset 0, labels B53-B75).</summary>
        public const int BloodEffectObjectId = 0x1C0;

        /// <summary>Hit without blood: the same object as the flash on a door or a barrel,
        /// class-7 offset 0x0B (AttackerAppliesFinalDamage label C03). Kept under its old name
        /// for the callers.</summary>
        public const int DustEffectObjectId = FlashEffectObjectId;

        /// <summary>
        /// Which effect appears on a hit, from table byte 8 of the creature: bits 3-4 nonzero
        /// bleed (the blood splat), zero flash (AttackerAppliesFinalDamage labels B49-C17,
        /// "shr 3; and 3"). On the game's data only bit 3 ever varies.
        ///
        /// Code 0 is carried by skeleton, ghost, earth golem, shadow beast and reaper - all
        /// creatures without blood; rotworm, slug, bat, rat and spider bleed.
        /// </summary>
        public static int GetHitEffectObjectId(int bloodAndRemains)
        {
            return ((bloodAndRemains >> 3) & 3) == 0 ? FlashEffectObjectId : BloodEffectObjectId;
        }
        /// <summary>The flash that appears when a weapon hits something that is not a creature
        /// (door, chest, barrel): animation object 0x1C0 + 0x0B, as the original spawns it
        /// for object hits (AttackerAppliesFinalDamage label C03).</summary>
        public const int FlashEffectObjectId = 0x1C0 + 0x0B;

        /// <summary>
        /// The splash on water: class-7 offset 6, so object 0x1C6 = 454, string block 4 entry
        /// 454 "a_splash". The original spawns it in exactly two places, and both push the 6
        /// together with an animation duration of 3:
        ///
        ///   - a land creature that ends its step in deep water (seg006_1477_476, asm line
        ///     41433), which is the one splash of a DROWNING;
        ///   - a flying object that comes to rest on a water tile
        ///     (ObjectHitsFloorTileDestroyTalismans_seg029_C6F, labels C96 to CC8: the object's
        ///     byte 0x0A bits 4-6, the tile state, equal to 1), which is the splash of
        ///     everything that FALLS in.
        ///
        /// Nothing that is merely PLACED on a water tile gets one, so a drowning
        /// shows exactly one splash although the loot goes into the water as
        /// well.
        /// </summary>
        public const int SplashEffectObjectId = 0x1C0 + 6;

        /// <summary>The 3D-model containers standing in the world (major class 5, minor
        /// class 1): barrel, chest, nightstand. Using them spills their contents onto the
        /// tile instead of opening a container panel.</summary>
        public const int BarrelObjectId = 0x015B;

        public const int ChestObjectId = 0x015D;

        public const int NightstandObjectId = 0x015E;

        /// <summary>The bridge (356), the moongate (346) and the force field (365) - further fixed
        /// things in the world that several systems recognise by number.</summary>
        public const int BridgeObjectId = UWObjectIds.Bridge;

        public const int MoongateObjectId = 0x015A;

        public const int ForceFieldObjectId = 365;

        /// <summary>The moonstone (294) - the Gate Travel spell and the save game know it.</summary>
        public const int MoonstoneObjectId = UWObjectIds.Moonstone;

        /// <summary>Ammunition starts at 16: the crossbow bolt is 17, the arrow 18.</summary>
        public const int FirstAmmunitionObjectId = 0x10;

        public const int CrossbowBoltObjectId = 17;

        public const int ArrowObjectId = 18;

        /// <summary>Creatures are the objects 64 to 127 (UWObjectIds.IsCreature).</summary>
        public const int FirstCritterObjectId = UWObjectIds.FirstCreature;

        public const int LastCritterObjectId = UWObjectIds.LastCreature;

        /// <summary>The quality field has six bits.</summary>
        public const int MaxQuality = UWObjectIds.MaxQuality;

        /// <summary>Major class of doors (5) and the render type of objects drawn by view
        /// direction (2, COMOBJ.DAT) - the lore check and the trade screen tell them apart.</summary>
        public const int DoorMajorClass = 5;

        public const int DirectionalRenderType = 2;

        /// <summary>Barrel, chest or nightstand - see UWContainerUse.</summary>
        public static bool IsWorldContainer(int objectId)
        {
            return objectId == BarrelObjectId || objectId == ChestObjectId
                || objectId == NightstandObjectId;
        }

        /// <summary>The base of the "fluids" objects a dead creature leaves: 0xD8 + (table byte
        /// 8 &gt;&gt; 5 &amp; 7), so 217 "a_dead rotworm" for index 1 (DropNPCRemains_seg006_5,
        /// 40801-40872). See GetRemainsObjectId.</summary>
        public const int FirstRemainsObjectId = 0xD8;

        /// <summary>The base of the corpse objects: 0xC0 + (table byte 0x0A &gt;&gt; 2 &amp; 7),
        /// placed with 7 in 16 (DropNPCRemains 41019-41050). Index 0 means none.</summary>
        public const int FirstCorpseObjectId = 0xC0;

        /// <summary>
        /// What remains of a creature, from table byte 8: 0xD8 + (byte &gt;&gt; 5 &amp; 7)
        /// (DropNPCRemains_seg006_5, 40872 "add ax, 0D8h"), -1 for index 0. The seven objects
        /// behind 0xD8:
        ///
        ///   217 a_dead rotworm            222 a_blood stain
        ///   218 some_rubble               223 a_blood stain
        ///   219 a_pile of wood chips
        ///   220 a_pile of bones
        ///   221 a_blood stain
        ///
        /// The earlier reading "216 + (bits 4-7) / 2" from uw-formats.txt gives the same
        /// numbers; the formula now follows the disassembly (deviation 51).
        /// </summary>
        public static int GetRemainsObjectId(int bloodAndRemains)
        {
            int index = (bloodAndRemains >> 5) & 7;

            return index == 0 ? -1 : FirstRemainsObjectId + index;
        }
        /// <summary>Fountain, the basin - according to the user, using it refreshes the player.</summary>
        public const int FountainObjectId = 302;

        /// <summary>Fountain, the animated water. A fountain consists of TWO objects on
        /// the same tile: the basin (302) and the water (457), which sits one height step
        /// above it and is therefore hit when looking straight ahead (all five
        /// fountains on level 1 are built so). Both must have the same effect, otherwise
        /// nothing happens depending on the viewing angle.</summary>
        public const int FountainWaterObjectId = 457;

        /// <summary>Cauldron - using it only reports that it is empty.</summary>
        public const int CauldronObjectId = 303;

        /// <summary>"The waters of the fountain renew your strength." (string block 1) - only from a
        /// fountain whose enchantment is of the healing class (Fountain_seg040_352B_1816, 0xF9 there).</summary>
        public const int FountainMessageIndex = 250;

        /// <summary>"The water refreshes you." - every other fountain, enchanted or not (0xED);
        /// drinking water says the same (UWStringIds).</summary>
        public const int FountainRefreshMessageIndex = UWStringIds.WaterRefreshesMessage;

        /// <summary>The healing class: the fountain says "renew your strength" for it.</summary>
        public const int FountainHealMajorClass = 4;

        /// <summary>
        /// THE ENCHANTMENT AS CLASSES, GetItemEnchantment_seg040_352B_257C (as used for the
        /// fountain: not every fountain heals, and the one on level 1 not
        /// fully): traps and triggers carry none; otherwise the spell object as FindSpellObject finds
        /// it. One linked with no charge left is not found four times in ten (the same roll as the
        /// wand's, UWItemUse). Its field read in two forms: with the spell format flag the item
        /// classes (13 and up, -1 for a zero upper part - found, but nothing to cast), without it
        /// the major class in bits 4-8 and the minor in bits 0-3 - the form the traps' classes have.
        /// False when there is no enchantment.
        /// </summary>
        public bool TryGetEnchantmentClass(UWObject item, out int majorClass, out int minorClass)
        {
            return TryDecodeSpell(item, false, out UWObject? _, out majorClass, out minorClass, out bool _);
        }

        /// <summary>"The cauldron is empty." (string block 1).</summary>
        public const int CauldronMessageIndex = 275;

        /// <summary>a_move trigger: lies in the tile itself and fires on entering.</summary>
        public const int MoveTriggerId = 0x01A0;

        /// <summary>a_pick up trigger: fires when the player picks up the object it is
        /// attached to. This is how the headless appears on level 3: the bag on 49/52 carries it, and
        /// behind it is a create trap on 44/55.</summary>
        public const int PickUpTriggerId = 0x01A1;

        /// <summary>a_create object trap - creates an object from the template the
        /// sp_link points to, with chance (63 - quality) in 63 (UWTrapRules.CreateObjectRollFails).</summary>
        public const int CreateObjectTrapId = 0x0187;

        /// <summary>a_change terrain trap - turns a solid tile into floor and
        /// vice versa. This is how the secret passages work (see UWTrapRules).</summary>
        public const int ChangeTerrainTrapId = 0x0185;

        /// <summary>a_damage trap - damage or poison on whoever fires it.</summary>
        public const int DamageTrapId = 0x0180;

        /// <summary>an_arrow trap - fires a projectile.</summary>
        public const int ArrowTrapId = 0x0182;

        /// <summary>
        /// Which ammunition an arrow trap fires.
        ///
        /// The object number is split over two fields: the lower five bits in "owner", the
        /// upper ones in "quality". Cross-checked on all seven arrow traps in the game - each
        /// gives a sensible object: twice a boulder (340), a skull (195),
        /// a bone (196) and twice a crossbow bolt (17).
        /// </summary>
        public static int GetArrowTrapAmmunitionId(UWObject trap)
        {
            return trap.Owner | (trap.Quality << 5);
        }

        /// <summary>A damage trap with "owner" set poisons instead of doing
        /// damage. Of 26 damage traps in the game, two do this.</summary>
        public static bool IsPoisonDamageTrap(UWObject trap)
        {
            return trap.Owner != 0;
        }

        /// <summary>a_delete object trap - removes an object from the world. Usually the
        /// fake wall, after the terrain trap has opened the tile behind it.</summary>
        public const int DeleteObjectTrapId = 0x018B;

        /// <summary>a_set variable trap. Changes a game variable (see UWGameSession.Variables)
        /// or, for variable number zero, a quest flag. The number is in ZPos, the
        /// operation in Heading, the right operand in Quality/Owner/YPos - see
        /// GetVariableOperand.</summary>
        public const int SetVariableTrapId = 0x018D;

        /// <summary>a_check variable trap. Compares one or more game variables and
        /// branches the trap chain accordingly.</summary>
        public const int CheckVariableTrapId = 0x018E;

        /// <summary>a_spelltrap. Casts a spell: Quality is the major class, Owner the
        /// minor class (the reference: a_spell_trap.Activate). In uw1 there are two - on level 5
        /// at 10/45 a projectile spell (5/3) and on level 7 at 55/6 a
        /// cutscene (14/3).</summary>
        public const int SpellTrapId = 0x0186;

        /// <summary>a_pit trap. Does nothing in UW1 - UseTrap (TRIGGER.C) has no case for it and
        /// the chain goes on through its link (UWTrapRules).</summary>
        public const int PitTrapId = 0x0184;

        /// <summary>
        /// a_ward trap. Does not occur in any level of the shipped data - it is only created
        /// during play when the player places a ward rune (spell class 8, minor class 3,
        /// see UWSummonSpellRules).
        ///
        /// "quality" is the class of creature it responds to; 0x3F means "to
        /// any". The ward rune sets it with 0x3F.
        /// </summary>
        public const int WardTrapId = 0x0189;

        /// <summary>The "any creature" marker in the quality field of the a_ward trap.</summary>
        public const int WardTrapAnyClass = 0x3F;

        /// <summary>an_inventory trap. Checks whether the player carries a specific item
        /// - see GetInventoryTrapItemId.</summary>
        public const int InventoryTrapId = 0x018C;

        /// <summary>
        /// Which item an an_inventory trap looks for. Quality forms the upper, Owner
        /// the lower digits (the reference: an_inventory_trap.Activate).
        ///
        /// The only trap of this kind in uw1 is on level 7 at 21/41 and carries
        /// quality 8 and owner 17 - together 273, a crystal splinter.
        /// </summary>
        public static int GetInventoryTrapItemId(UWObject trap)
        {
            return ((trap.Quality & 0x3F) << 5) | (trap.Owner & 0x3F);
        }

        /// <summary>an_open trigger. Fires when a door is opened.
        ///
        /// IT HANGS OFF THE DOOR CHAIN, not in the tile list: the door points via sp_link
        /// to its a_lock, and that one's link leads on to the trigger. Counted across all nine
        /// levels there are six of them, on levels 1, 3, 7 and 8.</summary>
        public const int OpenTriggerId = 0x01A5;

        /// <summary>
        /// The right operand of a variable trap: Quality and Owner together form the
        /// upper digits, YPos the lower three.
        ///
        /// Both variable traps use the same composition - for one it is the
        /// value used in the calculation, for the other the target value of the comparison.
        /// </summary>
        public static int GetVariableOperand(UWObject trap)
        {
            return ((((int)trap.Quality << 5) | trap.Owner) << 3) | trap.YPos;
        }

        /// <summary>"quality" of an a_door trap: 1 open only, 2 close only,
        /// 3 toggle (uw-formats.txt 6.1.2).</summary>
        public const int DoorTrapOpenAction = 1;

        public const int DoorTrapCloseAction = 2;

        public const int DoorTrapToggleAction = 3;

        /// <summary>Cutscene with the window images - uw-formats.txt literally calls them
        /// "look" graphics for windows to abyss volcano core.</summary>
        public const string WindowCutsceneFile = "CS400.N01";

        /// <summary>The two wall textures that show a window opening. Wall decorations
        /// (object 366/367) take their texture via the owner field from the level's wall texture list,
        /// so their meaning lies solely in the texture. On all nine levels
        /// the eleven windows use only these two indices (level 3 uses 127, all others
        /// 142).
        ///
        /// ONLY A FALLBACK NOW: TERRAIN.DAT assigns every wall texture a terrain type,
        /// and exactly these two are listed there as Window - see UWTerrain.IsWindowWall, which
        /// UWObjectSpawner prefers. The list here only applies when the file
        /// is missing.</summary>
        public static bool IsWindowTexture(int textureIndex)
        {
            return textureIndex == 127 || textureIndex == 142;
        }

        /// <summary>Frame in WindowCutsceneFile for a level: the deeper, the more lava
        /// is visible below the window. Windows exist on levels 1 to 7, which are
        /// frames 0 to 6 - frames 0 and 1 are identical, from frame 2 the image becomes
        /// increasingly red. Frame 7 is not an image of its own but the usual
        /// animator delta back to frame 0 for the loop.</summary>
        public static int GetWindowFrame(int levelIndex)
        {
            if (levelIndex < 0)
                return 0;

            return levelIndex > 6 ? 6 : levelIndex;
        }

        /// <summary>The object that carries a spell: id 288, decomposed 4-2-0. A
        /// wand links to it instead of carrying the spell itself.</summary>
        public const int SpellObjectId = UWObjectIds.SpellObject;

        /// <summary>Bit 2 of the flags. It decides how the link is to be read - a rune spell
        /// number with the bit set, major and minor class without it (see
        /// UWArmourProtection.TryGetWearableEnchantment, which reads the other form).</summary>
        public const int SpellFormatFlag = 0x4;

        /// <summary>
        /// Which rune spell an item casts, or -1.
        ///
        /// A wand does NOT carry the spell itself. It has no quantity, and its
        /// link field points to a separate object of type 288 - decomposed 4-2-0, exactly
        /// what the reference searches for in the chain. That object's link carries the spell, its
        /// quality the charges.
        ///
        /// How the link is to be read is given by bit 2 of the flags:
        ///
        /// - SET: major class is (link &amp; 0x1FF) >> 6. If it is zero, the
        ///   lower six bits simply hold the number of a rune spell. Otherwise it would be a
        ///   class from 12 upwards, which we do not have.
        /// - NOT SET: the form of weapon enchantments, (link &amp; 0x1FF) >> 4 and
        ///   (link &amp; 0xF). Not a castable spell.
        ///
        /// Example: a wand links to a spell object with flags 12 and link 538.
        /// Bit 2 is set, 538 &amp; 0x1FF gives 26,
        /// of which >> 6 is zero - so rune spell 26, which is Name Enchantment. An enchanted dagger has flags 8, where the bit
        /// is not set, and the other form applies.
        /// </summary>
        public int GetObjectSpellIndex(UWObject item, out int charges)
        {
            charges = 0;

            UWObject? spell = FindSpellObject(item);

            if (spell == null)
                return -1;

            if ((spell.Flags & SpellFormatFlag) == 0)
                return -1;

            int raw = spell.Quantity & 0x1FF;

            if ((raw >> 6) != 0)
                return -1;

            charges = spell.Quality;

            return raw & 0x3F;
        }

        /// <summary>Item spells start at this major class: in the spell form a non-zero
        /// (link &amp; 0x1FF) >> 6 is added to 12, as the original's enchantment lookup does
        /// (see UWItemUse.TryCastFromItem).</summary>
        public const int FirstItemSpellMajorClass = 13;

        /// <summary>
        /// The other half of GetObjectSpellIndex: a spell only items carry, given by its major
        /// class (13 and up) and minor class instead of a rune spell number. False when the item
        /// carries none or a rune spell.
        ///
        /// Of the real items in the nine levels only two such spells occur:
        /// 13/5 Hallucination on five red potions, a green potion and a scroll, and 13/3 on the
        /// wand of the Frog on level 4 at 46/47. What they do is UWItemSpellRules.
        /// </summary>
        public bool TryGetItemClassSpell(UWObject item, out int majorClass, out int minorClass)
        {
            majorClass = -1;
            minorClass = 0;

            UWObject? spell = FindSpellObject(item);

            if (spell == null || (spell.Flags & SpellFormatFlag) == 0)
                return false;

            int raw = spell.Quantity & 0x1FF;

            if ((raw >> 6) == 0)
                return false;

            majorClass = (raw >> 6) + FirstItemSpellMajorClass - 1;
            minorClass = raw & 0x3F;

            return true;
        }

        /// <summary>
        /// Finds the spell object: decode_obj_spell's, without its roll (TryDecodeSpell with always_decode). Two cases:
        ///
        ///   1. It has NO quantity and links to a chain - the spell object lies there.
        ///      This is how a wand is attached to its spell.
        ///   2. It has a quantity AND is enchanted - then it carries the spell ITSELF, and
        ///      the quantity field is not a quantity at all but the spell id.
        ///
        /// CASE 2 IS THE POTION. SAVE3 holds six of them, all with the quantity bit, all with the
        /// enchanted bit, all with flags 12 - the same value as the spell object on a
        /// wand. Their quantity field holds 533, 534, 541, 542, 548 and 551; read via
        /// GetObjectSpellIndex that gives rune spells 21, 22, 29, 30, 36 and 39.
        ///
        /// Without this case a potion would have no effect - and worse: code that took its quantity field
        /// for a count and decremented it would silently change its spell.
        /// Hence IsStackable alongside.
        ///
        /// Doors are excluded, as in the reference: for them the same bit means
        /// something else. So is the rest of their major class 5 (0x140-0x17F: the writings,
        /// levers, decals), as the original's decode_obj_spell has it (OBJ_MAJOR != MAJOR_RECT,
        /// UnderworldExhumed obj/USEITEMS.C): the wall writing on level 3 at 29/44
        /// carries the enchanted bit, and its text number 651 would be read as a spell.
        /// </summary>
        public UWObject? FindSpellObject(UWObject item)
        {
            return TryDecodeSpell(item, true, out UWObject? spell, out int _, out int _, out bool _) ? spell : null;
        }

        /// <summary>
        /// decode_obj_spell, BOTH GAMES' ONE DECODER (uw1 and uw2 obj/USEITEMS.C, the same routine): the
        /// spell a thing carries - the spell object in its contents (a thing without the quantity bit), or for a
        /// thing with a quantity and the enchanted bit the thing itself (not major class 5, MAJOR_RECT: doors, writings,
        /// levers, decals); a trap or trigger carries none. Unless alwaysDecode (always_decode), a spell object of quality
        /// 0 hides 4 times in 10. castOnUse is ID_FLAG11; with it the major is 12 plus link bits 6 to 8 (-1 for 0: a rune
        /// spell, the effect its number) and the effect link bits 0 to 5, without it the major link &gt;&gt; 4 and the
        /// effect the low four bits. False when there is none.
        /// </summary>
        public bool TryDecodeSpell(UWObject obj, bool alwaysDecode, [NotNullWhen(true)] out UWObject? spell,
            out int major, out int effect, out bool castOnUse)
        {
            spell = null;
            major = 0;
            effect = 0;
            castOnUse = false;

            if (obj == null || UWObjectIds.Major(obj.ID) == TrapMajorClass)
                return false;

            if (!obj.HasQuantity)
            {
                spell = FindChainedSpellObject(obj);

                if (!alwaysDecode && spell != null && spell.Quality == 0 && _session.Random.Next(EmptySpellRollRange) < EmptySpellHidesBelow)
                    return false;
            }
            else if (obj.IsEnchanted && UWObjectIds.Major(obj.ID) != DoorMajorClass)
                spell = obj;

            if (spell == null)
                return false;

            int link = spell.Quantity & 0x1FF;

            castOnUse = (spell.Flags & SpellFormatFlag) != 0;

            if (castOnUse)
            {
                major = link >> 6;
                major = major == 0 ? -1 : major + FirstItemSpellMajorClass - 1;
                effect = spell.Quantity & 0x3F;
            }
            else
            {
                major = link >> 4;
                effect = spell.Quantity & 0xF;
            }

            return true;
        }

        /// <summary>decode_obj_spell's roll for a spell object of quality 0: hidden when 0 to 9 falls below 4.</summary>
        private const int EmptySpellRollRange = 10;

        private const int EmptySpellHidesBelow = 4;

        /// <summary>The spell object (0x120) in a thing's contents (Obj_InList on its link), or null.</summary>
        public static UWObject? FindChainedSpellObject(UWObject? obj)
        {
            return FindHeld(obj, SpellObjectId);
        }

        // Whether the quantity field is a count, and the 512 threshold from which it is a special
        // property, live in UWObject (IsStackable, SpecialPropertyThreshold).
        // The enchanted flag is not tested here; the original does not either, the
        // threshold already excludes an enchanted object (its spell sits in the same word from
        // 512 on, see FindSpellObject).

        /// <summary>The first object of that id a thing holds (one level, Obj_InList), or null; a thing with the quantity
        /// bit holds nothing.</summary>
        private static UWObject? FindHeld(UWObject? obj, int objectId)
        {
            if (obj == null || obj.HasQuantity)
                return null;

            foreach (UWObject at in obj.Contents)
            {
                if (at != null && at.ID == objectId)
                    return at;
            }

            return null;
        }

        /// <summary>
        /// Finds a damage trap in an item's chain - the same search as
        /// FindSpellObject, only for a different object number.
        ///
        /// NEEDED FOR POISONED POTIONS: if no spell is attached to a potion, the
        /// reference searches here instead (potion.QuaffPotion). The trap's quality is the
        /// base damage, its owner field says whether it is poison.
        /// </summary>
        public static UWObject? FindDamageTrapInChain(UWObject obj)
        {
            return FindHeld(obj, DamageTrapId);
        }

        /// <summary>
        /// The three trap types that can be disarmed: damage, teleport, arrow.
        /// The reference checks for this whether the lower six bits of the object number are at most
        /// two (trapdisarming.DisarmTrap) - that matches exactly 384, 385 and 386.
        /// </summary>
        public const int LastDisarmableTrapIndex = 2;

        /// <summary>
        /// Searches an item's chain for a trap that can be
        /// disarmed - as the reference does on looking and on disarming
        /// (trapdisarming).
        ///
        /// THE CHAIN CAN HAVE TWO FORMS: either the trap hangs directly off the
        /// item, or a TRIGGER hangs off it and the trap off that. Both
        /// are in the same major class 6 and differ in the minor class: from
        /// two it is a trigger (objects from 416), below that a trap (384 to 415).
        ///
        /// trigger stays null when the trap hangs directly.
        ///
        /// As in UW.EXE (SearchForTrap_ovr143_1829, DefuseTrap_sub_8E27D): nothing
        /// with the quantity bit, nothing with an empty special link; the first object of major
        /// class 6 in the chain under the special link; a trigger leads on through ITS special
        /// link (word +6, GetNextOrLinkedObject), not its next.
        ///
        /// records is the list a trigger's link names in a level (GetLinkedObject); a carried trigger holds its trap, null
        /// is enough then.
        /// </summary>
        public static bool TryFindDisarmableTrap(UWObject target, List<UWObject?>? records,
            [NotNullWhen(true)] out UWObject? trap, out UWObject? trigger)
        {
            trap = null;
            trigger = null;

            foreach (UWObject at in UWObjectChain.Held(target, records, UWLevArkLayout.ObjectCount))
            {
                if (at == null)
                    continue;

                if (UWObjectIds.Major(at.ID) == TrapMajorClass)
                {
                    UWObject? foundTrap = at;

                    if (UWObjectIds.Minor(at.ID) >= 2)
                    {
                        // A trigger: the trap hangs off ITS special link.
                        trigger = at;
                        foundTrap = GetLinkedObject(at, records);
                    }

                    if (foundTrap == null || (foundTrap.ID & 0x3F) > LastDisarmableTrapIndex)
                        return false;

                    trap = foundTrap;

                    return true;
                }
            }

            return false;
        }

        /// <summary>Major class of traps and triggers.</summary>
        public const int TrapMajorClass = 6;

        /// <summary>
        /// Light sources: 144 to 147 unlit, 148 to 151 lit (UWObjectIds).
        ///
        /// Read from the names in string block 4: lantern, torch, candle, taper, then
        /// the same four as "lit". So lighting simply means adding four.
        /// </summary>
        public const int FirstUnlitLightId = UWObjectIds.FirstUnlitLight;

        public const int LastUnlitLightId = UWObjectIds.LastUnlitLight;

        public const int LitLightOffset = UWObjectIds.LitLightOffset;

        public static bool IsUnlitLight(int objectId)
        {
            return objectId >= FirstUnlitLightId && objectId <= LastUnlitLightId;
        }

        public static bool IsLitLight(int objectId)
        {
            return objectId >= FirstUnlitLightId + LitLightOffset
                && objectId <= LastUnlitLightId + LitLightOffset;
        }

        /// <summary>A light source, lit or not - the eight numbers 144 to 151.
        /// The reference writes "(object number &amp; 0x1F8) equals 0x90" for this, which matches exactly
        /// the same eight. Needed for the condition word, see
        /// UWCombat.GetConditionStringIndex.</summary>
        public static bool IsAnyLight(int objectId)
        {
            return (objectId & 0x1F8) == FirstUnlitLightId;
        }

        /// <summary>The lantern - first of the four light sources.</summary>
        public const int LanternObjectId = UWObjectIds.Lantern;

        /// <summary>The torch.</summary>
        public const int TorchObjectId = UWObjectIds.Torch;

        /// <summary>Two object numbers are both called "a_piece of wood". A piece of wood
        /// and an oil flask make a torch.</summary>
        public const int FirstWoodObjectId = 204;

        public const int LastWoodObjectId = 205;

        /// <summary>The spike. It can be used to spike a closed door.</summary>
        public const int SpikeObjectId = 295;

        /// <summary>The rock hammer. It smashes boulders.</summary>
        public const int RockHammerObjectId = 296;

        /// <summary>The oil flask.</summary>
        public const int OilFlaskObjectId = 301;

        /// <summary>The Key of Infinity, assembled from the three
        /// key parts (see UWObjectCombining).</summary>
        public const int KeyOfInfinityObjectId = 231;

        /// <summary>The four boulders, from largest to smallest. The rock hammer turns
        /// each into the next smaller one; the smallest becomes sling stones.</summary>
        public const int FirstBoulderObjectId = UWObjectIds.FirstBoulder;

        public const int LastBoulderObjectId = UWObjectIds.LastBoulder;

        /// <summary>The sling stone - what remains of the smallest boulder.</summary>
        public const int SlingStoneObjectId = 16;

        /// <summary>Maximum fill of a light source - the quality field's six bits. Oil adds 32,
        /// more than that does not fit.</summary>
        public const int FullLightQuality = UWObjectIds.MaxQuality;

        /// <summary>This much oil fits in a flask.</summary>
        public const int OilFlaskFill = 32;

        /// <summary>
        /// Sets an item's object number and fetches its image and texture again.
        ///
        /// Both depend on the number and would otherwise stay the old ones - a piece of wood that
        /// becomes a torch kept showing the image of the wood. Lives here and not in the
        /// UI because by now several places repurpose an object: lighting,
        /// breaking, oil flask, rock hammer and combining from CMB.DAT.
        /// </summary>
        public static void SetObjectId(UWObject item, int objectId, UWTextures? textures)
        {
            if (item == null)
                return;

            item.ID = (ushort)objectId;

            if (textures == null)
                return;

            try
            {
                UWTexture texture = textures.GetTextureByType(
                    UWTexture.TextureTypes.OBJECTS, objectId);

                item.Icon = texture;
                item.Texture = texture;
            }
            catch
            {
                // Without an image the old one stays - no reason to revert the number.
            }
        }

        /// <summary>
        /// A burning light source goes out: its number drops back by LitLightOffset to the unlit
        /// counterpart and the image follows (SetObjectId); the remaining fuel stays in the quality.
        /// False if it was not burning. ONE mechanism for five events - burned out, put into the
        /// inventory outside a hand, put out by the use command, put down, landed after a throw.
        /// </summary>
        public static bool Extinguish(UWObject item, UWTextures? textures)
        {
            if (item == null || !IsLitLight(item.ID))
                return false;

            SetObjectId(item, item.ID - LitLightOffset, textures);

            return true;
        }

        /// <summary>The lit taper, the last of the four lit lights.</summary>
        public const int LitTaperObjectId = UWObjectIds.LitTaper;

        /// <summary>
        /// A burning light put into the world - put down, landed after a throw, a flying thing
        /// come to rest: it goes out, BUT NOT THE TAPER. ReturnObject and mob_to_static put out
        /// only the lit classes 4 to 6, the lantern, the torch and the candle (UnderworldExhumed
        /// MISSILE.C and OBJPHYS.C), so a lit taper
        /// stays lit on the ground. The inventory's rule
        /// (lit only in a hand) stays Extinguish's. A QUIRK SWITCH (quirks.litTaperStaysLit,
        /// LitTaperStaysLit): off, the taper goes out like the others.
        /// </summary>
        public bool ExtinguishInWorld(UWObject? item, UWTextures? textures)
        {
            if (item == null || (item.ID == LitTaperObjectId && _session.Rules.Quirks.LitTaperStaysLit))
                return false;

            return Extinguish(item, textures);
        }

        /// <summary>The original's lit taper on the ground, kept by default (the rule set's
        /// quirks.litTaperStaysLit).</summary>
        public const bool LitTaperStaysLit = true;
    }
}
