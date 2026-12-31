#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE THE GAME'S STRINGS ARE PIECES OF A FRAME: the strings
    /// of STRINGS.PAK that the code puts into one of the port's frames as an argument
    /// (UWTextFragment) - the anvil's outcomes and estimate, the taste, the theft, the level-up, the
    /// shrine's advance. A language may write slots into these strings ({n}, select, plural - the
    /// frame's arguments, UWMessageFormat) and, in its Languages/&lt;code&gt;.tsv, leave out of such a
    /// frame an argument its fragments name instead ("Halb geflickt hast du {1}" with the frame
    /// msg.repair.result "{0}."). Only these frames may leave an argument out (UWTextLanguageFile);
    /// `uwdump validate-tsv` checks a fragment's slots against its frame and that a frame's left-out
    /// argument is named by every fragment of it. A new call site that passes UWText.Fragment belongs
    /// in this table (the self-check MessageFormat compares them).
    ///
    /// PER GAME: the same frames take the second game's
    /// own lines, at other places of its block 1 - the anvil, the taste, the theft and the level-up (it
    /// has no shrines). Each use names its game.
    /// </summary>
    public static class UWTextFragments
    {
        /// <summary>A range of strings used as one argument of a frame.</summary>
        public sealed class Use
        {
            public int Block;

            public int First;

            public int Last;

            /// <summary>The frame's id (UWText).</summary>
            public string Frame = string.Empty;

            /// <summary>Which argument of the frame the string is.</summary>
            public int Argument;

            /// <summary>What the frame's arguments are, for the translator.</summary>
            public string Arguments = string.Empty;

            /// <summary>The game whose strings these are.</summary>
            public UWGame Game = UWGame.Uw1;
        }

        /// <summary>Every use of both games, the first game's first, each game's by block and first index: the games'
        /// text variants' (IUWTextVariant.FragmentUses).</summary>
        public static readonly Use[] Uses = All();

        private static Use[] All()
        {
            List<Use> all = new List<Use>();

            foreach (IUWGameProfile game in UWGameProfiles.All)
                all.AddRange(game.Texts.FragmentUses);

            return all.ToArray();
        }

        /// <summary>A game's uses, built from its text variant's numbers in the table's old order: the shrine (a game
        /// with shrines), the anvil's outcomes around "cannot repair", the level-up, the taste, the estimate's pieces and
        /// words, the theft.</summary>
        internal static Use[] Build(UWGame game, UWTextFacts texts)
        {
            List<Use> uses = new List<Use>();
            string estimate = "{0} 1:" + texts.RepairEstimatePrefix + ", {1} the difficulty word 1:" + texts.FirstRepairDifficultyWord + "-"
                + (texts.FirstRepairDifficultyWord + UWRepairRules.DifficultyWordCount - 1) + ", {2} 1:" + texts.RepairEstimateInfix
                + ", {3} the thing (accusative), {4} 1:" + texts.RepairEstimateSuffix;

            if (texts.ShrineAdvancedGreatlyMessage >= 0)
                uses.Add(new Use { Block = 1, First = texts.ShrineAdvancedGreatlyMessage, Last = texts.ShrineAdvancedGreatlyMessage,
                    Frame = "msg.shrine.advanced_greatly", Argument = 0, Arguments = "{0} this piece, {1} the skill" });

            if (texts.ShrineAdvancedMessage >= 0)
                uses.Add(new Use { Block = 1, First = texts.ShrineAdvancedMessage, Last = texts.ShrineAdvancedMessage, Frame = "msg.shrine.advanced",
                    Argument = 0, Arguments = "{0} this piece, {1} the skills" });

            uses.Add(new Use { Block = 1, First = texts.CannotRepairMessage - 2, Last = texts.CannotRepairMessage - 1, Frame = "msg.repair.result",
                Argument = 0, Arguments = RepairResult });
            uses.Add(new Use { Block = 1, First = texts.CannotRepairMessage + 1, Last = texts.CannotRepairMessage + 3, Frame = "msg.repair.result",
                Argument = 0, Arguments = RepairResult });
            uses.Add(new Use { Block = 1, First = texts.LevelUpMessage, Last = texts.LevelUpMessage, Frame = "msg.level_up", Argument = 0,
                Arguments = "{0} this piece, {1} the level (a blank before one digit)" });
            uses.Add(new Use { Block = 1, First = texts.FirstTasteMessage, Last = texts.FirstTasteMessage + 4, Frame = "msg.item.taste", Argument = 1,
                Arguments = "{0} the food (nominative), {1} this piece" });
            uses.Add(new Use { Block = 1, First = texts.RepairEstimatePrefix, Last = texts.RepairEstimatePrefix, Frame = "msg.repair.estimate",
                Argument = 0, Arguments = estimate });
            uses.Add(new Use { Block = 1, First = texts.RepairEstimateInfix, Last = texts.RepairEstimateInfix, Frame = "msg.repair.estimate",
                Argument = 2, Arguments = estimate });
            uses.Add(new Use { Block = 1, First = texts.RepairEstimateSuffix, Last = texts.RepairEstimateSuffix, Frame = "msg.repair.estimate",
                Argument = 4, Arguments = estimate });
            uses.Add(new Use { Block = 1, First = texts.FirstRepairDifficultyWord,
                Last = texts.FirstRepairDifficultyWord + UWRepairRules.DifficultyWordCount - 1, Frame = "msg.repair.estimate", Argument = 1, Arguments = estimate });
            uses.Add(new Use { Block = 1, First = texts.TheftMessageBase, Last = texts.TheftMessageBase + 2, Frame = "msg.item.angered", Argument = 1,
                Arguments = Angered });

            foreach (Use use in uses)
                use.Game = game;

            return uses.ToArray();
        }

        private const string RepairResult = "{0} this piece, {1} the thing (accusative)";

        private const string Angered = "{0} the creature with its indefinite article (nominative), {1} this piece";

        /// <summary>The port's words a grammar puts before or after a name (UWGrammarGeneric): their text
        /// is a fragment with {0} the name, so a language may make them agree with it
        /// ("{0,select,f{maudite}other{maudit}}"); the English has no {0} there.</summary>
        public static readonly string[] WordIds = { "grammar.word.magical", "grammar.word.cursed" };

        /// <summary>Whether an id's text is such a word.</summary>
        public static bool IsWord(string id)
        {
            return System.Array.IndexOf(WordIds, id) >= 0;
        }

        /// <summary>The use of a string of a game, or null when it is no piece of a frame.</summary>
        public static Use? Find(int block, int index, UWGame game)
        {
            IUWGameProfile? profile = UWGameProfiles.Of(game);

            if (profile == null)
                return null;

            foreach (Use use in profile.Texts.FragmentUses)
            {
                if (use.Block == block && index >= use.First && index <= use.Last)
                    return use;
            }

            return null;
        }

        /// <summary>Whether a frame takes game fragments among its arguments (in either game: the port's
        /// own texts serve both).</summary>
        public static bool TakesFragments(string frame)
        {
            foreach (Use use in Uses)
            {
                if (use.Frame == frame)
                    return true;
            }

            return false;
        }

        /// <summary>The uses of one frame in a game, in the table's order.</summary>
        public static List<Use> Of(string frame, UWGame game)
        {
            List<Use> uses = new List<Use>();
            IUWGameProfile? profile = UWGameProfiles.Of(game);

            if (profile == null)
                return uses;

            foreach (Use use in profile.Texts.FragmentUses)
            {
                if (use.Frame == frame)
                    uses.Add(use);
            }

            return uses;
        }
    }
}
