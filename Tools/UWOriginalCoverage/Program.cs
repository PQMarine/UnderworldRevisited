using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Writes Docs/ORIGINAL-COVERAGE.md: what of UW.EXE we have never looked at.
    ///
    /// THE COUNTER-PIECE TO THE RULES INDEX. That one says where a place of the original lives
    /// in our code; this one comes from the other end - it walks EVERY routine of the
    /// disassembly and asks which of them our sources have never named. It goes by SEGMENT,
    /// so the 372 routines the disassembler never named are covered too.
    ///
    /// HOW A ROUTINE IS JUDGED without reading it: by the company it keeps. For every routine
    /// the tool collects which NAMED routines it calls - loading a file, drawing a cursor,
    /// damaging an object, firing a trap. That fingerprint, plus the segment it sits in, says
    /// whether something is engine, presentation, the conversation machine or game logic.
    ///
    /// THE DISASSEMBLY IS NOT PART OF THE REPOSITORY and must never be published. The tool
    /// takes its path as an argument, reads it, and writes nothing out of it but ROUTINE NAMES
    /// and counts - the same thing our comments already carry. If the file is updated (it is
    /// hankmorgan's ongoing work), run this again: the report notes size and hash of the input,
    /// so one can see what it was built from, and s_judged keeps the decisions already taken.
    ///
    ///   dotnet run --project Tools/UWOriginalCoverage -- &lt;UW1_asm.asm&gt; [project root]
    /// </summary>
    internal static class Program
    {
        /// <summary>A routine's head line: "Name proc far".</summary>
        private static readonly Regex s_routineHead = new Regex(
            @"^(?<name>[A-Za-z_][A-Za-z0-9_]*)\s+proc\s+far", RegexOptions.Compiled);

        /// <summary>The place part of a name, the same key the rules index uses.</summary>
        private static readonly Regex s_core = new Regex(
            @"(?:seg|ovr|stub)[0-9]{3}(?:_[0-9A-Fa-f]{1,6})+", RegexOptions.Compiled);

        /// <summary>A call to a routine that carries a readable name.</summary>
        private static readonly Regex s_namedCall = new Regex(
            @"call\s+(?:near ptr\s+|far ptr\s+)?(?<target>[A-Za-z_][A-Za-z0-9_]*_(?:seg|ovr|stub)[0-9]{3}(?:_[0-9A-Fa-f]{1,6})+)",
            RegexOptions.Compiled);

        /// <summary>
        /// What a segment or overlay of the original holds, and why we do or do not care.
        /// Everything not listed counts as game logic and is reported in full.
        ///
        /// THE REASONS MATTER MORE THAN THE VERDICTS: whoever re-runs this against a newer
        /// disassembly should be able to see on what grounds a whole segment was set aside.
        /// </summary>
        private static readonly string[,] s_segments =
        {
            { "seg003", "engine", "text output to the screen" },
            { "seg005", "engine", "the C runtime: files, memory, strings, arithmetic, the RNG" },
            { "seg010", "engine", "the event dispatcher (our click rules sit on top of it)" },
            { "seg013", "engine", "cursor and mouse" },
            { "seg014", "engine", "the sound and music driver, replaced by our own OPL2 emulation" },
            { "seg015", "engine", "string helpers" },
            { "seg036", "engine", "drawing the flasks" },
            { "seg039", "engine", "the message scroll's text" },
            { "seg043", "engine", "message scroll and prompts" },
            { "seg029", "physics", "projectile motion - built engine-free in the motion rework (UWMobileObjectMotion, UWMotionCore), see RULES-INDEX" },
            { "seg030", "physics", "object motion and collision - built engine-free in the motion rework (UWMotionCore, UWCreatureMotion), see RULES-INDEX" },
            { "seg031", "physics", "bouncing and sliding - partly built engine-free (UWRenderSweep, UWCommonObjectProperties), see RULES-INDEX" },
            { "seg034", "physics", "player motion and camera - the motion built engine-free (UWPlayerMotion), the camera Unity's, see RULES-INDEX" },
            { "ovr093", "engine", "the overlay loader and its import stubs" },
            { "ovr096", "engine", "file and resource loading" },
            { "ovr105", "conversation", "the cutscene functions, built" },
            { "ovr109", "engine", "start-up and the main loop" },
            { "ovr110", "engine", "error messages" },
            { "ovr111", "engine", "fonts" },
            { "ovr112", "engine", "resource files" },
            { "ovr113", "engine", "resource files" },
            { "ovr114", "engine", "fonts and palettes" },
            { "ovr115", "engine", "art files" },
            { "ovr116", "engine", "art files" },
            { "ovr141", "engine", "bitmaps" },
            { "ovr154", "engine", "file reading" },

            // Whole features of the game that ARE built with us. They are set aside here not
            // because they do not matter but because they were gone through already, in
            // play and against the reference.
            { "ovr092", "built", "the automap" },
            { "ovr094", "built", "conversation built-ins (place_object, add_to_npc_inv, GetQuest) and Gronk's door" },
            { "ovr095", "built", "bartering with an NPC" },
            { "ovr100", "built", "the conversation machine and its screen" },
            { "ovr117", "built", "clicking the inventory slots" },
            { "ovr120", "built", "searching and removing things in the inventory" },
            { "ovr122", "built", "the look texts of every kind of object" },
            { "ovr134", "physics", "camera modes and the moongate pull - Unity's job, except DoTrapCamera, which is built" },
            { "ovr138", "built", "the main menu, the save list and the intro" },
            { "ovr140", "built", "changing level, the save games and their events" },

            // All twenty of its unnamed routines belong to the command
            // layer or are its helpers, and every command behind them is built and in daily
            // use: Look with the trap search and its yes/no question (UWSessionLook plus
            // UWTrapDisarming), Use, Pickup with the trigger link it fires, TalkTo, Combat,
            // the weapon toggle, and the driver that calls the player tick.
            { "seg024", "built", "the player commands and the tick driver, each routine checked 2026-09-21" },

            // It is the original's object STORAGE: the fixed arrays
            // of 256 mobile and 768 static slots, their free lists, the chain of a tile and of
            // a container, and the lookups over them. We keep objects in C# lists instead and
            // rebuild exactly this layout when saving (UWLevelWriter), so the mechanics do not
            // transfer - a structural deviation. ONE RULE
            // inside it does not follow from the layout and IS missing with us: when the free
            // list runs out, GetFreeObject_seg027_446 calls CullObjects_seg027_2861_329, which
            // sweeps the tile map from far away towards the player and throws low priority
            // objects out.
            { "seg027", "storage", "the object arrays, free lists and chains - we keep lists and rebuild the layout on save" },

            // Everything in it is built: sleeping and making camp
            // (UWSleepRules), the mantra at the shrine with the skill gain and both of its
            // messages (UWShrineRules, UWPlayerVitals), hunger, Garamon dreams, eating, the
            // trap search behind the look command, Gate Travel and the teleport lookup, the
            // level-up message. THE ONE GAP is SleepingOnDamagingSurface_ovr143_C7A - sleeping
            // on lava hurts in the original and not with us; the doors that sleeping closes are a
            // gap too.
            { "ovr143", "built", "sleep, camp, shrine, hunger, dreams, eating, gate travel - except the damage while sleeping, see Todo" },

            // The trap and special overlay. Built: teleport, change
            // tile, damage trap, spell trap, trespass, bullfrog, the emerald puzzle, the
            // talking door, the platform, fishing, item repair and its durability, the reset
            // of the identification. THREE GAPS, all of them a_do trap actions or a death
            // script: the exploding book (quality 41), Free Arial (57) and the
            // quake trap (60 to 62), plus TyballDeath_ovr107_13D1.
            { "ovr107", "built", "traps and special cases - except three do-trap actions and Tyball's death, see Todo" },

            // The trigger and trap core, and it is ours: the trigger
            // dispatcher with its skill check and its recursion, the trap dispatcher, creating
            // a trap for the class 8 spells, disarming, the Reveal spell that fires a look
            // trigger, talking to an NPC - all built in UWTrapRules, UWTrapDisarming and
            // UWAreaSpellRules. TWO THINGS are open: the doors that sleeping
            // closes (FindAndCloseDoors_ovr153_15C4), and the respawn - our UWRespawnRules
            // was built from the reference and should be held against
            // TriggerCreateObjectTrap_ovr153_1517, which is what the original runs from the
            // player update and from sleeping.
            { "ovr153", "built", "triggers and traps - except the doors on sleeping and a check of the respawn, see Todo" },

            // Nothing missing. Goal and gtarg setting (the brain),
            // calming the creatures and tidying the mobile objects when leaving a level
            // (UWLevelExit), the anger of the bystanders at a theft (UWCritterRules over its
            // 15 by 15 tiles), the movement update of the creatures near the player, and the
            // attitude changing spells, whose ally part is a deviation of ours that is written
            // down in UWSummonSpellRules. ONE NAME MISLEADS: CheckNearbyNPCHunger_ovr104_6F1
            // has nothing to do with hunger - it sets NearbyHostileAndAwareOfPlayer and is
            // what Sleep asks before it lets one sleep; we have it as UWSleepRules.IsHostileNear.
            { "ovr104", "built", "attitude, calming on a level change, the anger at a theft, the nearby check before sleeping" },

            // The inventory panel and what happens in it: dragging
            // between the slots, the containers with their capacity (UWContainerCapacity), the
            // question "Move how many?" when a stack is split (UWItemDrag), the weight display,
            // the slot clicks. ONE QUESTION is open: the container
            // logic calls Eat when something is dropped on slot 0, which looks like eating by
            // dropping food on the paperdoll - we do not have that, and it wants one try in
            // the original before anything is built.
            { "ovr121", "built", "the inventory panel, containers, splitting a stack, the weight - except the drop that eats, see Todo" },

            // Nothing missing. Character creation and its screens:
            // InitPlayer_ovr098_0 fills the player and his critter row (we cite it in
            // UWPlayerCritterRow), ovr098_582 rolls into PlayerData and PlayerCritterData,
            // the rest writes text and draws the cursor. Ours is UWCharacterGeneration with
            // the creation screens. The name
            // MaybeShrine_ovr098_C44 is one of the disassembler guesses and only writes text
            // here; the shrine rules themselves sit in UWShrineRules.
            { "ovr098", "built", "character creation and its screens" },

            // Nothing missing. The options panel in the game: its
            // entries call ToggleMusic_seg014_768 and DetailLevel_seg017_50, the rest draws
            // the cursor and handles the clicks, and one branch after a RESTORE puts the
            // weapon away (PutAwayWeapon_seg024_15C0). Ours is UWHudOptions; loading rebuilds
            // the scene with combat mode off, so that last detail comes out the same without
            // a case of its own.
            { "ovr130", "built", "the options panel in the game (UWHudOptions)" },

            // Nothing missing. The spell effects: the projectile,
            // area and target classes 5 to 8 (UWRunicMagic, UWAreaSpellRules, UWSpellCasting),
            // the attitude spells cause fear, confusion and paralysis (UWTargetSpellRules,
            // UWAreaSpellRules), poison, smite undead, sheet lightning, the tremor, reveal,
            // detect monster, the cursed objects, the no-magic bit of a tile, and the helpers
            // that run something over an area or over the whoami list. THE ONE DEVIATION
            // is written down: we have no ally system, so Ally and the summoned
            // creatures do not fight for the player (UWSummonSpellRules).
            { "seg038", "built", "the spell effects of classes 5 to 9 and their helpers" },

            // Using things and the doors: open, close, toggle, lock,
            // unlock, the key, the lockpick, the container, the spike, the oil flask, the rock
            // hammer, the pole, reading, repairing, the light sources, the wand charges, the
            // enchantment of an item, the "Use ... on what?" prompt, and the clearing of an
            // object with the trigger it fires. TWO GAPS of the name sweep live here and have
            // their own rows: the orb rock on Tyball's orb (TybalsOrb_seg040_A12) and the
            // exploding book. ONE MORE: CalculateAttackScorePlayer_seg022_FF6
            // reads this segment's GetItemEnchantment, which bears on the difficulty bonus
            // in the attack score.
            { "seg040", "built", "using things and the doors - except the orb, the book and the difficulty bonus, see Todo" },

            // The player's own motion and the state that hangs on it:
            // calculating a step from the command, the initial pass, falling and stopping,
            // bouncing, placing the player in a tile (which the teleport uses), and the tile
            // state with the swim counter. The motion is Unity's job by decision; the tile
            // state and the swim counter are built (UWPlayerTerrain, PLAYER.DAT 0xB9). The
            // QUAKE TRAP also lives here, and it is one of the
            // missing do-trap actions: quality minus 59 is a bit mask, bit 0 shakes the screen
            // with the intensity from the trap's owner field, bit 1 bounces the player.
            { "seg008", "physics", "the player's motion, with the tile state and swim counter built on our side" },

            // Fourteen of its routines we already name - the goals,
            // NPC_Goto, the turning, the drowning. The original's path search (PathFindBetweenTiles,
            // TraverseMultipleTiles) is ours too, UWTileRoute over UWTileTraverse. What is left is the per-creature
            // path cursor (MaybeUpdatePathFlag and its slots): the host asks for the next tile instead.
            { "seg006", "built", "the creatures' goals and the path search (UWTileRoute, UWTileTraverse) - the path cursor's slots replaced by the next tile per update" },

            // Combat: ten of its routines we name already (the blow,
            // the attack results, the missile hit, the kill experience). What is left is the
            // player's side of it - the combat loop with charge and release, ending combat,
            // the ammunition check before a shot, the weapon animation of the panel - all
            // built in UWSessionAttack and UWPlayerAttack. SpawnImpactAnimo_seg022_2D2 plays
            // effect 7 beside the impact picture, but only for the player's own missile.
            { "seg022", "built", "combat, on the player's side too" },

            // Nine routines, all of them writing numbers and names
            // onto the panel: the character page with its attributes and skills, through the
            // font, the cursor and a panel redraw. Nothing but presentation, and ours is
            // UWHudPanel with the stats page one reaches by clicking the chain.
            { "ovr145", "built", "the character page of the side panel (UWHudPanel)" },

            // The ANIMO system: a table of at most 64 entries that
            // carries the class-7 effects - blood, splash, explosions - and advances their
            // frames, plus the detonation of a projectile that spawns several of them at once.
            // We name its two entry points (SpawnClass7Object, ProbablyCreateAnimo); the rest
            // is the table's own bookkeeping, which we replaced: UWEffectPictures.Show
            // puts the picture down for a fixed time instead of stepping through frames.
            // ONE THING NOTED:
            // seg044_E9 plays effect 0x0C when a placed animo does not fit in its tile; which
            // case that is in play is unclear.
            { "seg044", "replaced", "the animo table of the class-7 effects - we spawn the picture for a fixed time" },

            // The level and savegame FILES: building a path, opening,
            // reading, writing, and the clearing of the object lists that goes with unloading
            // a level. Ours is UWSavegameStore with UWLevelWriter on the writing side and the
            // loader on the reading side, plus UWLevelExit for what a level change tidies up.
            { "ovr118", "built", "the level and savegame files, and clearing the object lists" },

            // Casting from the rune shelf: the attempt, the error when
            // the runes are no spell, the valid cast, looking at one of the active spell icons,
            // and the cursor around it. Ours is UWRunicMagic with UWSpellCasting behind it and
            // UWHudRunes for the shelf and the icons left of the compass.
            { "ovr119", "built", "casting from the rune shelf and the active spell icons" },

            // THE REST: segments with no more than
            // five routines left. Each line is judged the same way as the big ones: what the
            // routines call, and whether the feature behind them exists with us.
            { "ovr089", "engine", "reading a data file" },
            { "ovr090", "engine", "one of the full-screen displays" },
            { "ovr091", "engine", "the resource files and the paths to them" },
            { "ovr099", "built", "the rotworm stew and a failure message - eating is built (UWItemUse)" },
            { "ovr101", "engine", "a data file and a roll" },
            { "ovr106", "engine", "registering the event handlers" },
            { "ovr123", "engine", "clearing and building the tile map" },
            { "ovr125", "engine", "reading a data file" },
            { "ovr126", "built", "the acknowledgements, a cutscene (UWIntroPlayer)" },
            { "ovr129", "engine", "resource files" },
            { "ovr131", "built", "the terrain data and the wall and door textures of a level" },
            { "ovr133", "built", "the player's status pass - we name six of its routines; what is left is settings, palette and the list of active spells (UWArmourProtection, UWPlayerCritterRow, UWMazeNavigation)" },
            { "ovr142", "engine", "SHADES.DAT and its kin" },
            { "ovr150", "built", "the loot a death leaves behind (UWCritterLoot)" },
            { "ovr152", "engine", "one of the full-screen displays" },
            { "seg000", "engine", "the cursor" },
            { "seg007", "built", "the creature loop - the goals in it are the most quoted part of our code" },
            { "seg011", "engine", "the game loop's bit field and the screen size" },
            { "seg017", "engine", "rendering" },
            { "seg023", "built", "damage to objects and doors (UWDamageTypes, UWDamageable, the door bashing)" },
            { "seg025", "built", "preparing a projectile - the one path every flying thing takes (UWEffectPictures.ShowFlying)" },
            { "seg026", "physics", "placing objects and sorting collisions" },
            { "seg028", "built", "cancelling an active spell" },
            { "seg033", "engine", "the pass over the objects while rendering (called from StartRendering)" },
            { "seg035", "engine", "access to a tile" },
            { "seg037", "built", "the skill check and the refreshing of the panels" },
            { "seg041", "built", "small helpers, among them the end of a mantra" },
            { "seg042", "engine", "arithmetic helpers" },
            { "seg045", "engine", "arithmetic helpers" },
            { "stub09", "engine", "overlay stubs" },
            { "stub10", "engine", "overlay stubs" },
            { "stub15", "engine", "overlay stubs" },
        };

        /// <summary>
        /// Routines judged once and found harmless, with the reason. They keep the report short
        /// on the next run; a routine that is NOT here and not in an engine segment shows up
        /// and wants a decision.
        /// </summary>
        private static readonly string[,] s_judged =
        {
            { "seg038_4EE", "class 5 projectile spells - built (UWSpellCasting and the class rules), the name is simply not quoted" },
            { "seg040_1FF6", "firing an object's trigger link - built in UWTrapRules as the trigger chain" },
            { "seg024_24DC_109B", "the inventory action behind it (skill check plus trigger link) - reached through ovr121, which is built" },
            { "seg040_352B_254B", "the click path into the projectile spells - built through UWCommandMode and UWTargetSpellRules" },
            { "seg040_352B_16C4", "using a class 4/2 object - bedroll, musical instrument, silver seed, spike, cursed items: all built in UWItemUse and its host (checked 2026-09-21 during the ovr143 pass)" },

            // The two routines the disassembler named without a segment.
            { "DefuseTrap_sub_8E27D", "disarming a trap - built in UWTrapDisarming with its three messages" },
            { "TalkingDoor_sub_69CB9", "the talking door - built in UWTrapRules as do-trap action 42" },
        };

        /// <summary>
        /// Words in a routine's own name that say it belongs to the presentation, the file
        /// handling or the machinery around them. Judging by name alone would be sloppy; this
        /// is only ever used TOGETHER with the company a routine keeps (IsPlumbing).
        /// </summary>
        private static readonly string[] s_plumbingWords =
        {
            "Draw", "Render", "Blit", "Palette", "Font", "Text", "String", "Print", "Write",
            "Cursor", "Screen", "Display", "Bitmap", "Image", "Art", "Cutscene", "Splash",
            "Menu", "Button", "Slider", "Panel", "Window", "Scroll", "Refresh", "Redraw",
            "Load", "Save", "File", "Read", "Seek", "Close", "Open", "Decode", "Encode",
            "Alloc", "Free", "Copy", "Append", "Combine", "Sort", "Init", "Setup", "Register",
            "Sound", "Music", "Xmi", "Voc", "Key", "Mouse", "Click", "Cursor", "Colour",
            "Color", "Fade", "Frame", "Anim", "Sprite", "Texture", "Map", "Compass", "Rune",
            "Inventory", "Paperdoll", "Stats", "Dialog", "Question", "Error", "Debug"
        };

        private sealed class Routine
        {
            public string Name;

            public string Core;

            public string Segment;

            public bool IsNamed;

            public readonly List<string> Calls = new List<string>();
        }

        private static int Main(string[] args)
        {
            // The second game (UW2 plan, the beta gate): Underworld Exhumed's decompilation, Uw2Coverage.
            if (args.Length > 0 && args[0] == "--uw2")
                return Uw2Coverage.Run(args);

            if (args.Length == 0 || !File.Exists(args[0]))
            {
                Console.WriteLine("uworiginalcoverage <UW1_asm.asm> [project root]");

                return 1;
            }

            string asm = args[0];
            string root = args.Length > 1 ? args[1] : UWRuleIndexScan.FindProjectRoot();

            if (root == null || !Directory.Exists(Path.Combine(root, "Assets")))
            {
                Console.WriteLine("the project root (the folder with Assets) was not found");

                return 1;
            }

            List<Routine> routines = Read(asm);
            HashSet<string> cited = UWRuleIndexScan.CollectCitedCores(root);
            string path = Path.Combine(root, "Docs", "ORIGINAL-COVERAGE.md");

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, Build(routines, cited, asm), new UTF8Encoding(false));

            int open = routines.Count(routine => IsOpen(routine, cited, ByName(routines)));

            Console.WriteLine($"{routines.Count} routines in the disassembly, "
                + $"{routines.Count(routine => cited.Contains(routine.Core))} of them named in our sources, "
                + $"{open} left to judge");
            Console.WriteLine("written: " + path);

            return 0;
        }

        /// <summary>Reads the disassembly into routines with their calls.</summary>
        private static List<Routine> Read(string asm)
        {
            List<Routine> routines = new List<Routine>();
            Routine current = null;

            foreach (string line in File.ReadLines(asm))
            {
                Match head = s_routineHead.Match(line);

                if (head.Success)
                {
                    string name = head.Groups["name"].Value;
                    Match core = s_core.Match(name);

                    current = new Routine
                    {
                        Name = name,
                        Core = core.Success ? core.Value : name,
                        Segment = core.Success ? core.Value.Substring(0, 6) : "?",
                        IsNamed = !name.StartsWith("seg", StringComparison.Ordinal)
                            && !name.StartsWith("ovr", StringComparison.Ordinal)
                            && !name.StartsWith("sub_", StringComparison.Ordinal)
                            && !name.StartsWith("j_", StringComparison.Ordinal)
                            && !name.StartsWith("loc_", StringComparison.Ordinal)
                            && !name.StartsWith("stub", StringComparison.Ordinal)
                    };

                    routines.Add(current);

                    continue;
                }

                if (current == null)
                    continue;

                if (line.Contains(" endp"))
                {
                    current = null;

                    continue;
                }

                Match call = s_namedCall.Match(line);

                if (call.Success)
                {
                    string target = call.Groups["target"].Value;

                    if (target.StartsWith("j_", StringComparison.Ordinal))
                        target = target.Substring(2);

                    if (!current.Calls.Contains(target))
                        current.Calls.Add(target);
                }
            }

            return routines;
        }

        /// <summary>The verdict for a segment, or null when it counts as game logic.</summary>
        private static string SegmentVerdict(string segment, out string reason)
        {
            for (int at = 0; at < s_segments.GetLength(0); at++)
            {
                if (s_segments[at, 0] == segment)
                {
                    reason = s_segments[at, 2];

                    return s_segments[at, 1];
                }
            }

            reason = null;

            return null;
        }

        /// <summary>The reason a routine was judged harmless, or null.</summary>
        private static string Judged(string core)
        {
            for (int at = 0; at < s_judged.GetLength(0); at++)
            {
                if (s_judged[at, 0] == core)
                    return s_judged[at, 1];
            }

            return null;
        }

        /// <summary>
        /// Whether a routine belongs to the plumbing: it keeps company ONLY with routines of
        /// segments we set aside, and its own name is one of the presentation or file words.
        /// Both conditions together, because either alone would throw away game logic - a rule
        /// that loads a table reads files too, and a routine called "UseKey" is not a keyboard.
        /// </summary>
        private static bool IsPlumbing(Routine routine, Dictionary<string, Routine> byName)
        {
            bool hasWord = false;

            foreach (string word in s_plumbingWords)
            {
                if (routine.Name.IndexOf(word, StringComparison.Ordinal) >= 0)
                {
                    hasWord = true;

                    break;
                }
            }

            if (!hasWord)
                return false;

            foreach (string call in routine.Calls)
            {
                Routine target;
                Match core = s_core.Match(call);
                string segment = core.Success ? core.Value.Substring(0, 6) : "?";

                if (SegmentVerdict(segment, out _) != null)
                    continue;

                if (byName.TryGetValue(call, out target) && IsPlumbing(target, byName))
                    continue;

                return false;
            }

            return true;
        }

        /// <summary>
        /// A routine still wanting a decision: our sources never name it, its segment is not
        /// set aside, it carries no judgement of its own and it is not plumbing. Routines that
        /// call nothing and carry no name of their own are entry stubs and drop out.
        /// </summary>
        private static bool IsOpen(Routine routine, HashSet<string> cited, Dictionary<string, Routine> byName)
        {
            if (cited.Contains(routine.Core) || Judged(routine.Core) != null)
                return false;

            string reason;

            if (SegmentVerdict(routine.Segment, out reason) != null)
                return false;

            if (routine.Calls.Count == 0 && !routine.IsNamed)
                return false;

            return !IsPlumbing(routine, byName);
        }

        /// <summary>The routines by their full name, for following a call.</summary>
        private static Dictionary<string, Routine> ByName(List<Routine> routines)
        {
            Dictionary<string, Routine> byName = new Dictionary<string, Routine>(StringComparer.Ordinal);

            foreach (Routine routine in routines)
                byName[routine.Name] = routine;

            return byName;
        }

        private static string Build(List<Routine> routines, HashSet<string> cited, string asm)
        {
            StringBuilder markdown = new StringBuilder();
            FileInfo file = new FileInfo(asm);

            markdown.AppendLine("# What of the original we have not looked at");
            markdown.AppendLine();
            markdown.AppendLine("GENERATED by `Tools/UWOriginalCoverage` - do not edit. Rebuild with:");
            markdown.AppendLine();
            markdown.AppendLine("```");
            markdown.AppendLine("dotnet run --project Tools/UWOriginalCoverage -- <path to UW1_asm.asm>");
            markdown.AppendLine("```");
            markdown.AppendLine();
            markdown.AppendLine("The counter-piece to `RULES-INDEX.md`: that one says where a place of the original");
            markdown.AppendLine("lives in our code, this one walks every routine of the disassembly and asks which");
            markdown.AppendLine("we have never named. Only names and counts are written here, never code - the");
            markdown.AppendLine("disassembly itself stays out of the repository.");
            markdown.AppendLine();
            markdown.AppendLine("Built from a disassembly of " + file.Length.ToString("N0") + " bytes, "
                + Hash(asm) + ". If that file is updated, run the tool again and compare.");
            markdown.AppendLine();

            int named = routines.Count(routine => CitedContains(cited, routine));
            Dictionary<string, Routine> byName = ByName(routines);
            List<Routine> open = routines.Where(routine => IsOpen(routine, cited, byName)).ToList();

            markdown.AppendLine("| | Routines |");
            markdown.AppendLine("|---|---|");
            markdown.AppendLine("| In the disassembly | " + routines.Count + " |");
            markdown.AppendLine("| Named in our sources | " + named + " |");
            markdown.AppendLine("| In a segment we set aside (engine, presentation, physics, conversation) | "
                + routines.Count(routine => !CitedContains(cited, routine)
                    && SegmentVerdict(routine.Segment, out _) != null) + " |");
            markdown.AppendLine("| Plumbing by name and company (IsPlumbing) | "
                + routines.Count(routine => !CitedContains(cited, routine)
                    && SegmentVerdict(routine.Segment, out _) == null
                    && IsPlumbing(routine, byName)) + " |");
            markdown.AppendLine("| Judged one by one (s_judged) | "
                + routines.Count(routine => !CitedContains(cited, routine)
                    && Judged(routine.Core) != null) + " |");
            markdown.AppendLine("| Left to judge | " + open.Count + " |");
            markdown.AppendLine();

            markdown.AppendLine("## Left to judge");
            markdown.AppendLine();
            markdown.AppendLine("Everything here sits in a segment that holds game logic and is named nowhere in");
            markdown.AppendLine("our sources. The second column is the company it keeps: the named routines it");
            markdown.AppendLine("calls, which usually says what it is without reading a line of it.");
            markdown.AppendLine();

            if (open.Count == 0)
            {
                markdown.AppendLine("None.");
            }
            else
            {
                markdown.AppendLine("| Routine | Calls |");
                markdown.AppendLine("|---|---|");

                foreach (Routine openRoutine in open.OrderBy(routine => routine.Name, StringComparer.Ordinal))
                {
                    markdown.AppendLine("| `" + openRoutine.Name + "` | "
                        + (openRoutine.Calls.Count == 0 ? "-" : string.Join(", ", openRoutine.Calls.Take(8))) + " |");
                }
            }

            markdown.AppendLine();
            markdown.AppendLine("## By segment");
            markdown.AppendLine();
            markdown.AppendLine("| Segment | Routines | Named by us | Left to judge | Verdict |");
            markdown.AppendLine("|---|---|---|---|---|");

            foreach (IGrouping<string, Routine> segmentGroup in routines
                .GroupBy(routine => routine.Segment)
                .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                string reason;
                string verdict = SegmentVerdict(segmentGroup.Key, out reason);

                markdown.AppendLine("| " + segmentGroup.Key + " | " + segmentGroup.Count() + " | "
                    + segmentGroup.Count(routine => CitedContains(cited, routine)) + " | "
                    + segmentGroup.Count(routine => IsOpen(routine, cited, byName)) + " | "
                    + (verdict == null ? "game logic" : verdict + ": " + reason) + " |");
            }

            markdown.AppendLine();
            markdown.AppendLine("## Judged one by one");
            markdown.AppendLine();
            markdown.AppendLine("| Routine | Why it needs nothing |");
            markdown.AppendLine("|---|---|");

            for (int at = 0; at < s_judged.GetLength(0); at++)
                markdown.AppendLine("| `" + s_judged[at, 0] + "` | " + s_judged[at, 1] + " |");

            markdown.AppendLine();

            return markdown.ToString();
        }

        private static bool CitedContains(HashSet<string> cited, Routine routine)
        {
            return cited.Contains(routine.Core);
        }

        /// <summary>A short hash of the input, so one can tell two disassemblies apart.</summary>
        private static string Hash(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(stream);

                return "sha256 " + BitConverter.ToString(hash, 0, 8).Replace("-", string.Empty).ToLowerInvariant();
            }
        }
    }
}
