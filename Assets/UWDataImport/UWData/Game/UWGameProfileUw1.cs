#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S PROFILE: the values of UWGogInstall's image folder, program, size, hash, cache folder and
    /// save folder and of UWGameFolder's folder name, gathered here; those classes read them from here. The
    /// constants stay public so a constant elsewhere can be built from them.
    /// </summary>
    public sealed class UWGameProfileUw1 : IUWGameProfile
    {
        public const string ImageFolderName = "UW";

        public const string ExecutableName = "UW.EXE";

        /// <summary>The GOG build of UW.EXE.</summary>
        public const long ExecutableBytes = 547248;

        public const string ExecutableSha1Hex = "226fed4dba9718a7c972de5451b520fcd16546c0";

        public const string CacheFolderName = "UW1";

        public const string SaveFolderName = "UNDEROM1";

        public const string GameFolderName = "UW1";

        public UWGame Game => UWGame.Uw1;

        public string Title => "Ultima Underworld: The Stygian Abyss";

        public string ImageFolder => ImageFolderName;

        public string Executable => ExecutableName;

        public long ExecutableSize => ExecutableBytes;

        public string ExecutableSha1 => ExecutableSha1Hex;

        public string CacheFolder => CacheFolderName;

        public string SaveFolder => SaveFolderName;

        public string GameFolder => GameFolderName;

        public string GogProductId => "1207662463";

        public string EaKey => "Ultima Underworld 1 (EA)";

        public System.Collections.Generic.IReadOnlyList<string> GogFolderNames { get; } = new[] { "Ultima Underworld" };

        /// <summary>Steam's first game.</summary>
        public string SteamFolderName => "Ultima Underworld I";

        public int DocumentNumber => 1;

        public string ModId => "uw1";

        public string ModPictureFolder => "UW1";

        /// <summary>The first game's packs lie in Languages itself, where the higesho fork has them too.</summary>
        public string TextPackFolder => string.Empty;

        public bool AdoptsLegacyFiles => true;

        public bool IsPlayable => true;

        public UWArk.LayoutEnum ArchiveLayout => UWArk.LayoutEnum.Uw1;

        public UWLevArkFile LevArk => UWLevArkFile.Uw1;

        public UW3DModelLayout Models => UW3DModelLayout.Uw1;

        /// <summary>The first game's numbers are the rule set's own defaults.</summary>
        public UWRules CreateOriginalRules()
        {
            return new UWRules();
        }

        public IUWMagicVariant Magic { get; } = new UWMagicVariantUw1();

        public IUWCombatVariant Combat { get; } = new UWCombatVariantUw1();

        public IUWPlayerVariant Player { get; } = new UWPlayerVariantUw1();

        public IUWCritterVariant Critter { get; } = new UWCritterVariantUw1();

        public IUWObjectVariant Objects { get; } = new UWObjectVariantUw1();

        public IUWTrapVariant Traps { get; } = new UWTrapVariantUw1();

        public IUWTravelVariant Travel { get; } = new UWTravelVariantUw1();

        public IUWTerrainVariant Terrain { get; } = new UWTerrainVariantUw1();

        public IUWDeathVariant Death { get; } = new UWDeathVariantUw1();

        public UWEndRows End => UWEndRows.Uw1;

        public UWCommandKeys CommandKeys => UWCommandKeys.Uw1;

        public UWQuestTable QuestTable { get; } = new UWQuestTableUw1();

        public IUWMotionVariant Motion { get; } = new UWMotionVariantUw1();

        public IUWInventoryVariant Inventory { get; } = new UWInventoryVariantUw1();

        public IUWConversationVariant Conversation { get; } = new UWConversationVariantUw1();

        public IUWTextVariant Texts { get; } = new UWTextVariantUw1();

        public IUWSoundVariant Sound { get; } = new UWSoundVariantUw1();

        public IUWHandVariant Hand { get; } = new UWHandVariantUw1();

        public IUWUseVariant Use { get; } = new UWUseVariantUw1();

        public IUWSaveVariant Save { get; } = new UWSaveVariantUw1();

        public UWPlayerPolicy CreatePlayerPolicy(UWSessionPlayer player, UWPlayerHost host, DataImport data)
        {
            return new UWPlayerPolicyUw1(player, host, data);
        }

        public UWGameFacts Facts { get; } = new UWGameFacts(
            magic: UWMagicVariantUw1.Facts,
            combat: UWCombatVariantUw1.Facts,
            player: UWPlayerVariantUw1.Facts,
            critter: UWCritterVariantUw1.Facts,
            objects: UWObjectVariantUw1.Facts,
            traps: UWTrapVariantUw1.Facts,
            motion: UWMotionVariantUw1.Facts,
            travel: UWTravelVariantUw1.Facts,
            terrain: UWTerrainVariantUw1.Facts,
            death: UWDeathVariantUw1.Facts,
            inventory: UWInventoryVariantUw1.Facts,
            conversation: UWConversationVariantUw1.Facts,
            texts: UWTextVariantUw1.Facts,
            sound: UWSoundVariantUw1.Facts,
            hand: UWHandVariantUw1.Facts,
            use: UWUseVariantUw1.Facts,
            save: UWSaveVariantUw1.Facts,
            help: UWHelpFacts.Uw1);

        public IUWMusicDirector CreateMusicDirector(IUWMusicOutputPort output, IUWMusicFramePort host)
        {
            return new UWMusicDirectorUw1(output, host);
        }

        private UWConversationFunctionTable? _conversationFunctions;

        public UWTrapTable CreateTrapKinds(UWGameSession session) => session.TrapRules.CreateTrapTable();

        public UWDoActionTable CreateDoActions(UWGameSession session) => session.TrapRules.CreateDoActionTable();

        /// <summary>Built on first use, not with the profile: the table's builder reaches rule classes
        /// whose own static setup must not run while the profiles are being made.</summary>
        public UWConversationFunctionTable ConversationFunctions
        {
            get { return _conversationFunctions ?? (_conversationFunctions = UWConversationFunctionTable.CreateDefault()); }
        }
    }

    /// <summary>The games' profiles, one immutable instance each (UW2's, with the
    /// install facts only; its rules come in phase 4).</summary>
    public static class UWGameProfiles
    {
        public static readonly IUWGameProfile Uw1 = new UWGameProfileUw1();

        public static readonly IUWGameProfile Uw2 = new UWGameProfileUw2();

        /// <summary>Both games, the first first.</summary>
        public static readonly IUWGameProfile[] All = { Uw1, Uw2 };

        /// <summary>The profile of a game; null for an id without one.</summary>
        public static IUWGameProfile? Of(UWGame game)
        {
            return game == UWGame.Uw1 ? Uw1 : game == UWGame.Uw2 ? Uw2 : null;
        }

        /// <summary>The profile of a mod id ("uw1", "uw2", any case: IUWGameProfile.ModId); null for an id without one.</summary>
        public static IUWGameProfile? ByModId(string id)
        {
            foreach (IUWGameProfile game in All)
            {
                if (string.Equals(game.ModId, id, System.StringComparison.OrdinalIgnoreCase))
                    return game;
            }

            return null;
        }
    }
}
