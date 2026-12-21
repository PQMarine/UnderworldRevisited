namespace UWDataImport.UWData
{
	/// <summary>
	/// THE LOOK (cleanup plan 2 G-f3e-4a, D173 (a)): player_3dlook and inv_look of both games (uw1 ui/INTERACT.C:509 and
	/// :627, uw2 :416 and :530), in their order. In the world: the look's lines (the seat's: the description from the
	/// thing's picture, a gravestone's or a window's picture), then - when the look searches (the look mode lit, or the
	/// modern scheme's deliberate look) - the trap search by the game (DetectedTrap with the Search skill) with the
	/// session's question, the disarm on yes (RemoveTrap with the Traps skill), and the look trigger once it is answered
	/// (checkTrap with mode 5); without a found trap the trigger at once. In the pack: the look trigger FIRST, then the
	/// description with the Lore roll and a book's text (the seat's). Until this step the first game's UWLookService and
	/// the second game's UWWorldViewUw2 and UWGameScreenUw2 each ran this order, the first game's pack look without its
	/// trigger.
	/// </summary>
	public sealed class UWSessionLook
	{
		private readonly UWGameSession mOSession;

		public UWSessionLook(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		/// <summary>The look at a thing in the world (player_3dlook); pbSearches whether the trap search runs.</summary>
		public void LookAtWorld(UWObject pOThing, bool pbSearches)
		{
			IUWUseScene lIScene = mOSession.Use.Scene;

			if (pOThing == null || lIScene == null)
				return;

			lIScene.SayLook(pOThing);

			if (pbSearches && fSearch(pOThing, lIScene))
				return;

			fLookTrigger(pOThing, lIScene);
		}

		/// <summary>The look at a carried thing (inv_look): its look trigger, then its description.</summary>
		public void LookAtCarried(UWObject pOThing)
		{
			IUWUseScene lIScene = mOSession.Use.Scene;

			if (pOThing == null || lIScene == null)
				return;

			fLookTrigger(pOThing, lIScene);
			lIScene.SayCarriedLook(pOThing);
		}

		/// <summary>
		/// RECTLOOK WITH LOOK -1, the use of a bridge, a gravestone or a plaque (UseRect's minor 2; uw1 obj/LOOK.C:262, uw2
		/// the same): the bridge is the core's - with its flags at 2 or more the floor texture they name ("You see ..."
		/// as look_nothing words it), else "You see a bridge." (the first game's 0xAB, the second's 0xBA); the gravestone and
		/// the plaque are the seat's (the picture, the inscription). Until G-f3e-4a the first game's bridge said nothing
		/// and the second game's looked at it.
		/// </summary>
		public void RectLook(UWObject pOThing)
		{
			IUWUseScene lIScene = mOSession.Use.Scene;

			if (pOThing == null || lIScene == null)
				return;

			if ((pOThing.ID & 0xF) != BridgeClass)
			{
				lIScene.RectLook(pOThing);
				return;
			}

			string lsFloor = pOThing.Flags >= FirstTexturedBridgeFlags ? fBridgeFloor(pOThing.Flags) : null;

			if (lsFloor != null)
				lIScene.SayLine(UWItemDescriptions.DescribeChunk(lsFloor, mOSession.World.Data));
			else if (pOThing.Flags < FirstTexturedBridgeFlags)
				lIScene.Say(mOSession.Game.Use.BridgeString);
		}

		/// <summary>The bridge's class among the decals (0x164).</summary>
		public const int BridgeClass = 4;

		/// <summary>From these flags on a bridge carries the floor texture it names (OBJ_FLAGS &gt;= 2).</summary>
		public const int FirstTexturedBridgeFlags = 2;

		/// <summary>The block 10 name of the floor texture the bridge's flags name (look_nothing: 0x1FE minus the texture,
		/// ours one higher), null without data.</summary>
		private string fBridgeFloor(int piFlags)
		{
			UWLevel lOLevel = mOSession.World.CurrentLevel;
			DataImport lOData = mOSession.World.Data;
			int liSlot = mOSession.Game.Use.BridgeTextureSlot(piFlags);

			if (lOLevel == null || lOData == null || lOLevel.TextureInfos == null || liSlot < 0 || liSlot >= lOLevel.TextureInfos.Length)
				return null;

			try
			{
				return lOData.GetTextureDescription(FloorNameBase - lOLevel.TextureInfos[liSlot]);
			}
			catch
			{
				return null;
			}
		}

		/// <summary>look_nothing's floor: 0x1FE minus the texture, in our numbering one higher.</summary>
		private const int FloorNameBase = 0x1FE + 1;

		/// <summary>DetectedTrap and wyorn: a trap found in the thing's chain asks whether to disarm it; the disarm on yes,
		/// the look trigger after either answer. False when nothing was found (or a question stands).</summary>
		private bool fSearch(UWObject pOThing, IUWUseScene pIScene)
		{
			if (mOSession.Prompt.IsAsking || !mOSession.Game.Traps.DetectsTrap(mOSession, pOThing, fSkill(UWPlayerData.Skill.Search)))
				return false;

			return mOSession.Prompt.Ask(mOSession.Game.Traps.TrapFoundQuestion(mOSession.World.Data), pbYes =>
			{
				if (pbYes)
					pIScene.DisarmTrap(pOThing, fSkill(UWPlayerData.Skill.Traps));

				fLookTrigger(pOThing, pIScene);
			});
		}

		/// <summary>checkTrap with mode 5: the thing's look triggers, a hidden one only for the Search its z asks.</summary>
		private void fLookTrigger(UWObject pOThing, IUWUseScene pIScene)
		{
			IUWTrapHosts lIHosts = pIScene.TrapHosts;

			if (lIHosts != null)
				mOSession.Game.Traps.SetOff(UWTriggerKind.Look, pOThing, -1, -1, UWTrapRules.Setter.Player,
					fSkill(UWPlayerData.Skill.Search), lIHosts);
		}

		private int fSkill(UWPlayerData.Skill peSkill)
		{
			UWPlayerVitals lOVitals = mOSession.PlayerState.Vitals;

			return lOVitals != null ? lOVitals.GetSkill(peSkill) : 0;
		}
	}
}
