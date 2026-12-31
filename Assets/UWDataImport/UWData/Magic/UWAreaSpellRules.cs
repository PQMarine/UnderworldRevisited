#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Spell class 6: effect on an AREA, not on a single target.
    ///
    /// Four of these can be cast via runes in uw1; the minor class says which:
    ///
    ///   1  Reveal          reveals what a look trigger hides
    ///   2  Sheet Lightning lightning strikes the tiles of the area
    ///   3  Confusion       creatures in the area leave the player alone
    ///   4  Flame Wind      fire in a cross around every tile hit
    ///
    /// A fifth entry (minor class 5, "Mass Paralyze") is in the spell table,
    /// but has no rune sequence there - it only exists in enchanted items. The
    /// reference also knows only the four above for uw1, so it is left out here.
    ///
    /// WHERE THE AREA LIES: not around the player, but IN FRONT of him - the reference takes
    /// his view direction and goes four tiles out, that is the centre. That is also why there is
    /// no aiming: unlike a projectile spell (class 5) the spell takes effect immediately
    /// on casting, the view direction at the moment of casting is the entire targeting.
    ///
    /// TARGET TYPE: the upper two bits of the minor class. For the lasting spells
    /// the same bits carry the duration - here they say what the effect applies to (see
    /// UWRunicMagic.GetAreaTargetType). That fits the four spells exactly: Sheet Lightning
    /// and Flame Wind hit tiles, Confusion only creatures, Reveal both.
    ///
    /// Radius 2 and distance 4, the hit count DiceRoll(3, 4), the per-tile roll and up to five
    /// passes in tile mode and the damage rolled per object are as UW.EXE has them (see CastAt).
    ///
    /// THE PLAYER IS STRUCK when the fire reaches his tile: DamageObjectsInTile_seg038_3307_182A
    /// damages the tile's object list, the game keeps the player in the list of his tile while
    /// playing, and DamageNPC knows him (the player object's byte 8 is his vitality). The loose
    /// objects there are worn down as well - see UWObjectDamageRules.
    ///
    /// RESISTANCES apply: Flame Wind deals fire damage (damage type 0x0B), Sheet Lightning pure
    /// magic (0x03) - both values from the reference. So Flame Wind bounces off a fire
    /// elemental. See UWDamageTypes.
    ///
    /// The rules are engine-free; the effect pictures and the damage go back through the world,
    /// the damage charged to the cast's caster (UWCastContext). WHO IS STRUCK comes from the
    /// squares and their object lists: UWAreaWalk walks them as process_area does, no physics.
    /// </summary>
    public sealed class UWAreaSpellRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.AreaSpellRules).</summary>
        public UWAreaSpellRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Reveals what is behind a look trigger.</summary>
        private const int RevealMinor = 1;

        /// <summary>Lightning in the tiles of the area.</summary>
        private const int SheetLightningMinor = 2;

        /// <summary>Creatures leave the player alone.</summary>
        private const int ConfusionMinor = 3;

        /// <summary>Fire in a cross around every tile hit.</summary>
        private const int FlameWindMinor = 4;

        /// <summary>This many tiles in front of the player lies the centre of the area. Value from the
        /// reference table, the same for all four spells in uw1.</summary>
        private const int CentreDistanceTiles = 4;

        /// <summary>Radius of the area in tiles - two gives five by five. See the
        /// uncertainties in the class header.</summary>
        public const int TileRadius = 2;

        /// <summary>The hit count: DiceRoll(3, 4) = 3 to 12 (Class6Spells_seg038_3307_DBA). The
        /// reference had a flat 2.</summary>
        internal const int HitDiceCount = 3;

        internal const int HitDiceRange = 4;

        /// <summary>First animated object (ANIMO.GR). The effects below count from here,
        /// exactly as in the reference.</summary>
        private const int AnimationFirstId = UWObjectClassProperties.AnimationFirstId;

        /// <summary>Fire: the same object an impacting fireball leaves behind
        /// (450, "an explosion").</summary>
        public const int ExplosionEffectObjectId = AnimationFirstId + 2;

        /// <summary>Lightning: the same object as on the impact of an Electrical Bolt (453). The
        /// name in the string block is "a splash" and does not quite fit - but the number comes from
        /// the reference and is used the same way in both places there, see
        /// UWRunicMagic.GetProjectileImpactId.</summary>
        public const int LightningEffectObjectId = AnimationFirstId + 5;

        /// <summary>ITEM_FROST 0x1CA, some frost (the second game's Frost).</summary>
        public const int FrostEffectObjectId = AnimationFirstId + 10;

        /// <summary>Animation class 11, the splash of wound_foe and Shockwave's empty squares (the second game's).</summary>
        public const int SplashEffectObjectId = AnimationFirstId + 11;

        /// <summary>The sparkle above a confused creature (455, "a spell effect").</summary>
        public const int SpellEffectObjectId = AnimationFirstId + 7;

        /// <summary>put_effect's height on a creature for a spell's picture: seven eighths of its height (SPELLS.C,
        /// put_effect(target, 7, 4, 0, 7, ...), both games).</summary>
        public const int SpellEffectEighths = 7;

        /// <summary>... and for a wound's splash: two eighths (uw2 SPELLS.C, put_effect(target, effect, 1, splats,
        /// 2, ...)).</summary>
        public const int WoundSplashEighths = 2;

        /// <summary>
        /// put_effect's height on a creature (EFFECT.C, both games): its zpos plus eighths times its COMOBJ height
        /// over eight, that at least 1; SET_Z keeps seven bits.
        /// </summary>
        public static int CreatureEffectZPos(int feetZPos, int comObjHeight, int eighths)
        {
            int eighth = (comObjHeight & 0xFF) >> 3;

            if (eighth == 0)
                eighth = 1;

            return (feetZPos + (byte)(eighth * eighths)) & 0x7F;
        }

        /// <summary>Objects of major class 6 are traps and triggers. Reveal does not touch
        /// them, otherwise it would reveal itself.</summary>
        private const int TrapMajorClass = UWObjectMechanics.TrapMajorClass;

        /// <summary>
        /// Casts an area spell. Returns false if there is none for this minor class
        /// - then the caller has hit a spell we do not know yet.
        /// </summary>
        /// <param name="minorClass">Minor class without the upper bits (GetEffectMinor).</param>
        /// <param name="targetType">The upper bits (GetAreaTargetType).</param>
        /// <remarks>The player's cast and a creature's (nail_area with either caster, SPELLS.C; the
        /// creature's goes through UWCreatureSpellHost).</remarks>
        public bool Cast(int minorClass, int targetType, IUWSpellHost host)
        {
            if ((!host.HasPlayer && !host.Cast.ByCreature) || host.World?.Level == null)
                return false;

            return CastAt(minorClass, targetType, GetCentreTile(host), host);
        }

        /// <summary>
        /// THE AREA AS UW.EXE WALKS IT (the creatures' area spells go through the same code with the
        /// creature as the caster): Class6Spells_seg038_3307_DBA
        /// rolls the hit count DiceRoll(3, 4) and calls the routine that runs code on targets around an object
        /// with distance 4 and radius 2, which moves from the caster's tile four tiles along its
        /// heading and hands the area walk (the same one UWCritterRules cites for the area of a theft or a trespass) the square from centre - 2 with
        /// width and height 5. That routine walks x and y from the corner TO corner + 5, both
        /// inclusive - six tiles each way, centre - 2 to centre + 3, as the original's loop does.
        ///
        /// TILE MODE (target type 0x40, Sheet Lightning and Flame Wind): a tile that is not solid
        /// is struck when RNG % (5 * 5 + 3) lies below the hits left; every stroke uses one hit
        /// (both spells' routines return 1); with hits left after a pass, up to four more passes.
        /// The other target types go through the objects of every tile without a roll and in one
        /// pass, each effect using a hit.
        ///
        /// The reference has a flat 2 hits, one pass, and a filter that skips a tile when the roll is
        /// AT OR BELOW the hits left - the opposite test. We follow UW.EXE, not the reference.
        ///
        /// THE WALK ITSELF IS UWAreaWalk: the target type is
        /// process_area's type, the handler the minor class's (area_spells, SPELLS.C), the caster's
        /// mobile index the source AREA_CRITTERS leaves out. Confusion and Reveal reach the
        /// creatures and objects through the squares' lists, a creature counting on the square of its record.
        /// </summary>
        public bool CastAt(int minorClass, int targetType, UWTilePos centre, IUWSpellHost host)
        {
            if (host.World?.Level == null)
                return false;

            if (minorClass != RevealMinor && minorClass != SheetLightningMinor
                && minorClass != ConfusionMinor && minorClass != FlameWindMinor)
                return false;

            // The dice are the rule set's (magic.areaHits.*).
            UWRulesMagic.AreaHitsRules hits = host.World.Session.Rules.Magic.AreaHits;
            int count = _session.Random.RollDice(hits.Dice, hits.Sides);

            _session.AreaWalk.Square(host.World.Level, centre, TileRadius, count, host.Cast.AttackerIndex,
                targetType, (tile, target) => Apply(minorClass, tile, target, host));

            return true;
        }

        /// <summary>
        /// The centre of the area: four tiles along the player's heading, as gronk_area moves
        /// there with move_along (MoveAlong) from the player's tile and his 256-step heading
        /// (UWHeadings.DegreesToHeadingByte, the yaw truncated as the original's facing is).
        /// </summary>
        public UWTilePos GetCentreTile(IUWSpellHost host)
        {
            return GetCentreTile(host, CentreDistanceTiles);
        }

        /// <summary>The same at another distance - Tremor's five tiles. A CREATURE'S AREA lies along
        /// its own heading from its own tile (gronk_area takes the caster's square and its heading
        /// and fine heading, SPELLS.C; UWCastContext.CasterHeading is the record's FullFacing).</summary>
        public UWTilePos GetCentreTile(IUWSpellHost host, int distanceTiles)
        {
            UWTilePos from = _session.SpellCasting.CasterTile(host);

            int heading = host.Cast.ByCreature
                ? host.Cast.CasterHeading
                : UWHeadings.DegreesToHeadingByte(host.World.Player.ViewYawDegrees);

            return MoveAlong(from, heading, distanceTiles);
        }

        /// <summary>
        /// MOVE_ALONG (UnderworldExhumed UTIL.C): distance tiles from from along
        /// a 256-step heading (0 north, clockwise). The table sine and cosine (the
        /// unblended entry - UWMotionTables.SinCosCoarse) of 0x140 - heading are cut to a byte
        /// (/ 0x80), times the distance, / 0x100, each step TRUNCATED and then, when not zero, one
        /// added away from zero. Off the axes the centre lies further out than a rounded one: a
        /// sideways share of 0.26 to 0.37 of four tiles gives two, not one. Also the creatures' area spells.
        /// </summary>
        public static UWTilePos MoveAlong(UWTilePos from, int heading, int distance)
        {
            int x = from.X;
            int y = from.Y;

            MoveAlong(ref x, ref y, heading, distance);

            return new UWTilePos(x, y);
        }

        /// <summary>The same step on a coordinate pair of any unit - find_wall_coll walks in sixteenths of an eighth
        /// (UWPlayerAttack.FindWallCollision).</summary>
        public static void MoveAlong(ref int x, ref int y, int heading, int distance)
        {
            UWMotionTables.SinCosCoarse(((MoveAlongQuarterTurn - heading) & 0xFF) << 8, out int sin, out int cos);

            x += MoveAlongStep(cos, distance);
            y += MoveAlongStep(sin, distance);
        }

        /// <summary>move_along's 0x140: the compass heading turned into the sine table's angle.</summary>
        private const int MoveAlongQuarterTurn = 0x140;

        private static int MoveAlongStep(int table, int distance)
        {
            int step = (short)((table / 0x80) * distance) / 0x100;

            if (step > 0)
                step++;
            else if (step < 0)
                step--;

            return step;
        }

        /// <summary>
        /// Casts a TARGET SPELL of class 7 on the creatures in the area in front of the player,
        /// instead of on a clicked target.
        ///
        /// WHAT FOR: a class 7 spell has no clicked target in the original - neither from an
        /// item, where the potion is drunk at once, nor from runes (Ally on an acid slug). It takes
        /// effect on the creatures in front of the player.
        ///
        /// THE AREA IS THE SAME AS FOR THE AREA SPELLS: centre four tiles ahead,
        /// radius two. It thus covers tiles TWO to SIX - the own tile and the one directly
        /// in front do NOT belong to it. An enemy in melee range lies on the boundary at two tiles
        /// and, depending on position, is sometimes inside and sometimes outside, so it is NOT
        /// reliably hit. That is the edge of the area, not a special rule. All of this fits the
        /// numbers the reference gives for its area spells.
        ///
        /// EXACTLY ONE CREATURE IS HIT, even if several stand in the area - see
        /// TargetSpellMaxEffects. So the order below alone decides WHICH.
        ///
        /// WHICH ONE: THE FIRST IN process_area's ORDER (UnderworldExhumed SPELLS.C, nail_1area ->
        /// gronk_area): the square from centre - 2 to centre + 3 on both axes (x0 = centre - 2,
        /// width 5, the loops run to x0 + 5 inclusive), x ascending and within it y ascending, each
        /// tile's creatures in list order; the first the spell counts on takes it. With two goblins
        /// two and five tiles ahead in an east-west row, facing east the NEAR one is hit, facing west
        /// the FAR one, i.e. always the western one.
        ///
        /// THE CREATURES COME FROM THE SQUARES' LISTS: UWAreaWalk with count 1 and type
        /// AREA_CRITTERS (all five class 7 entries of spells[], SPELLS.C, carry flags 0), the player
        /// as the source it leaves out. A creature belongs to the square of its record, and within
        /// one square the list order decides.
        ///
        /// A SPELL THAT FINDS NOTHING TO ACT ON PASSES ON: Smite Undead on a living creature
        /// (sp_ward_undead returns 0) does not use the count, so the first UNDEAD creature in the
        /// walk takes it (UWTargetSpellRules.Result.Missed).
        ///
        /// NO RANDOM FILTER: that belongs to the tile pass of the area spells, which do
        /// something per tile. This is about creatures, and they are rare enough anyway.
        /// </summary>
        public bool CastTargetSpellInArea(int minorClass, IUWSpellHost host)
        {
            if (!host.HasPlayer || host.World?.Level == null)
                return false;

            _session.AreaWalk.Square(host.World.Level, GetCentreTile(host), TileRadius, TargetSpellMaxEffects,
                UWCritterBrain.PlayerIndex, UWAreaWalk.Critters, (tile, target) =>
                {
                    if (target == null)
                        return false;

                    UWTargetSpellRules.Result result = host.World.Creatures.CastTargetSpell(host.World.Creatures.IndexOf(target), minorClass);

                    if (result == UWTargetSpellRules.Result.Missed)
                        return false;

                    // The picture only where the spell took (UWTargetSpellRules.Result).
                    if (result == UWTargetSpellRules.Result.Shown)
                        host.World.Objects.ShowEffectAt(target, SpellEffectObjectId, EffectSeconds);

                    return true;
                });

            return true;
        }

        /// <summary>
        /// This many creatures a target spell from an item hits: EXACTLY ONE, even with several
        /// enemies in view (the poison potion's effect appears on only one). The
        /// class 6 area spells, by contrast, roll a hit count of DiceRoll(3, 4) - see CastAt.
        /// </summary>
        private const int TargetSpellMaxEffects = 1;

        /// <summary>The minor class's action on one square of the walk (area_spells, SPELLS.C), with
        /// the object the walk hands over (none for the random squares). True when it took effect -
        /// false means the square or the object had nothing to offer and does not count against the
        /// hit count.
        ///
        /// THE COUNT STOPS AT THE OBJECT THAT USES IT UP (process_area, UnderworldExhumed
        /// SPELLS.C: count is decremented per object and the walk returns at
        /// once), so Confusion on a crowded tile does not take more creatures than the count allows.
        /// UWAreaWalk keeps the count.</summary>
        private bool Apply(int minorClass, UWTile tile, UWObject? target, IUWSpellHost host)
        {
            switch (minorClass)
            {
                case SheetLightningMinor:
                    // DiceRoll(6, 5), so 6 to 30, of type 3, pure magic (DamageObjectsInTile with
                    // kind 2: tables 9D3/9D5/9D7). The flash at a random height (sp_sheet_light).
                    // THE ORIGINAL'S ORDER of the rolls (uw1 combat/SPELLS.C:306-317): build_new_obj's height, the square's
                    // damage, then add_animobj's start frame, rand() % 4 - each bolt starts on a frame of its own,
                    // so the bolts do not flicker in step. The second game's SheetLightning rolls it the same way.
                    SheetLightning(host.World, tile, host.Cast.AttackerIndex);

                    return true;

                case FlameWindMinor:
                    return FlameWind(tile, host);

                case ConfusionMinor:
                    return Confuse(target, host);

                case RevealMinor:
                    return Reveal(target, host);

                default:
                    return false;
            }
        }

        /// <summary>
        /// Flame Wind: fire not only on the tile hit, but in a CROSS around it -
        /// centre plus the four neighbours. That is why the spell reaches further than the area
        /// suggests.
        ///
        /// THE PICTURE IS ONE EXPLOSION on the struck tile, at a random height, with three to five
        /// flames scattered around it; the cross only takes the damage, solid tiles included
        /// (sp_meteor and fireball_effect, UnderworldExhumed SPELLS.C and EFFECT.C).
        /// </summary>
        private bool FlameWind(UWTile tile, IUWSpellHost host)
        {
            int x = tile.X;
            int z = tile.Z;

            Explosion(host.World.Presentation, tile);

            BurnAt(x, z, host);
            BurnAt(x + 1, z, host);
            BurnAt(x - 1, z, host);
            BurnAt(x, z + 1, host);
            BurnAt(x, z - 1, host);

            return true;
        }

        /// <summary>Deals the fire to everything on a tile of the cross. DamageObjectsInTile_seg038_3307_182A
        /// rolls the dice anew FOR EVERY OBJECT of the tile's list and charges the caster - and that
        /// list holds the loose objects and, while playing, the player himself (see
        /// UWObjectDamageRules).</summary>
        private void BurnAt(int x, int z, IUWSpellHost host)
        {
            if (x < 0 || z < 0 || x >= MapSize || z >= MapSize)
                return;

            // DiceRoll(10, 6), so 10 to 60, of type 0x0B, fire - it bounces off a fire elemental
            // (DamageObjectsInTile with kind 1). The dice are the rule set's (magic.flameWind.*).
            UWRulesMagic.FlameWindRules flame = host.World.Session.Rules.Magic.FlameWind;

            StrikeTile(x, z, flame.Dice, flame.Sides, UWDamageTypes.Fire, host);
        }

        /// <summary>
        /// UWTileBlastRules on the tile (IUWWorldBlows.StrikeTile). The player's own spell strikes him too
        /// when his tile is in the area (PlacePlayerInTile keeps him in
        /// the tile list), and the loose objects there are worn down. The hits are charged to the
        /// caster (UWCastContext.AttackerIndex): the player's as the projectile's blast charges
        /// them, a creature's to that creature.
        /// </summary>
        private void StrikeTile(int x, int z, int diceCount, int diceRange, int damageType,
            IUWSpellHost host)
        {
            host.World.Blows.StrikeTile(new UWTilePos(x, z), diceCount, diceRange, damageType,
                host.Cast.AttackerIndex);
        }

        /// <summary>This long an effect of an area spell stays in the world when the rule gives no
        /// time of its own - as with a projectile impact.</summary>
        public const float EffectSeconds = 0.7f;

        /// <summary>An effect picture in a tile for a moment, at a fine spot (eighths, 0 to 7) and a
        /// height in zpos steps - for seconds when given (EffectSeconds otherwise), its animation
        /// starting on startFrame.
        /// The presentation keeps the guards: no level, or a tile off the map, shows nothing.</summary>
        private void ShowEffect(int tileX, int tileY, int fineX, int fineY, int zPos,
            int effectObjectId, IUWSpellHost host, float seconds = -1f, int startFrame = 0)
        {
            host.World.Presentation.ShowEffect(effectObjectId,
                new UWSpot(new UWTilePos(tileX, tileY), fineX, fineY, zPos),
                seconds > 0f ? seconds : EffectSeconds, startFrame);
        }

        /// <summary>Tiles per side of a level map.</summary>
        private const int MapSize = 64;

        /// <summary>sp_sheet_light's add_animobj start frame: rand() % 4.</summary>
        private const int LightningStartFrames = 4;

        /// <summary>CreateObj's fine position for a new object: 3, 3 (MAPADDR.C).</summary>
        public const int NewObjectFine = 3;

        /// <summary>The ceiling in zpos steps; build_new_obj rolls below it.</summary>
        private const int CeilingZPos = 0x80;

        /// <summary>
        /// build_new_obj and add_animobj, BOTH GAMES' (the second game's area spells and special weapon
        /// use the same code): the picture at CreateObj's fine spot 3, 3 and a
        /// random height between the floor and the ceiling (RollStrikeZPos), from startFrame, for EffectSeconds. Returns
        /// the height, which the flames of Flame Wind scatter around. The caller rolls a start frame where its game does (the first
        /// game's Sheet Lightning after the damage, the second game's before the height).
        /// </summary>
        public int StrikePicture(IUWPresentation presentation, UWTile tile, int effectObjectId, int startFrame)
        {
            int zPos = RollStrikeZPos(tile.FloorHeight >> 1);

            presentation.ShowEffect(effectObjectId, new UWSpot(new UWTilePos(tile.X, tile.Z), NewObjectFine, NewObjectFine, zPos),
                EffectSeconds, startFrame);

            return zPos;
        }

        /// <summary>
        /// sp_sheet_light, BOTH GAMES' ONE (uw1 combat/SPELLS.C:306, uw2 :277 the same): the lightning's height, damage_square kind 2 - the rule set's dice (magic.sheetLightning.*),
        /// pure magic, charged to attacker - then the picture from add_animobj's start frame rand() % 4, in that order.
        /// </summary>
        public void SheetLightning(IUWWorld world, UWTile tile, int attacker)
        {
            int boltZ = RollStrikeZPos(tile.FloorHeight >> 1);
            UWRulesMagic.SheetLightningRules lightning = world.Session.Rules.Magic.SheetLightning;

            world.Blows.StrikeTile(new UWTilePos(tile.X, tile.Z), lightning.Dice, lightning.Sides, UWDamageTypes.Magic, attacker);
            world.Presentation.ShowEffect(LightningEffectObjectId, new UWSpot(new UWTilePos(tile.X, tile.Z), NewObjectFine, NewObjectFine, boltZ),
                EffectSeconds, _session.Random.Next(LightningStartFrames));
        }

        /// <summary>An explosion on the square (build_new_obj of ITEM_EXPLOSION_1C2 and fireball_effect's flames around it),
        /// both games': the first game's Flame Wind, the second game's sp_meteor and the special weapon's fireball. Returns
        /// the explosion's height.</summary>
        public int Explosion(IUWPresentation presentation, UWTile tile)
        {
            int zPos = StrikePicture(presentation, tile, ExplosionEffectObjectId, 0);

            ScatterFlames(presentation, tile.X, tile.Z, zPos);

            return zPos;
        }

        /// <summary>build_new_obj's height: the floor's zpos (tile height * 8) plus rand % (0x80 -
        /// z) while it is below the ceiling.</summary>
        public int RollStrikeZPos(int floorZPos)
        {
            return floorZPos < CeilingZPos ? floorZPos + _session.Random.Next(CeilingZPos - floorZPos) : floorZPos;
        }

        /// <summary>fireball_effect (EFFECT.C) around the explosion in the middle of the tile - the
        /// rule is UWExplosionRules.ScatterFlames, shared with the fireball's impact.</summary>
        public void ScatterFlames(IUWPresentation presentation, int tileX, int tileY, int zPos)
        {
            foreach (UWExplosionRules.Flame flame in _session.ExplosionRules.ScatterFlames(ExplosionEffectObjectId,
                NewObjectFine, NewObjectFine, zPos))
                presentation.ShowEffect(flame.ObjectId, new UWSpot(new UWTilePos(tileX, tileY), flame.FineX, flame.FineY, flame.ZPos),
                    UWExplosionRules.LengthToSeconds(flame.LengthTicks), flame.StartFrame);
        }

        internal const int FlameDiceCount = 10;

        internal const int FlameDiceRange = 6;

        internal const int LightningDiceCount = 6;

        internal const int LightningDiceRange = 5;

        /// <summary>Confuses the creature the walk hands over (sp_confusion). Counts per creature,
        /// not per tile - the reference does the same. A creature without a body to take it
        /// (UWTargetSpellRules.Result.Missed) does not count.</summary>
        private bool Confuse(UWObject? creature, IUWSpellHost host)
        {
            if (creature == null)
                return false;

            UWTargetSpellRules.Result result = host.World.Creatures.Confuse(host.World.Creatures.IndexOf(creature));

            if (result == UWTargetSpellRules.Result.Missed)
                return false;

            // A resisted Confusion still counts (sp_confusion returns 1), without the picture.
            if (result == UWTargetSpellRules.Result.Shown)
                host.World.Objects.ShowEffectAt(creature, SpellEffectObjectId, EffectSeconds);

            return true;
        }

        /// <summary>
        /// Reveal: fires the look trigger on everything on the tile, without having to
        /// look at it.
        ///
        /// That is the entire effect of the spell, and it is narrower than the name
        /// suggests: it briefly raises the SEARCH skill to 0x2D and fires the
        /// look triggers in range. Where none is attached, Reveal does nothing - on level 1
        /// there is exactly one, and it has no search check at all. In the whole game the
        /// spell is worthwhile at nine spots.
        ///
        /// A message only appears if a text trap is behind the trigger. Most
        /// are terrain or create-object traps: there the world changes, the
        /// message window shows nothing.
        ///
        /// Traps and triggers themselves are left out, otherwise the spell would reveal itself
        /// (sp_true_sight returns 0 for MAJOR_TRAP). The walk (UWAreaWalk, AREA_OBJECTS) goes over
        /// a copy of each square's list, because a fired trap can put objects into the tile.
        /// </summary>
        private bool Reveal(UWObject? obj, IUWSpellHost host)
        {
            if (obj == null || UWObjectIds.Major(obj.ID) == TrapMajorClass)
                return false;

            return host.FireLookTrigger(obj, UWTrapRules.RevealSearchSkill);
        }

    }
}
