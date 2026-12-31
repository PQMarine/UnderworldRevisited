#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Using an item on the character itself - what takes effect immediately on the click
    /// instead of waiting for a target: eating and drinking, the mushroom, potions and spell
    /// scrolls, the wand with its charges, light sources, leeches, incense, and the hand-offs
    /// to bedroll, instruments, seed and fishing pole. The lines, the night and the instrument go through the
    /// session's use port, the spells through its casting; where a used-up piece leaves from comes with the use
    /// (UWUsedFrom).
    /// </summary>
    public sealed class UWItemUse
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ItemUse).</summary>
        public UWItemUse(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The front end's port; null without one (the rules run, nothing is shown).</summary>
        private IUWUsePort? Port => _session.Ports.Use;

        // String block 1, our numbering.

        /// <summary>"You quaff the potion in one gulp."</summary>
        private const int QuaffMessage = 241;

        /// <summary>Message when a wand breaks.</summary>
        private const int WandCracksMessage = 126;

        /// <summary>Message when all four hand slots are occupied.</summary>

        /// <summary>"That light is already used up." (block 1).</summary>

        /// <summary>"The leeches remove the poison as well as some of your skin and blood."</summary>
        private const int LeechesRemovePoisonMessage = 225;

        /// <summary>"You can only use those individually.  Take one from this group if you wish
        /// to use it." - a STACK is not eaten, see TryEat.</summary>
        private const int OnlyIndividuallyMessage = 120;

        /// <summary>The red and the green potion go their own way, with their spell (see
        /// UseSpellItemUp). The ale is a drink (see EatLikeOriginal).</summary>
        private const int FirstPotionKind = 0xB;

        private const int LastPotionKind = 0xC;

        /// <summary>some_leeches (0x125).</summary>
        public const int LeechObjectId = 0x125;


        /// <summary>a_block of burning incense (277) - see BurnIncense.</summary>
        public const int BurningIncenseObjectId = 277;

        /// <summary>What is left of the block afterwards: a pile of debris.</summary>
        private const int IncenseRemainsObjectId = 213;

        /// <summary>The three visions are cutscenes 11 to 13 (files CS013 to CS015, the numbers in
        /// the file names are octal).</summary>
        private const int FirstIncenseCutscene = 0x0B;

        private const int IncenseVisionCount = 3;

        /// <summary>The object number of a broken wand rises by this much.</summary>
        private const int BrokenWandOffset = 4;

        /// <summary>The four whole wands (0x98-0x9B); the next four are the broken ones.</summary>
        private const int FirstWandObjectId = 0x98;

        private const int LastWandObjectId = 0x9B;

        /// <summary>An empty charge rolls RNG * 10 / 0x8000, 0 to 9, and fails below 4 - twice,
        /// see TryCastFromItem.</summary>
        private const int EmptyChargeRollRange = 10;

        private const int EmptyChargeFailBelow = 4;

        /// <summary>The bedroll.</summary>
        public const int BedrollObjectId = UWSleepRules.BedrollObjectId;

        /// <summary>The silver seed.</summary>
        public const int SilverSeedObjectId = UWObjectIds.SilverSeed;

        /// <summary>The fishing pole.</summary>
        public const int FishingPoleObjectId = 0x12B;

        public const int MandolinObjectId = 0x123;

        public const int FluteObjectId = 0x124;

        /// <summary>The mandolin and the flute, both games.</summary>
        public static bool IsInstrument(int objectId)
        {
            return objectId == MandolinObjectId || objectId == FluteObjectId;
        }

        /// <summary>Which rune spell the item casts, or -1.</summary>
        public int SpellIndexOf(UWObject item, DataImport? data)
        {
            if (item == null || data == null || data.Session.PlayerState.Record.FileUw1 == null)
                return -1;

            int charges;

            return _session.ObjectMechanics.GetObjectSpellIndex(item, out charges);
        }

        /// <summary>What an item casts: a rune spell by its number, or a spell only items carry
        /// by its classes (UWItemSpellRules) - or nothing.</summary>
        public struct ItemSpell
        {
            public int RuneSpell;

            public int MajorClass;

            public int MinorClass;

            public bool Exists => RuneSpell >= 0 || MajorClass >= 0;
        }

        public ItemSpell SpellOf(UWObject item, DataImport? data)
        {
            ItemSpell spell = new ItemSpell { RuneSpell = SpellIndexOf(item, data), MajorClass = -1 };

            if (spell.RuneSpell < 0 && item != null && data != null && data.Session.PlayerState.Record.FileUw1 != null)
            {
                _session.ObjectMechanics.TryGetItemClassSpell(item, out spell.MajorClass, out spell.MinorClass);
            }

            return spell;
        }

        /// <summary>Casts what SpellOf found; false if there is nothing to cast.</summary>
        private bool Cast(ItemSpell spell)
        {
            if (spell.RuneSpell >= 0)
                return _session.Casting.CastFromObject(spell.RuneSpell);

            return spell.MajorClass >= 0 && _session.Casting.CastByClass(spell.MajorClass, spell.MinorClass);
        }

        /// <summary>The red and the green potion - "You quaff the potion in one gulp." and their
        /// spell. The ale is not one; the original drinks it (see EatLikeOriginal).
        /// </summary>
        public static bool IsPotion(UWObject item)
        {
            if (item == null || item.GetCategory() != UWObject.ObjectCategoryEnum.Comestibles)
                return false;

            int kind = item.ID & 0xF;

            return kind >= FirstPotionKind && kind <= LastPotionKind;
        }

        /// <summary>A spell scroll: a scroll that is enchanted. An unenchanted one
        /// carries a text and is read (see UWLookService.TryReadBook).</summary>
        public static bool IsSpellScroll(UWObject item)
        {
            return item != null && item.IsEnchanted
                && item.GetCategory() == UWObject.ObjectCategoryEnum.BooksAndScrolls;
        }

        /// <summary>
        /// EATING, as the original does it when something is dropped on the head of the
        /// paperdoll (MaybeContainerLogic_ovr121_B4B calls Eat_seg040_F0E for slot 0).
        ///
        /// IT IS NOT THE ORDINARY USE PATH, and the leeches show it: used, they bite and suck
        /// the poison out (message 225); dropped on the head they are EATEN, with message 230
        /// ("You manage to finish eating the leeches.  Barely.") and without any of their
        /// effect. The bite stays away.
        ///
        /// What is handled: the leeches, a potion (which goes down in one gulp, as when used),
        /// and everything of the comestibles - food, drink, the mushroom and the wine bottle
        /// that cannot be opened. Anything else is not eaten, and the caller lets the drop fall
        /// through into the slot, so a helmet still goes onto the head.
        /// </summary>
        public bool TryEat(UWObject item, DataImport? data, UWPlayerVitals? vitals, UWInventoryModel? inventory, UWUsedFrom from)
        {
            // A STACK IS NOT EATEN. The original says so before it looks at what the thing is
            // (Eat_seg040_F0E, the branch with string 120): "You can only use those
            // individually.  Take one from this group if you wish to use it." A single piece
            // taken off the stack is eaten, or refused with "You are too full to eat that
            // now.".
            if (item.IsStack)
            {
                Say(OnlyIndividuallyMessage);

                return true;
            }

            return EatLikeOriginal(item, data, vitals, inventory, from);
        }

        /// <summary>Everything that takes effect immediately on click instead of waiting for a target.
        /// Returns whether the click was handled.</summary>
        public bool TryUseImmediately(UWObject item, DataImport? data, UWPlayerVitals? vitals,
            UWInventoryModel? inventory, UWUsedFrom from)
        {
            return UseTable.TryUse(new UWItemUseTable.Use(item, data, vitals, inventory, from));
        }

        private UWItemUseTable? _useTable;

        /// <summary>
        /// The rows of TryUseImmediately in their order of precedence (UWItemUseTable).
        /// Read-only for the dispatch-coverage check.
        /// </summary>
        public UWItemUseTable UseTable => _useTable ?? (_useTable = BuildUseTable());

        private UWItemUseTable BuildUseTable()
        {
            UWItemUseTable table = new UWItemUseTable()

                // POTION AND SPELL SCROLL COME BEFORE THE WAND PATH. Both carry their spell just like
                // a wand, but have no charges: they are gone after the single use.
                // Without this row they would run into the wand's charge accounting and stay in the
                // backpack.
                //
                // The reference decides the same way for a scroll: if it is enchanted, the spell is cast
                // and the scroll consumed, otherwise it is read (readable.Use, uw1 branch). Our
                // UWLookService.TryReadBook already has the read branch, it bails out for enchanted scrolls.
                .Add("potion or spell scroll",
                    use => IsPotion(use.Item) || IsSpellScroll(use.Item),
                    use => UseSpellItemUp(use.Item, use.Data, use.Vitals, use.Inventory, use.From))

                // FOOD GOES TO THE EATING ROUTINE BY ITS CLASS, before the wand path: an enchanted ale
                // is drunk and casts its spell at the end (ObjectUse's food case calls Eat_seg040_F0E,
                // which calls CastSpellFromObject_seg040_1F04). The wand path would cast it and
                // keep the bottle.
                .Add("food",
                    use => use.Item.GetCategory() == UWObject.ObjectCategoryEnum.Comestibles || IsEatenOnUse(use.Item.ID),
                    use => EatLikeOriginal(use.Item, use.Data, use.Vitals, use.Inventory, use.From))

                // A WAND OR ANOTHER CHARGED ITEM casts its spell (TryCastFromItem); when the spell
                // cannot be cast, the rows below still get the item, as the "||" before them did.
                .Add("charged item",
                    use => SpellOf(use.Item, use.Data).Exists,
                    use => TryCastFromItem(use.Item, use.Data, use.Inventory),
                    true)

                // THE BEDROLL IS USED FROM THE BACKPACK, not from the ground - that is why it is
                // here and not with the world objects; it stays in the pack.
                .Add("bedroll",
                    use => use.Item.ID == BedrollObjectId,
                    use => Sleep())

                // Mandolin and flute are played - also only from the backpack (see
                // UWInstrumentPlayer).
                .Add("instrument",
                    use => IsInstrument(use.Item.ID),
                    use => Port != null && Port.UseTool(use.Item))

                // The silver seed is planted ahead of the player (UWSilverTreeRules); used up when it
                // grows or vanishes on level 9, kept when it finds no soil.
                .Add("silver seed",
                    use => use.Item.ID == SilverSeedObjectId,
                    use =>
                    {
                        if (PlantSeed())
                            UseUp(use.Item, use.Inventory, use.From);

                        return true;
                    })

                // Leeches: they bite (2d8, never below 3 hit points) and suck the poison out with it
                // (the reference: leech.use). Only from the pack, not from the
                // ground.
                .Add("leeches",
                    use => use.Item.ID == LeechObjectId,
                    use => UseLeeches(use.Item, use.Vitals, use.Inventory, use.From))

                // Burning incense brings a vision (see BurnIncense).
                .Add("burning incense",
                    use => use.Item.ID == BurningIncenseObjectId,
                    use => BurnIncense(use.Item, use.Data, use.Inventory))

                // Bronus' book explodes when opened (see UWExplodingBook).
                .Add("exploding book",
                    use => use.Item.ID == UWExplodingBook.BookObjectId,
                    use => _session.ExplodingBook.Open(use.Item, use.Inventory, use.From))

                // The fishing pole fishes in the water ahead (UWFishingRules); it is never used up.
                .Add("fishing pole",
                    use => use.Item.ID == FishingPoleObjectId,
                    use => Fish(use.Vitals, use.Inventory))

                // A LIGHT SOURCE is picked up and from then on shines along; how brightly is given by
                // the light table from OBJECTS.DAT. Burning down is handled by the inventory model.
                .Add("light source",
                    use => use.Item.GetCategory() == UWObject.ObjectCategoryEnum.LightSources,
                    use => _session.Use.ToggleLight(use.Item));

            table.Seal();

            return table;
        }

        /// <summary>The used piece is used up - one of a stack - from where the use took it.</summary>
        internal void UseUp(UWObject item, UWInventoryModel? inventory, UWUsedFrom from)
        {
            switch (from)
            {
                case UWUsedFrom.Pack:
                    if (item.TryTakeOne())
                        inventory?.NotifyChanged();
                    else
                        inventory?.RemoveItem(item);

                    break;

                case UWUsedFrom.Pointer:
                    if (!item.TryTakeOne())
                        inventory?.TakeCursorItem();

                    break;

                case UWUsedFrom.ClickedSlot:
                    Port?.UseUpClicked(item);
                    break;
            }
        }

        private void Say(int generalString)
        {
            _session.Presentation.AddGeneralMessage(generalString);
        }

        private void SayLine(string line)
        {
            _session.Presentation.AddMessage(line);
        }

        /// <summary>The bedroll's night; the bedroll stays in the pack.</summary>
        private bool Sleep()
        {
            _session.Sleep.Night(false, true, false);

            return true;
        }

        /// <summary>The silver seed planted ahead (UWSilverTreeRules.Plant), its line in any case; true when it is used
        /// up.</summary>
        private bool PlantSeed()
        {
            IUWWorld? world = _session.World.LevelWorld;

            if (world == null)
                return false;

            UWSilverTreeRules.PlantOutcome outcome = _session.SilverTreeRules.Plant(world, _session.World.BuiltPlacement);

            Say(UWSilverTreeRules.MessageOf(outcome));

            return UWSilverTreeRules.UsesUp(outcome);
        }

        /// <summary>The cast of the pole (UWFishingRules.Cast): the fish goes to the pointer, as place_new puts it, else into
        /// the pack, else to the feet (IUWWorldObjects.GiveToHand), then the line. The pole is used even when there is nothing
        /// to fish.</summary>
        private bool Fish(UWPlayerVitals? vitals, UWInventoryModel? inventory)
        {
            IUWWorld? world = _session.World.LevelWorld;

            if (world == null || world.Level == null)
                return true;

            UWFishingRules.CastOutcome outcome = _session.FishingRules.Cast(world.Level, inventory,
                vitals != null ? vitals.Skills.GetSkill(UWSkill.Track) : 0, out UWObject? fish);

            if (fish != null)
                world.Objects.GiveToHand(fish, false);

            Say(UWFishingRules.GeneralLineUw1(outcome));

            return true;
        }

        /// <summary>
        /// Drink a potion or read a spell scroll (reference: potion.QuaffPotion and
        /// readable.Use).
        ///
        /// THE POTION IS ONLY THE SHELL. Its effect hangs on it as a separate spell object,
        /// just like with a wand - so it is looked up the same way
        /// (SpellIndexOf). Unlike the wand it has no charges: it is cast and
        /// gone.
        ///
        /// A DAMAGE TRAP in the chain is set off as well, spell or not - that is the poisoned
        /// potion (the reference looked for it only without a spell). Its quality is the base damage, its
        /// owner field says whether it is poison. It is only searched if the potion is not a stack:
        /// on a stack the same field carries the quantity.
        /// </summary>
        private bool UseSpellItemUp(UWObject item, DataImport? data, UWPlayerVitals? vitals, UWInventoryModel? inventory,
            UWUsedFrom from)
        {
            // The message belongs to drinking. A scroll is read without a word.
            if (IsPotion(item))
                Say(QuaffMessage);

            ItemSpell spell = SpellOf(item, data);

            // BOTH WAIT FOR THE WANDS' PAUSE: while it runs, the refusal sound, no spell - and the
            // potion or scroll is gone all the same. The potion because Eat_seg040_F0E ends in
            // CastSpellFromObject with the pause; the scroll because
            // UseReadable_seg040_352B_19A8 sends an enchanted scroll carried in
            // the pack there with the pause as well and clears it afterwards whatever the cast
            // did.
            // THE SPELL AND THE TRAP BOTH, not one or the other: UseFood (UnderworldExhumed
            // obj/USEITEMS.C) calls checkSpell and then checkTrap for every potion,
            // UseBook checkTrap and then checkSpell for an enchanted scroll. No potion carrying
            // both is known.
            bool potion = IsPotion(item);

            if (!potion)
                ApplyPotionTrap(item, data, vitals);

            if (spell.Exists)
                CastWithPause(spell);

            if (potion)
                ApplyPotionTrap(item, data, vitals);

            UseUp(item, inventory, from);

            return true;
        }

        /// <summary>The damage trap of a poisoned potion - see UseSpellItemUp. Its poison is
        /// resisted as a trap's is, by the immunities worn at the moment (UWTrapRules.PlayerResistsPoison).</summary>
        private void ApplyPotionTrap(UWObject item, DataImport? data, UWPlayerVitals? vitals)
        {
            if (data == null || data.Session.PlayerState.Record.FileUw1 == null || vitals == null)
                return;

            UWObject? trap = UWObjectMechanics.FindDamageTrapInChain(item);

            if (trap == null)
                return;

            if (trap.Owner > 0)
            {
                if (!_session.TrapRules.PlayerResistsPoison(_session.PlayerState.Host?.DamageTypeProof ?? 0))
                    vitals.ApplyPoison(trap.Quality);
            }
            else
                _session.DamagePipeline.Apply(vitals, UWDamageRequest.PotionTrap(trap.Quality));
        }

        /// <summary>UseObj's checkSpell after a carried container was used (uw1 obj/USEITEMS.C:172-174): its
        /// spell is cast as a wand's, with the same wait and charge; the thing itself is not used up. False without a
        /// spell.</summary>
        public bool TryCastCarriedSpell(UWObject item)
        {
            return TryCastFromItem(item, _session.World.Data, _session.PlayerState.Inventory);
        }

        /// <summary>
        /// Casts the spell of a wand or another charged item.
        ///
        /// After a use the wand is briefly dead. The click still counts as handled,
        /// otherwise it would run into use mode. UW.EXE CastSpellFromObject_seg040_1F04: too
        /// soon after the last use it plays sound 0x15 at the avatar and casts nothing, and no
        /// charge is spent.
        ///
        /// THE CHARGES AND THE EMPTY WAND (WandUsage_seg040_E21,
        /// GetItemEnchantment_seg040_352B_257C, MagicChargeUpdate_seg040_352B_2723): a charged
        /// spell object casts and loses one charge. At ZERO two rolls of 0 to 9 decide, each
        /// failing below 4: the first, before anything, makes the enchantment not found at all -
        /// nothing happens, no sound, no pause; the second, after the cast, takes the spell object
        /// off the wand, and a wand without it cracks. So an empty wand does nothing 40 % of the
        /// time, casts and holds 36 %, casts and breaks 24 %.
        ///
        /// Breaking does NOT mean removing: the object number rises by four, 152 to 155 become
        /// 156 to 159, "a broken wand" in string block 4. Only a wand cracks; another item that
        /// loses its spell object simply keeps no magic.
        /// </summary>
        private bool TryCastFromItem(UWObject item, DataImport? data, UWInventoryModel? inventory)
        {
            ItemSpell spell = SpellOf(item, data);

            if (!spell.Exists)
                return false;

            UWObject? spellObject = _session.ObjectMechanics.FindSpellObject(item);
            bool empty = spellObject != null && spellObject != item && spellObject.Quality <= 0;

            // The first roll: the empty enchantment is not found - the click does nothing at all.
            if (empty && _session.Random.Next(EmptyChargeRollRange) < EmptyChargeFailBelow)
                return true;

            if (RefusedByPause())
                return true;

            // Do NOT fire immediately: on the click the pointer is over the inventory, not in the
            // view window. A projectile therefore waits for the target click as with rune casting -
            // exactly as the original does it.
            if (!Cast(spell))
                return false;

            _session.ThingSpellWait.Start();

            if (spellObject != null && spellObject != item)
            {
                // The spell has already been cast at this point - in the original even the
                // use on which the wand breaks still triggers it.
                if (empty)
                {
                    // The second roll: the spell object leaves the item.
                    if (_session.Random.Next(EmptyChargeRollRange) < EmptyChargeFailBelow)
                    {
                        // Its four tenths of a stone stay in the carried load, as MagicChargeUpdate never passes the
                        // inventory removal.
                        item.Contents.Remove(spellObject);

                        if (inventory != null)
                            inventory.KeepWeightOf(spellObject);

                        if (item.ID >= FirstWandObjectId && item.ID <= LastWandObjectId)
                        {
                            UWObjectMechanics.SetObjectId(item, item.ID + BrokenWandOffset, data?.GameData.Textures);

                            Say(WandCracksMessage);
                        }
                    }
                }
                else
                    spellObject.Quality = (ushort)(spellObject.Quality - 1);

                if (inventory != null)
                    inventory.NotifyChanged();
            }

            return true;
        }

        /// <summary>
        /// The leeches (UnderworldExhumed USEITEMS.C UseMagic): the poison is cleared, then they
        /// bite as a backfire of two dice - 2d8, nothing at three hit points or less, otherwise at
        /// least three left, and the view flashes only when they bit -, they are used up and the
        /// line "The leeches remove the poison ..." comes EVERY time, poisoned or not.
        /// </summary>
        private bool UseLeeches(UWObject item, UWPlayerVitals? vitals, UWInventoryModel? inventory, UWUsedFrom from)
        {
            if (vitals == null)
                return false;

            vitals.CurePoison();

            // The bite and its flash: the damage pipeline's (UWDamageRequest.Leeches).
            _session.DamagePipeline.Apply(vitals, UWDamageRequest.Leeches());

            UseUp(item, inventory, from);

            Say(LeechesRemovePoisonMessage);

            return true;
        }

        /// <summary>
        /// Burning incense: its smoke brings a vision (the reference: incense.Use).
        /// The first three uses show the three visions in order, after that it is a
        /// roll among them. How many have been seen is kept in the savegame (UWPlayerRecordUw1.
        /// IncenseCounter). The block itself burns down to debris either way.
        ///
        /// Wizard Rodrick tells the trick himself in his conversation: "Simply pass a block of
        /// incense over a torch to produce the smoke which, when inhaled, will cause one to dream."
        ///
        /// FROM THE WORLD TOO (UseUnique's incense case does not ask how; UnderworldExhumed
        /// obj/USEITEMS.C): the block on the floor brings the same vision and
        /// becomes debris where it lies - inventory null; the caller redraws it
        /// (UWUseBranch.Incense).
        /// </summary>
        public bool BurnIncense(UWObject item, DataImport? data, UWInventoryModel? inventory)
        {
            UWPlayerRecordUw1? player = data != null ? data.Session.PlayerState.Record.FileUw1 : null;

            int vision = _session.Random.Next(IncenseVisionCount);

            if (player != null && player.IncenseCounter < IncenseVisionCount)
            {
                player.IncenseCounter++;
                vision = IncenseVisionCount - player.IncenseCounter;
            }

            // The block is used up whether or not the cutscene can play.
            UWObjectMechanics.SetObjectId(item, IncenseRemainsObjectId, data != null ? data.GameData.Textures : null);

            if (inventory != null)
                inventory.NotifyChanged();

            _session.World.LevelWorld?.Presentation?.PlayCutscene(FirstIncenseCutscene + vision);

            // Each vision shows two letters of INSAHN (GitHub issue 19).
            _session.Knowledge.SawCutscene(FirstIncenseCutscene + vision);

            return true;
        }

        /// <summary>
        /// EATING AND DRINKING, as the original's one routine does it (Eat_seg040_F0E):
        /// the head drop, the use of food from the pack, and the use of the plants,
        /// the dead rotworm and the wormy stew all land there.
        ///
        /// THE NUTRITION comes from the OBJECTS.DAT table for the sixteen comestibles 0xB0-0xBF
        /// (a signed byte: meat 64, fish 48, apple 6, mushroom 0, toadstool 6, ale -3, the two
        /// potions -127, water -1, port -8, wine 0); five other things carry their own value and
        /// line: the thorny plant 4 (237), the plain plant 0x17 (234), the rotworm 4 (235), the
        /// stew 0x40 (236). A few only have a line: the leeches (230), the candle (231) - eaten,
        /// but no food. Anything else is not eaten at all.
        ///
        /// POSITIVE: ChangeHunger - if it will not fit, "You are too full to eat that now." and
        /// the piece stays. Then the thing's own line, or for plain food "That ... tasted ...".
        /// The toadstool poisons after that.
        ///
        /// ZERO OR NEGATIVE: the line (the mushroom's, "The water refreshes you.", "You drink the
        /// port.", "You drink the dark ale."), and between -2 and -126 the drink makes drunk -
        /// port and ale, not water, and not the potions, which only carry their spell.
        ///
        /// The steps are UWEating.Eat's, one routine with the second game's; the taste roll
        /// is the original's rand() * 20 / 0x8000.
        /// </summary>
        private bool EatLikeOriginal(UWObject item, DataImport? data, UWPlayerVitals? vitals, UWInventoryModel? inventory,
            UWUsedFrom from)
        {
            if (vitals == null || data == null)
                return false;

            // The two potions keep their path: their line, then their spell or trap.
            if (IsPotion(item))
                return UseSpellItemUp(item, data, vitals, inventory, from);

            // Read before the piece is consumed - see CastWithPause.
            ItemSpell spell = SpellOf(item, data);

            // The meal itself is both games' routine (UWEating), with the first game's rows.
            UWEating.OutcomeEnum outcome = _session.Eating.Eat(item, data, vitals, UWFoodTable.Uw1,
                Say, SayLine, () => _session.Sleep.PassOut(), null);

            if (outcome == UWEating.OutcomeEnum.NotFood)
                return false;

            // UseFood's end (uw1 obj/USEITEMS.C): the spell, then the piece used up - after the drink, as there.
            if (outcome == UWEating.OutcomeEnum.Eaten)
            {
                CastWithPause(spell);
                UseUp(item, inventory, from);
            }

            return true;
        }

        /// <summary>
        /// WHAT WAS EATEN MAY CARRY A SPELL (CastSpellFromObject_seg040_1F04 at the end of Eat):
        /// an enchanted piece in the spell form (flag bit 2) casts it - the one
        /// such piece in the game is the ale on level 1 at 2/23 with Lesser Heal. It shares the
        /// wands' pause: while it runs, the refusal sound and no spell, and the piece is gone all
        /// the same. The enchantment form without that bit (the loaf on level 8 at 7/5) casts
        /// nothing. Potions and spell scrolls take the
        /// same way (UseSpellItemUp).
        /// </summary>
        private void CastWithPause(ItemSpell spell)
        {
            if (spell.Exists && !RefusedByPause() && Cast(spell))
                _session.ThingSpellWait.Start();
        }

        /// <summary>After a spell from a wand, a potion or a scroll the next waits 0x2FD clock ticks, just under three
        /// seconds, whatever thing it comes from (UWThingSpellWait): the refusal's sound 0x15, and true while it runs. A rune
        /// spell is exempt.</summary>
        private bool RefusedByPause()
        {
            if (!_session.ThingSpellWait.IsWaiting)
                return false;

            Port?.PlaySoundAt(UWSoundEffectId.MagicItemRefused, null);

            return true;
        }

        /// <summary>The four things outside the comestibles that are eaten when USED from the
        /// pack (seg040_352B_919 for rotworm and plants, the class 4/1 use for the stew) - the rows
        /// of UWFoodTable with their own nutrition.</summary>
        public static bool IsEatenOnUse(int objectId)
        {
            return UWFoodTable.IsEatenOnUse(objectId);
        }

        /// <summary>
        /// Lights a light source.
        ///
        /// ONE from the stack is lit: it turns into its burning counterpart
        /// (object number plus four) and moves into one of the four hand slots. Only there may
        /// a burning one lie, and so it cannot be stacked onto an unlit one either.
        /// If all four are occupied, nothing is lit and "Your hands are full."
        /// is reported.
        ///
        /// An already burning source is put out and stays where it is - whether a click puts it
        /// out in the original has not been checked.
        /// </summary>
        public bool ToggleLight(UWObject item, DataImport? data, UWInventoryModel? inventory, System.Action<int> say, System.Action? lit = null)
        {
            if (inventory == null)
                return true;

            UWTextures? textures = data != null ? data.GameData.Textures : null;

            // A burning one is put out: it turns back into its unlit
            // counterpart and stays where it is.
            if (UWObjectMechanics.Extinguish(item, textures))
            {
                inventory.ApplyCarriedLight();
                inventory.NotifyChanged();

                return true;
            }

            if (!UWObjectMechanics.IsUnlitLight(item.ID))
                return true;

            // A BURNED-OUT ONE (quality zero, as burning down leaves it) does not light again:
            // "That light is already used up." (LightUsage_seg040_C86, before any slot is looked at).
            // The quality that counts as used up is the game's (IUWObjectVariant).
            IUWObjectVariant objects = _session.Game.Objects;
            UWObjectFacts objectFacts = _session.Game.Facts.Objects;

            if (objects.LightUsedUp(item.Quality))
            {
                say(objectFacts.LightUsedUpString);

                return true;
            }

            // If it is already in the hand and not a stack, it is lit IN PLACE
            // - then no free slot is needed. A
            // stack still goes the way below, so that only one of them burns.
            if (inventory.IsInHandSlot(item) && (!item.HasQuantity || item.Quantity <= 1))
            {
                UWObjectMechanics.SetObjectId(item, item.ID + UWObjectMechanics.LitLightOffset, textures);

                inventory.ApplyCarriedLight();
                inventory.NotifyChanged();
                lit?.Invoke();

                return true;
            }

            UWObject litItem = item.CloneWithQuantity(1);

            // ONE PIECE, COUNTED AS THE STACK WAS: with the quantity bit a count of one, without it
            // an empty field. A count of 1 with the bit cleared would read as a LINK to record 1,
            // and the save writer would hang whatever it found there into the light as contents.
            litItem.Quantity = (ushort)(litItem.HasQuantity ? 1 : 0);

            UWObjectMechanics.SetObjectId(litItem, item.ID + UWObjectMechanics.LitLightOffset, textures);

            if (!inventory.TryPlaceInFreeHandSlot(litItem))
            {
                say(objectFacts.HandsFullString);

                return true;
            }

            inventory.TryConsumeOne(item);

            // The BRIGHTEST burning light shines, not necessarily this one - a candle lit next to a
            // burning lantern must not dim the view (the rule lives in
            // UWInventoryModel.GetCarriedLightObjectId).
            inventory.ApplyCarriedLight();
            lit?.Invoke();

            return true;
        }
    }
}
