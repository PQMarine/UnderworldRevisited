using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE SMOKE RUN'S PLAN: its steps in their order, each with the part of the game it belongs to. Many steps leave the world
    /// changed, so the order is part of what is tested. With -smoke-only only the steps of the named parts run, in the same order.
    /// </summary>
    internal sealed class UWSmokePlan : UWSmokeStep
    {
        /// <summary>One step of the plan.</summary>
        internal sealed class Entry
        {
            public Entry(string parts, string name, Func<IEnumerator> step)
            {
                Parts = parts.Split(' ');
                Name = name;
                Step = step;
            }

            /// <summary>The parts it belongs to: it runs when one of them is asked for.</summary>
            public string[] Parts { get; }

            public string Name { get; }

            public Func<IEnumerator> Step { get; }

            /// <summary>Asked right before it: without it the step is left out. Null for a step that needs nothing.</summary>
            public Func<bool> Needs { get; set; }

            public string NeedsText { get; set; }

            /// <summary>No step of the whole run: it runs when its part is asked for.</summary>
            public bool OnlyAsked { get; set; }
        }

        private readonly List<Entry> _entries = new List<Entry>();

        private readonly UWSmokeSpells _spells;
        private readonly UWSmokeFight _fight;
        private readonly UWSmokeWeapon _weapon;
        private readonly UWSmokePick _pick;
        private readonly UWSmokeTheft _theft;
        private readonly UWSmokeTalk _talk;
        private readonly UWSmokeSchemes _schemes;
        private readonly UWSmokeClassicScreen _classicScreen;
        private readonly UWSmokeClassicClicks _classicClicks;
        private readonly UWSmokeTyping _typing;
        private readonly UWSmokeKeySites _keys;
        private readonly UWSmokeModernWindows _modernWindows;
        private readonly UWSmokeDoors _doors;
        private readonly UWSmokeLevels _levels;
        private readonly UWSmokeSleep _sleep;
        private readonly UWSmokeSaves _saves;
        private readonly UWSmokeTraps _traps;
        private readonly UWSmokeDeath _death;
        private readonly UWSmokeFrames _frames;
        private readonly UWSmokeFrameOrder _frameOrder;
        private readonly UWSmokeDebugTools _debugTools;
        private readonly UWSmokeWater _water;
        private readonly UWSmokeEnding _ending;
        private readonly UWSmokeTour _tour;

        /// <summary>Where the walk ended, for the teleport's way back; the start without a walk.</summary>
        private UWTilePos? _walked;

        public UWSmokePlan(UWSmokeRun run) : base(run)
        {
            Menus = new UWSmokeMenus(run);
            Walk = new UWSmokeWalk(run);
            Things = new UWSmokeThings(run);
            Paging = new UWSmokePaging(run);
            ModernScreen = new UWSmokeModernScreen(run);
            _spells = new UWSmokeSpells(run);
            _fight = new UWSmokeFight(run);
            _weapon = new UWSmokeWeapon(run);
            _pick = new UWSmokePick(run);
            _theft = new UWSmokeTheft(run);
            _talk = new UWSmokeTalk(run);
            _schemes = new UWSmokeSchemes(run, _fight);
            _classicScreen = new UWSmokeClassicScreen(run);
            _classicClicks = new UWSmokeClassicClicks(run);
            _typing = new UWSmokeTyping(run);
            _keys = new UWSmokeKeySites(run);
            _modernWindows = new UWSmokeModernWindows(run);
            _doors = new UWSmokeDoors(run);
            _levels = new UWSmokeLevels(run);
            _sleep = new UWSmokeSleep(run);
            _saves = new UWSmokeSaves(run);
            _traps = new UWSmokeTraps(run);
            _death = new UWSmokeDeath(run);
            _frames = new UWSmokeFrames(run);
            _frameOrder = new UWSmokeFrameOrder(run);
            _debugTools = new UWSmokeDebugTools(run);
            _water = new UWSmokeWater(run);
            _ending = new UWSmokeEnding(run);
            _tour = new UWSmokeTour(run);

            List();
            Chosen = _entries.Where(entry => !entry.OnlyAsked).ToList();
            IsWhole = true;
        }

        /// <summary>The parts other parts use too.</summary>
        internal UWSmokeMenus Menus { get; }

        internal UWSmokeWalk Walk { get; }

        internal UWSmokeThings Things { get; }

        internal UWSmokePaging Paging { get; }

        internal UWSmokeModernScreen ModernScreen { get; }

        /// <summary>The steps this run goes through.</summary>
        internal IReadOnlyList<Entry> Chosen { get; private set; }

        /// <summary>Every step runs, not single parts (-smoke-only).</summary>
        internal bool IsWhole { get; private set; }

        internal string PartNames => string.Join(", ", _entries.SelectMany(entry => entry.Parts).Distinct());

        /// <summary>The tile the player stands on.</summary>
        internal UWTilePos Tile => PlayerTile();

        /// <summary>Only the steps of these parts (names with commas between them, null for all); the first name that is no part, else null.</summary>
        internal string Choose(string only)
        {
            if (string.IsNullOrEmpty(only))
                return null;

            string[] parts = only.Split(',').Select(part => part.Trim().ToLowerInvariant()).ToArray();
            string unknown = parts.FirstOrDefault(part => !_entries.Any(entry => entry.Parts.Contains(part)));

            Chosen = _entries.Where(entry => entry.Parts.Any(parts.Contains)).ToList();
            IsWhole = false;

            return unknown;
        }

        // ------------------------------------------------- The order

        private void List()
        {
            Look("saves", "refused saves", _saves.RefusedSaves);
            Look("walk", "heading after the load", () => Walk.HeadingAfterLoad("heading after the load", -1));
            Look("things", "actors after the load", () => Things.Actors("actors after the load"));
            Look("frames", "frames, the beginning", BeginFrames);

            Add("walk frames", "walk", Walk.Walk);
            Add("walk frames", "hop", Walk.Hop);
            Add("walk frames", "turn", Walk.Turn);
            Look("walk", "walked", () => _walked = PlayerTile());

            Add("spells", "cast", _spells.Cast);
            Add("spells", "spell aim", _spells.SpellAim);
            Add("spells", "cast ways", _spells.CastWays);
            Add("spells", "roaming sight", _spells.RoamingSight);

            Look("pick", "pick", _pick.Pick);
            Look("fight", "throw aim", _weapon.ThrowAim);
            Look("fight", "defender", _fight.Defender);
            Add("fight", "eyes", _fight.Eyes);
            Add("fight", "fight", _fight.Fight);
            Add("spells", "flasks and shake", _spells.FlasksAndShake);
            Look("fight", "actors after the fight", () => Things.Actors("actors after the fight"));

            Add("things", "wear", Things.Wear);
            Add("fight", "flight", _weapon.Flight);
            Add("fight", "create", _fight.Create);
            Add("things", "invisible things", Things.Invisible);
            Add("things", "take and put down", Things.TakeAndPutDown);
            Add("things", "theft", _theft.Theft);
            Add("things", "use", Things.Use);

            Add("talk", "talk", _talk.Talk);

            ListInterface();

            Add("doors", "door", _doors.Door);

            Add("levels", "level change", () => _levels.LevelChange(Run.StartLevel, Run.StartTile));
            Look("levels", "actors after the level change", () => Things.Actors("actors after the level change"));
            Add("levels", "teleport", () => _levels.Teleport(Run.StartLevel, _walked ?? Run.StartTile));

            if (!IsUw2)
                Add("levels", "stairs", () => _levels.Stairs(Run.StartLevel, PlayerTile()));

            Add("sleep", "sleep", _sleep.Sleep);

            if (IsUw2)
            {
                Add("sleep", "dream", _sleep.Dream);
                Add("levels", "door arrival", () => _levels.DoorArrival(Run.StartLevel, PlayerTile()));
            }

            Add("sleep", "pass out", _sleep.PassOut);

            Look("saves", "partway", _saves.Partway);
            Add("saves", "quick slot", _saves.QuickSlot);
            Add("saves", "save and load", _saves.SaveAndLoad);
            Look("saves", "actors after save and load", () => Things.Actors("actors after save and load"));

            Add("fight", "weapon draw", _weapon.WeaponDraw);
            Add("fight", "swing", _weapon.Swing);
            Add("traps", "traps", () => _traps.Traps(Run.StartLevel, PlayerTile()));
            Add("death", "death", _death.Death);

            Look("frames", "frames, the end", EndFrames);

            // After the per-frame reports: noclip turns the body's object off and on, and Unity then runs its components'
            // updates in another order ('frame order' pins the one order), and the
            // first game's character is off for those frames ('session player').
            Add("tools", "noclip", _debugTools.Noclip);
            Add("tools", "debug jump", _debugTools.DebugJump);
            Add("tools", "flash through noclip", _debugTools.FlashThroughNoclip);

            if (!IsUw2)
                Add("water", "rock gather", _water.RockGather);

            Add("water", "water", _water.Water);

            if (IsUw2)
                Add("death", "beyond Britannia", _death.BeyondBritannia);

            // The game's end last: it leaves for the main menu, which the leave step then finds open. From that menu the
            // introduction and a new character to the entry.
            Add("ending", "ending", _ending.Ending);
            Add("ending", "leave", _ending.Leave);
            Add("ending", "switch both ways", _ending.SwitchBothWays);
            Add("ending", "introduction", Menus.Introduction);
            Add("ending", "new character", Menus.NewCharacter);

            // Through every level, minutes long: a run of its own (Tools/Smoke/RunTour.ps1).
            Add(UWSmokeTour.Part, "tour", _tour.Tour).OnlyAsked = true;
        }

        /// <summary>The interface's pieces in the classic scheme, then the modern one, then the scheme as it was.</summary>
        private void ListInterface()
        {
            Add("classic modern", "scheme, the beginning", _schemes.ToClassic);

            Add("classic", "panel", _classicScreen.Panel);
            Add("classic", "compass", _classicScreen.Compass);
            Add("classic", "track", _classicScreen.Track);
            Add("classic", "yes/no hold", _classicScreen.YesNoHold);
            Add("classic", "look", _classicScreen.Look);
            Add("classic", "classic clicks", _classicClicks.ClassicClicks);
            Add("classic", "panel clicks", _classicClicks.PanelClicks);
            Add("classic", "paging", () => Paging.Paging("paging"));
            Add("classic", "count", () => _classicScreen.BackToTileAfter(_typing.Count()));
            Add("classic", "map", _classicScreen.Map);
            Add("classic", "options", _classicScreen.Options);
            Add("classic", "classic keys", _keys.ClassicKeys);
            Add("classic", "save name", _typing.SaveName);

            if (IsUw2)
                Add("classic", "save typed", _typing.SaveTypedUw2);

            Add("classic", "help", _classicScreen.Help);
            Add("classic", "quest log", _classicScreen.QuestLog);

            Add("modern", "modern", _schemes.ToModern);

            AddModern("eyes in the strip", _fight.EyesInStrip);
            AddModern("keys while a spell waits", ModernScreen.KeysWhileSpellWaits);
            AddModern("one press, one window", _modernWindows.OnePressOneWindow);
            AddModern("one click, one window", _modernWindows.OneClickOneWindow);
            AddModern("modern keys", _keys.ModernKeys);
            AddModern("paging modern", () => Paging.Paging("paging modern"));
            AddModern("save page", ModernScreen.SavePage);
            AddModern("game window", ModernScreen.GameWindow);
            AddModern("combat log window", ModernScreen.CombatLogWindow);
            AddModern("world menu", ModernScreen.WorldMenu);
            AddModern("classic wide", _schemes.ClassicWide);

            if (!IsUw2)
                AddModern("ward rune", _spells.WardRune);

            Add("classic modern", "scheme", _schemes.Back);
        }

        private Entry Add(string parts, string name, Func<IEnumerator> step)
        {
            Entry entry = new Entry(parts, name, step);

            _entries.Add(entry);

            return entry;
        }

        private void AddModern(string name, Func<IEnumerator> step)
        {
            Entry entry = Add("modern", name, step);

            entry.Needs = () => Scene.IsModernScheme;
            entry.NeedsText = "the modern scheme";
        }

        /// <summary>A step that takes no time: it looks and tells.</summary>
        private void Look(string parts, string name, Action look)
        {
            Add(parts, name, () => Once(look));
        }

        private static IEnumerator Once(Action look)
        {
            look();

            yield break;
        }

        // ------------------------------------------------- What runs beside the steps

        /// <summary>From here to the frames' end the rule loops' order is recorded, and what the rules see of the player is measured
        /// against the motion core's own state in every frame.</summary>
        private void BeginFrames()
        {
            _frameOrder.Begin();
            Run.StartCoroutine(_frames.EyeMeasure());
        }

        private void EndFrames()
        {
            _frames.EyeReport();
            _frames.PitchReport();
            _frames.SessionPlayerReport();
            _frames.AvatarReport();
            _frames.FirstGameCharacterReport();
            _frameOrder.FrameOrder();
        }
    }
}
