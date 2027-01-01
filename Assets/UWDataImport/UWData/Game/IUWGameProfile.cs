#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE GAME'S PROFILE: what is one
    /// game's own and not a rule - its name, where it lies in GOG's game.gog, the program that
    /// identifies its build, the folders it uses. The game data is built for one profile
    /// (UWGameData.Profile) and the session reaches it as UWGameSession.Game. The profile also hands
    /// out the formats, the rule variants, the registrations and the screens.
    /// Profiles are immutable; one instance per game (UWGameProfiles).
    /// </summary>
    public interface IUWGameProfile
    {
        /// <summary>Which game.</summary>
        UWGame Game { get; }

        /// <summary>The game's title as players know it.</summary>
        string Title { get; }

        /// <summary>The game's folder in GOG's game.gog image ("UW" for the first game).</summary>
        string ImageFolder { get; }

        /// <summary>The game's program in that folder, which tells the supported build.</summary>
        string Executable { get; }

        /// <summary>The size and SHA-1 of the supported program (the GOG build).</summary>
        long ExecutableSize { get; }

        string ExecutableSha1 { get; }

        /// <summary>The folder the game's files are extracted into, under the extraction cache.</summary>
        string CacheFolder { get; }

        /// <summary>The installation's folder holding the game's save games (SAVE1 to SAVE4).</summary>
        string SaveFolder { get; }

        /// <summary>The game's own folder beside settings.json (UWGameFolder: rules.json, the music
        /// recordings).</summary>
        string GameFolder { get; }

        // INSTALL FACTS: where the stores put the game and what the port's
        // own folders and files call it.

        /// <summary>GOG's product id of the game: HKLM\SOFTWARE\(WOW6432Node\)GOG.com\Games\&lt;id&gt;, value "path", is
        /// its installation (UWInstallRegistry).</summary>
        string GogProductId { get; }

        /// <summary>The EA app's key of the game under HKLM\SOFTWARE\(WOW6432Node\)Electronic Arts, value "Install Dir"
        /// (UWInstallRegistry).</summary>
        string EaKey { get; }

        /// <summary>The names of the game's own GOG product folder, the usual first: UWGogInstall's candidate folders are
        /// built from the first game's, and the saves of one game are looked for beside the other's installation under
        /// these names and the Steam folders.</summary>
        System.Collections.Generic.IReadOnlyList<string> GogFolderNames { get; }

        /// <summary>The game's folder under a Steam library's steamapps/common (UWGogInstall.SteamGameFolder).</summary>
        string SteamFolderName { get; }

        /// <summary>The game's number in the names of its documents, 1 or 2 (UWGameDocuments.Classify and Find).</summary>
        int DocumentNumber { get; }

        /// <summary>The game's id in the mod catalog and in a .uwmod package's manifest, "uw1" or "uw2" (UWMods,
        /// UWModGameFiles; UWGameProfiles.ByModId).</summary>
        string ModId { get; }

        /// <summary>The game's folder under a mod's pictures, "UW1" or "UW2" (UWPictureExtensions.GameFolder).</summary>
        string ModPictureFolder { get; }

        /// <summary>The game's folder of its translation packs under Languages: empty for the first game, whose packs are
        /// Languages/&lt;code&gt;.strings.tsv, "UW2" for the second (UWGameTextPack.FolderOf).</summary>
        string TextPackFolder { get; }

        /// <summary>Whether the game's folder takes over a file an earlier version kept beside settings.json: the first
        /// game's only, from before the games had folders of their own (UWGameFolder.AdoptLegacyFile).</summary>
        bool AdoptsLegacyFiles { get; }

        /// <summary>What the scene's start does when this game could not be started (UWSceneStart): yes, the first game's,
        /// and the setup screen asks for the game data; no, the second's, and its main menu screen stands alone, or the
        /// first game starts instead where that cannot be read either. Both games are started and played the same.</summary>
        bool IsPlayable { get; }

        /// <summary>The layout of the game's archives, LEV.ARK and CNV.ARK among them (UWArk; phase 1
        /// step 1).</summary>
        UWArk.LayoutEnum ArchiveLayout { get; }

        /// <summary>The game's LEV.ARK: its blocks, levels and block lengths (UWLevArkFile; phase 1 step 2).</summary>
        UWLevArkFile LevArk { get; }

        /// <summary>Where the game's program keeps its 3D models (UW3DModelLayout; phase 1 step 5).</summary>
        UW3DModelLayout Models { get; }

        /// <summary>A new rule set with the game's original numbers (a number that differs
        /// between the games is data, each game's default here).</summary>
        UWRules CreateOriginalRules();

        /// <summary>The steps of magic where the games part (IUWMagicVariant).</summary>
        IUWMagicVariant Magic { get; }

        /// <summary>The steps of combat where the games part (IUWCombatVariant).</summary>
        IUWCombatVariant Combat { get; }

        /// <summary>The steps of the player's rules where the games part (IUWPlayerVariant).</summary>
        IUWPlayerVariant Player { get; }

        /// <summary>The steps of the creatures' rules where the games part (IUWCritterVariant).</summary>
        IUWCritterVariant Critter { get; }

        /// <summary>The steps of the items' rules where the games part (IUWObjectVariant).</summary>
        IUWObjectVariant Objects { get; }

        /// <summary>The steps of the traps' rules where the games part (IUWTrapVariant).</summary>
        IUWTrapVariant Traps { get; }

        /// <summary>The steps of the motion rules where the games part (IUWMotionVariant).</summary>
        IUWMotionVariant Motion { get; }

        /// <summary>The steps of the level travel where the games part (IUWTravelVariant).</summary>
        IUWTravelVariant Travel { get; }

        /// <summary>The steps of the ground under the player where the games part (IUWTerrainVariant).</summary>
        IUWTerrainVariant Terrain { get; }

        /// <summary>The steps of player_is_dead where the games part (IUWDeathVariant).</summary>
        IUWDeathVariant Death { get; }

        /// <summary>The end's rows where the games part (UWEndRows).</summary>
        UWEndRows End { get; }

        /// <summary>The command icons' function keys, F1 to F6 (UWCommandKeys).</summary>
        UWCommandKeys CommandKeys { get; }

        /// <summary>The quest log's entries (UWQuestTable).</summary>
        UWQuestTable QuestTable { get; }

        /// <summary>The steps of the inventory where the games part (IUWInventoryVariant).</summary>
        IUWInventoryVariant Inventory { get; }

        /// <summary>The steps of the conversation rules where the games part (IUWConversationVariant).</summary>
        IUWConversationVariant Conversation { get; }

        /// <summary>The game's numbers of the sentences the shared rules print, and its pieces of a frame (IUWTextVariant).</summary>
        IUWTextVariant Texts { get; }

        /// <summary>The steps of the sound where the games part (IUWSoundVariant).</summary>
        IUWSoundVariant Sound { get; }

        /// <summary>The steps of taking and putting down where the games part (IUWHandVariant).</summary>
        IUWHandVariant Hand { get; }

        /// <summary>The steps of a use in the world where the games part (IUWUseVariant).</summary>
        IUWUseVariant Use { get; }

        /// <summary>The game's constant facts by area (UWGameFacts); the variants above keep the behaviour.</summary>
        UWGameFacts Facts { get; }

        /// <summary>The game's own part of a load and a save (IUWSaveVariant).</summary>
        IUWSaveVariant Save { get; }

        /// <summary>The game's player policy for the session's player on its host (the second game's over the player's
        /// record, which the caller has checked).</summary>
        UWPlayerPolicy CreatePlayerPolicy(UWSessionPlayer player, UWPlayerHost host, DataImport data);

        /// <summary>A new music director of the game on the player of the pieces and the engine side's look at the game
        /// (IUWMusicDirector).</summary>
        IUWMusicDirector CreateMusicDirector(IUWMusicOutputPort output, IUWMusicFramePort host);

        /// <summary>The game's trap kinds by id (UseTrap's switch), sealed: a new table whose handlers are the session's own
        /// rules. The session keeps it (UWGameSession.TrapKinds); the profile outlives every session and must not.</summary>
        UWTrapTable CreateTrapKinds(UWGameSession session);

        /// <summary>The game's a_do actions by quality (do_trap_hack), sealed: a new table for the session, as
        /// CreateTrapKinds.</summary>
        UWDoActionTable CreateDoActions(UWGameSession session);

        /// <summary>The game's conversation functions by import name, sealed and built once per profile
        /// - a static of UWConversationSession.</summary>
        UWConversationFunctionTable ConversationFunctions { get; }
    }
}
