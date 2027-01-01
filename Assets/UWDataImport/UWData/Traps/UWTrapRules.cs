#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Switch/lever -> trigger -> trap chain (original mechanism per uw-formats.txt,
    /// same sp_link mechanism as container contents, see UWObject.LinksToTarget).
    /// Use, look, pick-up, open and move triggers all run through here, with the same
    /// trigger->trap pattern the teleport scan uses.
    ///
    /// ENGINE-FREE: the chain walk, the one-shot cleanup and every trap that works on the tile
    /// data, the variables, the inventory or the player's numbers live here. What needs the
    /// engine - the flight of an arrow, a spell, the remote camera, the creature bodies and
    /// levers - goes through IUWTrapHost. The level, the player, the messages, the objects and the doors are the world's
    /// (IUWTrapHost.World, see the helpers below), the one who set the firing off a value
    /// (UWTrapFiring).
    ///
    /// Trap kinds without an implementation are recorded in the trap log (see RunTrap)
    /// (NOT BUILT); the chain goes on past them as the original's does (see RunTrapChain). The
    /// kinds that are handled are the game's tables (UWTrapTable; the session's TrapKinds and
    /// DoActions, built here by CreateTrapTable and CreateDoActionTable for the first game).
    /// </summary>
    public sealed class UWTrapRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.TrapRules).</summary>
        public UWTrapRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Who set a trigger off - the "who" of the original's UseTrigger.</summary>
        public enum Setter
        {
            Player,
            Creature,
            /// <summary>Anything else: a thing in flight, a door broken by a blow (ours does not
            /// keep the attacker), the Gronk conversation (the original passes no object; its
            /// read then lands in the DOS vector table).</summary>
            Thing
        }

        // ------------------------------------------------- The firing's world
        //
        // The level, the player, the messages, the objects and the doors come from the host's world.

        /// <summary>The level the trap goes off in; every entry has tested it.</summary>
        internal UWLevel Level(IUWTrapHost host)
        {
            return host.World.Level ?? throw new InvalidOperationException("A trap goes off in a built level.");
        }

        private DataImport? Data(IUWTrapHost host)
        {
            return host.World.Data;
        }

        /// <summary>The dungeon level of the firing, 0-based (IUWWorld.LevelIndex).</summary>
        public int LevelIndexOf(IUWTrapHost host)
        {
            return host.World.LevelIndex;
        }

        private int LevelCount(IUWTrapHost host)
        {
            return host.World.LevelCount;
        }

        /// <summary>A character is there (UWSceneObjects.Character): his numbers are.</summary>
        private bool HasPlayer(IUWTrapHost host)
        {
            return host.World.Player.Vitals != null;
        }

        /// <summary>The tile under the eye, as the trespass search takes it; -1/-1 without a view
        /// (UWSpot.Nowhere).</summary>
        private UWTilePos PlayerTile(IUWTrapHost host)
        {
            return host.World.Player.FloorSpot.Tile;
        }

        /// <summary>The player's inventory, or null without one.</summary>
        private UWInventoryModel? Inventory(IUWTrapHost host)
        {
            return host.World.Player.Inventory;
        }

        /// <summary>The player's damage-type immunities of the moment - worn enchantments and
        /// spells (UWCharacter.DamageTypeProof), the resist byte check_res reads.</summary>
        private int DamageTypeProof(IUWTrapHost host)
        {
            return HasPlayer(host) ? host.World.Player.DamageTypeProof : 0;
        }

        private int CastingSkill(IUWTrapHost host)
        {
            return host.World.Player.Vitals?.Skills.GetSkill(UWSkill.Casting) ?? 0;
        }

        /// <summary>The damage trap on the player: type 4 as on everything else (WORLDEV.C
        /// whack_thing); the same for the player, whose proof has no bit 4 (UWDamageRequest.Trap).</summary>
        private void DamagePlayer(IUWTrapHost host, int damage)
        {
            if (HasPlayer(host))
                host.World.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(damage)));
        }

        private void PoisonPlayer(IUWTrapHost host, int strength)
        {
            host.World.Player.Vitals?.ApplyPoison(strength);
        }

        /// <summary>The class 9 curse on the player: dice plus dice eight-sided, never below
        /// three hit points (UWDamageRequest.Curse). The exploding book uses three dice.</summary>
        private void CursePlayer(IUWTrapHost host, int dice)
        {
            host.World.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Curse(dice)));
        }

        /// <summary>Is a creature that was created during play (UWObject.IsSpawned) standing
        /// within tilesBack below and tilesForward above this tile on both axes? The crowding
        /// check of a creation trap - see FireCreateObjectTrap. Through the world's creature search,
        /// by the BODY's tile - the record's (UWWorld.RefOf), not the gliding picture's.</summary>
        private bool IsSpawnedCreatureNear(IUWTrapHost host, int tileX, int tileY, int tilesBack,
            int tilesForward)
        {
            return host.World.Creatures.Find(UWTileArea.Around(new UWTilePos(tileX, tileY), tilesBack,
                tilesForward, UWCreatureTile.Body), UWCreatureFilter.Spawned, new List<UWCreatureRef>()) > 0;
        }

        /// <summary>Flags bit 2 of a trigger (word 0 bit 0x800, ID_FLAG11): the player sets it off.</summary>
        public const int PlayerSetsOffFlag = 4;

        /// <summary>Flags bit 3 (word 0 bit 0x1000, ID_ENCHANT): creatures set it off; for a thing
        /// it is the one bit that, without bit 2, keeps it out.</summary>
        public const int OthersSetOffFlag = 8;

        /// <summary>
        /// Whether setter may set the trigger off - UseTrigger (TRIGGER.C) for every trigger
        /// kind: the player only with bit 2, a creature only with bit 3, anything else unless bit
        /// 3 is set without bit 2. (The original also refuses a creature on a trigger of major
        /// class MAJOR_RECT, which no trigger is.) The move trigger's scan (UWMobileWorld.TriggerMove)
        /// and the open trigger ask it too.
        /// </summary>
        public static bool MaySetOff(UWObject trigger, Setter setter)
        {
            bool playerFlag = (trigger.Flags & PlayerSetsOffFlag) != 0;
            bool othersFlag = (trigger.Flags & OthersSetOffFlag) != 0;

            switch (setter)
            {
                case Setter.Player:
                    return playerFlag;
                case Setter.Creature:
                    return othersFlag;
                default:
                    return !othersFlag || playerFlag;
            }
        }

        /// <summary>The player has USED the object used (switch, double door, ...). Looks up the
        /// chain object -> a_use trigger -> trap and fires it. A switch or a lever moves first, with or without a
        /// function.</summary>
        public bool TryFireSwitch(UWObject? used, IUWTrapHost? host)
        {
            // A SWITCH OR A LEVER MOVES FIRST, whatever hangs behind it (uw1 obj/USEITEMS.C:979-998 UseRect steps the lever
            // or flips the button, then UseObj's checkTrap fires the trigger, :172-175). Every shipped
            // switch links to a use trigger or to nothing (latent).
            bool isSwitch = used != null && host != null && used.GetCategory() == UWObject.ObjectCategoryEnum.Switches;

            int idBeforeMove = used != null ? used.ID : 0;

            if (used != null && host != null && isSwitch)
            {
                // The record flips, the host draws it.
                UWObjectMechanics.FlipButton(used);
                host.WallControlMoved(used);
            }

            // A switch's use counts whatever hangs behind it - so a switch without a function still moves, as the lever on
            // level 3, 48/55 (381) in the original. Doors and
            // other objects also come through here; they count only when their trigger fires.
            return TryFireTriggerChain(used, UWObjectMechanics.UseTriggerId, host, 0, isSwitch, idBeforeMove) || isSwitch;
        }

        /// <summary>The buttons and switches, class 0x17 (items 0x170-0x17F, major 5 minor 3).</summary>
        private const int ButtonClassBase = 0x170;

        private const int ClassMask = 0x1F0;

        /// <summary>A button's state is its class index: 8 and up is on (pressed).</summary>
        private const int SwitchOnBit = 0x8;

        /// <summary>
        /// WHAT CLICKS WHEN USED: UseRect (UnderworldExhumed USEITEMS.C) plays sound 0x13 for minor
        /// class 3 alone - the buttons and switches 0x170-0x17F - on every press, whether a trigger
        /// hangs on it or not; a lever (minor 2, 0x161/0x162) only steps its position, other minor 2
        /// objects are looked at, a door plays its own sound.
        /// </summary>
        public static bool ClicksWhenUsed(int objectId)
        {
            return (objectId & ClassMask) == ButtonClassBase;
        }

        /// <summary>The Search skill value the Reveal spell temporarily raises it to
        /// (value from the reference). Against the highest occurring difficulty of 96 even
        /// that is not enough - the other eight hidden finds pass reliably with it.
        /// </summary>
        public const int RevealSearchSkill = 0x2D;

        /// <summary>The player has LOOKED AT obj. Looks up the chain
        /// object -> a_look trigger -> trap. This is how the orb on level 1 (58/13) hangs on its
        /// text trap - the text appears directly after "You see an orb.".</summary>
        /// <param name="searchSkill">The player's Search skill. Only hidden
        /// triggers ask for it, see TryFireTriggerChain.</param>
        public bool TryFireLookTrigger(UWObject obj, IUWTrapHost? host, int searchSkill)
        {
            return TryFireTriggerChain(obj, UWObjectMechanics.LookTriggerId, host, searchSkill);
        }

        /// <summary>Object -> trigger -> trap. Which INTERACTION fires the chain is decided
        /// solely by the trigger type (expectedTriggerId): a_use trigger on use, a_look
        /// trigger on look. That is why no special cases per object kind are needed - an object
        /// with the wrong trigger type simply returns false here, and the caller carries on
        /// normally.
        ///
        /// Both jumps are UWObjectMechanics.GetLinkedObject.</summary>
        private bool TryFireTriggerChain(UWObject? obj, int expectedTriggerId, IUWTrapHost? host, int searchSkill = 0,
            bool movedFirst = false, int idBeforeMove = 0)
        {
            if (obj == null || host == null || host.World.Level == null)
                return false;

            List<UWObject?> master = Level(host).Masterlist;

            UWObject? trigger = UWObjectMechanics.GetLinkedObject(obj, master);

            // A SWITCH THAT IS ON PASSES THE ACTION ON (UseTrigger, UnderworldExhumed TRIGGER.C): a
            // button of class 0x17 whose state is above 7 hands it to the next trigger of its chain,
            // and that one again while there is a next - so a switch holding two triggers fires the
            // first when it is turned off and the second when it is turned on. A use flips the
            // button BEFORE the trigger is asked (UseRect, then checkTrap); ours flips it below,
            // so the state after this press is taken. No shipped switch holds two triggers (latent).
            bool onNow = (obj.ID & SwitchOnBit) != 0;
            // Moved first (TryFireSwitch): the state before that move, whether the picture's flip has reached the data
            // yet or not, and the use's flip counted as before.
            if (movedFirst)
                onNow = (idBeforeMove & SwitchOnBit) != 0;

            bool onWhenAsked = expectedTriggerId == UWObjectMechanics.UseTriggerId ? !onNow : onNow;

            if (trigger != null && ClicksWhenUsed(obj.ID) && onWhenAsked)
            {
                trigger = obj.Contents[System.Math.Min(obj.Contents.Count - 1, MaxTrapChainDepth)];
            }

            if (trigger == null || trigger.ID != expectedTriggerId)
                return false;

            return FireFoundTrigger(obj, trigger, expectedTriggerId, host, searchSkill, movedFirst);
        }

        /// <summary>
        /// sp_true_sight (uw1 combat/SPELLS.C:285-301): the FIRST LOOK TRIGGER ANYWHERE in the thing's chain goes off, the
        /// Search skill raised for the call - Obj_InList walks the whole list, so a lock or a spell before the trigger does
        /// not hide it. A thing with a quantity, without a link or itself a trap has none. The second game walks the chain
        /// the same way (UWPlayerCaster.FireLookTrigger).
        /// </summary>
        public bool TryFireLookTriggerInChain(UWObject obj, IUWTrapHost? host, int searchSkill)
        {
            if (host == null || host.World.Level == null)
                return false;

            if (obj.HasQuantity || UWObjectIds.Major(obj.ID) == UWObjectMechanics.TrapMajorClass)
                return false;

            foreach (UWObject held in obj.Contents)
            {
                if (held != null && held.ID == UWObjectMechanics.LookTriggerId)
                    return FireFoundTrigger(obj, held, UWObjectMechanics.LookTriggerId, host, searchSkill);
            }

            return false;
        }

        /// <summary>
        /// UseObj's checkTrap with mode 4 for a CARRIED thing that was used (uw1 obj/USEITEMS.C:172-174, :1080-1097): the
        /// first trap or trigger anywhere in its chain (Obj_InList), and a use trigger goes off as by the player. A plain trap
        /// with flags 0, which checkTrap sets off and deletes for mode 4, is not built:
        /// none sits in a carried thing of the shipped game (latent).
        /// </summary>
        public bool TryFireCarriedUseTrigger(UWObject obj, IUWTrapHost? host)
        {
            if (host == null || host.World.Level == null || obj.HasQuantity)
                return false;

            foreach (UWObject held in obj.Contents)
            {
                if (held == null || UWObjectIds.Major(held.ID) != UWObjectMechanics.TrapMajorClass)
                    continue;

                return held.ID == UWObjectMechanics.UseTriggerId
                    && FireFoundTrigger(obj, held, UWObjectMechanics.UseTriggerId, host, 0);
            }

            return false;
        }

        /// <summary>The trigger of obj's chain has been found: the search check, the lever and the switch, who may set
        /// it off, then its traps.</summary>
        private bool FireFoundTrigger(UWObject obj, UWObject trigger, int expectedTriggerId, IUWTrapHost host,
            int searchSkill, bool movedFirst = false)
        {
            // HIDDEN FINDS: a look trigger can carry a search difficulty, and it is stored
            // in its ZPos. If it is zero there is no check - the trigger fires on a mere
            // look, which is how the orb on 58/13 hangs on its text trap. Only a
            // ZPos greater than zero turns it into a find you do not notice without the
            // Search skill.
            //
            // The whole game has 23 look triggers, nine of them with a check - none of them
            // on level 1. These nine are exactly what the Reveal
            // spell exists for: it temporarily raises the skill and fires them.
            //
            // Only on LOOK. Use and move triggers do not ask for the
            // skill, just like in the original.
            //
            // Every look rolls ANEW. Whoever finds nothing can try again - the original
            // keeps no list of checks that already failed.
            if (expectedTriggerId == UWObjectMechanics.LookTriggerId && trigger.ZPos > 0
                && !UWSkillCheck.IsSuccess(_session.SkillCheck.Check(searchSkill, trigger.ZPos)))
                return false;

            // A LEVER ADVANCES WHEN USED, no matter what hangs behind it - the puzzle levers on
            // level 5, for example, have a variable trap behind them. This is the point where it is certain that the
            // use really counts: the trigger matches, and any search check has
            // been passed.
            //
            // BEFORE the traps, not after: the platform lever reads its position right
            // back to set the target tile.
            if (!movedFirst && obj.ID == UWObjectMechanics.LeverId)
            {
                UWObjectMechanics.StepLever(obj);
                host.WallControlMoved(obj);
            }

            // A SWITCH FLIPS ON EVERY USE, whatever trap hangs behind it - the three buttons on level 3, 5/7
            // have variable traps behind them. Once here
            // also means once per use: a chain with two door traps would flip it twice otherwise.
            if (expectedTriggerId == UWObjectMechanics.UseTriggerId && !movedFirst && UWObjectMechanics.IsButton(obj.ID))
            {
                UWObjectMechanics.FlipButton(obj);
                host.WallControlMoved(obj);
            }

            // THE PLAYER IS THE ONE who uses, looks and picks up, and UseTrigger asks him as for
            // every trigger kind (MaySetOff; the lever and the switch have moved already, UseRect
            // does that before checkTrap). Every use, look and pick-up trigger of UW1 carries the
            // player bit, so nothing changes in the shipped game.
            if (!MaySetOff(trigger, Setter.Player))
                return false;

            return FireTraps(trigger, obj, host);
        }

        /// <summary>
        /// an_open trigger: fires when a door is opened.
        ///
        /// IT IS NOT IN THE TILE LIST but in the chain of the door itself: the door
        /// points via sp_link to its a_lock, and that one's link leads on to the trigger. That is why
        /// the whole chain of the door is scanned here and not just its first link - a
        /// search in the tile lists does not find these triggers at all (counted over all
        /// nine levels: six of them, on 1, 3, 7 and 8, all behind an a_lock).
        ///
        /// This is called only on OPENING, not on closing.
        ///
        /// WHO OPENED decides (MaySetOff): OpenDoor hands its "who" to checkTrap and on to
        /// UseTrigger. All six open triggers of UW1 carry flags 4 or 6 - bit 2 set, bit 3 not - so
        /// the player, a door trap set off by the player and a broken door fire them, a creature
        /// opening the door never does. Otherwise a goblin walking through the storeroom doors of
        /// level 1 (4/49, 55/59) would set off the trespass trap meant for the player.
        /// </summary>
        public bool TryFireOpenTrigger(UWObject doorData, IUWTrapHost? host, Setter opener)
        {
            if (host == null || host.World.Level == null)
                return false;

            bool fired = false;

            // EVERY OPEN TRIGGER OF THE CHAIN (a deviation, Docs/DEVIATIONS.md): UW1's
            // checkTrap takes only the first trap object, which changes nothing for its six doors with
            // one open trigger each; UW2's walks the chain, fetching the next link before it fires
            // (OBJUSE.C), and its doors hold several triggers - and a mod may give a door more.
            //
            // OVER A COPY: a one-shot trigger leaves the door's chain once it has run
            // (UWTrapChainRemoval), and the jailor's portcullis on level 7 (21/56, flags 4) would throw in
            // the middle of the loop - the conversation that opened it would hang for good. A link gone meanwhile is passed over, as checkTrap walks on from the next.
            foreach (UWObject link in doorData.Contents.ToArray())
            {
                if (link == null || link.ID != UWObjectMechanics.OpenTriggerId
                    || !doorData.Contents.Contains(link) || !MaySetOff(link, opener))
                    continue;

                if (FireTriggerTrap(link, null, host, 0))
                    fired = true;
            }

            return fired;
        }

        /// <summary>
        /// The player has PICKED UP obj. Looks up the chain
        /// object -> a_pick up trigger -> trap.
        ///
        /// This is how the ambush on level 3 works: the bag on 49/52 has a
        /// pick-up trigger with target tile 44/55, behind it a create-object trap with a
        /// headless as template. Whoever pockets the bag summons the monster.
        /// </summary>
        public bool TryFirePickUpTrigger(UWObject obj, IUWTrapHost? host)
        {
            if (host == null || host.World.Level == null)
                return false;

            List<UWObject?> master = Level(host).Masterlist;
            UWObject? trigger = UWObjectMechanics.GetLinkedObject(obj, master);

            bool fired = TryFireTriggerChain(obj, UWObjectMechanics.PickUpTriggerId, host);

            // A ONE-SHOT TRIGGER ON THE ITEM GOES WITH ITS TRAP. RemoveOneShotTrap removes the trap
            // and every trigger pointing at it - but only from the tile lists, and this trigger hangs
            // in the chain of the bag itself, the same chain as its contents. Left there, it would show as an item
            // when the bag is opened and stay after the ambush has fired (bag of level 3, 49/52).
            // Taken out of the chain it neither shows nor fires again,
            // and saving writes the bag without it. A repeatable trigger (flags bit 1) stays.
            // Whether the trap ran successfully does not
            // matter - the original removes a one-shot chain after running it.
            if (trigger != null && trigger.ID == UWObjectMechanics.PickUpTriggerId
                && (trigger.Flags & RepeatableTrapFlag) == 0 && MaySetOff(trigger, Setter.Player))
                obj.Contents.Remove(trigger);

            return fired;
        }

        /// <summary>Fires a move trigger (a_move trigger) - unlike use/look triggers it does
        /// not hang on a clicked object but lies in the tile itself
        /// and fires when a mover touches it in its step (IUWMotionWorld.TriggerMove). For the rune of warding the host carries
        /// the creature that stepped on it (IUWTrapHost.Firing, UWTrapFiring.ByCreature).</summary>
        public bool TryFireMoveTrigger(UWObject trigger, IUWTrapHost? host)
        {
            if (trigger == null || trigger.ID != UWObjectMechanics.MoveTriggerId)
                return false;

            return FireTraps(trigger, null, host);
        }

        /// <summary>Fires the trap of a trigger.
        ///
        /// Afterwards it continues via the SPECIAL LINK, but only if another trap
        /// or trigger is there (major class 6, i.e. objects 384 to 447) - see
        /// RunTrapChain. NOT via the link field: that merely continues the list the
        /// object happens to be in. Behind the move triggers on 15/33 and 42/51 it
        /// looks through that field as if two a_door traps hang on each; with both the
        /// chain would be "close, then toggle" and the portcullis would always open on entering.
        /// In the original exactly that does NOT happen.
        ///
        /// A door trap does not chain on by itself: its sp_link carries the
        /// lock template, and a lock is not major class 6.
        ///
        /// switchObject is the clicked object, if there is one - only for it is the
        /// switch visual toggled. Move triggers have none.</summary>
        public bool FireTraps(UWObject? trigger, UWObject? switchObject, IUWTrapHost? host)
        {
            if (trigger == null || host == null || host.World.Level == null)
                return false;

            return FireTriggerTrap(trigger, switchObject, host, 0);
        }

        /// <summary>
        /// The trap of a trigger, including the chain behind it - and the cleanup afterwards.
        ///
        /// ONE-SHOT OR REPEATABLE is decided by bit 1 of the TRIGGER flags. If it is zero,
        /// the original removes the trap from the target tile after firing: it never fires again.
        /// If it is set, it stays.
        ///
        /// Example: the bag on level 3 (49/52): the headless
        /// only comes on the first pick-up. Its pick-up trigger carries flags 4, so bit 1
        /// is zero.
        ///
        /// The portcullis and door triggers are unaffected - they carry flags 6 or 14
        /// throughout, bit 1 is set. Counted over all nine levels: 257 of 294
        /// trigger-trap pairs actually have the trap in the target tile, and only there
        /// does the removal take effect at all.
        /// </summary>
        private bool FireTriggerTrap(UWObject trigger, UWObject? switchObject, IUWTrapHost host, int depth)
        {
            UWObject? trap = UWObjectMechanics.GetLinkedObject(trigger, Level(host).Masterlist);

            if (trap == null)
                return false;

            int levelBefore = LevelIndexOf(host);
            bool ran;

            // The log names the chain's first trigger and who set it off (UWTrapLog.BeginChain); a nested call keeps it.
            _session.TrapLog.BeginChain(trigger, host);

            try
            {
                ran = RunTrapChain(trap, trigger, switchObject, host, depth);
            }
            finally
            {
                _session.TrapLog.EndChain();
            }

            // After a LEVEL CHANGE, CurrentLevel points to another level. Neither the cleanup
            // nor the chain has any business there - the tiles and the
            // object list are different. WHATEVER THE TRAP DID: Trigger_ovr153_3B cleans up after
            // RunTrap_ovr153_24A without looking at its result (UWTrapChainRemoval).
            if (LevelIndexOf(host) == levelBefore)
                RemoveOneShotTrap(trigger, trap, Level(host));

            return ran;
        }

        /// <summary>The damage trap for the second game's table (UWTrapRulesUw2): whack_thing is the same code in
        /// both games (WORLDEV.C).</summary>
        public bool FireDamageTrap(UWObject trap, IUWTrapHost host)
        {
            return RunDamageTrap(trap, host);
        }

        /// <summary>
        /// a_damage trap: damage or poison on whoever fired it.
        ///
        /// "quality" is the value, "owner" the switch: zero means damage, anything else
        /// poison. Of the game's 26 damage traps, two poison.
        ///
        /// NO DICE, NO ARMOUR - the original subtracts the number as is. The strongest
        /// is 40, on level 7; the row of identical twenties on level 2 belongs to
        /// the room where the floor hurts.
        ///
        /// For poison a stronger value replaces the running one instead of adding up (see
        /// UWPlayerVitals.ApplyPoison).
        ///
        /// WHOEVER SET IT OFF is struck (whack_thing, UnderworldExhumed WORLDEV.C): the player, a
        /// creature or a thing - see below. Creatures and things set off move triggers.
        /// </summary>
        private bool RunDamageTrap(UWObject trap, IUWTrapHost host)
        {
            // QUALITY 0 DOES NOTHING, BUT THE CHAIN GOES ON (DamageTrap_ovr107_CB2 skips a damage of
            // 0, then TriggerNext). Level 5, 55/2 hangs a move trigger behind such a trap, whose door
            // trap closes the open portcullis at 57/2 while 54/2 calls up a dire ghost - an ambush.
            // The chain must not stop here, or the grate would stay open.
            if (trap.Quality <= 0)
            {
                _session.TrapLog.Detail = "-> 0 damage, nothing";

                return true;
            }

            // WHOEVER SET IT OFF (DamageTrap_ovr107_CB2): a creature takes the
            // quality as damage - poison only ever goes to the player, for anyone else the
            // negative value is turned back into damage. A thing would take it on its own
            // quality (DamageObject); that is not done here.
            if (host.Firing.ByCreature)
            {
                _session.TrapEffects.DamageSetter(host, trap.Quality);
                _session.TrapLog.Detail = string.Format("-> creature, {0} damage", trap.Quality);

                return true;
            }

            // A THING: nobody is struck, and the chain goes on (TriggerNext). A thrown item on the
            // poison needles of level 3 brings their text, again and again while it slides, and
            // nobody is poisoned. AND THE THING IS NOT WORN EITHER: a wand of
            // Name Enchantment thrown over the needles ten times in the original kept its quality 40.
            // Read literally, DamageTrap_ovr107_CB2 (whack_thing) hands the thing to damage_item, which would
            // wear it - why that does not show is not found; the
            // observation rules, so nothing is done to it.
            // The damage is taken off inside the motion step, and
            // ApplyProjectileMotion writes the hp from before the step back at its end - so only a
            // hit that destroys the thing counts: it becomes debris (StrikeTriggeringThing).
            if (host.Firing.ByThing)
            {
                host.StrikeTriggeringThing(trap.Quality);
                _session.TrapLog.Detail = string.Format("-> a thing, struck by {0} (destroyed only if worn out)", trap.Quality);

                return true;
            }

            if (!HasPlayer(host))
                return false;

            if (UWObjectMechanics.IsPoisonDamageTrap(trap))
            {
                if (PlayerResistsPoison(DamageTypeProof(host)))
                {
                    _session.TrapLog.Detail = string.Format("-> poison {0}, resisted", trap.Quality);

                    return true;
                }

                PoisonPlayer(host, trap.Quality);

                _session.TrapLog.Detail = string.Format("-> poison {0}", trap.Quality);
            }
            else
            {
                DamagePlayer(host, trap.Quality);

                _session.TrapLog.Detail = string.Format("-> {0} damage", trap.Quality);
            }

            return true;
        }

        /// <summary>
        /// THE POISON OF A TRAP AND A POISONED POTION IS RESISTED: whack_thing (UnderworldExhumed
        /// WORLDEV.C) poisons the player only when the new strength is above his poison AND
        /// check_res(ThePlayer, 1, 0x10) lets the test damage through - the player's resist byte
        /// gets 0x10 from a worn Poison Resistance (PLAYDATA.C). The potion runs the same trap
        /// (checkTrap after eating, USEITEMS.C). The strength test is UWPlayerVitals.ApplyPoison's.
        /// </summary>
        public bool PlayerResistsPoison(int damageTypeProof)
        {
            return _session.DamageTypes.Scale(damageTypeProof, 1, UWDamageTypes.Poison) == 0;
        }

        /// <summary>String block 1, our numbering: "Your Rune of Warding has been set off ".
        /// The reference says 245; checked against a dump of the block.</summary>
        private const int WardMessage = 246;

        /// <summary>First direction text in string block 1, our numbering ("to the North").
        /// The same eight that Detect Monsters uses.</summary>
        public const int FirstDirectionMessage = UWStringIds.FirstDirectionMessage;

        /// <summary>Base damage of the rune of warding, before the casting skill is added.</summary>
        private const int WardBaseDamage = 3;

        /// <summary>
        /// a_ward trap: the rune of warding goes off.
        ///
        /// IT ONLY HITS CREATURES, never the one who placed it - the trigger already
        /// takes care of that (flags 8, see CastTrapSpell and MaySetOff); with nobody as the one
        /// who set it off (a sleeper's ambush, UWSleepRules) it does nothing. Either way it ends
        /// the chain (TRIGGER.C, TRAP_WARD). The message names the direction
        /// in which it happened, seen from the player; so you do not have to be standing nearby.
        ///
        /// THE DAMAGE DEPENDS ON THE CASTING SKILL: three plus a roll from zero to
        /// skill minus one. Nothing is subtracted - in the reference a trap does
        /// not go through the hit calculation of a sword blow, its value goes straight onto the
        /// hit points.
        ///
        /// THE CLASS CHECK is included but always passes: the reference compares
        /// quality with the creature's class unless it holds 0x3F. The rune of warding sets
        /// exactly that 0x3F, and there are no other a_ward traps in uw1.
        /// </summary>
        private bool FireWardTrap(UWObject trap, IUWTrapHost host)
        {
            if (!host.Firing.ByCreature)
                return false;

            if (trap.Quality != UWObjectMechanics.WardTrapAnyClass)
                return false;

            int damage = WardBaseDamage;

            if (HasPlayer(host))
            {
                int casting = CastingSkill(host);

                if (casting > 0)
                    damage += _session.Random.Next(casting);
            }

            _session.TrapEffects.StrikeWithWard(host, damage, WardMessage);

            _session.TrapLog.Detail = string.Format("-> rune of warding, {0} damage", damage);

            return true;
        }

        /// <summary>The fine position cast_trap_spell gives both records: the middle of the tile.</summary>
        private const int LaidTrapFinePosition = 3;

        /// <summary>The trap of a spell-laid trigger carries flags 1: one trigger points at it, the
        /// count the one-shot cleanup works down (UWTrapChainRemoval).</summary>
        private const int LaidTrapTriggerCount = 1;

        /// <summary>
        /// A TRAP LAID BY A SPELL - cast_trap_spell (UnderworldExhumed TRIGGER.C), which the Rune of
        /// Warding calls with trap kind 9 (creat_spell, SPELLS.C). Two static records, the trigger
        /// allocated first, the trap second (the trigger freed again when there is no slot for the
        /// trap), both put at the HEAD of the tile's list, so the trap comes first:
        ///
        ///   trigger  a_move trigger 0x1A0, invisible, door bit, quantity bit; flags 8 - creatures
        ///            set it off (bit 3), the player never (bit 2 clear), one-shot (bit 1 clear);
        ///            its special link the trap, its target tile its own; z the tile's floor
        ///            (height &lt;&lt; 3), fine position 3/3, heading 0.
        ///   trap     0x180 + kind, invisible, door bit, quantity bit, link 0; quality 0x3F (any
        ///            creature), flags 1 (one trigger points at it); the same place.
        ///
        /// The first creature over it sets it off, and the one-shot cleanup takes trigger and trap
        /// out of the tile (UseTrigger -> delete_trap): the rune goes off once. ANY TILE - the
        /// original makes no tile test; which tile a rune cast at a wall gets is UWSummonSpellRules' (RuneTile).
        ///
        /// False when no slot was free (the caller says "There is no room to create that.").
        /// </summary>
        public bool CastTrapSpell(UWWorldEdit edit, UWObjectFactory? factory, int tileX, int tileY, int trapId)
        {
            UWLevel? level = edit != null ? edit.Level : null;
            UWTile? tile = level != null ? level.GetTile(tileX, tileY) : null;

            if (edit == null || tile == null || factory == null)
                return false;

            int zPos = (tile.FloorHeight >> 4) << 3;

            UWObject trigger = factory.Create(UWObjectMechanics.MoveTriggerId, 0, 0);
            UWObject trap = factory.Create(trapId, 0, 0);

            int triggerIndex = edit.TakeStaticNumber(trigger);

            if (triggerIndex <= 0)
                return false;

            int trapIndex = edit.TakeStaticNumber(trap);

            if (trapIndex <= 0)
            {
                edit.ReturnStaticNumber(triggerIndex);

                return false;
            }

            SetLaidRecord(trigger, zPos);
            trigger.Flags = OthersSetOffFlag;
            trigger.Quantity = (ushort)trapIndex;
            trigger.Quality = (ushort)tileX;
            trigger.Owner = (ushort)tileY;

            SetLaidRecord(trap, zPos);
            trap.Flags = LaidTrapTriggerCount;
            trap.Quantity = 0;
            trap.Quality = UWObjectMechanics.WardTrapAnyClass;

            edit.AddAtHead(trigger, tileX, tileY);
            edit.AddAtHead(trap, tileX, tileY);

            return true;
        }

        /// <summary>
        /// A RUNE OF WARDING FROM AN OLDER SAVE OF OURS: an older version laid its move trigger
        /// with flags 0 and its trap with flags 0, so with the setter rule (MaySetOff) no creature
        /// sets it off and the one-shot cleanup finds no count. The game's own levels hold no ward
        /// trap at all - every one comes from the spell - so a move trigger on a ward trap without
        /// either setter bit is such a rune: it gets cast_trap_spell's flags 8, its trap the count 1.
        /// Called when a level is read.
        /// Returns how many it repaired.
        /// </summary>
        public static int RepairOldWardRunes(UWLevel level)
        {
            int repaired = 0;

            foreach (UWTile tile in level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject trigger in tile.ObjectsInTile)
                {
                    if (trigger == null || trigger.ID != UWObjectMechanics.MoveTriggerId
                        || (trigger.Flags & (PlayerSetsOffFlag | OthersSetOffFlag)) != 0)
                        continue;

                    UWObject? trap = UWObjectMechanics.GetLinkedObject(trigger, level.Masterlist);

                    if (trap == null || trap.ID != UWObjectMechanics.WardTrapId)
                        continue;

                    trigger.Flags = (ushort)(trigger.Flags | OthersSetOffFlag);

                    if ((trap.Flags & 0xF) == 0)
                        trap.Flags = LaidTrapTriggerCount;

                    repaired++;
                }
            }

            return repaired;
        }

        /// <summary>What cast_trap_spell sets alike on trigger and trap.</summary>
        private static void SetLaidRecord(UWObject obj, int zPos)
        {
            obj.IsHidden = true;
            obj.DoorDirection = true;
            obj.HasQuantity = true;
            obj.ZPos = zPos;
            obj.XPos = LaidTrapFinePosition;
            obj.YPos = LaidTrapFinePosition;
            obj.Heading = 0;
            obj.Link = 0;
        }

        /// <summary>
        /// a_teleport trap: takes the player to another tile, usually on another
        /// level. This is how the stairs connect.
        ///
        /// Unlike the other traps, the fields are ON THE TRAP, not on the trigger:
        /// Quality and Owner are the target tile, and ZPos carries the TARGET LEVEL instead of a
        /// height. Zero means "same level", otherwise it is the level number counted from one.
        /// </summary>
        private bool FireTeleportTrap(UWObject trap, IUWTrapHost host)
        {
            int targetLevel = trap.ZPos == 0 ? LevelIndexOf(host) : trap.ZPos - 1;

            if (targetLevel < 0 || targetLevel >= LevelCount(host))
                return false;

            // NOBODY BUT THE PLAYER IS MOVED (Teleport_ovr107_949 and its spot search ovr107_0): for
            // anyone else on the same level ovr107_0 only looks for a tile in the
            // 9 by 9 around the target where it would fit (CheckIfItemFitsInTile) and hands the
            // tile back - nothing moves it; another level does not even search. Then the chain goes
            // on (TriggerNext). Thrown things are not teleported in the original, and a creature is not either.
            if (host.Firing.ByCreature || host.Firing.ByThing)
            {
                _session.TrapLog.Detail = "-> not the player: nobody moved";

                return true;
            }

            _session.TrapLog.Detail = string.Format("-> level {0}, tile {1}/{2}",
                targetLevel + 1, trap.Quality, trap.Owner);

            // do_teleport with the trap's own level word (0 the level the player is on); the move fades (NewPlyFade 3).
            host.World.Travel(UWTravelTarget.Faded(trap.ZPos, trap.Quality, trap.Owner));

            return true;
        }

        /// <summary>
        /// a_set variable trap: changes a game variable (see UWGameSession.Variables).
        ///
        /// ZPos is the number of the variable, Heading the operation, and the right operand
        /// is in Quality/Owner/YPos (see UWObjectMechanics.GetVariableOperand). Every
        /// result is truncated to six bits - at least one puzzle relies on that,
        /// see UWGameSession.Variables.
        ///
        /// NUMBER ZERO MEANS A QUEST FLAG, not variable zero. In all of uw1 there is
        /// exactly one case: level 3, tile 27/21, "set 7". At this point the reference computes
        /// the flag number as 1 &lt;&lt; operand, which would give 128 here - a
        /// number its own SetQuest does not even accept for uw1 (there it goes up to
        /// 37). That cannot be what is meant; the operand itself is used, i.e.
        /// flag 7. If that is wrong, it shows up at exactly this one tile.
        /// </summary>
        private bool FireSetVariableTrap(UWObject trap)
        {
            int operand = UWObjectMechanics.GetVariableOperand(trap);
            int operation = trap.Heading;

            if (trap.ZPos == 0)
                return SetQuestFlagFromTrap(operation, operand);

            int old = _session.Variables.Get(trap.ZPos);
            int newValue;

            // The operation and its sign come from one table (UWVariableTrapOperations).
            if (!UWVariableTrapOperations.TryApply(operation, old, operand, out newValue))
            {
                _session.TrapLog.Detail = string.Format("-> unknown operation {0}", operation);

                return false;
            }

            _session.Variables.Set(trap.ZPos, newValue);

            _session.TrapLog.Detail = string.Format("-> Var {0}: {1} {2} {3} = {4}",
                trap.ZPos, old, UWVariableTrapOperations.NameOf(operation), operand,
                _session.Variables.Get(trap.ZPos));

            return true;
        }

        /// <summary>The special case "variable number zero" - see FireSetVariableTrap.</summary>
        private bool SetQuestFlagFromTrap(int operation, int flag)
        {
            int value;

            switch (operation)
            {
                case 1: value = 0; break;
                case 5: value = _session.Quests.Get(flag) != 0 ? 0 : 1; break;
                default: value = 1; break;
            }

            _session.Quests.Set(flag, value);

            _session.TrapLog.Detail = string.Format("-> quest flag {0} = {1}", flag, value);

            return true;
        }

        /// <summary>
        /// a_check variable trap: the comparison itself. The branching is in
        /// RunTrapChain; here only what was compared is recorded.
        /// </summary>
        private bool FireCheckVariableTrap(UWObject trap)
        {
            bool isTrue = CheckVariableIsTrue(trap);

            _session.TrapLog.Detail = string.Format("-> Var {0}..{1} = {2}, expected {3} -> {4}",
                trap.ZPos, trap.ZPos + trap.Heading, GetCheckedValue(trap),
                UWObjectMechanics.GetVariableOperand(trap), isTrue ? "true" : "false");

            return true;
        }

        /// <summary>
        /// Does the comparison of a check trap hold?
        ///
        /// A RANGE of variables is checked: from ZPos, as many more as Heading
        /// specifies. How they become one number is decided by XPos:
        ///
        ///   XPos zero - PACKED: three bits per variable, the first one at the top.
        ///   otherwise - SUM: the values are simply added.
        ///
        /// The comparison is against Quality/Owner/YPos (see GetVariableOperand).
        ///
        /// The packed method makes sense against the data: on level 5 three traps count
        /// variables 31, 32 and 33 up, and the check trap on tile 3/28 compares them
        /// packed against 470 - that is the three digits 7, 2 and 6.
        ///
        /// This function changes NOTHING. It is called twice, once for the log
        /// and once for the branching; that is cheaper than a stored intermediate result.
        /// </summary>
        private bool CheckVariableIsTrue(UWObject trap)
        {
            return GetCheckedValue(trap) == UWObjectMechanics.GetVariableOperand(trap);
        }

        private int GetCheckedValue(UWObject trap)
        {
            int value = 0;

            for (int at = trap.ZPos; at <= trap.ZPos + trap.Heading; at++)
            {
                int variable = _session.Variables.Get(at);

                if (trap.XPos == 0)
                    value = (value << 3) | (variable & 0x7);
                else
                    value += variable;
            }

            return value;
        }

        /// <summary>Bit 1 of the trigger flags: set means the trap stays and fires
        /// again.</summary>
        public const int RepeatableTrapFlag = 0x2;

        /// <summary>
        /// Removes a one-shot trap after its trigger has run - TOGETHER WITH ITS WHOLE CHAIN and the
        /// triggers that point at it, as UW.EXE does (UWTrapChainRemoval); the reference's RemoveTrapChain
        /// frees only part of a long chain - the lever on level 3, 52/13, is such a case.
        ///
        /// Example from the original: on level 8, tile 47/32 holds a move
        /// trigger (836, flags 4) and its arrow trap (837, flags 1); after firing, the tile is
        /// empty and the bolt dropped afterwards takes slot 837.
        /// </summary>
        public static void RemoveOneShotTrap(UWObject trigger, UWObject trap, UWLevel level)
        {
            if (trigger == null || (trigger.Flags & RepeatableTrapFlag) != 0)
                return;

            new UWTrapChainRemoval(level, UWGameProfiles.Uw1).AfterOneShotTrigger(trigger, trap);
        }

        /// <summary>Major class 6 is traps (384 to 415) and triggers (416 to 447). Only
        /// such objects continue a chain.</summary>
        private const int TrapMajorClass = UWObjectMechanics.TrapMajorClass;

        /// <summary>From here on they are triggers, below it traps (UWObjectIds).</summary>
        public const int FirstTriggerId = UWObjectIds.FirstTrigger;

        /// <summary>The last trigger; above it major class 6 ends.</summary>
        public const int LastTriggerId = UWObjectIds.LastTrigger;

        /// <summary>Emergency brake against a chain that goes round in a circle.</summary>
        private const int MaxTrapChainDepth = 8;

        /// <summary>
        /// Fires a trap and then continues along the chain.
        ///
        /// SUCCESS means continuing: after a trap we know, the original looks into
        /// its sp_link. If a TRAP is there, it is fired right along with it and inherits
        /// the target tile of the running trigger. If a TRIGGER is there, it is fired
        /// but brings its own target tile - and WITHOUT a search check, since it was not
        /// looked at but follows from the trap.
        ///
        /// Example: the secret passage on level 3 needs exactly
        /// this. The look trigger on the fake wall (48/55) leads to a terrain trap
        /// that opens the tile behind it; its sp_link leads to a second
        /// look trigger and that one to a delete trap that removes the fake wall. Without the
        /// chain the fake wall would stay - in the original it disappears, recognizable by the fact that
        /// its texture does not blend quite seamlessly into the tile wall.
        ///
        /// Both chain forms are common: in the whole game 39 traps point via sp_link to
        /// another trap and 45 to a trigger.
        ///
        /// A trap we do not know, or one that reports failure, does not break the chain: the
        /// original follows the link whatever the kind did (see below).
        /// </summary>
        private bool RunTrapChain(UWObject trap, UWObject trigger, UWObject? switchObject,
            IUWTrapHost host, int depth)
        {
            if (depth > MaxTrapChainDepth)
                return false;

            int levelBefore = LevelIndexOf(host);

            // WHATEVER THE TRAP DID, THE CHAIN GOES ON (UseTrap, UnderworldExhumed TRIGGER.C): after
            // the kind's case the link is followed unless the kind itself ends the chain. This holds for
            // a kind ours does not build and for one that reported failure (no shipped chain reaches the
            // difference). The result is still this trap's, for the caller.
            bool handled = RunTrap(trap, trigger, switchObject, host);

            // A level change ends the chain: the object list behind it belongs to another
            // level, every further jump would lead nowhere.
            if (LevelIndexOf(host) != levelBefore)
                return handled;

            // A DELETE OBJECT TRAP ENDS THE CHAIN (DeleteObjectTrap_ovr153_ADC clears the "continue"
            // flag that TriggerNext_ovr153_D03 tests): its sp_link is the object it removes, not a
            // next step. Level 7, 20/42: the delete trap removes the move trigger that started the chain, and
            // following the link would fire that trigger again ("keening noise" twice instead of once). The create object, door, ward and tell
            // traps clear the flag too (continue_chain = 0); their links are a template, a lock or
            // nothing.
            if (EndsChain(trap.ID))
                return handled;

            UWObject? next = UWObjectMechanics.GetLinkedObject(trap, Level(host).Masterlist);

            // A CHECK TRAP BRANCHES the chain instead of continuing it straight: if the
            // condition holds it continues at the sp_link target, otherwise at ITS neighbour
            // in the tile list. That is how both branches hang on the same thread in the original - see
            // CheckVariableIsTrue.
            // THE ELSE BRANCH ONLY RUNS A TRIGGER (uw1 event/TRIGGER.C:270-277 hands the neighbour to UseTrigger, which returns
            // at once for anything that is not a trigger, :115). No shipped check trap has a trap as its else neighbour (latent).
            if (trap.ID == UWObjectMechanics.CheckVariableTrapId && !CheckVariableIsTrue(trap))
            {
                next = next == null
                    ? null
                    : next.GetNextObjectInLine(Level(host).Masterlist);

                if (next != null && next.ID < FirstTriggerId)
                    next = null;
            }

            // THE INVENTORY TRAP DOES NOT BRANCH, it aborts: if the player has the item
            // being searched for, it continues at the sp_link, otherwise not at all. The reference
            // simply returns null for that (an_inventory_trap.Activate).
            if (trap.ID == UWObjectMechanics.InventoryTrapId && !InventoryTrapMatches(trap, host))
                next = null;

            if (next == null || UWObjectIds.Major(next.ID) != TrapMajorClass)
                return handled;

            if (next.ID < FirstTriggerId)
            {
                RunTrapChain(next, trigger, switchObject, host, depth + 1);

                return handled;
            }

            // A trigger in the chain cleans up afterwards just like the first one - it brings
            // its own flags.
            FireTriggerTrap(next, switchObject, host, depth + 1);

            return handled;
        }

        /// <summary>a_tell trap (0x18A): UseTrap handles it in the ward's case (TRIGGER.C).</summary>
        public const int TellTrapId = 0x018A;

        /// <summary>The trap kinds whose case in UseTrap clears continue_chain (TRIGGER.C): create
        /// object, door, ward and tell, delete object. The others go on through their link.</summary>
        public static bool EndsChain(int trapId)
        {
            return trapId == UWObjectMechanics.CreateObjectTrapId || trapId == UWObjectMechanics.DoorTrapId
                || trapId == UWObjectMechanics.WardTrapId || trapId == TellTrapId
                || trapId == UWObjectMechanics.DeleteObjectTrapId;
        }

        /// <summary>A single trap, without the chain. trigger supplies the target tile. Without one (a damage or teleport
        /// trap set off by a failed disarming) the trap stands in for it: neither kind asks for a tile.
        ///
        /// Every firing is recorded for the overlay (see UWTrapLog) - including those
        /// of trap kinds we do not support yet. When testing, those are exactly
        /// the ones you want to see.</summary>
        private bool RunTrap(UWObject trap, UWObject? trigger, UWObject? switchObject, IUWTrapHost host)
        {
            _session.TrapLog.Detail = null;

            bool handled = RunTrapInner(trap, trigger ?? trap, switchObject, host);

            _session.TrapLog.Record(trap, trigger, handled);

            return handled;
        }

        /// <summary>
        /// The trap kinds by id (UseTrap's switch, TRIGGER.C) and the a_do actions by quality
        /// (do_trap_hack): two tables, the handlers being the ones the chain calls.
        /// THE GAME'S TABLES are the session's (UWGameSession.TrapKinds, DoActions), reached through the firing's world; the
        /// first game's are built with CreateTrapTable and CreateDoActionTable (IUWGameProfile.CreateTrapKinds).
        /// </summary>
        private bool RunTrapInner(UWObject trap, UWObject trigger, UWObject? switchObject, IUWTrapHost host)
        {
            return host.World.Session.TrapKinds.Run(trap, trigger, switchObject, host);
        }

        /// <summary>The first game's trap kinds, sealed - a new table each call, for its profile.</summary>
        public UWTrapTable CreateTrapTable()
        {
            UWTrapTable table = new UWTrapTable()
                .Register(UWObjectMechanics.DamageTrapId, "damage",
                    (trap, trigger, switchObject, host) => RunDamageTrap(trap, host))
                .Register(TeleportTrapId, "teleport",
                    (trap, trigger, switchObject, host) => FireTeleportTrap(trap, host))
                .Register(UWObjectMechanics.ArrowTrapId, "arrow",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int arrowX, int arrowY) = UWObjectMechanics.GetTriggerTargetTile(trigger);
                        return _session.TrapEffects.FireArrow(trap, arrowX, arrowY, host);
                    })
                .Register(UWObjectMechanics.DoTrapId, "do",
                    (trap, trigger, switchObject, host) => host.World.Session.DoActions.Run(trap, trigger, switchObject, host))

                // THE PIT TRAP DOES NOTHING IN UW1: UseTrap (UnderworldExhumed TRIGGER.C) has no case
                // for TRAP_PIT, so the chain simply goes on through its link. The reference's a_pit_trap would
                // see the one pit trap of the game (level 3,
                // 6/4, a SOLID tile of height 15) as "up", drop it to height 0 and open a hole
                // twelve steps deep in the wall west of 7/4 - reached through the three buttons at 5/7.
                .Register(UWObjectMechanics.PitTrapId, "pit",
                    (trap, trigger, switchObject, host) =>
                    {
                        _session.TrapLog.Detail = "-> pit trap: nothing in UW1";

                        return true;
                    })
                .Register(UWObjectMechanics.ChangeTerrainTrapId, "change terrain",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int terrainX, int terrainY) = UWObjectMechanics.GetTriggerTargetTile(trigger);
                        return FireChangeTerrainTrap(trap, terrainX, terrainY, host);
                    })
                .Register(UWObjectMechanics.SpellTrapId, "spell",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int spellX, int spellY) = UWObjectMechanics.GetTriggerTargetTile(trigger);
                        return FireSpellTrap(trap, spellX, spellY, host);
                    })
                .Register(UWObjectMechanics.CreateObjectTrapId, "create object",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int tileX, int tileY) = UWObjectMechanics.GetTriggerTargetTile(trigger);
                        return FireCreateObjectTrap(trap, tileX, tileY, host);
                    })
                .Register(UWObjectMechanics.DoorTrapId, "door",
                    (trap, trigger, switchObject, host) =>
                    {
                        FireDoorTrap(trigger, trap, host);
                        return true;
                    })

                // The ward and the tell trap share one case in UseTrap.
                .Register(UWObjectMechanics.WardTrapId, "ward",
                    (trap, trigger, switchObject, host) => FireWardTrap(trap, host))
                .Register(TellTrapId, "tell",
                    (trap, trigger, switchObject, host) => FireWardTrap(trap, host))
                .Register(UWObjectMechanics.DeleteObjectTrapId, "delete object",
                    (trap, trigger, switchObject, host) => FireDeleteObjectTrap(trap, host))

                // The inventory trap's test decides the chain (RunTrapChain); the kind itself does nothing.
                .Register(UWObjectMechanics.InventoryTrapId, "inventory",
                    (trap, trigger, switchObject, host) => true)
                .Register(UWObjectMechanics.SetVariableTrapId, "set variable",
                    (trap, trigger, switchObject, host) => FireSetVariableTrap(trap))
                .Register(UWObjectMechanics.CheckVariableTrapId, "check variable",
                    (trap, trigger, switchObject, host) => FireCheckVariableTrap(trap))
                .Register(UWObjectMechanics.TextStringTrapId, "text string",
                    (trap, trigger, switchObject, host) =>
                    {
                        FireTextTrap(trap, host);
                        return true;
                    });

            table.Seal();

            return table;
        }

        /// <summary>The first game's a_do actions, sealed - a new table each call, for its profile.</summary>
        public UWDoActionTable CreateDoActionTable()
        {
            UWDoActionTable table = new UWDoActionTable()
                .Register(UWObjectMechanics.DoTrapCameraAction, "crystal ball",
                    (trap, trigger, switchObject, host) => FireCameraTrap(trap, trigger, host))

                // QUALITY 3 AND 4 share the routine (do_trap_hack, TRIGGER.C): 3 sets the target
                // tile's height, 4 an object's z - see FireEightPositionSwitch.
                .Register(UWObjectMechanics.DoTrapRaiseTileAction, "eight-position switch (tile)", EightPositionSwitchAction)
                .Register(UWObjectMechanics.DoTrapRaiseTileAction + 1, "eight-position switch (object)", EightPositionSwitchAction)
                .Register(UWObjectMechanics.DoTrapTrespassAction, "trespass",
                    (trap, trigger, switchObject, host) => FireTrespassTrap(trap, host))
                .Register(UWObjectMechanics.DoTrapBullfrogAction, "bullfrog",
                    (trap, trigger, switchObject, host) => FireBullfrogTrap(trap.Owner, host))
                .Register(UWObjectMechanics.DoTrapEmeraldPuzzleAction, "emerald puzzle",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int gemX, int gemY) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return FireEmeraldPuzzleTrap(gemX, gemY, host);
                    })
                .Register(UWObjectMechanics.DoTrapExplodingBookAction, "exploding book",
                    (trap, trigger, switchObject, host) => FireExplodingBookTrap(trap, host))
                .Register(UWObjectMechanics.DoTrapConversationAction, "talking door",
                    (trap, trigger, switchObject, host) =>
                    {
                        _session.TrapLog.Detail = "-> talking door";

                        return host.World.Presentation.ShowsMessages
                            && host.BeginConversation(host.World.Session.Rules.Story.TalkingDoorConversation);
                    })
                .Register(UWObjectMechanics.DoTrapStartConversationAction, "start conversation",
                    (trap, trigger, switchObject, host) => FireConversationTrap(host))
                .Register(UWObjectMechanics.DoTrapArialAction, "Arial",
                    (trap, trigger, switchObject, host) =>
                    {
                        // do_arial_talking: four steps of the door clock first, then the cutscene (UnderworldExhumed uw1
                        // event/WORLDEV.C:503-508).
                        host.World.Doors.RunFrames(ArialDoorFrames);
                        host.World.Presentation.PlayCutscene(ArialCutscene);
                        return true;
                    })
                .Register(UWObjectMechanics.DoTrapQuakeFirstAction, "quake", QuakeAction)
                .Register(UWObjectMechanics.DoTrapQuakeFirstAction + 1, "quake", QuakeAction)
                .Register(UWObjectMechanics.DoTrapQuakeLastAction, "quake", QuakeAction)
                .Register(UWObjectMechanics.DoTrapEndgameAction, "end sequence",
                    (trap, trigger, switchObject, host) =>
                    {
                        _session.TrapLog.Detail = "-> end sequence";

                        // EndGameMode = owner + 1 and editchng(0x400) (TRIGGER.C, trap 0x3F): the victory check plays the end at
                        // the next frame's start, not inside the trap.
                        host.FlagEndGame(trap.Owner + 1);

                        return true;
                    });

            table.Seal();

            return table;
        }

        private bool EightPositionSwitchAction(UWObject trap, UWObject trigger, UWObject? switchObject, IUWTrapHost host)
        {
            FireEightPositionSwitch(switchObject, trigger, trap, host);
            return true;
        }

        private bool QuakeAction(UWObject trap, UWObject trigger, UWObject? switchObject, IUWTrapHost host)
        {
            return FireQuakeTrap(trap, host);
        }

        /// <summary>a_teleport trap: the target level in its ZPos, the target tile in quality and owner.</summary>
        public const int TeleportTrapId = 0x0181;

        /// <summary>
        /// A disarmable trap set off by a bumbled attempt (DefuseTrap_sub_8E27D on a critical
        /// failure): a trap hanging directly on the item runs as RunTrap_ovr153_24A does, with the
        /// player as the one who set it off and the item's tile as the target; with a trigger in
        /// between, the trigger fires as usual. FireTrapInTile would run create-object traps
        /// only, so the poison of the green potion on level 2, 14/51, would never reach the player.
        /// </summary>
        public bool SetOffDisarmableTrap(UWObject trap, UWObject? trigger, UWObject item,
            int tileX, int tileY, IUWTrapHost? host)
        {
            if (trap == null || host == null || host.World.Level == null)
                return false;

            if (trigger != null)
                return FireTraps(trigger, item, host);

            // Only 0x180-0x182 are disarmable; the arrow trap alone needs a target tile.
            bool fired = trap.ID == UWObjectMechanics.ArrowTrapId
                ? _session.TrapEffects.FireArrow(trap, tileX, tileY, host)
                : RunTrap(trap, null, item, host);

            // SET OFF, IT IS GONE: after RunTrap the original calls stub153_66 on the item's chain
            // and the trap, and the potion never asks again. A save of the original taken right after
            // shows what it does: the
            // potion's special link is 0 and the trap's slot (859) is on the static free list.
            new UWTrapChainRemoval(Level(host), UWGameProfiles.Uw1).RemoveTrapFromChain(item, trap);

            return fired;
        }

        /// <summary>
        /// Fires a create-object trap WITHOUT a trigger in front of it - for the
        /// periodic respawn (UWSessionTraps.FireRespawnTrap).
        ///
        /// A trap in a tile does not fire on ENTERING: in the original it fires exclusively
        /// via a trigger. Cross-check against the data: of the game's 72 create-object traps,
        /// EVERY one with a set flags field has a trigger pointing at it (usually an a_move
        /// trigger on a neighbouring tile), and EVERY one with flags field zero has none - those are
        /// exactly the ones the respawn addresses.
        ///
        /// Deliberately enabled only for the a_create object trap.
        ///
        /// The wandering-monster pass (DoWanderingMonsters, TRIGGER.C): a create-object trap
        /// without a trigger (flags 0, UWRespawnRules) whose template is a creature first marks the
        /// TEMPLATE as temporary (SET_TEMP, word 0x0D bit 8), then fires; the copy inherits the
        /// mark, so the crowding check counts it and the level exit removes it.
        /// </summary>
        public bool FireTrapInTile(UWObject trap, int tileX, int tileY, IUWTrapHost? host)
        {
            if (trap == null || host == null || host.World.Level == null
                || trap.ID != UWObjectMechanics.CreateObjectTrapId)
                return false;

            if (trap.Flags == 0
                && UWObjectMechanics.GetLinkedObject(trap, Level(host).Masterlist) is UWNpc template)
                template.IsTemporary = true;

            // THE TRAP LOG NAMES EVERY TRAP OF THE PASS and how it ended (for example the giant rat of level 1 at
            // 3/17, which has to show in the log when it does not come; the second game's pass is
            // logged through its own chain).
            _session.TrapLog.Detail = null;

            bool ran = FireCreateObjectTrap(trap, tileX, tileY, host);

            _session.TrapLog.Detail = string.Format("<- the game on {0}/{1} {2}", tileX, tileY, _session.TrapLog.Detail ?? (ran ? "-> ran" : "-> did not run"));
            _session.TrapLog.Record(trap, null, true);
            _session.TrapLog.Detail = null;

            return ran;
        }

        /// <summary>The crowding check around a creature template: four tiles back and five
        /// forward - see FireCreateObjectTrap; the defaults of respawn.crowdTiles*.</summary>
        internal const int CrowdTilesBack = 4;

        internal const int CrowdTilesForward = 5;

        /// <summary>put_at's range for a creation trap's copy, in eighths (TRIGGER.C:316).</summary>
        public const int CreateObjectPutAtRange = 4;

        /// <summary>
        /// THE CREATE ROLL (TRAP_CREATE_OBJECT, UnderworldExhumed TRIGGER.C): nothing when
        /// rand() * 0x3F / 0x8000 - 0 to 62 - is below the quality, so quality 0 always creates and
        /// quality q creates with chance (63 - q) in 63. (Drawing 0 to 63 and
        /// giving up at or below the quality would lose a quality-0 ambush one time in 64.)
        /// rand is a draw of 0 to 0x7FFF.
        /// </summary>
        public static bool CreateObjectRollFails(int rand, int quality)
        {
            return ((rand & 0x7FFF) * 0x3F >> 15) < quality;
        }

        /// <summary>a_create object trap: creates a copy of the object the sp_link
        /// points to - quality is an inverse probability, see CreateObjectRollFails.
        ///
        /// On level 1 these are five monster generators: bat 47/4 (quality 31),
        /// giant rat 3/17 (40), giant spider 14/7 (50), flesh slug 27/34 (45) and the
        /// goblin 3/33 (0), the latter being the only one fired via a move trigger on 3/36.</summary>
        private bool FireCreateObjectTrap(UWObject trap, int tileX, int tileY, IUWTrapHost host)
        {
            // WITH THE QUANTITY BIT the link is a count, no template: the trap rolls and makes nothing (uw1 event/TRIGGER.C:
            // 299-303; the second game does the same). None of the shipped game has the bit (latent).
            if (trap.HasQuantity)
            {
                if (!host.AlwaysFireCreateObjectTraps)
                    CreateObjectRollFails(_session.Random.Next(0x8000), trap.Quality);

                _session.TrapLog.Detail = "-> a count as its link, nothing made";

                return true;
            }

            UWObject? template = UWObjectMechanics.GetLinkedObject(trap, Level(host).Masterlist);

            if (template == null)
            {
                _session.TrapLog.Detail = string.Format("-> no template at {0}", trap.Quantity);

                return false;
            }

            if (!host.AlwaysFireCreateObjectTraps && CreateObjectRollFails(_session.Random.Next(0x8000), trap.Quality))
            {
                _session.TrapLog.Detail = string.Format("-> the roll missed (q {0}: {1} in 63)", trap.Quality, 63 - trap.Quality);

                return true;
            }

            // NOT WHILE ONE OF ITS KIND IS STILL ABOUT: for a creature template the original runs
            // CheckForBitDInArea_ovr153_148E around the TEMPLATE (Traps_ovr153_296 labels 70F-721),
            // which asks every creature within four tiles of it for bit 8 of word 0x0D - the mark
            // a respawned creature carries - and then creates nothing. The area routine includes
            // its far end, so it is four back and five forward; the template itself does not count.
            // The respawn does not hold its whole pass back around the player instead.
            if (UWObjectIds.IsCreature(template.ID)
                && IsSpawnedCreatureNear(host, template.TileX, template.TileY,
                    host.World.Session.Rules.Respawn.CrowdTilesBack, host.World.Session.Rules.Respawn.CrowdTilesForward))
            {
                _session.TrapLog.Detail = string.Format("-> a wanderer is still near the template's square {0}/{1}", template.TileX, template.TileY);

                return true;
            }

            // The record copied, and of what the template holds only the first item, copied too
            // (TRIGGER.C TRAP_CREATE_OBJECT; see UWObject.Clone).
            UWObject copy = UWObject.Clone(template, Level(host).Masterlist);

            // THE MARK COMES WITH THE TEMPLATE (the record is copied whole): the original's bit 8 of
            // word 0x0D is set on the template by the wandering-monster pass only (FireTrapInTile),
            // so a wandering creature counts in the crowding check above and the level exit removes
            // it (UWLevelExit), while the creature of a triggered trap - an ambush, the goblin of
            // level 1 at 3/33 - stays. (Marking every copy would make an ambush
            // monster vanish when the player leaves the level; TRIGGER.C DoWanderingMonsters and TRAP_CREATE_OBJECT.)

            // put_at with stay_centered and range 4 (TRIGGER.C:316): the template's spot and height first, then a
            // spot near it where the copy fits - a second creature does not stand inside the first
            // (UWWorldPlacement.PutAtTemplate).
            bool put = host.World.Objects.PutAt(copy, new UWTilePos(tileX, tileY), CreateObjectPutAtRange);

            _session.TrapLog.Detail = put
                ? string.Format("-> made {0}, object {1}, on {2}/{3}", _session.TrapLog.GetName(copy.ID),
                    Level(host).Masterlist.IndexOf(copy), copy.TileX, copy.TileY)
                : string.Format("-> {0} made but not placed", _session.TrapLog.GetName(copy.ID));

            return put;
        }

        /// <summary>a_text string trap: outputs a level-specific message from string block 9
        /// (index see UWObjectMechanics.GetTextTrapStringIndex).
        ///
        /// Both text traps on level 1 hang on a regular trigger chain:
        /// - tile 34/1 (solid tile) &lt;- a_use trigger &lt;- both halves of the double door on
        ///   31/1 and 32/1: "The doors are securely locked."
        /// - tile 58/13 &lt;- a_look trigger &lt;- the orb on the same tile: the
        ///   crystal ball vision, directly after "You see an orb.".</summary>
        private void FireTextTrap(UWObject trap, IUWTrapHost host)
        {
            DataImport? data = Data(host);

            if (!host.World.Presentation.ShowsMessages || data == null)
                return;

            try
            {
                int index = UWObjectMechanics.GetTextTrapStringIndex(trap);
                string message = data.GameData.GetLevelMessage(index);

                // Only trim the TRAILING line break that the entries in block 9 carry
                // throughout - otherwise an empty line trails the message in the log
                // (noticed by the user). Inner line breaks are kept, some of the texts are
                // multi-line; an earlier attempt removed all of them and squeezed the text
                // into one line.
                if (!string.IsNullOrWhiteSpace(message))
                {
                    host.World.Presentation.AddMessage(message.TrimEnd('\r', '\n'));
                    _session.SawLine(UWGameData.LevelMessageBlock, index, null);
                }
            }
            catch
            {
                // As everywhere else with string access: a missing entry is not an error.
            }
        }

        /// <summary>Cutscene 3, the freeing of Arial (ArialTalking_ovr107_1373).</summary>
        private const int ArialCutscene = 3;

        /// <summary>do_arial_talking runs the door clock this many steps before the cutscene.</summary>
        public const int ArialDoorFrames = 4;

        /// <summary>
        /// a_do trap 41, the exploding book - the same routine as opening Bronus' book, see
        /// UWExplodingBook (see ExplodingBook_ovr107_1259). No level holds this trap.
        ///
        /// THE PLAYER'S TILE, DEEP (the same routine, UnderworldExhumed WORLDEV.C): the
        /// routine ignores the trap and looks the book 0x114 up in the list of the tile the PLAYER
        /// stands on with Obj_InList recursing - into the containers lying there, and into the
        /// player object, whose chain is his inventory. Ours looks in the inventory first (where
        /// the player object sits in the tile's chain was not read), then on the player's tile and
        /// in the containers there.
        /// </summary>
        private bool FireExplodingBookTrap(UWObject trap, IUWTrapHost host)
        {
            UWInventoryModel? inventory = Inventory(host);
            UWObject? book = _session.ExplodingBook.FindCarried(inventory);
            UWObject? holder = null;
            bool carried = book != null;

            if (!carried)
            {
                UWTile? tile = host.World.Level?.GetTile(PlayerTile(host).X, PlayerTile(host).Y);

                book = tile != null
                    ? FindExplodingBook(tile.ObjectsInTile, null, 0, out holder)
                    : null;
            }

            if (book == null)
                return true;

            if (host.World.Presentation.ShowsMessages)
                host.World.Presentation.AddMessage(UWExplodingBook.Message);

            _session.Quests.Set(UWExplodingBook.QuestFlag, 1);
            CursePlayer(host, UWExplodingBook.CurseDice);

            if (carried && inventory != null)
            {
                inventory.RemoveItem(book);
                inventory.NotifyChanged();
            }
            else if (holder != null)
                holder.Contents.Remove(book);
            else
                host.World.Objects.Remove(book);

            return true;
        }

        /// <summary>Obj_InList with recurse for the book 0x114: the first in the list, depth first
        /// into every member without the quantity bit. holder is the object whose contents hold
        /// it, null on the top level.</summary>
        private static UWObject? FindExplodingBook(IList<UWObject> list, UWObject? owner, int depth, out UWObject? holder)
        {
            holder = null;

            if (depth > MaxTrapChainDepth)
                return null;

            foreach (UWObject obj in list)
            {
                if (obj == null)
                    continue;

                if (obj.ID == UWExplodingBook.BookObjectId)
                {
                    holder = owner;

                    return obj;
                }

                if (obj.HasQuantity)
                    continue;

                UWObject? found = FindExplodingBook(obj.Contents, obj, depth + 1, out holder);

                if (found != null)
                    return found;
            }

            return null;
        }

        /// <summary>
        /// a_do traps 60 to 62, the quake (QuakeTrap_seg008_DE7): quality minus 59 is a bit
        /// mask - bit 0 shakes the screen, bit 1 bounces the player. The owner field is handed
        /// to both, but only the bounce uses it; the shake is fixed (see the
        /// host). No quake trap in the nine levels can fire: 60 and 61 do not occur, the one
        /// 62 is an unlinked leftover record.
        /// </summary>
        private bool FireQuakeTrap(UWObject trap, IUWTrapHost host)
        {
            // ONLY WHEN THE PLAYER SET IT OFF (do_trap_hack 0x3C-0x3E, UnderworldExhumed TRIGGER.C:
            // CharacterThatTriggeredTrap == ThePlayer). A creature or a thing does not shake the screen.
            if (host.Firing.ByCreature || host.Firing.ByThing)
            {
                _session.TrapLog.Detail = "-> quake: not set off by the player";

                return true;
            }

            int kind = trap.Quality - UWObjectMechanics.DoTrapQuakeBase;

            // The screen shakes on the large channel for 0x1E, whatever the owner field says -
            // DoTrapScreenShake_seg008_DD6 takes no argument. The owner therefore stays unread here, while Tremor passes its own
            // duration; the quake's fixed length is QuakeShakeDuration.
            if ((kind & 1) != 0)
                host.World.Presentation.ShakeScreen(QuakeShakeDuration);

            // The player is thrown up (BouncePlayer_seg008_D9E) by the owner field.
            if ((kind & 2) != 0)
                host.World.Player.BounceUp(trap.Owner);

            return true;
        }

        /// <summary>The quake's shake: 0x1E on the large channel, always (DoTrapScreenShake_seg008_DD6).</summary>
        private const int QuakeShakeDuration = 0x1E;

        /// <summary>eight_pos_switch applies a tile height only below this (0x68, WORLDEV.C).</summary>
        private const int EightPositionHeightLimit = 0x68;

        /// <summary>Its quality 4 names the object to move by the trap's link, nine bits.</summary>
        private const int EightPositionLinkMask = 0x1FF;

        /// <summary>
        /// a_do traps 3 and 4, the eight-position switch - eight_pos_switch (UnderworldExhumed
        /// WORLDEV.C) with the flags of the switch that was used (TriggeringButton): the height is
        /// the trap's z plus the flags times 8. Quality 3 sets the TARGET tile's height to that over
        /// 8 when it is below 0x68 (change_terrain); quality 4 sets the z of the object the trap's
        /// link names instead. The lever has already stepped its flags (UseRect, then checkTrap -
        /// see TryFireTriggerChain).
        ///
        /// An a_lever with
        /// a_do trap action 3 does NOT raise its own tile but a target tile - via the same trigger
        /// target coordinate convention as the door trap (GetTriggerTargetTile). The lever itself
        /// only advances its own visual position (see UWHeightLever). ONLY here (fired by actual
        /// player use) is the target tile height ever set - during level build it deliberately stays
        /// at its original static height, which does not match the lever's start position
        /// (level 1 - not a bug, do not accidentally "fix" it). Position 0 at 32, each position
        /// 16 higher is this formula for the four traps of level 1 (z 16).
        /// </summary>
        private void FireEightPositionSwitch(UWObject? switchObject, UWObject trigger, UWObject trap,
            IUWTrapHost host)
        {
            if (switchObject == null || host.World.Level == null)
                return;

            int height = trap.ZPos + ((switchObject.Flags & 0xF) << 3);

            if (trap.Quality != UWObjectMechanics.DoTrapRaiseTileAction)
            {
                List<UWObject?> master = Level(host).Masterlist;
                int index = trap.Quantity & EightPositionLinkMask;
                UWObject? moved = index > 0 && index < master.Count ? master[index] : null;

                if (moved != null)
                    moved.ZPos = height;

                _session.TrapLog.Detail = string.Format("-> z {0} for object {1}", height, trap.Quantity & EightPositionLinkMask);

                return;
            }

            (int tileX, int tileY) = UWObjectMechanics.GetTriggerTargetTile(trigger);
            UWTile? targetTile = Level(host).GetTile(tileX, tileY);

            if (targetTile == null || height >= EightPositionHeightLimit)
                return;

            SetTileHeight(targetTile, height >> 3, host);
            host.RebuildGeometry();

            _session.TrapLog.Detail = string.Format("-> tile {0}/{1} height {2}", tileX, tileY, height >> 3);
        }

        /// <summary>
        /// a_change terrain trap: turns solid rock into floor - this is how the
        /// original's secret passages work.
        ///
        /// Example on level 3, tile 48/55: there is a
        /// fake wall (object 366, a surface with a wall texture). It hangs on a
        /// look trigger with search check 10, behind it this trap with target tile 48/54.
        /// That tile is solid and contains a secret door (327). After firing it becomes
        /// walkable and the door is exposed - observed exactly like that in the original.
        ///
        /// The fields, all from the reference:
        ///
        ///   tile type      (heading &lt;&lt; 1) + (quality &amp; 1)
        ///   floor height   zpos &gt;&gt; 3, only 0 to 13 are applied
        ///   floor texture  quality &gt;&gt; 1, only 0 to 10 are applied
        ///   wall texture   owner, only 0 to 47 are applied
        ///
        /// THE BOUNDS are change_terrain's (UnderworldExhumed WORLDEV.C): floor below 0xB, wall
        /// below 0x30, height at most 0xD. No trap uses floor 10 or height 14.
        ///   area           from the target tile, xpos tiles further east and ypos
        ///                  north - both usually zero, i.e. exactly one tile
        ///
        /// The two texture fields carry 63 and 11 respectively on most traps, i.e.
        /// deliberately invalid values: the tile keeps its appearance and only becomes walkable.
        ///
        /// UNCERTAIN is the HEADING's share in the tile type. The reference includes it,
        /// but doubts it itself in a commented-out predecessor ("heading seems to
        /// have an impact but not in game"). Of the 33 traps in the game, four - all on
        /// level 4 - carry a heading of 5 and would thus get tile type 10, which does not
        /// exist in uw1 at all. For such values we leave the type unchanged; height and textures still
        /// apply. To be checked once level 4 is up.
        ///
        /// Objects in a solid tile were skipped during level build and
        /// are spawned late as soon as it becomes walkable (see SpawnPendingObjectsInTile).
        /// </summary>
        private bool FireChangeTerrainTrap(UWObject trap, int tileX, int tileY, IUWTrapHost host)
        {
            UWLevel? level = host.World.Level;

            if (level == null)
                return false;

            int newType = (trap.Heading << 1) + (trap.Quality & 1);
            int newHeight = trap.ZPos >> 3;
            int floorTexture = trap.Quality >> 1;
            int wallTexture = trap.Owner;

            bool changed = false;

            for (int x = tileX; x <= tileX + trap.XPos; x++)
            {
                for (int y = tileY; y <= tileY + trap.YPos; y++)
                {
                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null)
                        continue;

                    bool wasSolid = tile.TileType == UWTile.TileTypeEnum.solid;

                    if (newType <= (int)UWTile.TileTypeEnum.slope_w)
                    {
                        tile.TileType = (UWTile.TileTypeEnum)newType;

                        // As in UWTile's tile header: only slopes have a slope value.
                        tile.Slope = (byte)(IsSlope(tile.TileType) ? 16 : 0);
                    }

                    // Our floor height is already in world units - one height step
                    // is sixteen of them (see UWTile).
                    if (newHeight >= 0 && newHeight <= MaxTerrainHeight)
                        SetTileHeight(tile, newHeight, host);

                    // Via the slots, not the texture values - that way they also end up in the save game
                    // (see UWTile.SetFloorTexture).
                    ushort[]? textures = level.TextureInfos;

                    if (textures != null && floorTexture < ChangeTerrainFloorLimit
                        && floorTexture + FirstFloorTextureEntry < textures.Length)
                        tile.SetFloorTexture(floorTexture, textures);

                    if (textures != null && wallTexture < WallTextureCount)
                        tile.SetWallTexture(wallTexture, textures);

                    changed = true;

                    // Whatever was inside the wall had never been drawn.
                    if (wasSolid && tile.TileType != UWTile.TileTypeEnum.solid)
                        host.SpawnPendingObjectsInTile(x, y);
                }
            }

            if (changed)
                host.RebuildGeometry();

            return changed;
        }

        // ------------------------------------------------- further a_do trap actions

        /// <summary>String block 1 in OUR numbering, each one above the reference: 192 "There is
        /// a pained whining sound.", 193 "There is an empty clicking sound.", 194 "A voice utters
        /// the words 'Reset Activated.'"</summary>
        private const int BullfrogWrongLevelMessage = 192;

        private const int BullfrogOutOfTriesMessage = 193;

        private const int BullfrogResetMessage = 194;

        /// <summary>
        /// a_do trap 5: trespassing.
        ///
        /// Owner names the race that feels disturbed - for the storeroom on level 1 the
        /// goblins. Every member of that race in range loses one step of goodwill; whoever reaches
        /// zero turns hostile (see UWCritter.Anger).
        ///
        /// THE SEARCH AREA IS CENTRED ON THE PLAYER, not on the trap - in both cases
        /// that lies in a solid tile. The reference runs from tile minus seven
        /// to tile plus EIGHT, so the area is shifted one tile to the north-east. That
        /// looks like an off-by-one in the original, but it is verifiably so - and makes
        /// a difference for the goblins on level 1. The
        /// area routine's loops include their far end, and the theft uses the very same area
        /// (UWCritterRules.TheftAreaBack/Forward). TrespassTrap_ovr107_11B9 hands ovr104_E4C the
        /// PLAYER object, so the owner cleared afterwards is the player's, which is zero anyway -
        /// the trap fires every time, it is not used up.
        ///
        /// SIGHT RANGE AND LINE OF SIGHT are checked as well, the same way as for
        /// theft (UWCritter.CanSeeTheftAt) - in the reference both go through the same routine.
        /// The search over the actors is the core's (UWTheftRules.PlayerSeen).
        /// </summary>
        private bool FireTrespassTrap(UWObject trap, IUWTrapHost host)
        {
            int owner = trap.Owner;

            // player_did_bad angers whatever the scope shows (uw1 event/TRIGGER.C:512, critter/CRITTIME.C:470).
            if (owner == 0)
                return true;

            // Who minds it and what he says as for a theft - one routine in the original
            // (UWCritterRules.MindsTheft); the message follows the new attitude.
            int angered = _session.TheftRules.PlayerSeen(host.World, owner, TrespassBack, TrespassForward);

            _session.TrapLog.Detail = string.Format("-> owner {0}, {1} angered", owner, angered);

            return true;
        }

        /// <summary>See FireTrespassTrap: the search area reaches seven tiles back and eight
        /// forward.</summary>
        private const int TrespassBack = UWCritterRules.TheftAreaBack;

        private const int TrespassForward = UWCritterRules.TheftAreaForward;

        /// <summary>
        /// a_do trap 2: the view jumps to the trap and stays there while the player holds the
        /// look that set it off - the right mouse button on the orb (see UWRemoteCamera).
        ///
        /// POSITION AND VIEW DIRECTION ARE STORED IN THE TRAP ITSELF - tile, sub-tile position,
        /// zpos and heading. The reference reads only these fields and never those of the
        /// trigger. NO eye height offset: it adds that only when the camera is attached to an
        /// object, and here it is attached to nothing.
        ///
        /// The two instances in uw1 therefore end up at:
        ///
        ///   level 2, tile 9/34, zpos 116, heading 0  ->  (544, 232, 2144), facing north
        ///   level 4, tile 5/55, zpos 112, heading 2  ->  (328, 224, 3536), facing east
        ///
        /// The first is also the best test of the whole conversion: in front of the camera is
        /// tile 9/35, and there lies the only moonstone in the world (see UWMiscSpellRules). If
        /// you see it, axes, tile origin and angle are all correct at a glance.
        ///
        /// THE WORLD RUNS ON meanwhile, as in the original: the picture shows
        /// only while the right mouse button is held, and the creatures move - at the player as at
        /// the camera's spot. Both triggers of UW1 are look triggers on an orb on a pedestal
        /// (level 2 tile 55/50, level 4 tile 54/45).
        /// </summary>
        private bool FireCameraTrap(UWObject trap, UWObject trigger, IUWTrapHost host)
        {
            // THE SQUARE IS THE TRIGGER'S TARGET (uw1 event/TRIGGER.C:505 crystal_ball(trap, x, y) with the trigger's x, y;
            // game/PLAYER.C:452-455 takes only the fine spot, the height and the heading from the trap). The second game's
            // CrystalBall uses the trap's own tile, the trigger's only when that is 0/0. Both of UW1's traps sit on their trigger's target (level 2 9/34, level 4 5/55; latent).
            int tileX = trap.TileX;
            int tileY = trap.TileY;

            if (trigger != null)
                (tileX, tileY) = UWObjectMechanics.GetTriggerTargetTile(trigger);

            if (tileX == 0 && tileY == 0)
            {
                _session.TrapLog.Detail = "-> camera (no square)";
            }
            else
            {
                _session.TrapLog.Detail = string.Format("-> camera at {0}/{1}, zpos {2}, facing {3}",
                    tileX, tileY, trap.ZPos, trap.Heading);
            }

            return _session.TrapEffects.CrystalBall(trap, tileX, tileY, host);
        }

        /// <summary>
        /// a_do trap 24: the Bullfrog puzzle on level 4.
        ///
        /// Four traps make it up, all with the same quality and a different owner: 0 raises,
        /// 1 lowers, 2 and 3 advance the selected tile in Y and X respectively. Owner 4
        /// (reset: flattens the field and sets the tries to 0x3F) is handled as well. The
        /// state lives entirely in game variables 24, 25 and 26 - the traps themselves
        /// carry nothing apart from the owner.
        ///
        /// A block of at most three by three tiles around the selected one is raised or
        /// lowered, and twice on the centre: the target tile therefore moves by two
        /// steps, its neighbours by one. At the edge of the field the block is clipped so that
        /// nothing outside 48..55 is ever touched.
        ///
        /// ON ANOTHER LEVEL NOTHING HAPPENS except a message - that is how the
        /// reference has it, and the four traps only exist on level 4 anyway. The one other
        /// way in is the wand of the Frog (FireBullfrog, item spell 13/3 with mode 4), which
        /// can be carried away: used elsewhere it gives the same message.
        ///
        /// THE TRIES COME FROM THE SAVE GAME. The original sets variable 26 of a fresh
        /// character to 53 - the only game variable it presets at all. Our character creation
        /// does the same (see UWPlayerRecordUw1.NewCharacter); a loaded save game brings its
        /// own value, and in all four of the user's saves there is a sensible value there
        /// (53 or 25 respectively). A fallback value here would therefore only be guesswork
        /// and is left out.
        /// </summary>
        public void FireBullfrog(int mode, IUWTrapHost? host)
        {
            if (host != null)
                FireBullfrogTrap(mode, host);
        }

        private bool FireBullfrogTrap(int mode, IUWTrapHost host)
        {
            if (!host.World.Presentation.ShowsMessages)
                return true;

            // The puzzle's level, field and game variables are the rule set's (levels.bullfrog,
            // story.bullfrog.*); UWObjectMechanics' consts are their defaults.
            UWRules ruleSet = host.World.Session.Rules;
            UWRulesStory.BullfrogRules rules = ruleSet.Story.Bullfrog;

            if (LevelIndexOf(host) != ruleSet.Levels.Bullfrog)
            {
                host.World.Presentation.AddGeneralMessage(BullfrogWrongLevelMessage);

                _session.TrapLog.Detail = "-> wrong level";

                return true;
            }

            // The two counting actions do not cost a try.
            if (mode == 2 || mode == 3)
            {
                int variable = mode == 2 ? rules.VarY : rules.VarX;

                _session.Variables.Set(variable, (_session.Variables.Get(variable) + 1) & 7);

                _session.TrapLog.Detail = string.Format("-> selection {0}/{1}",
                    _session.Variables.Get(rules.VarX),
                    _session.Variables.Get(rules.VarY));

                return true;
            }

            if (mode == 4)
            {
                host.World.Presentation.AddGeneralMessage(BullfrogResetMessage);

                _session.Variables.Set(rules.VarRetries, rules.RetriesOnReset);

                FlattenBullfrogGrid(host);

                _session.TrapLog.Detail = "-> reset";

                return true;
            }

            if (mode != 0 && mode != 1)
                return true;

            int retries = _session.Variables.Get(rules.VarRetries);

            if (retries <= 1)
            {
                host.World.Presentation.AddGeneralMessage(BullfrogOutOfTriesMessage);

                _session.Variables.Set(rules.VarRetries, 1);

                _session.TrapLog.Detail = "-> no tries left";

                return true;
            }

            _session.Variables.Set(rules.VarRetries, retries - 1);

            int choiceX = _session.Variables.Get(rules.VarX);
            int choiceY = _session.Variables.Get(rules.VarY);

            int centreX = rules.GridOrigin + choiceX;
            int centreY = rules.GridOrigin + choiceY;

            int delta = mode == 0 ? 1 : -1;

            // The edge of the field clips the block.
            int cornerX = choiceX == 0 ? centreX : centreX - 1;
            int spanX = (choiceX == 0 || choiceX == UWObjectMechanics.BullfrogGridSize - 1) ? 1 : 2;

            int cornerY = choiceY == 0 ? centreY : centreY - 1;
            int spanY = (choiceY == 0 || choiceY == UWObjectMechanics.BullfrogGridSize - 1) ? 1 : 2;

            AdjustBullfrogTiles(cornerX, cornerY, spanX, spanY, delta, host);
            AdjustBullfrogTiles(centreX, centreY, 0, 0, delta, host);

            host.RebuildGeometry();

            _session.TrapLog.Detail = string.Format("-> target {0}/{1}, height {2}{3}, left {4}",
                centreX, centreY, delta > 0 ? "+" : string.Empty, delta, retries - 1);

            return true;
        }

        /// <summary>Raises or lowers a tile rectangle by one step. The bounds are
        /// inclusive, as in the reference and as in FireChangeTerrainTrap. A step that would leave
        /// 0 to 13 is not taken - change_terrain with adjust 1 or 3 (WORLDEV.C).</summary>
        private void AdjustBullfrogTiles(int tileX, int tileY, int spanX, int spanY,
            int delta, IUWTrapHost host)
        {
            UWLevel? level = host.World.Level;

            if (level == null)
                return;

            for (int x = tileX; x <= tileX + spanX; x++)
            {
                for (int y = tileY; y <= tileY + spanY; y++)
                {
                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null)
                        continue;

                    int height = (tile.FloorHeight >> 4) + delta;

                    if (height < 0 || height > MaxTerrainHeight)
                        continue;

                    SetTileHeight(tile, height, host);
                }
            }
        }

        /// <summary>Flattens the whole Bullfrog field back to height four - exactly the state
        /// it has in the level data.</summary>
        private void FlattenBullfrogGrid(IUWTrapHost host)
        {
            UWLevel? level = host.World.Level;

            if (level == null)
                return;

            int origin = host.World.Session.Rules.Story.Bullfrog.GridOrigin;

            for (int x = 0; x < UWObjectMechanics.BullfrogGridSize; x++)
            {
                for (int y = 0; y < UWObjectMechanics.BullfrogGridSize; y++)
                {
                    UWTile? tile = level?.GetTile(origin + x, origin + y);

                    if (tile != null)
                        SetTileHeight(tile, BullfrogResetHeight, host);
                }
            }

            host.RebuildGeometry();
        }

        /// <summary>Height the reset puts the Bullfrog field at.</summary>
        private const ushort BullfrogResetHeight = 4;

        /// <summary>
        /// a_do trap 40: the emerald puzzle on level 6.
        ///
        /// Four pedestals lie in a square around the trigger tile, four tiles away on both axes.
        /// If an emerald lies on each, all four disappear and a Vas rune stone appears
        /// one tile behind the button. Otherwise simply nothing happens - the reference outputs
        /// neither text nor sound for that.
        ///
        /// ONLY THE TILE LIST IS SEARCHED, not containers on it: the reference explicitly
        /// takes only the top-level chain.
        /// </summary>
        private bool FireEmeraldPuzzleTrap(int tileX, int tileY, IUWTrapHost host)
        {
            UWLevel? level = host.World.Level;

            if (level == null)
                return true;

            List<UWObject> found = new List<UWObject>();

            UWRulesStory.EmeraldRules rules = host.World.Session.Rules.Story.Emerald;
            int offset = rules.Offset;

            for (int x = -offset; x <= offset; x += offset * 2)
            {
                for (int y = -offset; y <= offset; y += offset * 2)
                {
                    UWTile? tile = level?.GetTile(tileX + x, tileY + y);

                    if (tile == null)
                        continue;

                    foreach (UWObject at in tile.ObjectsInTile)
                    {
                        if (at == null || at.ID != rules.ObjectId)
                            continue;

                        found.Add(at);

                        break;
                    }
                }
            }

            if (found.Count < EmeraldPuzzleCount)
            {
                _session.TrapLog.Detail = string.Format("-> {0} of {1} emeralds", found.Count, EmeraldPuzzleCount);

                return true;
            }

            foreach (UWObject emerald in found)
                host.World.Objects.Remove(emerald);

            // emerald_trap Obj_Adds the stone: at the head of the tile's list.
            host.World.Objects.SpawnNew(
                UWPlayerFile.FirstRuneObjectId + (int)UWRune.Vas, new UWTilePos(tileX, tileY + 1), 0,
                UWWorldEdit.Arrival.Created);

            _session.TrapLog.Detail = "-> Vas rune stone";

            return true;
        }

        /// <summary>This many emeralds the puzzle requires.</summary>
        private const int EmeraldPuzzleCount = 4;

        /// <summary>The conversation a_do trap 50 looks for: the troll guard of level 7.</summary>
        public const int ConversationTrapWhoAmI = 0xD8;

        /// <summary>The goals gronkify_talkto_player knows: a waiting critter (7) goes home (1).</summary>
        private const int GoalStand7 = 7;

        private const int GoalGoHome = 1;

        /// <summary>
        /// a_do trap 50: starts a conversation.
        ///
        /// WITH WHOM is in none of the trap's fields - all are zero. do_trap_hack case 0x32
        /// (UnderworldExhumed TRIGGER.C) runs gronk_whoami (SPELLS.C) over the ACTIVE mobile list
        /// for the first critter with conversation 0xD8, and its callback gronkify_talkto_player
        /// sends one that waits (goal 7) home (goal 1) before it talks to the player. Dead or not
        /// active, nothing happens. On level 7 that is the troll guard in slot 251 on tile 26/56,
        /// three tiles from the move trigger that fires the trap; his first line is "Ho ho, just
        /// like big rat in trap."
        /// </summary>
        private bool FireConversationTrap(IUWTrapHost host)
        {
            if (!host.World.Presentation.ShowsMessages || host.World.Level == null)
                return true;

            UWNpc? npc = FindActiveByWhoAmI(Level(host), host.World.Session.Rules.Story.ConversationTrapWhoAmI);

            if (npc == null)
            {
                _session.TrapLog.Detail = "-> no active creature with conversation 216";

                return true;
            }

            if (npc.Goal == GoalStand7)
                npc.Goal = GoalGoHome;

            _session.TrapLog.Detail = string.Format("-> conversation with object {0}",
                Level(host).Masterlist.IndexOf(npc));

            host.TalkTo(npc);

            return true;
        }

        /// <summary>gronk_whoami for the first match: the critters of the level's active mobile
        /// list, in its order, whose whoami is the one asked for. Null when none.</summary>
        public static UWNpc? FindActiveByWhoAmI(UWLevel? level, int whoAmI)
        {
            if (level == null || level.ActiveMobiles == null)
                return null;

            foreach (int index in level.ActiveMobiles)
            {
                if (index > 0 && index < level.Masterlist.Count && level.Masterlist[index] is UWNpc npc
                    && npc.WhoAmI == whoAmI)
                    return npc;
            }

            return null;
        }

        /// <summary>change_terrain writes a floor below this (0xB, WORLDEV.C) - one more than the ten
        /// floor textures of a level; slot 10 reads the entry after them, as the tile word would.</summary>
        private const int ChangeTerrainFloorLimit = 0xB;

        /// <summary>Where a level's floor textures start in UWLevel.TextureInfos (UWTile.SetFloorTexture).</summary>
        private const int FirstFloorTextureEntry = 48;

        /// <summary>The highest floor change_terrain sets (0xD, WORLDEV.C) - by a trap, the bullfrog
        /// and the height levers alike.</summary>
        public const int MaxTerrainHeight = 0xD;

        /// <summary>
        /// A TILE'S NEW HEIGHT AND WHAT LIES ON IT - change_terrain (UnderworldExhumed WORLDEV.C),
        /// the one way every height change goes: the change terrain trap, the eight-position switch
        /// (the four levers of level 1, 56-59/45), the bullfrog's steps and its reset. On a tile that
        /// RISES every object below the new floor is lifted onto it; on a tile that SINKS every object
        /// resting on the old floor goes down with it. Traps and triggers stay where they are.
        ///
        /// THE CREATURES go with the floor by the same rule: change_terrain walks the tile's list,
        /// creatures included, and sets their z (a troll on a
        /// lowered bullfrog tile goes down at once; ours must do it explicitly, because our creatures
        /// live in their records, not in the tile lists - UWTrapEffects.MoveCreaturesWithFloor). THE
        /// PLAYER on the square is told as the original sets his physics (IUWPlayerAvatar.FollowFloor): the motion does not run while he stands still.
        /// </summary>
        public void SetTileHeight(UWTile tile, int height, IUWTrapHost host)
        {
            int old = tile.FloorHeight >> 4;

            tile.FloorHeight = (ushort)(height << 4);

            if (height == old)
                return;

            int newZ = height << 3;
            int oldZ = old << 3;

            _session.TrapEffects.MoveCreaturesWithFloor(host.World, tile.X, tile.Z, oldZ, newZ);

            // THE PLAYER on the square (raise_up's PN.z, put_down's parse_player_terr(0x10, 1)): the motion's frame gate
            // lets a still player stand, so he is told (the second game's oscillators have the same gap).
            IUWPlayerAvatar? player = host.World.Player;

            if (player.HasBody)
            {
                UWSpot feet = player.FeetSpot;

                if (feet.IsOnMap && feet.Tile.X == tile.X && feet.Tile.Y == tile.Z)
                    player.FollowFloor(oldZ, newZ, false);
            }

            foreach (UWObject obj in tile.ObjectsInTile)
            {
                if (obj == null || obj is UWNpc || UWObjectIds.Major(obj.ID) == TrapMajorClass)
                    continue;

                bool moves = height > old ? obj.ZPos < newZ : obj.ZPos == oldZ;

                if (!moves)
                    continue;

                int was = obj.ZPos;

                obj.ZPos = newZ;

                if (host != null)
                    host.OnObjectHeightChanged(obj, was);
            }
        }

        /// <summary>This many wall textures a level has, from entry zero.</summary>
        private const int WallTextureCount = 48;

        /// <summary>Spell class of the cutscenes. The minor class is the number of the
        /// sequence - that is how the reference calls them (spellcasting: "case 14: cutscene
        /// spells").</summary>
        public const int CutsceneMajorClass = 14;

        /// <summary>Spell class of the projectiles.</summary>
        public const int ProjectileMajorClass = UWSpellCasting.ProjectileMajorClass;

        /// <summary>do_spell's SPELLC_HEAL and SPELLC_SPECIAL (uw1 include/combat.h): the first game's spell trap casts them on
        /// the player (IUWTrapVariant.SpellTrapCastsOnPlayer).</summary>
        public const int HealSpellClass = 4;

        public const int SpecialSpellClass = 13;

        /// <summary>
        /// a_spelltrap: casts a spell. Quality is the major class, Owner the minor class.
        ///
        /// Two special paths compared to ordinary casting, both on the host side:
        ///
        ///   Class 14 is the CUTSCENES - the minor class is the number. That is exactly
        ///   the trap on level 7 at 55/6 (14/3).
        ///
        ///   Class 5 is PROJECTILES, and when cast by the player they wait for the click that
        ///   gives the direction. A trap has no click: release_missile with the trap as the
        ///   caster, spell_fire for an object (UnderworldExhumed SPELLS.C, MISSILE.C) - from the
        ///   trigger's target tile at the trap's fine position and height, flat, along the trap's
        ///   heading (SpellTrapMissileHeading); nobody is aimed at. That is the trap on level 5
        ///   at 10/45 (5/3, heading 2, z 51): its fireball flies east down the corridor, 19 above
        ///   the floor, and hits the player standing in line on the trigger at 14/45. The
        ///   reference aims it at the camera instead.
        ///
        /// THE CASTER IS THE TRAP (inanimate_spell -> do_spell(class, minor, trap, who), SPELLS.C),
        /// so what needs the player as the caster does nothing: the lasting spells of classes 0
        /// to 3 (set_curmagic only for who == ThePlayer), the spells on a creature in front of
        /// the caster (class 7, nail_1area), restoring mana (class 10) and the extra spells
        /// (class 11, xt_spells); a backfire (class 9) hurts only a creature caster. A heal
        /// (class 4) goes to the one who set the trap off - the player; a creature's heal is not
        /// built. The rest - area, creation, the special class 13 - takes the normal path.
        /// No shipped spell trap has any of these classes (latent).
        /// </summary>
        private bool FireSpellTrap(UWObject trap, int tileX, int tileY, IUWTrapHost host)
        {
            int major = trap.Quality;
            int minor = trap.Owner;

            _session.TrapLog.Detail = string.Format("spell {0}/{1}", major, minor);

            if (!SpellTrapCastsFor(major, host.Firing.ByCreature, host.Firing.ByThing))
            {
                _session.TrapLog.Detail = string.Format("spell {0}/{1}: nothing with a trap as the caster", major, minor);

                return true;
            }

            return _session.TrapEffects.CastSpellTrap(trap, tileX, tileY, major, minor, host);
        }

        /// <summary>Spell classes of do_spell (combat.h) a trap cannot cast - see FireSpellTrap.</summary>
        private const int LightClass = 0;

        private const int ProtectClass = 3;

        private const int HealClass = 4;

        private const int OneAreaClass = 7;

        private const int BackfireClass = 9;

        private const int ManaClass = 10;

        private const int ExtraSpellsClass = 11;

        /// <summary>Whether a spell trap of this class does anything with the trap as the caster and
        /// whoever set it off as the target - see FireSpellTrap.</summary>
        public static bool SpellTrapCastsFor(int majorClass, bool creatureSetItOff, bool thingSetItOff)
        {
            if (majorClass >= LightClass && majorClass <= ProtectClass)
                return false;

            switch (majorClass)
            {
                case OneAreaClass:
                case BackfireClass:
                case ManaClass:
                case ExtraSpellsClass:
                    return false;

                case HealClass:
                    return !creatureSetItOff && !thingSetItOff;

                default:
                    return true;
            }
        }

        /// <summary>The heading a spell trap's missile flies in: missile_fire with missile_arc 0
        /// takes OBJ_HEADING(trap) &lt;&lt; 5 and adds missile_trx 0 (MISSILE.C).</summary>
        public static int SpellTrapMissileHeading(UWObject trap)
        {
            return (trap.Heading & 7) << 5;
        }

        /// <summary>
        /// an_inventory trap: does the player carry the item being searched for?
        ///
        /// THE ORIGINAL'S SEARCH (TRAP_INVENTORY, UnderworldExhumed TRIGGER.C, with FindObj how 4,
        /// inv/INVDATA.C): the paperdoll slots 0 to 10, the backpack slots 11 to 18, then the
        /// contents of every object there that carries no count, depth first - never the object on
        /// the cursor. Only the FIRST object found is weighed: with a z above 0 a counted stack
        /// (no special link) must hold at least z pieces, else the chain ends. The
        /// one trap of the game: level 7 at 21/41, a crystal splinter, z 1.
        ///
        /// The object number is compared whole - the original splits it into major, minor and
        /// class only because FindObj asks for them that way.
        /// </summary>
        private bool InventoryTrapMatches(UWObject trap, IUWTrapHost host)
        {
            int wanted = UWObjectMechanics.GetInventoryTrapItemId(trap);
            UWObject? found = Inventory(host)?.FindLikeFindObj(wanted, out int _);

            bool matches = found != null
                && !(trap.ZPos > 0 && found.HasQuantity
                    && (found.Quantity & UWObjectRecordCodec.SpecialLinkBit) == 0
                    && trap.ZPos > found.Quantity);

            _session.TrapLog.Detail = string.Format("object {0} z {1}: {2}", wanted, trap.ZPos,
                matches ? "present" : found != null ? "too few" : "missing");

            return matches;
        }

        private static bool IsSlope(UWTile.TileTypeEnum type)
        {
            return type == UWTile.TileTypeEnum.slope_n || type == UWTile.TileTypeEnum.slope_s
                || type == UWTile.TileTypeEnum.slope_e || type == UWTile.TileTypeEnum.slope_w;
        }

        /// <summary>
        /// a_delete object trap: removes ONE object from the world. Which one is in the sp_link;
        /// the tile in quality and owner of the trap (not of the trigger).
        ///
        /// It forms the second half of a secret passage: first the terrain trap opens the
        /// tile behind, then this one removes the fake wall. On level 3 its
        /// sp_link points exactly at the fake wall object on 48/55.
        /// </summary>
        private bool FireDeleteObjectTrap(UWObject trap, IUWTrapHost host)
        {
            UWObject? victim = UWObjectMechanics.GetLinkedObject(trap, Level(host).Masterlist);

            return victim != null && host.World.Objects.Remove(victim);
        }

        /// <summary>The first door object of a tile, or null.</summary>
        public static UWObject? FindDoorInTile(int tileX, int tileY, UWLevel? level)
        {
            UWTile? tile = level?.GetTile(tileX, tileY);

            if (tile == null)
                return null;

            foreach (UWObject candidate in tile.ObjectsInTile)
            {
                if (candidate != null && candidate.GetCategory() == UWObject.ObjectCategoryEnum.Doors)
                    return candidate;
            }

            return null;
        }

        /// <summary>a_door trap: opens, closes or toggles the door on the TRIGGER'S
        /// TARGET TILE - per uw-formats.txt the coordinates are on the trigger, not
        /// on the trap. "quality" determines the action (1 open, 2 close, 3 toggle; any other value
        /// moves nothing - TRAP_DOOR, UnderworldExhumed TRIGGER.C).
        ///
        /// THE RULE is UWLevelDoor.AnswerTrap. On a door at rest the lock is replaced
        /// first, then the leaf acts by the trap's quality; on a door in motion (an animation
        /// object) the lock stays and only a swing against the trap's wish is turned round.
        /// The door and its lock are the world's (IUWWorld.Doors).
        ///
        /// THE LOCK IS REPLACED, NOT TOGGLED (DoorTrap_loc_8F8DD labels 943 to 9F5): an a_lock on the
        /// door is taken off and freed, then a copy of the template the trap links to is put on, if
        /// there is one - the same lock however often it fires, so a repeated close trap does not
        /// turn into locked, unlocked, locked. On level 1 all four traps chained like this point to
        /// an a_lock (271).
        ///
        /// A DOOR IN MOTION: the byte-exact decompilation (UnderworldExhumed TRIGGER.C, TRAP_DOOR)
        /// has a second branch for the moving door 0x1CF (an animation object). It calls CloseDoor only on a
        /// door that is opening, so a close trap leaves a closing door alone and the close trap before Drog's grate
        /// (level 1, 15/33) does not turn the grate round while it comes down.</summary>
        private void FireDoorTrap(UWObject trigger, UWObject trap, IUWTrapHost host)
        {
            (int tileX, int tileY) = UWObjectMechanics.GetTriggerTargetTile(trigger);

            UWObject? doorData = FindDoorInTile(tileX, tileY, host.World.Level);

            if (doorData == null)
                return;

            // A lock template only without the quantity bit (uw1 event/TRIGGER.C:353; the old lock goes
            // either way; latent, as the second game has it).
            UWObject? lockTemplate = !trap.HasQuantity ? UWObjectMechanics.GetLinkedObject(trap, Level(host).Masterlist) : null;
            UWLevelDoor? door = host.World.Doors.Find(doorData);

            if (door == null)
                return;

            UWLevelDoor.TrapOutcome outcome = door.AnswerTrap(trap.Quality);

            // Whether the lock is swapped at all is the game's (IUWTrapVariant; the first game: always).
            if (outcome.ReplaceLock && host.World.Session.Game.Traps.SwapsLock(trap.Owner))
                door.ReplaceLock(lockTemplate);

            // OpenDoor(CharacterThatTriggeredTrap, door): whoever set the chain off opens it.
            if (outcome.Toggle)
                door.Toggle(host.Firing.Opener);
        }
    }
}
