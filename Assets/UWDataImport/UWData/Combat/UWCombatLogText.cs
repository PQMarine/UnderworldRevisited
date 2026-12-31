#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ROLE OF A PIECE OF A COMBAT LOG LINE: the views style a piece by its role through the one
    /// style table (UWCombatLogStyles), so no translation carries markup. Text is a template's own words between its
    /// placeholders.
    /// </summary>
    public enum UWCombatRole
    {
        Text,
        Time,
        Actor,
        Target,
        Part,
        Hit,
        Miss,
        Critical,

        /// <summary>Damage the player takes.</summary>
        DamageToPlayer,

        /// <summary>Damage the player deals.</summary>
        DamageByPlayer,

        /// <summary>Any other damage (a trap on a creature, a creature on a creature).</summary>
        Damage,

        Death,
        Experience,
        Healing,
        Source,

        /// <summary>The detail numbers under a line.</summary>
        Detail,

        /// <summary>A marker line (a new game, a load, a switch, a log left out).</summary>
        Marker
    }

    /// <summary>One piece of a line: its words and its role.</summary>
    public readonly struct UWCombatSegment
    {
        public readonly string Text;

        public readonly UWCombatRole Role;

        public UWCombatSegment(string text, UWCombatRole role)
        {
            Text = text ?? string.Empty;
            Role = role;
        }
    }

    /// <summary>The view's four filters: the three kinds of lines and the detail lines under them. A
    /// marker line shows whatever is chosen.</summary>
    [Flags]
    public enum UWCombatFilter
    {
        None = 0,
        PlayerBlows = 1,
        CreatureBlows = 2,
        Other = 4,
        Details = 8,
        All = PlayerBlows | CreatureBlows | Other | Details
    }

    /// <summary>
    /// THE WORDS OF A COMBAT LOG LINE: an entry as segments with roles, in the language the
    /// game shows - the templates are UWText's (en, de, el and the community packs), the names of creatures and things the
    /// game's own in its language from the ids (UWGameTexts.TheObjectName, the language's grammar), a creature's own name and a
    /// name shown over the game's as recorded. So a log loaded from a file reads in the language of today.
    ///
    /// A line: the game clock's time (minutes:seconds), then the action, the body part, a critical, the damage that landed,
    /// the death and the experience. The detail line under it: the check's roll, attack and defence, the protection, the
    /// rolled damage, the armour's part, the damage before a halving, the hit points left.
    ///
    /// Engine-free: the window (UWModernCombatLog) and the help's Combat tab draw what this builds (UWCombatLogList).
    /// </summary>
    public static class UWCombatLogText
    {        /// <summary>Whether the filters show an entry: a marker always.</summary>
        public static bool Shows(UWCombatEntry entry, UWCombatFilter filter)
        {
            switch (entry.Kind)
            {
                case UWCombatKind.PlayerBlow:
                    return (filter & UWCombatFilter.PlayerBlows) != 0;

                case UWCombatKind.CreatureBlow:
                    return (filter & UWCombatFilter.CreatureBlows) != 0;

                case UWCombatKind.Other:
                    return (filter & UWCombatFilter.Other) != 0;

                default:
                    return true;
            }
        }

        /// <summary>
        /// The game clock as short as it goes (a large count of minutes says little): minutes:seconds
        /// below an hour ("0:07", "14:05"), hours:minutes:seconds below a day ("2:14:05"), then the days before it
        /// ("3d 2:14:05", the day's letter from the language).
        /// </summary>
        public static string TimeText(long clock)
        {
            long totalSeconds = Math.Max(0L, clock) / UWCombatLog.ClockPerSecond;
            long minutes = totalSeconds / 60L;
            long hours = minutes / 60L;
            long days = hours / 24L;
            string seconds = (totalSeconds % 60L).ToString("00", CultureInfo.InvariantCulture);

            if (hours == 0L)
                return minutes.ToString(CultureInfo.InvariantCulture) + ":" + seconds;

            string time = (hours % 24L).ToString(CultureInfo.InvariantCulture) + ":"
                + (minutes % 60L).ToString("00", CultureInfo.InvariantCulture) + ":" + seconds;

            if (days == 0L)
                return time;

            return UWText.T(DaysId).Replace("{0}", days.ToString(CultureInfo.InvariantCulture)).Replace("{1}", time);
        }

        private const string DaysId = "combat.time.days";

        // ------------------------------------------------- The ids (each written out, so the text table's check finds them)

        private static readonly string[] s_partIds = { "combat.part.body", "combat.part.hands", "combat.part.legs", "combat.part.head" };

        private static readonly string[] s_sourceNames =
        {
            "PlayerBlow", "CreatureBlow", "Missile", "Blast", "TargetSpell", "Trap", "Ward", "Lava", "Drowning", "Fall", "SleepSurface",
            "PotionTrap", "Leeches", "SleepPoison", "Starvation", "PoisonTick", "Curse", "Backfire", "VoidDrain", "ArrivalNowhere"
        };

        private static readonly string[] s_sourceIds =
        {
            "combat.source.player_blow", "combat.source.creature_blow", "combat.source.missile", "combat.source.blast",
            "combat.source.target_spell", "combat.source.trap", "combat.source.ward", "combat.source.lava", "combat.source.drowning",
            "combat.source.fall", "combat.source.sleep_surface", "combat.source.potion_trap", "combat.source.leeches",
            "combat.source.sleep_poison", "combat.source.starvation", "combat.source.poison_tick", "combat.source.curse",
            "combat.source.backfire", "combat.source.void_drain", "combat.source.arrival_nowhere"
        };

        /// <summary>The template ids a line is built from, by what it says.</summary>
        private const string YouHit = "combat.you.hit";

        private const string YouHitPart = "combat.you.hit_part";

        private const string YouMiss = "combat.you.miss";

        private const string HitsYou = "combat.it.hits_you";

        private const string HitsYouPart = "combat.it.hits_you_part";

        private const string MissesYou = "combat.it.misses_you";

        private const string Hits = "combat.it.hits";

        private const string HitsPart = "combat.it.hits_part";

        private const string Misses = "combat.it.misses";

        private const string HurtsYou = "combat.source.hurts_you";

        private const string Hurts = "combat.source.hurts";

        private const string KindId = "combat.kind";

        private const string Something = "combat.source.unknown";

        private const string CriticalId = "combat.critical";

        private const string FumbleId = "combat.fumble";

        private const string DamageId = "combat.damage";

        private const string EndId = "combat.end";

        private const string TimesId = "combat.times";

        private const string DiesId = "combat.dies";

        private const string YouDieId = "combat.you_die";

        private const string ExperienceId = "combat.experience";

        private static readonly string[] s_markerIds =
        {
            "combat.marker.new_game", "combat.marker.loaded", "combat.marker.switched", "combat.marker.left_out"
        };

        private static readonly string[] s_leftOutWords = { "unreadable", "saved-over" };

        private static readonly string[] s_leftOutIds = { "combat.left_out.unreadable", "combat.left_out.saved_over" };

        /// <summary>The powers' templates by UWCombatLog.PowerSources' order (both door powers open).</summary>
        private static readonly string[] s_powerIds =
        {
            "combat.power.heal", "combat.power.ward_undead", "combat.power.fireball", "combat.power.hold", "combat.power.open",
            "combat.power.open"
        };

        private static readonly string[] s_detailIds =
        {
            "combat.detail.roll", "combat.detail.attack", "combat.detail.defence", "combat.detail.protection", "combat.detail.rolled",
            "combat.detail.armour", "combat.detail.halving", "combat.detail.hp"
        };

        // ------------------------------------------------- The line

        /// <summary>
        /// The entry's line into into (cleared first): the time, a space, the words. data gives the names in the game's
        /// language (null: the recorded English names). times above 1: a group of that many lines (UWCombatLogList).
        /// </summary>
        public static void Line(UWCombatEntry entry, UWGameTexts texts, List<UWCombatSegment> into, int times = 1)
        {
            into.Clear();
            into.Add(new UWCombatSegment(TimeText(entry.Clock), UWCombatRole.Time));
            into.Add(new UWCombatSegment(" ", UWCombatRole.Text));

            int wordsFrom = into.Count;

            if (entry.Kind == UWCombatKind.Marker)
                Marker(entry, into);
            else
                Action(entry, texts, times, into);

            Capitalise(into, wordsFrom);
        }

        /// <summary>The entry's detail numbers into into (cleared first); empty when it has none.</summary>
        public static void Detail(UWCombatEntry entry, List<UWCombatSegment> into)
        {
            into.Clear();

            if (entry.Kind == UWCombatKind.Marker)
                return;

            int[] values =
            {
                entry.Roll, entry.Attack, entry.Defence, entry.Protection, entry.Rolled, entry.Armour, entry.Halving,
                entry.HitPointsLeft
            };

            for (int at = 0; at < values.Length; at++)
            {
                if (values[at] < 0)
                    continue;

                if (into.Count > 0)
                    into.Add(new UWCombatSegment(", ", UWCombatRole.Detail));

                Template(into, s_detailIds[at], UWCombatRole.Detail,
                    new UWCombatSegment(values[at].ToString(CultureInfo.InvariantCulture), UWCombatRole.Detail));
            }
        }

        /// <summary>The segments' words without their roles.</summary>
        public static string Plain(IReadOnlyList<UWCombatSegment> segments)
        {
            StringBuilder text = new StringBuilder();

            foreach (UWCombatSegment segment in segments)
                text.Append(segment.Text);

            return text.ToString();
        }

        private static void Action(UWCombatEntry entry, UWGameTexts texts, int times, List<UWCombatSegment> into)
        {
            int power = entry.Actor.IsPlayer ? Array.IndexOf(UWCombatLog.PowerSources, entry.Source) : -1;

            if (power >= 0)
            {
                Power(entry, texts, power, into);

                return;
            }

            bool miss = entry.Result == UWCombatResult.Miss || entry.Result == UWCombatResult.Fumble;
            bool hasPart = !miss && entry.Part >= 0 && entry.Part < s_partIds.Length;
            UWCombatSegment part = hasPart ? new UWCombatSegment(UWText.T(s_partIds[entry.Part]), UWCombatRole.Part) : default;
            UWCombatRole verb = miss ? UWCombatRole.Miss : UWCombatRole.Hit;
            bool playerActs = entry.Actor.IsPlayer;
            bool playerTakes = entry.Target.IsPlayer;

            if (playerActs)
            {
                UWCombatSegment target = Name(entry.Target, texts, UWGrammarCase.Accusative, UWCombatRole.Target);

                if (miss)
                    Template(into, YouMiss, verb, target);
                else if (hasPart)
                    Template(into, YouHitPart, verb, target, part);
                else
                    Template(into, YouHit, verb, target);
            }
            else if (!entry.Actor.IsNobody)
            {
                UWCombatSegment actor = Name(entry.Actor, texts, UWGrammarCase.Nominative, UWCombatRole.Actor);

                if (playerTakes)
                {
                    if (miss)
                        Template(into, MissesYou, verb, actor);
                    else if (hasPart)
                        Template(into, HitsYouPart, verb, actor, part);
                    else
                        Template(into, HitsYou, verb, actor);
                }
                else
                {
                    UWCombatSegment target = Name(entry.Target, texts, UWGrammarCase.Accusative, UWCombatRole.Target);

                    if (miss)
                        Template(into, Misses, verb, actor, target);
                    else if (hasPart)
                        Template(into, HitsPart, verb, actor, target, part);
                    else
                        Template(into, Hits, verb, actor, target);
                }
            }
            else
            {
                // Nobody behind it (a trap's arrow, lava, a fall): its source does it.
                UWCombatSegment source = new UWCombatSegment(SourceWord(entry.Source), UWCombatRole.Source);

                if (playerTakes)
                    Template(into, miss ? MissesYou : HurtsYou, verb, source);
                else
                {
                    UWCombatSegment target = Name(entry.Target, texts, UWGrammarCase.Accusative, UWCombatRole.Target);

                    Template(into, miss ? Misses : Hurts, verb, source, target);
                }
            }

            if (entry.Result == UWCombatResult.Critical)
                Template(into, CriticalId, UWCombatRole.Critical);
            else if (entry.Result == UWCombatResult.Fumble)
                Template(into, FumbleId, UWCombatRole.Miss);

            if (entry.Damage >= 0 && !miss)
            {
                UWCombatRole damage = playerTakes ? UWCombatRole.DamageToPlayer
                    : playerActs ? UWCombatRole.DamageByPlayer : UWCombatRole.Damage;

                Template(into, DamageId, UWCombatRole.Text,
                    new UWCombatSegment(entry.Damage.ToString(CultureInfo.InvariantCulture), damage));
            }

            // A group of repeated lines (UWCombatLogList): how many it stands for.
            if (times > 1)
                Template(into, TimesId, UWCombatRole.Text,
                    new UWCombatSegment(times.ToString(CultureInfo.InvariantCulture), UWCombatRole.Text));

            End(entry, playerTakes, into);
        }

        /// <summary>A special weapon's power (UWCombatLog.WeaponPower): the heal's hit points, else the deed on the target.</summary>
        private static void Power(UWCombatEntry entry, UWGameTexts texts, int power, List<UWCombatSegment> into)
        {
            UWCombatSegment piece = UWCombatLog.PowerSources[power] == "PowerHeal"
                ? new UWCombatSegment(entry.Note ?? string.Empty, UWCombatRole.Healing)
                : Name(entry.Target, texts, UWGrammarCase.Accusative, UWCombatRole.Target);

            Template(into, s_powerIds[power], UWCombatRole.Source, piece);
            End(entry, false, into);
        }

        /// <summary>The full stop, then the death and the experience.</summary>
        private static void End(UWCombatEntry entry, bool playerTakes, List<UWCombatSegment> into)
        {
            Template(into, EndId, UWCombatRole.Text);

            if (entry.Death)
                Template(into, playerTakes ? YouDieId : DiesId, UWCombatRole.Death);

            if (entry.Experience > 0)
                Template(into, ExperienceId, UWCombatRole.Experience,
                    new UWCombatSegment(entry.Experience.ToString(CultureInfo.InvariantCulture), UWCombatRole.Experience));
        }

        private static void Marker(UWCombatEntry entry, List<UWCombatSegment> into)
        {
            int marker = (int)entry.Marker - 1;

            if (marker < 0 || marker >= s_markerIds.Length)
            {
                into.Add(new UWCombatSegment(entry.Note, UWCombatRole.Marker));

                return;
            }

            string note = entry.Note ?? string.Empty;

            if (entry.Marker == UWCombatMarker.LeftOut)
            {
                int word = Array.IndexOf(s_leftOutWords, note);

                if (word >= 0)
                    note = UWText.T(s_leftOutIds[word]);
            }

            Template(into, s_markerIds[marker], UWCombatRole.Marker, new UWCombatSegment(note, UWCombatRole.Marker));
        }

        /// <summary>
        /// A party's name in the game's language: the player is the templates' own "you"; a creature's own name (a
        /// conversation partner's) and a name shown over the game's as recorded; a kind of creature or a thing by its id
        /// through the language's grammar in the case (English the bare name in the frame "the {0}", German with the article).
        /// </summary>
        private static UWCombatSegment Name(in UWCombatParty party, UWGameTexts texts, UWGrammarCase grammarCase, UWCombatRole role)
        {
            if (party.IsNobody)
                return new UWCombatSegment(UWText.T(Something), role);

            string shown = string.IsNullOrEmpty(party.Shown) ? party.Name : party.Shown;

            if (shown != party.Name || party.Id < 0)
                return new UWCombatSegment(shown, role);

            bool kind = texts.Strings == null
                || string.IsNullOrEmpty(party.Name) || UWCombatNames.ThingName(texts.Strings, party.Id) == party.Name;

            // A CONVERSATION NAME IN LOWER CASE is a role, not a person (the second game's castle "soldier", hand test 351:
            // "You hit soldier"): the kind's frame around it as recorded ("the soldier"), not the kind's word by the id.
            if (!kind && char.IsLower(party.Name[0]))
                return new UWCombatSegment(UWText.T(KindId).Replace("{0}", party.Name), role);

            if (!kind)
                return new UWCombatSegment(party.Name, role);

            string word = texts.TheObjectName(party.Id, grammarCase, party.Name);

            return new UWCombatSegment(UWText.T(KindId).Replace("{0}", word), role);
        }

        private static string SourceWord(string source)
        {
            int at = Array.IndexOf(s_sourceNames, source ?? string.Empty);

            return at >= 0 ? UWText.T(s_sourceIds[at]) : UWText.T(Something);
        }

        /// <summary>A template's words: its own text in frame, each {n} the n-th piece with its own role.</summary>
        private static void Template(List<UWCombatSegment> into, string id, UWCombatRole frame, params UWCombatSegment[] pieces)
        {
            string template = UWText.T(id);
            int from = 0;

            for (int at = 0; at < template.Length; at++)
            {
                if (template[at] != '{')
                    continue;

                int close = template.IndexOf('}', at + 1);

                if (close < 0 || !int.TryParse(template.Substring(at + 1, close - at - 1), NumberStyles.None,
                    CultureInfo.InvariantCulture, out int piece) || piece >= pieces.Length)
                    continue;

                if (at > from)
                    into.Add(new UWCombatSegment(template.Substring(from, at - from), frame));

                into.Add(pieces[piece]);
                from = close + 1;
                at = close;
            }

            if (from < template.Length)
                into.Add(new UWCombatSegment(template.Substring(from), frame));
        }

        /// <summary>The first letter of the words a capital (German "der Goblin trifft dich" at the line's start).</summary>
        private static void Capitalise(List<UWCombatSegment> into, int from)
        {
            for (int at = from; at < into.Count; at++)
            {
                string text = into[at].Text;

                if (text.Length == 0)
                    continue;

                if (char.IsLower(text[0]))
                    into[at] = new UWCombatSegment(char.ToUpperInvariant(text[0]) + text.Substring(1), into[at].Role);

                return;
            }
        }
    }

    /// <summary>A role's look: a colour ("#rrggbb", null the window's text colour), bold, dimmed.</summary>
    public readonly struct UWCombatStyle
    {
        public readonly string? Colour;

        public readonly bool Bold;

        public readonly bool Dim;

        public UWCombatStyle(string? colour, bool bold = false, bool dim = false)
        {
            Colour = colour;
            Bold = bold;
            Dim = dim;
        }
    }

    /// <summary>
    /// THE ONE STYLE TABLE of the combat log: each role's colour, bold and dim, with a default
    /// palette for the dark grounds of the windows - the player's damage yellow, damage on the player red, a critical bold,
    /// a death and the experience lit, the detail line dimmed. The views turn segments into rich text through it (Rich); the
    /// translations carry no markup.
    /// </summary>
    public static class UWCombatLogStyles
    {
        /// <summary>The dimmed look's alpha, as two hex digits after the colour.</summary>
        private const string DimAlpha = "99";

        /// <summary>The colour of a dimmed piece without a colour of its own.</summary>
        private const string DimText = "#b4b4b4";

        private static readonly UWCombatStyle[] s_default = Default();

        private static UWCombatStyle[] Default()
        {
            UWCombatStyle[] styles = new UWCombatStyle[Enum.GetValues(typeof(UWCombatRole)).Length];

            styles[(int)UWCombatRole.Text] = new UWCombatStyle(null);
            styles[(int)UWCombatRole.Time] = new UWCombatStyle(null, false, true);
            styles[(int)UWCombatRole.Actor] = new UWCombatStyle("#e6d6aa");
            styles[(int)UWCombatRole.Target] = new UWCombatStyle("#e6d6aa");
            styles[(int)UWCombatRole.Part] = new UWCombatStyle(null);
            styles[(int)UWCombatRole.Hit] = new UWCombatStyle(null);
            styles[(int)UWCombatRole.Miss] = new UWCombatStyle(null, false, true);
            styles[(int)UWCombatRole.Critical] = new UWCombatStyle("#ffb347", true);
            styles[(int)UWCombatRole.DamageToPlayer] = new UWCombatStyle("#ff5c4d", true);
            styles[(int)UWCombatRole.DamageByPlayer] = new UWCombatStyle("#ffd84d", true);
            styles[(int)UWCombatRole.Damage] = new UWCombatStyle("#e0a878");
            styles[(int)UWCombatRole.Death] = new UWCombatStyle("#ff8a8a", true);
            styles[(int)UWCombatRole.Experience] = new UWCombatStyle("#8fe38f", true);
            styles[(int)UWCombatRole.Healing] = new UWCombatStyle("#7fd4ff");
            styles[(int)UWCombatRole.Source] = new UWCombatStyle("#c9a8f0");
            styles[(int)UWCombatRole.Detail] = new UWCombatStyle(null, false, true);
            styles[(int)UWCombatRole.Marker] = new UWCombatStyle("#8fb8ff");

            return styles;
        }

        /// <summary>A role's look in the default palette.</summary>
        public static UWCombatStyle Of(UWCombatRole role)
        {
            int at = (int)role;

            return at >= 0 && at < s_default.Length ? s_default[at] : default;
        }

        /// <summary>The segments as rich text (colour and bold tags), every piece dimmed with dim (the detail line).</summary>
        public static string Rich(IReadOnlyList<UWCombatSegment> segments, bool dim = false)
        {
            StringBuilder text = new StringBuilder();

            foreach (UWCombatSegment segment in segments)
            {
                if (segment.Text.Length == 0)
                    continue;

                UWCombatStyle style = Of(segment.Role);
                bool dimmed = dim || style.Dim;
                string? colour = style.Colour ?? (dimmed ? DimText : null);

                if (colour != null)
                    text.Append("<color=").Append(colour).Append(dimmed && style.Colour != null ? DimAlpha : string.Empty).Append('>');

                if (style.Bold)
                    text.Append("<b>");

                AppendEscaped(text, segment.Text);

                if (style.Bold)
                    text.Append("</b>");

                if (colour != null)
                    text.Append("</color>");
            }

            return text.ToString();
        }

        /// <summary>A piece's words without the tags' brackets: a name cannot open a tag.</summary>
        private static void AppendEscaped(StringBuilder builder, string text)
        {
            foreach (char character in text)
            {
                if (character == '<')
                    builder.Append('(');
                else if (character == '>')
                    builder.Append(')');
                else
                    builder.Append(character);
            }
        }
    }

    /// <summary>
    /// THE LINES A VIEW SHOWS: a log's entries as rich text, built once each and kept, with
    /// the filters' choice and every shown line's top, so a view draws only the lines in sight however long the log is.
    /// Recorded once, filtered here: a filter switched on shows its earlier lines too. Refreshed each frame: only new lines
    /// and the newest one (a landing, a death or the experience fill it in after it was made) are built again; another log,
    /// another language or a log replaced by a load builds anew.
    ///
    /// REPEATED LINES GROUPED (the second game's lava wrote a line per hit, several a second): shown lines one after the
    /// other with nobody behind them, of one source on one target, each within GroupGapSeconds of the one before and none
    /// after a death, are ONE shown line - the first one's time, the damage added up, "(n times)", the last one's death and
    /// hit points left. Only the view groups; the log and its files keep every line. A filter that hides the lines between
    /// two runs joins them, as the reader sees them one after the other.
    /// </summary>
    public sealed class UWCombatLogList
    {
        /// <summary>The longest pause between two lines of a group, in seconds of the game clock (the lava hits about seven
        /// times a second while the player stands in it).</summary>
        public const int GroupGapSeconds = 2;

        /// <summary>Each entry's own texts, by the entry's index.</summary>
        private readonly List<UWCombatEntry> _built = new List<UWCombatEntry>();

        private readonly List<string> _main = new List<string>();

        private readonly List<string> _detail = new List<string>();

        /// <summary>THE SHOWN LINES, by the shown index: the first entry, the last, how many entries, the texts.</summary>
        private readonly List<int> _shown = new List<int>();

        private readonly List<int> _last = new List<int>();

        private readonly List<int> _times = new List<int>();

        private readonly List<string> _lineMain = new List<string>();

        private readonly List<string> _lineDetail = new List<string>();

        private readonly List<float> _tops = new List<float>();

        /// <summary>Each shown line's wrapped lines at the last Layout's width, -1 not counted yet; the same for its
        /// detail.</summary>
        private readonly List<int> _mainLines = new List<int>();

        private readonly List<int> _detailLines = new List<int>();

        /// <summary>How many entries the shown lines have been made from.</summary>
        private int _placed;

        /// <summary>The width the lines were counted for.</summary>
        private int _widthKey = int.MinValue;

        private float _mainPitch = -1f;

        private float _detailPitch = -1f;

        private readonly List<UWCombatSegment> _segments = new List<UWCombatSegment>();

        private UWCombatLog? _log;

        private UWGameTexts? _texts;

        private int _language = -1;

        private UWCombatFilter _filter = UWCombatFilter.All;

        private float _mainHeight = -1f;

        private float _detailHeight = -1f;

        private bool _topsDirty = true;

        /// <summary>The lines shown, each as the index of its first entry in the log.</summary>
        public IReadOnlyList<int> Shown => _shown;

        /// <summary>All shown lines' height with the heights of the last Layout.</summary>
        public float Height { get; private set; }

        /// <summary>The filters the shown lines were chosen by.</summary>
        public UWCombatFilter Filter => _filter;

        /// <summary>Entries' lines built since the list was made (for the checks: a refresh builds only what changed).</summary>
        public int BuiltCount { get; private set; }

        /// <summary>Brings the list up to the log: new lines built, the newest built again, all built anew when the log, the
        /// data or the language changed or the entries were replaced. Returns whether the shown lines changed.</summary>
        public bool Refresh(UWCombatLog? log, UWCombatFilter filter, UWGameTexts texts, int languageVersion)
        {
            bool changed = false;
            IReadOnlyList<UWCombatEntry> entries = log != null ? log.Entries : Array.Empty<UWCombatEntry>();
            int built = _built.Count;

            if (log != _log || texts != _texts || languageVersion != _language || entries.Count < built
                || (built > 0 && (entries[0] != _built[0] || entries[built - 1] != _built[built - 1])))
            {
                _log = log;
                _texts = texts;
                _language = languageVersion;
                _built.Clear();
                _main.Clear();
                _detail.Clear();
                ClearShown();
                changed = true;
            }

            if (filter != _filter)
            {
                _filter = filter;
                ClearShown();
                changed = true;
            }

            // The newest line again: it may have been filled in since.
            if (_built.Count > 0)
            {
                int last = _built.Count - 1;

                _built.RemoveAt(last);
                _main.RemoveAt(last);
                _detail.RemoveAt(last);
                Build(entries[last], texts);
            }

            for (int at = _built.Count; at < entries.Count; at++)
                Build(entries[at], texts);

            // The last shown line again from its first entry: the newest may have been filled in, new ones may join it.
            int reopened = _shown.Count - 1;
            string? wasMain = null;
            string? wasDetail = null;
            int wasMainLines = -1;
            int wasDetailLines = -1;

            if (reopened >= 0)
            {
                wasMain = _lineMain[reopened];
                wasDetail = _lineDetail[reopened];
                wasMainLines = _mainLines[reopened];
                wasDetailLines = _detailLines[reopened];
                _placed = _shown[reopened];
                RemoveShownFrom(reopened);
            }
            else
                reopened = 0;

            for (int at = _placed; at < _built.Count; at++)
                Place(at);

            _placed = _built.Count;

            for (int shown = reopened; shown < _shown.Count; shown++)
                LineTexts(shown, texts);

            if (wasMain != null)
            {
                if (_shown.Count == reopened + 1 && _lineMain[reopened] == wasMain && _lineDetail[reopened] == wasDetail)
                {
                    // The same words: their counted lines stand.
                    _mainLines[reopened] = wasMainLines;
                    _detailLines[reopened] = wasDetailLines;
                }
                else
                    changed = true;
            }
            else if (_shown.Count > 0)
                changed = true;

            if (changed)
                _topsDirty = true;

            return changed;
        }

        private void Build(UWCombatEntry entry, UWGameTexts texts)
        {
            UWCombatLogText.Line(entry, texts, _segments);
            _main.Add(UWCombatLogStyles.Rich(_segments));
            UWCombatLogText.Detail(entry, _segments);
            _detail.Add(_segments.Count > 0 ? UWCombatLogStyles.Rich(_segments, true) : string.Empty);
            _built.Add(entry);
            BuiltCount++;
        }

        private void ClearShown()
        {
            RemoveShownFrom(0);
            _placed = 0;
        }

        private void RemoveShownFrom(int shown)
        {
            int count = _shown.Count - shown;

            if (count <= 0)
                return;

            _shown.RemoveRange(shown, count);
            _last.RemoveRange(shown, count);
            _times.RemoveRange(shown, count);
            _lineMain.RemoveRange(shown, count);
            _lineDetail.RemoveRange(shown, count);
            _mainLines.RemoveRange(shown, count);
            _detailLines.RemoveRange(shown, count);
        }

        /// <summary>An entry into the shown lines: hidden by the filters, into the last line's group, or a line of its own.</summary>
        private void Place(int entry)
        {
            UWCombatEntry builtEntry = _built[entry];

            if (!UWCombatLogText.Shows(builtEntry, _filter))
                return;

            int line = _shown.Count - 1;

            if (line >= 0 && Joins(_built[_shown[line]], _built[_last[line]], builtEntry))
            {
                _last[line] = entry;
                _times[line]++;

                return;
            }

            _shown.Add(entry);
            _last.Add(entry);
            _times.Add(1);
            _lineMain.Add(string.Empty);
            _lineDetail.Add(string.Empty);
            _mainLines.Add(-1);
            _detailLines.Add(-1);
        }

        /// <summary>
        /// Whether entry joins the group that began with first and so far ends with previous: damage with nobody behind
        /// it, of the same source on the same target, a hit, at most GroupGapSeconds after the one before, which did not
        /// kill.
        /// </summary>
        public static bool Joins(UWCombatEntry first, UWCombatEntry previous, UWCombatEntry entry)
        {
            return first.Kind == UWCombatKind.Other && entry.Kind == UWCombatKind.Other
                && first.Actor.IsNobody && entry.Actor.IsNobody
                && !string.IsNullOrEmpty(first.Source) && entry.Source == first.Source
                && entry.Target.SameAs(first.Target)
                && first.Result == UWCombatResult.Hit && entry.Result == UWCombatResult.Hit
                && !previous.Death
                && entry.Clock >= previous.Clock && entry.Clock - previous.Clock <= (long)GroupGapSeconds * UWCombatLog.ClockPerSecond;
        }

        /// <summary>A shown line's texts: an entry's own, or a group's made from its entries.</summary>
        private void LineTexts(int shown, UWGameTexts texts)
        {
            int first = _shown[shown];

            if (_times[shown] == 1)
            {
                _lineMain[shown] = _main[first];
                _lineDetail[shown] = _detail[first];

                return;
            }

            UWCombatEntry group = GroupOf(_built, first, _last[shown], _filter);

            UWCombatLogText.Line(group, texts, _segments, _times[shown]);
            _lineMain[shown] = UWCombatLogStyles.Rich(_segments);
            UWCombatLogText.Detail(group, _segments);
            _lineDetail[shown] = _segments.Count > 0 ? UWCombatLogStyles.Rich(_segments, true) : string.Empty;
        }

        /// <summary>
        /// A group's line as one entry: the first one's time, parties and source; the damage, the rolled damage and what the
        /// armour took added up; the damage before a halving added up when any was halved (the others' own damage); the
        /// last one's death, experience and hit points left. The entries from first to last the filters show.
        /// </summary>
        public static UWCombatEntry GroupOf(IReadOnlyList<UWCombatEntry> entries, int first, int last, UWCombatFilter filter)
        {
            UWCombatEntry firstEntry = entries[first];
            UWCombatEntry lastEntry = entries[last];
            UWCombatEntry group = new UWCombatEntry
            {
                Clock = firstEntry.Clock, Kind = firstEntry.Kind, Actor = firstEntry.Actor, Target = firstEntry.Target, Part = firstEntry.Part,
                Result = firstEntry.Result, Source = firstEntry.Source, Death = lastEntry.Death, Experience = lastEntry.Experience,
                HitPointsLeft = lastEntry.HitPointsLeft, Note = firstEntry.Note
            };

            bool halved = false;

            for (int at = first; at <= last; at++)
                if (UWCombatLogText.Shows(entries[at], filter) && entries[at].Halving >= 0)
                    halved = true;

            for (int at = first; at <= last; at++)
            {
                UWCombatEntry entry = entries[at];

                if (!UWCombatLogText.Shows(entry, filter))
                    continue;

                if (entry.Part != group.Part)
                    group.Part = -1;

                group.Damage = Add(group.Damage, entry.Damage);
                group.Rolled = Add(group.Rolled, entry.Rolled);
                group.Armour = Add(group.Armour, entry.Armour);

                if (halved)
                    group.Halving = Add(group.Halving, entry.Halving >= 0 ? entry.Halving : entry.Damage);
            }

            return group;
        }

        /// <summary>A sum of columns where -1 is none: none while neither has one.</summary>
        private static int Add(int sum, int value)
        {
            if (value < 0)
                return sum;

            return sum < 0 ? value : sum + value;
        }

        /// <summary>The rich text of a shown line.</summary>
        public string MainOf(int shown) => _lineMain[shown];

        /// <summary>The rich text of a shown line's detail line, "" without one.</summary>
        public string DetailOf(int shown) => _lineDetail[shown];

        /// <summary>How many entries a shown line stands for (more than one: a group).</summary>
        public int TimesOf(int shown) => _times[shown];

        /// <summary>Whether a shown line has its detail line under it.</summary>
        public bool HasDetail(int shown) => (_filter & UWCombatFilter.Details) != 0 && _lineDetail[shown].Length > 0;

        /// <summary>Every shown line's top for these heights, each line on one row (a line, its detail line); Height their
        /// sum.</summary>
        public void Layout(float mainHeight, float detailHeight)
        {
            Layout(mainHeight, 0f, detailHeight, 0f, 0, null);
        }

        /// <summary>
        /// Every shown line's top with WRAPPED LINES (hand test 351: the text ran out at the right): a line of one row is
        /// mainHeight high, each further row adds mainPitch (the same for the detail line). rowsOf counts a rich
        /// text's rows (true for a detail line) at the width widthKey stands for; a line is counted once for a width and
        /// again only when its words or the width change, so a long log costs nothing while nothing changes.
        /// </summary>
        public void Layout(float mainHeight, float mainPitch, float detailHeight, float detailPitch, int widthKey,
            Func<string, bool, int>? rowsOf)
        {
            if (widthKey != _widthKey)
            {
                _widthKey = widthKey;

                for (int at = 0; at < _mainLines.Count; at++)
                {
                    _mainLines[at] = -1;
                    _detailLines[at] = -1;
                }

                _topsDirty = true;
            }

            bool details = (_filter & UWCombatFilter.Details) != 0;

            for (int shown = 0; shown < _shown.Count; shown++)
            {
                if (_mainLines[shown] < 0)
                {
                    _mainLines[shown] = rowsOf != null ? Math.Max(1, rowsOf(_lineMain[shown], false)) : 1;
                    _topsDirty = true;
                }

                if (details && _detailLines[shown] < 0)
                {
                    _detailLines[shown] = rowsOf != null && _lineDetail[shown].Length > 0
                        ? Math.Max(1, rowsOf(_lineDetail[shown], true)) : 1;
                    _topsDirty = true;
                }
            }

            if (!_topsDirty && mainHeight == _mainHeight && detailHeight == _detailHeight && mainPitch == _mainPitch
                && detailPitch == _detailPitch)
                return;

            _mainHeight = mainHeight;
            _detailHeight = detailHeight;
            _mainPitch = mainPitch;
            _detailPitch = detailPitch;
            _topsDirty = false;
            _tops.Clear();

            float y = 0f;

            for (int shown = 0; shown < _shown.Count; shown++)
            {
                _tops.Add(y);
                y += MainHeightOf(shown) + (HasDetail(shown) ? DetailHeightOf(shown) : 0f);
            }

            Height = y;
        }

        /// <summary>A shown line's height with its rows (after Layout).</summary>
        public float MainHeightOf(int shown) => _mainHeight + (Math.Max(1, _mainLines[shown]) - 1) * _mainPitch;

        /// <summary>A shown line's detail line's height with its rows (after Layout).</summary>
        public float DetailHeightOf(int shown) => _detailHeight + (Math.Max(1, _detailLines[shown]) - 1) * _detailPitch;

        /// <summary>The top of the shown-th shown line (after Layout).</summary>
        public float TopOf(int shown) => _tops[shown];

        /// <summary>The first shown line reaching below y (after Layout): the first one to draw for a view scrolled to y.</summary>
        public int FirstBelow(float y)
        {
            int low = 0;
            int high = _tops.Count - 1;
            int found = _tops.Count;

            while (low <= high)
            {
                int mid = (low + high) / 2;
                float bottom = mid + 1 < _tops.Count ? _tops[mid + 1] : Height;

                if (bottom > y)
                {
                    found = mid;
                    high = mid - 1;
                }
                else
                    low = mid + 1;
            }

            return found;
        }
    }
}
