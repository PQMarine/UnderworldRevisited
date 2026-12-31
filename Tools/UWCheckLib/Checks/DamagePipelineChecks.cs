using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWDamagePipeline, the one road of damage to the player.
    /// Pinned: each site's row of the damage table as its
    /// UWDamageRequest carries it, and what the pipeline makes of it - the armour of the part, the
    /// easy halving, the proof, the shake, the record and the dragons' count, the backfire's dice
    /// and floor, the Void's drain - and the decisions taken from the original.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckDamagePipeline()
        {
            Check.Group("Damage pipeline (UWDamagePipeline - cleanup step 4.2)");

            CheckDamageRequests();
            CheckDamageBlows();
            CheckDamageProof();
            CheckDamageBackfire();
            CheckDamageDrain();
        }

        /// <summary>Vitals at 30 of 30 hit points over a host whose armour and proof the check sets,
        /// with every event the pipeline raises written into told.</summary>
        private UWPlayerVitals PipelineVitals(FakeVitalsHost host, List<string> told, bool easy = false)
        {
            UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

            start.EasyDifficulty = easy;

            UWPlayerVitals vitals = new UWPlayerVitals(host, Session);

            vitals.Initialise(null, start);

            if (told != null)
            {
                vitals.DamageRecorded += () => told.Add("recorded");
                vitals.VitalsChanged += () => told.Add("vitals");
                vitals.CombatShakeDue += level => told.Add("shake " + level);
                vitals.Damaged += (request, outcome) => told.Add("damaged " + request.Source
                    + (outcome.Landed ? " landed" : "") + (request.TellsMusic ? " music" : "")
                    + (outcome.Landed && request.FlashColour != UWDamageRequest.NoFlash ? " flash " + request.FlashColour : ""));
            }

            return vitals;
        }

        /// <summary>The damage table, as the factories carry it.</summary>
        private void CheckDamageRequests()
        {
            UWDamageRequest blow = Session.DamagePipeline.CreatureBlow(10, 2, false);

            ExpectBool("request: a creature's blow is a bash with the part's armour, halved on Easy, shaking, telling the music",
                blow.Type == UWDamageTypes.Physical && blow.BodyPart == 2 && blow.SubtractArmour && blow.HalveOnEasy
                && blow.Shakes && blow.TellsMusic && blow.FlashColour == UWDamageRequest.NoFlash, true);
            ExpectInt("request: a critical blow flashes red (0xB8)", Session.DamagePipeline.CreatureBlow(10, 2, true).FlashColour, 0xB8);
            ExpectBool("request: a miss lands nothing and tells the music",
                UWDamageRequest.CreatureMiss().Rule == UWDamageRule.Miss && UWDamageRequest.CreatureMiss().TellsMusic, true);

            UWDamageRequest arrow = UWDamageRequest.Missile(6, UWDamageTypes.Missile, 1, 6);
            UWDamageRequest trapBolt = UWDamageRequest.Missile(6, UWDamageTypes.Missile, 1, 0);
            UWDamageRequest own = UWDamageRequest.Missile(6, UWDamageTypes.Missile, 1, UWMissileHitRules.PlayerOwner);

            ExpectBool("request: every missile takes the armour and the halving",
                arrow.SubtractArmour && arrow.HalveOnEasy && trapBolt.SubtractArmour && trapBolt.HalveOnEasy
                && own.SubtractArmour && own.HalveOnEasy, true);
            ExpectBool("request: a creature's missile shakes and tells the music as a creature's",
                arrow.Shakes && arrow.Music == UWDamageMusic.Creature, true);
            // missile_thwack's fromwho is the last_hit, 0 for a trap's, never -1 (COMBAT.C:761-780, 382-389);
            // so a trap's missile shakes.
            ExpectBool("request: a missile nobody fired shakes but tells no music", trapBolt.Shakes && !trapBolt.TellsMusic, true);
            ExpectBool("request: his own missile shakes and tells the music as his own (damage_critter who 1, 2026-10-19)",
                own.Shakes && own.Music == UWDamageMusic.Player, true);

            UWDamageRequest[] plainRequests =
            {
                UWDamageRequest.Blast(5, UWDamageTypes.Fire), UWDamageRequest.Lava(1), UWDamageRequest.Drowning(4),
                UWDamageRequest.Fall(6), UWDamageRequest.Trap(3), UWDamageRequest.SleepSurface(0xFF),
                UWDamageRequest.PotionTrap(5), UWDamageRequest.SleepPoison(6, 0), UWDamageRequest.Starvation(2),
                UWDamageRequest.PoisonTick(3, 0), UWDamageRequest.ArrivalNowhere(0x7FFF)
            };

            bool plain = true;

            foreach (UWDamageRequest request in plainRequests)
                plain &= request.Rule == UWDamageRule.Hit && !request.SubtractArmour && !request.HalveOnEasy
                    && !request.Shakes && !request.TellsMusic;

            ExpectBool("request: blast, lava, drowning, fall, traps, the sleep's three, the poison tick and the arrival are plain",
                plain, true);

            ExpectInt("request: lava is plain fire", UWDamageRequest.Lava(1).Type, UWDamageTypes.PlainFire);
            ExpectInt("request: a blast keeps its type", UWDamageRequest.Blast(5, UWDamageTypes.Fire).Type, UWDamageTypes.Fire);
            ExpectInt("request: the fall is typed as a blow (ours since the motion core)", UWDamageRequest.Fall(6).Type,
                UWDamageTypes.Physical);
            ExpectInt("request: drowning untyped (PLAYTIME.C sink_sink_sink, B5)", UWDamageRequest.Drowning(4).Type,
                UWDamageTypes.None);
            ExpectInt("request: drowning flashes blue (0xC6)", UWDamageRequest.Drowning(4).FlashColour, 0xC6);
            ExpectInt("request: the damage trap is type 4 on the player too (WORLDEV.C whack_thing, B5)",
                UWDamageRequest.Trap(3).Type, UWDamageTypes.Physical);
            ExpectInt("request: the sleeper's water and lava untyped (SKILLS.C drop_drunk_player, B5)",
                UWDamageRequest.SleepSurface(0xFF).Type, UWDamageTypes.None);
            ExpectInt("request: the night's poison is poison (SKILLS.C player_sleep, B5)", UWDamageRequest.SleepPoison(6, 0).Type,
                UWDamageTypes.Poison);
            ExpectInt("request: starvation untyped", UWDamageRequest.Starvation(2).Type, UWDamageTypes.None);

            ExpectBool("request: the curse, the backfire and the leeches are backfires that flash 0xA8",
                UWDamageRequest.Curse(5).Rule == UWDamageRule.Backfire && UWDamageRequest.Backfire(2).Rule == UWDamageRule.Backfire
                && UWDamageRequest.Leeches().Rule == UWDamageRule.Backfire && UWDamageRequest.Curse(5).FlashColour == 0xA8
                && UWDamageRequest.Backfire(2).FlashColour == 0xA8 && UWDamageRequest.Leeches().FlashColour == 0xA8, true);
            ExpectInt("request: the leeches roll two dice", UWDamageRequest.Leeches().Amount, 2);
            ExpectBool("request: the Void drains, without a flash of its own",
                UWDamageRequest.VoidDrain(3).Rule == UWDamageRule.Drain
                && UWDamageRequest.VoidDrain(3).FlashColour == UWDamageRequest.NoFlash, true);
        }

        /// <summary>COMBAT.C do_damage: the armour, the halving, the shake from the value before it,
        /// then damage_item; nothing left, nothing further.</summary>
        private void CheckDamageBlows()
        {
            List<string> told = new List<string>();
            FakeVitalsHost host = new FakeVitalsHost();

            host.Armour[2] = 3;

            UWPlayerVitals vitals = PipelineVitals(host, told);
            UWDamageOutcome outcome = Session.DamagePipeline.Apply(vitals, Session.DamagePipeline.CreatureBlow(10, 2, false));

            ExpectInt("blow: 10 less the part's armour 3", outcome.Applied, 7);
            ExpectInt("blow: off the hit points", (int)vitals.CurrentHP, 23);
            ExpectInt("blow: shakes at 7 / 4", outcome.ShakeLevel, 1);
            ExpectInt("blow: recorded, the flasks, the shake, then the word to the host",
                IndexOfSequence(told, "recorded", "vitals", "shake 1", "damaged CreatureBlow landed music"), 0);
            ExpectInt("blow: recorded for F1 as a bash", vitals.LastDamageType, UWDamageTypes.Physical);
            ExpectInt("blow: counted for the dragons", vitals.TakeDamageThisTick(), 7);

            told.Clear();
            outcome = Session.DamagePipeline.Apply(vitals, Session.DamagePipeline.CreatureBlow(3, 2, true));
            ExpectBool("blow: the armour swallows 3 - no damage, no shake",
                outcome.Applied == 0 && outcome.ShakeLevel < 0 && (int)vitals.CurrentHP == 23, true);
            ExpectBool("blow: but the critical still flashes and the music hears of it",
                told.Count == 1 && told[0] == "damaged CreatureBlow landed music flash 184", true);

            told.Clear();
            Session.DamagePipeline.Apply(vitals, UWDamageRequest.CreatureMiss());
            ExpectBool("blow: a miss only tells the music", told.Count == 1 && told[0] == "damaged CreatureBlow music"
                && (int)vitals.CurrentHP == 23, true);

            List<string> easyTold = new List<string>();
            UWPlayerVitals easy = PipelineVitals(host, easyTold, true);

            outcome = Session.DamagePipeline.Apply(easy, Session.DamagePipeline.CreatureBlow(17, 2, false));
            ExpectBool("blow on Easy: 17 less 3 is 14, halved 7, shaking at 14 / 4 = 3",
                outcome.AfterArmour == 14 && outcome.AfterEasy == 7 && outcome.Applied == 7 && outcome.ShakeLevel == 3, true);

            easyTold.Clear();
            outcome = Session.DamagePipeline.Apply(easy, Session.DamagePipeline.CreatureBlow(4, 2, false));
            ExpectBool("blow on Easy: 4 less 3 is 1, halved 0 - no damage and no shake",
                outcome.Applied == 0 && outcome.ShakeLevel < 0 && !easyTold.Contains("recorded"), true);

            outcome = Session.DamagePipeline.Apply(easy, UWDamageRequest.Missile(9, UWDamageTypes.Missile, 2, 0));
            ExpectBool("missile nobody fired on Easy: 9 less 3, halved 3, the shake from the 6 before the halving",
                outcome.Applied == 3 && outcome.ShakeLevel == 1, true);

            // A magic missile the armour swallows does not reach the proof: no draw (the missile
            // site never called the damage then).
            FakeVitalsHost warded = new FakeVitalsHost { DamageTypeProof = UWDamageTypes.Magic };

            warded.Armour[1] = 20;

            RecordingRandom random = new RecordingRandom(0);

            Session.Random.Use(random);

            try
            {
                Session.DamagePipeline.Apply(PipelineVitals(warded, null), UWDamageRequest.Missile(9, UWDamageTypes.Magic, 1, 6));
            }
            finally
            {
                Session.Random.Use(null);
            }

            ExpectInt("missile: swallowed by the armour, the magic proof draws nothing", random.Ranges.Count, 0);
        }

        /// <summary>DAMAGE.C check_res against the player's resist byte: Flameproof, Poison
        /// Resistance; untyped damage passes whatever the proof.</summary>
        private void CheckDamageProof()
        {
            FakeVitalsHost flameproof = new FakeVitalsHost { DamageTypeProof = UWDamageTypes.PlainFire };
            UWPlayerVitals vitals = PipelineVitals(flameproof, null);
            UWDamageOutcome outcome = Session.DamagePipeline.Apply(vitals, UWDamageRequest.Lava(1));

            ExpectBool("proof: Flameproof wards off the lava whole", outcome.Resisted && (int)vitals.CurrentHP == 30, true);
            ExpectInt("proof: and the record stays empty", vitals.LastDamage, 0);

            UWPlayerVitals bare = PipelineVitals(new FakeVitalsHost(), null);

            Session.DamagePipeline.Apply(bare, UWDamageRequest.Lava(1));
            ExpectInt("proof: without it the lava burns a point", (int)bare.CurrentHP, 29);

            // Every bit the player can ward off (PLAYDATA.C damage_protection_flags).
            FakeVitalsHost all = new FakeVitalsHost { DamageTypeProof = 0x40 | 0x08 | 0x10 | 0x01 | 0x02 };
            UWPlayerVitals proof = PipelineVitals(all, null);

            Session.DamagePipeline.Apply(proof, UWDamageRequest.Trap(3));
            Session.DamagePipeline.Apply(proof, UWDamageRequest.Drowning(4));
            Session.DamagePipeline.Apply(proof, UWDamageRequest.SleepSurface(5));
            Session.DamagePipeline.Apply(proof, UWDamageRequest.Fall(2));
            ExpectInt("proof: the trap's type 4, drowning, the sleeper's lava and the fall pass any proof", (int)proof.CurrentHP,
                30 - 3 - 4 - 5 - 2);

            UWPlayerVitals sleeper = PipelineVitals(new FakeVitalsHost(), null);

            Session.DamagePipeline.Apply(sleeper, UWDamageRequest.SleepPoison(6, UWDamageTypes.Poison));
            ExpectInt("proof: the night's poison is warded off by the Poison Resistance it is handed (B5)",
                (int)sleeper.CurrentHP, 30);

            Session.DamagePipeline.Apply(sleeper, UWDamageRequest.SleepPoison(6, 0));
            ExpectInt("proof: and lands without it", (int)sleeper.CurrentHP, 24);

            FakeVitalsHost resistant = new FakeVitalsHost { DamageTypeProof = UWDamageTypes.Poison };
            UWPlayerVitals ticked = PipelineVitals(resistant, null);

            Session.DamagePipeline.Apply(ticked, UWDamageRequest.PoisonTick(4, 0));
            ExpectInt("proof: a request's own proof beats the host's", (int)ticked.CurrentHP, 26);

            Session.DamagePipeline.Apply(ticked, UWDamageRequest.Lava(1).WithProof(UWDamageRequest.HostProof));
            ExpectInt("proof: HostProof asks the host", (int)ticked.CurrentHP, 25);
        }

        /// <summary>SPELLS.C backfire: the dice first, nothing at three or fewer, at least three
        /// left, recorded but not counted for the dragons; the flash only when it struck.</summary>
        private void CheckDamageBackfire()
        {
            List<string> told = new List<string>();
            UWPlayerVitals vitals = PipelineVitals(new FakeVitalsHost(), told);
            UWDamageOutcome outcome = Session.DamagePipeline.Apply(vitals, UWDamageRequest.Curse(8));

            ExpectBool("backfire: eight dice at 30 strike and leave at least 3",
                outcome.Landed && vitals.CurrentHP >= 3 && vitals.CurrentHP <= 22, true);
            ExpectBool("backfire: recorded untyped, flashing", vitals.LastDamageType == UWDamageTypes.None
                && told.Contains("damaged Curse landed flash 168"), true);
            ExpectInt("backfire: not counted for the dragons", vitals.TakeDamageThisTick(), 0);

            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Curse(30));
            ExpectInt("backfire: never below 3", (int)vitals.CurrentHP, 3);

            RecordingRandom random = new RecordingRandom(1, 1);

            told.Clear();
            Session.Random.Use(random);

            try
            {
                outcome = Session.DamagePipeline.Apply(vitals, UWDamageRequest.Backfire(2));
                ExpectBool("backfire: at 3 it rolls its dice and does nothing", !outcome.Landed && random.Ranges.Count == 2
                    && (int)vitals.CurrentHP == 3, true);
                ExpectBool("backfire: and does not flash", told.Count == 1 && told[0] == "damaged Backfire", true);

                Session.DamagePipeline.Apply(vitals, UWDamageRequest.Curse(0));
                ExpectInt("curse: no dice, no roll at all", random.Ranges.Count, 2);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>The Void sets the hit points directly: no record, no count, never below zero.</summary>
        private void CheckDamageDrain()
        {
            UWPlayerVitals vitals = PipelineVitals(new FakeVitalsHost(), null);
            UWDamageOutcome outcome = Session.DamagePipeline.Apply(vitals, UWDamageRequest.VoidDrain(4));

            ExpectBool("drain: four off, not recorded, not counted", outcome.Landed && (int)vitals.CurrentHP == 26
                && vitals.LastDamage == 0 && vitals.TakeDamageThisTick() == 0, true);

            Session.DamagePipeline.Apply(vitals, UWDamageRequest.VoidDrain(100));
            ExpectInt("drain: never below zero", (int)vitals.CurrentHP, 0);

            outcome = Session.DamagePipeline.Apply(PipelineVitals(new FakeVitalsHost(), null), UWDamageRequest.VoidDrain(0));
            ExpectBool("drain: nothing, nothing landed", outcome.Landed, false);

            outcome = Session.DamagePipeline.Apply(PipelineVitals(new FakeVitalsHost(), null), UWDamageRequest.ArrivalNowhere(0x7FFF));
            ExpectBool("arrival nowhere: the hit points cross to zero", outcome.Died, true);
        }
    }
}
