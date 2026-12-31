#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CLASS 11 (xt_spells, Underworld Exhumed uw2 combat/SPELLS2.C:695; UW2 plan phase 4, list
    /// item 3). The player's only, but Tremor, which a creature casts as well. Its minors are not
    /// the first game's (UWMiscSpellRules): 1 is Portal where the first game detects monsters, 2 Restoration,
    /// 3 Locate, 13 Dispel Hunger; 4 and 5 do nothing.
    ///
    ///   0    Speed            active spell, effect minor 2
    ///   1    Portal           two squares ahead, if there is room
    ///   2    Restoration      poison, mushrooms, drink, paralysis, hunger, fatigue gone, full health
    ///   3    Locate           the automap on, not in the Ethereal Void
    ///   6    Cure Poison
    ///   7    Roaming Sight    active spell, the view leaves the body (UWRoamingSight); not in the Void
    ///   8    Telekinesis      active spell, effect minor 3
    ///   9    Tremor           falling boulders; in the Void the things of the floor
    ///   10   Gate Travel      to the level of the first moonstone (from things only)
    ///   11   Freeze Time      active spell, effect minor 0
    ///   12   Armageddon       inventory, the level's objects, the bag and shelf gone; every later level empty
    ///   13   Dispel Hunger
    /// </summary>
    public sealed class UWExtraSpellRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ExtraSpellRulesUw2).</summary>
        public UWExtraSpellRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        public const int MajorClass = UWMiscSpellRules.MajorClass;

        public const int SpeedSpell = 0;

        public const int PortalSpell = 1;

        public const int RestorationSpell = 2;

        public const int LocateSpell = 3;

        public const int CurePoisonSpell = 6;

        public const int RoamingSightSpell = 7;

        public const int TelekinesisSpell = 8;

        public const int TremorSpell = 9;

        public const int GateTravelSpell = 10;

        public const int FreezeTimeSpell = 11;

        public const int ArmageddonSpell = 12;

        public const int DispelHungerSpell = 13;

        /// <summary>The Ethereal Void's world (levels 65 to 72), where Locate and Roaming Sight do nothing.</summary>
        public const int VoidWorld = 8;

        public const int LevelsPerWorld = 8;

        // game_sprint numbers of block 1, one more in ours.
        public const int NoEffectString = 0x142 + 1;

        public const int PositionRevealedString = 0x12A + 1;

        public const int NoSuitableSpaceString = 0x132 + 1;

        public const int FeelMuchBetterString = 0x133 + 1;

        public const int WellFedString = 0x134 + 1;

        public const int NoMoonstoneString = 0x121 + 1;

        /// <summary>Portal's distance, in squares (the loop for (dist = 2; dist &lt;= 2; ...)).</summary>
        public const int PortalDistance = 2;

        /// <summary>Portal's height test: the target tile's height less the player's fine z (zpos &lt;&lt; 3) at most
        /// this. The original compares the tile's 4-bit height with the fine z, so above the lowest zpos it always
        /// holds; kept as the code has it.</summary>
        public const int PortalMaxRise = 2;

        /// <summary>Dispel Hunger's hunger (SPELLS2.C:791).</summary>
        public const int WellFedHunger = 0xC0;

        /// <summary>Whether the minor runs on the second game yet: all of them since part D3 (Roaming Sight).</summary>
        public static bool IsBuilt(int minor)
        {
            return true;
        }

        /// <summary>
        /// xt_spells: stability is the lasting spells' duration (RollStability of the minor's top bits). False
        /// when the minor does nothing; a lasting spell with all slots taken is false as well, as the first game's
        /// class 11 answers (set_curmagic's result is ignored there, so the cast still counts as taken in
        /// ApplyEffect - see Cast's caller).
        /// </summary>
        public bool Cast(int minor, int stability, IUWSpellHost host)
        {
            IUWSpellHostUw2? player = host.HasPlayer ? host as IUWSpellHostUw2 : null;

            // "the player's only, except tremor" (SPELLS2.C:703: caster == ThePlayer || sub == 9).
            if (minor == TremorSpell)
                return _session.MiscSpellRules.Tremor(host, UWGameProfiles.Uw2.Magic);

            if (player == null)
                return false;

            switch (minor)
            {
                case SpeedSpell:
                    return host.TryAddActiveSpell(MajorClass, UWMiscSpellRules.SpeedEffectMinor, stability);

                case PortalSpell:
                    return Portal(host, player);

                case RestorationSpell:
                    return Restore(host, player);

                case LocateSpell:
                    return Locate(host, player);

                case CurePoisonSpell:
                    host.CurePoison();

                    return true;

                case RoamingSightSpell:
                    return RoamingSight(stability, host);

                case TelekinesisSpell:
                    return host.TryAddActiveSpell(MajorClass, UWMiscSpellRules.TelekinesisEffectMinor, stability);

                case GateTravelSpell:
                    return _session.MiscSpellRules.GateTravel(host, UWGameProfiles.Uw2);

                case FreezeTimeSpell:
                    return host.TryAddActiveSpell(MajorClass, UWMiscSpellRules.FreezeTimeEffectMinor, stability);

                case ArmageddonSpell:
                    return _session.MiscSpellRules.Armageddon(host, UWGameProfiles.Uw2.Magic);

                case DispelHungerSpell:
                    player.Vitals.Needs.FeedTo(WellFedHunger);
                    host.World.Presentation.AddGeneralMessage(WellFedString);

                    return true;

                default:
                    return false;
            }
        }

        /// <summary>The world of a dungeon level, 0-based (Britannia 0, the Void 8).</summary>
        public static int WorldOf(int dungeonLevel)
        {
            return (dungeonLevel - 1) / LevelsPerWorld;
        }

        private int World(IUWSpellHost host)
        {
            UWLevel? level = host.World?.Level;

            return level != null ? WorldOf(level.LevelNumber) : -1;
        }

        /// <summary>
        /// Portal (SPELLS2.C:711): the square two along the player's heading (move_along), if its floor height
        /// less the player's fine z is at most 2 and his body fits there (can_place at the square's centre and
        /// his height); else "There is no suitable space."
        /// </summary>
        private bool Portal(IUWSpellHost host, IUWSpellHostUw2 player)
        {
            if (host.World?.Level == null)
                return false;

            UWLevel level = host.World.Level;

            UWTilePos target = _session.AreaSpellRules.GetCentreTile(host, PortalDistance);
            UWTile? tile = level.GetTile(target.X, target.Y);
            int z = host.World.Player.FeetSpot.ZPos << 3;

            if (tile != null && PortalAllows(tile.FloorHeight >> 4, z) && player.PlayerFitsAt(target))
            {
                player.MovePlayer(0, target);

                return true;
            }

            host.World.Presentation.AddGeneralMessage(NoSuitableSpaceString);

            return true;
        }

        /// <summary>Portal's height test with the tile's 4-bit height and the player's fine z.</summary>
        public static bool PortalAllows(int tileHeight, int fineZ)
        {
            return tileHeight - fineZ <= PortalMaxRise;
        }

        /// <summary>
        /// Roaming Sight (SPELLS2.C:752): "The spell has no noticeable effect." in the Ethereal Void; elsewhere the active
        /// spell (class 11 effect 1, as the first game's) and the view off the body. set_curmagic's result is not asked, so
        /// with all slots taken the view leaves all the same with no spell to end it - the first game's bug, kept on both
        /// games (IUWSpellHost.BeginRoamingSightWithoutSpell).
        /// </summary>
        private bool RoamingSight(int stability, IUWSpellHost host)
        {
            if (World(host) == VoidWorld)
            {
                host.World.Presentation.AddGeneralMessage(NoEffectString);

                return true;
            }

            if (!host.TryAddActiveSpell(MajorClass, UWMiscSpellRules.RoamingSightEffectMinor, stability))
                host.BeginRoamingSightWithoutSpell();

            return true;
        }

        /// <summary>Restoration (SPELLS2.C:729): the vitals' part, the paralysis in the record, "You feel much
        /// better."</summary>
        private bool Restore(IUWSpellHost host, IUWSpellHostUw2 player)
        {
            player.Record.SetParalysis(0);
            player.Vitals.Restore();
            host.World.Presentation.AddGeneralMessage(FeelMuchBetterString);

            return true;
        }

        /// <summary>Locate (SPELLS2.C:743): the automap on, unless it is on or the player is in the Void.</summary>
        private bool Locate(IUWSpellHost host, IUWSpellHostUw2 player)
        {
            if (player.Record?.Automap.IsOn != false || World(host) == VoidWorld)
            {
                host.World.Presentation.AddGeneralMessage(NoEffectString);

                return true;
            }

            host.World.Presentation.AddGeneralMessage(PositionRevealedString);
            player.Record.Automap.TurnOn();

            return true;
        }

        // ------------------------------------------------- Tremor (UWMiscSpellRules.Tremor)

        /// <summary>In the Void, by the floor's texture slot 0 to 4: a skull, a mushroom, a fish, a resilient sphere,
        /// a coin (SPELLS2.C:667); a higher slot drops nothing and still counts (IUWMagicVariant.TremorThing).</summary>
        private static readonly int[] s_voidThings = { 0xC2, 0xB9, 0xB6, 0x129, 0xA0 };

        /// <summary>The Void's thing for a square, by its floor texture slot (the tile's raw bits 10-13); -1 none.</summary>
        public static int VoidThing(UWTile tile)
        {
            int slot = (int)((tile.RawTileData >> 10) & 0xF);

            return slot < s_voidThings.Length ? s_voidThings[slot] : -1;
        }

        // Gate Travel is UWMiscSpellRules.GateTravel (the moonstone's level and the
        // move are UWMagicVariantUw2's).
    }
}
