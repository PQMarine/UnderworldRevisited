#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S RUNE TRAPS (Underworld Exhumed uw2 obj/USEITEMS.C UseRune,
    /// motion/OBJPHYS.C's UseObj of a usable object a body runs into, combat/SPELLS2.C creat_spell's cases 2 and 3).
    /// Rune of Flame and Rune of Stasis put a flam rune (0x19E) or a tym rune (0x19F) in front of the caster; the two are
    /// usable (COMOBJ byte 6 bit 1) and not solid, so a body that runs into one uses it (UWMotionCore.CollideObjects
    /// hands it to the world's UseOnMover) and walks on:
    ///
    ///   flam rune   3d4 + 4 of plain fire (type 8) on whoever touched it, nobody's blow; the rune turns into the
    ///               explosion 0x1C2 with its flames (fireball_effect)
    ///   tym rune    the player is paralysed for 4 to 19 (the counter the frame loop takes down once a second) and
    ///               reads "You feel your limbs stiffen. You are unable to move."; a creature is held as by the spell
    ///               (hit_critter_goal: goal 15 for 0x40 + 0..63 * 4, attitude 1, unless it resists); the rune goes
    /// </summary>
    public sealed class UWRuneRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.RuneRulesUw2).</summary>
        public UWRuneRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        public const int FlameRuneId = 0x19E;

        public const int StasisRuneId = 0x19F;

        /// <summary>UseRune's rollem(3, 4) + 4.</summary>
        public const int FlameDice = 3;

        public const int FlameSides = 4;

        public const int FlameBonus = 4;

        /// <summary>damage_item's type 8: plain fire.</summary>
        public const int FlameDamageType = UWDamageTypes.PlainFire;

        /// <summary>"You feel your limbs stiffen.  You are unable to move." (block 1, 0x163 + 1).</summary>
        public const int StiffenString = 0x163 + 1;

        /// <summary>The explosion the flam rune turns into (ITEM_EXPLOSION_1C2).</summary>
        public const int ExplosionId = UWExplosionRules.ExplosionObjectId;

        /// <summary>creat_spell puts a rune at the caster's height + 12.</summary>
        public const int PlacedAbove = 12;

        public static bool IsRune(int objectId)
        {
            return objectId == FlameRuneId || objectId == StasisRuneId;
        }

        /// <summary>The player's paralysis: (rand() &amp; 0xF) + 4.</summary>
        public static int PlayerParalysis(int random)
        {
            return (random & 0xF) + 4;
        }

        /// <summary>A creature's hold: ((rand() &amp; 0x3F) &lt;&lt; 2) + 0x40.</summary>
        public static int CreatureHoldTime(int random)
        {
            return ((random & 0x3F) << 2) + 0x40;
        }

        /// <summary>
        /// UseRune: creature touched rune, or the player when it is null. The rune leaves the world either way.
        /// </summary>
        public void Touch(UWObject rune, UWObject? creature, IUWSpellHost host)
        {
            if (rune == null || host.World == null || !IsRune(rune.ID))
                return;

            if (rune.ID == FlameRuneId)
            {
                BurnFlameRune(rune, creature, host);

                return;
            }

            int random = _session.Random.Next(UWOriginalRandom.Range);

            if (creature != null)
                _session.TargetSpellRulesUw2.HitCritterGoal(creature, host, UWTargetSpellRulesUw2.HeldGoal, UWTargetSpellRulesUw2.UpsetAttitude,
                    CreatureHoldTime(random));
            else if (host.HasPlayer && host is IUWSpellHostUw2 player)
            {
                player.Record.SetParalysis(PlayerParalysis(random));
                host.World.Presentation.AddGeneralMessage(StiffenString);
            }

            host.World.Objects.Remove(rune);
        }

        /// <summary>The flam rune: the burn on whoever touched it, then the explosion with its flames where the rune lay.</summary>
        private void BurnFlameRune(UWObject rune, UWObject? creature, IUWSpellHost host)
        {
            int damage = _session.Random.RollDice(FlameDice, FlameSides) + FlameBonus;

            if (creature != null)
            {
                UWLevel? level = host.World.Level;
                int index = level != null ? UWAreaWalk.MobileIndexOf(level, creature) : -1;

                if (index >= 0)
                    host.World.Blows.Damage(UWDamageTarget.Creature(index), UWBlow.Trap(damage, FlameDamageType));
            }
            else if (host.HasPlayer)
                host.World.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Plain(damage, FlameDamageType)));

            UWTilePos tile = new UWTilePos(rune.TileX, rune.TileY);
            IUWPresentation presentation = host.World.Presentation;

            presentation.ShowEffect(ExplosionId, new UWSpot(tile, rune.XPos, rune.YPos, rune.ZPos),
                UWExplosionRules.LengthToSeconds(UWExplosionRules.ExplosionLengthTicks));

            foreach (UWExplosionRules.Flame flame in _session.ExplosionRules.ScatterFlames(ExplosionId, rune.XPos, rune.YPos, rune.ZPos))
                presentation.ShowEffect(flame.ObjectId, new UWSpot(tile, flame.FineX, flame.FineY, flame.ZPos),
                    UWExplosionRules.LengthToSeconds(flame.LengthTicks), flame.StartFrame);

            host.World.Objects.Remove(rune);
        }
    }
}
