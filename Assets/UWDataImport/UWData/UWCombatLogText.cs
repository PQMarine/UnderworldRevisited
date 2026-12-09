using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE ROLE OF A PIECE OF A COMBAT LOG LINE (Todo 11.11, FORMATTING): the views style a piece by its role through the one
	/// style table (UWCombatLogStyles), so no translation carries markup. Text is a template's own words between its
	/// placeholders.
	/// </summary>
	public enum UWCombatRole
	{
		Text,
		Time,
		Actor,
		Target,
		Part,
		Hit,
		Miss,
		Critical,

		/// <summary>Damage the player takes.</summary>
		DamageToPlayer,

		/// <summary>Damage the player deals.</summary>
		DamageByPlayer,

		/// <summary>Any other damage (a trap on a creature, a creature on a creature).</summary>
		Damage,

		Death,
		Experience,
		Healing,
		Source,

		/// <summary>The detail numbers under a line.</summary>
		Detail,

		/// <summary>A marker line (a new game, a load, a switch, a log left out).</summary>
		Marker
	}

	/// <summary>One piece of a line: its words and its role.</summary>
	public readonly struct UWCombatSegment
	{
		public readonly string Text;

		public readonly UWCombatRole Role;

		public UWCombatSegment(string psText, UWCombatRole peRole)
		{
			Text = psText ?? string.Empty;
			Role = peRole;
		}
	}

	/// <summary>The view's four filters (Todo 11.11, WHAT): the three kinds of lines and the detail lines under them. A
	/// marker line shows whatever is chosen.</summary>
	[Flags]
	public enum UWCombatFilter
	{
		None = 0,
		PlayerBlows = 1,
		CreatureBlows = 2,
		Other = 4,
		Details = 8,
		All = PlayerBlows | CreatureBlows | Other | Details
	}

	/// <summary>
	/// THE WORDS OF A COMBAT LOG LINE (Todo 11.11, A LINE; step L2): an entry as segments with roles, in the language the
	/// game shows - the templates are UWText's (en, de, el and the community packs), the names of creatures and things the
	/// game's own in its language from the ids (UWText.TheObjectName, the language's grammar), a creature's own name and a
	/// name shown over the game's as recorded. So a log loaded from a file reads in the language of today.
	///
	/// A line: the game clock's time (minutes:seconds), then the action, the body part, a critical, the damage that landed,
	/// the death and the experience. The detail line under it: the check's roll, attack and defence, the protection, the
	/// rolled damage, the armour's part, the damage before a halving, the hit points left.
	///
	/// Engine-free: the window (UWModernCombatLog) and the help's Combat tab draw what this builds (UWCombatLogList).
	/// </summary>
	public static class UWCombatLogText
	{
		/// <summary>Whether the filters show an entry: a marker always.</summary>
		public static bool Shows(UWCombatEntry pOEntry, UWCombatFilter peFilter)
		{
			switch (pOEntry.Kind)
			{
				case UWCombatKind.PlayerBlow:
					return (peFilter & UWCombatFilter.PlayerBlows) != 0;

				case UWCombatKind.CreatureBlow:
					return (peFilter & UWCombatFilter.CreatureBlows) != 0;

				case UWCombatKind.Other:
					return (peFilter & UWCombatFilter.Other) != 0;

				default:
					return true;
			}
		}

		/// <summary>
		/// The game clock as short as it goes (2026-12-09, per user: a large count of minutes says little): minutes:seconds
		/// below an hour ("0:07", "14:05"), hours:minutes:seconds below a day ("2:14:05"), then the days before it
		/// ("3d 2:14:05", the day's letter from the language).
		/// </summary>
		public static string TimeText(long plClock)
		{
			long llSeconds = Math.Max(0L, plClock) / UWCombatLog.ClockPerSecond;
			long llMinutes = llSeconds / 60L;
			long llHours = llMinutes / 60L;
			long llDays = llHours / 24L;
			string lsSeconds = (llSeconds % 60L).ToString("00", CultureInfo.InvariantCulture);

			if (llHours == 0L)
				return llMinutes.ToString(CultureInfo.InvariantCulture) + ":" + lsSeconds;

			string lsTime = (llHours % 24L).ToString(CultureInfo.InvariantCulture) + ":"
				+ (llMinutes % 60L).ToString("00", CultureInfo.InvariantCulture) + ":" + lsSeconds;

			if (llDays == 0L)
				return lsTime;

			return UWText.T(DaysId).Replace("{0}", llDays.ToString(CultureInfo.InvariantCulture)).Replace("{1}", lsTime);
		}

		private const string DaysId = "combat.time.days";

		// ------------------------------------------------- The ids (each written out, so the text table's check finds them)

		private static readonly string[] msPartIds = { "combat.part.body", "combat.part.hands", "combat.part.legs", "combat.part.head" };

		private static readonly string[] msSourceNames =
		{
			"PlayerBlow", "CreatureBlow", "Missile", "Blast", "TargetSpell", "Trap", "Ward", "Lava", "Drowning", "Fall", "SleepSurface",
			"PotionTrap", "Leeches", "SleepPoison", "Starvation", "PoisonTick", "Curse", "Backfire", "VoidDrain", "ArrivalNowhere"
		};

		private static readonly string[] msSourceIds =
		{
			"combat.source.player_blow", "combat.source.creature_blow", "combat.source.missile", "combat.source.blast",
			"combat.source.target_spell", "combat.source.trap", "combat.source.ward", "combat.source.lava", "combat.source.drowning",
			"combat.source.fall", "combat.source.sleep_surface", "combat.source.potion_trap", "combat.source.leeches",
			"combat.source.sleep_poison", "combat.source.starvation", "combat.source.poison_tick", "combat.source.curse",
			"combat.source.backfire", "combat.source.void_drain", "combat.source.arrival_nowhere"
		};

		/// <summary>The template ids a line is built from, by what it says.</summary>
		private const string YouHit = "combat.you.hit";

		private const string YouHitPart = "combat.you.hit_part";

		private const string YouMiss = "combat.you.miss";

		private const string HitsYou = "combat.it.hits_you";

		private const string HitsYouPart = "combat.it.hits_you_part";

		private const string MissesYou = "combat.it.misses_you";

		private const string Hits = "combat.it.hits";

		private const string HitsPart = "combat.it.hits_part";

		private const string Misses = "combat.it.misses";

		private const string HurtsYou = "combat.source.hurts_you";

		private const string Hurts = "combat.source.hurts";

		private const string KindId = "combat.kind";

		private const string Something = "combat.source.unknown";

		private const string CriticalId = "combat.critical";

		private const string FumbleId = "combat.fumble";

		private const string DamageId = "combat.damage";

		private const string EndId = "combat.end";

		private const string TimesId = "combat.times";

		private const string DiesId = "combat.dies";

		private const string YouDieId = "combat.you_die";

		private const string ExperienceId = "combat.experience";

		private static readonly string[] msMarkerIds =
		{
			"combat.marker.new_game", "combat.marker.loaded", "combat.marker.switched", "combat.marker.left_out"
		};

		private static readonly string[] msLeftOutWords = { "unreadable", "saved-over" };

		private static readonly string[] msLeftOutIds = { "combat.left_out.unreadable", "combat.left_out.saved_over" };

		/// <summary>The powers' templates by UWCombatLog.PowerSources' order (both door powers open).</summary>
		private static readonly string[] msPowerIds =
		{
			"combat.power.heal", "combat.power.ward_undead", "combat.power.fireball", "combat.power.hold", "combat.power.open",
			"combat.power.open"
		};

		private static readonly string[] msDetailIds =
		{
			"combat.detail.roll", "combat.detail.attack", "combat.detail.defence", "combat.detail.protection", "combat.detail.rolled",
			"combat.detail.armour", "combat.detail.halving", "combat.detail.hp"
		};

		// ------------------------------------------------- The line

		/// <summary>
		/// The entry's line into pOInto (cleared first): the time, a space, the words. pOData gives the names in the game's
		/// language (null: the recorded English names). piTimes above 1: a group of that many lines (UWCombatLogList).
		/// </summary>
		public static void Line(UWCombatEntry pOEntry, DataImport pOData, List<UWCombatSegment> pOInto, int piTimes = 1)
		{
			pOInto.Clear();
			pOInto.Add(new UWCombatSegment(TimeText(pOEntry.Clock), UWCombatRole.Time));
			pOInto.Add(new UWCombatSegment(" ", UWCombatRole.Text));

			int liWordsFrom = pOInto.Count;

			if (pOEntry.Kind == UWCombatKind.Marker)
				fMarker(pOEntry, pOInto);
			else
				fAction(pOEntry, pOData, piTimes, pOInto);

			fCapitalise(pOInto, liWordsFrom);
		}

		/// <summary>The entry's detail numbers into pOInto (cleared first); empty when it has none.</summary>
		public static void Detail(UWCombatEntry pOEntry, List<UWCombatSegment> pOInto)
		{
			pOInto.Clear();

			if (pOEntry.Kind == UWCombatKind.Marker)
				return;

			int[] laValues =
			{
				pOEntry.Roll, pOEntry.Attack, pOEntry.Defence, pOEntry.Protection, pOEntry.Rolled, pOEntry.Armour, pOEntry.Halving,
				pOEntry.HitPointsLeft
			};

			for (int liAt = 0; liAt < laValues.Length; liAt++)
			{
				if (laValues[liAt] < 0)
					continue;

				if (pOInto.Count > 0)
					pOInto.Add(new UWCombatSegment(", ", UWCombatRole.Detail));

				fTemplate(pOInto, msDetailIds[liAt], UWCombatRole.Detail,
					new UWCombatSegment(laValues[liAt].ToString(CultureInfo.InvariantCulture), UWCombatRole.Detail));
			}
		}

		/// <summary>The segments' words without their roles.</summary>
		public static string Plain(IReadOnlyList<UWCombatSegment> pOSegments)
		{
			StringBuilder lOText = new StringBuilder();

			foreach (UWCombatSegment lOSegment in pOSegments)
				lOText.Append(lOSegment.Text);

			return lOText.ToString();
		}

		private static void fAction(UWCombatEntry pOEntry, DataImport pOData, int piTimes, List<UWCombatSegment> pOInto)
		{
			int liPower = pOEntry.Actor.IsPlayer ? Array.IndexOf(UWCombatLog.PowerSources, pOEntry.Source) : -1;

			if (liPower >= 0)
			{
				fPower(pOEntry, pOData, liPower, pOInto);

				return;
			}

			bool lbMiss = pOEntry.Result == UWCombatResult.Miss || pOEntry.Result == UWCombatResult.Fumble;
			bool lbPart = !lbMiss && pOEntry.Part >= 0 && pOEntry.Part < msPartIds.Length;
			UWCombatSegment lOPart = lbPart ? new UWCombatSegment(UWText.T(msPartIds[pOEntry.Part]), UWCombatRole.Part) : default;
			UWCombatRole leVerb = lbMiss ? UWCombatRole.Miss : UWCombatRole.Hit;
			bool lbPlayerActs = pOEntry.Actor.IsPlayer;
			bool lbPlayerTakes = pOEntry.Target.IsPlayer;

			if (lbPlayerActs)
			{
				UWCombatSegment lOTarget = fName(pOEntry.Target, pOData, UWGrammarCase.Accusative, UWCombatRole.Target);

				if (lbMiss)
					fTemplate(pOInto, YouMiss, leVerb, lOTarget);
				else if (lbPart)
					fTemplate(pOInto, YouHitPart, leVerb, lOTarget, lOPart);
				else
					fTemplate(pOInto, YouHit, leVerb, lOTarget);
			}
			else if (!pOEntry.Actor.IsNobody)
			{
				UWCombatSegment lOActor = fName(pOEntry.Actor, pOData, UWGrammarCase.Nominative, UWCombatRole.Actor);

				if (lbPlayerTakes)
				{
					if (lbMiss)
						fTemplate(pOInto, MissesYou, leVerb, lOActor);
					else if (lbPart)
						fTemplate(pOInto, HitsYouPart, leVerb, lOActor, lOPart);
					else
						fTemplate(pOInto, HitsYou, leVerb, lOActor);
				}
				else
				{
					UWCombatSegment lOTarget = fName(pOEntry.Target, pOData, UWGrammarCase.Accusative, UWCombatRole.Target);

					if (lbMiss)
						fTemplate(pOInto, Misses, leVerb, lOActor, lOTarget);
					else if (lbPart)
						fTemplate(pOInto, HitsPart, leVerb, lOActor, lOTarget, lOPart);
					else
						fTemplate(pOInto, Hits, leVerb, lOActor, lOTarget);
				}
			}
			else
			{
				// Nobody behind it (a trap's arrow, lava, a fall): its source does it.
				UWCombatSegment lOSource = new UWCombatSegment(fSourceWord(pOEntry.Source), UWCombatRole.Source);

				if (lbPlayerTakes)
					fTemplate(pOInto, lbMiss ? MissesYou : HurtsYou, leVerb, lOSource);
				else
				{
					UWCombatSegment lOTarget = fName(pOEntry.Target, pOData, UWGrammarCase.Accusative, UWCombatRole.Target);

					fTemplate(pOInto, lbMiss ? Misses : Hurts, leVerb, lOSource, lOTarget);
				}
			}

			if (pOEntry.Result == UWCombatResult.Critical)
				fTemplate(pOInto, CriticalId, UWCombatRole.Critical);
			else if (pOEntry.Result == UWCombatResult.Fumble)
				fTemplate(pOInto, FumbleId, UWCombatRole.Miss);

			if (pOEntry.Damage >= 0 && !lbMiss)
			{
				UWCombatRole leDamage = lbPlayerTakes ? UWCombatRole.DamageToPlayer
					: lbPlayerActs ? UWCombatRole.DamageByPlayer : UWCombatRole.Damage;

				fTemplate(pOInto, DamageId, UWCombatRole.Text,
					new UWCombatSegment(pOEntry.Damage.ToString(CultureInfo.InvariantCulture), leDamage));
			}

			// A group of repeated lines (UWCombatLogList): how many it stands for.
			if (piTimes > 1)
				fTemplate(pOInto, TimesId, UWCombatRole.Text,
					new UWCombatSegment(piTimes.ToString(CultureInfo.InvariantCulture), UWCombatRole.Text));

			fEnd(pOEntry, lbPlayerTakes, pOInto);
		}

		/// <summary>A special weapon's power (UWCombatLog.WeaponPower): the heal's hit points, else the deed on the target.</summary>
		private static void fPower(UWCombatEntry pOEntry, DataImport pOData, int piPower, List<UWCombatSegment> pOInto)
		{
			UWCombatSegment lOPiece = UWCombatLog.PowerSources[piPower] == "PowerHeal"
				? new UWCombatSegment(pOEntry.Note ?? string.Empty, UWCombatRole.Healing)
				: fName(pOEntry.Target, pOData, UWGrammarCase.Accusative, UWCombatRole.Target);

			fTemplate(pOInto, msPowerIds[piPower], UWCombatRole.Source, lOPiece);
			fEnd(pOEntry, false, pOInto);
		}

		/// <summary>The full stop, then the death and the experience.</summary>
		private static void fEnd(UWCombatEntry pOEntry, bool pbPlayerTakes, List<UWCombatSegment> pOInto)
		{
			fTemplate(pOInto, EndId, UWCombatRole.Text);

			if (pOEntry.Death)
				fTemplate(pOInto, pbPlayerTakes ? YouDieId : DiesId, UWCombatRole.Death);

			if (pOEntry.Experience > 0)
				fTemplate(pOInto, ExperienceId, UWCombatRole.Experience,
					new UWCombatSegment(pOEntry.Experience.ToString(CultureInfo.InvariantCulture), UWCombatRole.Experience));
		}

		private static void fMarker(UWCombatEntry pOEntry, List<UWCombatSegment> pOInto)
		{
			int liMarker = (int)pOEntry.Marker - 1;

			if (liMarker < 0 || liMarker >= msMarkerIds.Length)
			{
				pOInto.Add(new UWCombatSegment(pOEntry.Note, UWCombatRole.Marker));

				return;
			}

			string lsNote = pOEntry.Note ?? string.Empty;

			if (pOEntry.Marker == UWCombatMarker.LeftOut)
			{
				int liWord = Array.IndexOf(msLeftOutWords, lsNote);

				if (liWord >= 0)
					lsNote = UWText.T(msLeftOutIds[liWord]);
			}

			fTemplate(pOInto, msMarkerIds[liMarker], UWCombatRole.Marker, new UWCombatSegment(lsNote, UWCombatRole.Marker));
		}

		/// <summary>
		/// A party's name in the game's language: the player is the templates' own "you"; a creature's own name (a
		/// conversation partner's) and a name shown over the game's as recorded; a kind of creature or a thing by its id
		/// through the language's grammar in the case (English the bare name in the frame "the {0}", German with the article).
		/// </summary>
		private static UWCombatSegment fName(in UWCombatParty pOParty, DataImport pOData, UWGrammarCase peCase, UWCombatRole peRole)
		{
			if (pOParty.IsNobody)
				return new UWCombatSegment(UWText.T(Something), peRole);

			string lsShown = string.IsNullOrEmpty(pOParty.Shown) ? pOParty.Name : pOParty.Shown;

			if (lsShown != pOParty.Name || pOParty.Id < 0)
				return new UWCombatSegment(lsShown, peRole);

			bool lbKind = pOData == null || pOData.Strings == null
				|| string.IsNullOrEmpty(pOParty.Name) || UWCombatNames.ThingName(pOData.Strings, pOParty.Id) == pOParty.Name;

			// A CONVERSATION NAME IN LOWER CASE is a role, not a person (the second game's castle "soldier", hand test 351:
			// "You hit soldier"): the kind's frame around it as recorded ("the soldier"), not the kind's word by the id.
			if (!lbKind && char.IsLower(pOParty.Name[0]))
				return new UWCombatSegment(UWText.T(KindId).Replace("{0}", pOParty.Name), peRole);

			if (!lbKind)
				return new UWCombatSegment(pOParty.Name, peRole);

			string lsWord = pOData != null ? UWText.TheObjectName(pOData, pOParty.Id, peCase, pOParty.Name) : pOParty.Name;

			return new UWCombatSegment(UWText.T(KindId).Replace("{0}", lsWord), peRole);
		}

		private static string fSourceWord(string psSource)
		{
			int liAt = Array.IndexOf(msSourceNames, psSource ?? string.Empty);

			return liAt >= 0 ? UWText.T(msSourceIds[liAt]) : UWText.T(Something);
		}

		/// <summary>A template's words: its own text in peFrame, each {n} the n-th piece with its own role.</summary>
		private static void fTemplate(List<UWCombatSegment> pOInto, string psId, UWCombatRole peFrame, params UWCombatSegment[] paPieces)
		{
			string lsTemplate = UWText.T(psId);
			int liFrom = 0;

			for (int liAt = 0; liAt < lsTemplate.Length; liAt++)
			{
				if (lsTemplate[liAt] != '{')
					continue;

				int liClose = lsTemplate.IndexOf('}', liAt + 1);

				if (liClose < 0 || !int.TryParse(lsTemplate.Substring(liAt + 1, liClose - liAt - 1), NumberStyles.None,
					CultureInfo.InvariantCulture, out int liPiece) || liPiece >= paPieces.Length)
					continue;

				if (liAt > liFrom)
					pOInto.Add(new UWCombatSegment(lsTemplate.Substring(liFrom, liAt - liFrom), peFrame));

				pOInto.Add(paPieces[liPiece]);
				liFrom = liClose + 1;
				liAt = liClose;
			}

			if (liFrom < lsTemplate.Length)
				pOInto.Add(new UWCombatSegment(lsTemplate.Substring(liFrom), peFrame));
		}

		/// <summary>The first letter of the words a capital (German "der Goblin trifft dich" at the line's start).</summary>
		private static void fCapitalise(List<UWCombatSegment> pOInto, int piFrom)
		{
			for (int liAt = piFrom; liAt < pOInto.Count; liAt++)
			{
				string lsText = pOInto[liAt].Text;

				if (lsText.Length == 0)
					continue;

				if (char.IsLower(lsText[0]))
					pOInto[liAt] = new UWCombatSegment(char.ToUpperInvariant(lsText[0]) + lsText.Substring(1), pOInto[liAt].Role);

				return;
			}
		}
	}

	/// <summary>A role's look: a colour ("#rrggbb", null the window's text colour), bold, dimmed.</summary>
	public readonly struct UWCombatStyle
	{
		public readonly string Colour;

		public readonly bool Bold;

		public readonly bool Dim;

		public UWCombatStyle(string psColour, bool pbBold = false, bool pbDim = false)
		{
			Colour = psColour;
			Bold = pbBold;
			Dim = pbDim;
		}
	}

	/// <summary>
	/// THE ONE STYLE TABLE of the combat log (Todo 11.11, FORMATTING): each role's colour, bold and dim, with a default
	/// palette for the dark grounds of the windows - the player's damage yellow, damage on the player red, a critical bold,
	/// a death and the experience lit, the detail line dimmed. The views turn segments into rich text through it (Rich); the
	/// translations carry no markup.
	/// </summary>
	public static class UWCombatLogStyles
	{
		/// <summary>The dimmed look's alpha, as two hex digits after the colour.</summary>
		private const string DimAlpha = "99";

		/// <summary>The colour of a dimmed piece without a colour of its own.</summary>
		private const string DimText = "#b4b4b4";

		private static readonly UWCombatStyle[] msDefault = fDefault();

		private static UWCombatStyle[] fDefault()
		{
			UWCombatStyle[] laStyles = new UWCombatStyle[Enum.GetValues(typeof(UWCombatRole)).Length];

			laStyles[(int)UWCombatRole.Text] = new UWCombatStyle(null);
			laStyles[(int)UWCombatRole.Time] = new UWCombatStyle(null, false, true);
			laStyles[(int)UWCombatRole.Actor] = new UWCombatStyle("#e6d6aa");
			laStyles[(int)UWCombatRole.Target] = new UWCombatStyle("#e6d6aa");
			laStyles[(int)UWCombatRole.Part] = new UWCombatStyle(null);
			laStyles[(int)UWCombatRole.Hit] = new UWCombatStyle(null);
			laStyles[(int)UWCombatRole.Miss] = new UWCombatStyle(null, false, true);
			laStyles[(int)UWCombatRole.Critical] = new UWCombatStyle("#ffb347", true);
			laStyles[(int)UWCombatRole.DamageToPlayer] = new UWCombatStyle("#ff5c4d", true);
			laStyles[(int)UWCombatRole.DamageByPlayer] = new UWCombatStyle("#ffd84d", true);
			laStyles[(int)UWCombatRole.Damage] = new UWCombatStyle("#e0a878");
			laStyles[(int)UWCombatRole.Death] = new UWCombatStyle("#ff8a8a", true);
			laStyles[(int)UWCombatRole.Experience] = new UWCombatStyle("#8fe38f", true);
			laStyles[(int)UWCombatRole.Healing] = new UWCombatStyle("#7fd4ff");
			laStyles[(int)UWCombatRole.Source] = new UWCombatStyle("#c9a8f0");
			laStyles[(int)UWCombatRole.Detail] = new UWCombatStyle(null, false, true);
			laStyles[(int)UWCombatRole.Marker] = new UWCombatStyle("#8fb8ff");

			return laStyles;
		}

		/// <summary>A role's look in the default palette.</summary>
		public static UWCombatStyle Of(UWCombatRole peRole)
		{
			int liAt = (int)peRole;

			return liAt >= 0 && liAt < msDefault.Length ? msDefault[liAt] : default;
		}

		/// <summary>The segments as rich text (colour and bold tags), every piece dimmed with pbDim (the detail line).</summary>
		public static string Rich(IReadOnlyList<UWCombatSegment> pOSegments, bool pbDim = false)
		{
			StringBuilder lOText = new StringBuilder();

			foreach (UWCombatSegment lOSegment in pOSegments)
			{
				if (lOSegment.Text.Length == 0)
					continue;

				UWCombatStyle lOStyle = Of(lOSegment.Role);
				bool lbDim = pbDim || lOStyle.Dim;
				string lsColour = lOStyle.Colour ?? (lbDim ? DimText : null);

				if (lsColour != null)
					lOText.Append("<color=").Append(lsColour).Append(lbDim && lOStyle.Colour != null ? DimAlpha : string.Empty).Append('>');

				if (lOStyle.Bold)
					lOText.Append("<b>");

				fAppendEscaped(lOText, lOSegment.Text);

				if (lOStyle.Bold)
					lOText.Append("</b>");

				if (lsColour != null)
					lOText.Append("</color>");
			}

			return lOText.ToString();
		}

		/// <summary>A piece's words without the tags' brackets: a name cannot open a tag.</summary>
		private static void fAppendEscaped(StringBuilder pOText, string psText)
		{
			foreach (char lcChar in psText)
			{
				if (lcChar == '<')
					pOText.Append('(');
				else if (lcChar == '>')
					pOText.Append(')');
				else
					pOText.Append(lcChar);
			}
		}
	}

	/// <summary>
	/// THE LINES A VIEW SHOWS (Todo 11.11, WHERE; step L2): a log's entries as rich text, built once each and kept, with
	/// the filters' choice and every shown line's top, so a view draws only the lines in sight however long the log is.
	/// Recorded once, filtered here: a filter switched on shows its earlier lines too. Refreshed each frame: only new lines
	/// and the newest one (a landing, a death or the experience fill it in after it was made) are built again; another log,
	/// another language or a log replaced by a load builds anew.
	///
	/// REPEATED LINES GROUPED (the second game's lava wrote a line per hit, several a second): shown lines one after the
	/// other with nobody behind them, of one source on one target, each within GroupGapSeconds of the one before and none
	/// after a death, are ONE shown line - the first one's time, the damage added up, "(n times)", the last one's death and
	/// hit points left. Only the view groups; the log and its files keep every line. A filter that hides the lines between
	/// two runs joins them, as the reader sees them one after the other.
	/// </summary>
	public sealed class UWCombatLogList
	{
		/// <summary>The longest pause between two lines of a group, in seconds of the game clock (the lava hits about seven
		/// times a second while the player stands in it).</summary>
		public const int GroupGapSeconds = 2;

		/// <summary>Each entry's own texts, by the entry's index.</summary>
		private readonly List<UWCombatEntry> mOBuilt = new List<UWCombatEntry>();

		private readonly List<string> mOMain = new List<string>();

		private readonly List<string> mODetail = new List<string>();

		/// <summary>THE SHOWN LINES, by the shown index: the first entry, the last, how many entries, the texts.</summary>
		private readonly List<int> mOShown = new List<int>();

		private readonly List<int> mOLast = new List<int>();

		private readonly List<int> mOTimes = new List<int>();

		private readonly List<string> mOLineMain = new List<string>();

		private readonly List<string> mOLineDetail = new List<string>();

		private readonly List<float> mOTops = new List<float>();

		/// <summary>Each shown line's wrapped lines at the last Layout's width, -1 not counted yet; the same for its
		/// detail.</summary>
		private readonly List<int> mOMainLines = new List<int>();

		private readonly List<int> mODetailLines = new List<int>();

		/// <summary>How many entries the shown lines have been made from.</summary>
		private int miPlaced;

		/// <summary>The width the lines were counted for.</summary>
		private int miWidthKey = int.MinValue;

		private float mfMainPitch = -1f;

		private float mfDetailPitch = -1f;

		private readonly List<UWCombatSegment> mOSegments = new List<UWCombatSegment>();

		private UWCombatLog mOLog;

		private DataImport mOData;

		private int miLanguage = -1;

		private UWCombatFilter meFilter = UWCombatFilter.All;

		private float mfMainHeight = -1f;

		private float mfDetailHeight = -1f;

		private bool mbTopsDirty = true;

		/// <summary>The lines shown, each as the index of its first entry in the log.</summary>
		public IReadOnlyList<int> Shown => mOShown;

		/// <summary>All shown lines' height with the heights of the last Layout.</summary>
		public float Height { get; private set; }

		/// <summary>The filters the shown lines were chosen by.</summary>
		public UWCombatFilter Filter => meFilter;

		/// <summary>Entries' lines built since the list was made (for the checks: a refresh builds only what changed).</summary>
		public int BuiltCount { get; private set; }

		/// <summary>Brings the list up to the log: new lines built, the newest built again, all built anew when the log, the
		/// data or the language changed or the entries were replaced. Returns whether the shown lines changed.</summary>
		public bool Refresh(UWCombatLog pOLog, UWCombatFilter peFilter, DataImport pOData, int piLanguageVersion)
		{
			bool lbChanged = false;
			IReadOnlyList<UWCombatEntry> lOEntries = pOLog != null ? pOLog.Entries : Array.Empty<UWCombatEntry>();
			int liBuilt = mOBuilt.Count;

			if (pOLog != mOLog || pOData != mOData || piLanguageVersion != miLanguage || lOEntries.Count < liBuilt
				|| (liBuilt > 0 && (lOEntries[0] != mOBuilt[0] || lOEntries[liBuilt - 1] != mOBuilt[liBuilt - 1])))
			{
				mOLog = pOLog;
				mOData = pOData;
				miLanguage = piLanguageVersion;
				mOBuilt.Clear();
				mOMain.Clear();
				mODetail.Clear();
				fClearShown();
				lbChanged = true;
			}

			if (peFilter != meFilter)
			{
				meFilter = peFilter;
				fClearShown();
				lbChanged = true;
			}

			// The newest line again: it may have been filled in since.
			if (mOBuilt.Count > 0)
			{
				int liLast = mOBuilt.Count - 1;

				mOBuilt.RemoveAt(liLast);
				mOMain.RemoveAt(liLast);
				mODetail.RemoveAt(liLast);
				fBuild(lOEntries[liLast]);
			}

			for (int liAt = mOBuilt.Count; liAt < lOEntries.Count; liAt++)
				fBuild(lOEntries[liAt]);

			// The last shown line again from its first entry: the newest may have been filled in, new ones may join it.
			int liReopened = mOShown.Count - 1;
			string lsWasMain = null;
			string lsWasDetail = null;
			int liWasMainLines = -1;
			int liWasDetailLines = -1;

			if (liReopened >= 0)
			{
				lsWasMain = mOLineMain[liReopened];
				lsWasDetail = mOLineDetail[liReopened];
				liWasMainLines = mOMainLines[liReopened];
				liWasDetailLines = mODetailLines[liReopened];
				miPlaced = mOShown[liReopened];
				fRemoveShownFrom(liReopened);
			}
			else
				liReopened = 0;

			for (int liAt = miPlaced; liAt < mOBuilt.Count; liAt++)
				fPlace(liAt);

			miPlaced = mOBuilt.Count;

			for (int liShown = liReopened; liShown < mOShown.Count; liShown++)
				fLineTexts(liShown);

			if (lsWasMain != null)
			{
				if (mOShown.Count == liReopened + 1 && mOLineMain[liReopened] == lsWasMain && mOLineDetail[liReopened] == lsWasDetail)
				{
					// The same words: their counted lines stand.
					mOMainLines[liReopened] = liWasMainLines;
					mODetailLines[liReopened] = liWasDetailLines;
				}
				else
					lbChanged = true;
			}
			else if (mOShown.Count > 0)
				lbChanged = true;

			if (lbChanged)
				mbTopsDirty = true;

			return lbChanged;
		}

		private void fBuild(UWCombatEntry pOEntry)
		{
			UWCombatLogText.Line(pOEntry, mOData, mOSegments);
			mOMain.Add(UWCombatLogStyles.Rich(mOSegments));
			UWCombatLogText.Detail(pOEntry, mOSegments);
			mODetail.Add(mOSegments.Count > 0 ? UWCombatLogStyles.Rich(mOSegments, true) : string.Empty);
			mOBuilt.Add(pOEntry);
			BuiltCount++;
		}

		private void fClearShown()
		{
			fRemoveShownFrom(0);
			miPlaced = 0;
		}

		private void fRemoveShownFrom(int piShown)
		{
			int liCount = mOShown.Count - piShown;

			if (liCount <= 0)
				return;

			mOShown.RemoveRange(piShown, liCount);
			mOLast.RemoveRange(piShown, liCount);
			mOTimes.RemoveRange(piShown, liCount);
			mOLineMain.RemoveRange(piShown, liCount);
			mOLineDetail.RemoveRange(piShown, liCount);
			mOMainLines.RemoveRange(piShown, liCount);
			mODetailLines.RemoveRange(piShown, liCount);
		}

		/// <summary>An entry into the shown lines: hidden by the filters, into the last line's group, or a line of its own.</summary>
		private void fPlace(int piEntry)
		{
			UWCombatEntry lOEntry = mOBuilt[piEntry];

			if (!UWCombatLogText.Shows(lOEntry, meFilter))
				return;

			int liLine = mOShown.Count - 1;

			if (liLine >= 0 && Joins(mOBuilt[mOShown[liLine]], mOBuilt[mOLast[liLine]], lOEntry))
			{
				mOLast[liLine] = piEntry;
				mOTimes[liLine]++;

				return;
			}

			mOShown.Add(piEntry);
			mOLast.Add(piEntry);
			mOTimes.Add(1);
			mOLineMain.Add(null);
			mOLineDetail.Add(null);
			mOMainLines.Add(-1);
			mODetailLines.Add(-1);
		}

		/// <summary>
		/// Whether pOEntry joins the group that began with pOFirst and so far ends with pOPrevious: damage with nobody behind
		/// it, of the same source on the same target, a hit, at most GroupGapSeconds after the one before, which did not
		/// kill.
		/// </summary>
		public static bool Joins(UWCombatEntry pOFirst, UWCombatEntry pOPrevious, UWCombatEntry pOEntry)
		{
			return pOFirst.Kind == UWCombatKind.Other && pOEntry.Kind == UWCombatKind.Other
				&& pOFirst.Actor.IsNobody && pOEntry.Actor.IsNobody
				&& !string.IsNullOrEmpty(pOFirst.Source) && pOEntry.Source == pOFirst.Source
				&& pOEntry.Target.SameAs(pOFirst.Target)
				&& pOFirst.Result == UWCombatResult.Hit && pOEntry.Result == UWCombatResult.Hit
				&& !pOPrevious.Death
				&& pOEntry.Clock >= pOPrevious.Clock && pOEntry.Clock - pOPrevious.Clock <= (long)GroupGapSeconds * UWCombatLog.ClockPerSecond;
		}

		/// <summary>A shown line's texts: an entry's own, or a group's made from its entries.</summary>
		private void fLineTexts(int piShown)
		{
			int liFirst = mOShown[piShown];

			if (mOTimes[piShown] == 1)
			{
				mOLineMain[piShown] = mOMain[liFirst];
				mOLineDetail[piShown] = mODetail[liFirst];

				return;
			}

			UWCombatEntry lOGroup = GroupOf(mOBuilt, liFirst, mOLast[piShown], meFilter);

			UWCombatLogText.Line(lOGroup, mOData, mOSegments, mOTimes[piShown]);
			mOLineMain[piShown] = UWCombatLogStyles.Rich(mOSegments);
			UWCombatLogText.Detail(lOGroup, mOSegments);
			mOLineDetail[piShown] = mOSegments.Count > 0 ? UWCombatLogStyles.Rich(mOSegments, true) : string.Empty;
		}

		/// <summary>
		/// A group's line as one entry: the first one's time, parties and source; the damage, the rolled damage and what the
		/// armour took added up; the damage before a halving added up when any was halved (the others' own damage); the
		/// last one's death, experience and hit points left. The entries from piFirst to piLast the filters show.
		/// </summary>
		public static UWCombatEntry GroupOf(IReadOnlyList<UWCombatEntry> pOEntries, int piFirst, int piLast, UWCombatFilter peFilter)
		{
			UWCombatEntry lOFirst = pOEntries[piFirst];
			UWCombatEntry lOLast = pOEntries[piLast];
			UWCombatEntry lOGroup = new UWCombatEntry
			{
				Clock = lOFirst.Clock, Kind = lOFirst.Kind, Actor = lOFirst.Actor, Target = lOFirst.Target, Part = lOFirst.Part,
				Result = lOFirst.Result, Source = lOFirst.Source, Death = lOLast.Death, Experience = lOLast.Experience,
				HitPointsLeft = lOLast.HitPointsLeft, Note = lOFirst.Note
			};

			bool lbHalved = false;

			for (int liAt = piFirst; liAt <= piLast; liAt++)
				if (UWCombatLogText.Shows(pOEntries[liAt], peFilter) && pOEntries[liAt].Halving >= 0)
					lbHalved = true;

			for (int liAt = piFirst; liAt <= piLast; liAt++)
			{
				UWCombatEntry lOEntry = pOEntries[liAt];

				if (!UWCombatLogText.Shows(lOEntry, peFilter))
					continue;

				if (lOEntry.Part != lOGroup.Part)
					lOGroup.Part = -1;

				lOGroup.Damage = fAdd(lOGroup.Damage, lOEntry.Damage);
				lOGroup.Rolled = fAdd(lOGroup.Rolled, lOEntry.Rolled);
				lOGroup.Armour = fAdd(lOGroup.Armour, lOEntry.Armour);

				if (lbHalved)
					lOGroup.Halving = fAdd(lOGroup.Halving, lOEntry.Halving >= 0 ? lOEntry.Halving : lOEntry.Damage);
			}

			return lOGroup;
		}

		/// <summary>A sum of columns where -1 is none: none while neither has one.</summary>
		private static int fAdd(int piSum, int piValue)
		{
			if (piValue < 0)
				return piSum;

			return piSum < 0 ? piValue : piSum + piValue;
		}

		/// <summary>The rich text of a shown line.</summary>
		public string MainOf(int piShown) => mOLineMain[piShown];

		/// <summary>The rich text of a shown line's detail line, "" without one.</summary>
		public string DetailOf(int piShown) => mOLineDetail[piShown];

		/// <summary>How many entries a shown line stands for (more than one: a group).</summary>
		public int TimesOf(int piShown) => mOTimes[piShown];

		/// <summary>Whether a shown line has its detail line under it.</summary>
		public bool HasDetail(int piShown) => (meFilter & UWCombatFilter.Details) != 0 && mOLineDetail[piShown].Length > 0;

		/// <summary>Every shown line's top for these heights, each line on one row (a line, its detail line); Height their
		/// sum.</summary>
		public void Layout(float pfMainHeight, float pfDetailHeight)
		{
			Layout(pfMainHeight, 0f, pfDetailHeight, 0f, 0, null);
		}

		/// <summary>
		/// Every shown line's top with WRAPPED LINES (hand test 351: the text ran out at the right): a line of one row is
		/// pfMainHeight high, each further row adds pfMainPitch (the same for the detail line). pFRowsOf counts a rich
		/// text's rows (true for a detail line) at the width piWidthKey stands for; a line is counted once for a width and
		/// again only when its words or the width change, so a long log costs nothing while nothing changes.
		/// </summary>
		public void Layout(float pfMainHeight, float pfMainPitch, float pfDetailHeight, float pfDetailPitch, int piWidthKey,
			Func<string, bool, int> pFRowsOf)
		{
			if (piWidthKey != miWidthKey)
			{
				miWidthKey = piWidthKey;

				for (int liAt = 0; liAt < mOMainLines.Count; liAt++)
				{
					mOMainLines[liAt] = -1;
					mODetailLines[liAt] = -1;
				}

				mbTopsDirty = true;
			}

			bool lbDetails = (meFilter & UWCombatFilter.Details) != 0;

			for (int liShown = 0; liShown < mOShown.Count; liShown++)
			{
				if (mOMainLines[liShown] < 0)
				{
					mOMainLines[liShown] = pFRowsOf != null ? Math.Max(1, pFRowsOf(mOLineMain[liShown], false)) : 1;
					mbTopsDirty = true;
				}

				if (lbDetails && mODetailLines[liShown] < 0)
				{
					mODetailLines[liShown] = pFRowsOf != null && mOLineDetail[liShown].Length > 0
						? Math.Max(1, pFRowsOf(mOLineDetail[liShown], true)) : 1;
					mbTopsDirty = true;
				}
			}

			if (!mbTopsDirty && pfMainHeight == mfMainHeight && pfDetailHeight == mfDetailHeight && pfMainPitch == mfMainPitch
				&& pfDetailPitch == mfDetailPitch)
				return;

			mfMainHeight = pfMainHeight;
			mfDetailHeight = pfDetailHeight;
			mfMainPitch = pfMainPitch;
			mfDetailPitch = pfDetailPitch;
			mbTopsDirty = false;
			mOTops.Clear();

			float lfY = 0f;

			for (int liShown = 0; liShown < mOShown.Count; liShown++)
			{
				mOTops.Add(lfY);
				lfY += MainHeightOf(liShown) + (HasDetail(liShown) ? DetailHeightOf(liShown) : 0f);
			}

			Height = lfY;
		}

		/// <summary>A shown line's height with its rows (after Layout).</summary>
		public float MainHeightOf(int piShown) => mfMainHeight + (Math.Max(1, mOMainLines[piShown]) - 1) * mfMainPitch;

		/// <summary>A shown line's detail line's height with its rows (after Layout).</summary>
		public float DetailHeightOf(int piShown) => mfDetailHeight + (Math.Max(1, mODetailLines[piShown]) - 1) * mfDetailPitch;

		/// <summary>The top of the piShown-th shown line (after Layout).</summary>
		public float TopOf(int piShown) => mOTops[piShown];

		/// <summary>The first shown line reaching below pfY (after Layout): the first one to draw for a view scrolled to pfY.</summary>
		public int FirstBelow(float pfY)
		{
			int liLow = 0;
			int liHigh = mOTops.Count - 1;
			int liFound = mOTops.Count;

			while (liLow <= liHigh)
			{
				int liMid = (liLow + liHigh) / 2;
				float lfBottom = liMid + 1 < mOTops.Count ? mOTops[liMid + 1] : Height;

				if (lfBottom > pfY)
				{
					liFound = liMid;
					liHigh = liMid - 1;
				}
				else
					liLow = liMid + 1;
			}

			return liFound;
		}
	}
}
