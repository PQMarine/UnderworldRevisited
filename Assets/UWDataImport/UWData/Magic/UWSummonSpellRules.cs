#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Spell class 8 - things conjured into the world out of nothing (the reference:
    /// CastClass8_Summoning). In uw1 there are three:
    ///
    ///   1  Create Food        places something edible in front of the character
    ///   3  Rune of Warding    places a ward rune that reacts to strangers
    ///   4  Summon Monster     summons a creature that fights on the caster's side
    ///
    /// (The minor classes 2, 5 and 6 - flam rune, daemon, satellite - exist only in uw2; the
    /// reference bails out there for uw1.)
    ///
    /// WHERE THINGS ARE PLACED: a short distance in front of the character, in the view
    /// direction, with a random swerve. The reference computes in eighth-tiles - nine of them for
    /// everything except Summon Monster, which takes twelve - and scatters the direction by up to
    /// thirteen 256ths of a full circle, i.e. just under twenty degrees. If the
    /// target tile is solid or lies outside the map, food and monster report "There is no
    /// room to create that." and do nothing else; the rune of warding makes no tile test
    /// (see WardingRune).
    ///
    /// Engine-free; the eye position and the view yaw come from the host.
    /// </summary>
    public sealed class UWSummonSpellRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.SummonSpellRules).</summary>
        public UWSummonSpellRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Spell class 8.</summary>
        public const int MajorClass = 8;

        internal const int CreateFoodSpell = 1;
        private const int WardingRuneSpell = 3;
        internal const int SummonMonsterSpell = 4;

        /// <summary>The seven foods from UWObjectIds.FirstFood on: meat, bread, cheese, apple,
        /// corn, another bread, fish. The reference rolls 0 to 6 on top.</summary>
        private const int FoodCount = 7;

        /// <summary>First creature object. Summon Monster rolls relative to it.</summary>
        private const int FirstCritterId = UWObjectMechanics.FirstCritterObjectId;

        /// <summary>Two creatures are excluded from summoning - in the reference without
        /// explanation; they are objects 123 and 124, both without a name in the string block.
        /// </summary>
        private const int ExcludedCritterA = 0x7B;

        private const int ExcludedCritterB = 0x7C;

        /// <summary>The lowest rank rolled from; above that the casting skill
        /// decides.</summary>
        private const int MinimumMonsterLevel = 2;

        /// <summary>One eighth-tile in world units (eight).</summary>
        private const float SubTilesToWorld = UWWorldScale.TileSize / 8f;

        /// <summary>Distance in front of the character in eighth-tiles, for everything except
        /// Summon Monster.</summary>
        internal const int PlacementDistance = 9;

        /// <summary>Distance in front of the character in eighth-tiles for Summon Monster.</summary>
        private const int SummonDistance = 0xC;

        /// <summary>The random swerve on the direction, in 256ths
        /// of a full circle.</summary>
        internal const int HeadingSpread = 13;

        /// <summary>String block 1, our numbering: "There is no room to create that." The
        /// reference says 277.</summary>
        private const int NoRoomMessage = 278;

        /// <summary>What creat_spell writes onto the conjured food AFTER CreateObj's 40
        /// (UnderworldExhumed SPELLS.C: the non-creature branch sets 0x3F; the
        /// summoned creature instead goes through creature_obj_init, UWNpc.InitialiseAsNew).</summary>
        public const int ConjuredFoodQuality = UWObjectIds.MaxQuality;

        /// <summary>
        /// Casts a class 8 spell. Returns false if that spell is not built yet -
        /// the caller then behaves as before.
        /// </summary>
        public bool Cast(int minorClass, IUWSpellHost host)
        {
            if (host.World?.Level == null)
                return false;

            // A CREATURE CASTS (creat_spell with a critter as the caster, SPELLS.C): Summon Monster,
            // the only class 8 spell a creature holds (UWCreatureSpellHost) - its food and rune are not built.
            if (host.Cast.ByCreature)
                return minorClass == SummonMonsterSpell && SummonForCreature(host);

            if (!host.HasPlayer)
                return false;

            switch (minorClass)
            {
                case CreateFoodSpell:
                    return CreateFood(host);

                case SummonMonsterSpell:
                    return SummonMonster(host);

                case WardingRuneSpell:
                    return WardingRune(host);

                default:
                    return false;
            }
        }

        /// <summary>
        /// Create Food: a random one of the seven foods in front of the character.
        ///
        /// ON THE POINT, AS THE SUMMONING (creat_spell, UnderworldExhumed SPELLS.C): the food must
        /// fit at the swerved point itself - can_place with its own
        /// radius and height, the same test as Summon Monster's (CanPlaceOnFloor) - and lies
        /// exactly there, then goes
        /// through obj_deal, where water and lava take it.
        /// </summary>
        internal bool CreateFood(IUWSpellHost host)
        {
            return CreateFood(host, NoRoomMessage);
        }

        /// <summary>Create Food with the game's "There is no room to create that." (the second game's is 0x125).</summary>
        internal bool CreateFood(IUWSpellHost host, int noRoomMessage)
        {
            host.World.Player.GetEyePosition(out float eyeX, out float eyeZ);

            int id = UWObjectIds.FirstFood + _session.Random.Next(FoodCount);

            if (!FindSpotFrom(PlacementDistance, eyeX, eyeZ, host.World.Player.ViewYawDegrees, host,
                    out UWTilePos tile, out float atX, out float atZ)
                || !CanPlaceOnFloor(tile, atX, atZ, id, host))
            {
                host.World.Presentation.AddGeneralMessage(noRoomMessage);

                return true;
            }

            // FRESHLY CONJURED FOOD IS THE BEST FOOD: it gets the quality value, and in the original it is the
            // best, since it has only just come into being.
            //
            // WITH ITS PICTURE (UWObjectFactory.CreatePictured): Create
            // alone gives the food no texture, and the spawner skips an object without one.
            UWObject? food = host.Data?.GameData.ObjectFactory.CreatePictured(id, UWObjectFactory.Unset, ConjuredFoodQuality);

            return food != null && host.World.Objects.DropAt(food, atX, atZ);
        }

        /// <summary>
        /// creat_spell's fit test in both games (uw1 combat/SPELLS.C, uw2 SPELLS2.C): can_place(item, 0, x, y, tile
        /// height &lt;&lt; 3, 1, 8) on the motion core, which sees every solid record in the tile lists - a door's
        /// included - and the walls, the open half of a diagonal among them. So in front of a door there is no room
        /// for a demon, as in the original.
        /// </summary>
        internal bool CanPlaceOnFloor(UWTilePos tile, float atX, float atZ, int id, IUWSpellHost host)
        {
            UWTile? levelTile = host.World.Level?.GetTile(tile.X, tile.Y);

            if (levelTile == null || levelTile.TileType == UWTile.TileTypeEnum.solid)
                return false;

            return host.World.Objects.CanPlace(id, UWTileQueries.WorldToEighths(atX), UWTileQueries.WorldToEighths(atZ),
                (levelTile.FloorHeight >> 4) << 3, true, CreateRange);
        }

        /// <summary>creat_spell's can_place range (its last argument).</summary>
        internal const int CreateRange = 8;

        /// <summary>
        /// Rune of Warding: places an invisible ward rune in front of the character.
        ///
        /// It goes off as soon as a CREATURE walks into it - the player cannot
        /// trigger it. It then reports from which direction it happened and hurts the
        /// creature, once. How that is built in detail is in UWTrapRules.CastTrapSpell and
        /// the ward trap.
        ///
        /// NOTHING IS VISIBLE - trigger and trap are pure logic objects without an image, and that
        /// is the same in the original.
        ///
        /// THE MESSAGES AND THE WALL (creat_spell, UnderworldExhumed SPELLS.C): cast_trap_spell
        /// lays the rune in whatever tile the swerved spot falls in, a wall's included, and the
        /// player reads 0x114 "The Rune of Warding is placed." - 0x115 "There is no room to
        /// create that." only when the level had no slot for it. No creature reaches a rune in a wall:
        /// ours lays it before the wall (RuneTile).
        /// </summary>
        private bool WardingRune(IUWSpellHost host)
        {
            host.World.Player.GetEyePosition(out float eyeX, out float eyeZ);

            UWTilePos tile = RuneTile(PlacementDistance, eyeX, eyeZ, Swerved(host.World.Player.ViewYawDegrees), host);

            host.World.Presentation.AddGeneralMessage(host.World.Objects.SpawnWardRune(tile.X, tile.Y)
                ? WardPlacedMessage
                : NoRoomMessage);

            return true;
        }

        /// <summary>The switch of deviations.wardRuneStaysOutOfWalls: on by default (our fix).</summary>
        public const bool WardRuneStaysOutOfWallsApplied = true;

        /// <summary>The tile the rune lies in: the spot's, and where that is a wall the last open one on the way there from the
        /// player, his own at the least (deviations.wardRuneStaysOutOfWalls; off, the wall as in the original).</summary>
        private UWTilePos RuneTile(int distance, float fromX, float fromZ, float yaw, IUWSpellHost host)
        {
            if (SpotAlong(distance, fromX, fromZ, yaw, host, out UWTilePos tile, out _, out _)
                || !_session.Rules.Deviations.WardRuneStaysOutOfWalls)
                return tile;

            for (int nearer = distance - 1; nearer >= 0; nearer--)
            {
                if (SpotAlong(nearer, fromX, fromZ, yaw, host, out UWTilePos open, out _, out _))
                    return open;
            }

            return tile;
        }

        /// <summary>String block 1, our numbering: "The Rune of Warding is placed." (0x114 in UW.EXE's
        /// numbering, game_sprint in creat_spell).</summary>
        private const int WardPlacedMessage = 277;

        /// <summary>
        /// Summon Monster: summons a creature whose rank depends on the casting
        /// skill.
        ///
        /// THE KIND IS ROLLED FROM THE UPPER HALF: the original draws id = 0x40 + level + RNG % level,
        /// so a stronger caster gets stronger kinds (see RollMonster).
        ///
        /// EXCLUDED are creatures without vitality in the table (they exist there as
        /// placeholders), swimmers, the peaceful ones and two nameless objects.
        ///
        /// AN ALLY: when the player summons, the original sets byte 0x19 bit 6
        /// on the new creature (Class8Spells_seg038_E45); a
        /// creature's summoning instead clears the attitude to 0 and sends it at the player.
        ///
        /// THE NEW CREATURE'S STATE (see UWNpc.InitialiseAsNew): goal 8,
        /// attitude 2, hit points rolled from the table's vitality, home post 0x20/0x20 - the
        /// summoning moves only its tile.
        /// </summary>
        private bool SummonMonster(IUWSpellHost host)
        {
            host.World.Player.GetEyePosition(out float eyeX, out float eyeZ);

            if (!FindSpotFrom(SummonDistance, eyeX, eyeZ, host.World.Player.ViewYawDegrees, host,
                    out UWTilePos tile, out float atX, out float atZ))
            {
                host.World.Presentation.AddGeneralMessage(NoRoomMessage);

                return true;
            }

            if (host.Data == null)
                return false;

            int level = Math.Max(MinimumMonsterLevel, host.PlayerCastingSkill);

            int id = RollMonster(level, host.Data.GameData.ObjectClassProperties);

            if (id < 0)
                return true;

            if (!CanPlaceOnFloor(tile, atX, atZ, id, host))
            {
                host.World.Presentation.AddGeneralMessage(NoRoomMessage);

                return true;
            }

            UWNpc? npc = CreateNewCreature(id, tile, atX, atZ, host);

            if (npc == null)
                return false;

            // The player's summoning adds only the ally bit (byte 0x19 bit 6).
            npc.IsAlly = true;

            return host.World.Objects.DropAt(npc, atX, atZ);
        }

        /// <summary>
        /// A CREATURE SUMMONS (Class8Spells_seg038_E45 with a creature as the caster - mage 106
        /// holds Summon Monster as its third spell): the level is the dungeon
        /// level times 4 (at least 2) instead of the casting skill, the spot twelve eighths along
        /// the caster's facing with the same swerve, and the new creature, set up like any other
        /// (InitialiseAsNew), gets attitude 0, byte 0x19 bit 0 (target confirmed) and the player's
        /// tile as its destination - no ally bit. No message when there is no room: that is the
        /// player's only. Returns false when nothing was summoned.
        /// </summary>
        public bool SummonByCreature(IUWSpellHost host, float fromX, float fromZ, float yawDegrees,
            int dungeonLevel, UWTilePos playerTile, int distance = SummonDistance)
        {
            if (host.World?.Level == null || host.Data == null)
                return false;

            if (!FindSpotFrom(distance, fromX, fromZ, yawDegrees, host, out UWTilePos tile,
                    out float atX, out float atZ))
                return false;

            int id = RollMonster(Math.Max(MinimumMonsterLevel, dungeonLevel * CreatureLevelPerDungeonLevel),
                host.Data.GameData.ObjectClassProperties);

            if (id < 0 || !CanPlaceOnFloor(tile, atX, atZ, id, host))
                return false;

            UWNpc? npc = CreateNewCreature(id, tile, atX, atZ, host);

            if (npc == null)
                return false;

            npc.Attitude = UWNpc.AttitudeHostile;
            npc.TargetConfirmed = true;
            npc.DestinationX = playerTile.X;
            npc.DestinationY = playerTile.Y;

            return host.World.Objects.DropAt(npc, atX, atZ);
        }

        /// <summary>A creature's summoning draws with the dungeon level times this.</summary>
        private const int CreatureLevelPerDungeonLevel = 4;

        /// <summary>
        /// Summon Monster by the creature of the cast (UWCastContext): from the centre of its
        /// record's eighth - creat_spell's (HOMEX &lt;&lt; 3) + FINEX - along its heading, with the
        /// dungeon level (PlayerLevel, 1-based) and the player's tile as the new creature's
        /// destination (OBJ_HOMEX(ThePlayer)); without a player body, the caster's tile.
        /// </summary>
        internal bool SummonForCreature(IUWSpellHost host, int distance = SummonDistance)
        {
            UWSpot caster = host.Cast.CasterSpot;
            UWSpot player = host.World.Player.FloorSpot;

            return SummonByCreature(host,
                UWUnits.SubTileToWorldAxis(caster.Tile.X, caster.FineX),
                UWUnits.SubTileToWorldAxis(caster.Tile.Y, caster.FineY),
                UWHeadings.HeadingByteToDegrees(host.Cast.CasterHeading),
                host.World.LevelIndex + 1,
                player.IsOnMap ? player.Tile : caster.Tile, distance);
        }

        /// <summary>The new creature of a summoning: set up as ovr101_5E does
        /// (UWNpc.InitialiseAsNew) on the tile it will stand on - the home post stays
        /// where the set-up put it.</summary>
        internal UWNpc? CreateNewCreature(int id, UWTilePos tile, float atX, float atZ, IUWSpellHost host)
        {
            // CreateObj first (UWObjectFactory, a mobile record for a creature id), then
            // creature_obj_init on it, as creat_spell does.
            UWGameData? data = host.Data?.GameData;
            UWNpc? npc = data?.ObjectFactory.CreatePictured(id) as UWNpc;

            if (data == null || npc == null)
                return null;

            UWObjectClassProperties.Critter stats;
            int vitality = data.ObjectClassProperties.TryGetCritter(id, out stats) ? stats.Vitality : 0;

            npc.InitialiseAsNew(vitality, _session.Random.Next(UWNpc.NewCreatureHitPointRollRange), _session.Game.Critter);
            npc.RecordTileX = tile.X;
            npc.RecordTileY = tile.Y;

            npc.XPos = UWTileQueries.WorldToSubTile(atX, tile.X);
            npc.YPos = UWTileQueries.WorldToSubTile(atZ, tile.Y);

            // NOT TEMPORARY: creature_obj_init clears bit 8 of word 0x0D and creat_spell never
            // sets it, so a summoned creature stays when the player leaves the level and does not
            // count in a creation trap's crowding check.

            return npc;
        }


        /// <summary>
        /// Rolls a suitable creature. Returns -1 if none was found.
        ///
        /// (Class8Spells_seg038_E45, labels FA6-100B): the
        /// original draws id = 0x40 + level + RNG % level, so from 0x40 + level up to 0x40 +
        /// 2 * level - 1 - the UPPER half, stronger kinds for a stronger caster -, and draws
        /// again while the row's vitality (byte 4) is 0, the kind is passive (byte 0x0A bit 1)
        /// or has byte 0x0A bit 6, or the id is 0x7B or 0x7C; it never gives up. Drawing again until one fits is a uniform choice among the fitting kinds of the
        /// range, which is what this does; none fitting (the original would hang) summons nothing.
        /// </summary>
        public int RollMonster(int level, UWObjectClassProperties properties)
        {
            System.Collections.Generic.List<int> fitting = new System.Collections.Generic.List<int>();

            for (int id = FirstCritterId + level; id < FirstCritterId + (2 * level) && id < FirstCritterId + 0x40; id++)
            {
                if (id == ExcludedCritterA || id == ExcludedCritterB)
                    continue;

                UWObjectClassProperties.Critter stats;

                if (!properties.TryGetCritter(id, out stats))
                    continue;

                // No entry in the table (vitality 0), a swimmer or a peaceful creature -
                // the swimmer and passive bits sit in the same byte (see UWObjectClassProperties.Passiveness).
                if (stats.Vitality == 0
                    || (stats.Passiveness & SwimmerBit) != 0
                    || (stats.Passiveness & PassiveBit) != 0)
                    continue;

                fitting.Add(id);
            }

            return fitting.Count > 0 ? fitting[_session.Random.Next(fitting.Count)] : -1;
        }

        private const int PassiveBit = 0x02;

        private const int SwimmerBit = 0x40;

        /// <summary>
        /// Finds the tile in front of the character where something can be placed. Returns false if
        /// there is a wall there or the spot lies outside the map.
        /// </summary>
        private bool FindSpot(int distance, IUWSpellHost host, out UWTilePos tile)
        {
            host.World.Player.GetEyePosition(out float eyeX, out float eyeZ);

            return FindSpotFrom(distance, eyeX, eyeZ, host.World.Player.ViewYawDegrees, host, out tile,
                out _, out _);
        }

        /// <summary>The spot distance eighths from a world position along a yaw (0 north,
        /// clockwise), with the random swerve - the player's eye and view, or a creature's body and
        /// facing.</summary>
        internal bool FindSpotFrom(int distance, float fromX, float fromZ, float yawDegrees,
            IUWSpellHost host, out UWTilePos tile, out float atX, out float atZ)
        {
            return SpotAlong(distance, fromX, fromZ, Swerved(yawDegrees), host, out tile, out atX, out atZ);
        }

        /// <summary>A yaw with the random swerve.</summary>
        private float Swerved(float yawDegrees)
        {
            return yawDegrees + (_session.Random.Next(-HeadingSpread, HeadingSpread + 1) * 360f / 256f);
        }

        /// <summary>The spot distance eighths along an already swerved yaw (FindSpotFrom's second half; the magic
        /// satellite needs the swerved heading for its own).</summary>
        internal bool SpotAlong(int distance, float fromX, float fromZ, float yaw,
            IUWSpellHost host, out UWTilePos tile, out float atX, out float atZ)
        {
            tile = new UWTilePos(0, 0);

            // The yaw as Unity turns it: 0 north, clockwise - east is the sine.
            double radians = yaw * Math.PI / 180.0;

            float worldDistance = distance * SubTilesToWorld;

            atX = fromX + ((float)Math.Sin(radians) * worldDistance);
            atZ = fromZ + ((float)Math.Cos(radians) * worldDistance);

            // The world's one tile lookup (it clamps to the map).
            tile = UWTileQueries.WorldToTile(atX, atZ);

            UWTile? levelTile = host.World.Level?.GetTile(tile.X, tile.Y);

            return levelTile != null && levelTile.TileType != UWTile.TileTypeEnum.solid;
        }
    }
}
