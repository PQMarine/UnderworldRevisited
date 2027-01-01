#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S PROFILE: what the install code needs to find, check and extract it, read from GOG's
    /// game.gog - the image's folder UW2 with CRIT, CUTS, DATA, SOUND and UW2.EXE as plain files like the first game's,
    /// the GOG build of UW2.EXE by size and SHA-1, and the save folder UNDEROM2, which the image's UW2.BAT looks for
    /// ("sgfind UNDEROM2") as UW.BAT looks for UNDEROM1.
    /// </summary>
    public sealed class UWGameProfileUw2 : IUWGameProfile
    {
        public const string ImageFolderName = "UW2";

        public const string ExecutableName = "UW2.EXE";

        /// <summary>The GOG build of UW2.EXE (in game.gog of GOG's Ultima Underworld).</summary>
        public const long ExecutableBytes = 675184;

        public const string ExecutableSha1Hex = "41a23de0fa85c375920ae5d0dbd2ec5f4657c758";

        public const string CacheFolderName = "UW2";

        public const string SaveFolderName = "UNDEROM2";

        public const string GameFolderName = "UW2";

        /// <summary>
        /// WHERE A NEW GAME STARTS (UW2 plan phase 2 step 2): level 1, the middle of tile 0x13/0x30 at
        /// its floor's height, facing north. The main menu's new game loads level 1 and calls
        /// player_setup(0x13, 0x30, -1) (Underworld Exhumed uw2 ui/MAINMENU.C:200-203); player_setup
        /// puts the player at (x &lt;&lt; 8) + 0x80 and the floor's height (motion/PHYSICS.C:496);
        /// init_player and create_player set level 1 and heading 0 (game/PLAYER.C:135, game/CHARGEN.C:127).
        /// </summary>
        public const int NewGameLevel = 1;

        public const int NewGameTileX = 0x13;

        public const int NewGameTileY = 0x30;

        public const int NewGameHeading = 0;

        public UWGame Game => UWGame.Uw2;

        public string Title => "Ultima Underworld II: Labyrinth of Worlds";

        public string ImageFolder => ImageFolderName;

        public string Executable => ExecutableName;

        public long ExecutableSize => ExecutableBytes;

        public string ExecutableSha1 => ExecutableSha1Hex;

        public string CacheFolder => CacheFolderName;

        public string SaveFolder => SaveFolderName;

        public string GameFolder => GameFolderName;

        public string GogProductId => "1207662473";

        public string EaKey => "Ultima Underworld 2 (EA)";

        /// <summary>GOG's second product, under both names its installers have used.</summary>
        public System.Collections.Generic.IReadOnlyList<string> GogFolderNames { get; } = new[] { "Ultima Underworld 2", "Ultima Underworld II" };

        /// <summary>Steam's second game, named as GOG's.</summary>
        public string SteamFolderName => "Ultima Underworld II";

        public int DocumentNumber => 2;

        public string ModId => "uw2";

        public string ModPictureFolder => "UW2";

        /// <summary>A folder of the game's own under Languages.</summary>
        public string TextPackFolder => "UW2";

        public bool AdoptsLegacyFiles => false;

        /// <summary>No: where its start fails, its main menu screen stands alone (UWScreensUw2).</summary>
        public bool IsPlayable => false;

        public UWArk.LayoutEnum ArchiveLayout => UWArk.LayoutEnum.Uw2;

        public UWLevArkFile LevArk => UWLevArkFile.Uw2;

        public UW3DModelLayout Models => UW3DModelLayout.Uw2;

        /// <summary>
        /// THE SECOND GAME'S RULE SET: the rule set's own defaults, which are the first game's numbers, with the second game's
        /// motion (Docs/UW2-PLAN.md lists the domains held to the second game's). The motion - its shares out of 20, the turn,
        /// the view's follow and the falls are its variant's (UWMotionVariantUw2); the base speeds, the turn step, the jump
        /// and the fall's Acrobat check (2, 30, above 3) are the same numbers in both games (uw2 motion/PHYSICS.C:604-610,
        /// newFPS), so the defaults hold.
        /// </summary>
        public UWRules CreateOriginalRules()
        {
            UWRules rules = new UWRules();

            // A skill point every 1500 (SKILLCHK.C:81), the first game's 3000.
            rules.Experience.PerSkillPoint = SkillPointExperience;

            // Eating heals food_heal / 6 (SKILLS.C:592), an interrupted night takes 0x18 off the fatigue (:493).
            rules.Vitals.Meal.BlocksPerPoint = MealHealBlocksPerPoint;
            rules.Sleep.Relief.InterruptedFatigue = InterruptedFatigueRelief;

            // Judy is the first game's; nobody here yet.
            rules.Story.UnpushableNpcs = new int[0];

            // Casting against three times the circle, no bonus (RUNES.C:238), and the pause's base (RUNES.C:246).
            rules.Magic.CastingCheck.Bonus = 0;
            rules.Magic.CastingCheck.PerCircle = CastingPerCircle;
            rules.Magic.CastDelay.Base = CastDelayBase;

            // get_skill's extra point rolls in skill_rng's ranges, Strength 25, Dexterity 30, Intelligence 15
            // (SKILLS.C:149; the first game's 25, 40, 10).
            rules.Experience.SkillRaise.ChanceRange = (int[])SkillRaiseRanges.Clone();

            return rules;
        }

        private const int SkillPointExperience = 1500;

        /// <summary>skill_rng: the extra point's roll range by governing attribute (Strength, Dexterity, Intelligence).</summary>
        public static readonly int[] SkillRaiseRanges = { 25, 30, 15 };

        private const int CastingPerCircle = 3;

        private const int CastDelayBase = 0x80;

        private const int MealHealBlocksPerPoint = 6;

        private const int InterruptedFatigueRelief = 0x18;

        public IUWMagicVariant Magic { get; } = new UWMagicVariantUw2();

        public IUWCombatVariant Combat { get; } = new UWCombatVariantUw2();

        public IUWPlayerVariant Player { get; } = new UWPlayerVariantUw2();

        public IUWCritterVariant Critter { get; } = new UWCritterVariantUw2();

        public IUWObjectVariant Objects { get; } = new UWObjectVariantUw2();

        public IUWTrapVariant Traps { get; } = new UWTrapVariantUw2();

        public IUWTravelVariant Travel { get; } = new UWTravelVariantUw2();

        public IUWTerrainVariant Terrain { get; } = new UWTerrainVariantUw2();

        public IUWDeathVariant Death { get; } = new UWDeathVariantUw2();

        public UWEndRows End => UWEndRows.Uw2;

        public UWCommandKeys CommandKeys => UWCommandKeys.Uw2;

        public UWQuestTable QuestTable { get; } = new UWQuestTableUw2();

        public IUWMotionVariant Motion { get; } = new UWMotionVariantUw2();

        public IUWInventoryVariant Inventory { get; } = new UWInventoryVariantUw2();

        public IUWConversationVariant Conversation { get; } = new UWConversationVariantUw2();

        public IUWTextVariant Texts { get; } = new UWTextVariantUw2();

        public IUWSoundVariant Sound { get; } = new UWSoundVariantUw2();

        public IUWHandVariant Hand { get; } = new UWHandVariantUw2();

        public IUWUseVariant Use { get; } = new UWUseVariantUw2();

        public IUWSaveVariant Save { get; } = new UWSaveVariantUw2();

        public UWPlayerPolicy CreatePlayerPolicy(UWSessionPlayer player, UWPlayerHost host, DataImport data)
        {
            return new UWPlayerPolicyUw2(player, host, data,
                player.Record.FileUw2 ?? throw new System.InvalidOperationException("the second game's player needs his record"));
        }

        public UWGameFacts Facts { get; } = new UWGameFacts(
            magic: UWMagicVariantUw2.Facts,
            combat: UWCombatVariantUw2.Facts,
            player: UWPlayerVariantUw2.Facts,
            critter: UWCritterVariantUw2.Facts,
            objects: UWObjectVariantUw2.Facts,
            traps: UWTrapVariantUw2.Facts,
            motion: UWMotionVariantUw2.Facts,
            travel: UWTravelVariantUw2.Facts,
            terrain: UWTerrainVariantUw2.Facts,
            death: UWDeathVariantUw2.Facts,
            inventory: UWInventoryVariantUw2.Facts,
            conversation: UWConversationVariantUw2.Facts,
            texts: UWTextVariantUw2.Facts,
            sound: UWSoundVariantUw2.Facts,
            hand: UWHandVariantUw2.Facts,
            use: UWUseVariantUw2.Facts,
            save: UWSaveVariantUw2.Facts,
            help: UWHelpFacts.Uw2);

        public IUWMusicDirector CreateMusicDirector(IUWMusicOutputPort output, IUWMusicFramePort host)
        {
            return new UWMusicDirectorUw2(output, host);
        }

        /// <summary>The second game's trap kinds and hack traps (UWTrapRulesUw2).</summary>
        public UWTrapTable CreateTrapKinds(UWGameSession session) => session.TrapRulesUw2.CreateTrapTable();

        public UWDoActionTable CreateDoActions(UWGameSession session) => session.TrapRulesUw2.CreateDoActionTable();

        private UWConversationFunctionTable? _conversationFunctions;

        public UWConversationFunctionTable ConversationFunctions
        {
            get { return _conversationFunctions ?? (_conversationFunctions = UWConversationFunctionTable.CreateUw2()); }
        }
    }
}
