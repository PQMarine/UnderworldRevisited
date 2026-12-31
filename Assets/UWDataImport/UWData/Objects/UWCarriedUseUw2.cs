#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CARRIED BODIES: what UseObj's handlers do with how 1 when the
    /// session's dispatch (UWSessionUse.UseCarried) reaches them - UseFood, UseWand, UseBook (the map, the bit of a map, the
    /// read and the enchanted scroll), UseWatch and UseCrystal (uw2 obj/USEITEMS.C, obj/OBJUSE.C). The
    /// port shows what they open, their lines go through the session's presentation.
    /// </summary>
    public sealed class UWCarriedUseUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.CarriedUseUw2).</summary>
        public UWCarriedUseUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// The clock nextSpellTime is measured on: the session's cast clock (UWThingSpellWait.Clock), the
        /// original's game_clock at 256 units a second, standing while the game is paused.
        /// </summary>
        public int CastClock => (int)_session.ThingSpellWait.Clock;

        /// <summary>
        /// The meal (UseFood); once eaten, the
        /// dream plant outside the Void dreams the Void next night (uw2 obj/USEITEMS.C:294), then the spell in the meal or
        /// the potion with no wait before or after (nextSpellTime = 0), then its traps. The use from the
        /// pack and the drop on the head both come here.
        /// </summary>
        public UWEating.OutcomeEnum Eat(IUWUsePort port, UWObject food)
        {
            UWPlayerPolicyUw2? player = _session.PlayerState.PolicyUw2;

            if (player == null || player.Vitals == null || port == null)
                return UWEating.OutcomeEnum.NotFood;

            UWEating.OutcomeEnum outcome = _session.FoodUw2.Eat(food, _session.World.Data, player.Vitals, _session.Presentation.AddMessage, _session.Sleep.PassOut,
                sound => port.PlaySoundAt(sound, null));

            if (outcome != UWEating.OutcomeEnum.Eaten)
                return outcome;

            if (food.ID == UWVoidRulesUw2.DreamPlantId)
                _session.PlayerState.Record.FileUw2?.Void.EatDreamPlant(_session.Random.Next(UWOriginalRandom.Range));

            _session.CarriedSpellRulesUw2.ClearWait();
            AfterCast(port, _session.CarriedSpellRulesUw2.CheckSpell(food, CastClock, _session.Casting.CastOnPlayer));
            _session.CarriedSpellRulesUw2.ClearWait();
            _session.Use.CarriedTrap(food);

            return outcome;
        }

        /// <summary>UseFood from the pack: a single piece turns into what is left of it where it lies; one off a stack leaves
        /// that on the pointer.</summary>
        public void EatCarried(IUWUsePort port, UWObject food)
        {
            UWInventoryModel? inventory = _session.PlayerState.Inventory;
            int leftoverId = UWFoodUw2.LeftoverOf(food.ID);

            if (Eat(port, food) != UWEating.OutcomeEnum.Eaten || inventory == null)
                return;

            if (leftoverId > 0 && !food.IsStack)
            {
                food.ID = (ushort)leftoverId;
                Redraw(food);
                inventory.NotifyChanged();

                return;
            }

            if (food.TryTakeOne())
                inventory.NotifyChanged();
            else
                inventory.RemoveItem(food);

            if (leftoverId > 0 && inventory.CursorItem == null)
            {
                UWObject? left = _session.World.Data?.GameData.ObjectFactory.CreatePictured(leftoverId);

                if (left != null)
                {
                    Redraw(left);
                    inventory.PickUpToCursor(left);
                }
            }
        }

        /// <summary>UseWand from the pack: its traps (checkTrap with mode 4), the spell with the wait between
        /// casts, one charge, and the crack when the spell object is gone.</summary>
        public void UseWand(IUWUsePort port, UWObject wand)
        {
            UWPlayerPolicyUw2? player = _session.PlayerState.PolicyUw2;

            if (player == null || player.Vitals == null)
                return;

            _session.Use.CarriedTrap(wand);

            UWCarriedSpellRulesUw2.CastEnum cast = _session.CarriedSpellRulesUw2.UseWand(wand, CastClock, _session.Casting.CastOnPlayer,
                out bool cracked);

            AfterCast(port, cast);

            if (!cracked)
                return;

            _session.Presentation.AddGeneralMessage(UWCarriedSpellRulesUw2.WandCracksString);
            Redraw(wand);

            if (_session.PlayerState.Inventory != null)
                _session.PlayerState.Inventory.NotifyChanged();
        }

        /// <summary>UseBook from the pack (UWReadRulesUw2.Use): the text or the cutscene; an enchanted scroll fires its traps,
        /// casts its spell and is used up once cast (using_punt).</summary>
        public void Read(IUWUsePort port, UWObject book)
        {
            UWReadRulesUw2.Reading read = UWReadRulesUw2.Use(book, true);

            if (read.Kind != UWReadRulesUw2.ReadEnum.Spell)
            {
                ShowReading(port, book, read);

                return;
            }

            _session.Use.CarriedTrap(book);

            UWCarriedSpellRulesUw2.CastEnum cast = _session.CarriedSpellRulesUw2.CheckSpell(book, CastClock, _session.Casting.CastOnPlayer);

            AfterCast(port, cast);

            if (cast == UWCarriedSpellRulesUw2.CastEnum.Cast)
                _session.PlayerState.Inventory?.TryConsumeOne(book);
        }

        /// <summary>What a read or a look shows (UseBook, BookLook), and the quest its text sets.</summary>
        public void ShowReading(IUWUsePort? port, UWObject book, UWReadRulesUw2.Reading read)
        {
            if (read.SetsQuest)
                _session.PlayerState.Record.FileUw2?.SetQuest(UWReadRulesUw2.QuestOfText, 1);

            port?.ShowReading(book, read);
        }

        /// <summary>UseBook's map: "You unroll your map." and the map screen.</summary>
        public void OpenMap(IUWUsePort port)
        {
            _session.Presentation.AddGeneralMessage(UWReadRulesUw2.UnrollString + 1);
            port.OpenMap();
        }

        /// <summary>UseBook's bit of a map, which needs the map itself: the sections it still holds go to the map, after that
        /// it opens the map on the level it covers (UWAutomapStateUw2).</summary>
        public void UseMapScrap(IUWUsePort port, UWObject scrap)
        {
            UWInventoryModel? inventory = _session.PlayerState.Inventory;

            if (inventory == null || inventory.FindCarried(item => item.ID == UWReadRulesUw2.Map) == null)
            {
                _session.Presentation.AddGeneralMessage(UWReadRulesUw2.NoMapString + 1);

                return;
            }

            int sections = scrap.Quantity & UWReadRulesUw2.ScrapSectionsMask;

            if (sections == 0)
            {
                _session.PlayerState.Record.FileUw2?.Automap.OpenOnScrap(scrap.Owner);
                port.OpenMap();

                return;
            }

            UWSessionWorld world = _session.World;
            int scrapIndex = scrap.Quality + UWReadRulesUw2.ScrapFirstLevel - 1;
            int levelIndex = scrap.Owner - 1;
            UWLevel? level = world.Levels != null && levelIndex >= 0 && levelIndex < world.Levels.Count ? world.Levels[levelIndex] : null;
            byte[] scrapMap = world.Ark?.ReadBlock(UWLevArkFile.Uw2.AutomapBlock(scrapIndex)) ?? System.Array.Empty<byte>();

            scrap.Quantity = UWReadRulesUw2.ScrapCopiedLink;
            _session.Presentation.AddGeneralMessage(UWReadRulesUw2.ScrapCopiedString + 1);

            // A level never entered has no automap block yet (DATA\LEV.ARK holds none): the scrap makes its map, as
            // SaveAutoMapLevel's put_arc makes the block in the original.
            if (level != null)
                level.EnsureAutomap();

            if (level == null || level.AutomapTiles == null || scrapMap.Length != level.AutomapTiles.Length)
            {
                UWLog.Warning("[Map] A bit of a map for level " + scrap.Owner + " with page " + (scrapIndex + 1) + ", which holds no map.");

                return;
            }

            int experience = UWAutomapStateUw2.CopyScrap(scrapMap, world.GetMapNotes(scrapIndex), sections, scrap.Owner,
                level.AutomapTiles, world.GetMapNotes(levelIndex));

            if (_session.PlayerState.Vitals != null)
                _session.PlayerState.Vitals.Skills.ChangeExperience(experience, levelIndex + 1);
        }

        /// <summary>UseWatch: the time of day.</summary>
        public void UseWatch()
        {
            DataImport? data = _session.World.Data;

            _session.Presentation.AddMessage(_session.Texts.Block(1, UWReadRulesUw2.WatchString + 1, string.Empty)
                + UWReadRulesUw2.WatchTime(_session.PlayerState.Record.FileUw2?.GameClock ?? 0)
                + _session.Texts.Block(1, UWReadRulesUw2.FullStopString + 1, string.Empty));
        }

        /// <summary>UseCrystal: its signature.</summary>
        public void UseCrystal(UWObject crystal)
        {
            _session.Presentation.AddMessage(_session.Texts.Block(1, UWReadRulesUw2.CrystalString + 1, string.Empty)
                + UWReadRulesUw2.CrystalSignature(crystal.Quality));
        }

        /// <summary>UseMagic's leeches: the line when poisoned, the poison gone, backfire(2), used up.</summary>
        public void UseLeeches(UWObject leeches)
        {
            UWPlayerVitals? vitals = _session.PlayerState.PolicyUw2?.Vitals;

            if (vitals == null)
                return;

            if (vitals.Poison > 0)
                _session.Presentation.AddGeneralMessage(UWToolRulesUw2.LeechesString);

            vitals.CurePoison();
            _session.DamagePipeline.Apply(vitals, UWDamageRequest.Leeches());
            _session.PlayerState.Inventory?.TryConsumeOne(leeches);
        }

        /// <summary>
        /// go_fish (UWFishingRules.Cast): the water 0x0B eighths ahead of the player, the bite by the Track skill (one roll of
        /// 0 to 4 at most (Track + 7) / 8), the fish if it can be carried, onto the empty pointer (place_new; with the pointer
        /// busy the fish is lost, as there). The pole stays.
        /// </summary>
        public void Fish()
        {
            UWPlayerVitals? vitals = _session.PlayerState.PolicyUw2?.Vitals;
            UWInventoryModel? inventory = _session.PlayerState.Inventory;
            UWLevel? level = _session.World.LevelWorld?.Level;

            if (level == null || vitals == null || inventory == null)
                return;

            UWFishingRules.CastOutcome outcome = _session.FishingRules.Cast(level, inventory, vitals.Skills.GetSkill(UWSkill.Track),
                out UWObject? fish);

            _session.Presentation.AddGeneralMessage(UWFishingRules.LineUw2(outcome));

            if (fish != null && inventory.CursorItem == null)
                inventory.PickUpToCursor(fish);
        }

        /// <summary>After a cast from a carried thing: the refusal's sound and line.</summary>
        public void AfterCast(IUWUsePort port, UWCarriedSpellRulesUw2.CastEnum cast)
        {
            if (cast != UWCarriedSpellRulesUw2.CastEnum.NotReady)
                return;

            port.PlaySoundAt(UWCarriedSpellRulesUw2.NotReadySound, null);
            _session.Presentation.AddGeneralMessage(UWCarriedSpellRulesUw2.NotReadyString);
        }

        private void Redraw(UWObject obj)
        {
            if (_session.World.Data != null)
                UWObjectAppearance.Apply(obj, _session.World.Data.GameData.Textures, null);
        }
    }
}
