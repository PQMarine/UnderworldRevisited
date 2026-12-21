namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT AN ITEM APPLIED TO A THING ASKS OF THE GAME AROUND IT (cleanup plan 2 phase G step G-b2, 2026-12-17): the line
	/// in the scroll, a thing's triggers set off, a trigger fired, a conversation. The first game's use seat
	/// answers (UWItemTargetUse's host over Interaction and the trap hosts); the rules that use it are engine-free -
	/// UWItemApplications.ApplySpike and UseKeyOfInfinity, UWTybalOrbRules.UseOrbRock and SmashOrb,
	/// UWEndgameRules.ApplyBones.
	/// </summary>
	public interface IUWItemActionHost
	{
		/// <summary>A line of string block 1 in the scroll.</summary>
		void Say(int piGeneralString);

		/// <summary>The thing's triggers of this kind set off by the player (IUWTrapVariant.SetOff).</summary>
		bool SetOff(UWTriggerKind peKind, UWObject pOThing);

		/// <summary>The trap chain of the trigger pOTrigger fired with no switch object (the first game's
		/// UWTriggerSystem.FireTraps).</summary>
		bool FireTrigger(UWObject pOTrigger);

		/// <summary>A conversation with pOPartner, which stands in no tile; conversation piConversation when it cannot
		/// talk.</summary>
		void TalkTo(UWNpc pOPartner, int piConversation);
	}

	/// <summary>
	/// Items applied to something: the spike on a door, the orb rock on Tybal's orb. Engine-free
	/// since 2026-09-18 (P3 of the engine separation), out of Interaction, which keeps the door
	/// component, the world spawns and the inventory. The oil flask and the rock hammer are both
	/// games' since twins Z4 (UWToolRules).
	/// </summary>
	public static class UWItemApplications
	{
		// String block 1, our numbering.
		private const int OnlyClosedDoorsMessage = 129;

		private const int DoorNowSpikedMessage = 130;

		/// <summary>The message a spiked door answers everything with - look as well as use.</summary>
		public const int DoorIsSpikedMessage = 132;

		/// <summary>The outcome of an application.</summary>
		public struct Result
		{
			/// <summary>False when the item does nothing on that target at all.</summary>
			public bool Handled;

			/// <summary>A line of string block 1, or -1 for none.</summary>
			public int MessageIndex;

			/// <summary>The applied item (spike, orb rock) is used up.</summary>
			public bool ItemUsed;

			/// <summary>The target changed (the inventory display follows).</summary>
			public bool TargetChanged;
		}

		/// <summary>
		/// The spike wedges a closed door: the door's owner field carries the spike from now
		/// on (UWObjectMechanics.FreshDoorSpikeOwner). An open door, and anything else in the
		/// world or carried, gets "You can only spike closed doors." (the spike's second half in
		/// USEITEMS.C, named in UWItemTargetRules, takes the closed door ids 0x140..0x147 only;
		/// pbDoorIsClosed false, 2026-10-15).
		/// </summary>
		public static Result SpikeDoor(UWObject pODoor, bool pbDoorIsClosed)
		{
			Result lOResult = new Result { MessageIndex = -1 };

			if (pODoor == null)
				return lOResult;

			lOResult.Handled = true;

			if (!pbDoorIsClosed)
			{
				lOResult.MessageIndex = OnlyClosedDoorsMessage;

				return lOResult;
			}

			pODoor.Owner = UWObjectMechanics.FreshDoorSpikeOwner;

			lOResult.MessageIndex = DoorNowSpikedMessage;
			lOResult.ItemUsed = true;
			lOResult.TargetChanged = true;

			return lOResult;
		}

		/// <summary>String block 1: "It seems to have no effect." (until 2026-10-11 declared
		/// twice here, as NoEffectMessage and NoEffectAtAllMessage).</summary>
		private const int NoEffectMessage = UWStringIds.NoEffectMessage;

		/// <summary>String block 1: "The orb is destroyed!"</summary>
		private const int OrbDestroyedMessage = 134;

		/// <summary>The class-7 picture the smashed orb leaves: offset 4 with a duration of 5
		/// (TybalsOrb_seg040_A12 pushes 4 and 5 into SpawnClass7Object).</summary>
		public const int OrbEffectObjectId = 0x1C0 + 4;

		/// <summary>
		/// The spike on a thing in the world, carried out (G-b2; UWItemTargetUse.fTrySpikeDoor until then): SpikeDoor with
		/// the door's closed state from the world's door (a door without one counts as closed), the line, the spike used up
		/// from the inventory when it went in.
		/// </summary>
		public static void ApplySpike(UWObject pOTarget, bool pbIsDoor, IUWDoors pIDoors, UWObject pOSpike,
			UWInventoryModel pOInventory, IUWItemActionHost pIHost)
		{
			IUWDoor lIDoor = pbIsDoor && pIDoors != null ? pIDoors.Find(pOTarget) : null;
			Result lOResult = SpikeDoor(pOTarget, pbIsDoor && (lIDoor == null || lIDoor.IsClosed));

			if (lOResult.MessageIndex >= 0)
				pIHost.Say(lOResult.MessageIndex);

			if (lOResult.ItemUsed && pOInventory != null)
				pOInventory.TryConsumeOne(pOSpike);
		}

		/// <summary>
		/// The Key of Infinity (its routine named in UWItemTargetRules, USEITEMS.C, read 2026-10-12): it works only on a wall panel (0x16E) whose
		/// texture is of the terrain type "textured door" (TERRAIN.DAT 0x0B, w64_types) - there the key is used up and the
		/// panel's open triggers fire (checkTrap kind 7); on anything else "It seems to have no effect.". Per user
		/// 2026-10-12, as the original. The core's since G-b2 (UWItemTargetUse.fTryKeyOfInfinity until then).
		/// </summary>
		public static void UseKeyOfInfinity(UWObject pOTarget, DataImport pOData, UWObject pOKey, UWInventoryModel pOInventory,
			IUWItemActionHost pIHost)
		{
			bool lbDoorPanel = pOTarget != null && pOTarget.ID == UWObjectIds.WallPanel && pOTarget.Texture != null
				&& pOData != null && pOData.Terrain != null && pOData.Terrain.IsLoaded
				&& pOData.Terrain.GetWallTerrain(pOTarget.Texture.Index) == UWTerrain.TerrainType.TexturedDoor;

			if (!lbDoorPanel)
			{
				pIHost.Say(UWStringIds.NoEffectMessage);

				return;
			}

			if (pOInventory != null)
				pOInventory.TryConsumeOne(pOKey);

			pIHost.SetOff(UWTriggerKind.Open, pOTarget);
		}

		/// <summary>
		/// The orb rock on something (TybalsOrb_seg040_A12).
		///
		/// On TYBALL'S ORB it says "The orb is destroyed!", leaves a class-7 picture where
		/// the orb stood, and both the orb and the rock are gone. On anything else it only
		/// says that it seems to have no effect - the rock survives that.
		/// </summary>
		public static Result UseOrbRock(UWObject pOTarget)
		{
			Result lOResult = new Result();

			if (pOTarget == null || pOTarget.ID != UWObjectMechanics.TyballOrbObjectId)
			{
				lOResult.Handled = true;
				lOResult.MessageIndex = NoEffectMessage;

				return lOResult;
			}

			lOResult.Handled = true;
			lOResult.MessageIndex = OrbDestroyedMessage;
			lOResult.ItemUsed = true;
			lOResult.TargetChanged = true;

			return lOResult;
		}

		/// <summary>
		/// Takes durability off the spike of a spiked, closed door. Returns true if the strike
		/// is used up by that - then the door itself takes nothing. damage_object
		/// (UnderworldExhumed combat/DAMAGE.C) sends the damage of a closed door 0x140-0x147 whose
		/// owner bit 0 is set to the spike while its strength (owner &gt;&gt; 1) is above 0. piDamage
		/// is what is left AFTER the quality class shift (UWDamageable, 2026-10-12; until then the
		/// full blow). A spike worn to 0 keeps the bit and takes nothing: the blow goes to the door.
		/// </summary>
		public static bool TryDamageDoorSpike(UWObject pODoor, bool pbDoorIsClosed, int piDamage)
		{
			if (pODoor == null || !pbDoorIsClosed || !UWObjectMechanics.IsDoorSpiked(pODoor)
				|| UWObjectMechanics.GetDoorSpikeStrength(pODoor) <= 0)
				return false;

			int liLeft = UWObjectMechanics.GetDoorSpikeStrength(pODoor) - piDamage;

			UWObjectMechanics.SetDoorSpikeStrength(pODoor, liLeft);

			return true;
		}
	}
}
