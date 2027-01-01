#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE INSTALLATION'S DATA: everything read from the data folder that no game changes - palettes,
    /// textures, strings, the object and creature tables, conversations, terrain, fonts, sound, shades
    /// and the small misc files. One instance per data folder, shared by every game started from it;
    /// the changeable part of a game lives in UWGameSession.
    ///
    /// DataImport forwards every member, so the callers that take a DataImport keep working.
    ///
    /// Immutable after construction, except for the cutscene cache, which only remembers what was
    /// read from the CUTS folder, and the strings' language, which UseGameText changes in place.
    /// </summary>
    public sealed class UWGameData
    {
        /// <summary>The game this data belongs to (Docs/UW2-PLAN.md section 4.1).</summary>
        public IUWGameProfile Profile { get; }

        /// <summary>Folder with the game data (DATA), needed for files outside of it - see
        /// GetCutscene.</summary>
        public string DataPath { get; }

        /// <summary>Raw 256-colour palettes (PALS.DAT/ALLPALS.DAT) - needed where a real palette
        /// colour is required instead of one taken from a graphic, e.g. for the single-colour
        /// faces of the baked-in 3D models (see UW3DModelImport).</summary>
        public UWPalettes Palettes { get; }

        /// <summary>Brightness level lookup tables (LIGHT.DAT) - see UWLightLevels.</summary>
        public UWLightLevels LightLevels { get; }

        public UWTextures Textures { get; }

        public UWStrings Strings { get; }

        /// <summary>The lookups over the strings, in their language (UWGameTexts).</summary>
        public UWGameTexts Texts { get; }

        public UWWeaponAnimations WeaponAnimations { get; }

        public UWWearables Wearables { get; }

        public UWCursors Cursors { get; }

        public UWPowerGem PowerGem { get; }

        public UWFlasks Flasks { get; }

        /// <summary>Properties of whole object ranges from OBJECTS.DAT, e.g. light sources.</summary>
        public UWObjectProperties ObjectProperties { get; }

        /// <summary>Properties every object has (COMOBJ.DAT) - height, radius, mass, value,
        /// pickupability. See UWCommonObjectProperties.</summary>
        public UWCommonObjectProperties CommonObjectProperties { get; }

        /// <summary>Class-specific tables from OBJECTS.DAT - weapons, armour, creatures. See
        /// UWObjectClassProperties.</summary>
        public UWObjectClassProperties ObjectClassProperties { get; }

        /// <summary>The one way a new object comes into being, over this data's tables and pictures.</summary>
        public UWObjectFactory ObjectFactory { get; }

        /// <summary>Whether a container takes an item, over this data's tables and by its game.</summary>
        public UWContainerCapacity ContainerCapacity { get; }

        /// <summary>Creature animations from the "crit" folder - see UWCritterAnimations (the first
        /// game's; not loaded for the second).</summary>
        public UWCritterAnimations CritterAnimations { get; }

        /// <summary>The second game's creature art - see UWCritterArtUw2; null for the first game.</summary>
        public UWCritterArtUw2? CritterArtUw2 { get; }

        /// <summary>Conversation programs from CNV.ARK - see UWConversations.</summary>
        public UWConversations Conversations { get; }

        /// <summary>The second game's teachers, read from its conversations.</summary>
        public UWTrainersUw2 TrainersUw2 { get; }

        /// <summary>Terrain properties of the textures (TERRAIN.DAT) - water, lava, windows,
        /// stairs. See UWTerrain.</summary>
        public UWTerrain Terrain { get; }

        /// <summary>The six original fonts (FONT*.SYS) - see UWFonts.</summary>
        public UWFonts Fonts { get; }

        /// <summary>Combination rules for items (CMB.DAT) - see UWObjectCombining.</summary>
        public UWObjectCombining ObjectCombining { get; }

        /// <summary>Colour lookup tables for transparency (XFER.DAT) - see
        /// UWTransparencyTables.</summary>
        public UWTransparencyTables TransparencyTables { get; }

        /// <summary>Lighting and view distance (SHADES.DAT) - see UWShades.</summary>
        public UWShades Shades { get; }

        /// <summary>The small remaining files: MONO.DAT, WEAPONS.CM, SKILLS.DAT as well as the
        /// undocumented LIGHTS.DAT and CHRGEN.DAT as raw bytes.</summary>
        public UWMiscDataFiles MiscDataFiles { get; }

        /// <summary>GRAVE.DAT: one byte per grave number, its picture in CS401.N01 plus one (UWEndgameRules.GetGraveFrame);
        /// empty where the folder has none. Read on first use, once per data folder, so another installation shows its own
        /// pictures.</summary>
        public byte[] Graves
        {
            get
            {
                if (_graves == null)
                {
                    string path = Path.Combine(DataPath, "GRAVE.DAT");

                    _graves = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
                }

                return _graves;
            }
        }

        private byte[]? _graves;

        private int _startX = -1;

        private int _startY = -1;

        private bool _startRead;

        /// <summary>The height a new character stands at on a square of the first level, as player_setup puts it on the
        /// floor (UWStartSquare.HeightOnTile), from the data's own LEV.ARK - not a loaded save's; false where it cannot
        /// be read.</summary>
        public bool TryGetStartHeight(int x, int y, out int z)
        {
            return TryReadStartHeight(DataPath, Profile, x, y, out z);
        }

        /// <summary>TryGetStartHeight for any DATA folder (the character creation's, of the mods as they stand when it opens).</summary>
        public static bool TryReadStartHeight(string dataPath, IUWGameProfile profile, int x, int y, out int z)
        {
            z = 0;

            string? levels = string.IsNullOrEmpty(dataPath) ? null : Path.Combine(dataPath, "LEV.ARK");

            if (profile.Game != UWGame.Uw1 || levels == null || !File.Exists(levels)
                || !UWStartSquare.TryReadFirstLevelTile(File.ReadAllBytes(levels), x, y, out int height, out int type))
                return false;

            z = UWStartSquare.HeightOnTile(height, type);

            return true;
        }

        /// <summary>The new-game square the first game's program holds (UWStartSquare), read once from the
        /// program beside DATA; false for the second game, a missing program or no clear call.</summary>
        public bool TryGetStartSquare(out int x, out int y)
        {
            if (!_startRead)
            {
                _startRead = true;

                if (TryReadStartSquare(DataPath, Profile, out int startX, out int startY))
                {
                    _startX = startX;
                    _startY = startY;
                }
            }

            x = _startX;
            y = _startY;

            return _startX >= 0;
        }

        /// <summary>TryGetStartSquare for any DATA folder, read anew - the program beside it.</summary>
        public static bool TryReadStartSquare(string dataPath, IUWGameProfile profile, out int x, out int y)
        {
            x = -1;
            y = -1;

            if (profile.Game != UWGame.Uw1 || string.IsNullOrEmpty(dataPath))
                return false;

            string root = Path.GetDirectoryName(dataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string? program = root != null ? Path.Combine(root, profile.Executable) : null;

            return program != null && File.Exists(program) && UWStartSquare.TryRead(File.ReadAllBytes(program), out x, out y);
        }

        /// <summary>The game-text pack laid over the English strings: null without one, or when its file could not be read -
        /// the strings are the player's English then. See UWGameTextPack.</summary>
        public UWGameTextPack? GameText { get; private set; }

        /// <summary>The pack's file as asked for (null: none), so a cache of the data knows the language.</summary>
        public string? GameTextFile { get; private set; }

        private readonly Dictionary<string, UWCutscene?> _cutscenes = new Dictionary<string, UWCutscene?>();

        /// <summary>
        /// Reads every file of the data folder that does not depend on a save game, for the game of profile, which must be
        /// named. With a game-text pack (gameTextFile, Languages/&lt;code&gt;.strings.tsv) its texts are laid over the
        /// English strings at once, before anything reads them.
        ///
        /// THE SECOND GAME'S readers differ in the files they take from the game: the textures (T64.TR, its .GR names, the
        /// BYT.ARK screens), the weapon pictures (WEAP.DAT, WEAP.GR), the conversations (CNV.ARK through UWArk), the terrain
        /// (a word per texture), the sound (SOUNDS.DAT's eight-byte entries, the VOC effects, UWR/UWA music), the weapon
        /// palettes (WEAP.CM) - and its creature art is CritterArtUw2. The rest reads the same layouts in both games.
        /// </summary>
        public UWGameData(string path, string? gameTextFile, IUWGameProfile profile)
        {
            Profile = profile ?? throw new System.ArgumentNullException(nameof(profile), "name the game whose data this is");
            DataPath = path;
            GameTextFile = gameTextFile;

            UWGame game = Profile.Game;

            Palettes = new UWPalettes(path);
            LightLevels = new UWLightLevels(path);
            Textures = new UWTextures(path, Palettes, game);
            PowerGem = new UWPowerGem(Textures);
            Flasks = new UWFlasks(Textures);
            WeaponAnimations = new UWWeaponAnimations(path, Textures.GetTexturesByType(UWTexture.TextureTypes.WEAPONS), game);
            Wearables = new UWWearables(Textures, WeaponAnimations.Black);
            Cursors = new UWCursors(Textures.GetTexturesByType(UWTexture.TextureTypes.CURSORS));
            ObjectProperties = new UWObjectProperties(path);
            CommonObjectProperties = new UWCommonObjectProperties(path);
            ObjectClassProperties = new UWObjectClassProperties(path);
            ObjectFactory = new UWObjectFactory(CommonObjectProperties, Textures);
            ContainerCapacity = new UWContainerCapacity(ObjectClassProperties, CommonObjectProperties, Profile.Inventory);
            CritterAnimations = new UWCritterAnimations(path);
            CritterArtUw2 = game == UWGame.Uw2 ? new UWCritterArtUw2(path) : null;
            Conversations = new UWConversations(path, game);
            TrainersUw2 = new UWTrainersUw2(Conversations);
            Terrain = new UWTerrain(path, game);
            Fonts = new UWFonts(path);
            Textures.Words = new UWPictureWords(Fonts, game);
            ObjectCombining = new UWObjectCombining(path);
            TransparencyTables = new UWTransparencyTables(path, game);
            Shades = new UWShades(path);
            MiscDataFiles = new UWMiscDataFiles(path, game);
            Strings = new UWStrings(File.ReadAllBytes(Path.Combine(path, "STRINGS.PAK")));
            Texts = new UWGameTexts(Strings, Profile);

            if (!string.IsNullOrEmpty(gameTextFile))
                GameText = UWGameTextPack.Load(gameTextFile, Strings);

            // The pack's language's grammar, by the code of its file name (Languages/de.strings.tsv the German).
            if (gameTextFile != null && GameText != null)
                Texts.Grammar = UWGrammar.For(UWGrammar.CodeOfPackFile(gameTextFile));
        }

        /// <summary>
        /// ANOTHER LANGUAGE WHILE THE GAME RUNS: the player's English strings read anew from STRINGS.PAK, the pack
        /// (gameTextFile, null for none) laid over them, the grammar chosen again - exactly what a fresh load with that pack
        /// gives (the self-check GameTextSwitch compares it). The strings change IN PLACE: the same UWStrings and the same
        /// block lists, refilled, so whoever holds them (a conversation's string block, a character creation, the spawner)
        /// reads the new language from then on. Returns the pack laid over (null without one, or when its file could not be
        /// read: English then); false and nothing changed when STRINGS.PAK itself cannot be read.
        /// </summary>
        public bool UseGameText(string gameTextFile, out UWGameTextPack? pack)
        {
            pack = null;

            UWStrings fresh;

            try
            {
                fresh = new UWStrings(File.ReadAllBytes(Path.Combine(DataPath, "STRINGS.PAK")));
            }
            catch (System.Exception)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(gameTextFile))
                pack = UWGameTextPack.Load(gameTextFile, fresh);

            foreach (KeyValuePair<int, UWStringBlock> pair in fresh.Blocks)
            {
                if (Strings.Blocks.TryGetValue(pair.Key, out UWStringBlock block))
                {
                    block.Strings.Clear();
                    block.Strings.AddRange(pair.Value.Strings);
                }
                else
                {
                    Strings.Blocks[pair.Key] = pair.Value;
                }
            }

            GameTextFile = gameTextFile;
            GameText = pack;
            Texts.Grammar = pack != null ? UWGrammar.For(UWGrammar.CodeOfPackFile(gameTextFile)) : UWGrammar.English;

            return true;
        }

        public string GetTextureDescription(int textureIndex)
        {
            return Strings.Blocks[10].Strings[textureIndex];
        }

        public string GetObjectDescription(int objectId)
        {
            return Strings.Blocks[4].Strings[objectId];
        }

        public string GetObjectLookAndQualityDescription(int objectId)
        {
            return Strings.Blocks[5].Strings[objectId];
        }

        public string GetWallTextBookDescription(int objectId)
        {
            return Strings.Blocks[3].Strings[objectId];
        }

        /// <summary>Readable inscriptions (block 8): wall writings, plaques, signs, runes, shrine
        /// texts - and from index 370 on the matching introductions ("The writing reads: ", "The
        /// plaque reads: ", ...). See UWObjectMechanics.GetWritingTextIndex/GetWritingPrefixIndex.
        /// </summary>
        public string GetReadableText(int index)
        {
            return Strings.Blocks[8].Strings[index];
        }

        /// <summary>The text of a book or scroll (block 3) - for the index see
        /// UWObjectMechanics.GetBookStringIndex. Empty means: not a text but a picture.</summary>
        public string GetBookText(int index)
        {
            if (index < 0 || !Strings.Blocks.ContainsKey(3))
                return string.Empty;

            var strings = Strings.Blocks[3].Strings;

            return index < strings.Count ? strings[index] : string.Empty;
        }

        /// <summary>General game messages (block 1) - the feedback messages not tied to a level,
        /// e.g. "The cauldron is empty." or the fountain texts. Index is the ALREADY PARSED index,
        /// i.e. the one from the string export; the project's usual +1 only applies when starting
        /// from an object id.</summary>
        public string GetGeneralMessage(int index)
        {
            return Strings.Blocks[1].Strings[index];
        }

        public const int LevelMessageBlock = 9;

        /// <summary>Level-related event messages (block 9), e.g. the texts of the a_text string
        /// traps - see UWObjectMechanics.GetTextTrapStringIndex for how the index is formed. Block
        /// 9 also contains global texts (intro sequence, special messages like "The doors are
        /// securely locked.") in the lower 64 entries, which do NOT belong to a level.</summary>
        public string GetLevelMessage(int index)
        {
            return Strings.Blocks[LevelMessageBlock].Strings[index];
        }

        /// <summary>Cutscene animation from the "cuts" folder, which lies NEXT TO "data" (i.e.
        /// C:\UW\CUTS alongside C:\UW\DATA). The result is cached because a file is needed several
        /// times (e.g. CS400.N01 for the windows of every level). If the folder is missing (with an
        /// incomplete copy of the game data it is often only in the CD image), null is returned
        /// instead of an exception.</summary>
        public UWCutscene? GetCutscene(string fileName)
        {
            UWCutscene? result;

            if (_cutscenes.TryGetValue(fileName, out result))
                return result;

            string root = Path.GetDirectoryName(DataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string path = Path.Combine(Path.Combine(root, "CUTS"), fileName);
            result = File.Exists(path) ? new UWCutscene(path) : null;
            _cutscenes[fileName] = result;

            return result;
        }
    }
}
