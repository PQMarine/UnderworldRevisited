#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT A MISSILE'S HIT DOES, in numbers: the hit maths of MissileAttackHit_seg022_14BF
    /// (missile_newhit -> missile_thwack -> do_damage, UnderworldExhumed motion/OBJPHYS.C and
    /// combat/COMBAT.C). They live here so the self-check can pin them (group MissileHit); the
    /// flight (UWProjectileFlight) keeps the picture, UWMissiles
    /// carries the answers out in the game - sounds, damage, flash, impact.
    /// </summary>
    public sealed class UWMissileHitRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.MissileHitRules).</summary>
        public UWMissileHitRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The first missile objects: major class 0, minor class 1 - the only ones that
        /// hurt what they hit (ObjectUse class 0 minor 1 -> seg029_29EE_AD).</summary>
        public const int FirstMissileObjectId = 0x10;

        public const int LastMissileObjectId = 0x1F;

        /// <summary>Whether a flying thing of this id hurts what it hits: a missile object (arrow,
        /// bolt, sling stone, spell missile), not a thrown sword or a barrel knocked loose. One rule
        /// for the hit and for the throw's typed damage (UWPlayerThrow).</summary>
        public static bool HurtsWhatItHits(int itemId)
        {
            return itemId >= FirstMissileObjectId && itemId <= LastMissileObjectId;
        }

        /// <summary>A fireball or lightning bolt detonates at rest: its picture belongs to that, not
        /// to the hit (UWObjectDamageRules.TryGetBlast).</summary>
        public static bool Detonates(int itemId)
        {
            return UWObjectDamageRules.TryGetBlast(itemId, out int _, out int _, out int _);
        }

        /// <summary>The missile's damage after the armour of the part it struck (do_damage labels
        /// A04-A10 through UWCritterCombat.SubtractArmour) - for a creature and for an object.</summary>
        public static int DamageAfterArmour(int damage, int armour)
        {
            return UWCritterCombat.SubtractArmour(damage, armour);
        }

        /// <summary>TWO HIT SOUNDS: missile_thwack plays the hit
        /// effect on the struck mobile, then do_damage plays it again louder by the damage BEFORE
        /// the armour (UnderworldExhumed combat/COMBAT.C). This is that second volume - the blows'
        /// own (UWAttackResolution.HitVolume).</summary>
        public static int HitSoundVolume(int damageBeforeArmour)
        {
            return UWAttackResolution.HitVolume(damageBeforeArmour);
        }

        /// <summary>NO TRACE WHEN THE ARMOUR SWALLOWS IT: do_damage (COMBAT.C) returns before the
        /// blood or the flash when the damage after the armour is 0, as the blows already do. A
        /// resistance does not count: it is asked later, in damage_item, so a ghost struck by acid
        /// still flashes. The
        /// player's own hit report to the eyes follows the same test.</summary>
        public static bool LeavesTrace(int damageAfterArmour)
        {
            return damageAfterArmour > 0;
        }

        /// <summary>The missile's box against the player's body: pickloc of the missile from its z
        /// to its z plus its COMOBJ height (UWArmourProtection.PickBodyPart, which may draw from
        /// the session's generator in the unclear middle).</summary>
        public int PickPlayerBodyPart(int playerFeet, int playerBodyHeight, int missileZ, int missileHeight)
        {
            return _session.ArmourProtection.PickBodyPart(playerFeet, playerFeet + playerBodyHeight, missileZ,
                missileZ + missileHeight);
        }

        /// <summary>The owner byte (last_hit, record byte 0x12) of the player's missile: his mobile
        /// index. 0 is nobody's (a trap's), above 1 a creature's index.</summary>
        public const int PlayerOwner = 1;

        /// <summary>
        /// WHOM A MISSILE'S HIT IS CHARGED TO: its owner byte, as damage_critter takes who from the
        /// missile's last_hit (UnderworldExhumed critter/AI.C:1474-1476) - the player, a creature's
        /// index, or nobody (UWBlow.Nobody) for a trap's, whose owner missile_fire leaves 0
        /// (combat/MISSILE.C:245-300). This is the one rule for every flight, as in the original, so
        /// a trap's missile does not count as the player's.
        /// </summary>
        public static int AttackerOf(int owner)
        {
            if (owner == PlayerOwner)
                return UWCritterBrain.PlayerIndex;

            return owner > PlayerOwner ? owner : UWBlow.Nobody;
        }

        /// <summary>
        /// WALKING INTO A MISSILE HURTS, WHOSEVER IT IS: do_objhit uses a struck object whose COMOBJ
        /// usable bit is set (byte 6 bit 1, UWCommonObjectProperties.UsedWhenThrown - the missiles
        /// 0x10-0x17) on the mover, and UseObj runs missile_newhit for a missile object with the
        /// mover as what it hit (UnderworldExhumed motion/OBJPHYS.C:141-200, obj/USEITEMS.C:90-92),
        /// charged to the missile's owner (AttackerOf). It holds for every such flight the player walks into,
        /// not only his own.
        /// </summary>
        public static bool HurtsWhoWalksIntoIt(int itemId, bool usable)
        {
            return usable && HurtsWhatItHits(itemId);
        }

        /// <summary>The eighths beyond the two radii the player may be from a missile and still be
        /// touching it (InTouchReach).</summary>
        public const int TouchSlackEighths = 1;

        /// <summary>
        /// HOW OFTEN A MISSILE THE PLAYER PRESSES AGAINST STRIKES HIM: in the original on every
        /// motion step that meets it (do_objhit, UnderworldExhumed motion/OBJPHYS.C:141-200), and the
        /// player's motion runs once per drawn frame - against a missile held by Freeze Time he dies
        /// fast (the arrow stays as it is and the damage is not
        /// small). Ours strikes at a fixed rate instead, at most once per this many PIT ticks while the
        /// motion meets the missile: 8, 1/32 s, the rate of the lava's rolls, which is what the
        /// original reaches in DOSBox (Docs/DEVIATIONS.md, Rules: nothing hangs on the
        /// frame rate). Without the freeze the push sends the missile off after the first hit anyway.
        /// </summary>
        public const int WalkInHitIntervalTicks = 8;

        /// <summary>A meeting strikes when no walk-in hit of this missile came within the interval
        /// (lastHit -1: none yet).</summary>
        public static bool WalkInHitDue(long now, long lastHit)
        {
            return lastHit < 0 || now - lastHit >= WalkInHitIntervalTicks;
        }

        /// <summary>
        /// THE PLAYER STILL TOUCHES THE MISSILE: his box (his COMOBJ radius, not the scan's shrunk
        /// one) and the missile's within one eighth more across, their heights overlapping. It only
        /// keeps the contact at the LAUNCH from striking until he is out of
        /// this reach; a walk-in strikes on every meeting at the fixed rate WalkInHitIntervalTicks, as
        /// the original on every step.
        /// </summary>
        public static bool InTouchReach(int playerX8, int playerY8, int playerFeet, int playerRadius, int playerHeight,
            int missileX8, int missileY8, int missileZ, int missileRadius, int missileHeight)
        {
            int reach = playerRadius + missileRadius + TouchSlackEighths;
            int dx = playerX8 - missileX8;
            int dy = playerY8 - missileY8;

            if (dx > reach || -dx > reach || dy > reach || -dy > reach)
                return false;

            // A missile of height 0 is a point one unit high (the scan's record, CreateColllisionRecord).
            int top = missileZ + (missileHeight > 0 ? missileHeight : 1);

            return top >= playerFeet && missileZ <= playerFeet + playerHeight;
        }

        /// <summary>The player's own missile (AttackerOf is the player): his impact sound, his hits
        /// reported to the eyes (by the owner byte).</summary>
        public static bool IsPlayersOwn(int owner)
        {
            return owner == PlayerOwner;
        }

        /// <summary>
        /// WHO THE COMBAT MUSIC HEARS A MISSILE'S HIT ON THE PLAYER FROM: damage_critter
        /// (UnderworldExhumed critter/AI.C:1458-1515) takes who from the missile's last_hit. A
        /// CREATURE'S (who above 1) starts the music like its blow - MUSIC_DANGER or MUSIC_COMBAT for
        /// the player, damage or not. THE PLAYER'S OWN (who 1) runs
        /// the first branch, as for a creature he hits: MUSIC_FOE_HURT or MUSIC_COMBAT by his own hit
        /// points (in the original, walking into his own arrow during Freeze
        /// Time starts the combat music). A trap's (who 0) plays nothing.
        /// </summary>
        public static UWDamageMusic MusicFor(int owner)
        {
            if (owner == PlayerOwner)
                return UWDamageMusic.Player;

            return owner > PlayerOwner ? UWDamageMusic.Creature : UWDamageMusic.None;
        }

        /// <summary>THE FLASH AT THE MISSILE'S HEIGHT on a struck object: missile_thwack sets hitz to
        /// the missile's z plus half its height and do_damage puts the flash there - for a door no
        /// lower than its own z + 2 (COMBAT.C).</summary>
        public static int ObjectFlashZ(int missileZ, int missileHeight, bool door, int objectZ)
        {
            int hitZ = missileZ + (missileHeight / 2);

            if (door && objectZ > hitZ)
                hitZ = objectZ + 2;

            return hitZ;
        }

        /// <summary>The orb rock: thrown, it does nothing to what it strikes but Tybal's orb
        /// (UWTybalOrbRules.SmashOrb).</summary>
        public static bool IsOrbRock(int itemId)
        {
            return itemId == UWObjectMechanics.OrbRockObjectId;
        }

        /// <summary>The orb rock thrown at Tybal's orb smashes it.</summary>
        public static bool SmashesOrb(int missileId, int targetId)
        {
            return IsOrbRock(missileId) && targetId == UWObjectMechanics.TyballOrbObjectId;
        }
    }
}
