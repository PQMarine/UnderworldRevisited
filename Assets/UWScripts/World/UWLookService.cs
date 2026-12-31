using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE LOOK TEXTS: the look at a thing in the world or at a wall or floor, the description
    /// of an item with its detail by place (always with detail in the world, the Lore roll in the
    /// inventory, UWItemDescriptions), SpecialLook's line, the doors' names and conditions, the
    /// gravestone, the books and scrolls, Name Enchantment's identification, the modern Q over the
    /// interface, and the trap found on a look with its yes/no question. Everything is written to
    /// the message scroll (UWPresentationPort). ONE PER SESSION, its use port's (UWUsePort.Look), for both games.
    /// </summary>
    public sealed class UWLookService
    {
        private readonly UWGameSession _session;

        private readonly UWSceneObjects _scene;

        private readonly UWUsePort _port;

        public UWLookService(UWGameSession session, UWSceneObjects scene, UWUsePort port)
        {
            _session = session;
            _scene = scene;
            _port = port;
        }

        /// <summary>A game's look, its session's.</summary>
        public static UWLookService Of(UWGameSession session) => ((UWUsePort)session.Ports.Use).Look;

        private UWPresentationPort Scroll => UWPresentationPort.Of(_session);

        private UWDataImport.DataImport Data()
        {
            return _session.World.Data;
        }

        private int SkillValue(UWSkill skill)
        {
            return _session.PlayerState.Vitals != null ? _session.PlayerState.Vitals.Skills.GetSkill(skill) : 0;
        }

        // ------------------------------------------------- The look in the world

        /// <summary>
        /// Look: the description of the thing, or of the wall or floor texture. A thing with its record is looked at by the
        /// session (UWSessionLook.LookAtWorld): the lines through the port (SayLook), then the trap search with its question, and the
        /// look trigger after the answer.
        /// THE TRAP SEARCH ONLY WITH THE LOOK ICON LIT (Look_seg024_24DC_D20 calls SearchForTrap_ovr143_1829 only
        /// while the mode word dseg 268C is 3; the plain right-click look, mode 0, looks and then may pick up instead).
        /// Example: the poisoned potion on UW1's level 2, 14/51, never asks the trap question on a plain right-click look in the
        /// original. THE MODERN SCHEME has no look icon: its look key (Q) and the context menu's Look
        /// do nothing but look, the deliberate look of the icon, so they search as it does.
        /// </summary>
        public void LookAtTarget(UWEntityInfo target, string chunkDescription)
        {
            bool searches = _session.Command.Mode == UWCommandMode.Look || !_scene.UiScheme.Policy.TrapSearchNeedsLookMode;

            if (target != null)
            {
                if (target.ObjectData != null)
                    _session.Look.LookAtWorld(target.ObjectData, searches);
                else
                    SayLook(target);
            }
            else if (!string.IsNullOrEmpty(chunkDescription))
            {
                // WITH "You see": walls and floors report like this in the original too. The texture names in block 10
                // already carry their article ("a stone wall", "nothing").
                Scroll.AddMessage(_session.ItemDescriptions.DescribeChunk(chunkDescription));
            }
            else
            {
                // NOTHING THERE: too dark to see that far, or the eye goes past everything. The
                // original has its own sentence for it, it does not stay silent.
                Scroll.AddGeneralMessage(_session.Game.Facts.Objects.NothingToSeeString);
            }
        }

        /// <summary>
        /// The look's lines at a thing in the world (the port's part of UWSessionLook.LookAtWorld): a gravestone's inscription
        /// and picture, else the look sentence (null where the original's look prints nothing) and SpecialLook's line after
        /// it; a window's picture within the look's detail range.
        /// </summary>
        public void SayLook(UWEntityInfo target)
        {
            if (target == null)
                return;

            if (!TryShowGravestone(target))
            {
                // Null where the original's look prints nothing (UWItemDescriptions.LookSaysNothing).
                string look = BuildLookDescription(target);

                if (look != null)
                    Scroll.AddMessage(look);

                // SpecialLook (LOOK.C) after the look line: a closed door with its spike bit adds
                // "The door is spiked." (string 0x83) - the door's own sentence comes first.
                string special = BuildSpecialLookLine(target);

                if (special != null)
                    Scroll.AddMessage(special);
            }

            // A window additionally shows a picture in the view window - the deeper the level,
            // the more lava (uw-formats.txt on CS400.N01: "look" graphics for windows to abyss
            // volcano core). ONLY FROM CLOSE BY: RectLook shows it for a look with detail, which
            // player_3dlook gives within 0x48 only (UWReachRules.LookDetailDistanceSquared).
            UWHudPictures pictures = _port.LookPictures;

            if (target.IsWindow && pictures != null && UWReachMeasure.IsWithinLookDetail(_session, target))
                pictures.ShowWindowPicture(_session.World.LevelIndex);
        }

        /// <summary>The look sentence for a thing in the world and SpecialLook's line, without the look's triggers, pictures and
        /// trap search - for Name Enchantment on something that cannot be identified (a creature, a door: "The door is
        /// spiked.").</summary>
        public void SayPlainLook(UWEntityInfo target)
        {
            if (target == null)
                return;

            string look = BuildLookDescription(target);

            if (!string.IsNullOrEmpty(look))
                Scroll.AddMessage(look);

            string special = BuildSpecialLookLine(target);

            if (!string.IsNullOrEmpty(special))
                Scroll.AddMessage(special);
        }

        /// <summary>Q over the interface: the thing in the slot under the pointer, or nothing.</summary>
        public void LookAtUi(Vector2 pointer)
        {
            if (_scene.Modern.Bags != null && _scene.Modern.Bags.TryLookAt(pointer))
                return;

            if (_scene.Modern.ActionBar != null)
                _scene.Modern.ActionBar.TryLookAt(pointer);
        }

        /// <summary>Inscription and picture of a gravestone (reference gravestone.DisplayGrave):
        /// string block 8, picture from CS401.N01 via GRAVE.DAT. Returns false if it is not a
        /// gravestone with a grave number.</summary>
        public bool TryShowGravestone(UWEntityInfo target)
        {
            int grave = target != null ? UWEndgameRules.GetGraveNumber(target.ObjectData) : -1;

            if (grave < 0 || Data() == null)
                return false;

            string text = _session.EndgameRules.GetGraveText(grave);

            if (!string.IsNullOrEmpty(text))
                Scroll.AddMessage(text);

            if (_port.LookPictures != null)
                _port.LookPictures.ShowGravePicture(_session.EndgameRules.GetGraveFrame(grave));

            return true;
        }

        // ------------------------------------------------- Look texts and descriptions

        /// <summary>
        /// Look message of a target. Doors get their condition inserted, as in the original:
        /// "Right-click look shows the condition of the
        /// door. Sturdy, badly damaged, broken."
        /// </summary>
        private string BuildLookDescription(UWEntityInfo target)
        {
            // Wall inscriptions already carry their finished wording (see UWEntityInfo).
            if (target.ShowDescriptionVerbatim)
                return target.Description;

            // The force field: the original's look says nothing at all.
            if (_session.ItemDescriptions.LookSaysNothing(target.ObjectData))
                return null;

            // AN ITEM ON THE FLOOR is described like one in the backpack. This shows with
            // stacks: the original counts them in the world too ("13 arrows" instead of "an
            // arrow"). With the same message the condition word and
            // enchantment come along - the same information as in the inventory.
            //
            // Only for pickable things: creatures, doors and fixed scenery do carry
            // object data too, but no quantity and no item condition.
            if (target.CanBePickedUp && target.ObjectData != null)
            {
                string itemMessage = DescribeInventoryItem(target.ObjectData, WorldLookDetail);

                if (!string.IsNullOrEmpty(itemMessage))
                    return itemMessage;
            }

            string raw = target.Description;

            // A CREATURE WITH ATTITUDE: "You see a mellow outcast named Bragit." The word comes from string block 5 from 96 (hostile, upset,
            // mellow, friendly), the article follows it, the name is in block 7 and
            // appears immediately, without having to have talked - as in the reference
            // (npc.RegularNPCDescription).
            // Only for a creature that is not an item (the wording is in UWItemDescriptions).
            string creature = target.CanBePickedUp
                ? null
                : _session.ItemDescriptions.DescribeCreature(target.ObjectData as UWNpc, raw);

            if (creature != null)
                return creature;

            string condition = null;

            if (target.IsDoor)
            {
                // A SPIKED DOOR is described like any door; "The door is spiked." follows as a line of
                // its own (BuildSpecialLookLine). The reference's door.LookAt leaves before the description
                // and says only that; the original gives the door's sentence first, then the spike.

                // OPEN OR CLOSED comes from the door itself, not from the text frozen at spawn time:
                // the object id only changes when the world is captured, the leaf swings long before.
                // Block 4 names the closed doors "a_door", the open ones "an_open door" - the door on
                // level 2, tile 61/6 would say "open door" whether open or not.
                IUsableDoor mover = target.GetComponentInParent<IUsableDoor>();

                // A DOOR ON ITS WAY IS "a moving door": the original swaps it for object 0x1CF
                // while it swings or the grate runs (OpenDoor_seg040_352B_21E6 through
                // seg040_352B_20CD), and looking at that names only it - no condition, no owner.
                if (mover != null && mover.IsMoving)
                {
                    string moving = GetObjectName(MovingDoorObjectId);

                    if (!string.IsNullOrEmpty(moving))
                        return _session.ItemDescriptions.DescribeScenery(moving, null, null);
                }

                string stateName = mover != null && target.ObjectData != null
                    ? GetDoorName(target.ObjectData.ID, mover.IsClosed) : null;

                if (!string.IsNullOrEmpty(stateName))
                    raw = stateName;

                UWDamageable damageable = target.GetComponentInParent<UWDamageable>();

                condition = damageable == null ? null : GetConditionWord(damageable);
            }

            // WHO OWNS IT belongs on fixed scenery too: the original says "You see a sturdy chest
            // belonging to a green goblin." for barrels and chests. Items on the floor get it through DescribeInventoryItem above. The door's
            // condition word goes before its name (UWItemDescriptions.DescribeScenery).
            return _session.ItemDescriptions.DescribeScenery(raw, condition, target.ObjectData);
        }

        /// <summary>
        /// SpecialLook (LOOK.C), the line after the look sentence: for a closed door at rest whose
        /// owner bit 0 is set, "The door is spiked." (string 0x83); for a key or bones the line of
        /// UWItemDescriptions.SpecialLookLine. Null when there is none.
        /// </summary>
        private string BuildSpecialLookLine(UWEntityInfo target)
        {
            if (target == null || target.ObjectData == null)
                return null;

            // A key, bones: UWItemDescriptions.SpecialLookLine - but in the world only with detail.
            // player_3dlook (INTERACT.C) passes LookAt a lore of 1 only for a thing that cannot be
            // picked up and lies in reach, else 0, and KeyLook and BonesLook print only above 0.
            // Every key and every skull or bone can be picked up, so in the world neither says
            // more; the inventory look does. The spiked door's line asks for no detail.
            if (!target.IsDoor)
                return target.CanBePickedUp ? null
                    : _session.ItemDescriptions.SpecialLookLine(target.ObjectData);

            if (!UWObjectMechanics.IsDoorSpiked(target.ObjectData))
                return null;

            IUsableDoor mover = target.GetComponentInParent<IUsableDoor>();

            if (mover != null && (!mover.IsClosed || mover.IsMoving))
                return null;

            string spiked = Scroll.GetGeneralMessage(_session.Game.Facts.Objects.DoorSpikedString);

            return string.IsNullOrEmpty(spiked) ? null : spiked;
        }

        /// <summary>The block 4 name of a door in its current state: the closed doors are 320 to
        /// 327, the same doors open lie eight higher (see UWDoorRecord). Null without data.</summary>
        private string GetDoorName(int objectId, bool closed)
        {
            const int OpenOffset = UWObjectIds.FirstOpenDoor - UWObjectIds.FirstClosedDoor;

            if (Data() == null || objectId < UWObjectIds.FirstClosedDoor || objectId > UWObjectIds.LastOpenDoor)
                return null;

            int closedId = objectId >= UWObjectIds.FirstOpenDoor ? objectId - OpenOffset : objectId;

            return _session.Texts.RawObjectName(closed ? closedId : closedId + OpenOffset, null);
        }

        /// <summary>"a_moving door", the class-7 object a door becomes while it moves.</summary>
        private const int MovingDoorObjectId = 0x1CF;

        /// <summary>The raw block 4 name of an object, or null without data.</summary>
        private string GetObjectName(int objectId)
        {
            return _session.Texts.RawObjectName(objectId, null);
        }

        /// <summary>Condition word from string block 5 - broken, badly damaged, damaged, sturdy,
        /// massive - for a door or another thing with health (see UWItemDescriptions).</summary>
        private string GetConditionWord(UWDamageable damageable)
        {
            return _session.ItemDescriptions.GetConditionWord(damageable.GetConditionStringIndex());
        }

        /// <summary>
        /// The look message for an item in the inventory or on the floor, with condition word,
        /// quantity, enchantment and owner - the wording is in UWItemDescriptions.
        /// </summary>
        public string DescribeInventoryItem(UWObject item, int detail = UWItemDescriptions.DetailFromLoreCheck)
        {
            if (item == null || Data() == null)
                return null;

            return _session.ItemDescriptions.DescribeItem(item, SkillValue(UWSkill.Lore), detail);
        }

        /// <summary>The detail level of a look at an item in the world: always 1, no Lore roll
        /// (Look_seg024_24DC_D20, see UWItemDescriptions.DetailFromLoreCheck).</summary>
        private const int WorldLookDetail = 1;

        /// <summary>Looking at an item in the inventory: its look sentence, then SpecialLook's line
        /// (UWItemDescriptions.SpecialLookLine) - both schemes.</summary>
        public void AddItemLookMessages(UWObject item)
        {
            Scroll.AddMessage(DescribeInventoryItem(item));

            string special = _session.ItemDescriptions.SpecialLookLine(item);

            if (special != null)
                Scroll.AddMessage(special);
        }

        // ------------------------------------------------- Books and scrolls

        /// <summary>
        /// The line before the text: "You read the " + the item's name + "...", for books and
        /// scrolls alike (UseReadable_seg040_352B_19A8 and Read_ovr122_586, which put the item name
        /// between two strings of UW.EXE; "UNNAMED" when it has none). In the original a right click gives "You see a ragged scroll.", "You read the
        /// scroll...", then the text; a left click the last two only. The sentence is
        /// UWItemMessages.ReadHeader's.
        /// </summary>
        private string ReadHeader(UWObject item)
        {
            return _session.Texts.Items.ReadHeader(item.ID);
        }

        /// <summary>
        /// Reads a book or scroll. Returns false if the object is neither or
        /// has no text - then the caller should carry on as before.
        ///
        /// Without text are the picture parchments and the map. In the original they have their own
        /// display, which we do not have yet.
        ///
        /// Three parts are printed: the look message, the reading hint and the text. With
        /// short texts all three are in the box at once, with long ones the first
        /// two scroll out, as in the original.
        /// </summary>
        public bool TryReadBook(UWObject item, bool looking)
        {
            if (item == null || Data() == null
                || item.GetCategory() != UWObject.ObjectCategoryEnum.BooksAndScrolls)
                return false;

            // An ENCHANTED scroll is a spell scroll and has no text: its quantity field
            // carries the spell, not a string pointer. In the original it only shows the
            // look message "You see a scroll of ...".
            //
            // The four spell scrolls of a save game all carry the bit,
            // the pure text scrolls none. Without this check one of them would produce a
            // plausible-looking but wrong text.
            if (item.IsEnchanted)
                return false;

            string look = string.Empty;

            try
            {
                look = DescribeInventoryItem(item);
            }
            catch
            {
                // A missing string entry is not an error - then the line is dropped.
            }

            // THE RECIPE is not read but used: with a bowl of the right things it becomes the
            // rotworm stew (UWStewRules). Only USING it mixes - a right click
            // reads its text as with every scroll.
            if (!looking && _session.StewRules.IsRecipe(item))
            {
                int line = _session.StewRules.TryMix(_session.PlayerState.Inventory);

                Scroll.AddGeneralMessage(line);

                return true;
            }

            // The map has its own sentence and NO reading hint before it (in the original
            // only the look message and "Enscribed upon the scroll is your map.").
            // Its entry in block 3 would be "The pages are blank." and thus wrong.
            if (item.ID == UWObjectMechanics.MapObjectId)
            {
                Scroll.ShowPagedText(Data().GameData.GetGeneralMessage(UWObjectMechanics.MapMessageIndex),
                    looking ? look : null);

                return true;
            }

            // THE MAP PIECE plays its cutscene instead of letters, a plan in the view window as a
            // window shows: the flag
            // decides, not an empty text (UWObjectMechanics.GetBookCutscene).
            //
            // The look message belongs ONLY to the right click. On left click the
            // original only shows the picture and writes nothing to the log.
            int cutscene = UWObjectMechanics.GetBookCutscene(item);

            if (cutscene >= 0)
            {
                if (_port.LookPictures == null || !_port.LookPictures.ShowScrollPicture(cutscene))
                    return false;

                if (looking && !string.IsNullOrEmpty(look))
                    Scroll.AddMessage(look);

                return true;
            }

            int bookString = UWObjectMechanics.GetBookStringIndex(item);
            string text = Data().GameData.GetBookText(bookString);

            // What a book teaches - a mantra, a spell, Curse's name (GitHub issue 19).
            _session.Knowledge.SawString(UWKnowledgeSources.BookBlock, bookString, null);

            // A TEXT NUMBER FROM 0x100 ON (the recipe, looked at) stands alone, without "You read
            // the ..." (BookLook, obj/LOOK.C).
            string prefix = UWObjectMechanics.ReadsWithHeader(item) ? ReadHeader(item) : null;

            // An empty text still gets its header, as UseBook prints it (none such is known).
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(text.Trim()))
            {
                if (looking && !string.IsNullOrEmpty(look))
                    Scroll.AddMessage(look);

                if (!string.IsNullOrEmpty(prefix))
                    Scroll.AddMessage(prefix);

                return true;
            }

            // The look message belongs only to the right click. The reading hint and the text
            // appear with both buttons.
            if (looking)
                Scroll.ShowPagedText(text, look, prefix);
            else
                Scroll.ShowPagedText(text, prefix);

            return true;
        }
    }
}
