using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE WAITING TARGET SPELL ON ITS CLICKED THING (UWSessionCasting.CastOnTarget, IUWMagicVariant.CastOnTarget) for both
    /// games, and the second game's special weapons' powers (UWWeaponPowersUw2), on the session and level of the use checks.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The spell waits, then goes onto the thing: what the port was told.</summary>
        private static string TargetSpellLog(UWGameSession session, RecordingUsePort port, int major, int minor, UWObject target, bool carried,
            int heldMana = 0)
        {
            session.PlayerState.PendingSpell.BeginTarget(major, minor, heldMana, session.Casting.Caster);
            port.Log.Clear();

            bool cast = session.Casting.CastOnTarget(target, carried);

            return (cast && !session.PlayerState.PendingSpell.IsTargetSpellPending ? "" : "still waiting ")
                + "[" + string.Join(", ", port.Log) + "]";
        }

        private static UWObject LockOfDifficulty(int difficulty)
        {
            return new UWObject((ushort)UWObjectMechanics.LockObjectId) { Flags = 1, Quantity = (ushort)(512 + difficulty), HasQuantity = true };
        }

        private static void CheckTargetSpellsOfGame(UWGameSession session, RecordingUsePort port, UWLevel level, UWObject coin, bool isUw2,
            string game)
        {
            string pre = "session target spells " + game + ": ";
            int major = isUw2 ? UWSpellCasting.TargetMajorClass : UWMiscSpellRules.MajorClass;
            int name = isUw2 ? UWObjectSpellRulesUw2.NameEnchantment : UWMiscSpellRules.NameEnchantmentSpell;
            int open = isUw2 ? UWObjectSpellRulesUw2.Open : UWMiscSpellRules.UnlockSpell;
            int unlocks = isUw2 ? UWObjectSpellRulesUw2.UnlocksString : 271;
            int noEffect = isUw2 ? UWObjectSpellRulesUw2.NoDiscernableEffectString : UWStringIds.SpellNoEffectMessage;

            session.PlayerState.PendingSpell.Cancel();
            Check.Bool(pre + "nothing waits, nothing is cast", session.Casting.CastOnTarget(coin, false), false);

            // NAME ENCHANTMENT: what can carry the mark is identified and looked at as a carried thing (a book is read), a door
            // is described, in the world and carried.
            UWObject ring = UseThingAt(0x36, coin);
            UWObject frame = UseThingAt(0x140, coin);
            string named = TargetSpellLog(session, port, major, name, ring, false) + " " + TargetSpellLog(session, port, major, name, ring, true);
            string plain = TargetSpellLog(session, port, major, name, frame, false) + " " + TargetSpellLog(session, port, major, name, frame, true);

            Check.Str(pre + "Name Enchantment on a ring: marked and looked at", named + " " + ring.Heading, "[carried look] [carried look] 7");
            Check.Str(pre + "Name Enchantment on a door: described, in the world as carried, and not marked", plain + " " + frame.Heading,
                "[plain look] [plain carried look] 0");

            // OPEN: a door of the level by its own lock, a carried chest by the lock in its chain; nothing locked, no effect.
            UWObject door = UseThingAt(0x140, coin);

            door.Contents.Add(LockOfDifficulty(1));

            UWDoorActor actor = new UWDoorActor(door, UWDoorMotion.Door(), null, new FakeDoorHost { Level = level, Session = session });

            session.World.Doors.Add(actor);

            bool locked = actor.IsLocked;
            string opened = TargetSpellLog(session, port, major, open, door, false);

            Check.Str(pre + "Open on a locked door: unlocked, not opened", locked + " " + opened.Contains("say " + unlocks) + " " + actor.IsLocked + " "
                + actor.IsHeadingClosed, "True True False True");

            UWObject chest = new UWObject(0x15D);

            chest.Contents.Add(LockOfDifficulty(1));
            Check.Str(pre + "Open on a carried chest", TargetSpellLog(session, port, major, open, chest, true).Contains("say " + unlocks) + " "
                + (UWLockRules.FindLock(chest) is UWObject left && UWObjectMechanics.IsLockLocked(left)), "True False");
            Check.Str(pre + "Open on a coin", TargetSpellLog(session, port, major, open, coin, false), "[say " + noEffect + "]");

            if (!isUw2)
            {
                // A PICTURE WITHOUT A THING (a door's frame) and class 7 on what is no creature.
                Check.Str(pre + "Open and Remove Trap on a frame", TargetSpellLog(session, port, major, open, null, false) + " "
                    + TargetSpellLog(session, port, major, UWMiscSpellRules.RemoveTrapSpell, null, false), "[say " + noEffect + "] []");
                Check.Str(pre + "class 7 on a coin in the world has no effect, on a carried one no word",
                    TargetSpellLog(session, port, UWSpellCasting.TargetMajorClass, 1, coin, false) + " "
                    + TargetSpellLog(session, port, UWSpellCasting.TargetMajorClass, 1, coin, true), "[say " + noEffect + "] []");

                return;
            }

            // THE HELD MANA is paid when the handler took.
            UWPlayerVitals vitals = session.PlayerState.Vitals;
            UWObject rune = WorldThingAt(level, UWObjectSpellRulesUw2.FlameRuneId, coin);

            vitals.SetMana(30, 30);

            int before = vitals.CurrentMana;
            string onCoin = TargetSpellLog(session, port, major, UWObjectSpellRulesUw2.DispelRune, coin, false, 2);
            int kept = vitals.CurrentMana;

            TargetSpellLog(session, port, major, UWObjectSpellRulesUw2.DispelRune, rune, false, 2);
            Check.Str(pre + "Dispel Rune on a coin says so and costs nothing, a rune is gone and paid", onCoin + " " + (before - kept) + " "
                + (kept - vitals.CurrentMana) + " " + LiesInWorld(level, rune),
                "[say " + UWObjectSpellRulesUw2.NotARuneString + "] 0 2 False");
        }

        /// <summary>The powers after a hit: the heal by the damage done and only from a creature, the door's opening past its
        /// lock, nothing without a target.</summary>
        private static void CheckWeaponPowersUw2(UWGameSession session, RecordingUsePort port, UWLevel level, UWObject coin)
        {
            const string Pre = "special weapons' powers UW2: ";

            UWWeaponPowersUw2 powers = session.WeaponPowersUw2;
            UWPlayerVitals vitals = session.PlayerState.Vitals;
            UWCreatureActor creature = null;

            foreach (UWCreatureActor actor in session.World.Actors.Active)
            {
                if (actor.Npc != null && actor.Npc.TileX > 0)
                {
                    creature = actor;
                    break;
                }
            }

            Check.Bool(Pre + "a creature on the level", creature != null, true);

            if (creature == null)
                return;

            vitals.HealFully();
            session.DamagePipeline.Apply(vitals, UWDamageRequest.Curse(9));

            int hurt = vitals.CurrentHP;

            powers.Fire(new UWStrikeResult { WeaponPower = UWCombatVariantUw2.HealPower, PowerFires = true, Damage = 4 });
            powers.Fire(new UWStrikeResult { Target = coin, WeaponPower = UWCombatVariantUw2.HealPower, PowerFires = true, Damage = 4 });

            int unhealed = vitals.CurrentHP - hurt;

            powers.Fire(new UWStrikeResult { Target = creature.Npc, Actor = creature, WeaponPower = UWCombatVariantUw2.HealPower, PowerFires = true,
                Damage = 4 });
            Check.Str(Pre + "the heal: nothing from air or a thing, the damage done from a creature",
                unhealed + " " + (vitals.CurrentHP - hurt), "0 4");
            vitals.HealFully();

            UWObject door = UseThingAt(0x140, coin);

            door.Contents.Add(LockOfDifficulty(1));

            UWDoorActor leaf = new UWDoorActor(door, UWDoorMotion.Door(), null, new FakeDoorHost { Level = level, Session = session });

            session.World.Doors.Add(leaf);
            port.Log.Clear();

            string before = leaf.IsLocked + " " + leaf.IsHeadingClosed;

            powers.Fire(new UWStrikeResult { Target = door, WeaponPower = UWCombatVariantUw2.OpenDoorPower, PowerFires = true });
            Check.Str(Pre + "a locked door is unlocked and opens", before + ", " + leaf.IsLocked + " " + leaf.IsHeadingClosed + " "
                + port.Log.Contains("say " + UWObjectSpellRulesUw2.UnlocksString), "True True, False False True");
        }
    }
}
