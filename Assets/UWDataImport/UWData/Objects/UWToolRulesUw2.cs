#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CLASS 0x12 THINGS: UseMagic, UseOilOn and UseRockHammerOn (uw2
    /// obj/USEITEMS.C:934, :382, :1002) and the fountain, with the second game's own lines. What needs the engine - the
    /// pointer, the pieces in the world, the notes - is UWToolUseUw2's; the rules are here.
    ///
    ///   - LEECHES from the pack: "The leeches remove the poison as well as some of your skin and blood." only when poisoned
    ///     (0xEF), the poison gone, backfire(2): 2d8, never below 3 hit points; then used up.
    ///   - THE OIL FLASK and THE ROCK HAMMER ask for a target; their rules are both games' (UWToolRules,
    ///     with this game's lines and ways in UWToolRows.Uw2).
    ///   - THE FOUNTAIN in the world: quality 0 "The fountain is dry." (0x93); else its spell, if it carries one, with
    ///     "The waters of the fountain renew your strength." (0x108) for class 4, else "The water refreshes you." (0xFC).
    ///     None of the shipped fountains carries a spell (all twelve: quantity 1, no enchantment).
    /// </summary>
    public sealed class UWToolRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ToolRulesUw2).</summary>
        public UWToolRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        public const int Mandolin = 0x123;

        public const int Flute = 0x124;

        public const int Leeches = 0x125;

        public const int RockHammer = 0x128;

        public const int FishingPole = 0x12B;

        public const int OilFlask = 0x12D;

        public const int Fountain = 0x12E;

        /// <summary>The fountain's spell that renews strength: class 4.</summary>
        private const int StrengthClass = 4;

        /// <summary>backfire(ThePlayer, 2): two eight-sided dice.</summary>
        public const int LeechDice = 2;

        // The game's lines; our block counts one higher.
        public const int LeechesString = 0xEF + 1;

        public const int NoEffectString = 0x92 + 1;

        public const int FountainDryString = 0x93 + 1;

        public const int FountainStrengthString = 0x108 + 1;

        public const int FountainRefreshString = 0xFC + 1;

        public const int InstrumentStartString = 0x109 + 1;

        public const int InstrumentEndString = 0x10A + 1;

        /// <summary>go_fish's lines: caught, no luck, not there, got away.</summary>
        public const int FishCaughtString = 0x70 + 1;

        public const int FishNoLuckString = 0x71 + 1;

        public const int FishNotThereString = 0x72 + 1;

        public const int FishGetsAwayString = 0x73 + 1;

        // ------------------------------------------------- UseUnique (uw2 obj/USEITEMS.C:673)

        /// <summary>The stoppered bottle: "You are unable to remove the stopper." (0x8D).</summary>
        public const int StopperedBottle = 0x116;

        public const int StopperString = 0x8D + 1;

        /// <summary>The horn: "your lungs fail you" (0x161) before the djinn's X clock reaches 6, else the instrument with
        /// patch 2 (0x5C) and "the horn's power does not seem to be at its fullest" (0x162).</summary>
        public const int Horn = 0x111;

        public const int HornFailsString = 0x161 + 1;

        public const int HornPlayedString = 0x162 + 1;

        /// <summary>play_instrument(2): the third patch.</summary>
        public const int HornInstrument = 2;

        private const int HornDjinnStage = 6;

        /// <summary>The key gems 0x118-0x11F ask for a target (UseThing, UseKeyGem).</summary>
        public const int FirstKeyGem = 0x118;

        public const int LastKeyGem = 0x11F;

        private const int LargeBlackrockGem = 0x168;

        private const int GemsXClock = 2;

        private const int CastleXClock = 1;

        /// <summary>The fourth gem moves the castle plot on.</summary>
        private const int CastleGem = 4;

        public const int KeyGemFusesString = 0x152 + 1;

        public const int KeyGemInertString = 0x15B + 1;

        /// <summary>do_sfx and play_effect_here's sounds: 0x12 the fusing, 0x2A after it, 0x2C once all eight are used.</summary>
        public const int KeyGemSound = 0x12;

        public const int KeyGemAfterSound = 0x2A;

        public const int KeyGemAllSound = 0x2C;

        /// <summary>What the fusing's sounds add to their own volume: 0x28 for 0x12, 0x14 for 0x2A and 0x2C
        /// (USEITEMS.C:134-138).</summary>
        public const int KeyGemSoundVolume = 0x28;

        public const int KeyGemAfterSoundVolume = 0x14;

        public static bool IsKeyGem(int id) => id >= FirstKeyGem && id <= LastKeyGem;

        /// <summary>The first key (0x100); the lock (ITEM_LOCK) ends the range.</summary>
        private const int FirstKeysId = 0x100;

        /// <summary>A key or a lockpick, the things UseKey sends to a lock (0x100 to 0x10E).</summary>
        public static bool IsKeyOrLockpick(UWObject item)
        {
            return item.ID >= FirstKeysId && item.ID < UWObjectMechanics.LockObjectId;
        }

        // ------------------------------------------------- UseUtil (uw2 obj/USEITEMS.C:1055)

        /// <summary>The skulls and bones UseUtil asks a target for, from the pack only (UseBonesOn).</summary>
        public const int FirstBones = 0xC2;

        public const int LastBones = 0xC6;

        /// <summary>The anvil and the pole ask a target from the pack and in the world (UseAnvilOn, UsePoleOn).</summary>
        public const int Anvil = 0xD7;

        public const int Pole = 0xD8;

        /// <summary>UseBonesOn's resting place.</summary>
        public const int Gravestone = 0x165;

        /// <summary>"You thoughtfully give the bones a final resting place." (0x94); else NoEffectString.</summary>
        public const int BonesRestString = 0x94 + 1;

        /// <summary>"Using the pole you trigger the switch." (0xAB) and "The pole cannot be used on that." (0xAC).</summary>
        public const int PoleTriggersString = 0xAB + 1;

        public const int PoleCannotString = 0xAC + 1;

        /// <summary>CLASS_SWITCH, 0x170-0x17F: what UsePoleOn works.</summary>
        private const int SwitchClassMask = 0x1F0;

        private const int SwitchClassBase = 0x170;

        public static bool IsBones(int id) => id >= FirstBones && id <= LastBones;

        public static bool IsSwitch(int id) => (id & SwitchClassMask) == SwitchClassBase;

        /// <summary>UseBonesOn: on a gravestone the line and the bones are used up (using_punt), else "It seems to have no
        /// effect.". Returns the line; usedUp says whether the bones go.</summary>
        public static int BonesOn(int targetId, out bool usedUp)
        {
            usedUp = targetId == Gravestone;

            return usedUp ? BonesRestString : NoEffectString;
        }

        /// <summary>Whether the horn plays: the djinn's X clock at 6 or more.</summary>
        public bool HornSounds(UWPlayerRecordUw2 file) => file != null && file.XClock(UWPlayerRecordUw2.DjinnClock) >= HornDjinnStage;

        /// <summary>What UseKeyGem did: its lines (our numbering), whether the key gem is used up, whether all eight are used now.</summary>
        public struct KeyGemResult
        {
            public List<int> Lines;

            public bool Fused;

            public bool AllUsed;

            /// <summary>do_sfx(4, gems before &lt;&lt; 2): the tremor's rounds, set_effect(0x40, arg &lt;&lt; 1) - 0 for the first gem,
            /// which still shakes one round at full strength (tremEfflen counts down from 0 to 255).</summary>
            public int ShakeRounds;
        }

        /// <summary>
        /// UseKeyGem (uw2 obj/USEITEMS.C:113): a key gem whose owner field is set (treated by Nystul) on the large blackrock
        /// gem in the world fuses: gem 4 moves the castle X clock on, 0x152, the gems' X clock up and its line (0x152 + the new
        /// count), the gem's bit in QB_GEMS_USED (gems 6 and 7 swap bits) and vars[6] the facet it shows; the key gem is used up.
        /// Anything else: "The key gem remains inert in your hand." (0x15B).
        /// </summary>
        public KeyGemResult UseKeyGem(UWObject keyGem, int targetId, bool carried, UWPlayerRecordUw2? file)
        {
            KeyGemResult result = new KeyGemResult { Lines = new List<int>() };

            if (file == null || carried || targetId != LargeBlackrockGem || keyGem.Owner == 0)
            {
                result.Lines.Add(KeyGemInertString);

                return result;
            }

            int gem = (keyGem.ID & 0xF) - 7;

            if (gem == CastleGem)
                file.SetXClock(CastleXClock, file.XClock(CastleXClock) + 1);

            int before = file.XClock(GemsXClock);

            result.ShakeRounds = (((before << 2) & 0xFF) << 1) & 0xFF;
            result.Lines.Add(KeyGemFusesString);

            int count = before + 1;

            file.SetXClock(GemsXClock, count);
            result.Lines.Add(KeyGemFusesString + count);

            if ((gem & 6) == 6)
                gem = 13 - gem;

            int used = file.GetNumbered(UWTrapRulesUw2.FirstQuestByte + UWTrapRulesUw2.GemsUsedQuestByte) | (1 << (gem - 1));

            file.SetNumbered(UWTrapRulesUw2.FirstQuestByte + UWTrapRulesUw2.GemsUsedQuestByte, used & 0xFF);
            file.SetNumbered(UWTrapRulesUw2.GemFacetVariable, gem - 1);

            result.Fused = true;
            result.AllUsed = (used & 0xFF) == 0xFF;

            return result;
        }

        /// <summary>An animation object of class 9 stands over a fountain and uses it (UseObj's MAJOR_ANIMOBJ case).</summary>
        public static bool IsFountainAnimation(int id) => (id & 0x1C0) == 0x1C0 && (id & 0xF) == 9;

        /// <summary>The fountain's line, and its spell to cast (major -1 and false for none).</summary>
        public int FountainLine(UWObject fountain, out bool spell, out int major, out int effect)
        {
            spell = false;
            major = -1;
            effect = 0;

            if (fountain.Quality == 0)
                return FountainDryString;

            if (!_session.ObjectMechanics.TryDecodeSpell(fountain, false, out _, out major, out effect, out bool _))
                return FountainRefreshString;

            spell = true;

            return major == StrengthClass ? FountainStrengthString : FountainRefreshString;
        }
    }
}
