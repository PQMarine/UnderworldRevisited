#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>What a combat log line is about: the view's filters choose by it.</summary>
    public enum UWCombatKind
    {
        /// <summary>A blow or a missile of the player: on a creature or a thing, with the target's death and the experience.</summary>
        PlayerBlow,

        /// <summary>A creature's blow or missile on the player.</summary>
        CreatureBlow,

        /// <summary>Any other damage: spells, explosions, traps, lava, falls, drowning, poison, on the player and on
        /// creatures; a creature's blow on another creature; a death nobody's blow caused.</summary>
        Other,

        /// <summary>A marker line: a new game, a load, a switch of game, a save's log left out.</summary>
        Marker
    }

    /// <summary>The check's answer for a blow (UWSkillCheck): a missile always hits.</summary>
    public enum UWCombatResult
    {
        None,
        Hit,
        Miss,
        Critical,
        Fumble
    }

    /// <summary>The marker lines.</summary>
    public enum UWCombatMarker
    {
        None,

        /// <summary>A new game began.</summary>
        NewGame,

        /// <summary>A save was loaded; the note holds its slot.</summary>
        Loaded,

        /// <summary>The other game was started; the note holds its name.</summary>
        Switched,

        /// <summary>The loaded save's COMBAT.GZ did not belong to it (another program saved into the slot since) or could
        /// not be read: its history is left out. The note holds why.</summary>
        LeftOut
    }

    /// <summary>
    /// WHO TAKES PART in a line: the object's id, its index in the level's master list (the player's index for the player,
    /// 0 for a thing or nobody), its name by the game's own rule in English and the name shown for it - the game's, or
    /// one a later feature puts over it (UWProgramRun.CombatShownName). Data only; the views make the
    /// words in the game's language from the id.
    /// </summary>
    public readonly struct UWCombatParty
    {
        /// <summary>Nobody: an empty column.</summary>
        public static readonly UWCombatParty None = new UWCombatParty(-1, 0, string.Empty, string.Empty);

        /// <summary>The object id, -1 for nobody.</summary>
        public readonly int Id;

        /// <summary>The index in the level's master list; the player's index for the player; 0 for a thing.</summary>
        public readonly int Index;

        /// <summary>The game's name in English ("goblin", "Bragit"; "player" for the player).</summary>
        public readonly string Name;

        /// <summary>The name shown: the game's unless a later feature puts another over it.</summary>
        public readonly string Shown;

        public UWCombatParty(int id, int index, string name, string shown)
        {
            Id = id;
            Index = index;
            Name = name ?? string.Empty;
            Shown = shown ?? string.Empty;
        }

        public bool IsNobody => Id < 0 && Index == 0;

        public bool IsPlayer => Index == UWCritterBrain.PlayerIndex;

        /// <summary>The same one: the same index for a creature or the player, the same id for a thing.</summary>
        public bool SameAs(in UWCombatParty other)
        {
            return Index != 0 ? Index == other.Index : (Id >= 0 && Id == other.Id && other.Index == 0);
        }
    }

    /// <summary>
    /// ONE LINE of the combat log as data: the kind, who and whom, the body part, the check's answer, the
    /// damage that landed, its source, the death and the experience, and the numbers behind them. An empty column is -1
    /// (a number), None or "" in memory. The words are the views'; the files hold the same columns (UWCombatLog.Columns).
    /// </summary>
    public sealed class UWCombatEntry
    {
        /// <summary>The game clock (UWPlayerVitals.ClockValue, 256 to a second: UWCombatLog.ClockPerSecond).</summary>
        public long Clock;

        public UWCombatKind Kind;

        public UWCombatParty Actor = UWCombatParty.None;

        public UWCombatParty Target = UWCombatParty.None;

        /// <summary>The body part (UWArmourProtection.PartBody ... PartHead), -1 none.</summary>
        public int Part = -1;

        public UWCombatResult Result;

        /// <summary>The damage that landed: after the armour, the resistances, the easy halving; -1 none.</summary>
        public int Damage = -1;

        /// <summary>Where it came from: UWBlowSource's or UWDamageSource's name ("PlayerBlow", "Missile", "Lava"...).</summary>
        public string Source = string.Empty;

        /// <summary>The target died of it (a creature's death began, the player's hit points reached 0).</summary>
        public bool Death;

        /// <summary>The experience the kill gave, -1 none.</summary>
        public int Experience = -1;

        /// <summary>The check's roll (0 to the rule's range), -1 without a check (a missile, a thing).</summary>
        public int Roll = -1;

        /// <summary>The attack score with the flank bonus, -1 without a check.</summary>
        public int Attack = -1;

        /// <summary>The defender's defence in the check, -1 without a check.</summary>
        public int Defence = -1;

        /// <summary>What the armour took off the rolled damage, -1 none.</summary>
        public int Armour = -1;

        /// <summary>The player's protection at the part in the check, -1 none.</summary>
        public int Protection = -1;

        /// <summary>The damage before a halving or a resistance changed it, -1 when nothing did.</summary>
        public int Halving = -1;

        /// <summary>The rolled damage before the armour, -1 none.</summary>
        public int Rolled = -1;

        /// <summary>The target's hit points left after it, -1 unknown.</summary>
        public int HitPointsLeft = -1;

        public UWCombatMarker Marker;

        /// <summary>A marker's argument (the slot, the game's name, why a log was left out).</summary>
        public string Note = string.Empty;

        /// <summary>The target's hit points have taken this line's blow (no second merge into it).</summary>
        internal bool _landed;
    }

    /// <summary>
    /// THE COMBAT LOG: one game's fights as data lines, recorded where
    /// the rules already decide - UWAttackResolution's check and outcome, UWBlowRouting's landing, the creature's intake
    /// (UWCreatureActor.TakeBlow), the player's damage pipeline (UWDamagePipeline.Apply), the death with its experience
    /// (UWCreatureDeath.OnDeathStarted). Engine-free, kept in the session (UWGameSession.CombatLog), so a new game starts
    /// an empty one by construction. NOTHING HERE FEEDS BACK INTO PLAY: no rule reads it, it draws no random number and
    /// calls no defender beyond what the rules read anyway.
    ///
    /// RECORDED ONCE, FILTERED IN THE VIEW: with the option on (UWProgramRun.CombatLogOn, off at first) every kind is
    /// recorded; off records nothing. No limit. One blow is ONE LINE: the check and outcome open it, the landing fills in
    /// the damage that reached the hit points, the death and the experience - each only into the newest line, and only
    /// when it is about the same target from the same attacker; anything else is a line of its own.
    ///
    /// THE FILES: TSV data lines in UTF-8 inside gzip - a comment line with the format's version (and for a save's
    /// COMBAT.GZ its game clock and PLAYER.DAT's hash), the column names, then one line per entry. The working file of
    /// the running play takes one gzip member per write (AppendTo), the entries since the last one.
    /// </summary>
    public sealed class UWCombatLog
    {
        private readonly UWGameSession _session;

        /// <summary>The log of one session (UWGameSession.CombatLog).</summary>
        public UWCombatLog(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The files' format.</summary>
        public const int FormatVersion = 1;

        /// <summary>The first word of a file's comment line.</summary>
        public const string Magic = "#UWCombatLog";

        /// <summary>The game clock's units in a second (UWGameClock.UnitsPerMinute / 60).</summary>
        public const int ClockPerSecond = UWGameClock.UnitsPerMinute / 60;

        /// <summary>A save's combat log beside its PLAYER.DAT (an 8.3 name; the original ignores it).</summary>
        public const string SaveFileName = "COMBAT.GZ";

        /// <summary>The columns of format 1, in their order.</summary>
        public static readonly string[] Columns =
        {
            "clock", "kind", "actor_id", "actor_index", "actor_name", "actor_shown", "target_id", "target_index", "target_name",
            "target_shown", "part", "result", "damage", "source", "death", "experience", "roll", "attack", "defence", "armour",
            "protection", "halving", "rolled", "hp_left", "marker", "note"
        };

        private readonly List<UWCombatEntry> _entries = new List<UWCombatEntry>();

        /// <summary>The check UWAttackResolution.Check made last, for the outcome that follows it.</summary>
        private bool _checkNoted;

        private int _checkRoll;

        private int _checkAttack;

        private int _checkDefence;

        private int _checkProtection;

        /// <summary>The blow UWBlowRouting is landing, while it does.</summary>
        private bool _landing;

        private UWDamageTarget _landingTarget;

        private UWBlow _landingBlow;

        /// <summary>Whether the log records at all: the program's option.</summary>
        public bool IsOn => _session.Program.CombatLogOn;

        /// <summary>This log while it records, null with the option off.</summary>
        public UWCombatLog? Recording => IsOn ? this : null;

        /// <summary>The lines so far, oldest first.</summary>
        public IReadOnlyList<UWCombatEntry> Entries => _entries;

        public int Count => _entries.Count;

        /// <summary>How many lines the working file holds already (AppendTo); a load or a new game starts it at 0.</summary>
        public int WrittenUpTo { get; private set; }

        /// <summary>A line was added or filled in (the window): the line and whether it is new.</summary>
        public event Action<UWCombatEntry, bool>? Changed;

        /// <summary>The game clock of a new line; the session's player by default, a test may put its own.</summary>
        public Func<long>? Clock;

        /// <summary>The creature at a master list index; the session's world by default, a test may put its own.</summary>
        public Func<int, UWCreatureActor>? ActorAt;

        // ------------------------------------------------- The hooks (internal: only the rules feed it)

        /// <summary>UWAttackResolution.Check: the roll and the numbers it compared.</summary>
        internal void NoteCheck(int roll, int attack, int defence, int protection)
        {
            _checkNoted = true;
            _checkRoll = roll;
            _checkAttack = attack;
            _checkDefence = defence;
            _checkProtection = protection;
        }

        /// <summary>
        /// UWAttackResolution.Land or Missile: a blow's check and outcome open a line. The kind by who struck whom: the
        /// player's blow or missile, a creature's on the player, else Other. A hit's damage is the outcome's until the
        /// landing tells what reached the hit points.
        /// </summary>
        internal void Attack(int attacker, IUWAttackDefender? defender, int targetObjectId, in UWAttackOutcome outcome)
        {
            UWDefenderKind kind = defender != null ? defender.DefenderKind : UWDefenderKind.Object;
            UWCombatParty actor = PartyAt(attacker);
            UWCombatParty target = kind == UWDefenderKind.Player ? PlayerParty()
                : defender is IUWCombatLogged logged ? PartyOf(logged.LoggedActor)
                : ThingParty(targetObjectId);

            UWCombatEntry entry = New(actor.IsPlayer ? UWCombatKind.PlayerBlow
                : kind == UWDefenderKind.Player && attacker > 0 ? UWCombatKind.CreatureBlow : UWCombatKind.Other);

            entry.Actor = actor;
            entry.Target = target;
            entry.Part = outcome.Part;
            entry.Result = ResultOf(outcome.Result);
            entry.Source = outcome.IsMissile ? nameof(UWBlowSource.Missile)
                : actor.IsPlayer ? nameof(UWBlowSource.PlayerBlow) : nameof(UWBlowSource.CreatureBlow);

            if (_checkNoted && !outcome.IsMissile)
            {
                entry.Roll = _checkRoll;
                entry.Attack = _checkAttack;
                entry.Defence = _checkDefence;
                entry.Protection = kind == UWDefenderKind.Player ? _checkProtection : -1;
            }

            _checkNoted = false;

            if (outcome.Hit)
            {
                entry.Rolled = outcome.Rolled;
                entry.Damage = outcome.Damage;

                if (kind == UWDefenderKind.Creature)
                    entry.Armour = outcome.Rolled - outcome.Damage;
            }

            Add(entry);
        }

        /// <summary>UWBlowRouting.Land begins: the blow the intake and the pipeline then report. Returns what was landing
        /// before (a blow inside a blow), for EndLanding.</summary>
        internal bool BeginLanding(UWDamageTarget target, UWBlow blow, out UWDamageTarget previousTarget,
            out UWBlow previousBlow)
        {
            bool was = _landing;

            previousTarget = _landingTarget;
            previousBlow = _landingBlow;
            _landing = true;
            _landingTarget = target;
            _landingBlow = blow;

            return was;
        }

        internal void EndLanding(bool was, UWDamageTarget previousTarget, UWBlow previousBlow)
        {
            _landing = was;
            _landingTarget = previousTarget;
            _landingBlow = previousBlow;
        }

        /// <summary>
        /// UWCreatureActor.TakeBlow: what reached a creature's hit points (after its resistances), with the attacker the
        /// blow names and the hit points left. Fills the newest line when it is this creature's blow from this attacker
        /// and not landed yet (a miss lands with 0 and keeps its empty damage); else a line of its own.
        /// </summary>
        internal void CreatureDamaged(UWCreatureActor actor, int amount, int attacker, int hitPointsLeft)
        {
            UWCombatParty target = PartyOf(actor);
            UWCombatEntry? last = Last();
            int before = _landing ? _landingBlow.Amount : -1;

            if (last != null && !last._landed && last.Kind != UWCombatKind.Marker && last.Target.SameAs(target)
                && last.Actor.Index == attacker && last.Clock == CurrentClock())
            {
                last._landed = true;
                last.HitPointsLeft = hitPointsLeft;

                if (last.Result == UWCombatResult.Hit || last.Result == UWCombatResult.Critical)
                {
                    if (before >= 0 && before != amount)
                        last.Halving = before;

                    last.Damage = amount;
                }

                NotifyUpdated(last);

                return;
            }

            UWCombatEntry entry = New(attacker == UWCritterBrain.PlayerIndex && _landing
                && (_landingBlow.Source == UWBlowSource.PlayerBlow || _landingBlow.Source == UWBlowSource.Missile)
                ? UWCombatKind.PlayerBlow : UWCombatKind.Other);

            entry.Actor = PartyAt(attacker);
            entry.Target = target;
            entry.Result = UWCombatResult.Hit;
            entry.Damage = amount;
            entry.Source = _landing ? _landingBlow.Source.ToString() : string.Empty;
            entry.Halving = before >= 0 && before != amount ? before : -1;
            entry.HitPointsLeft = hitPointsLeft;
            entry._landed = true;
            Add(entry);
        }

        /// <summary>
        /// UWDamagePipeline.Apply: what the player took - after the armour, the easy halving and the proof - with its
        /// source, the death and the hit points left. A creature's blow or missile fills the newest line when it is that
        /// attacker's (nobody's too: a trap's arrow) on the player, not landed yet, in the same moment; anything else is a line of its own (Other). A miss is the check's
        /// line already.
        /// </summary>
        internal void PlayerDamaged(in UWDamageRequest request, in UWDamageOutcome outcome, int hitPointsLeft)
        {
            int attacker = _landing ? _landingBlow.Attacker : 0;
            UWCombatEntry? last = Last();

            // The open line of this blow: a check's or a missile's on the player by the same attacker (nobody's too, a
            // trap's arrow), not landed yet, in the same moment.
            bool open = last != null && !last._landed && last.Kind != UWCombatKind.Marker && last.Result != UWCombatResult.None
                && last.Target.IsPlayer && last.Actor.Index == attacker && last.Clock == CurrentClock();

            // A miss lands nothing: it closes the check's line with the hit points as they are.
            if (request.Rule == UWDamageRule.Miss)
            {
                if (open && last != null)
                {
                    last._landed = true;
                    last.HitPointsLeft = hitPointsLeft;
                    NotifyUpdated(last);
                }

                return;
            }

            if (open && last != null)
            {
                last._landed = true;
                FillPlayerDamage(last, outcome, hitPointsLeft);
                NotifyUpdated(last);

                return;
            }

            if (request.Amount <= 0 && outcome.Applied <= 0 && !outcome.Died)
                return;

            UWCombatEntry entry = New(UWCombatKind.Other);

            entry.Actor = attacker > 0 ? PartyAt(attacker) : UWCombatParty.None;
            entry.Target = PlayerParty();
            entry.Part = request.BodyPart >= 0 ? request.BodyPart : -1;
            entry.Result = UWCombatResult.Hit;
            entry.Source = request.Source.ToString();
            entry.Rolled = request.Amount;
            entry._landed = true;
            FillPlayerDamage(entry, outcome, hitPointsLeft);
            Add(entry);
        }

        private static void FillPlayerDamage(UWCombatEntry entry, in UWDamageOutcome outcome, int hitPointsLeft)
        {
            entry.Damage = outcome.Applied;
            entry.Armour = outcome.Requested != outcome.AfterArmour ? outcome.Requested - outcome.AfterArmour : -1;
            entry.Halving = outcome.AfterEasy != outcome.AfterArmour || outcome.Applied != outcome.AfterEasy
                ? outcome.AfterArmour : -1;
            entry.Death = outcome.Died;
            entry.HitPointsLeft = hitPointsLeft;
        }

        /// <summary>UWCreatureDeath.OnDeathStarted: a creature's death began, with the experience a kill by the player gave
        /// (-1 none). Into the newest line when it is about this creature; else a line of its own.</summary>
        internal void CreatureDied(UWCreatureActor actor, bool byPlayer, int experience)
        {
            UWCombatParty target = PartyOf(actor);
            UWCombatEntry? last = Last();

            if (last != null && last.Kind != UWCombatKind.Marker && !last.Death && last.Target.SameAs(target))
            {
                last.Death = true;
                last.Experience = experience;
                NotifyUpdated(last);

                return;
            }

            UWCombatEntry entry = New(byPlayer ? UWCombatKind.PlayerBlow : UWCombatKind.Other);

            entry.Actor = byPlayer ? PlayerParty() : UWCombatParty.None;
            entry.Target = target;
            entry.Death = true;
            entry.Experience = experience;
            entry.HitPointsLeft = actor.Npc.HitPoints;
            Add(entry);
        }

        /// <summary>The sources of the second game's special weapons' powers (UWCombatVariantUw2.HealPower ... EveryHitPower,
        /// power n at n - 1; both door powers open).</summary>
        public static readonly string[] PowerSources =
        {
            "PowerHeal", "PowerWardUndead", "PowerFireball", "PowerHold", "PowerOpen", "PowerOpen"
        };

        /// <summary>
        /// A SPECIAL WEAPON'S POWER did its deed after the player's hit (UW2 player_attack's specweap, UWWeaponPowersUw2;
        /// hand test 351: the petrifying sword showed nothing): a line of its own, the player's, on the creature or the door;
        /// the hit points the heal gave in the note. _landed at once, so the damage of the power's own spell (the fireball)
        /// is a line of its own; a death it causes at once still comes into it.
        /// </summary>
        public void WeaponPower(int power, UWCombatParty target, int healed = -1)
        {
            if (power < 1 || power > PowerSources.Length)
                return;

            UWCombatEntry entry = New(UWCombatKind.PlayerBlow);

            entry.Actor = PlayerParty();
            entry.Target = target;
            entry.Source = PowerSources[power - 1];
            entry.Note = healed >= 0 ? healed.ToString(CultureInfo.InvariantCulture) : string.Empty;
            entry._landed = true;
            Add(entry);
        }

        /// <summary>A marker line (a new game, a load, a switch, a log left out) at the game clock of a new line.</summary>
        public void Mark(UWCombatMarker marker, string? note = null)
        {
            Mark(marker, note, CurrentClock());
        }

        /// <summary>A marker line at a given game clock (a load's: the session's player has not started yet).</summary>
        public void Mark(UWCombatMarker marker, string? note, long clock)
        {
            UWCombatEntry entry = New(UWCombatKind.Marker);

            entry.Clock = clock;

            entry.Marker = marker;
            entry.Note = note ?? string.Empty;
            entry._landed = true;
            Add(entry);
        }

        // ------------------------------------------------- Parties

        /// <summary>Who is at a master list index: the player, a creature of the session's world, or nobody.</summary>
        public UWCombatParty PartyAt(int index)
        {
            if (index == UWCritterBrain.PlayerIndex)
                return PlayerParty();

            if (index <= 0)
                return UWCombatParty.None;

            UWCreatureActor? actor = ActorAt != null ? ActorAt(index) : SessionActorAt(index);

            return actor != null ? PartyOf(actor) : new UWCombatParty(-1, index, string.Empty, string.Empty);
        }

        private UWCreatureActor? SessionActorAt(int index)
        {
            UWSessionWorld world = _session.World;

            return world != null ? world.Actors.AtIndex(index) : null;
        }

        /// <summary>A creature: its id, its index, its name by the look's rule (UWCombatNames) and the name shown.</summary>
        public UWCombatParty PartyOf(UWCreatureActor actor)
        {
            if (actor == null || actor.Npc == null)
                return UWCombatParty.None;

            int id = actor.Npc.ID;
            string name = UWCombatNames.GameName(_session.Game, Strings(), actor.Npc);

            return new UWCombatParty(id, actor.Index, name, UWCombatNames.Shown(_session.Program, id, actor.Index, name));
        }

        /// <summary>A thing struck (a door, a barrel): its id and its name; -1 for none known.</summary>
        public UWCombatParty ThingParty(int objectId)
        {
            if (objectId < 0)
                return UWCombatParty.None;

            string name = UWCombatNames.ThingName(Strings(), objectId);

            return new UWCombatParty(objectId, 0, name, name);
        }

        private UWStrings? Strings()
        {
            UWGameData? data = _session.Data;

            return data != null ? data.Strings : null;
        }

        private static UWCombatParty PlayerParty()
        {
            return new UWCombatParty(UWCritterCombat.PlayerCritterObjectId, UWCritterBrain.PlayerIndex, UWCombatNames.PlayerName,
                UWCombatNames.PlayerName);
        }

        public static UWCombatResult ResultOf(UWSkillCheck.ResultEnum result)
        {
            switch (result)
            {
                case UWSkillCheck.ResultEnum.CriticalSuccess:
                    return UWCombatResult.Critical;

                case UWSkillCheck.ResultEnum.Success:
                    return UWCombatResult.Hit;

                case UWSkillCheck.ResultEnum.CriticalFailure:
                    return UWCombatResult.Fumble;

                default:
                    return UWCombatResult.Miss;
            }
        }

        // ------------------------------------------------- Lines

        private UWCombatEntry New(UWCombatKind kind)
        {
            return new UWCombatEntry { Kind = kind, Clock = CurrentClock() };
        }

        private long CurrentClock()
        {
            if (Clock != null)
                return Clock();

            UWPlayerVitals? vitals = _session.PlayerState.Vitals;

            return vitals != null ? vitals.ClockValue : 0;
        }

        private UWCombatEntry? Last()
        {
            return _entries.Count > 0 ? _entries[_entries.Count - 1] : null;
        }

        private void Add(UWCombatEntry entry)
        {
            _entries.Add(entry);
            Changed?.Invoke(entry, true);
        }

        private void NotifyUpdated(UWCombatEntry entry)
        {
            Changed?.Invoke(entry, false);
        }

        /// <summary>Takes a loaded history in place of this log's lines (a save's COMBAT.GZ), the working file starting
        /// anew from them.</summary>
        public void ReplaceWith(IEnumerable<UWCombatEntry> entries)
        {
            _entries.Clear();

            foreach (UWCombatEntry entry in entries)
            {
                entry._landed = true;
                _entries.Add(entry);
            }

            WrittenUpTo = 0;
            _checkNoted = false;
        }

        // ------------------------------------------------- The sessions and the files they keep

        /// <summary>The working file of a game's running play: CombatLogs/current-uw1.gz in the folder the engine names
        /// (UWProgramRun.CombatLogFolder); null without one.</summary>
        public static string? WorkingFileOf(UWProgramRun program, IUWGameProfile game)
        {
            string? folder = program.CombatLogFolder;

            if (string.IsNullOrEmpty(folder))
                return null;

            return Path.Combine(folder, "current-" + game.GameFolder.ToLowerInvariant() + ".gz");
        }

        /// <summary>
        /// THE WORKING FILE'S WRITE: the session's lines since the last write appended to its
        /// game's working file. The engine calls it every two minutes of real time and on quitting; a new session calls it
        /// for the one it replaces (StartSession). Nothing with the option off or without a folder.
        /// </summary>
        public bool FlushWorkingFile()
        {
            if (!IsOn)
                return false;

            string? path = WorkingFileOf(_session.Program, _session.Game);

            return path != null && AppendTo(path, "game=" + _session.Game.GameFolder.ToLowerInvariant());
        }

        /// <summary>
        /// A SESSION BEGINS (UWSaveCodec.Load: a new game or a load). The session it replaces writes its last lines into
        /// its working file. A load takes the save's COMBAT.GZ as its history when the file names this PLAYER.DAT by its
        /// hash; one that does not fit (another program saved into the slot since) or cannot be read is left out, and a
        /// marker says so. Then the markers: the switch of game, the load (the slot's folder name) or the new game. The
        /// working file starts anew. savegamePath: the save's folder, null for a new game; clock: the save's game clock.
        /// Nothing with the option off.
        /// </summary>
        public void StartSession(UWGameSession? previous, string? savegamePath, long clock)
        {
            if (!IsOn)
                return;

            if (previous != null && previous != _session)
                previous.CombatLog.FlushWorkingFile();

            IUWGameProfile game = _session.Game;
            IUWGameProfile? last = _session.Program.CombatLogGame;
            bool switched = last != null && last.GameFolder != game.GameFolder;
            string? leftOut = null;

            _session.Program.CombatLogGame = game;

            if (!string.IsNullOrEmpty(savegamePath))
            {
                string file = Path.Combine(savegamePath, SaveFileName);

                if (File.Exists(file))
                {
                    if (!TryRead(file, out Dictionary<string, string> header, out List<UWCombatEntry> entries))
                        leftOut = "unreadable";
                    else if (!header.TryGetValue("player-dat", out string hash)
                        || hash != HashOf(Path.Combine(savegamePath, PlayerDatName)))
                        leftOut = "saved-over";
                    else
                        ReplaceWith(entries);
                }
            }

            if (switched)
                Mark(UWCombatMarker.Switched, game.Title, string.IsNullOrEmpty(savegamePath) ? 0 : clock);

            if (string.IsNullOrEmpty(savegamePath))
                Mark(UWCombatMarker.NewGame, null, 0);
            else
            {
                Mark(UWCombatMarker.Loaded, Path.GetFileName(savegamePath.TrimEnd('/', '\\')), clock);

                if (leftOut != null)
                    Mark(UWCombatMarker.LeftOut, leftOut, clock);
            }

            RestartWorkingFile();
        }

        /// <summary>
        /// A SAVE WAS WRITTEN (UWSaveCodec.Save): the session's whole log beside its PLAYER.DAT as COMBAT.GZ, with
        /// the save's game clock and the new PLAYER.DAT's hash. Nothing with the option off; a log that cannot be written
        /// leaves the save as it is (an older COMBAT.GZ no longer fits it and is left out on loading).
        /// </summary>
        public bool WriteForSave(string slotPath, long clock)
        {
            if (!IsOn || string.IsNullOrEmpty(slotPath))
                return false;

            string? hash = HashOf(Path.Combine(slotPath, PlayerDatName));

            return hash != null && WriteSaveFile(Path.Combine(slotPath, SaveFileName), clock, hash);
        }

        /// <summary>The character's file a save's log is bound to.</summary>
        public const string PlayerDatName = "PLAYER.DAT";

        // ------------------------------------------------- The files

        /// <summary>The comment line: the magic, the format's version and further key=value fields.</summary>
        public static string HeaderLine(params string[] fields)
        {
            StringBuilder line = new StringBuilder(Magic).Append('\t').Append("version=").Append(FormatVersion);

            foreach (string field in fields)
                if (!string.IsNullOrEmpty(field))
                    line.Append('\t').Append(Clean(field));

            return line.ToString();
        }

        /// <summary>The column names' line.</summary>
        public static string ColumnLine()
        {
            return string.Join("\t", Columns);
        }

        /// <summary>One entry as its data line (no line break).</summary>
        public static string ToLine(UWCombatEntry entry)
        {
            string[] cells =
            {
                entry.Clock.ToString(CultureInfo.InvariantCulture),
                KindWord(entry.Kind),
                Number(entry.Actor.Id),
                Number(entry.Actor.Index, 0),
                Clean(entry.Actor.Name),
                Clean(entry.Actor.Shown),
                Number(entry.Target.Id),
                Number(entry.Target.Index, 0),
                Clean(entry.Target.Name),
                Clean(entry.Target.Shown),
                PartWord(entry.Part),
                ResultWord(entry.Result),
                Number(entry.Damage),
                Clean(entry.Source),
                entry.Death ? "1" : string.Empty,
                Number(entry.Experience),
                Number(entry.Roll),
                Number(entry.Attack),
                Number(entry.Defence),
                Number(entry.Armour),
                Number(entry.Protection),
                Number(entry.Halving),
                Number(entry.Rolled),
                Number(entry.HitPointsLeft),
                MarkerWord(entry.Marker),
                Clean(entry.Note)
            };

            return string.Join("\t", cells);
        }

        /// <summary>Writes the header (when asked) and the lines from from to to (excluded).</summary>
        public void WriteLines(TextWriter writer, int from, int to, string? headerLine)
        {
            if (headerLine != null)
            {
                writer.Write(headerLine);
                writer.Write('\n');
                writer.Write(ColumnLine());
                writer.Write('\n');
            }

            for (int index = Math.Max(0, from); index < Math.Min(to, _entries.Count); index++)
            {
                writer.Write(ToLine(_entries[index]));
                writer.Write('\n');
            }
        }

        /// <summary>The whole log as text with its header - the window's export, a test.</summary>
        public string ToText(params string[] headerFields)
        {
            using (StringWriter writer = new StringWriter(CultureInfo.InvariantCulture))
            {
                WriteLines(writer, 0, _entries.Count, HeaderLine(headerFields));

                return writer.ToString();
            }
        }

        /// <summary>
        /// A SAVE'S LOG: the whole log, gzip-compressed, with the save's game clock and its
        /// PLAYER.DAT's hash in the header. Written beside the file and moved over the old one, so a failed write leaves
        /// the old one. False when it could not be written (the save stands without it).
        /// </summary>
        public bool WriteSaveFile(string path, long saveClock, string playerDatHash)
        {
            string temp = path + ".tmp";

            try
            {
                using (FileStream file = new FileStream(temp, FileMode.Create, FileAccess.Write))
                    WriteMember(file, 0, _entries.Count,
                        HeaderLine("clock=" + saveClock.ToString(CultureInfo.InvariantCulture), "player-dat=" + playerDatHash));

                if (File.Exists(path))
                    File.Delete(path);

                File.Move(temp, path);

                return true;
            }
            catch (Exception)
            {
                try
                {
                    if (File.Exists(temp))
                        File.Delete(temp);
                }
                catch (Exception)
                {
                }

                return false;
            }
        }

        /// <summary>
        /// THE WORKING FILE, WRITTEN IN INTERVALS: the lines since the last write as one more gzip member at the end
        /// of the file; the first member carries the header. Nothing new writes nothing. headerFields for the first
        /// member. False when it could not be written (the lines stay to be written next time).
        /// </summary>
        public bool AppendTo(string path, params string[] headerFields)
        {
            // A line still open (its landing to come) is written next time, so a line is written once and whole: the
            // newest line waits until it has landed.
            int upTo = _entries.Count;

            if (upTo > 0 && !_entries[upTo - 1]._landed)
                upTo--;

            if (upTo <= WrittenUpTo)
                return true;

            // A session that has played nothing yet (its markers and a loaded history only - the main menu's world, a
            // load without a fight) leaves the file as it is: the last play's lines stay readable.
            if (WrittenUpTo == 0 && upTo <= _ownFrom)
                return true;

            try
            {
                string folder = Path.GetDirectoryName(path);

                if (!string.IsNullOrEmpty(folder))
                    Directory.CreateDirectory(folder);

                bool isNewFile = WrittenUpTo == 0 || !File.Exists(path);

                using (FileStream file = new FileStream(path, isNewFile ? FileMode.Create : FileMode.Append, FileAccess.Write))
                    WriteMember(file, isNewFile ? 0 : WrittenUpTo, upTo, isNewFile ? HeaderLine(headerFields) : null);

                WrittenUpTo = upTo;

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Starts the working file anew: the next AppendTo writes the header and every line from the first - once
        /// a line of this session's own play follows the lines there are now.</summary>
        public void RestartWorkingFile()
        {
            WrittenUpTo = 0;
            _ownFrom = _entries.Count;
        }

        /// <summary>The first line of the session's own play (RestartWorkingFile); before it, nothing is written.</summary>
        private int _ownFrom;

        private void WriteMember(Stream stream, int from, int to, string? headerLine)
        {
            using (GZipStream zip = new GZipStream(stream, CompressionMode.Compress, true))
            using (StreamWriter writer = new StreamWriter(zip, new UTF8Encoding(false)))
                WriteLines(writer, from, to, headerLine);
        }

        /// <summary>The header's key=value fields and the lines of a log file (gzip). False when it cannot be read or is no
        /// combat log; lines of a later format are read by their column names, unknown columns left out.</summary>
        public static bool TryRead(string path, out Dictionary<string, string> header, out List<UWCombatEntry> entries)
        {
            header = new Dictionary<string, string>();
            entries = new List<UWCombatEntry>();

            try
            {
                using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read))
                using (GZipStream zip = new GZipStream(file, CompressionMode.Decompress))
                using (StreamReader reader = new StreamReader(zip, new UTF8Encoding(false)))
                    return TryParse(reader, header, entries);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Reads a log's text (see TryRead).</summary>
        public static bool TryParse(TextReader reader, Dictionary<string, string> header, List<UWCombatEntry> entries)
        {
            string line = reader.ReadLine();

            if (line == null || !line.StartsWith(Magic + "\t", StringComparison.Ordinal))
                return false;

            foreach (string field in line.Split('\t'))
            {
                int equals = field.IndexOf('=');

                if (equals > 0)
                    header[field.Substring(0, equals)] = field.Substring(equals + 1);
            }

            string columns = reader.ReadLine();

            if (columns == null)
                return false;

            Dictionary<string, int> columnIndex = new Dictionary<string, int>();
            string[] names = columns.Split('\t');

            for (int index = 0; index < names.Length; index++)
                columnIndex[names[index]] = index;

            if (!columnIndex.ContainsKey("clock") || !columnIndex.ContainsKey("kind"))
                return false;

            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0 || line[0] == '#')
                    continue;

                string[] cells = line.Split('\t');

                string Cell(string name) => columnIndex.TryGetValue(name, out int at) && at < cells.Length ? cells[at] : string.Empty;

                int Int(string name, int empty = -1) =>
                    int.TryParse(Cell(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : empty;

                UWCombatEntry entry = new UWCombatEntry
                {
                    Clock = long.TryParse(Cell("clock"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long clock) ? clock : 0,
                    Kind = KindOf(Cell("kind")),
                    Actor = new UWCombatParty(Int("actor_id"), Int("actor_index", 0), Cell("actor_name"), Cell("actor_shown")),
                    Target = new UWCombatParty(Int("target_id"), Int("target_index", 0), Cell("target_name"), Cell("target_shown")),
                    Part = PartOf(Cell("part")),
                    Result = ResultFromWord(Cell("result")),
                    Damage = Int("damage"),
                    Source = Cell("source"),
                    Death = Cell("death") == "1",
                    Experience = Int("experience"),
                    Roll = Int("roll"),
                    Attack = Int("attack"),
                    Defence = Int("defence"),
                    Armour = Int("armour"),
                    Protection = Int("protection"),
                    Halving = Int("halving"),
                    Rolled = Int("rolled"),
                    HitPointsLeft = Int("hp_left"),
                    Marker = MarkerOf(Cell("marker")),
                    Note = Cell("note"),
                    _landed = true
                };

                entries.Add(entry);
            }

            return true;
        }

        /// <summary>The hash a save's log names its PLAYER.DAT by: SHA-256 of the file's bytes, lower-case hex; null when
        /// the file cannot be read.</summary>
        public static string? HashOf(string playerDat)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(playerDat);

                using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(bytes);
                    StringBuilder text = new StringBuilder(hash.Length * 2);

                    foreach (byte hashByte in hash)
                        text.Append(hashByte.ToString("x2", CultureInfo.InvariantCulture));

                    return text.ToString();
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        // ------------------------------------------------- Words of the files (English, fixed)

        public static string KindWord(UWCombatKind kind)
        {
            switch (kind)
            {
                case UWCombatKind.PlayerBlow:
                    return "player-blow";

                case UWCombatKind.CreatureBlow:
                    return "creature-blow";

                case UWCombatKind.Marker:
                    return "marker";

                default:
                    return "other";
            }
        }

        public static string ResultWord(UWCombatResult result)
        {
            switch (result)
            {
                case UWCombatResult.Hit:
                    return "hit";

                case UWCombatResult.Miss:
                    return "miss";

                case UWCombatResult.Critical:
                    return "critical";

                case UWCombatResult.Fumble:
                    return "fumble";

                default:
                    return string.Empty;
            }
        }

        public static string PartWord(int part)
        {
            switch (part)
            {
                case UWArmourProtection.PartBody:
                    return "body";

                case UWArmourProtection.PartHands:
                    return "hands";

                case UWArmourProtection.PartLegs:
                    return "legs";

                case UWArmourProtection.PartHead:
                    return "head";

                default:
                    return string.Empty;
            }
        }

        public static string MarkerWord(UWCombatMarker marker)
        {
            switch (marker)
            {
                case UWCombatMarker.NewGame:
                    return "new-game";

                case UWCombatMarker.Loaded:
                    return "loaded";

                case UWCombatMarker.Switched:
                    return "switched";

                case UWCombatMarker.LeftOut:
                    return "left-out";

                default:
                    return string.Empty;
            }
        }

        private static UWCombatKind KindOf(string word)
        {
            foreach (UWCombatKind kind in new[] { UWCombatKind.PlayerBlow, UWCombatKind.CreatureBlow, UWCombatKind.Marker })
                if (KindWord(kind) == word)
                    return kind;

            return UWCombatKind.Other;
        }

        private static UWCombatResult ResultFromWord(string word)
        {
            foreach (UWCombatResult result in new[] { UWCombatResult.Hit, UWCombatResult.Miss, UWCombatResult.Critical, UWCombatResult.Fumble })
                if (ResultWord(result) == word)
                    return result;

            return UWCombatResult.None;
        }

        private static int PartOf(string word)
        {
            for (int part = 0; part < UWArmourProtection.PartCount; part++)
                if (PartWord(part) == word)
                    return part;

            return -1;
        }

        private static UWCombatMarker MarkerOf(string word)
        {
            foreach (UWCombatMarker marker in new[] { UWCombatMarker.NewGame, UWCombatMarker.Loaded, UWCombatMarker.Switched, UWCombatMarker.LeftOut })
                if (MarkerWord(marker) == word)
                    return marker;

            return UWCombatMarker.None;
        }

        private static string Number(int value, int emptyAt = -1)
        {
            return value == emptyAt ? string.Empty : value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A cell without the separators: tabs and line breaks become spaces.</summary>
        private static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text.IndexOfAny(new[] { '\t', '\r', '\n' }) < 0 ? text
                : text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }
    }

    /// <summary>A defender the combat log can name: the creature behind it (UWCreatureActor, the Unity view's UWCritter).</summary>
    public interface IUWCombatLogged
    {
        UWCreatureActor LoggedActor { get; }
    }

    /// <summary>
    /// THE ONE NAMING PLACE of the combat log: a creature's name by the look's rule
    /// (UWItemDescriptions.DescribeCreature, CritterLook) without the attitude word - its conversation name when it has
    /// one, else its kind - in the game's own English, whatever language the game shows; and the name shown for it, which
    /// a later feature may put over the game's (UWProgramRun.CombatShownName) while the rules never see it.
    /// </summary>
    public static class UWCombatNames
    {
        /// <summary>The player's name in the files.</summary>
        public const string PlayerName = "player";

        /// <summary>A creature's English name: its conversation name (block 7, whoami + 0x10) when it has one, else its kind
        /// (block 4, bare), else the nameless kind's string of the game (the second game's Void creatures).</summary>
        public static string GameName(IUWGameProfile game, UWStrings? strings, UWNpc npc)
        {
            UWStrings? stringTable = strings;

            if (stringTable == null)
                return string.Empty;

            int who = npc.WhoAmI;

            if (who > 0)
            {
                string? name = Trim(stringTable.Original(UWConversations.PartnerNameStringBlock, UWConversations.GetPartnerNameIndex(who)));

                if (name != null)
                    return name;
            }

            string kind = ThingName(strings, npc.ID);

            if (kind.Length > 0)
                return kind;

            int kindString = game.Objects.NamelessCreatureKindString(npc);

            return kindString >= 0 ? Trim(stringTable.Original(1, kindString)) ?? string.Empty : string.Empty;
        }

        /// <summary>A thing's or a creature kind's English name (block 4, bare: "goblin", "door").</summary>
        public static string ThingName(UWStrings? strings, int objectId)
        {
            UWStrings? stringTable = strings;

            if (stringTable == null)
                return string.Empty;

            string? raw = Trim(stringTable.Original(UWGameTexts.ObjectNameBlock, objectId + 1));

            return raw != null ? UWObjectDescriptionFormatter.FormatBareItemName(raw) : string.Empty;
        }

        /// <summary>The name shown for a creature: the later feature's (UWProgramRun.CombatShownName) or the game's.</summary>
        public static string Shown(UWProgramRun program, int objectId, int index, string gameName)
        {
            Func<int, int, string>? nameOverride = program.CombatShownName;
            string? shown = nameOverride != null ? nameOverride(objectId, index) : null;

            return string.IsNullOrEmpty(shown) ? gameName : shown;
        }

        private static string? Trim(string? text)
        {
            string? trimmed = text != null ? text.Trim() : null;

            return string.IsNullOrEmpty(trimmed) ? null : trimmed;
        }
    }
}
