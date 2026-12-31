using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The missile's hit maths (UWMissileHitRules). Pinned over the rule itself: which flying things hurt, which detonate,
    /// the armour, the easy halving and the shake level for the player, the second hit sound's
    /// volume, the trace, the music and the shake by launcher, the flash height on an object and
    /// a door, and the orb rock. Draw-free: the player's body part is asked only in the two clear
    /// cases, which never roll.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckMissileHit()
        {
            Check.Group("Missile hit (UWMissileHitRules, the maths of MissileAttackHit_seg022_14BF)");

            ExpectBool("missile: 0x0F, just below the missiles, does not hurt what it hits",
                UWMissileHitRules.HurtsWhatItHits(0x0F), false);
            ExpectBool("missile: 0x10, the first missile object, does", UWMissileHitRules.HurtsWhatItHits(0x10), true);
            ExpectBool("missile: 0x1F, the last one, does", UWMissileHitRules.HurtsWhatItHits(0x1F), true);
            ExpectBool("missile: 0x20 does not", UWMissileHitRules.HurtsWhatItHits(0x20), false);
            ExpectBool("missile: the orb rock does not (it smashes the orb only)",
                UWMissileHitRules.HurtsWhatItHits(UWObjectMechanics.OrbRockObjectId), false);

            ExpectBool("detonates: the fireball", UWMissileHitRules.Detonates(UWObjectDamageRules.FireballObjectId), true);
            ExpectBool("detonates: the lightning bolt", UWMissileHitRules.Detonates(UWObjectDamageRules.LightningBoltObjectId), true);
            ExpectBool("detonates: an arrow does not", UWMissileHitRules.Detonates(0x10), false);

            ExpectInt("armour: 7 damage less armour 3 leaves 4", UWMissileHitRules.DamageAfterArmour(7, 3), 4);
            ExpectInt("armour: armour equal to the damage swallows it", UWMissileHitRules.DamageAfterArmour(5, 5), 0);
            ExpectInt("armour: more armour than damage leaves 0, not less", UWMissileHitRules.DamageAfterArmour(2, 9), 0);
            ExpectBool("trace: none when the armour swallows the hit", UWMissileHitRules.LeavesTrace(0), false);
            ExpectBool("trace: blood or flash from 1 damage", UWMissileHitRules.LeavesTrace(1), true);
            ExpectInt("sound: the second hit sound is louder by four times the damage before the armour",
                UWMissileHitRules.HitSoundVolume(6), 24);

            // The player: feet 10, body 30 high. A missile whose middle is below the feet + 1
            // strikes the legs, one whose middle is above the top - 1 the head (pickloc).
            ExpectInt("player: a low missile strikes the legs",
                Session.MissileHitRules.PickPlayerBodyPart(10, 30, 0, 4), UWArmourProtection.PartLegs);
            ExpectInt("player: a high missile strikes the head",
                Session.MissileHitRules.PickPlayerBodyPart(10, 30, 50, 4), UWArmourProtection.PartHead);

            // The armour and the halving of a missile on the player: the damage pipeline's,
            // see the DamagePipeline group.
            FakeVitalsHost armoured = new FakeVitalsHost();

            armoured.Armour[UWArmourProtection.PartLegs] = 2;

            UWDamageOutcome hit = Session.DamagePipeline.Apply(PipelineVitals(armoured, null),
                UWDamageRequest.Missile(9, UWDamageTypes.Missile, UWArmourProtection.PartLegs, 6));

            ExpectInt("player: armour comes off first", hit.Applied, 7);
            ExpectInt("player: ... the shake level is the same then (7 / 4)", hit.ShakeLevel, 1);

            UWPlayerVitals.StartValues easyStart = UWPlayerVitals.StartValues.Default;

            easyStart.EasyDifficulty = true;

            UWPlayerVitals easy = new UWPlayerVitals(armoured, Session);

            easy.Initialise(null, easyStart);
            hit = Session.DamagePipeline.Apply(easy, UWDamageRequest.Missile(9, UWDamageTypes.Missile, UWArmourProtection.PartLegs, 6));
            ExpectInt("player: easy halves what the armour leaves (7 >> 1)", hit.Applied, 3);
            ExpectInt("player: ... the shake level is taken before the halving (C5)", hit.AfterArmour, 7);

            armoured.Armour[UWArmourProtection.PartLegs] = 4;
            hit = Session.DamagePipeline.Apply(easy, UWDamageRequest.Missile(3, UWDamageTypes.Missile, UWArmourProtection.PartLegs, 6));
            ExpectInt("player: armour that swallows it leaves 0 on easy too", hit.Applied, 0);

            // damage_critter's who (UnderworldExhumed critter/AI.C:1458-1515) is the missile's
            // last_hit: a creature's index, the player's 1, or 0 for a trap's; in the original
            // the player's own starts the music.
            ExpectBool("music: a creature's missile tells it as a creature's", UWMissileHitRules.MusicFor(6) == UWDamageMusic.Creature, true);
            ExpectBool("music: the player's own (last_hit 1) as his own", UWMissileHitRules.MusicFor(1) == UWDamageMusic.Player, true);
            ExpectBool("music: a trap's (last_hit 0) tells nothing", UWMissileHitRules.MusicFor(0) == UWDamageMusic.None, true);

            // The theme (AI.C:1500-1515): ratio hp * 64 / (avghit + 1) against 0x10. 30 of 60 is 31;
            // 10 of 60 is 10.
            ExpectInt("theme: the player well, hurt by a creature: MUSIC_COMBAT",
                UWMusicSelector.PlayerHurtTheme(30, 60, false), UWMusicSelector.EvenCombatTheme);
            ExpectInt("theme: the player low, hurt by a creature: MUSIC_DANGER",
                UWMusicSelector.PlayerHurtTheme(10, 60, false), UWMusicSelector.LosingCombatTheme);
            ExpectInt("theme: the player well, hurt by his own missile: MUSIC_COMBAT",
                UWMusicSelector.PlayerHurtTheme(30, 60, true), UWMusicSelector.EvenCombatTheme);
            ExpectInt("theme: the player low, hurt by his own missile: MUSIC_FOE_HURT",
                UWMusicSelector.PlayerHurtTheme(10, 60, true), UWMusicSelector.WinningCombatTheme);
            ExpectInt("theme: 15 of 60 is ratio 15, just below", UWMusicSelector.PlayerHurtTheme(15, 60, false),
                UWMusicSelector.LosingCombatTheme);
            ExpectInt("theme: 16 of 63 is ratio 16, just at it", UWMusicSelector.PlayerHurtTheme(16, 63, false),
                UWMusicSelector.EvenCombatTheme);
            // The owner byte names the attacker for every flight (damage_critter's who = last_hit;
            // a trap's is 0, missile_fire).
            ExpectBool("owner: 1 the player's, his own; a creature's index; 0 a trap's, nobody's",
                UWMissileHitRules.AttackerOf(UWMissileHitRules.PlayerOwner) == UWCritterBrain.PlayerIndex
                && UWMissileHitRules.IsPlayersOwn(UWMissileHitRules.PlayerOwner)
                && UWMissileHitRules.AttackerOf(6) == 6 && !UWMissileHitRules.IsPlayersOwn(6)
                && UWMissileHitRules.AttackerOf(0) == UWBlow.Nobody && !UWMissileHitRules.IsPlayersOwn(0), true);

            // Walking into a missile hurts whosever it is - a usable one (do_objhit -> UseObj ->
            // missile_newhit).
            ExpectBool("walk into: a usable missile hurts, an unusable one or a thrown sword does not",
                UWMissileHitRules.HurtsWhoWalksIntoIt(0x12, true) && !UWMissileHitRules.HurtsWhoWalksIntoIt(0x18, false)
                && !UWMissileHitRules.HurtsWhoWalksIntoIt(0x04, true), true);

            // Every missile shakes: missile_thwack's fromwho is its last_hit, never -1 (COMBAT.C:761-780,
            // 382-389), a trap's too.
            ExpectBool("shake: a creature's missile, the player's own and a trap's shake the view",
                UWDamageRequest.Missile(6, UWDamageTypes.Missile, 1, 6).Shakes
                && UWDamageRequest.Missile(6, UWDamageTypes.Missile, 1, UWMissileHitRules.PlayerOwner).Shakes
                && UWDamageRequest.Missile(6, UWDamageTypes.Missile, 1, 0).Shakes, true);

            ExpectInt("flash: on an object at the missile's z plus half its height",
                UWMissileHitRules.ObjectFlashZ(20, 6, false, 40), 23);
            ExpectInt("flash: on a door standing above that, at the door's z + 2",
                UWMissileHitRules.ObjectFlashZ(20, 6, true, 40), 42);
            ExpectInt("flash: on a door below it, at the missile's height still",
                UWMissileHitRules.ObjectFlashZ(20, 6, true, 10), 23);

            ExpectBool("orb: the orb rock smashes Tybal's orb",
                UWMissileHitRules.SmashesOrb(UWObjectMechanics.OrbRockObjectId, UWObjectMechanics.TyballOrbObjectId), true);
            ExpectBool("orb: ... nothing else",
                UWMissileHitRules.SmashesOrb(UWObjectMechanics.OrbRockObjectId, UWObjectMechanics.ChestObjectId), false);
            ExpectBool("orb: an arrow does not smash the orb",
                UWMissileHitRules.SmashesOrb(0x10, UWObjectMechanics.TyballOrbObjectId), false);
        }
    }
}
