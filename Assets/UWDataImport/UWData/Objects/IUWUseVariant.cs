#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE THE TWO GAMES' USE IN THE WORLD PARTS: UseObj's dispatch is the same in both games (uw1 obj/USEITEMS.C:79,
    /// uw2 obj/OBJUSE.C:48, UWUseDispatch); its handlers' bodies differ - which thing of a class does what (UseMagic,
    /// UseUnique, UseRect's furniture and pictures), the lines, and how a wall control moves.
    /// </summary>
    public interface IUWUseVariant
    {
        /// <summary>UseMagic with how 0 (major 4, minor 2): what the thing does from the world.</summary>
        UWUseBranch Magic(int objectId);

        /// <summary>UseUnique with how 0 (major 4, minor 1).</summary>
        UWUseBranch Unique(int objectId);

        /// <summary>UseRect's minor 1, the furniture.</summary>
        UWUseBranch Furniture(UWObject obj);

        /// <summary>The slot of the level's texture list a bridge's flags name for its look (look_nothing(2, flags + 0x2F) in
        /// UW1: the floor textures from 48; flags + 0x3F in UW2: past TxmTerr's 64 entries into TxmID, the wall textures
        /// from 0).</summary>
        int BridgeTextureSlot(int flags);

        /// <summary>Major 6 (MAJOR_TRAP): the second game's flam and tym runes (UseRune); the first game has none.</summary>
        bool IsRune(int objectId);

        /// <summary>Major 7 class 0xA: the first game's silver tree, taken back as a seed (using_punt, no tail after).</summary>
        bool IsSilverTree(int objectId);

        /// <summary>The second game's UseReag (major 3, minor 2): a potion used from the world does nothing and ends UseObj
        /// without its tail.</summary>
        bool SkipsTail(int objectId);

        /// <summary>The fountain a use of obj reaches (itself, or under the animation standing over it) and its line:
        /// the game's lines and whether it casts its spell; -1 when obj reaches no fountain.</summary>
        int FountainLine(UWGameSession session, UWObject obj, List<UWObject?>? masterlist, out bool cast, out int major, out int minor);

        /// <summary>A lever, a switch picture or a button moves (UseRect's minor 2 classes 1 and 2, minor 3). True when its
        /// use trigger has fired with it (the second game's UWUseRulesUw2.UseWallControl); false leaves it to the tail.</summary>
        bool MoveWallControl(UWGameSession session, UWObject obj, IUWUsePort port);

        /// <summary>The automatic key used on a closed, locked door: UW1 unlocks as UseKeyOn's state change, UW2 through its
        /// lock rule with the unlock triggers (UWUseOn.UnlockDoorWithKeyUw2). True when it came unlocked.</summary>
        bool UnlockWithKey(UWGameSession session, UWObject key, UWDoorActor door);

        /// <summary>UseObj with how 1 for majors 3 and 4 and the minor 2 of major 2 (UWUseDispatch.ClassifyCarried): UseUtil,
        /// UseReag, UseUnique, UseMagic, UseBook, the second game's watch and crystal. tail cleared where the handler
        /// ends UseObj without it.</summary>
        UWCarriedBranch Carried(UWObject obj, ref bool tail);

        /// <summary>The game's body of a carried branch the session leaves to the game (food, the wand, the book, the map, the
        /// bedroll, the tools ...). False when nothing of its own happened.</summary>
        bool UseCarried(UWGameSession session, IUWUsePort port, UWObject obj, UWCarriedBranch branch);

        /// <summary>checkSpell with how 0, the last step of UseObj in the world: the thing's own spell, cast as the game casts
        /// it.</summary>
        void CheckSpell(UWGameSession session, UWObject obj);

        /// <summary>checkSpell with how 1 after a carried use: the thing's own spell, cast as the game casts it; true when it
        /// was cast (a ring's spell on use).</summary>
        bool CheckCarriedSpell(UWGameSession session, IUWUsePort port, UWObject obj);

        /// <summary>ObjectActor(target, 1, other): the waiting thing's second half on its target, in the world (in reach) or
        /// carried (UWUseOn).</summary>
        void ActOn(UWGameSession session, IUWUsePort port, UWObject obj, UWObject target, bool carried);
    }

    /// <summary>
    /// The use facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWUseVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWUseFacts
    {
        public UWUseFacts(int unableToUseString, int lightsOnlyEquippedString, int bridgeString, bool bedSleeps, bool barrelOwnerCounts,
            bool dumpCountsAsBadDeed, string lockedDoorText, int lockedDoorSound, int lightSound, int anvilCutscene)
        {
            UnableToUseString = unableToUseString;
            LightsOnlyEquippedString = lightsOnlyEquippedString;
            BridgeString = bridgeString;
            BedSleeps = bedSleeps;
            BarrelOwnerCounts = barrelOwnerCounts;
            DumpCountsAsBadDeed = dumpCountsAsBadDeed;
            LockedDoorText = lockedDoorText;
            LockedDoorSound = lockedDoorSound;
            LightSound = lightSound;
            AnvilCutscene = anvilCutscene;
        }

        /// <summary>player_3duse's "You are unable to use that from here." (block 1, our numbering).</summary>
        public int UnableToUseString { get; }

        /// <summary>UseLight with how 0: "Lights may only be used if equipped."</summary>
        public int LightsOnlyEquippedString { get; }

        /// <summary>RectLook's "You see a bridge." (UW1 0xAB, UW2 0xBA; ours one higher).</summary>
        public int BridgeString { get; }

        /// <summary>UseRect's minor 2 class 7: the second game's bed sleeps; the first game's is a picture like the others.</summary>
        public bool BedSleeps { get; }

        /// <summary>The second game's UseRect counts a barrel or chest against its owner once more (player_did_bad).</summary>
        public bool BarrelOwnerCounts { get; }

        /// <summary>After DumpTheBag's drop_link_chain: the second game's player_did_bad(owner) (uw2 USEITEMS.C:816), the
        /// first game nothing (uw1 USEITEMS.C:1198).</summary>
        public bool DumpCountsAsBadDeed { get; }

        /// <summary>The key of our own line for a locked door without a name.</summary>
        public string LockedDoorText { get; }

        /// <summary>After the locked line: the second game's play_effect(0x2D), the rattle (uw2 USEITEMS.C:894), the first
        /// game none, -1 (uw1 USEITEMS.C:966-973).</summary>
        public int LockedDoorSound { get; }

        /// <summary>After a light is lit: the second game's play_effect_here(0x20) (uw2 UseLight), the first game none, -1.</summary>
        public int LightSound { get; }

        /// <summary>The picture before the repair's attempt: the first game's CS404, the anvil (its control file holds four
        /// "chime" commands, the hammer strokes); the second game none, -1.</summary>
        public int AnvilCutscene { get; }
    }

    /// <summary>The first game's use in the world.</summary>
    public sealed class UWUseVariantUw1 : IUWUseVariant
    {
        /// <summary>String block 1: "Lights may only be used if equipped." (UseLight's 0x7B for a use from the world).</summary>
        public const int LightsOnlyEquipped = 0x7B + 1;

        /// <summary>player_3duse's 0xB9.</summary>

        /// <summary>The fountain casts, the glowing rock joins the carried one, the cauldron is empty (uw1 USEITEMS.C:860).</summary>
        public UWUseBranch Magic(int objectId)
        {
            switch (objectId)
            {
                case UWObjectMechanics.FountainObjectId:
                    return UWUseBranch.Fountain;

                case UWGlowingRockRules.GlowingRockId:
                    return UWUseBranch.GlowingRock;

                case UWObjectMechanics.CauldronObjectId:
                    return UWUseBranch.Cauldron;

                default:
                    return UWUseBranch.Nothing;
            }
        }

        /// <summary>Burning incense plays its vision and becomes debris (uw1 USEITEMS.C:470); the orb rock from the world
        /// strikes nothing, the exploding book and the stew wait for the pack.</summary>
        public UWUseBranch Unique(int objectId)
        {
            return objectId == UWItemUse.BurningIncenseObjectId ? UWUseBranch.Incense : UWUseBranch.Nothing;
        }
        /// <summary>floor_IDs[flags - 2]: the level's floor textures from slot 48.</summary>
        public int BridgeTextureSlot(int flags)
        {
            return FirstFloorSlot + flags - UWSessionLook.FirstTexturedBridgeFlags;
        }

        /// <summary>The first of the level's ten floor textures in its texture list (UWLevel.TextureInfos).</summary>
        private const int FirstFloorSlot = 48;

        /// <summary>The shrine takes the mantra; a barrel or chest not marked as a quantity is a container (uw1
        /// USEITEMS.C:987).</summary>
        public UWUseBranch Furniture(UWObject obj)
        {
            if (obj.ID == UWShrineRules.ShrineObjectId)
                return UWUseBranch.Shrine;

            return UWUseDispatch.IsBarrelOrChest(obj) ? UWUseBranch.BarrelOrChest : UWUseBranch.Nothing;
        }

        public bool IsRune(int objectId)
        {
            return false;
        }

        public bool IsSilverTree(int objectId)
        {
            return objectId == UWSilverTreeRules.TreeObjectId;
        }

        public bool SkipsTail(int objectId)
        {
            return false;
        }

        /// <summary>THE FOUNTAIN, Fountain_seg040_352B_1816: not every fountain heals - "The water refreshes you." and nothing
        /// else - and the one on level 1 not fully. The fountain, or the one its water (0x1C9) links to by contents or next
        /// (seg040_352B_2A0); its enchantment (UWObjectMechanics.TryGetEnchantmentClass) is cast on the user as a spell trap
        /// casts, the healing class's minor class deciding how much, and only the healing class (the original's spell 4) says
        /// "The waters of the fountain renew your strength."</summary>
        public int FountainLine(UWGameSession session, UWObject obj, List<UWObject?>? masterlist, out bool cast, out int major, out int minor)
        {
            cast = false;
            major = -1;
            minor = -1;

            UWObject? fountain = obj.ID == UWObjectMechanics.FountainWaterObjectId
                ? LinkedFountain(obj, masterlist) : obj;

            if (obj.ID != UWObjectMechanics.FountainObjectId && obj.ID != UWObjectMechanics.FountainWaterObjectId)
                return -1;

            if (fountain != null && session.ObjectMechanics.TryGetEnchantmentClass(fountain, out int enchantmentMajor, out int enchantmentMinor)
                && enchantmentMajor >= 0)
            {
                cast = true;
                major = enchantmentMajor;
                minor = enchantmentMinor;

                return enchantmentMajor == UWObjectMechanics.FountainHealMajorClass
                    ? UWObjectMechanics.FountainMessageIndex : UWObjectMechanics.FountainRefreshMessageIndex;
            }

            return UWObjectMechanics.FountainRefreshMessageIndex;
        }

        /// <summary>The fountain the water above it links to - its contents link, else the next one (seg040_352B_2A0).</summary>
        private static UWObject? LinkedFountain(UWObject water, List<UWObject?>? master)
        {
            if (water.Contents.Count > 0 && water.Contents[0].ID == UWObjectMechanics.FountainObjectId)
                return water.Contents[0];

            UWObject? next = master != null && water.Link > 0 && water.Link < master.Count ? master[water.Link] : null;

            return next != null && next.ID == UWObjectMechanics.FountainObjectId ? next : null;
        }

        /// <summary>The first game's button clicks (UWTrapRules.ClicksWhenUsed); its state moves with the use trigger in the
        /// tail (UWTrapRules' switch chain).</summary>
        public bool MoveWallControl(UWGameSession session, UWObject obj, IUWUsePort port)
        {
            if (UWTrapRules.ClicksWhenUsed(obj.ID))
                port.PlaySoundAt(UWSoundEffectId.Lockpick, obj);

            return false;
        }

        // ------------------------------------------------- The carried use

        /// <summary>The skull to the pile of bones (0xC2-0xC6): UseUtil's bones wait for a target.</summary>
        private const int FirstBonesId = 0xC2;
        private const int LastBonesId = 0xC6;

        /// <summary>UseUtil's food: the dead rotworm and the two plants.</summary>
        private const int DeadRotwormId = 0xD9;
        private const int PlantCeId = 0xCE;
        private const int PlantCfId = 0xCF;

        /// <summary>UseMagic's rock hammer and oil flask.</summary>
        private const int RockHammerId = 0x128;
        private const int OilFlaskId = 0x12D;

        /// <summary>uw1 obj/USEITEMS.C: UseUtil (bones, anvil, pole, the rotworm and plants eaten), the Key of Infinity (major 3
        /// minor 2), UseUnique (incense, the orb rock, Bronus' book, the stew), UseMagic (bedroll, instruments, leeches, the
        /// spike, the silver seed, the rock hammer, the fishing pole, the oil), UseBook (the map, else read).</summary>
        public UWCarriedBranch Carried(UWObject obj, ref bool tail)
        {
            int id = obj.ID;

            switch (UWObjectIds.Major(id) * 4 + UWObjectIds.Minor(id))
            {
                // MAJOR_STUFF minor 0 and 1: UseUtil.
                case 12:
                case 13:
                    if ((id >= FirstBonesId && id <= LastBonesId) || id == UWObjectMechanics.AnvilObjectId || id == UWObjectMechanics.PoleObjectId)
                        return UWCarriedBranch.UseOn;

                    return id == DeadRotwormId || id == PlantCeId || id == PlantCfId ? UWCarriedBranch.Food : UWCarriedBranch.Nothing;

                case 14:
                    return id == UWObjectMechanics.KeyOfInfinityObjectId ? UWCarriedBranch.UseOn : UWCarriedBranch.Nothing;

                // MAJOR_SPEC minor 1: UseUnique.
                case 17:
                    if (id == UWItemUse.BurningIncenseObjectId)
                        return UWCarriedBranch.Incense;

                    if (id == UWObjectMechanics.OrbRockObjectId)
                        return UWCarriedBranch.UseOn;

                    if (id == UWExplodingBook.BookObjectId)
                        return UWCarriedBranch.ExplodingBook;

                    return id == UWObjectIds.RotwormStew ? UWCarriedBranch.Food : UWCarriedBranch.Nothing;

                // MAJOR_SPEC minor 2: UseMagic with how 1.
                case 18:
                    switch (id)
                    {
                        case UWItemUse.BedrollObjectId:
                            return UWCarriedBranch.Bedroll;
                        case UWItemUse.MandolinObjectId:
                        case UWItemUse.FluteObjectId:
                            return UWCarriedBranch.Instrument;
                        case UWItemUse.LeechObjectId:
                            return UWCarriedBranch.Leeches;
                        case UWObjectMechanics.SpikeObjectId:
                        case RockHammerId:
                        case OilFlaskId:
                            return UWCarriedBranch.UseOn;
                        case UWItemUse.SilverSeedObjectId:
                            return UWCarriedBranch.Seed;
                        case UWItemUse.FishingPoleObjectId:
                            return UWCarriedBranch.FishingPole;
                        default:
                            return UWCarriedBranch.Nothing;
                    }

                // MAJOR_SPEC minor 3: UseBook.
                case 19:
                    return id == UWObjectMechanics.MapObjectId ? UWCarriedBranch.Map : UWCarriedBranch.Read;

                default:
                    return UWCarriedBranch.Nothing;
            }
        }

        /// <summary>The first game's bodies are UWItemUse's (its row table): eat and drink, the wand's
        /// charge, the incense, Bronus' book, the bedroll, the instruments, the leeches, the seed, the fishing pole and an
        /// enchanted scroll; the map and a read through the port.</summary>
        public bool UseCarried(UWGameSession session, IUWUsePort port, UWObject obj, UWCarriedBranch branch)
        {
            if (branch == UWCarriedBranch.Map)
            {
                port.OpenMap();

                return true;
            }

            if (branch == UWCarriedBranch.Read && !UWItemUse.IsSpellScroll(obj))
                return port.ReadBook(obj);

            return session.ItemUse.TryUseImmediately(obj, session.World.Data, session.PlayerState.Vitals,
                session.PlayerState.Inventory, port.UsedFrom);
        }

        /// <summary>A thing carrying a charged spell casts it with itself as the caster and spends a charge (UseObj's
        /// checkSpell with how 0; UWItemSpellRules.TryCastFromWorldObject) - the sceptre on level 5 at 59/54 and the ruby on
        /// level 6 at 14/3. Only a class that acts with a thing as the caster does something
        /// (UWTrapRules.SpellTrapCastsFor).</summary>
        public void CheckSpell(UWGameSession session, UWObject obj)
        {
            IUWTrapHost? host = session.World.Traps.ThroughChannel();

            if (host != null && session.ItemSpellRules.TryCastFromWorldObject(obj, true, out int major, out int minor)
                && major >= 0 && UWTrapRules.SpellTrapCastsFor(major, false, false))
                session.TrapEffects.CastSpellTrap(obj, obj.TileX, obj.TileY, major, minor, host);
        }

        /// <summary>The thing's spell cast as a wand's, with the same wait and charge (uw1 obj/USEITEMS.C:96-97,
        /// 172-174).</summary>
        public bool CheckCarriedSpell(UWGameSession session, IUWUsePort port, UWObject obj)
        {
            return session.ItemUse.TryCastCarriedSpell(obj);
        }

        public bool UnlockWithKey(UWGameSession session, UWObject key, UWDoorActor door)
        {
            door.Unlock();

            return true;
        }

        /// <summary>The first game's second halves (UWUseOn.ActOnUw1).</summary>
        public void ActOn(UWGameSession session, IUWUsePort port, UWObject obj, UWObject target, bool carried)
        {
            session.UseOn.ActOnUw1(port, obj, target, carried);
        }

        /// <summary>This game's UWUseFacts.</summary>
        public static readonly UWUseFacts Facts = new UWUseFacts(
            unableToUseString: UWReachRules.UnableToUseMessage,
            lightsOnlyEquippedString: LightsOnlyEquipped,
            bridgeString: 0xAB + 1,
            bedSleeps: false,
            barrelOwnerCounts: false,
            dumpCountsAsBadDeed: false,
            lockedDoorText: "msg.door.locked",
            lockedDoorSound: -1,
            lightSound: -1,
            anvilCutscene: 0x104);
    }

    /// <summary>The second game's use in the world.</summary>
    public sealed class UWUseVariantUw2 : IUWUseVariant
    {
        /// <summary>player_3duse's 0xC8.</summary>
        public const int UnableToUseFromHere = 0xC8 + 1;

        /// <summary>UseLight's 0x89.</summary>
        public const int LightsEquipped = 0x89 + 1;

        /// <summary>The fountain alone (uw2 USEITEMS.C:984).</summary>
        public UWUseBranch Magic(int objectId)
        {
            return objectId == UWToolRulesUw2.Fountain ? UWUseBranch.Fountain : UWUseBranch.Nothing;
        }

        /// <summary>UseUnique does not ask how for the stoppered bottle and the horn (uw2 obj/USEITEMS.C:673): from the world
        /// as from the pack. The key gems ask for their target only from the pack, the plant is eaten only from it.</summary>
        public UWUseBranch Unique(int objectId)
        {
            return objectId == UWToolRulesUw2.StopperedBottle || objectId == UWToolRulesUw2.Horn ? UWUseBranch.Tool : UWUseBranch.Nothing;
        }
        /// <summary>TxmID[flags - 2]: TABLE_NEXT past TxmTerr's 64 entries reads the wall textures (uw2 ui/INTERACT.C).</summary>
        public int BridgeTextureSlot(int flags)
        {
            return flags - UWSessionLook.FirstTexturedBridgeFlags;
        }

        /// <summary>A barrel or chest not marked as a quantity is a container (uw2 USEITEMS.C:916).</summary>
        public UWUseBranch Furniture(UWObject obj)
        {
            return UWUseDispatch.IsBarrelOrChest(obj) ? UWUseBranch.BarrelOrChest : UWUseBranch.Nothing;
        }

        public bool IsRune(int objectId)
        {
            return UWRuneRulesUw2.IsRune(objectId);
        }

        public bool IsSilverTree(int objectId)
        {
            return false;
        }

        /// <summary>UseReag: the potions 0xE1 to 0xE7 return 0 (uw2 OBJUSE.C:257).</summary>
        public bool SkipsTail(int objectId)
        {
            return objectId >= 0xE1 && objectId <= 0xE7;
        }

        /// <summary>UseMagic's fountain (UWToolRulesUw2.FountainLine: dry at quality 0, the strength line for spell 4, else
        /// the refreshing water), the thing itself or the one next in the chain of the animation over it.</summary>
        public int FountainLine(UWGameSession session, UWObject obj, List<UWObject?>? masterlist, out bool cast, out int major, out int minor)
        {
            cast = false;
            major = -1;
            minor = -1;

            UWObject? fountain = FountainOf(obj, masterlist);

            if (fountain == null)
                return -1;

            return session.ToolRulesUw2.FountainLine(fountain, out cast, out major, out minor);
        }

        /// <summary>The fountain a use reaches: the fountain itself, or the one next in the chain of the animation standing
        /// over it (UseObj's MAJOR_ANIMOBJ class 9); null for anything else.</summary>
        private static UWObject? FountainOf(UWObject obj, List<UWObject?>? masterlist)
        {
            if (obj.ID == UWToolRulesUw2.Fountain)
                return obj;

            if (!UWToolRulesUw2.IsFountainAnimation(obj.ID) || obj.Link == 0 || masterlist == null)
                return null;

            UWObject? next = obj.Link < masterlist.Count ? masterlist[obj.Link] : null;

            return next != null && next.ID == UWToolRulesUw2.Fountain ? next : null;
        }

        /// <summary>flip_switch or the lever's step, then its use trigger (UWUseRulesUw2.UseWallControl).</summary>
        public bool MoveWallControl(UWGameSession session, UWObject obj, IUWUsePort port)
        {
            IUWTrapHosts? hosts = session.World.Traps.Hosts;

            return hosts != null && session.UseRulesUw2.UseWallControl(obj, hosts.IntoScroll(UWTrapRules.Setter.Player));
        }

        // ------------------------------------------------- The carried use

        private const int FirstBonesId = 0xC2;
        private const int LastBonesId = 0xC6;
        private const int PlantCeId = 0xCE;
        private const int PlantCfId = 0xCF;

        /// <summary>UseReag's potions (0xE1-0xE7): eaten from the pack, without the tail.</summary>
        private const int FirstPotionId = 0xE1;
        private const int LastPotionId = 0xE7;

        /// <summary>UseUnique's plant, eaten.</summary>
        private const int PlantUniqueId = 0x114;

        /// <summary>FIRST_BLACKROCK_GEM: from it on UseUnique's key gems wait for a target.</summary>
        private const int FirstBlackrockGemId = 0x118;

        /// <summary>UseBook does nothing for classes above 0xA.</summary>
        private const int LastBookClass = 0xA;

        /// <summary>The pocketwatch's class among major 2 minor 2.</summary>
        private const int WatchClass = 0xF;

        /// <summary>uw2 obj/USEITEMS.C and OBJUSE.C: UseUtil (bones, anvil, pole, the plants eaten), UseReag (the potions eaten
        /// without the tail), UseUnique (the bottle, the horn, the plant, the key gems), UseMagic (bedroll, instruments,
        /// leeches, the rock hammer, the fishing pole, the oil), UseBook (the map, the bit of a map, else read; nothing above
        /// class 0xA), the watch and the crystal.</summary>
        public UWCarriedBranch Carried(UWObject obj, ref bool tail)
        {
            int id = obj.ID;

            switch (UWObjectIds.Major(id) * 4 + UWObjectIds.Minor(id))
            {
                case 10:
                    if ((id & 0xF) == WatchClass)
                        return UWCarriedBranch.Watch;

                    return id == UWReadRulesUw2.StorageCrystal ? UWCarriedBranch.Crystal : UWCarriedBranch.Nothing;

                case 12:
                case 13:
                    if ((id >= FirstBonesId && id <= LastBonesId) || id == UWToolRulesUw2.Anvil || id == UWToolRulesUw2.Pole)
                        return UWCarriedBranch.UseOn;

                    return id == PlantCeId || id == PlantCfId ? UWCarriedBranch.Food : UWCarriedBranch.Nothing;

                case 14:
                    if (id < FirstPotionId || id > LastPotionId)
                        return UWCarriedBranch.Nothing;

                    tail = false;

                    return UWCarriedBranch.Food;

                case 17:
                    if (id == UWToolRulesUw2.StopperedBottle)
                        return UWCarriedBranch.Bottle;

                    if (id == UWToolRulesUw2.Horn)
                        return UWCarriedBranch.Horn;

                    if (id == PlantUniqueId)
                        return UWCarriedBranch.Food;

                    return id >= FirstBlackrockGemId ? UWCarriedBranch.UseOn : UWCarriedBranch.Nothing;

                case 18:
                    switch (id)
                    {
                        case UWSleepRules.BedrollObjectId:
                            return UWCarriedBranch.Bedroll;
                        case UWToolRulesUw2.Mandolin:
                        case UWToolRulesUw2.Flute:
                            return UWCarriedBranch.Instrument;
                        case UWToolRulesUw2.Leeches:
                            return UWCarriedBranch.Leeches;
                        case UWToolRulesUw2.RockHammer:
                        case UWToolRulesUw2.OilFlask:
                            return UWCarriedBranch.UseOn;
                        case UWToolRulesUw2.FishingPole:
                            return UWCarriedBranch.FishingPole;
                        default:
                            return UWCarriedBranch.Nothing;
                    }

                case 19:
                    if ((id & 0xF) > LastBookClass)
                        return UWCarriedBranch.Nothing;

                    if (id == UWReadRulesUw2.Map)
                        return UWCarriedBranch.Map;

                    return id == UWReadRulesUw2.BitOfAMap ? UWCarriedBranch.MapScrap : UWCarriedBranch.Read;

                default:
                    return UWCarriedBranch.Nothing;
            }
        }

        /// <summary>The second game's bodies (UWCarriedUseUw2); the night, the instruments, the bottle and the horn through the port.</summary>
        public bool UseCarried(UWGameSession session, IUWUsePort port, UWObject obj, UWCarriedBranch branch)
        {
            switch (branch)
            {
                case UWCarriedBranch.Food:
                    session.CarriedUseUw2.EatCarried(port, obj);
                    return true;

                case UWCarriedBranch.Wand:
                    session.CarriedUseUw2.UseWand(port, obj);
                    return true;

                case UWCarriedBranch.Read:
                    session.CarriedUseUw2.Read(port, obj);
                    return true;

                case UWCarriedBranch.Map:
                    session.CarriedUseUw2.OpenMap(port);
                    return true;

                case UWCarriedBranch.MapScrap:
                    session.CarriedUseUw2.UseMapScrap(port, obj);
                    return true;

                case UWCarriedBranch.Watch:
                    session.CarriedUseUw2.UseWatch();
                    return true;

                case UWCarriedBranch.Crystal:
                    session.CarriedUseUw2.UseCrystal(obj);
                    return true;

                case UWCarriedBranch.Bedroll:
                    session.Sleep.Night(false, true, false);
                    return true;

                case UWCarriedBranch.Leeches:
                    session.CarriedUseUw2.UseLeeches(obj);
                    return true;

                case UWCarriedBranch.FishingPole:
                    session.CarriedUseUw2.Fish();
                    return true;

                case UWCarriedBranch.Instrument:
                case UWCarriedBranch.Bottle:
                case UWCarriedBranch.Horn:
                    port.UseTool(obj);
                    return true;

                default:
                    return false;
            }
        }

        public bool UnlockWithKey(UWGameSession session, UWObject key, UWDoorActor door)
        {
            return session.UseOn.UnlockDoorWithKeyUw2(key, door);
        }

        /// <summary>The thing itself casting on the player, without the wait between casts
        /// (UWCarriedSpellRulesUw2.CheckSpellInWorld).</summary>
        public void CheckSpell(UWGameSession session, UWObject obj)
        {
            session.CarriedSpellRulesUw2.CheckSpellInWorld(obj, session.Casting.CastOnPlayer);
        }

        /// <summary>The spell in a ring or a jewel, with the wait between casts (UWCarriedSpellRulesUw2.CheckSpell); the
        /// refusal's line after it.</summary>
        public bool CheckCarriedSpell(UWGameSession session, IUWUsePort port, UWObject obj)
        {
            UWCarriedSpellRulesUw2.CastEnum cast = session.CarriedSpellRulesUw2.CheckSpell(obj, session.CarriedUseUw2.CastClock,
                session.Casting.CastOnPlayer);

            session.CarriedUseUw2.AfterCast(port, cast);

            return cast == UWCarriedSpellRulesUw2.CastEnum.Cast;
        }

        /// <summary>The second game's second halves (UWUseOn.ActOnUw2).</summary>
        public void ActOn(UWGameSession session, IUWUsePort port, UWObject obj, UWObject target, bool carried)
        {
            session.UseOn.ActOnUw2(port, obj, target, carried);
        }

        /// <summary>This game's UWUseFacts.</summary>
        public static readonly UWUseFacts Facts = new UWUseFacts(
            unableToUseString: UnableToUseFromHere,
            lightsOnlyEquippedString: LightsEquipped,
            bridgeString: 0xBA + 1,
            bedSleeps: true,
            barrelOwnerCounts: true,
            dumpCountsAsBadDeed: true,
            lockedDoorText: "hud.uw2.door_locked",
            lockedDoorSound: 0x2D,
            lightSound: UWObjectVariantUw2.LightSound,
            anvilCutscene: -1);
    }
}
