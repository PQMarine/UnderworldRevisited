#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// EVERYTHING ON ONE SQUARE TAKES A BLOW OF ITS OWN - the explosion of a fireball or lightning bolt and every square of
    /// Sheet Lightning and Flame Wind (UW.EXE DamageObjectsInTile_seg038_3307_182A, damage_square in UnderworldExhumed
    /// combat/SPELLS.C:864-878; the rules in UWObjectDamageRules).
    ///
    /// WHO IS STRUCK: the square's list in its order as it was before the first blow (UWAreaWalk.DamageSquare) - nothing the
    /// blast itself puts there is struck by it -, the player at its head when his feet stand there (the motion core's tile).
    /// No square test: a wall square's list is struck too (Flame Wind's cross).
    /// - A CREATURE: its actor's body takes UWBlow.Blast through the world (no armour; the dying one too); the roll
    ///   before the blow; a creature without an actor (the void's drifting ones) is passed over without a roll.
    /// - A DOOR OR A CHEST WITH A BODY (UWBodies, by the data): word 0 bit 13 protects; the roll; a broken one is
    ///   passed over; else the blow through the world.
    /// - A DOOR WITHOUT A BODY (one in a wall square): its record wears and bursts open (UWDoorRecord) with OpenDoor's sound.
    /// - A LOOSE THING: worn (UWObjectDamageRules.Wear); at 0 it is destroyed (UWThingDestruction).
    /// NO FLASH, NO BLOOD, NO EYES: damage_square hands each object straight to damage_item; the hit effects are do_damage's.
    /// Each body is struck once (the 'done' set), a creature listed twice too.
    /// </summary>
    public sealed class UWTileBlastRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.TileBlastRules).</summary>
        public UWTileBlastRules(UWGameSession session)
        {
            _session = session;
        }

        /// <param name="attacker">Whom the struck creatures hold responsible: a creature's index, UWCritterBrain.PlayerIndex,
        /// or UWBlow.NoBlastAttacker (-1) for nobody.</param>
        public void Strike(IUWWorld? world, UWTilePos tile, int diceCount, int diceRange,
            int damageType, int attacker)
        {
            UWLevel? level = world != null ? world.Level : null;
            UWTile? levelTile = level != null ? level.GetTile(tile.X, tile.Y) : null;

            if (world == null || level == null || levelTile == null)
                return;

            HashSet<UWBody> done = new HashSet<UWBody>();
            UWSessionWorld? session = world.Session != null ? world.Session.World : null;
            UWCommonObjectProperties? common = world.Data != null ? world.Data.GameData.CommonObjectProperties : null;

            UWAreaWalk.DamageSquare(levelTile,
                () => StrikePlayer(world, tile, diceCount, diceRange, damageType),
                obj =>
                {
                    if (obj is UWNpc)
                        StrikeCreature(world.Blows, session, obj, diceCount, diceRange, damageType, attacker, done);
                    else
                        StrikeObject(world, session, level, tile, common, obj, diceCount, diceRange,
                            damageType, attacker, done);
                });
        }

        private void StrikeCreature(IUWWorldBlows blows, UWSessionWorld? session, UWObject npc, int diceCount,
            int diceRange, int damageType, int attacker, HashSet<UWBody> done)
        {
            UWCreatureActor? actor = session != null ? session.Actors.ActorOf(npc) : null;
            UWBody? body = actor != null ? actor.Body : null;

            if (actor == null || body == null || !body.TakesBlows || !done.Add(body))
                return;

            blows.Damage(UWDamageTarget.Creature(actor.Index, body),
                UWBlow.Blast(_session.Random.RollDice(diceCount, diceRange), damageType, attacker));
        }

        private void StrikeObject(IUWWorld world, UWSessionWorld? session, UWLevel level,
            UWTilePos tile, UWCommonObjectProperties? common, UWObject obj, int diceCount, int diceRange,
            int damageType, int attacker, HashSet<UWBody> done)
        {
            // WORD 0 BIT 13 PROTECTS (DamageObjectAndDoors) - a door too, whatever its hit points.
            if (obj.DoorDirection)
                return;

            UWBody? body = session != null ? session.Bodies.Of(obj, session.Actors, level) : null;
            int roll = _session.Random.RollDice(diceCount, diceRange);

            if (body != null)
            {
                if (body.Health.IsDestroyed || !done.Add(body))
                    return;

                world.Blows.Damage(UWDamageTarget.ObjectOf(null, body), UWBlow.Blast(roll, damageType, attacker));

                return;
            }

            UWCommonObjectProperties.Entry entry = default;

            if (common == null || !common.TryGet(obj.ID, out entry))
                return;

            int damage = _session.DamageTypes.Scale(entry.Resistances, roll, damageType);

            // A DOOR WITHOUT A BODY - one in a wall square: its record takes damage_object and remove_object and stays a door.
            if (UWObjectIds.IsDoor(obj.ID))
            {
                UWDoorRecord door = new UWDoorRecord(obj);

                if (door.Wear(_session.ObjectDamageRules, damage, entry.QualityClass) && door.BurstOpen())
                    _session.Ports.World?.PlayDoorBurst(obj, tile);

                return;
            }

            if (!_session.ObjectDamageRules.Wear(obj.Quality, damage, entry.QualityClass, false, out int quality))
            {
                obj.Quality = (ushort)quality;

                return;
            }

            obj.Quality = 0;

            _session.ThingDestruction.Destroy(world, tile, obj, damageType);
        }

        private void StrikePlayer(IUWWorld world, UWTilePos tile, int diceCount, int diceRange, int damageType)
        {
            // The player's tile is the motion core's; without a body nobody is struck.
            if (world.Player.FeetSpot.Tile != tile)
                return;

            // Plain damage of the blast's type, no armour, no halving; the player keeps no attacker.
            world.Blows.Damage(UWDamageTarget.ThePlayer,
                UWBlow.ToPlayer(UWDamageRequest.Blast(_session.Random.RollDice(diceCount, diceRange), damageType)));
        }
    }
}
