#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The shrine - here experience turns into a better skill (reference:
    /// objects/shrine.cs). The mantra is asked for by the session's use (UWSessionUse.AskMantra).
    ///
    /// ONE CHANTS A MANTRA. The twenty-six mantras are in string block 2 from entry
    /// 52; the first twenty each belong to one skill, in save game order
    /// (zero attack, one defence, then the eighteen named ones). The last six are
    /// special cases: three raise a RANDOM PICK from a group, two belong to
    /// quests, one is unused.
    ///
    /// A SKILL POINT IS ALWAYS SPENT, but only if something actually happened -
    /// whoever is already at the cap gets "You cannot advance any further in that skill." and
    /// keeps the point.
    ///
    /// "Chant the mantra: " is, like a few other sentences, not in STRINGS.PAK but in
    /// UW.EXE (found in the game image).
    /// </summary>
    public sealed class UWShrineRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ShrineRules).</summary>
        public UWShrineRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Object number of the shrine.</summary>
        public const int ShrineObjectId = 343;

        /// <summary>String block 2: the mantra list starts here.</summary>
        private const int FirstMantraString = 52;

        /// <summary>This many mantras exist.</summary>
        public const int MantraCount = 26;

        /// <summary>From here on they are not skill mantras.</summary>
        public const int FirstSpecialMantra = 20;

        /// <summary>INSAHN - it says where the Cup of Wonder is (case 0 of the switch at
        /// ChantMantraAtShrine_ovr143_48D label 581, 393681-393700).</summary>
        public const int CupOfWonderMantra = 20;

        /// <summary>FANLO - it hands over the Key of Truth (case 1, label 5F0).</summary>
        public const int KeyOfTruthMantra = 21;

        /// <summary>NO - it writes an EMPTY line and does nothing else (case 2, label 631:
        /// block 1 string 0x1F, which is our 32 and has no text).</summary>
        public const int EmptyMantra = 22;

        /// <summary>The event (UWQuestNotes.KindEnum.Event) that a shrine has answered the mantra that tells of the Cup of Wonder.
        /// The number stands in the saves' UWR.json.</summary>
        public const int CupMantraEvent = 2;

        /// <summary>Where the Cup of Wonder lies, handed to the direction routine as fixed
        /// numbers (label 5AA pushes 4, 3, 0x2D, 0x18) - UWQuestPlaces and UWLevelIds hold them.
        /// The level is ONE-BASED here, as the host's DungeonLevel is.</summary>
        public const int CupTileX = UWQuestPlaces.CupTileX;

        public const int CupTileY = UWQuestPlaces.CupTileY;

        public const int CupLevel = UWLevelIds.CupOfWonder + 1;

        /// <summary>Within this many tiles, counted as the two distances added up, no direction
        /// is named any more - then it is only "very near"
        /// (GetDetectedCreatureDirections_ovr154_11B label 160).</summary>
        public const int CupNearDistance = 4;

        /// <summary>The Key of Truth, spawned into the hand (label 601 pushes 0xE1). String
        /// block 4 entry 226 names it, and the object id is one lower.</summary>
        public const int KeyOfTruthObjectId = UWObjectIds.KeyOfTruth;

        /// <summary>String block 1: "The Cup of Wonder is " (UW's 0x24).</summary>
        private const int CupPrefixMessage = 36;

        /// <summary>String block 1: the eight directions from "to the North" on, in the order
        /// GetCardinal_ovr154_7C numbers them.</summary>
        private const int FirstDirectionMessage = UWStringIds.FirstDirectionMessage;

        /// <summary>String block 1: the level phrases. The index is this plus the player's
        /// level minus the target's (label 1A1: 0x33 plus the difference), so "above you" one
        /// level down and "underneath you" one level up.</summary>
        private const int LevelPhraseMessage = 52;

        /// <summary>String block 1: the empty line the mantra NO writes.</summary>
        private const int EmptyLineMessage = 32;

        /// <summary>Words that are not in STRINGS.PAK but in UW.EXE, like the prompt - UWText ids:
        /// INSAHN's joints between the pieces of block 1.</summary>
        public static string AndText => UWText.T("msg.shrine.cup_and");

        public static string VeryNearText => UWText.T("msg.shrine.cup_very_near");

        public static string EndText => UWText.T("msg.shrine.cup_end");

        // Numbers in string block 1, in OUR numbering.
        private const int NotReadyMessage = 25;

        private const int NotAMantraMessage = 26;

        private const int KnowledgeFillsYouMessage = 27;

        private const int NoFurtherAdvanceMessage = 28;

        private const int AdvancedGreatlyMessage = 29;

        private const int AdvancedMessage = 30;

        private const int NoSkillImprovedMessage = 31;

        /// <summary>What is entered at the shrine - the wording comes from UW.EXE (msg.shrine.prompt).
        /// </summary>
        public static string Prompt => UWText.T("msg.shrine.prompt");

        /// <summary>
        /// What the two QUEST MANTRAS need beyond the skills: where the player stands and on which
        /// level (the world), which of the two bits of PLAYER.DAT 0x60 are already set (UWStoryFlags:
        /// 0x60 bit 7, the Cup of Wonder found - once found the mantra says nothing, label 59D; bit
        /// 6, the Key of Truth given - handed over once, label 5F4, set at label 621), and a hand to
        /// put the key in (IUWWorldObjects.GiveToHand). Without a world the two mantras do nothing.
        ///
        /// THE PLAYER'S TILE, 0/0 without one (the avatar's FloorSpot). The level is one-based, as PLAYER.DAT 0x5C keeps it
        /// and as the level phrases
        /// are counted - the shrine's convention of the four (IUWWorld.LevelIndex).
        /// </summary>
        private UWTilePos PlayerTile(IUWPlayerAvatar player)
        {
            UWSpot spot = player.FloorSpot;

            return spot.IsOnMap ? spot.Tile : new UWTilePos(0, 0);
        }

        /// <summary>
        /// Which of the eight directions points from one tile to another
        /// (GetCardinal_ovr154_7C, 393100-393170): 0 north, then clockwise, so 2 east, 4 south,
        /// 6 west. A direction counts as straight when one distance is more than twice the
        /// other, otherwise it is the diagonal between them. The Y AXIS RUNS NORTH, which is
        /// why a positive difference in Y is north.
        /// </summary>
        public static int GetCardinalDirection(int fromX, int fromY, int toX, int toY)
        {
            int x = toX - fromX;
            int y = toY - fromY;
            int absX = x < 0 ? -x : x;
            int absY = y < 0 ? -y : y;

            if (absX / 2 > absY)
                return x > 0 ? 2 : 6;

            if (absY / 2 > absX)
                return y > 0 ? 0 : 4;

            if (x < 0)
                return y > 0 ? 7 : 5;

            return y < 0 ? 3 : 1;
        }

        /// <summary>
        /// Accepts a chanted mantra. The lines for the scroll come back through the two
        /// callbacks - a line of string block 1 by number, or a finished sentence.
        /// </summary>
        public void Chant(string mantra, UWPlayerVitals vitals,
            Action<int> generalMessage, Action<string> message, IUWWorld? world = null)
        {
            if (vitals == null || _session.Data == null)
                return;

            int mantraIndex = FindMantra(mantra);

            // A mantra chanted rightly is one the character knows from now on (GitHub issue 19).
            _session.Knowledge.Chanted(mantraIndex);

            if (mantraIndex < 0)
            {
                generalMessage(NotAMantraMessage);

                // mantra_advance runs FixPlayerEquips at its end for this too - where a worn
                // curse strikes (UWPlayerVitals.RequestStatusPass).
                vitals.RequestStatusPass();

                return;
            }

            // THE THREE MANTRAS THAT ARE NOT ABOUT SKILLS ASK FOR NO SKILL POINT and spend
            // none: the switch at label 581 is reached before the check, and only the three
            // GROUP mantras check at label 683 (393838).
            if (mantraIndex == CupOfWonderMantra)
            {
                CupOfWonder(message, world);

                return;
            }

            if (mantraIndex == KeyOfTruthMantra)
            {
                KeyOfTruth(generalMessage, world != null ? world.Objects : null);

                return;
            }

            if (mantraIndex == EmptyMantra)
            {
                generalMessage(EmptyLineMessage);

                return;
            }

            if (vitals.Skills.SkillPoints <= 0)
                generalMessage(NotReadyMessage);
            else if (mantraIndex < FirstSpecialMantra)
                AdvanceGreatly(mantraIndex, vitals, generalMessage, message);
            else
                AdvanceGroup(mantraIndex - FirstSpecialMantra, vitals, generalMessage, message);

            // THE MAXIMA ARE RECOMPUTED HERE, after every skill and group mantra, "not ready"
            // included (mantra_advance calls player_compute(0) at the end of that branch): the
            // mana and the vitality too. A raise itself does not (get_skill),
            // so a trainer's Mana lesson shows only now or at the next level-up.
            vitals.RecomputeMaxima();

            // And then FixPlayerEquips, the status pass where a worn curse strikes.
            vitals.RequestStatusPass();
        }

        /// <summary>
        /// INSAHN, the Cup of Wonder (case 0, label 599). While the cup has not been found it
        /// says where it lies: the prefix, then the direction unless one is already within
        /// CupNearDistance, then - if one stands on another level - "and" with the level
        /// phrase, or "very near" when neither a direction nor a level is left to name. The
        /// sentence ends with a full stop. Once the cup is found the mantra says nothing.
        /// </summary>
        private void CupOfWonder(Action<string> message, IUWWorld? world)
        {
            if (world == null || _session.Story.CupOfWonderFound)
                return;

            UWTilePos tile = PlayerTile(world.Player);
            int dungeonLevel = world.LevelIndex + 1;

            // The cup's place is the rule set's (levels.cupOfWonder, story.cup.*);
            // CupTileX, CupTileY and CupLevel are its defaults.
            UWRules rules = world.Session.Rules;
            int cupTileX = rules.Story.Cup.TileX;
            int cupTileY = rules.Story.Cup.TileY;
            int cupLevel = UWLevelIds.Number(rules.Levels.CupOfWonder);

            int distance = Math.Abs(tile.X - cupTileX) + Math.Abs(tile.Y - cupTileY);
            bool direction = distance > CupNearDistance;
            bool otherLevel = dungeonLevel != cupLevel && dungeonLevel != 0;

            message(GetCupLine(direction ? GetCardinalDirection(tile.X, tile.Y, cupTileX, cupTileY) : -1,
                otherLevel, dungeonLevel - cupLevel, !otherLevel && !direction && dungeonLevel != 0));
            _session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Event, CupMantraEvent);
        }

        /// <summary>INSAHN's sentence from its parts: the prefix, the direction (cardinal, -1 for
        /// none), "and" and the level phrase of the difference (otherLevel), or "very near"
        /// (veryNear), the full stop.</summary>
        public string GetCupLine(int cardinal, bool otherLevel, int levelDifference, bool veryNear)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();

            text.Append(GetGeneralMessage(CupPrefixMessage));

            if (cardinal >= 0)
                text.Append(GetGeneralMessage(FirstDirectionMessage + cardinal));

            if (otherLevel)
            {
                if (cardinal >= 0)
                    text.Append(AndText);

                text.Append(GetGeneralMessage(LevelPhraseMessage + levelDifference));
            }
            else if (veryNear)
                text.Append(VeryNearText);

            text.Append(EndText);

            return _session.Texts.Grammar.Sentence(text.ToString());
        }

        /// <summary>
        /// FANLO, the Key of Truth (case 1, label 5F0). It hands the key over ONCE, straight
        /// onto the cursor, and says "None of your skills improved." while doing it - the
        /// original's own wording here, odd as it reads. In the original a held object makes
        /// place_new return nothing, so nothing is given or marked and it can be chanted again;
        /// ours hands the key over wherever it fits (IUWWorldObjects.GiveToHand).
        ///
        /// THE KEY is CreateObj's fresh object, as place_new makes it (mantra_advance, SKILLS.C):
        /// quality 40 and the stack rule of its class (UWObjectFactory). It goes onto the pointer, as place_new puts it; a held
        /// object does not refuse it (the backpack, else the feet - one behaviour for the four
        /// gifts). False only when nothing could be made, and then nothing is marked either.
        /// </summary>
        private void KeyOfTruth(Action<int> generalMessage, IUWWorldObjects? objects)
        {
            if (objects == null || _session.Story.KeyOfTruthGiven)
                return;

            UWObject? key = _session.Data?.ObjectFactory.CreatePictured(KeyOfTruthObjectId);

            if (key == null || !objects.GiveToHand(key, false))
                return;

            generalMessage(NoSkillImprovedMessage);
            _session.Story.KeyOfTruthGiven = true;
        }

        private int FindMantra(string mantra)
        {
            if (string.IsNullOrEmpty(mantra) || _session.Data?.Strings == null)
                return -1;

            // Ignoring case, the umlauts of a translation too (ToUpperInvariant; the sharp s stays itself,
            // so "SS" is not it). A translation names its mantras in block 2 and must say the same words in
            // the books and conversations that teach them (`uwdump typed-words`).
            string wanted = mantra.Trim().ToUpperInvariant();

            for (int at = 0; at < MantraCount; at++)
            {
                string candidate = GetString(2, FirstMantraString + at);

                if (!string.IsNullOrEmpty(candidate)
                    && candidate.Trim().ToUpperInvariant() == wanted)
                    return at;
            }

            return -1;
        }

        /// <summary>
        /// A skill mantra: the skill is raised TWICE, and a single one of the
        /// two attempts is enough for the point to be spent.
        /// </summary>
        private void AdvanceGreatly(int skillNumber, UWPlayerVitals vitals,
            Action<int> generalMessage, Action<string> message)
        {
            bool first = vitals.Skills.TryIncreaseSkill(skillNumber);
            bool second = vitals.Skills.TryIncreaseSkill(skillNumber);

            if (!first && !second)
            {
                generalMessage(NoFurtherAdvanceMessage);

                return;
            }

            generalMessage(KnowledgeFillsYouMessage);
            vitals.Skills.SpendSkillPoint();

            message(GetAdvancedGreatlyLine(skillNumber));
        }

        /// <summary>"You have advanced greatly in Sword." - with the full stop after the skill
        /// (great_advance, game/SKILLS.C:230).</summary>
        public string GetAdvancedGreatlyLine(int skillNumber)
        {
            return _session.Texts.Sentence("msg.shrine.advanced_greatly", UWText.Fragment(GetGeneralMessage(AdvancedGreatlyMessage)),
                LookUpSkillName(skillNumber));
        }

        /// <summary>
        /// The three group mantras. They pick a RANDOM skill from their group several
        /// times - the same one can come up more than once, and hitting a
        /// cap is simply ignored.
        ///
        ///   Combat    seven skills from attack, three attempts
        ///   Magic     three from mana, two attempts - while mana is below 8 each attempt takes
        ///             MANA at even odds, else one of the three
        ///   Other     ten from traps, four attempts
        ///
        /// THE POINT IS SPENT EVEN WHEN NOTHING ROSE: then "None of your skills improved."
        /// (UnderworldExhumed SKILLS.C mantra_advance). A QUIRK SWITCH
        /// (quirks.groupMantraSpendsPointRegardless, GroupMantraSpendsPointRegardless): off, the point
        /// is spent only when a skill rose; the message stays.
        ///
        /// THE REMAINING THREE SPECIAL MANTRAS sit in Chant:
        /// INSAHN says where the Cup of Wonder is, FANLO hands over the Key of Truth, and NO
        /// writes the empty line that the original writes there.
        /// </summary>
        private void AdvanceGroup(int special, UWPlayerVitals vitals,
            Action<int> generalMessage, Action<string> message)
        {
            if (!TryGetGroup(FirstSpecialMantra + special, out int first, out int count, out int tries))
            {
                generalMessage(NoSkillImprovedMessage);
                return;
            }

            List<string> names = new List<string>();

            // THE PICK FIXED with the setting SkillRaises at Fixed (UWSkillRaise): keyed on
            // the mantra, the attempt and the group's skill values, so a chant after loading picks the same.
            bool isFixed = _session.Program.SkillRaises == UWSkillRaiseEnum.Fixed;

            int[] Key(int attempt, int which)
            {
                int[] key = new int[3 + count];

                key[0] = special;
                key[1] = attempt;
                key[2] = which;

                for (int i = 0; i < count; i++)
                    key[3 + i] = vitals.Skills.GetSkillByNumber(first + i);

                return key;
            }

            for (int at = 0; at < tries; at++)
            {
                int skill = first == UWPlayerSkills.ManaSkillNumber && vitals.Skills.GetSkillByNumber(UWPlayerSkills.ManaSkillNumber) < 8
                    && (isFixed ? vitals.Skills.FixedRoll(2, Key(at, 0)) : _session.Random.Next(2)) == 0
                    ? UWPlayerSkills.ManaSkillNumber
                    : isFixed ? first + vitals.Skills.FixedRoll(count, Key(at, 1)) : _session.Random.Next(first, first + count);

                if (vitals.Skills.TryIncreaseSkill(skill))
                    names.Add(LookUpSkillName(skill));
            }

            if (names.Count > 0 || _session.Rules.Quirks.GroupMantraSpendsPointRegardless)
                vitals.Skills.SpendSkillPoint();

            if (names.Count == 0)
            {
                generalMessage(NoSkillImprovedMessage);

                return;
            }

            message(GetAdvancedLine(names));
        }

        /// <summary>The original's group mantra, kept by default (the rule set's
        /// quirks.groupMantraSpendsPointRegardless).</summary>
        public const bool GroupMantraSpendsPointRegardless = true;

        /// <summary>"You have advanced in Sword, Axe and Mace." - with the full stop after the
        /// list (report_advance, game/SKILLS.C:255).</summary>
        public string GetAdvancedLine(List<string> names)
        {
            return _session.Texts.Sentence("msg.shrine.advanced", UWText.Fragment(GetGeneralMessage(AdvancedMessage)), JoinNames(names));
        }

        /// <summary>"Sword, Axe and Mace" - the last one with "and", the ones before with a comma
        /// (msg.shrine.list_and, msg.shrine.list_comma).
        /// </summary>
        private static string JoinNames(List<string> names)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            string and = UWText.T("msg.shrine.list_and");
            string comma = UWText.T("msg.shrine.list_comma");

            for (int at = 0; at < names.Count; at++)
            {
                if (at > 0)
                    text.Append(at == names.Count - 1 ? and : comma);

                text.Append(names[at]);
            }

            return text.ToString();
        }

        /// <summary>The skills a group mantra draws from (the first and how many, in save game
        /// order) and how many times it draws; false for a mantra that is not a group mantra.
        /// </summary>
        public static bool TryGetGroup(int mantra, out int firstSkill, out int skillCount, out int tries)
        {
            switch (mantra - FirstSpecialMantra)
            {
                case 3: firstSkill = 0; skillCount = 7; tries = 3; return true;
                case 4: firstSkill = 7; skillCount = 3; tries = 2; return true;
                case 5: firstSkill = 10; skillCount = 10; tries = 4; return true;
            }

            firstSkill = 0;
            skillCount = 0;
            tries = 0;

            return false;
        }

        /// <summary>The words of a mantra, as the game spells them (for the help window).</summary>
        public string GetMantra(int mantra)
        {
            return _session.Data == null ? string.Empty : GetString(2, FirstMantraString + mantra).Trim();
        }

        public string GetSkillName(int skillNumber)
        {
            return _session.Data == null ? string.Empty : LookUpSkillName(skillNumber);
        }

        private string LookUpSkillName(int skillNumber)
        {
            return _session.Texts.SkillName(skillNumber);
        }

        private string GetGeneralMessage(int index)
        {
            return _session.Texts.General(index);
        }

        private string GetString(int block, int index)
        {
            return _session.Texts.Block(block, index);
        }
    }
}
