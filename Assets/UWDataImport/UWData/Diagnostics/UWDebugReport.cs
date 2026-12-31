#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>How a row's value is set off.</summary>
    public enum UWDebugEmphasis
    {
        Normal = 0,

        /// <summary>Secondary: "(no record)", "none set".</summary>
        Dim = 1,

        /// <summary>Something wrong or dangerous: poisoned, a trap that is not built.</summary>
        Warning = 2,

        /// <summary>Worth a look: the creature's last event, an immunity.</summary>
        Accent = 3
    }

    [Flags]
    public enum UWDebugRowFlags
    {
        None = 0,

        /// <summary>Changes all the time (a position, an age): never lights up when it changes.</summary>
        Live = 1,

        /// <summary>One cell of the section's grid: consecutive cells are laid out side by side.</summary>
        Cell = 2,

        /// <summary>A small heading inside the section: its label alone, the rows under it belong to it.</summary>
        Sub = 4,

        /// <summary>A log line keyed by its identity: it lights up when it is new, not when it changes.</summary>
        Log = 8
    }

    /// <summary>One line of a section: a label and its value.</summary>
    public sealed class UWDebugRow
    {
        /// <summary>The row's identity within its section, for the highlight of a changed value (the
        /// label unless given).</summary>
        public string Key = string.Empty;

        public string Label = string.Empty;

        public string Value = string.Empty;

        public UWDebugEmphasis Emphasis;

        public UWDebugRowFlags Flags;

        public bool Is(UWDebugRowFlags flag)
        {
            return (Flags & flag) != 0;
        }
    }

    /// <summary>A foldable group of rows under a heading.</summary>
    public sealed class UWDebugSection
    {
        /// <summary>The section's stable name: the fold state is kept by it (UWDebugFolds), so it never
        /// changes once a section exists.</summary>
        public readonly string Id;

        public readonly string Title;

        public readonly List<UWDebugRow> Rows = new List<UWDebugRow>();

        public UWDebugSection(string id, string title)
        {
            Id = id;
            Title = title;
        }

        public UWDebugSection Add(string label, string? value, UWDebugEmphasis emphasis = UWDebugEmphasis.Normal,
            UWDebugRowFlags flags = UWDebugRowFlags.None, string? key = null)
        {
            Rows.Add(new UWDebugRow
            {
                Key = key ?? label,
                Label = label ?? string.Empty,
                Value = value ?? string.Empty,
                Emphasis = emphasis,
                Flags = flags
            });

            return this;
        }

        public UWDebugSection Live(string label, string value, string? key = null)
        {
            return Add(label, value, UWDebugEmphasis.Normal, UWDebugRowFlags.Live, key);
        }

        public UWDebugSection Cell(string label, string value, string? key = null)
        {
            return Add(label, value, UWDebugEmphasis.Normal, UWDebugRowFlags.Cell, key);
        }

        /// <summary>A grid cell whose value ticks on its own (a frame, a phase): it never lights up.</summary>
        public UWDebugSection LiveCell(string label, string value, string? key = null)
        {
            return Add(label, value, UWDebugEmphasis.Normal, UWDebugRowFlags.Cell | UWDebugRowFlags.Live, key);
        }

        public UWDebugSection Sub(string label)
        {
            return Add(label, string.Empty, UWDebugEmphasis.Dim, UWDebugRowFlags.Sub, "sub:" + label);
        }

        /// <summary>The row of that key, or null.</summary>
        public UWDebugRow? Find(string key)
        {
            foreach (UWDebugRow row in Rows)
            {
                if (row.Key == key)
                    return row;
            }

            return null;
        }
    }

    /// <summary>
    /// THE DEBUG PANEL'S REPORT: what the F1 overlay shows, as sections of label/value rows - Place, Player, Look
    /// target, Creature, Game variables, Trap log - built from a plain snapshot (UWDebugSnapshot) without Unity. The
    /// kit's panel (UWDebugPanel) draws whatever sections and rows come; a second game (UW2) adds a section here, or
    /// rows to one, without touching the drawer, and the self-check (group DebugReport) builds the report from fixture
    /// snapshots, so no line of it is lost.
    ///
    /// THE TEXTS STAY ENGLISH LITERALS (developer tool, not translated), and numbers are written in the invariant
    /// culture.
    /// </summary>
    public sealed class UWDebugReport
    {
        public const string PlaceId = "place";

        public const string PlayerId = "player";

        public const string LookId = "look";

        public const string CreatureId = "creature";

        public const string VariablesId = "variables";

        public const string TrapsId = "traps";

        /// <summary>The CritterTrace mode's one section (its own view).</summary>
        public const string CritterTraceId = "critter";

        public readonly List<UWDebugSection> Sections = new List<UWDebugSection>();

        /// <summary>The CritterTrace mode: one section, the creature alone.</summary>
        public bool IsCritterTrace;

        /// <summary>The line under the sections: the key that hides the panel.</summary>
        public string Footer = string.Empty;

        /// <summary>The section of that id, or null.</summary>
        public UWDebugSection? Find(string id)
        {
            foreach (UWDebugSection section in Sections)
            {
                if (section.Id == id)
                    return section;
            }

            return null;
        }

        /// <summary>The whole report as text, a line per row (the titles, labels and values), for the
        /// log and the self-check.</summary>
        public string ToText()
        {
            StringBuilder text = new StringBuilder();

            foreach (UWDebugSection section in Sections)
            {
                text.Append("[").Append(section.Title).Append("]\n");

                foreach (UWDebugRow row in section.Rows)
                    text.Append(row.Label).Append(": ").Append(row.Value).Append('\n');
            }

            text.Append(Footer).Append('\n');

            return text.ToString();
        }

        // ================================================= Building

        private static string F(string format, params object[] arguments)
        {
            return string.Format(CultureInfo.InvariantCulture, format, arguments);
        }

        private static string Bit(bool value)
        {
            return value ? "1" : "0";
        }

        /// <summary>The report of a snapshot: in the CritterTrace mode the creature alone (its own view),
        /// otherwise the six sections.</summary>
        public static UWDebugReport Build(UWDebugSnapshot snapshot)
        {
            UWDebugReport report = new UWDebugReport();

            report.Footer = F("{0} hides", snapshot.HideKey);

            // CREATURES ONLY: while a creature's behaviour is being hunted down, everything else is in the way - position,
            // backpack, game variables, trap log. The switch sits next to the trace it belongs to, UWSettings.CritterTrace.
            if (snapshot.CritterTrace)
            {
                report.IsCritterTrace = true;

                UWDebugSection section = new UWDebugSection(CritterTraceId, "Creature (trace mode)");

                section.Add("Level", F("{0}", snapshot.Level));
                AddCreature(section, snapshot);
                report.Sections.Add(section);

                return report;
            }

            // The prepared test first, when test-focus.json lies beside the settings (UWTestMarks).
            if (snapshot.Test != null)
                report.Sections.Add(Test(snapshot));

            report.Sections.Add(Place(snapshot));
            report.Sections.Add(Player(snapshot));
            report.Sections.Add(LookTarget(snapshot.Look));

            UWDebugSection creature = new UWDebugSection(CreatureId, "Creature");

            AddCreature(creature, snapshot);
            report.Sections.Add(creature);
            report.Sections.Add(Variables(snapshot));
            report.Sections.Add(Traps(snapshot));

            return report;
        }

        // ------------------------------------------------- Place

        /// <summary>The compass names in UWHeadings' eighths: north is +Z.</summary>
        private static readonly string[] s_compass = { "North", "Northeast", "East", "Southeast", "South", "Southwest", "West", "Northwest" };

        /// <summary>Compass direction in the level's coordinate system: north is +Z.</summary>
        public static string Compass(float yaw)
        {
            return s_compass[UWHeadings.DegreesToEighth(yaw)];
        }

        private static UWDebugSection Place(UWDebugSnapshot snapshot)
        {
            UWDebugSection section = new UWDebugSection(PlaceId, "Place");

            section.Add("Level", F("{0}", snapshot.Level));

            // The player's rules.json, only when there is one.
            if (!string.IsNullOrEmpty(snapshot.Rules))
                section.Add("Rules", snapshot.Rules, snapshot.RulesProblem ? UWDebugEmphasis.Warning : UWDebugEmphasis.Accent);

            if (!string.IsNullOrEmpty(snapshot.Mods))
                section.Add("Mods", snapshot.Mods, snapshot.ModsProblem ? UWDebugEmphasis.Warning : UWDebugEmphasis.Accent);

            if (!snapshot.HasPlace)
                return section;

            section.Add("Tile", F("{0}, {1}", snapshot.TileX, snapshot.TileZ));
            section.Live("Position", F("{0:F0} / {1:F0} / {2:F0}", snapshot.X, snapshot.Y, snapshot.Z));

            if (snapshot.HasTile)
            {
                section.Add("Tile type", snapshot.TileType);
                section.Add("Floor", F("{0}", snapshot.FloorHeight));
            }

            section.Live("Heading", F("{0:F0} degrees", snapshot.Yaw));
            section.Add("Compass", Compass(snapshot.Yaw));

            // Which traps and triggers lie on the player's own tile: major class 6 has no
            // representation in the world, so you cannot tell that you are standing on them.
            for (int at = 0; at < snapshot.TileTraps.Count; at++)
            {
                UWDebugTileTrap trap = snapshot.TileTraps[at];
                string value = F("{0} (q {1}, own {2})", trap.Name, trap.Quality, trap.Owner);

                if (trap.LinkedName != null)
                    value += " -> " + trap.LinkedName;

                section.Add("On this tile", value, UWDebugEmphasis.Accent, UWDebugRowFlags.None, "tiletrap" + at);
            }

            // The same spot once more in the ORIGINAL'S UNITS, exactly as the save game stores it: the
            // fields at 0x54 and 0x56 hold the fine position X and Y, whose upper byte is the tile, the
            // one at 0x58 zpos times eight, the one at 0x5A the heading as a full circle in 16 bits.
            // That is why the field number is shown right next to it.
            section.Sub("Original (save game fields)");
            section.Live("x", F("{0} (0x54={0:X4})", snapshot.OriginalX), "orig-x");
            section.Live("y", F("{0} (0x56={0:X4})", snapshot.OriginalY), "orig-y");
            section.Live("zpos", F("{0} (0x58={1:X4})", snapshot.OriginalZ >> 3, snapshot.OriginalZ), "orig-z");
            section.Live("heading", F("{0} (0x5A={0:X4})", snapshot.OriginalHeading), "orig-heading");

            // THE MOTION CORE'S OWN VIEW: the params block, the contact state and what the last step found under and around
            // the player - the floor samples and the collision records (item ids with bottom and top). For a player standing
            // where he should not, such as on the edge of a water slope a level too high.
            UWDebugMotion? motion = snapshot.Motion;

            if (motion == null)
                return section;

            section.Sub("Core");
            section.Live("Position", F("x {0} y {1} z {2} (fine)", motion.X, motion.Y, motion.Z), "core-pos");
            section.Add("Speed", F("{0}  vz {1}  gravity {2}", motion.Speed, motion.Vz, motion.Gravity), UWDebugEmphasis.Normal,
                UWDebugRowFlags.Live, "core-speed");
            section.Add("Contact", F("0x{0:X}", motion.Contact), UWDebugEmphasis.Normal, UWDebugRowFlags.None, "core-contact");
            section.Add("State", motion.State + (motion.Precise ? (motion.FineTicks ? ", precise, fine ticks" : ", precise") : string.Empty),
                UWDebugEmphasis.Normal, UWDebugRowFlags.None, "core-state");
            section.Add("Flags", F("0x{0:X}  all 0x{1:X}", motion.Flags, motion.AllFlags), UWDebugEmphasis.Normal,
                UWDebugRowFlags.Live, "core-flags");
            section.Add("Floors", F("centre floor {0}  max floor {1}", motion.CentreFloor, motion.MaxFloor), UWDebugEmphasis.Normal,
                UWDebugRowFlags.Live, "core-floors");
            section.Add("Records", F("{0} (overlap {1} from {2})", motion.Count, motion.Overlap, motion.First), UWDebugEmphasis.Normal,
                UWDebugRowFlags.Live, "core-records");

            for (int at = 0; at < motion.Records.Count; at++)
            {
                UWDebugMotion.Record record = motion.Records[at];

                section.Live(F("record {0}", at), F("item 0x{0:X3} index {1} at {2}/{3} z {4}..{5} flags 0x{6:X}",
                    record.ItemId, record.Index, record.Dx, record.Dy, record.Bottom, record.Top, record.Flags));
            }

            return section;
        }

        // ------------------------------------------------- Player

        /// <summary>The parts of UWArmourProtection in the order the snapshot keeps them.</summary>
        private static readonly string[] s_armourParts = { "Body", "Hands", "Legs", "Head" };

        private static UWDebugSection Player(UWDebugSnapshot snapshot)
        {
            UWDebugSection section = new UWDebugSection(PlayerId, "Player");

            // Backpack fill level, originally added for testing the inventory setup.
            if (snapshot.HasBackpack)
                section.Add("Backpack", F("{0}/{1}", snapshot.BackpackCount, snapshot.BackpackSize));

            UWDebugPlayer? player = snapshot.Player;

            if (player == null)
                return section;

            // Hit points, mana and poison - so a hit can be attributed. Without this you see the
            // flask twitch while testing, but no number.
            section.Add("Health", F("{0}/{1}", player.HitPoints, player.MaxHitPoints));
            section.Add("Mana", F("{0}/{1}", player.Mana, player.MaxMana));

            if (player.Poison > 0)
                section.Add("Poisoned", F("{0}", player.Poison), UWDebugEmphasis.Warning);

            // WHERE THE LAST HIT CAME FROM. The damage type reveals the source: physical is melee, fire a fireball or lava,
            // missile an arrow, untyped something like starvation or a trap. The combat shake of that hit, if it shook at all
            // (level 0 sets a zero duration and shows nothing, as set_effect(0x20, 0) in the original).
            if (player.HasLastHit)
            {
                string type = player.LastDamageType == UWDamageTypes.None ? "untyped" : DescribeDamageTypes(player.LastDamageType);

                section.Add("Last hit", F("{0} ({1}), {2}", player.LastDamage, type,
                    player.Shook ? F("shake level {0}", player.ShakeLevel) : "no shake"));
                section.Live("Last hit age", F("{0:F1}s ago", player.LastHitAge));
            }

            // Armour and enchantments of the equipment worn - the original shows NO NUMBER for any of this. THE TWO COLUMNS
            // ARE DIFFERENT THINGS (see UWArmourProtection): armour subtracts DAMAGE, protection lowers the CHANCE TO HIT - and
            // it only counts on head and body.
            section.Sub("Armour / protection");

            for (int part = 0; part < s_armourParts.Length; part++)
                section.Add(s_armourParts[part], F("{0} / {1}", player.Armour[part], player.Protection[part]));

            // Both values, because they differ: the skill is what the status page shows, the check
            // value is what a creature rolls against (skill + half the weapon skill, see
            // UWPlayerCritterRow).
            section.Add("Defence", F("{0} (skill {1} + half of {2})", player.DefenceCheck, player.Defence, player.DefenceSkill));

            // The resistance of spell class 2 is already included in the armour values above. It is
            // still shown separately, because otherwise you cannot see whether a high number comes
            // from the armour or from the spell.
            if (player.Resistance > 0)
                section.Add("Resistance", F("+{0}", player.Resistance));

            // What the character is currently immune to (the damage is deflected entirely, see
            // UWDamagePipeline).
            if (player.Proof != 0)
                section.Add("Immune to", DescribeDamageTypes(player.Proof), UWDebugEmphasis.Accent);

            if (player.Stealth != 0)
                section.Add("Stealth", F("0x{0:X}", player.Stealth));

            if (player.DragonSkinBoots)
                section.Add("Dragon skin boots", "lava-proof", UWDebugEmphasis.Accent);

            foreach (UWDebugEnchantment enchantment in player.Enchantments)
            {
                string value = F("object {0}, spell {1}-{2:X}", enchantment.ObjectId, enchantment.Major, enchantment.Minor);

                if (enchantment.Protection > 0)
                    value += F(", Protection +{0}", enchantment.Protection);

                section.Add(enchantment.Slot, value, UWDebugEmphasis.Normal, UWDebugRowFlags.None, "enchant:" + enchantment.Slot);
            }

            return section;
        }

        /// <summary>
        /// A resistance byte in words - the magic level as a number, the rest as names. The bit layout
        /// is in UWDamageTypes; the names are those of the spells that set them (Flameproof, Poison
        /// Resistance, Missile Protection).
        /// </summary>
        public static string DescribeDamageTypes(int bits)
        {
            StringBuilder text = new StringBuilder();

            int magicLevel = bits & 0x3;

            if (magicLevel > 0)
                text.AppendFormat(CultureInfo.InvariantCulture, "Magic {0}/3", magicLevel);

            AppendDamageTypeName(text, bits, UWDamageTypes.Physical, "Physical");
            AppendDamageTypeName(text, bits, UWDamageTypes.PlainFire, "Fire");
            AppendDamageTypeName(text, bits, UWDamageTypes.Poison, "Poison");
            AppendDamageTypeName(text, bits, 0x20, "Cold");
            AppendDamageTypeName(text, bits, UWDamageTypes.Missile, "Missile");

            return text.ToString();
        }

        private static void AppendDamageTypeName(StringBuilder text, int bits, int mask, string name)
        {
            if ((bits & mask) == 0)
                return;

            if (text.Length > 0)
                text.Append(", ");

            text.Append(name);
        }

        // ------------------------------------------------- Look target

        /// <summary>What lies under the crosshair: for geometry the tile with its texture number, for
        /// objects the id and texture source - exactly the details needed to find a spot again.</summary>
        private static UWDebugSection LookTarget(UWDebugLook look)
        {
            UWDebugSection section = new UWDebugSection(LookId, "Look target");

            switch (look.Kind)
            {
                case UWDebugLookKind.NoCamera:
                    section.Add("Target", "no camera", UWDebugEmphasis.Dim);
                    break;

                case UWDebugLookKind.Nothing:
                    section.Add("Target", "nothing", UWDebugEmphasis.Dim);
                    break;

                case UWDebugLookKind.Object:
                    section.Add("Object", F("0x{0:X4} ({1})", look.ObjectId, look.Category));
                    section.Add("Texture", look.Texture);
                    section.Add("Tile", F("{0}, {1}", look.TileX, look.TileY));
                    section.Add("Height", F("{0}", look.Height));
                    section.Add("Heading", F("{0}", look.Heading));
                    section.Add("Flags", F("{0}", look.Flags));
                    section.Add("Description", look.Description);
                    break;

                case UWDebugLookKind.Surface:
                    section.Add("Surface", look.Surface);
                    section.Add("Tile", F("{0}, {1}", look.TileX, look.TileY));
                    section.Add("Texture", F("{0}", look.TextureIndex));
                    section.Add("Tile type", look.TileType);
                    break;

                default:
                    section.Add("Collider", look.ColliderName);

                    if (look.HasEntity)
                        section.Add("Description", look.Description);

                    break;
            }

            return section;
        }

        // ------------------------------------------------- Creature

        /// <summary>
        /// What the creature shown is currently up to. WHY IT IS HERE: from the outside you can read almost nothing off a
        /// creature - whether a fire elemental throws no fireball because it never enters the spell branch, because its roll
        /// fails, or because the projectile does not appear. Shown are the numbers from the creature table and the record
        /// that determine its behaviour, and what it is doing with them; the looked-at creature first.
        /// </summary>
        private static void AddCreature(UWDebugSection section, UWDebugSnapshot snapshot)
        {
            if (snapshot.CreatureCount == 0)
            {
                section.Add("Creature", "none on this level", UWDebugEmphasis.Dim);

                return;
            }

            UWDebugCreature? creature = snapshot.Creature;

            if (creature == null)
                return;

            section.Add("Name", creature.Name);
            section.Add("Chosen", F("{0} of {1} on the level", creature.LookedAt ? "looked at" : "nearest", snapshot.CreatureCount));
            section.Live("Distance", F("{0:F0} away ({1:F1} tiles)", creature.Distance, creature.Distance / UWWorldScale.TileSize));
            section.Add("State", creature.State);
            section.Add("Attack", creature.AttackKind);

            if (creature.HasRecord)
                AddCreatureRecord(section, creature);
            else
                section.Add("Record", "(no record)", UWDebugEmphasis.Dim);

            if (creature.Trace.Count == 0)
                return;

            // The trace, oldest line first, keyed by its text: a new line lights up.
            section.Sub("Trace");

            for (int at = 0; at < creature.Trace.Count; at++)
            {
                string line = creature.Trace[at];

                section.Add(string.Empty, line, UWDebugEmphasis.Normal, UWDebugRowFlags.Log, UniqueKey(section, "trace:" + line));
            }
        }

        /// <summary>The record's numbers that decide the creature's behaviour, as a grid, then its alarm
        /// and its last step.</summary>
        private static void AddCreatureRecord(UWDebugSection section, UWDebugCreature creature)
        {
            section.Add("Last event", creature.LastEvent, UWDebugEmphasis.Accent);

            // The record: goal, target, slot and interval, animation and frame, the temper bits. What
            // ticks by itself while the creature only walks (the slot, the phase, the frames, the fine
            // position and heading, the body's height) is live and does not light up, so a change of
            // goal, target, animation or the temper bits stands out.
            section.Cell("Goal", F("{0}", creature.Goal));
            section.Cell("Gtarg", F("{0}", creature.GTarg));
            section.Cell("Backup", F("{0}", creature.BackupGoal));
            section.Cell("Attitude", F("{0}", creature.Attitude));
            section.Cell("Hp", F("{0}", creature.HitPoints));
            section.Cell("Index", F("{0}", creature.Index));

            // The kin alarm as this creature sees it, for a summoned ally that stays mellow next to a creature the player hit.
            section.Cell("Ally", Bit(creature.IsAlly));
            section.Cell("Passive", Bit(creature.IsPassive));
            section.Cell("Hearing", F("{0}", creature.NoiseRange));
            section.Cell("Kind", F("{0}", creature.Kind));

            section.LiveCell("Slot", F("{0}", creature.DueSlot));
            section.LiveCell("Phase", F("{0}", creature.Phase));
            section.Cell("Interval", F("{0}", creature.Interval));
            section.Cell("Anim", F("0x{0:X2}", creature.Animation));
            section.LiveCell("Frame", F("{0}", creature.Frame));
            section.Cell("Speed", F("{0}", creature.Speed));
            section.LiveCell("Heading", F("{0}", creature.FineHeading));
            section.Cell("Facing", F("{0}+{1}", creature.FacingEighth, creature.FacingResidual));

            section.Cell("Confirmed", Bit(creature.Confirmed));
            section.Cell("Heard", Bit(creature.Heard));
            section.Cell("Blocked", Bit(creature.Blocked));
            section.Cell("Path", Bit(creature.HasPath));
            section.Cell("Straight", Bit(creature.Straight));
            section.Cell("Stand", Bit(creature.Stand));
            section.Cell("Relentless", Bit(creature.Relentless));
            section.Cell("Charge", F("{0}", creature.Charge));
            section.Cell("Pitch", F("{0}", creature.Pitch));

            section.Cell("Destination", F("{0}/{1} h{2}", creature.DestinationX, creature.DestinationY, creature.DestinationHeight));
            section.Cell("Tile", F("{0}/{1}", creature.TileX, creature.TileY));
            section.LiveCell("Fine", F("{0}/{1}", creature.FineX, creature.FineY));
            section.Cell("Z", F("{0}", creature.ZPos));
            section.Cell("Shots", F("{0}", creature.Shots));

            if (creature.HasStats)
            {
                section.Cell("Vitality", F("{0}", creature.Vitality));
                section.Cell("Morale", F("{0}", creature.Morale));
                section.Cell("Initiative", F("{0}", creature.Initiative));
                section.Cell("Hear", F("{0}", creature.NoiseRange));
                section.Cell("See", F("{0}", creature.SightRange));
                section.Cell("Door skill", F("{0}", creature.DoorSkill));
                section.Cell("Mover", creature.Mover + (creature.IsCaster ? " caster" : string.Empty));
            }

            section.LiveCell("y", F("{0:F0}", creature.BodyY), "body-y");
            section.Cell("Tile floor", F("{0}", creature.TileFloor));
            section.Cell("Picture slot", F("0x{0:X2}", creature.PictureSlot));
            section.LiveCell("Picture frame", F("{0}", creature.PictureFrame));

            section.Add("Alarm", creature.HasAlarm
                ? F("victim {0} kind {1} at {2}/{3}, age {4} of {5}, fresh {6}, manhattan {7}", creature.AlarmVictim, creature.AlarmKind,
                    creature.AlarmTileX, creature.AlarmTileY, creature.AlarmAge, UWCritterRules.KinAlarmPitTicks, Bit(creature.AlarmFresh),
                    creature.AlarmManhattan)
                : "none");

            if (creature.Collided)
                section.Add("Last step", F("collided: object {0} item 0x{1:X3}{2}", creature.HitObjectIndex, creature.HitObjectItemId,
                    creature.HitClosedDoor ? " (closed door)" : string.Empty));
        }

        /// <summary>A key not yet taken in the section (two equal trace lines get two).</summary>
        private static string UniqueKey(UWDebugSection section, string key)
        {
            string uniqueKey = key;

            for (int at = 2; section.Find(uniqueKey) != null; at++)
                uniqueKey = key + "#" + at.ToString(CultureInfo.InvariantCulture);

            return uniqueKey;
        }

        // ------------------------------------------------- Game variables, trap log

        /// <summary>
        /// The game variables that are not zero - the state of the puzzles, as a grid. Without them the
        /// variable traps reveal nothing: they have no representation in the world, and yet whether a
        /// counter is already at seven decides whether the next check passes.
        /// </summary>
        private static UWDebugSection Variables(UWDebugSnapshot snapshot)
        {
            UWDebugSection section = new UWDebugSection(VariablesId, "Game variables");

            foreach (KeyValuePair<int, int> pair in snapshot.Variables)
            {
                if (pair.Value == 0)
                    continue;

                section.Cell(F("{0}", pair.Key), F("{0}", pair.Value));
            }

            if (section.Rows.Count == 0)
                section.Add("Variables", "none set", UWDebugEmphasis.Dim);

            return section;
        }

        /// <summary>The most recently triggered traps, latest first, with their age in seconds; a line
        /// is keyed by its time stamp, so a trap that fires lights up.</summary>
        private static UWDebugSection Traps(UWDebugSnapshot snapshot)
        {
            UWDebugSection section = new UWDebugSection(TrapsId, "Trap log");

            AddTrapLines(section, snapshot.Traps, snapshot.Now);

            if (section.Rows.Count == 0)
                section.Add("Traps", "none fired yet", UWDebugEmphasis.Dim);

            return section;
        }

        /// <summary>Log lines latest first, with their age; a line of a marked chain carries its marks' numbers in front
        /// ("[1] ") and the accent, one of a trap kind not built the warning.</summary>
        private static void AddTrapLines(UWDebugSection section, List<UWTrapLog.Entry> entries, float now)
        {
            for (int at = entries.Count - 1; at >= 0; at--)
            {
                UWTrapLog.Entry entry = entries[at];
                bool notBuilt = entry.NotBuilt || (entry.Text != null && entry.Text.EndsWith("NOT BUILT", StringComparison.Ordinal));
                string? text = entry.Marks != null ? MarkTag(entry.Marks) + " " + entry.Text : entry.Text;

                section.Add(F("{0:F0}s ago", now - entry.Time), text,
                    notBuilt ? UWDebugEmphasis.Warning : entry.Marks != null ? UWDebugEmphasis.Accent : UWDebugEmphasis.Normal,
                    UWDebugRowFlags.Log, UniqueKey(section, "trap:" + entry.Time.ToString("R", CultureInfo.InvariantCulture)));
            }
        }

        /// <summary>The marks' numbers as the log and the world show them: "[1]", "[1,2]".</summary>
        public static string MarkTag(int[] numbers)
        {
            return "[" + string.Join(",", Array.ConvertAll(numbers, n => n.ToString(CultureInfo.InvariantCulture))) + "]";
        }

        // ------------------------------------------------- Test marks

        public const string TestId = "test";

        /// <summary>
        /// THE PREPARED TEST (UWTestMarks): its number and title, every mark with where it lies from the player in words
        /// and what should happen there, then the lines of the marked chains alone - kept apart from the trap log, which
        /// the busy chains fill.
        /// </summary>
        private static UWDebugSection Test(UWDebugSnapshot snapshot)
        {
            UWDebugSection section = new UWDebugSection(TestId, "Test " + snapshot.Test);

            if (snapshot.TestProblem != null)
                section.Add("test-focus.json", snapshot.TestProblem, UWDebugEmphasis.Warning);

            foreach (UWDebugTestMark mark in snapshot.TestMarks)
            {
                string key = "mark:" + mark.Number.ToString(CultureInfo.InvariantCulture);

                section.Add(MarkTag(new[] { mark.Number }), mark.Label + " - " + mark.Where,
                    mark.IsHere ? UWDebugEmphasis.Accent : UWDebugEmphasis.Dim, UWDebugRowFlags.Live, key);

                if (!string.IsNullOrEmpty(mark.Expect))
                    section.Add(string.Empty, "expect: " + mark.Expect, UWDebugEmphasis.Normal, UWDebugRowFlags.None, key + ":expect");
            }

            section.Sub("Marked chains");
            AddTrapLines(section, snapshot.MarkedTraps, snapshot.Now);

            if (snapshot.MarkedTraps.Count == 0)
                section.Add("Traps", "none fired on a mark yet", UWDebugEmphasis.Dim, UWDebugRowFlags.None, "marked:none");

            return section;
        }
    }
}
