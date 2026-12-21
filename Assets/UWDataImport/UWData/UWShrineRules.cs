using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// The shrine - here experience turns into a better skill (reference:
	/// objects/shrine.cs). Engine-free since 2026-09-18 (P3 of the engine separation), out of
	/// UWShrine, which keeps only the prompt.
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
	/// UW.EXE (found in the game image, 2026-09-10).
	/// </summary>
	public static class UWShrineRules
	{
		/// <summary>Object number of the shrine.</summary>
		public const int ShrineObjectId = 343;

		/// <summary>String block 2: the mantra list starts here.</summary>
		private const int FirstMantraString = 52;

		/// <summary>This many mantras exist.</summary>
		public const int MantraCount = 26;

		/// <summary>From here on they are no longer skill mantras.</summary>
		public const int FirstSpecialMantra = 20;

		/// <summary>INSAHN - it says where the Cup of Wonder is (case 0 of the switch at
		/// ChantMantraAtShrine_ovr143_48D label 581, 393681-393700).</summary>
		public const int CupOfWonderMantra = 20;

		/// <summary>FANLO - it hands over the Key of Truth (case 1, label 5F0).</summary>
		public const int KeyOfTruthMantra = 21;

		/// <summary>NO - it writes an EMPTY line and does nothing else (case 2, label 631:
		/// block 1 string 0x1F, which is our 32 and has no text).</summary>
		public const int EmptyMantra = 22;

		/// <summary>Where the Cup of Wonder lies, handed to the direction routine as fixed
		/// numbers (label 5AA pushes 4, 3, 0x2D, 0x18) - UWQuestPlaces and UWLevelIds hold them
		/// since 2026-10-11. The level is ONE-BASED here, as the host's DungeonLevel is.</summary>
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

		/// <summary>Words that are not in STRINGS.PAK but in UW.EXE, like the prompt - UWText ids since
		/// translation step 3A (2026-10-26): INSAHN's joints between the pieces of block 1.</summary>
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
		/// level (the world), which of the two bits of PLAYER.DAT 0x60 are already set (UWGameFlags:
		/// 0x60 bit 7, the Cup of Wonder found - once found the mantra says nothing, label 59D; bit
		/// 6, the Key of Truth given - handed over once, label 5F4, set at label 621), and a hand to
		/// put the key in (IUWWorld.GiveToHand). Without a world the two mantras do nothing, as
		/// they did before 2026-09-22 without a host.
		///
		/// The shrine's own host (UWShrineRules.IHost, implemented by UWShrine) answered these until
		/// cleanup step 3.6 (2026-10-17), forwarding to the world and the flags.
		///
		/// THE PLAYER'S TILE, 0/0 without one (the avatar's FloorSpot; until 2026-10-17 the host read
		/// the controller's transform, whose child the main camera is at local x/z 0, so the tile is
		/// the same). The level is one-based, as PLAYER.DAT 0x5C keeps it and as the level phrases
		/// are counted - the shrine's convention of the four (UWWorldLevels.NumberOr with 0).
		/// </summary>
		private static UWTilePos fPlayerTile(IUWWorld pOWorld)
		{
			UWSpot lOSpot = pOWorld.Player.FloorSpot;

			return lOSpot.IsOnMap ? lOSpot.Tile : new UWTilePos(0, 0);
		}

		/// <summary>
		/// Which of the eight directions points from one tile to another
		/// (GetCardinal_ovr154_7C, 393100-393170): 0 north, then clockwise, so 2 east, 4 south,
		/// 6 west. A direction counts as straight when one distance is more than twice the
		/// other, otherwise it is the diagonal between them. The Y AXIS RUNS NORTH, which is
		/// why a positive difference in Y is north.
		/// </summary>
		public static int GetCardinalDirection(int piFromX, int piFromY, int piToX, int piToY)
		{
			int liX = piToX - piFromX;
			int liY = piToY - piFromY;
			int liAbsX = liX < 0 ? -liX : liX;
			int liAbsY = liY < 0 ? -liY : liY;

			if (liAbsX / 2 > liAbsY)
				return liX > 0 ? 2 : 6;

			if (liAbsY / 2 > liAbsX)
				return liY > 0 ? 0 : 4;

			if (liX < 0)
				return liY > 0 ? 7 : 5;

			return liY < 0 ? 3 : 1;
		}

		/// <summary>
		/// Accepts a chanted mantra. The lines for the scroll come back through the two
		/// callbacks - a line of string block 1 by number, or a finished sentence.
		/// </summary>
		public static void Chant(string psMantra, UWPlayerVitals pOVitals, DataImport pOData,
			Action<int> pOGeneralMessage, Action<string> pOMessage, IUWWorld pOWorld = null)
		{
			if (pOVitals == null || pOData == null || pOGeneralMessage == null || pOMessage == null)
				return;

			int liMantra = fFindMantra(psMantra, pOData);

			// A mantra chanted rightly is one the character knows from now on (GitHub issue 19).
			UWGameSession.Current.Knowledge.Chanted(liMantra);

			if (liMantra < 0)
			{
				pOGeneralMessage(NotAMantraMessage);

				// mantra_advance runs FixPlayerEquips at its end for this too - where a worn
				// curse strikes (UWPlayerVitals.RequestStatusPass).
				pOVitals.RequestStatusPass();

				return;
			}

			// THE THREE MANTRAS THAT ARE NOT ABOUT SKILLS ASK FOR NO SKILL POINT and spend
			// none: the switch at label 581 is reached before the check, and only the three
			// GROUP mantras check at label 683 (393838). Corrected 2026-09-22 - until then
			// one could not chant FANLO without a point.
			if (liMantra == CupOfWonderMantra)
			{
				fCupOfWonder(pOData, pOMessage, pOWorld);

				return;
			}

			if (liMantra == KeyOfTruthMantra)
			{
				fKeyOfTruth(pOData, pOGeneralMessage, pOWorld);

				return;
			}

			if (liMantra == EmptyMantra)
			{
				pOGeneralMessage(EmptyLineMessage);

				return;
			}

			if (pOVitals.SkillPoints <= 0)
				pOGeneralMessage(NotReadyMessage);
			else if (liMantra < FirstSpecialMantra)
				fAdvanceGreatly(liMantra, pOVitals, pOData, pOGeneralMessage, pOMessage);
			else
				fAdvanceGroup(liMantra - FirstSpecialMantra, pOVitals, pOData, pOGeneralMessage, pOMessage);

			// THE MAXIMA ARE RECOMPUTED HERE, after every skill and group mantra, "not ready"
			// included (mantra_advance calls player_compute(0) at the end of that branch): the
			// mana and, since 2026-10-13, the vitality too. A raise itself does not (get_skill),
			// so a trainer's Mana lesson shows only now or at the next level-up (2026-10-12; until
			// then every raise recomputed it at once).
			pOVitals.RecomputeMaxima();

			// And then FixPlayerEquips, the status pass where a worn curse strikes.
			pOVitals.RequestStatusPass();
		}

		/// <summary>
		/// INSAHN, the Cup of Wonder (case 0, label 599). While the cup has not been found it
		/// says where it lies: the prefix, then the direction unless one is already within
		/// CupNearDistance, then - if one stands on another level - "and" with the level
		/// phrase, or "very near" when neither a direction nor a level is left to name. The
		/// sentence ends with a full stop. Once the cup is found the mantra says nothing.
		/// </summary>
		private static void fCupOfWonder(DataImport pOData, Action<string> pOMessage, IUWWorld pOWorld)
		{
			if (pOWorld == null || UWGameFlags.CupOfWonderFound)
				return;

			UWTilePos lOTile = fPlayerTile(pOWorld);
			int liDungeonLevel = UWWorldLevels.NumberOr(pOWorld, 0);

			// The cup's place is the rule set's (levels.cupOfWonder, story.cup.*, cleanup phase 10);
			// CupTileX, CupTileY and CupLevel are its defaults.
			UWRules lORules = pOWorld.Session.Rules;
			int liCupTileX = lORules.Story.Cup.TileX;
			int liCupTileY = lORules.Story.Cup.TileY;
			int liCupLevel = UWLevelIds.Number(lORules.Levels.CupOfWonder);

			int liDistance = Math.Abs(lOTile.X - liCupTileX) + Math.Abs(lOTile.Y - liCupTileY);
			bool lbDirection = liDistance > CupNearDistance;
			bool lbOtherLevel = liDungeonLevel != liCupLevel && liDungeonLevel != 0;

			pOMessage(GetCupLine(pOData, lbDirection ? GetCardinalDirection(lOTile.X, lOTile.Y, liCupTileX, liCupTileY) : -1,
				lbOtherLevel, liDungeonLevel - liCupLevel, !lbOtherLevel && !lbDirection && liDungeonLevel != 0));
		}

		/// <summary>INSAHN's sentence from its parts: the prefix, the direction (piCardinal, -1 for
		/// none), "and" and the level phrase of the difference (pbOtherLevel), or "very near"
		/// (pbVeryNear), the full stop.</summary>
		public static string GetCupLine(DataImport pOData, int piCardinal, bool pbOtherLevel, int piLevelDifference, bool pbVeryNear)
		{
			System.Text.StringBuilder lOText = new System.Text.StringBuilder();

			lOText.Append(fGetGeneralMessage(pOData, CupPrefixMessage));

			if (piCardinal >= 0)
				lOText.Append(fGetGeneralMessage(pOData, FirstDirectionMessage + piCardinal));

			if (pbOtherLevel)
			{
				if (piCardinal >= 0)
					lOText.Append(AndText);

				lOText.Append(fGetGeneralMessage(pOData, LevelPhraseMessage + piLevelDifference));
			}
			else if (pbVeryNear)
				lOText.Append(VeryNearText);

			lOText.Append(EndText);

			return UWGrammar.Of(pOData).Sentence(lOText.ToString());
		}

		/// <summary>
		/// FANLO, the Key of Truth (case 1, label 5F0). It hands the key over ONCE, straight
		/// onto the cursor, and says "None of your skills improved." while doing it - the
		/// original's own wording here, odd as it reads. In the original a held object makes
		/// place_new return nothing, so nothing is given or marked and it can be chanted again;
		/// ours hands the key over wherever it fits (IUWWorld.GiveToHand, since 2026-10-12).
		///
		/// THE KEY is CreateObj's fresh object, as place_new makes it (mantra_advance, SKILLS.C):
		/// quality 40 and the stack rule of its class (UWObjectFactory). Until 2026-10-12 the key
		/// came at quality 0 without a count. It goes onto the pointer, as place_new puts it; a held
		/// object no longer refuses it (the backpack, else the feet - one behaviour for the four
		/// gifts since 2026-10-12, B8 of the cleanup plan). False only when nothing could be made,
		/// and then nothing is marked either. Until 2026-10-12 this was "the pointer or nothing",
		/// as place_new has it.
		/// </summary>
		private static void fKeyOfTruth(DataImport pOData, Action<int> pOGeneralMessage, IUWWorld pOWorld)
		{
			if (pOWorld == null || UWGameFlags.KeyOfTruthGiven)
				return;

			UWObject lOKey = UWObjectFactory.Create(KeyOfTruthObjectId, pOData);

			if (lOKey == null || !pOWorld.GiveToHand(lOKey, false))
				return;

			pOGeneralMessage(NoSkillImprovedMessage);
			UWGameFlags.KeyOfTruthGiven = true;
		}

		private static int fFindMantra(string psMantra, DataImport pOData)
		{
			if (string.IsNullOrEmpty(psMantra) || pOData.Strings == null)
				return -1;

			// Ignoring case, the umlauts of a translation too (ToUpperInvariant; the sharp s stays itself,
			// so "SS" is not it). A translation names its mantras in block 2 and must say the same words in
			// the books and conversations that teach them (`uwdump typed-words`, translation wave 2).
			string lsWanted = psMantra.Trim().ToUpperInvariant();

			for (int liAt = 0; liAt < MantraCount; liAt++)
			{
				string lsMantra = fGetString(pOData, 2, FirstMantraString + liAt);

				if (!string.IsNullOrEmpty(lsMantra)
					&& lsMantra.Trim().ToUpperInvariant() == lsWanted)
					return liAt;
			}

			return -1;
		}

		/// <summary>
		/// A skill mantra: the skill is raised TWICE, and a single one of the
		/// two attempts is enough for the point to be spent.
		/// </summary>
		private static void fAdvanceGreatly(int piSkillNumber, UWPlayerVitals pOVitals, DataImport pOData,
			Action<int> pOGeneralMessage, Action<string> pOMessage)
		{
			bool lbFirst = pOVitals.TryIncreaseSkill(piSkillNumber);
			bool lbSecond = pOVitals.TryIncreaseSkill(piSkillNumber);

			if (!lbFirst && !lbSecond)
			{
				pOGeneralMessage(NoFurtherAdvanceMessage);

				return;
			}

			pOGeneralMessage(KnowledgeFillsYouMessage);
			pOVitals.SpendSkillPoint();

			pOMessage(GetAdvancedGreatlyLine(pOData, piSkillNumber));
		}

		/// <summary>"You have advanced greatly in Sword." - with the full stop after the skill
		/// (great_advance, game/SKILLS.C:230; missing until 2026-10-15, audit A32).</summary>
		public static string GetAdvancedGreatlyLine(DataImport pOData, int piSkillNumber)
		{
			return UWText.Sentence(pOData, "msg.shrine.advanced_greatly", UWText.Fragment(fGetGeneralMessage(pOData, AdvancedGreatlyMessage)),
				fGetSkillName(piSkillNumber, pOData));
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
		/// THE POINT IS SPENT EVEN WHEN NOTHING ROSE: then "None of your skills improved." (until
		/// 2026-10-11 ours said "You are not ready to advance." and kept the point; UnderworldExhumed
		/// SKILLS.C mantra_advance, the same day). A QUIRK SWITCH
		/// (quirks.groupMantraSpendsPointRegardless, GroupMantraSpendsPointRegardless): off, the point
		/// is spent only when a skill rose; the message stays.
		///
		/// THE REMAINING THREE SPECIAL MANTRAS are built since 2026-09-22 and sit in Chant:
		/// INSAHN says where the Cup of Wonder is, FANLO hands over the Key of Truth, and NO
		/// writes the empty line that the original writes there.
		/// </summary>
		private static void fAdvanceGroup(int piSpecial, UWPlayerVitals pOVitals, DataImport pOData,
			Action<int> pOGeneralMessage, Action<string> pOMessage)
		{
			if (!TryGetGroup(FirstSpecialMantra + piSpecial, out int liFirst, out int liCount, out int liTries))
			{
				pOGeneralMessage(NoSkillImprovedMessage);
				return;
			}

			List<string> lONames = new List<string>();

			// THE PICK FIXED with the setting SkillRaises at Fixed (per user, 2026-11-08, UWSkillRaise): keyed on
			// the mantra, the attempt and the group's skill values now, so a chant after loading picks the same.
			bool lbFixed = UWSkillRaise.Mode == UWSkillRaiseEnum.Fixed;

			int[] fKey(int piAttempt, int piWhich)
			{
				int[] liKey = new int[3 + liCount];

				liKey[0] = piSpecial;
				liKey[1] = piAttempt;
				liKey[2] = piWhich;

				for (int i = 0; i < liCount; i++)
					liKey[3 + i] = pOVitals.GetSkillByNumber(liFirst + i);

				return liKey;
			}

			for (int liAt = 0; liAt < liTries; liAt++)
			{
				int liSkill = liFirst == UWPlayerVitals.ManaSkillNumber && pOVitals.GetSkillByNumber(UWPlayerVitals.ManaSkillNumber) < 8
					&& (lbFixed ? pOVitals.FixedRoll(2, fKey(liAt, 0)) : UWRandom.Next(2)) == 0
					? UWPlayerVitals.ManaSkillNumber
					: lbFixed ? liFirst + pOVitals.FixedRoll(liCount, fKey(liAt, 1)) : UWRandom.Next(liFirst, liFirst + liCount);

				if (pOVitals.TryIncreaseSkill(liSkill))
					lONames.Add(fGetSkillName(liSkill, pOData));
			}

			if (lONames.Count > 0 || UWRules.Current.Quirks.GroupMantraSpendsPointRegardless)
				pOVitals.SpendSkillPoint();

			if (lONames.Count == 0)
			{
				pOGeneralMessage(NoSkillImprovedMessage);

				return;
			}

			pOMessage(GetAdvancedLine(pOData, lONames));
		}

		/// <summary>The original's group mantra, kept by default (the rule set's
		/// quirks.groupMantraSpendsPointRegardless).</summary>
		public const bool GroupMantraSpendsPointRegardless = true;

		/// <summary>"You have advanced in Sword, Axe and Mace." - with the full stop after the
		/// list (report_advance, game/SKILLS.C:255; missing until 2026-10-15, audit A32).</summary>
		public static string GetAdvancedLine(DataImport pOData, List<string> pONames)
		{
			return UWText.Sentence(pOData, "msg.shrine.advanced", UWText.Fragment(fGetGeneralMessage(pOData, AdvancedMessage)), fJoinNames(pONames));
		}

		/// <summary>"Sword, Axe and Mace" - the last one with "and", the ones before with a comma
		/// (msg.shrine.list_and, msg.shrine.list_comma).
		/// </summary>
		private static string fJoinNames(List<string> pONames)
		{
			System.Text.StringBuilder lOText = new System.Text.StringBuilder();
			string lsAnd = UWText.T("msg.shrine.list_and");
			string lsComma = UWText.T("msg.shrine.list_comma");

			for (int liAt = 0; liAt < pONames.Count; liAt++)
			{
				if (liAt > 0)
					lOText.Append(liAt == pONames.Count - 1 ? lsAnd : lsComma);

				lOText.Append(pONames[liAt]);
			}

			return lOText.ToString();
		}

		/// <summary>The skills a group mantra draws from (the first and how many, in save game
		/// order) and how many times it draws; false for a mantra that is not a group mantra.
		/// </summary>
		public static bool TryGetGroup(int piMantra, out int piFirstSkill, out int piSkillCount, out int piTries)
		{
			switch (piMantra - FirstSpecialMantra)
			{
				case 3: piFirstSkill = 0; piSkillCount = 7; piTries = 3; return true;
				case 4: piFirstSkill = 7; piSkillCount = 3; piTries = 2; return true;
				case 5: piFirstSkill = 10; piSkillCount = 10; piTries = 4; return true;
			}

			piFirstSkill = 0;
			piSkillCount = 0;
			piTries = 0;

			return false;
		}

		/// <summary>The words of a mantra, as the game spells them (for the help window).</summary>
		public static string GetMantra(int piMantra, DataImport pOData)
		{
			return pOData == null ? string.Empty : fGetString(pOData, 2, FirstMantraString + piMantra).Trim();
		}

		public static string GetSkillName(int piSkillNumber, DataImport pOData)
		{
			return pOData == null ? string.Empty : fGetSkillName(piSkillNumber, pOData);
		}

		private static string fGetSkillName(int piSkillNumber, DataImport pOData)
		{
			return UWCharacterText.SkillName(pOData != null ? pOData.Strings : null, piSkillNumber);
		}

		private static string fGetGeneralMessage(DataImport pOData, int piIndex)
		{
			return UWText.General(pOData, piIndex);
		}

		private static string fGetString(DataImport pOData, int piBlock, int piIndex)
		{
			return UWText.Block(pOData, piBlock, piIndex);
		}
	}
}
