using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER'S CAST through the session (UWSessionCasting, UWPlayerCaster) and its port, for both games on the session of
    /// the use checks: the guards, a spell by its classes, a missile waiting and sent off at once, a spell waiting for its
    /// target with the caster it keeps, the first game's Void, and Armageddon.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The port: what the cast asks of the front end, written down.</summary>
        private sealed class RecordingCastPort : IUWCastPort
        {
            public readonly List<string> Log = new List<string>();

            public bool IsReady { get; set; } = true;

            public bool InAnotherInputMode { get; set; }

            public void ShowRunes() => Log.Add("runes");

            public void BeginRoamingSightWithoutSpell() => Log.Add("roaming");

            public void CarriedThingsGone() => Log.Add("carried gone");

            public void SwingView(int steps) => Log.Add("swing " + steps);

            public void SpellWaits() => Log.Add("waits");

            public void ReleaseSpell() => Log.Add("release");
        }

        private static void CheckCastingOfGame(UWGameSession session, bool isUw2, string game)
        {
            string pre = "session casting " + game + ": ";
            UWSessionCasting casting = session.Casting;
            UWSessionPlayer player = session.PlayerState;
            UWPendingSpellState pending = player.PendingSpell;

            pending.Cancel();

            // WITHOUT A PORT the player casts, nothing is shown, a waiting spell waits.
            Check.Bool(pre + "without a port he is a caster and may cast", casting.Caster != null && casting.CanCastRunes, true);
            Check.Bool(pre + "without a port a heal is cast", casting.CastByClass(HealClass, 1), true);

            RecordingCastPort port = new RecordingCastPort { IsReady = false };

            session.Ports.Cast = port;
            session.Ports.Presentation = new LoggingPresentation(port.Log);

            // THE GUARDS of try_cast; a spell by its classes knows only the first one.
            Check.Str(pre + "a front end that does not stand: no caster, no cast, nothing shown",
                (casting.Caster == null) + " " + casting.CastShelf() + " " + casting.CastByClass(HealClass, 1) + " " + port.Log.Count,
                "True False False 0");

            port.IsReady = true;
            port.InAnotherInputMode = true;
            session.Program.NoteCastSinceLastRune(session.Game.Game, false);

            Check.Str(pre + "another input mode holds the runes, the shelf notes no cast",
                casting.CastShelf() + " " + session.Program.CastSinceLastRune(session.Game.Game) + " " + port.Log.Count, "False False 0");

            // A HEAL heals and shows the icons anew.
            player.Vitals.HealFully();

            int full = player.Vitals.CurrentHP;

            session.DamagePipeline.Apply(player.Vitals, UWDamageRequest.Curse(3));

            int hurt = player.Vitals.CurrentHP;
            bool healed = casting.CastByClass(HealClass, 1);

            Check.Str(pre + "a heal by its class works in that mode too, the icons anew after it",
                healed + " " + (hurt < full) + " " + (player.Vitals.CurrentHP > hurt) + " " + port.Log[port.Log.Count - 1],
                "True True True runes");
            port.InAnotherInputMode = false;

            // THE SHELF: an empty one is no spell, but the cast is noted.
            player.RuneShelf.Clear();
            port.Log.Clear();
            casting.CastShelf();
            Check.Str(pre + "the empty shelf: cast and noted, the icons anew, nothing waits",
                session.Program.CastSinceLastRune(session.Game.Game) + " " + port.Log.Contains("runes") + " " + pending.IsTargeting,
                "True True False");
            session.Program.NoteCastSinceLastRune(session.Game.Game, false);

            // A MISSILE waits for its aim, or goes off at once.
            int missile = SpellOfClass(session, UWSpellCasting.ProjectileMajorClass);

            port.Log.Clear();
            casting.CastFromObject(missile);
            Check.Str(pre + "a missile waits for its aim", port.Log.Contains("waits") + " " + port.Log.Contains("release") + " "
                + (pending.ProjectileId >= 0) + " " + pending.IsTargetSpellPending, "True False True False");
            pending.Cancel();
            port.Log.Clear();
            casting.CastFromObject(missile, true);
            Check.Bool(pre + "a missile sent off at once is released through the port", port.Log.Contains("release"), true);
            pending.Cancel();

            // A SPELL FOR A TARGET waits with the caster who casts it on: the second game's class 7, the first game's class 11
            // on a thing or a door (its class 7 finds its creature by itself).
            port.Log.Clear();

            if (session.Game.Facts.Magic.TargetsByClick)
                casting.CastByClass(UWSpellCasting.TargetMajorClass, 1);
            else
                casting.CastByClass(UWMiscSpellRules.MajorClass, UWMiscSpellRules.UnlockSpell);

            Check.Str(pre + "a spell for a target waits with its caster", port.Log.Contains("waits") + " " + pending.IsTargetSpellPending + " "
                + (pending.TargetHost == casting.Caster), "True True True");
            pending.Cancel();

            Check.Bool(pre + "the magic facts: only the first game's Void refuses magic", session.Game.Facts.Magic.VoidRefusesMagic, !isUw2);

            // ARMAGEDDON takes what is carried, the shelf and the level.
            UWObject coin = new UWObject((ushort)HandCoinId);

            player.Inventory.PickUpToCursor(coin);
            player.Inventory.DropCursorItemInFirstFreeBackpackSlot();
            player.RuneShelf.Add(3);
            port.Log.Clear();
            casting.Caster.Armageddon();
            Check.Str(pre + "Armageddon: nothing carried, the shelf empty, the front end told",
                (System.Array.IndexOf(player.Inventory.Backpack, coin) < 0) + " " + player.RuneShelf.Selected.Count + " "
                + port.Log.Contains("carried gone"), "True 0 True");

            session.Ports.Cast = null;
            session.Ports.Presentation = null;
        }

        /// <summary>do_spell's refusal by the level, for a creature as for the player: level 9 is the first game's Void, where
        /// no cast takes, and an ordinary level of the second game (uw2 SPELLS.C:89 asks the square alone).</summary>
        private void CheckMagicRefusalOfGame(DataImport data, UWGameSession session, bool isUw2, string game)
        {
            FakeWorld world = NightWorld();

            world.Data = data;
            world.SessionOf = session;
            world.LevelIndex = UWEndgameRules.VoidLevelIndex;

            UWCreatureSpellHost creature = CreatureCaster(world, 0, new List<int>());
            string onLevelNine = creature.IsMagicBlocked + " "
                + session.EndgameRules.IsMagicBlocked(world.Level, world.LevelIndex, new UWTilePos(6, 5));

            Check.Str("session casting " + game + ": level 9 refuses every cast in the first game alone, a creature's and the rule's",
                onLevelNine, isUw2 ? "False False" : "True True");

            world.LevelIndex = 0;
            Check.Bool("session casting " + game + ": an open square of another level refuses none", creature.IsMagicBlocked, false);
            world.LevelIndex = UWEndgameRules.VoidLevelIndex;
            world.Level.GetTile(20, 20).NoMagicAllowed = true;
            Check.Bool("session casting " + game + ": the anti-magic bit refuses it in both games", creature.IsMagicBlocked, true);
        }

        /// <summary>do_spell's class of the heals.</summary>
        private const int HealClass = 4;

        /// <summary>The place of the first spell of a class in the game's list, -1 for none.</summary>
        private static int SpellOfClass(UWGameSession session, int majorClass)
        {
            for (int index = 0; index < session.Game.Facts.Magic.Spells.Count; index++)
            {
                if (session.Game.Facts.Magic.Spells[index].MajorClass == majorClass)
                    return index;
            }

            return -1;
        }
    }
}
