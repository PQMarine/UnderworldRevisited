#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CLASS 8: Create Food with its own line, Summon Demon, the runes of flame and
    /// stasis, the magic satellite. The placement helpers both games share are in UWSummonSpellRules (internal there).
    /// </summary>
    public sealed class UWSummonSpellRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.SummonSpellRulesUw2).</summary>
        public UWSummonSpellRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The second game's "There is no room to create that." (block 1, 0x125 + 1).</summary>
        public const int NoRoomMessage = 0x125 + 1;

        private const int SummonDemonSpell = 5;

        private const int FlameRuneSpell = 2;

        private const int StasisRuneSpell = 3;

        private const int MagicSatelliteSpell = 6;

        /// <summary>The highest zpos (seven bits).</summary>
        private const int MaxZPos = 0x7F;

        /// <summary>creat_spell's demons[] (uw2 SPELLS2.C:46): an imp twice, a hordling, a despoiler, a destroyer.</summary>
        private static readonly int[] s_demons = { 0x4B, 0x4B, 0x5E, 0x64, 0x68 };

        /// <summary>Summon Demon's roll on top of Casting: rand() % 0x1E.</summary>
        public const int DemonRollRange = 0x1E;

        /// <summary>Summon Demon's step: (Casting + roll) / 12 picks the demon.</summary>
        private const int DemonStep = 12;

        /// <summary>
        /// THE SECOND GAME'S CLASS 8 (creat_spell, uw2 SPELLS2.C:471): 1 Create Food,
        /// 5 Summon Demon so far - the runes of flame and stasis (2, 3) and the magic satellite (6) are not built yet.
        /// Everything stands nine eighths ahead with the swerve of +-13 (the first game's summoning took twelve); with no
        /// room the player reads 0x125. do_spell's case 8 takes whatever happens, so the mana is paid. A creature's
        /// Summon Monster is the first game's.
        /// </summary>
        public void Cast(int minorClass, IUWSpellHost host)
        {
            if (host.World?.Level == null)
                return;

            if (host.Cast.ByCreature)
            {
                // creat_spell's dist is nine for every summoning in the second game, a creature's too (uw2 combat/SPELLS2.C:487).
                if (minorClass == UWSummonSpellRules.SummonMonsterSpell)
                    _session.SummonSpellRules.SummonForCreature(host, UWSummonSpellRules.PlacementDistance);

                return;
            }

            if (!host.HasPlayer)
                return;

            switch (minorClass)
            {
                case UWSummonSpellRules.CreateFoodSpell:
                    _session.SummonSpellRules.CreateFood(host, NoRoomMessage);

                    break;

                case SummonDemonSpell:
                    SummonDemon(host);

                    break;

                case FlameRuneSpell:
                    PlaceRune(UWRuneRulesUw2.FlameRuneId, host);

                    break;

                case StasisRuneSpell:
                    PlaceRune(UWRuneRulesUw2.StasisRuneId, host);

                    break;

                case MagicSatelliteSpell:
                    LaunchSatellite(host);

                    break;
            }
        }

        /// <summary>
        /// Magic Satellite (creat_spell's case 6): the satellite nine eighths ahead along the swerved heading,
        /// where can_place takes it at the floor, then 0x12 above the floor, a quarter turn to one side of that heading at
        /// a speed of 15 to 29, the player as its source (UWSatelliteRulesUw2); else 0x125.
        /// </summary>
        private void LaunchSatellite(IUWSpellHost host)
        {
            host.World.Player.GetEyePosition(out float eyeX, out float eyeZ);

            float yaw = host.World.Player.ViewYawDegrees + (_session.Random.Next(-UWSummonSpellRules.HeadingSpread, UWSummonSpellRules.HeadingSpread + 1) * 360f / 256f);

            if (!_session.SummonSpellRules.SpotAlong(UWSummonSpellRules.PlacementDistance, eyeX, eyeZ, yaw, host, out UWTilePos tile, out float atX, out float atZ))
            {
                host.World.Presentation.AddGeneralMessage(NoRoomMessage);

                return;
            }

            UWTile? floor = host.World.Level?.GetTile(tile.X, tile.Y);
            int floorZ = floor != null ? (floor.FloorHeight >> 4) << 3 : 0;
            int x8 = UWTileQueries.WorldToEighths(atX);
            int y8 = UWTileQueries.WorldToEighths(atZ);

            if (!host.World.Objects.CanPlace(UWSatelliteRulesUw2.ItemId, x8, y8, floorZ, true, UWSummonSpellRules.CreateRange))
            {
                host.World.Presentation.AddGeneralMessage(NoRoomMessage);

                return;
            }

            int heading = UWSatelliteRulesUw2.StartHeading(UWHeadings.DegreesToHeadingByte(yaw), _session.Random.Next(UWOriginalRandom.Range));
            int speed = UWSatelliteRulesUw2.SpeedBase + (_session.Random.Next(UWOriginalRandom.Range) % UWSatelliteRulesUw2.SpeedRange);

            host.World.Objects.LaunchSatellite(x8, y8, UWSatelliteRulesUw2.StartZ(floorZ), heading, speed, PlayerSource);
        }

        /// <summary>The player's mobile index, the satellite's source when he casts it (last_hit = Obj_MemTPtr(caster)).</summary>
        private const int PlayerSource = 1;

        /// <summary>
        /// Rune of Flame and Rune of Stasis (creat_spell's cases 2 and 3): the rune nine eighths ahead with the
        /// swerve, at the caster's height + 12 (not on the floor), where can_place takes it, quality 0x3F; else 0x125. What
        /// it does when a body runs into it is UWRuneRulesUw2's.
        /// </summary>
        private void PlaceRune(int runeId, IUWSpellHost host)
        {
            host.World.Player.GetEyePosition(out float eyeX, out float eyeZ);

            if (!_session.SummonSpellRules.FindSpotFrom(UWSummonSpellRules.PlacementDistance, eyeX, eyeZ, host.World.Player.ViewYawDegrees, host,
                out UWTilePos tile, out float atX, out float atZ))
            {
                host.World.Presentation.AddGeneralMessage(NoRoomMessage);

                return;
            }

            int x8 = UWTileQueries.WorldToEighths(atX);
            int y8 = UWTileQueries.WorldToEighths(atZ);
            int z = Math.Min(MaxZPos, host.World.Player.FeetSpot.ZPos + UWRuneRulesUw2.PlacedAbove);

            if (!host.World.Objects.CanPlace(runeId, x8, y8, z, true, UWSummonSpellRules.CreateRange))
            {
                host.World.Presentation.AddGeneralMessage(NoRoomMessage);

                return;
            }

            UWObject? rune = host.Data?.GameData.ObjectFactory.CreatePictured(runeId, UWObjectFactory.Unset, UWSummonSpellRules.ConjuredFoodQuality);

            if (rune == null)
                return;

            rune.XPos = (ushort)(x8 & 7);
            rune.YPos = (ushort)(y8 & 7);
            rune.ZPos = z;
            host.World.Objects.Spawn(rune, tile);
        }

        /// <summary>Which of the second game's class 8 minors run: Create Food and Summon Demon, the two runes
        /// and the magic satellite - all but Summon Monster, which only a creature casts there.</summary>
        public static bool IsBuilt(int minorClass)
        {
            return minorClass == UWSummonSpellRules.CreateFoodSpell || minorClass == SummonDemonSpell || minorClass == FlameRuneSpell
                || minorClass == StasisRuneSpell || minorClass == MagicSatelliteSpell;
        }

        /// <summary>demons[(Casting + roll) / 12], roll 0 to 0x1D: Casting 0 gives an imp up to 23, Casting 30 a hordling
        /// at the least (the last index for anything past the table).</summary>
        public static int DemonOf(int casting, int roll)
        {
            int at = Math.Max(0, (casting + roll) / DemonStep);

            return s_demons[Math.Min(at, s_demons.Length - 1)];
        }

        /// <summary>
        /// Summon Demon: the demon of the caster's Casting where it fits, set up as any new creature and then, as
        /// creat_spell does for every summoning but the player's Summon Monster, HOSTILE - attitude 0, its target
        /// confirmed (byte 0x19 bit 0) and the player's tile as its destination. The player conjures his own enemy.
        /// </summary>
        private void SummonDemon(IUWSpellHost host)
        {
            host.World.Player.GetEyePosition(out float eyeX, out float eyeZ);

            int id = DemonOf(host.PlayerCastingSkill, _session.Random.Next(DemonRollRange));

            if (host.Data == null
                || !_session.SummonSpellRules.FindSpotFrom(UWSummonSpellRules.PlacementDistance, eyeX, eyeZ, host.World.Player.ViewYawDegrees, host,
                    out UWTilePos tile, out float atX, out float atZ)
                || !_session.SummonSpellRules.CanPlaceOnFloor(tile, atX, atZ, id, host))
            {
                host.World.Presentation.AddGeneralMessage(NoRoomMessage);

                return;
            }

            UWNpc? npc = _session.SummonSpellRules.CreateNewCreature(id, tile, atX, atZ, host);

            if (npc == null)
                return;

            UWSpot player = host.World.Player.FloorSpot;
            UWTilePos playerTile = player.IsOnMap ? player.Tile : tile;

            npc.Attitude = UWNpc.AttitudeHostile;
            npc.TargetConfirmed = true;
            npc.DestinationX = playerTile.X;
            npc.DestinationY = playerTile.Y;

            host.World.Objects.DropAt(npc, atX, atZ);
        }
    }
}
