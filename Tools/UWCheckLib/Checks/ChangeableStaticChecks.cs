using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// NOTHING STATIC CHANGES WITHOUT A REASON WRITTEN DOWN: what lives as long as the program is an object of the scene's
    /// objects (UWSceneObjects), what lives as long as a game one of its session. Counted are the static fields and
    /// properties that can be set, the static readonly collections and arrays their own file writes to, and the static
    /// readonly objects of a class of ours with a changeable private field. Pure helpers, tables and facts are not touched
    /// by it. The ones left stand here under their reason. Comments and strings are left out.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>Why something static is left, and what: each class with its members, so a new one of the same class fails too.
        /// </summary>
        private static readonly (string Reason, string[] Left)[] s_changeableStatics =
        {
            ("the language and the texts, asked wherever a text is made", new[]
            {
                "IUWGrammar: s_generic",
                "UWGrammarGeneric: s_tags s_tagsRaw",
                "UWLanguage: Current",
                "UWPictureWords: FileProblems s_files s_filesVersion",
                "UWText: s_allCaps s_allCapsVersion",
                "UWText.Ui: LanguageName LanguageVersion s_language",
                "UWTextEnglish: Order Table Twice",
                "UWTextLine: Alphabet AlphabetLower ImeOn LanguageLetters"
            }),
            ("the fonts and how text is drawn, kept for every text of the interface", new[]
            {
                "UWFallbackFont: s_current s_followed s_osFamilies s_quitHooked s_spec",
                "UWFont: FallbackVersion s_fallback",
                "UWInterfaceFont: s_interface s_modern",
                "UWTextLabel: UseModernFont s_capitalProbe s_languageBoldCjk s_languageWantsModern s_linePitch s_widthLimitedSize",
                "UWTextTextures: s_idle",
                "UWUiFonts: s_atlas s_atlasColumns s_cellCodes s_cellHeight s_cellWidth s_glyphs s_originalFonts s_ownFonts s_texts"
            }),
            ("the interface's look: the colours, the grounds and the colour help in force", new[]
            {
                "UWColourVision: Version",
                "UWGuiTheme: Current Ground s_pictures",
                "UWModernBacks: Version"
            }),
            ("the classic picture's geometry on the screen, asked by pure geometry", new[]
            {
                "UWClassicWide: Extra s_frame s_frameSized s_geometry s_hooked s_inHole s_placed s_placedAs s_widened",
                "UWCutsceneView: s_viewportOffset s_viewportOffsetKnown",
                "UWHelpLayout: Blend IsOpen ReopenPending s_linear"
            }),
            ("pictures and materials made once and used again; nothing is lost without them", new[]
            {
                "UWBackdropArt: s_patternSource s_patternTextures s_rampSource s_ramps",
                "UWCritterAnimator: s_atlasCache s_live s_materialCache",
                "UWGlyphs: s_cache s_sheet s_sheetTried",
                "UWGrTextures: s_palettes",
                "UWIconCache: s_palettes",
                "UWIconPalette: s_material s_missing s_smoothMaterial",
                "UWMainFrame: s_picture s_source",
                "UWMainMenu: s_titlePictures",
                "UWObjectAtlasBuilder: s_blendCache",
                "UWPaletteCommon: s_rawData",
                "UWPixelArtUI: s_material s_missing s_originalMaterial",
                "UWRemasterParticles: s_dustMaterial s_smokeMaterial s_sparkMaterial",
                "UWTextureFactory: s_following s_pruneAt",
                "UWUiPaletteSwap: s_material s_nextScan s_originals"
            }),
            ("the shaders' global values, one set for the whole graphics card, and the textures behind them", new[]
            {
                "UWOwnTile: DoorPlanesGeneration s_doorPixels s_doorPlanes s_doorsApplied s_floorHeights s_modelOrder s_modelPixels",
                "UWShaderGlobals: s_floats s_scratch s_textures s_vectorArrays s_vectors",
                "UWShaderGlobalsDump: s_crcTable",
                "UWShaderIds: s_globalNames s_names"
            }),
            ("a table filled once and only read", new[]
            {
                "UWConversationLook: Uw1 Uw2 Uw2Wide",
                "UWFoodTable: Uw1",
                "UWFoodUw2: Rows",
                "UWOpl2: s_powerTable s_waveforms",
                "UWRules: s_entries"
            }),
            ("the list of all there are, kept by themselves", new[]
            {
                "UWDoor: s_all",
                "UWHudDragons: s_instances",
                "UWPickTarget: Revision s_live s_nextSequence"
            }),
            ("the hits gathered from that list, once a frame", new[]
            {
                "UWWorldPicker: s_bodies s_frame s_picker s_revision"
            }),
            ("the log and its clock: written from everywhere, before anything else is there", new[]
            {
                "UWLog: ErrorSink InfoSink WarningSink",
                "UWTrapLog: Clock"
            }),
            ("a prepared test, started by a test file", new[]
            {
                "UWTestMarks: Current"
            }),
            ("the one object the scenes hand themselves to", new[]
            {
                "UWProgramStart: s_scene"
            }),
            ("the installation's places on this computer, searched once", new[]
            {
                "UWGogInstall: SteamLibrarySearches s_steamLinux s_steamWindows"
            }),
            ("a count that never gives the same number twice", new[]
            {
                "UWPaperdollView: s_looks"
            }),
            ("an empty one that stands for none", new[]
            {
                "UWYesNoPrompt: s_none"
            }),
            ("the field that has the keyboard, and the marks the rows share", new[]
            {
                "UWKitRows: s_check s_skinFont s_typing"
            })
        };

        private static readonly Regex s_staticState = new Regex(
            @"^[ \t]*(?:\[[^\]\n]*\][ \t]*)*(?<mods>(?:(?:public|private|internal|protected|static|readonly|volatile|new)[ ])+)(?:event[ ])?"
            + @"(?<type>[\w.]+(?:<[^;={(]*>)?(?:\[,*\])*\??)[ ](?!operator\b)(?<name>\w+)\s*(?:=(?!>)|;|\{\s*get[^}]*\bset;)",
            RegexOptions.Compiled | RegexOptions.Multiline);

        private const string StaticWrite = @"(?:\.(?:Add|AddRange|Append|Clear|Dequeue|Enqueue|Insert|Pop|Push|Remove|RemoveAll|RemoveAt|Sort|TryAdd|UnionWith)\("
            + @"|\[[^\]]*\]\s*(?:=(?!=)|\+\+|--|[-+|&^]=|<<=))";

        private static readonly Regex s_classStart = new Regex(@"\bclass (\w+)[^{;]*\{", RegexOptions.Compiled);

        private static readonly Regex s_ownState = new Regex(
            @"^[ \t]*private (?!static\b|readonly\b|const\b|delegate\b|event\b|class\b|struct\b|enum\b|interface\b)[\w.<>\[\],? ]+ _\w+\s*(?:=(?!>)|;|,)"
            + @"|^[ \t]*private readonly (?:List|Dictionary|HashSet|Queue|Stack)<[^;=]*> _\w+", RegexOptions.Compiled | RegexOptions.Multiline);

        private static void CheckChangeableStatics()
        {
            Check.Group("Changeable statics (each with its reason)");

            string root = CheckContext.ProjectRoot;
            string scripts = root != null ? Path.Combine(root, "Assets", "UWScripts") : null;

            if (scripts == null || !Directory.Exists(scripts))
            {
                Check.Pass("changeable statics", "no source tree here, nothing to check");

                return;
            }

            List<KeyValuePair<string, string>> sources = new List<KeyValuePair<string, string>>();

            foreach (string folder in new[] { scripts, Path.Combine(root, "Assets", "UWDataImport") })
            {
                foreach (string path in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
                    sources.Add(new KeyValuePair<string, string>(Path.GetFileNameWithoutExtension(path), LintStripCommentsAndStrings(File.ReadAllText(path))));
            }

            HashSet<string> withState = ClassesWithState(sources.Select(source => source.Value));
            HashSet<string> allowed = new HashSet<string>(StringComparer.Ordinal);

            foreach (string left in s_changeableStatics.SelectMany(entry => entry.Left))
            {
                string[] parts = left.Split(new[] { ": " }, StringSplitOptions.None);

                foreach (string member in parts[1].Split(' '))
                    allowed.Add(parts[0] + "." + member);
            }

            SortedSet<string> found = new SortedSet<string>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, string> source in sources)
            {
                foreach (Match member in s_staticState.Matches(source.Value))
                {
                    string mods = member.Groups["mods"].Value;
                    string name = member.Groups["name"].Value;

                    if (!mods.Contains("static "))
                        continue;

                    if (mods.Contains("readonly ") && !withState.Contains(member.Groups["type"].Value.Split('.').Last())
                        && !Regex.IsMatch(source.Value, @"\b" + name + StaticWrite))
                        continue;

                    found.Add(source.Key + "." + name);
                }
            }

            Check.Bool("changeable statics: the reader finds the ones it must",
                found.Contains("UWProgramStart.s_scene") && found.Contains("UWDoor.s_all") && found.Contains("UWLog.InfoSink"), true);
            Check.Str("changeable statics: without a reason", string.Join(", ", found.Where(name => !allowed.Contains(name))), "");
            Check.Str("changeable statics: reasons no longer needed", string.Join(", ", allowed.Where(name => !found.Contains(name))), "");
        }

        /// <summary>The classes of ours with a private field that can be set or a private collection, nested classes left out of
        /// the one around them.</summary>
        private static HashSet<string> ClassesWithState(IEnumerable<string> sources)
        {
            HashSet<string> classes = new HashSet<string>(StringComparer.Ordinal);

            foreach (string source in sources)
            {
                foreach (Match start in s_classStart.Matches(source))
                {
                    System.Text.StringBuilder own = new System.Text.StringBuilder();
                    int depth = 1;

                    for (int at = start.Index + start.Length; at < source.Length && depth > 0; at++)
                    {
                        char now = source[at];

                        if (now == '{')
                            depth++;
                        else if (now == '}')
                            depth--;
                        else if (depth == 1)
                            own.Append(now);
                    }

                    if (s_ownState.IsMatch(own.ToString()))
                        classes.Add(start.Groups[1].Value);
                }
            }

            return classes;
        }
    }
}
