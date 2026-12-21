using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// Inventory data model: eleven equipment slots, one per UWArmorItemMap.BodySlot
	/// (helmet/chest/gloves/legs/boots, which get a paperdoll graphic in UWCharacter, plus two
	/// rings and four hand places) plus a backpack with 8 fixed places (like the Backpack0-7
	/// slots from the documented PLAYER.DAT format). Taken over from a savegame via
	/// LoadFromPlayerData and handed back for saving via GetSavegameEquipment.
	///
	/// Sits on the same GameObject as Interaction (created from there via AddComponent when
	/// needed, see Interaction.Awake) - no manual wiring in the scene required.
	/// </summary>
	public sealed partial class UWInventoryModel
	{
		private readonly Func<DataImport> mFData;

		private readonly Func<UWLevel> mFLevel;

		/// <param name="pFData">The game data, asked each time (it can be replaced by loading).</param>
		/// <param name="pFLevel">The current level, for resolving container contents.</param>
		public UWInventoryModel(Func<DataImport> pFData, Func<UWLevel> pFLevel)
		{
			mFData = pFData;
			mFLevel = pFLevel;
		}

		private DataImport fData => mFData != null ? mFData() : null;

		private UWLevel fLevel => mFLevel != null ? mFLevel() : null;

		public const int BackpackSize = 8;

		/// <summary>Original: an opened container shows its contents in exactly the same
		/// grid as the backpack (see the UWGameUI.ContainerInventory panel, placed congruent with
		/// the backpack grid) - this is the visible WINDOW SIZE, not the
		/// capacity: a container can hold more contents (from the original level state, see
		/// UWObject.EnsureContentsLoaded), which are then paged through via ContainerScrollOffset.
		/// The real limit is the weight and the item type, see UWContainerCapacity.</summary>
		public const int ContainerSlotCount = 8;

		/// <summary>Why the last attempt to put something into a container failed - read by the
		/// UI to print the matching original message. Fits after a successful attempt.</summary>
		public UWContainerCapacity.ResultEnum LastContainerRejection { get; private set; }
			= UWContainerCapacity.ResultEnum.Fits;

		/// <summary>The container of the last rejection, for the message.</summary>
		public UWObject LastContainerRejectionContainer { get; private set; }

		/// <summary>Clears the last refusal before a put, so a put that fails without a container's refusal says no old
		/// one (the second game's screen, 2026-11-25: not every drop path resets it).</summary>
		public void ForgetContainerRejection()
		{
			LastContainerRejection = UWContainerCapacity.ResultEnum.Fits;
			LastContainerRejectionContainer = null;
		}

		/// <summary>Type and weight test in one place; remembers the reason for the UI.</summary>
		private bool fContainerAccepts(UWObject pOContainer, UWObject pOItem, UWObject pOReplaced = null)
		{
			UWContainerCapacity.ResultEnum leResult =
				UWContainerCapacity.Check(pOContainer, pOItem, fData, pOReplaced);

			LastContainerRejection = leResult;
			LastContainerRejectionContainer = leResult == UWContainerCapacity.ResultEnum.Fits
				? null : pOContainer;

			return leResult == UWContainerCapacity.ResultEnum.Fits;
		}

		/// <summary>
		/// Every carried container AROUND pOReceiver must have room for the item as well
		/// (UWContainerCapacity.HasRoomFor; ItemFitsSlot's loop over the open bags for a slot inside
		/// the open bag, 2026-10-15). A refusal names the receiving container, as the original's
		/// "The ... is too full." does. True when pOReceiver lies in no carried container.
		/// </summary>
		private bool fEnclosersHaveRoom(UWObject pOReceiver, UWObject pOItem, UWObject pOReplaced = null)
		{
			List<UWObject> lOAround = fFindEnclosers(pOReceiver);

			if (lOAround == null)
				return true;

			foreach (UWObject lOOuter in lOAround)
			{
				if (UWContainerCapacity.HasRoomFor(lOOuter, pOItem, fData, pOReplaced))
					continue;

				LastContainerRejection = UWContainerCapacity.ResultEnum.TooHeavy;
				LastContainerRejectionContainer = pOReceiver;

				return false;
			}

			return true;
		}

		/// <summary>How deep the search for the containers around a thing goes - a guard against a
		/// chain running in a circle, as the weight's (UWInventoryWeight).</summary>
		private const int MaxEncloserDepth = 16;

		/// <summary>The carried containers that hold pOThing, innermost first; null when it lies
		/// in none (in the pack, worn, or not carried). Only resolved contents are searched.</summary>
		private List<UWObject> fFindEnclosers(UWObject pOThing)
		{
			List<UWObject> lOPath = new List<UWObject>();

			foreach (UWObject lORoot in Backpack)
			{
				if (fFindPath(lORoot, pOThing, lOPath))
					return lOPath.Count > 0 ? lOPath : null;
			}

			foreach (UWObject lORoot in EquipSlots)
			{
				if (fFindPath(lORoot, pOThing, lOPath))
					return lOPath.Count > 0 ? lOPath : null;
			}

			return null;
		}

		/// <summary>Depth first: true when pOThing is pOAt or lies inside it; the containers on the
		/// way are added innermost first.</summary>
		private static bool fFindPath(UWObject pOAt, UWObject pOThing, List<UWObject> pOPath, int piDepth = 0)
		{
			if (pOAt == null || piDepth > MaxEncloserDepth)
				return false;

			if (pOAt == pOThing)
				return true;

			if (pOAt.Contents == null)
				return false;

			foreach (UWObject lOChild in pOAt.Contents)
			{
				if (fFindPath(lOChild, pOThing, pOPath, piDepth + 1))
				{
					pOPath.Add(pOAt);
					return true;
				}
			}

			return false;
		}

		public UWObject[] EquipSlots { get; } = new UWObject[Enum.GetValues(typeof(UWArmorItemMap.BodySlot)).Length];

		public UWObject[] Backpack { get; } = new UWObject[BackpackSize];

		/// <summary>
		/// Which hand slot is the combat hand: the right hand for a right-hander, the left hand
		/// for a left-hander. UW.EXE reads the weapon from inventory slot 8 minus bit 0 of player
		/// byte 0x64 (set = right-handed), see UWPlayerData.IsLeftHanded. Until 2026-09-14 this
		/// was fixed to the right hand. See UWClassicPanelClick.fTogglesFight for the usage.
		/// </summary>
		public UWArmorItemMap.BodySlot MainHandSlot
		{
			get { return IsLeftHanded ? UWArmorItemMap.BodySlot.LeftHandSlot : UWArmorItemMap.BodySlot.RightHandSlot; }
		}

		/// <summary>
		/// Handedness of the character, set from the save game or character creation
		/// (UWCharacter.Init); bit 0 of PLAYER.DAT 0x64 (set = right-handed).
		///
		/// THE STATUS PASS NEEDS IT: PlayerStatusUpdate_ovr133_784 reads the weapon from
		/// inventory slot 8 minus that bit and the SHIELD from slot 7 plus it (labels 7EB and
		/// 887), so the two hands are not interchangeable. Without it the shield's armour and
		/// the weapon skill of the defence would come from the wrong hand. (Moved from
		/// IUWEquipment, deleted in cleanup step 3.6, 2026-10-17.)
		/// </summary>
		public bool IsLeftHanded { get; set; }

		/// <summary>
		/// The item that currently "sticks to the pointer" via original dragging (UWItemDrag). It is
		/// removed from its origin place IMMEDIATELY when the drag starts (not just hidden visually) -
		/// confirmed against the original: a dragged item is no longer in the backpack/equipped and
		/// therefore has no weight any more. Backpack/EquipSlots are thus the complete truth
		/// during a drag, no special handling in the UI required.
		/// </summary>
		public UWObject CursorItem { get; private set; }

		/// <summary>Original: the currently opened container (bag/chest/...), no matter whether it
		/// is currently in the backpack or still standing in the world - Contents (see UWObject) is
		/// valid independently of the current location of the container object itself. Null
		/// if none is open. See TryOpenContainer/CloseContainer.</summary>
		public UWObject OpenContainer { get; private set; }

		/// <summary>Original: index of the first visible container content in the 8-slot window
		/// (see ContainerSlotCount) - 0 right after opening, changeable via ScrollContainer
		/// as long as there are more contents than the window can show.</summary>
		public int ContainerScrollOffset { get; private set; }

		/// <summary>Fires on every actual change (not on failed
		/// attempts) - UWCharacter and the inventory UI hook in here.</summary>
		public event Action InventoryChanged;

		/// <summary>
		/// True while InventoryChanged is raised for a change after which the original runs NO
		/// status pass (FixPlayerEquips): opening, closing and scrolling a container, and a light
		/// that only burned down a point (UnderworldExhumed BAGS.C, PLAYTIME.C DegradeLights - the
		/// pass comes only when a light goes out). Every other change is one where the original
		/// runs it, and that is where a worn curse strikes (UWCharacter, since 2026-10-12).
		/// </summary>
		public bool IsQuietChange { get; private set; }

		/// <summary>InventoryChanged for a change without a status pass - see IsQuietChange.</summary>
		private void fRaiseQuietChange()
		{
			IsQuietChange = true;

			try
			{
				InventoryChanged?.Invoke();
			}
			finally
			{
				IsQuietChange = false;
			}
		}

		/// <summary>
		/// Difference between the load the savegame records and our own sum -
		/// captured once on loading.
		///
		/// WHY THERE IS ONE (read 2026-09-25): the original never recomputes the load. PLAYER.DAT
		/// 0x4A is a running total - loaded with the save, raised by the weight of whatever goes
		/// into the inventory (the insert routines of overlays 117, 120 and 121), lowered by the
		/// inventory removal, set to 0 only by Armageddon. The weight of one
		/// object (ovr120_DDD) is the mass times the count for a stack below 512, else the mass
		/// plus everything linked below it (ovr117_FD1) - the same sum as UWInventoryWeight,
		/// which a scan of every save folder confirmed. So whatever changes an object's weight
		/// in place leaves the total behind for good: a wand weighs nothing, its spell object
		/// four tenths, and when an empty wand loses the spell object (MagicChargeUpdate only
		/// unlinks and frees it) the four stay counted - see KeepWeightOf. That is how
		/// Henrietta's original save carries 414 where the objects sum to 404.
		///
		/// Carried along, the offset makes our display the original's: it matches at the
		/// start and follows every movement, because only our sum changes. Saving writes the
		/// total back (UWSavegameWriter), as the original does.
		/// </summary>
		public int WeightOffsetTenthStones { get; private set; }

		/// <summary>An object leaves the inventory without passing the original's removal - its
		/// weight stays in the running total (see WeightOffsetTenthStones).</summary>
		public void KeepWeightOf(UWObject pOObject, UWCommonObjectProperties pOProperties)
		{
			if (pOObject != null && pOProperties != null)
				WeightOffsetTenthStones += UWInventoryWeight.GetItemTenthStones(pOObject, pOProperties);
		}

		/// <summary>An object changes its weight in place (the bowl that becomes the stew): the
		/// running total keeps the weight it had before.</summary>
		public void KeepWeightChange(int piBeforeTenthStones, int piAfterTenthStones)
		{
			WeightOffsetTenthStones += piBeforeTenthStones - piAfterTenthStones;
		}

		/// <summary>The carried load in tenth-stones. What hangs at the pointer does not count -
		/// it is no longer in any place.</summary>
		public int GetCarriedTenthStones(UWCommonObjectProperties pOProperties)
		{
			if (pOProperties == null)
				return 0;

			int liSum = UWInventoryWeight.GetTotalTenthStones(Backpack, pOProperties)
				+ UWInventoryWeight.GetTotalTenthStones(EquipSlots, pOProperties);

			return liSum + WeightOffsetTenthStones;
		}

		/// <summary>
		/// Does an item still fit within the carrying capacity - maximum load from the player data against
		/// the carried load, the same calculation as the display (UWInventoryWeight.RemainingTenthStones)?
		/// piCount &gt; 0 weighs only that many pieces of a stack; 0 the whole item including
		/// contents. Without data nothing is refused.
		/// </summary>
		public bool CanCarry(UWObject pOItem, int piCount = 0)
		{
			if (pOItem == null || fData == null)
				return true;

			IUWInventoryVariant lOVariant = fVariant;
			int liLimit = lOVariant != null ? lOVariant.CarryLimit(fData) : fData.Session.PlayerState.Record.CharacterUw1 != null ? fData.Session.PlayerState.Record.CharacterUw1.MaxWeight : -1;

			if (liLimit < 0)
				return true;

			UWCommonObjectProperties lOProperties = fData.CommonObjectProperties;

			if (lOProperties == null)
				return true;

			// A CONTAINER FROM THE WORLD weighs with its contents - but those are only resolved on
			// first use. Without this the first pick-up of a full bag counted only the bag, so it could
			// be taken although it was too heavy, and only later tries were refused (per user, bag on
			// level 3, 2026-09-17). The whole tree since 2026-11-05: a full bag in the bag weighs too.
			fAdoptFromWorld(pOItem);

			int liWeight = UWInventoryWeight.GetItemTenthStones(pOItem, lOProperties);

			if (piCount > 0 && UWStackRules.Count(pOItem) > piCount)
			{
				UWCommonObjectProperties.Entry lOEntry;

				liWeight = lOProperties.TryGet(pOItem.ID, out lOEntry) ? lOEntry.MassTenthStones * piCount : 0;
			}

			return liWeight <= liLimit - GetCarriedTenthStones(lOProperties);
		}

		/// <summary>
		/// Takes over equipment and backpack from a loaded savegame.
		///
		/// The order of the eleven equipment places in the savegame differs from that of
		/// our paperdoll, hence the mapping table. The two "shoulder" places of the
		/// original are the circular areas next to the head, for us the off hands.
		/// </summary>
		/// <summary>Counts the loads from a save game - the modern action bar resolves its paths
		/// only after the inventory they point into has come in (UWModernActionBar).</summary>
		public int LoadCount { get; private set; }

		/// <summary>The carried things at the top: the backpack, the equipment, the pointer's (the order the level loader's
		/// chain of them took; their numbers go back to a level in it, UWCarriedSlots.ReturnSlots).</summary>
		public List<UWObject> CarriedRoots()
		{
			List<UWObject> lOChain = new List<UWObject>();

			foreach (UWObject lOObject in Backpack)
			{
				if (lOObject != null)
					lOChain.Add(lOObject);
			}

			foreach (UWObject lOObject in EquipSlots)
			{
				if (lOObject != null)
					lOChain.Add(lOObject);
			}

			if (CursorItem != null)
				lOChain.Add(CursorItem);

			return lOChain;
		}

		public void LoadFromPlayerData(UWPlayerData pOPlayer)
		{
			if (pOPlayer == null || !pOPlayer.IsLoaded)
				return;

			LoadFromSlots(pOPlayer.IsLeftHanded, pOPlayer.Equipment, pOPlayer.Backpack, pOPlayer.CarriedWeight);
		}

		/// <summary>
		/// Takes over equipment (in the save's order of the eleven places) and backpack, the hand and
		/// the carried weight (the running total at 0x4A) - from the first game's UWPlayerData or the
		/// second game's workspace (UWInventoryWorkspace, UW2 plan phase 3 step 3).
		/// </summary>
		public void LoadFromSlots(bool pbLeftHanded, UWObject[] pOEquipment, UWObject[] pOBackpack, int piCarriedWeight)
		{
			LoadCount++;

			IsLeftHanded = pbLeftHanded;

			for (int liSlot = 0; liSlot < msSavegameSlotMap.Length && liSlot < pOEquipment.Length; liSlot++)
			{
				UWObject lOItem = pOEquipment[liSlot];

				if (lOItem != null)
					EquipSlots[(int)msSavegameSlotMap[liSlot]] = lOItem;
			}

			for (int liSlot = 0; liSlot < Backpack.Length && liSlot < pOBackpack.Length; liSlot++)
				Backpack[liSlot] = pOBackpack[liSlot];

			// Capture the reconciliation once, while nothing has been moved yet.
			if (fData != null && piCarriedWeight > 0)
			{
				WeightOffsetTenthStones = 0;
				WeightOffsetTenthStones = piCarriedWeight
					- GetCarriedTenthStones(fData.CommonObjectProperties);
			}

			// Without the signal the paperdoll stays empty until something else touches the
			// inventory - UWCharacter only rebuilds it on InventoryChanged.
			InventoryChanged?.Invoke();

			ApplyCarriedLight();
		}

		/// <summary>The running game's inventory steps (IUWInventoryVariant): the first game's
		/// UWArmorItemMap without data.</summary>
		private IUWInventoryVariant fVariant => fData != null && fData.GameData != null && fData.GameData.Profile != null
			? fData.GameData.Profile.Inventory : null;

		/// <summary>Whether the item fits the place (ItemFitsSlot's paperdoll part).</summary>
		public bool Fits(UWObject pOItem, UWArmorItemMap.BodySlot peSlot)
		{
			return fFits(pOItem, peSlot);
		}

		private bool fFits(UWObject pOItem, UWArmorItemMap.BodySlot peSlot)
		{
			IUWInventoryVariant lOVariant = fVariant;

			// NO SAME-WEAPON TEST HERE: ItemFitsSlot's cont test (uw1 inv/INVPANEL.C:584, the thing already in the hand of
			// the same item) read as a refusal (cleanup plan 2, K14, 2026-11-28), but the original swaps two longswords on
			// the weapon hand (per user on the original the same day) - the swap takes the held one first, so the test never
			// sees it. Taken out again; only the stack part stays (the variants).

			return lOVariant != null
				? lOVariant.FitsBodySlot(pOItem, peSlot, MainHandSlot, fData.ObjectClassProperties)
				: UWArmorItemMap.Fits(pOItem, peSlot);
		}

		private bool fPreferredSlot(UWObject pOItem, out UWArmorItemMap.BodySlot peSlot)
		{
			IUWInventoryVariant lOVariant = fVariant;

			return lOVariant != null
				? lOVariant.TryGetPreferredBodySlot(pOItem, fData.ObjectClassProperties, out peSlot)
				: UWArmorItemMap.TryGetPreferredSlot(pOItem, out peSlot);
		}

		/// <summary>Is the item in one of the four hand places?</summary>
		public bool IsInHandSlot(UWObject pOItem)
		{
			if (pOItem == null)
				return false;

			foreach (UWArmorItemMap.BodySlot leSlot in mOHandSlots)
			{
				if (EquipSlots[(int)leSlot] == pOItem)
					return true;
			}

			return false;
		}

		// ------------------------------------------------- Burning down

		/// <summary>
		/// Lets the burning light sources in the four hand places burn down - the original's
		/// UpdateInventoryLightSources_seg028_2985_3B6, read 2026-09-24.
		///
		/// THE RATE is the light table's first byte, which we call the DURATION (lantern 10,
		/// torch 3, candle 12, taper 0), indexed by the object number AND 0xF - for the four lit
		/// ones that is their own entry. Zero never burns down. (Until then this was an open
		/// choice against the reference's class index; the original settles it for the duration.)
		///
		/// THE COUNT IS NOT PER LIGHT but the player tick's own counter, 1 to 24 (piCounter,
		/// UWPlayerVitals.TickInCycle): a point is due when the counter divides by the rate. So a
		/// torch loses eight points per 24 ticks, while the lantern burns at 10 and 20 only and the
		/// candle at 12 and 24 - two each. From 2026-09-05 ours counted each light on its own so
		/// that lighting and dousing between deductions would not keep a torch whole (per user);
		/// the original has that gap, and per user it stays as in the original.
		///
		/// piTicks is 1 for the player tick. Sleep passes its hours times 180 with counter 0,
		/// which makes 1 + hours * 180 / rate points (Sleep_ovr143_D1F).
		///
		/// A light whose quality is not above the points due goes out: quality zero, back to the
		/// unlit object (LightBurnedOut switches the number and the picture).
		/// </summary>
		public void BurnTick(int piTicks, int piCounter)
		{
			bool lbChanged = false;
			bool lbWentOut = false;

			foreach (UWArmorItemMap.BodySlot leSlot in mOHandSlots)
			{
				UWObject lOItem = EquipSlots[(int)leSlot];

				if (lOItem == null || !UWObjectMechanics.IsLitLight(lOItem.ID))
					continue;

				int liRate = fGetBurnTicks(lOItem.ID);

				if (liRate <= 0)
					continue;

				int liPoints = piCounter % liRate == 0 ? 1 : 0;

				if (piTicks > 1)
					liPoints += piTicks / liRate;

				if (liPoints == 0)
					continue;

				lbChanged = true;

				int liLast = UWGameSession.Current.Game.Objects.BurntOutQuality;

				if (lOItem.Quality - liLast > liPoints)
				{
					lOItem.Quality = (ushort)(lOItem.Quality - liPoints);

					continue;
				}

				lOItem.Quality = (ushort)liLast;
				lbWentOut = true;

				LightBurnedOut?.Invoke(lOItem);
			}

			if (!lbChanged)
				return;

			ApplyCarriedLight();

			// Only a light that went out makes the status pass (DegradeLights' result).
			if (lbWentOut)
				NotifyChanged();
			else
				fRaiseQuietChange();
		}

		/// <summary>How many ticks a quality point of this light source lasts. Zero means:
		/// it never burns down.</summary>
		private int fGetBurnTicks(int piObjectId)
		{
			if (fData == null
				|| fData.ObjectProperties == null)
				return 0;

			return fData.ObjectProperties.GetLightDuration(piObjectId);
		}

		/// <summary>A light source has burned down. Whoever knows the image puts it out -
		/// switching the object number along with the image lives in UWItemDrag.</summary>
		public event System.Action<UWObject> LightBurnedOut;

		/// <summary>Tells the UI that something in the inventory has changed. For
		/// changes TO the item itself - a doused lantern changes its image without
		/// changing its place, and would otherwise still look lit.</summary>
		public void NotifyChanged()
		{
			InventoryChanged?.Invoke();
		}

		/// <summary>
		/// Clears away everything the player character carries - equipment, backpack, what hangs
		/// at the pointer and an open container. For Armageddon (see UWMiscSpell), the
		/// only thing in the game that does this.
		///
		/// The items are not dropped but cease to exist - exactly as
		/// the reference describes it (playerdat.ClearInventory).
		/// </summary>
		public void ClearAll()
		{
			for (int liAt = 0; liAt < EquipSlots.Length; liAt++)
				EquipSlots[liAt] = null;

			for (int liAt = 0; liAt < Backpack.Length; liAt++)
				Backpack[liAt] = null;

			CursorItem = null;
			CloseAllContainers();
			ContainerScrollOffset = 0;

			// Armageddon, the one caller that empties everything, sets the original's running
			// load to 0 - so nothing of the reconciliation may stay behind.
			WeightOffsetTenthStones = 0;

			ApplyCarriedLight();

			InventoryChanged?.Invoke();
		}

		/// <summary>
		/// Sets the carried light from a burning light source at the pointer or in one of the
		/// four hand places, because only there may a burning one lie; without one the light goes out.
		///
		/// This also takes over a burning light source from the savegame (see
		/// LoadFromPlayerData): whoever leaves their game with a lit lantern finds it burning
		/// again on loading - until 2026-09-05 it stayed dark for us.
		/// </summary>
		public void ApplyCarriedLight()
		{
			int liObjectId = fFindCarriedLight(out UWArmorItemMap.BodySlot? leSlot);

			CarriedLightChanged?.Invoke(new CarriedLight(liObjectId, leSlot, IsLeftHanded));
		}

		/// <summary>Raised whenever the carried light may have changed, with the burning light source that should shine
		/// (ObjectId 0 for none) and where it lies. The host turns the light on or off and places it.</summary>
		public event Action<CarriedLight> CarriedLightChanged;

		/// <summary>
		/// THE CARRIED LIGHT AND WHERE IT BURNS (per user 2026-12-05: in Remastered the light shines from the side it is
		/// carried on): the burning light source that gives the carried light (GetCarriedLightObjectId, 0 for none), the
		/// hand place it burns in - null on the pointer and with none - and the character's handedness, for the side of a
		/// light on the pointer (the main hand) and of a light spell (the other hand). Which source counts is the search's
		/// below, not the host's.
		/// </summary>
		public readonly struct CarriedLight
		{
			public readonly int ObjectId;

			public readonly UWArmorItemMap.BodySlot? Slot;

			public readonly bool IsLeftHanded;

			public CarriedLight(int piObjectId, UWArmorItemMap.BodySlot? peSlot, bool pbLeftHanded)
			{
				ObjectId = piObjectId;
				Slot = peSlot;
				IsLeftHanded = pbLeftHanded;
			}

			/// <summary>On the pointer: a burning light there counts before the hand places.</summary>
			public bool IsOnPointer => ObjectId > 0 && Slot == null;

			/// <summary>In a hand place on the left: the left hand or the left shoulder.</summary>
			public bool IsInLeftPlace => Slot == UWArmorItemMap.BodySlot.LeftHandSlot || Slot == UWArmorItemMap.BodySlot.LeftOffHandSlot;
		}

		/// <summary>
		/// A BURNING LIGHT SOURCE ONLY BURNS IN A HAND PLACE. Put anywhere else in the inventory -
		/// backpack, container, body slot - it goes out and turns back into its unlit number, the
		/// remaining fuel intact (per user on the original, 2026-09-18: "if you put a burning light
		/// source into the inventory it goes out"). On the pointer it keeps burning, a picked-up
		/// burning lantern stays lit (per user, 2026-09-05).
		///
		/// Until 2026-09-18 it was quietly wrong here: a lit torch in the backpack gave no light,
		/// because GetCarriedLightObjectId only looks at the pointer and the hand places, and did
		/// not burn down either, because BurnTick walks the same places - so it kept forever.
		/// </summary>
		public void ExtinguishOutsideHand(UWObject pOItem)
		{
			if (pOItem == null || IsInHandSlot(pOItem))
				return;

			DataImport lOData = mFData != null ? mFData() : null;

			if (UWObjectMechanics.Extinguish(pOItem, lOData != null ? lOData.Textures : null))
				ApplyCarriedLight();
		}

		/// <summary>
		/// THE CARRIED LIGHT ANEW AFTER EVERY DROP FROM THE POINTER (per user 2026-12-19: in the second game's classic scheme a
		/// burning light sphere put into a hand slot stayed dark, the picture lit; the first game's classic drop and the
		/// modern bags called ApplyCarriedLight themselves, the second game's classic screen did not). The original
		/// recomputes the light in the inventory's routines themselves (FixPlayerEquips in AddToInventory, AddToOccupiedSlot,
		/// SwapItemsInBag; uw1 and uw2 inv/), so the model does it for every caller of both games.
		/// </summary>
		private bool fRelight(bool pbDropped)
		{
			if (pbDropped)
				ApplyCarriedLight();

			return pbDropped;
		}

		/// <summary>
		/// Which burning light source gives the carried light: the one at the pointer first - in the
		/// original a picked-up burning lantern stays lit (per user, 2026-09-05) - then the first in a
		/// hand place. 0 if none burns.
		/// </summary>
		public int GetCarriedLightObjectId()
		{
			return fFindCarriedLight(out _);
		}

		/// <summary>The search of GetCarriedLightObjectId, with the hand place the light burns in (null on the pointer and
		/// with none). Of equally bright ones the first found counts: the pointer, then the hand places in the original's
		/// order (right shoulder, left shoulder, right hand, left hand).</summary>
		private int fFindCarriedLight(out UWArmorItemMap.BodySlot? peSlot)
		{
			peSlot = null;

			// THE BRIGHTEST ONE COUNTS, not the first one found: the original walks the four
			// places and keeps the maximum brightness (UW1_asm.asm ovr133_9C9, which then puts it
			// into the upper nibble of player byte 0x63). Taking the first meant that lighting a
			// candle next to a burning lantern DARKENED the room (per user, 2026-09-18).
			UWObjectProperties lOProperties = fData != null ? fData.ObjectProperties : null;

			int liBrightest = 0;
			int liBrightness = -1;

			if (CursorItem != null && UWObjectMechanics.IsLitLight(CursorItem.ID))
			{
				liBrightest = CursorItem.ID;
				liBrightness = lOProperties != null ? lOProperties.GetLightBrightness(CursorItem.ID) : 0;
			}

			foreach (UWArmorItemMap.BodySlot leSlot in mOHandSlots)
			{
				UWObject lOItem = EquipSlots[(int)leSlot];

				if (lOItem == null || !UWObjectMechanics.IsLitLight(lOItem.ID))
					continue;

				int liOwn = lOProperties != null ? lOProperties.GetLightBrightness(lOItem.ID) : 0;

				// Without the table every burning one is worth the same, and then the first found
				// wins, as it did before.
				if (liOwn > liBrightness)
				{
					liBrightest = lOItem.ID;
					liBrightness = liOwn;
					peSlot = leSlot;
				}
			}

			return liBrightest;
		}


		/// <summary>
		/// The equipment in savegame order - the inverse of what
		/// LoadFromPlayerData distributes on loading. For saving (see
		/// UWSavegameWriter).
		/// </summary>
		public UWObject[] GetSavegameEquipment()
		{
			UWObject[] lOResult = new UWObject[msSavegameSlotMap.Length];

			for (int liSlot = 0; liSlot < msSavegameSlotMap.Length; liSlot++)
				lOResult[liSlot] = EquipSlots[(int)msSavegameSlotMap[liSlot]];

			return lOResult;
		}

		/// <summary>Our paperdoll place for the original's slot number (0 helmet ... 4 boots, 5/6
		/// the shoulders, 7/8 the hands, 9/10 the rings), as the slot table in PLAYER.DAT counts.</summary>
		public static UWArmorItemMap.BodySlot FromSavegameSlot(int piSlot)
		{
			return msSavegameSlotMap[System.Math.Max(0, System.Math.Min(msSavegameSlotMap.Length - 1, piSlot))];
		}

		/// <summary>From the place in the savegame to our paperdoll place.</summary>
		private static readonly UWArmorItemMap.BodySlot[] msSavegameSlotMap =
		{
			UWArmorItemMap.BodySlot.Helmet,
			UWArmorItemMap.BodySlot.Chest,
			UWArmorItemMap.BodySlot.Gloves,
			UWArmorItemMap.BodySlot.Legs,
			UWArmorItemMap.BodySlot.Boots,
			UWArmorItemMap.BodySlot.RightOffHandSlot,
			UWArmorItemMap.BodySlot.LeftOffHandSlot,
			UWArmorItemMap.BodySlot.RightHandSlot,
			UWArmorItemMap.BodySlot.LeftHandSlot,
			UWArmorItemMap.BodySlot.RightRing,
			UWArmorItemMap.BodySlot.LeftRing
		};

		/// <summary>
		/// Takes part of a stack to the pointer without touching the stack itself -
		/// its count is only reduced.
		///
		/// This is how the original does it, and there is a visible reason: what hangs at the pointer
		/// weighs nothing. The carried load thus drops immediately on picking up, not only on
		/// dropping (per user, 2026-09-01).
		///
		/// For the WHOLE stack this is the wrong way - then it belongs out of its place like any other
		/// item, see BeginDragFrom*.
		/// </summary>
		public bool TakeFromStack(UWObject pOSource, int piCount)
		{
			// Only a real stack splits (UWStackRules.Count): a special property is one piece and
			// never comes apart.
			if (pOSource == null || piCount < 1 || piCount >= UWStackRules.Count(pOSource))
				return false;

			CursorItem = pOSource.CloneWithQuantity(piCount);

			if (CursorItem == null)
				return false;

			// The part taken keeps the stack's number, the rest gets a new one (ovr121_A14).
			UWCarriedSlots.OnSplit(pOSource, CursorItem);

			pOSource.Quantity = (ushort)(pOSource.Quantity - piCount);

			InventoryChanged?.Invoke();

			return true;
		}

		/// <summary>
		/// The four equivalent hand places. Only there may a burning light source lie.
		///
		/// The ORDER matters: right shoulder, left shoulder, right hand, left hand -
		/// this is how the original searches for a free place (per user, 2026-09-05). The two
		/// shoulders are for us the circular areas next to the head, i.e. the off-hand places.
		/// </summary>
		private static readonly UWArmorItemMap.BodySlot[] mOHandSlots =
		{
			UWArmorItemMap.BodySlot.RightOffHandSlot,
			UWArmorItemMap.BodySlot.LeftOffHandSlot,
			UWArmorItemMap.BodySlot.RightHandSlot,
			UWArmorItemMap.BodySlot.LeftHandSlot
		};

		/// <summary>Puts the item into the first free hand place. Returns false if
		/// all four are occupied - then the caller reports "Your hands are full."</summary>
		public bool TryPlaceInFreeHandSlot(UWObject pOItem)
		{
			if (pOItem == null)
				return false;

			foreach (UWArmorItemMap.BodySlot leSlot in mOHandSlots)
			{
				if (EquipSlots[(int)leSlot] != null)
					continue;

				EquipSlots[(int)leSlot] = pOItem;

				InventoryChanged?.Invoke();

				return true;
			}

			return false;
		}

		/// <summary>
		/// Takes one piece away from the item - a torch from a stack, for example.
		///
		/// For a stack the quantity drops, otherwise the item disappears from its
		/// place. The search covers backpack, equipment and open container.
		/// </summary>
		public bool TryConsumeOne(UWObject pOItem)
		{
			if (pOItem == null)
				return false;

			// A quantity field of 512 or more is not a count but a special link (an enchantment, a
			// spell) - UWStackRules. Counting it down left enchanted armour destroyed at the anvil
			// on the paper doll and broke its enchantment link (per user, 2026-09-17: the cap in
			// SAVE4 has 719).
			if (UWStackRules.TryTakeOne(pOItem))
			{
				InventoryChanged?.Invoke();

				return true;
			}

			for (int liSlot = 0; liSlot < Backpack.Length; liSlot++)
			{
				if (Backpack[liSlot] != pOItem)
					continue;

				Backpack[liSlot] = null;

				InventoryChanged?.Invoke();

				return true;
			}

			for (int liSlot = 0; liSlot < EquipSlots.Length; liSlot++)
			{
				if (EquipSlots[liSlot] != pOItem)
					continue;

				EquipSlots[liSlot] = null;

				InventoryChanged?.Invoke();

				return true;
			}

			if (OpenContainer != null && OpenContainer.Contents != null
				&& OpenContainer.Contents.Remove(pOItem))
			{
				InventoryChanged?.Invoke();

				return true;
			}

			// Also from a closed bag anywhere in the pack - where FindCarried finds ammunition.
			if (fRemoveFromCarriedContents(pOItem))
			{
				InventoryChanged?.Invoke();

				return true;
			}

			return false;
		}

		/// <summary>
		/// The item in that body slot, or null - what the rules need to know about the player's
		/// equipment (UWArmourProtection's status pass).
		///
		/// THE MODEL IS THE AUTHORITY (cleanup step 3.6, 2026-10-17): the rules take it directly.
		/// Until then they asked IUWEquipment (P2 of the engine separation, 2026-09-17), which both
		/// this model and the Unity inventory implemented - the inventory only forwarding here.
		/// </summary>
		public UWObject GetEquipped(UWArmorItemMap.BodySlot peSlot)
		{
			return EquipSlots[(int)peSlot];
		}

		/// <summary>
		/// The first carried item that matches, in the original's order (FindObjectInInventory_ovr120_21C,
		/// with its deepest mode as ammunition uses it): the eleven equipment slots in savegame
		/// order, then the backpack slots, then - slot by slot again - inside every container,
		/// depth first. So an arrow in a bag is found; before 2026-09-24 ours looked only at the
		/// backpack and the hands (per user: the original shoots from a bag).
		/// </summary>
		public UWObject FindCarried(Predicate<UWObject> pOMatch)
		{
			foreach (UWArmorItemMap.BodySlot leSlot in msSavegameSlotMap)
			{
				UWObject lOItem = EquipSlots[(int)leSlot];

				if (lOItem != null && pOMatch(lOItem))
					return lOItem;
			}

			foreach (UWObject lOItem in Backpack)
				if (lOItem != null && pOMatch(lOItem))
					return lOItem;

			foreach (UWArmorItemMap.BodySlot leSlot in msSavegameSlotMap)
			{
				UWObject lOFound = fFindInContents(EquipSlots[(int)leSlot], pOMatch);

				if (lOFound != null)
					return lOFound;
			}

			foreach (UWObject lOItem in Backpack)
			{
				UWObject lOFound = fFindInContents(lOItem, pOMatch);

				if (lOFound != null)
					return lOFound;
			}

			return null;
		}

		private static UWObject fFindInContents(UWObject pOContainer, Predicate<UWObject> pOMatch)
		{
			if (pOContainer == null || pOContainer.HasQuantity || pOContainer.Contents == null)
				return null;

			foreach (UWObject lOItem in pOContainer.Contents)
			{
				if (lOItem == null)
					continue;

				if (pOMatch(lOItem))
					return lOItem;

				UWObject lOFound = fFindInContents(lOItem, pOMatch);

				if (lOFound != null)
					return lOFound;
			}

			return null;
		}

		/// <summary>Takes the item out of whichever carried container holds it, at any depth.</summary>
		private bool fRemoveFromCarriedContents(UWObject pOItem)
		{
			foreach (UWObject lOItem in EquipSlots)
				if (fRemoveFromContents(lOItem, pOItem))
					return true;

			foreach (UWObject lOItem in Backpack)
				if (fRemoveFromContents(lOItem, pOItem))
					return true;

			return false;
		}

		private static bool fRemoveFromContents(UWObject pOContainer, UWObject pOItem)
		{
			if (pOContainer == null || pOContainer.HasQuantity || pOContainer.Contents == null)
				return false;

			if (pOContainer.Contents.Remove(pOItem))
				return true;

			foreach (UWObject lOInner in pOContainer.Contents)
				if (fRemoveFromContents(lOInner, pOItem))
					return true;

			return false;
		}

		public bool TryAddToBackpack(UWObject pOItem)
		{
			if (pOItem == null)
				return false;

			for (int i = 0; i < Backpack.Length; i++)
			{
				if (Backpack[i] == null)
				{
					Backpack[i] = pOItem;
					ExtinguishOutsideHand(pOItem);
					InventoryChanged?.Invoke();
					return true;
				}
			}

			return false;
		}

		public void RemoveFromBackpack(int piSlot)
		{
			if (piSlot < 0 || piSlot >= Backpack.Length || Backpack[piSlot] == null)
				return;

			Backpack[piSlot] = null;
			InventoryChanged?.Invoke();
		}

		/// <summary>Takes an equipment piece off the paperdoll without attaching it to the
		/// pointer - for everything that is CONSUMED instead of moved (see
		/// UWDragSource.Consume).</summary>
		public void RemoveFromEquip(UWArmorItemMap.BodySlot peSlot)
		{
			if (EquipSlots[(int)peSlot] == null)
				return;

			EquipSlots[(int)peSlot] = null;
			InventoryChanged?.Invoke();
		}

		/// <summary>Takes a piece out of the open container without attaching it to the pointer.
		/// The place is the VISIBLE one, i.e. offset by the scroll offset - exactly as in
		/// BeginDragFromContainer.</summary>
		public void RemoveFromContainer(int piSlot)
		{
			List<UWObject> lOContents = OpenContainer?.Contents;
			int liIndex = ContentIndexOfShown(lOContents, ContainerScrollOffset + piSlot);

			if (lOContents == null || piSlot < 0 || liIndex < 0 || liIndex >= lOContents.Count)
				return;

			lOContents.RemoveAt(liIndex);
			fClampContainerScrollOffset();
			InventoryChanged?.Invoke();
		}

		/// <summary>Starts an original drag from the backpack: the item disappears
		/// IMMEDIATELY from the backpack place and is then in CursorItem (see there).</summary>
		public void BeginDragFromBackpack(int piSlot)
		{
			if (piSlot < 0 || piSlot >= Backpack.Length || Backpack[piSlot] == null)
				return;

			CursorItem = Backpack[piSlot];
			Backpack[piSlot] = null;
			InventoryChanged?.Invoke();
		}

		/// <summary>Starts an original drag from an equipment slot (taking off): the
		/// item disappears IMMEDIATELY from the paperdoll and is then in CursorItem.</summary>
		public void BeginDragFromEquip(UWArmorItemMap.BodySlot peSlot)
		{
			UWObject lOItem = EquipSlots[(int)peSlot];

			if (lOItem == null)
				return;

			CursorItem = lOItem;
			EquipSlots[(int)peSlot] = null;
			InventoryChanged?.Invoke();
		}

		/// <summary>A thing went into a stack and is gone: the thing, then the stack it went into -
		/// for what points at single pieces (the modern action bar, UWModernActionBar).</summary>
		public event Action<UWObject, UWObject> ItemMerged;

		/// <summary>
		/// Puts the item from the pointer onto a stack of the same kind (see CanStack).
		///
		/// The QUALITY is the plain average of the two, rounded down, whatever the counts
		/// (AddToOccupiedSlot: (q1 + q2) >> 1, UnderworldExhumed INVPANEL.C, read 2026-10-11; the
		/// Exhumed audit's row 11). The user's savegame (2026-09-05) agrees: two torches with 40
		/// and 35 give a stack of two with 37. Until 2026-10-11 ours weighted it by the counts, which
		/// gives the same for two single pieces but not for a stack and a piece.
		/// </summary>
		public bool TryStackInto(UWObject pOTarget)
		{
			if (!CanStack(CursorItem, pOTarget, fData != null ? fData.CommonObjectProperties : null))
				return false;

			int liTargetCount = fGetCount(pOTarget);
			int liCursorCount = fGetCount(CursorItem);
			int liCount = liTargetCount + liCursorCount;

			pOTarget.Quality = (ushort)((pOTarget.Quality + CursorItem.Quality) >> 1);

			// A single piece without the quantity bit becomes a counted stack, as UW.EXE does.
			pOTarget.HasQuantity = true;
			pOTarget.Quantity = (ushort)liCount;
			UWCarriedSlots.OnMerged(CursorItem);
			ItemMerged?.Invoke(CursorItem, pOTarget);
			CursorItem = null;

			InventoryChanged?.Invoke();

			return true;
		}

		/// <summary>The missiles, sling stone to arrow (0x10 to 0x12): they stack whatever their
		/// quality (AddTogether).</summary>
		private const int FirstMissileObjectId = 0x10;

		private const int LastMissileObjectId = 0x12;

		/// <summary>
		/// THE QUALITY BAND (AddTogether, UnderworldExhumed INVPANEL.C, read 2026-10-11; the Exhumed
		/// audit's row 11): two qualities match when they lie in the same sixteen (quality >> 4), and
		/// a ruined piece (quality 0) only with another ruined one. Until 2026-10-11 ours compared
		/// the condition word's six steps (per user on the original, 2026-09-01 and 2026-09-05:
		/// differently worn things stay apart, two torches with 40 and 35 go together - both hold
		/// with the band as well).
		/// </summary>
		private static bool fQualitiesMatch(int piFirst, int piSecond)
		{
			return (piFirst >> 4) == (piSecond >> 4) && ((piFirst != 0 && piSecond != 0) || piFirst == piSecond);
		}

		/// <summary>
		/// Whether two items can be stacked, e.g. the thing at the pointer onto an existing stack.
		///
		/// The two match if they are the same object type, both carry a count (or are a single
		/// piece of a stackable kind), their qualities lie in the same band (fQualitiesMatch - not
		/// asked for the missiles) and they stay below 512 together. Enchanted pieces also stay on
		/// their own, otherwise a stack would waste the enchantment, and keys only stack if they
		/// open the same lock.
		/// </summary>
		public static bool CanStack(UWObject pOFirst, UWObject pOSecond, UWCommonObjectProperties pOProperties = null)
		{
			if (pOFirst == null || pOSecond == null)
				return false;

			if (pOFirst.ID != pOSecond.ID)
				return false;

			// A KIND THAT NEVER STACKS (IUWObjectVariant.NeverStacks: the second game's storage crystals, AddTogether
			// inv/INVPANEL.C:705; fixed 2026-11-29 after a player's report - two crystals of Talorus's plot merged and
			// averaged their codes, and the Bliy Skup Chamber refused them for good). The drop becomes a swap.
			if (UWGameSession.Current != null && UWGameSession.Current.Game.Objects.NeverStacks(pOFirst.ID))
				return false;

			bool lbMissile = pOFirst.ID >= FirstMissileObjectId && pOFirst.ID <= LastMissileObjectId;

			if (!lbMissile && !fQualitiesMatch(pOFirst.Quality, pOSecond.Quality))
				return false;

			// THE KIND MUST BE STACKABLE (COMOBJ.DAT byte 3 bits 6-7 not 1 or 3, AddTogether) - for
			// counted pieces too; until 2026-10-11 ours asked it only of a piece without the count.
			UWCommonObjectProperties.Entry lOKind;

			if (pOProperties != null && pOProperties.TryGet(pOFirst.ID, out lOKind) && !lOKind.StartsWithQuantity)
				return false;

			// A PIECE WITHOUT THE QUANTITY BIT stacks too if its kind is stackable (COMOBJ.DAT byte 3,
			// bit 6 clear, UWCommonObjectProperties.StartsWithQuantity - the reference checks the same bit
			// in uimanager_inventory) and it counts as one: two lockpicks, one of them without the bit,
			// stack in the original but did not in ours (per user, 2026-09-17). Without the table only
			// counted pieces stack, as before. A piece without the bit but with a value in the field
			// carries a link there (enchantment, contents) and never stacks.
			if (!fIsCountable(pOFirst, pOProperties) || !fIsCountable(pOSecond, pOProperties))
				return false;

			if (pOFirst.IsEnchanted || pOSecond.IsEnchanted)
				return false;

			// Keys to different locks do not stack (per user on the original,
			// 2026-09-13) - the lock ID is stored in the owner field (UWObjectMechanics.GetKeyId).
			// The reference does not check this.
			if (pOFirst.GetCategory() == UWObject.ObjectCategoryEnum.KeysLockpickLock
				&& UWObjectMechanics.GetKeyId(pOFirst) != UWObjectMechanics.GetKeyId(pOSecond))
				return false;

			// A special property (an enchantment on the piece itself) never joins a pile, as
			// AddTogether refuses the 0x200 bit on either side (INVPANEL.C). Until 2026-10-11 the
			// raw sum of the two fields said the same, since 512 or more cannot stay below 512.
			if (UWStackRules.HasSpecialProperty(pOFirst) || UWStackRules.HasSpecialProperty(pOSecond))
				return false;

			// The cap is the port's deliberate deviation, see UWStackRules.MaxStackCount.
			return fGetCount(pOFirst) + fGetCount(pOSecond) <= UWStackRules.MaxStackCount;
		}

		/// <summary>Pieces in an item (UWStackRules.Count: a 0 stays 0, as the field reads).</summary>
		private static int fGetCount(UWObject pOItem)
		{
			return UWStackRules.Count(pOItem);
		}

		/// <summary>Whether an item may take part in a stack - see CanStack.</summary>
		private static bool fIsCountable(UWObject pOItem, UWCommonObjectProperties pOProperties)
		{
			if (pOItem.HasQuantity)
				return true;

			UWCommonObjectProperties.Entry lOEntry;

			return pOProperties != null && pOItem.Quantity == 0
				&& pOProperties.TryGet(pOItem.ID, out lOEntry) && lOEntry.StartsWithQuantity;
		}

		/// <summary>
		/// Combines two items if there is a rule for it - pole and strong
		/// thread into a fishing pole, three key parts into the Key of Infinity.
		///
		/// THE RULES ARE IN CMB.DAT (UWObjectCombining). In Underworld 1 there are nine:
		///
		///   lit torch + incense               -> burning incense        (torch stays)
		///   lit torch + corn                  -> popcorn                (torch stays)
		///   strong thread + pole              -> fishing pole
		///   any two of the three keys         -> a two-part key
		///   two-part + third key              -> Key of Infinity
		///
		/// AS THE ORIGINAL DOES IT (AddToOccupiedSlot, UnderworldExhumed inv/INVPANEL.C, with
		/// ObjsBeCombinable, CombineObjs and RemoveAfterCombine, obj/COMBINE.C, read 2026-10-15):
		///   - only a rule that uses up at least one of the two counts;
		///   - neither may be a stack of more than one or hold anything - a handful of corn on a
		///     lit torch is refused (the caller then swaps them);
		///   - the result is a NEW object (CreateObj: quality 40, no owner, no flags);
		///   - a used-up pointer item leaves the result on the pointer; a used-up target makes
		///     room for it in the target's place when the pointer item stays, and is simply gone
		///     when the pointer took the result.
		/// Until 2026-10-15 ours let a stack give up one piece, renamed the consumed object and
		/// gave it quality 63 (an assumption; reference audit round 2, A37).
		/// </summary>
		public bool TryCombineInto(UWObject pOTarget)
		{
			if (CursorItem == null || pOTarget == null || fData == null
				|| fData.ObjectCombining == null)
				return false;

			if (!fMayCombine(CursorItem) || !fMayCombine(pOTarget))
				return false;

			int liResult;
			bool lbCursorConsumed;
			bool lbTargetConsumed;

			if (!fData.ObjectCombining.TryCombine(CursorItem.ID, pOTarget.ID,
				out liResult, out lbCursorConsumed, out lbTargetConsumed)
				|| (!lbCursorConsumed && !lbTargetConsumed))
				return false;

			UWObject lOMade = UWObjectFactory.Create(liResult, fData);

			if (lOMade == null)
				return false;

			if (lbCursorConsumed)
				CursorItem = lOMade;

			if (lbTargetConsumed)
			{
				if (lbCursorConsumed)
					RemoveItem(pOTarget);
				else
					fReplaceCarried(pOTarget, lOMade);
			}

			InventoryChanged?.Invoke();

			return true;
		}

		/// <summary>ObjsBeCombinable's test of one side: not a stack of more than one (its raw
		/// link above 1 - a special link too), and nothing held - a container or an item with a
		/// chain.</summary>
		private static bool fMayCombine(UWObject pOItem)
		{
			if (pOItem.HasQuantity)
				return pOItem.Quantity <= 1;

			return pOItem.Contents != null ? pOItem.Contents.Count == 0 : pOItem.Quantity == 0;
		}

		/// <summary>Puts pONew in the place of a carried pOOld - a backpack place, an equipment
		/// slot, or its place in a container's contents.</summary>
		private void fReplaceCarried(UWObject pOOld, UWObject pONew)
		{
			int liAt = Array.IndexOf(Backpack, pOOld);

			if (liAt >= 0)
			{
				Backpack[liAt] = pONew;
				return;
			}

			liAt = Array.IndexOf(EquipSlots, pOOld);

			if (liAt >= 0)
			{
				EquipSlots[liAt] = pONew;
				return;
			}

			foreach (UWObject lOItem in EnumerateAll())
			{
				int liInside = lOItem.Contents != null ? lOItem.Contents.IndexOf(pOOld) : -1;

				if (liInside >= 0)
				{
					lOItem.Contents[liInside] = pONew;
					return;
				}
			}
		}

		/// <summary>
		/// Drops CursorItem onto a backpack place. A matching combining rule (TryCombineInto) or
		/// stack (TryStackInto) takes precedence. Otherwise, if the place is occupied, they are swapped -
		/// the item lying there moves into CursorItem and the drag seamlessly continues with it
		/// (confirmed against the original), instead of ending the drag. Every backpack place accepts
		/// every item, so this always succeeds as long as anything hangs at the pointer at all.
		/// </summary>
		public bool DropCursorItemInBackpack(int piSlot)
		{
			return fRelight(fDropCursorItemInBackpack(piSlot));
		}

		private bool fDropCursorItemInBackpack(int piSlot)
		{
			if (CursorItem == null || piSlot < 0 || piSlot >= Backpack.Length)
				return false;

			// Combining rules first - only if none matches is the item stacked or
			// swapped (see TryCombineInto).
			if (TryCombineInto(Backpack[piSlot]))
				return true;

			// Like onto like makes a stack instead of a swap.
			if (TryStackInto(Backpack[piSlot]))
				return true;

			UWObject lODisplaced = Backpack[piSlot];
			Backpack[piSlot] = CursorItem;
			CursorItem = lODisplaced;
			ExtinguishOutsideHand(Backpack[piSlot]);
			InventoryChanged?.Invoke();
			return true;
		}

		/// <summary>
		/// Original: the container "opened" icon is itself a valid drop target during an original
		/// drag - puts CursorItem into the first free
		/// backpack place (no specific target place as in DropCursorItemInBackpack, hence
		/// also no swap when occupied - if the backpack is full, it simply fails and
		/// the item keeps sticking to the pointer). The container itself stays open (confirmed by
		/// the user - unlike a simple click without an item at the pointer, which
		/// closes it, see UWItemDrag.fReleasePending).
		/// </summary>
		public bool DropCursorItemInFirstFreeBackpackSlot()
		{
			return fRelight(fDropCursorItemInFirstFreeBackpackSlot());
		}

		private bool fDropCursorItemInFirstFreeBackpackSlot()
		{
			if (CursorItem == null)
				return false;

			// A FREE PACK PLACE FIRST, even when the item would join a stack: ItemFitsSlot refuses
			// the open bag's own slot at once when no pack place is free ("There is no place to
			// put that.", the caller's), and only then PutObjectInBag looks for a matching object
			// (UnderworldExhumed inv/INVPANEL.C, inv/BAGS.C, read 2026-10-15; until then ours
			// joined a pack stack with the pack full - reference audit round 2, A44).
			int liFreeSlot = Array.IndexOf(Backpack, null);

			if (liFreeSlot < 0)
				return false;

			// A MATCHING STACK TAKES IT (same object, same quality - CanStack), as the original
			// does (per user, 2026-09-26: until then it went to a free place beside the stack) -
			// anywhere in the player's own list, the paperdoll and the hands as well as the pack
			// (PutObjectInBag walks the player's whole top-level chain; ours the pack first).
			// A place of its own only when none matches.
			foreach (UWObject lOInPack in Backpack)
			{
				if (lOInPack != null && TryStackInto(lOInPack))
					return true;
			}

			foreach (UWObject lOWorn in EquipSlots)
			{
				if (lOWorn != null && TryStackInto(lOWorn))
					return true;
			}

			Backpack[liFreeSlot] = CursorItem;
			CursorItem = null;
			ExtinguishOutsideHand(Backpack[liFreeSlot]);
			InventoryChanged?.Invoke();
			return true;
		}

		/// <summary>
		/// Drops CursorItem into an equipment slot. A container there takes it, like onto like is
		/// stacked (TryStackInto), a combining rule applies (TryCombineInto);
		/// otherwise only if the item type actually fits this slot
		/// per UWArmorItemMap (otherwise false, no change, the item
		/// keeps sticking to the pointer). If the slot is occupied, it is swapped as with the backpack instead of
		/// ending the drag.
		/// </summary>
		/// <param name="pbIntoContainerThere">A container in the slot takes the item (the drop); false
		/// for putting a piece ON (the modern equip action), which swaps with the container.</param>
		public bool DropCursorItemInEquip(UWArmorItemMap.BodySlot peSlot, bool pbIntoContainerThere = true)
		{
			return fRelight(fDropCursorItemInEquip(peSlot, pbIntoContainerThere));
		}

		private bool fDropCursorItemInEquip(UWArmorItemMap.BodySlot peSlot, bool pbIntoContainerThere = true)
		{
			LastContainerRejection = UWContainerCapacity.ResultEnum.Fits;
			LastContainerRejectionContainer = null;

			UWObject lOThere = EquipSlots[(int)peSlot];

			// AS AddToOccupiedSlot (UnderworldExhumed inv/INVPANEL.C, read 2026-10-15): a CONTAINER
			// in the slot takes the item (PutObjectInBag), in a hand or on a shoulder as in the
			// pack - the rune bag learns a stone (fPutIntoRuneBag). Until 2026-10-15 only the rune
			// bag did; any other bag was swapped onto the pointer (reference audit round 2, A36).
			if (pbIntoContainerThere && CursorItem != null && lOThere != null
				&& lOThere.GetCategory() == UWObject.ObjectCategoryEnum.Containers)
				return DropCursorItemIntoContainerItem(lOThere);

			if (TryStackInto(lOThere))
				return true;

			// Then the combining, before any swap - the lit torch in a shoulder or hand slot takes
			// the incense or the corn there (2026-10-15; until then only in the pack and in bags).
			if (pbIntoContainerThere && lOThere != null && TryCombineInto(lOThere))
				return true;

			if (CursorItem == null || !fFits(CursorItem, peSlot))
				return false;

			UWObject lODisplaced = EquipSlots[(int)peSlot];
			EquipSlots[(int)peSlot] = CursorItem;
			CursorItem = lODisplaced;
			ExtinguishOutsideHand(EquipSlots[(int)peSlot]);
			InventoryChanged?.Invoke();
			return true;
		}

		/// <summary>Everything the character carries: backpack, equipment, and what lies in containers,
		/// as far as their contents are already resolved - for the conversation functions.
		/// </summary>
		public IEnumerable<UWObject> EnumerateAll()
		{
			foreach (UWObject lOItem in Backpack)
			{
				foreach (UWObject lOInner in fEnumerateWithContents(lOItem))
					yield return lOInner;
			}

			foreach (UWObject lOItem in EquipSlots)
			{
				foreach (UWObject lOInner in fEnumerateWithContents(lOItem))
					yield return lOInner;
			}
		}

		private static IEnumerable<UWObject> fEnumerateWithContents(UWObject pOItem)
		{
			if (pOItem == null)
				yield break;

			yield return pOItem;

			if (pOItem.Contents == null)
				yield break;

			foreach (UWObject lOChild in pOItem.Contents)
			{
				foreach (UWObject lOInner in fEnumerateWithContents(lOChild))
					yield return lOInner;
			}
		}

		/// <summary>Takes a thing out of the inventory wherever it lies - backpack, equipment
		/// or container. For give_ptr_npc (see UWConversationTrade).</summary>
		public bool RemoveItem(UWObject pOItem)
		{
			if (pOItem == null)
				return false;

			for (int liSlot = 0; liSlot < Backpack.Length; liSlot++)
			{
				if (Backpack[liSlot] == pOItem)
				{
					Backpack[liSlot] = null;
					InventoryChanged?.Invoke();
					return true;
				}
			}

			for (int liSlot = 0; liSlot < EquipSlots.Length; liSlot++)
			{
				if (EquipSlots[liSlot] == pOItem)
				{
					EquipSlots[liSlot] = null;
					InventoryChanged?.Invoke();
					return true;
				}
			}

			foreach (UWObject lOItem in EnumerateAll())
			{
				if (lOItem.Contents != null && lOItem.Contents.Remove(pOItem))
				{
					InventoryChanged?.Invoke();
					return true;
				}
			}

			return false;
		}

		/// <summary>Attaches a thing to the pointer that comes from elsewhere - from the trade area
		/// of a conversation (see UWConversationTrade). The caller has already taken it
		/// out of there.</summary>
		public void BeginDragFromExternal(UWObject pOItem)
		{
			if (pOItem == null || CursorItem != null)
				return;

			fAdoptFromWorld(pOItem);

			CursorItem = pOItem;
			InventoryChanged?.Invoke();
		}

		/// <summary>Takes the thing off the pointer and returns it - for the trade area. Null
		/// if nothing hangs there.</summary>
		public UWObject TakeCursorItem()
		{
			UWObject lOItem = CursorItem;

			CursorItem = null;

			if (lOItem != null)
				InventoryChanged?.Invoke();

			return lOItem;
		}

		/// <summary>A thing picked up from the world goes straight to the pointer. The host removes it
		/// from the world and then calls NotifyChanged.</summary>
		public void PickUpToCursor(UWObject pOItem)
		{
			if (pOItem == null)
				return;

			// ITS CHAIN COMES ALONG, resolved while the level's list is at hand - a wand's spell,
			// a poisoned potion's trap (see UWObjectMechanics.fFindInResolvedChain), and everything
			// in a container, a bag in it too (fAdoptFromWorld).
			fAdoptFromWorld(pOItem);

			CursorItem = pOItem;
		}

		/// <summary>
		/// A THING FROM THE WORLD (or a partner's inventory) BECOMES THE PLAYER'S: its whole tree
		/// resolved from the current level's list while that is the list its links name
		/// (UWObject.EnsureContentsLoadedDeep; 2026-11-05, the stew ingredients that became a lever
		/// after a level change). The inventory then holds no link into a level any more.
		/// </summary>
		private void fAdoptFromWorld(UWObject pOItem)
		{
			UWLevel lOLevel = fLevel;

			if (pOItem != null && lOLevel != null && lOLevel.Masterlist != null)
				pOItem.EnsureContentsLoadedDeep(lOLevel.Masterlist);
		}

		/// <summary>The host has placed the pointer item in the world: it leaves the pointer.</summary>
		public void ReleaseCursorItem()
		{
			if (CursorItem == null)
				return;

			CursorItem = null;
			InventoryChanged?.Invoke();
		}

		/// <summary>
		/// Equips an item on a specific slot, regardless of where it comes from.
		/// Only checks whether item and slot match per UWArmorItemMap - does NOT care
		/// where an already equipped item goes (see pODisplaced) or whether the
		/// new item has to be removed from the backpack - the respective caller does that
		/// (see TryAutoEquip for the usual backpack case).
		/// </summary>
		public bool TryEquip(UWObject pOItem, UWArmorItemMap.BodySlot peSlot, out UWObject pODisplaced)
		{
			pODisplaced = null;

			if (pOItem == null || !fFits(pOItem, peSlot))
				return false;

			pODisplaced = EquipSlots[(int)peSlot];
			EquipSlots[(int)peSlot] = pOItem;
			InventoryChanged?.Invoke();

			return true;
		}

		/// <summary>
		/// Equip via click/auto: finds the matching slot itself, swaps any
		/// already equipped item into the same backpack place (keeps the UI's slot indices
		/// stable), or puts it into the first free backpack place if the item did not come from the backpack.
		/// </summary>
		public bool TryAutoEquip(UWObject pOItem)
		{
			if (pOItem == null || !fPreferredSlot(pOItem, out UWArmorItemMap.BodySlot leSlot))
				return false;

			int liBackpackIndex = Array.IndexOf(Backpack, pOItem);

			// An item from outside the backpack would push the equipped one into the backpack; with
			// a full backpack that item used to be lost. Refuse instead. No caller today: the
			// modern scheme's old armour panel was its only one (removed 2026-10-03, the modern bags
			// equip through the pointer, UWModernBagDrag.Equip). The original controls swap the
			// equipped item onto the pointer (DropCursorItemInEquip).
			if (liBackpackIndex < 0 && EquipSlots[(int)leSlot] != null && Array.IndexOf(Backpack, null) < 0)
				return false;

			if (!TryEquip(pOItem, leSlot, out UWObject lODisplaced))
				return false;

			if (liBackpackIndex >= 0)
				Backpack[liBackpackIndex] = lODisplaced;
			else if (lODisplaced != null)
				TryAddToBackpack(lODisplaced);

			InventoryChanged?.Invoke();
			return true;
		}

		/// <summary>
		/// THE MODERN SCHEME'S PUT-AWAY (per user, 2026-10-03: with the backpack full nothing could
		/// be picked up or taken off any more - the bags are to be filled where possible). The thing
		/// at the pointer goes onto a matching stack in the backpack or in a carried container, else
		/// onto a free backpack place, else into the first carried container that takes it (weight
		/// and type, see UWContainerCapacity), in carrying order, the bags around it asked as well
		/// (issue 13). The rune bag is left out: it learns a stone only when one is put in on purpose.
		/// False if nothing takes it - the thing stays at the pointer.
		/// </summary>
		public bool DropCursorItemAnywhere()
		{
			return fRelight(fDropCursorItemAnywhere());
		}

		private bool fDropCursorItemAnywhere()
		{
			if (CursorItem == null)
				return false;

			UWCommonObjectProperties lOProperties = fData != null ? fData.CommonObjectProperties : null;

			foreach (UWObject lOInPack in Backpack)
			{
				if (lOInPack != null && TryStackInto(lOInPack))
					return true;
			}

			List<UWObject> lOContainers = fGetCarriedContainers();

			foreach (UWObject lOContainer in lOContainers)
			{
				foreach (UWObject lOInside in lOContainer.Contents)
				{
					if (!CanStack(CursorItem, lOInside, lOProperties))
						continue;

					if (DropCursorItemIntoContainerItem(lOContainer, true))
						return true;

					break;
				}
			}

			if (DropCursorItemInFirstFreeBackpackSlot())
				return true;

			foreach (UWObject lOContainer in lOContainers)
			{
				if (fContainerAccepts(lOContainer, CursorItem) && DropCursorItemIntoContainerItem(lOContainer, true))
					return true;
			}

			LastContainerRejection = UWContainerCapacity.ResultEnum.Fits;
			LastContainerRejectionContainer = null;

			return false;
		}

		/// <summary>DropCursorItemAnywhere for a thing that is not at the pointer yet - picked up
		/// from the world. It passes the pointer the way PickUpToCursor does (its chain comes
		/// along); if nothing takes it, the pointer is empty again and false comes back.</summary>
		public bool TryStoreAnywhere(UWObject pOItem)
		{
			if (pOItem == null || CursorItem != null)
				return false;

			PickUpToCursor(pOItem);

			if (DropCursorItemAnywhere())
				return true;

			CursorItem = null;

			return false;
		}

		/// <summary>Where GiveToPlayer put the thing.</summary>
		public enum GiveOutcome
		{
			/// <summary>On the pointer, as the original's place_new puts it.</summary>
			Hand,

			/// <summary>In the backpack or a carried bag.</summary>
			Stored,

			/// <summary>Nowhere: the host lays it at the player's feet.</summary>
			Floor
		}

		/// <summary>
		/// A THING THE GAME HANDS THE PLAYER - the fish, the Cup of Wonder, the silver seed, the
		/// Key of Truth. The original puts each on the cursor with place_new (UnderworldExhumed
		/// USEITEMS.C; go_fish in WORLDEV.C, play_cup_tune in SOUND.C, the tree in UseObj,
		/// mantra_advance in SKILLS.C, read 2026-10-12) and knows no other place: with the cursor
		/// occupied place_new returns null, the shrine and the cup then give nothing and can be
		/// tried again, while the fish and the seed are written through a null pointer. In the
		/// original that case hardly arises, since a click with a held object is a use of that
		/// object, not a talk or a use of the pole.
		///
		/// Ours can hold something while these happen, so one rule for all four (B8 of the
		/// cleanup plan; until 2026-10-12 four copies with four behaviours): the pointer when it is
		/// free, else the backpack, else the floor at the player's feet - the thing is never
		/// refused and never lost. pbPreferBags puts it away first, as the modern scheme does
		/// with what it picks up (the seed stayed on the pointer there, per user 2026-10-07); only
		/// without room does it go onto the pointer. Weight is not asked here: go_fish checks
		/// it before the catch (UWFishing), the others never do.
		/// </summary>
		public GiveOutcome GiveToPlayer(UWObject pOItem, bool pbPreferBags)
		{
			if (pOItem == null)
				return GiveOutcome.Floor;

			fAdoptFromWorld(pOItem);

			if (pbPreferBags && TryStoreAnywhere(pOItem))
				return GiveOutcome.Stored;

			if (CursorItem == null)
			{
				BeginDragFromExternal(pOItem);

				return GiveOutcome.Hand;
			}

			if (TryAddToBackpack(pOItem))
				return GiveOutcome.Stored;

			return GiveOutcome.Floor;
		}

		/// <summary>TryUnequip for the modern scheme: the piece goes wherever DropCursorItemAnywhere
		/// finds room, not only into the backpack.</summary>
		public bool TryUnequipAnywhere(UWArmorItemMap.BodySlot peSlot)
		{
			UWObject lOItem = EquipSlots[(int)peSlot];

			if (lOItem == null || CursorItem != null)
				return false;

			EquipSlots[(int)peSlot] = null;
			CursorItem = lOItem;

			if (DropCursorItemAnywhere())
				return true;

			CursorItem = null;
			EquipSlots[(int)peSlot] = lOItem;

			return false;
		}

		/// <summary>Every carried container but the rune bag, its contents resolved, in carrying
		/// order (EnumerateAll): the backpack depth first, then the equipment.</summary>
		private List<UWObject> fGetCarriedContainers()
		{
			List<UWObject> lOContainers = new List<UWObject>();

			foreach (UWObject lOItem in EnumerateAll())
			{
				if (lOItem.GetCategory() != UWObject.ObjectCategoryEnum.Containers
					|| lOItem.ID == UWObjectMechanics.RuneBagId)
					continue;

				// Resolved here, before the enumeration looks at the contents, so nested
				// containers are found as well.
				if (lOItem.Contents == null && fLevel != null && fLevel.Masterlist != null)
					lOItem.EnsureContentsLoaded(fLevel.Masterlist);

				if (lOItem.Contents != null)
					lOContainers.Add(lOItem);
			}

			return lOContainers;
		}

		/// <summary>Puts an equipped item back into the backpack. Fails (the item
		/// stays equipped) if the backpack is full.</summary>
		public bool TryUnequip(UWArmorItemMap.BodySlot peSlot)
		{
			UWObject lOItem = EquipSlots[(int)peSlot];

			if (lOItem == null || !TryAddToBackpack(lOItem))
				return false;

			EquipSlots[(int)peSlot] = null;
			InventoryChanged?.Invoke();
			return true;
		}

		/// <summary>
		/// Opens a container (original: click on a Containers item in the backpack, or
		/// right-click use on a container in the world, see UWItemDrag/Interaction).
		/// If the same container is already open, it is closed instead (toggle). Resolves the
		/// contents on first opening via the current level masterlist (see
		/// UWObject.EnsureContentsLoaded) - only fails if no level is loaded at all
		/// or the item is not a container.
		/// </summary>
		public bool TryOpenContainer(UWObject pOContainer)
		{
			if (pOContainer == null || pOContainer.GetCategory() != UWObject.ObjectCategoryEnum.Containers)
				return false;

			if (OpenContainer == pOContainer)
			{
				CloseContainer();
				return true;
			}

			if (fLevel == null)
				return false;

			pOContainer.EnsureContentsLoaded(fLevel.Masterlist);

			// A CONTAINER INSIDE A CONTAINER keeps the one it was opened from, so that closing
			// goes back one level instead of all the way out (per user on the original,
			// 2026-09-17). Opening one that is already somewhere in the path - stepping back by
			// hand - cuts the path there rather than stacking it up again.
			int liInPath = mOContainerPath.IndexOf(pOContainer);

			if (liInPath >= 0)
				mOContainerPath.RemoveRange(liInPath, mOContainerPath.Count - liInPath);
			else if (OpenContainer != null && OpenContainer.Contents != null
				&& OpenContainer.Contents.Contains(pOContainer))
				mOContainerPath.Add(OpenContainer);
			else
				mOContainerPath.Clear();

			OpenContainer = pOContainer;
			ContainerScrollOffset = 0;
			fRaiseQuietChange();
			return true;
		}

		/// <summary>The containers this one was opened from, outermost first - see
		/// TryOpenContainer.</summary>
		private readonly List<UWObject> mOContainerPath = new List<UWObject>();

		/// <summary>
		/// Whether a container is open: the open one or one it was opened from. The original turns
		/// every bag of its open chain into the open item (OpenTheBag/MakeBagClose, UnderworldExhumed
		/// BAGS.C: even minor class to odd), so such a bag on the paperdoll shows its open picture
		/// (per user on the original, 2026-10-21).
		/// </summary>
		public bool IsContainerOpen(UWObject pOContainer)
		{
			return pOContainer != null && (pOContainer == OpenContainer || mOContainerPath.Contains(pOContainer));
		}

		/// <summary>The container the open one was opened from, or null when it was opened from
		/// the pack - where closing goes back to, and where an item dropped on the container
		/// icon goes (see UWItemDrag).</summary>
		public UWObject ParentContainer
		{
			get { return mOContainerPath.Count > 0 ? mOContainerPath[mOContainerPath.Count - 1] : null; }
		}

		/// <summary>Closes the open container: back into the one it was opened from, or into the
		/// backpack when there is none.</summary>
		public void CloseContainer()
		{
			if (OpenContainer == null)
				return;

			if (mOContainerPath.Count > 0)
			{
				OpenContainer = mOContainerPath[mOContainerPath.Count - 1];
				mOContainerPath.RemoveAt(mOContainerPath.Count - 1);
			}
			else
			{
				OpenContainer = null;
			}

			ContainerScrollOffset = 0;
			fRaiseQuietChange();
		}

		/// <summary>Out of every container at once - for a level change or a new game.</summary>
		public void CloseAllContainers()
		{
			mOContainerPath.Clear();

			if (OpenContainer == null)
				return;

			OpenContainer = null;
			ContainerScrollOffset = 0;
			fRaiseQuietChange();
		}

		/// <summary>
		/// Original: dropping CursorItem directly onto a container item (backpack place)
		/// puts it into its contents instead of displacing the container itself (confirmed by the
		/// user) - the container does not need to be open/have been opened for this
		/// (resolves Contents on demand via the current level masterlist, like
		/// TryOpenContainer). Fails if nothing hangs at the pointer, the target is not a
		/// container, no level is loaded, or the container does not take the item
		/// (UWContainerCapacity, see LastContainerRejection).
		/// </summary>
		/// <param name="pbCheckEnclosers">The containers around pOContainer must have room too -
		/// a drop into a slot of an open container (see fEnclosersHaveRoom).</param>
		public bool DropCursorItemIntoContainerItem(UWObject pOContainer, bool pbCheckEnclosers = false)
		{
			return fRelight(fDropCursorItemIntoContainerItem(pOContainer, pbCheckEnclosers));
		}

		private bool fDropCursorItemIntoContainerItem(UWObject pOContainer, bool pbCheckEnclosers = false)
		{
			if (CursorItem == null || pOContainer == null
				|| pOContainer.GetCategory() != UWObject.ObjectCategoryEnum.Containers
				|| (pOContainer.Contents == null && fLevel == null))
				return false;

			// THE RUNE BAG KEEPS NO OBJECTS: a stone becomes its rune (UWPlayerData.
			// TryLearnRuneStone) and is gone.
			if (pOContainer.ID == UWObjectMechanics.RuneBagId)
				return fPutIntoRuneBag(pOContainer);

			if (pOContainer.Contents == null)
				pOContainer.EnsureContentsLoaded(fLevel.Masterlist);

			if (pbCheckEnclosers && !fEnclosersHaveRoom(pOContainer, CursorItem))
				return false;

			if (!fContainerAccepts(pOContainer, CursorItem))
				return false;

			// Dropped onto a closed container, the item is stacked automatically if something
			// matching lies inside (checked by the user in the original, 2026-09-01).
			foreach (UWObject lOInside in pOContainer.Contents)
			{
				if (TryStackInto(lOInside))
					return true;
			}

			pOContainer.Contents.Add(CursorItem);
			CursorItem = null;
			ExtinguishOutsideHand(pOContainer.Contents[pOContainer.Contents.Count - 1]);
			InventoryChanged?.Invoke();
			return true;
		}

		/// <summary>The stone at the pointer goes into the rune bag: learned and gone, or refused
		/// with the rune bag's own message for anything that is not a rune stone. THE ORIGINAL
		/// ASKS EVERY INVENTORY SLOT for the bag - pack, hands, shoulders and the slots of an open
		/// container alike (per user on the original, 2026-09-26) -, so all three drops lead
		/// here: DropCursorItemIntoContainerItem, DropCursorItemInEquip, DropCursorItemInContainer.
		/// </summary>
		/// <summary>Learns a runestone put into the rune bag, true when it was one (the second game's
		/// walk sets it: its rune bag is the PLAYER.DAT record's, UW2 plan phase 3 step 3); without it
		/// the first game's UWPlayerData learns it.</summary>
		public Func<int, bool> LearnRuneStone { get; set; }

		private bool fPutIntoRuneBag(UWObject pOBag)
		{
			UWPlayerData lOPlayer = fData != null ? fData.Session.PlayerState.Record.CharacterUw1 : null;
			bool lbLearnt = LearnRuneStone != null
				? LearnRuneStone(CursorItem.ID)
				: lOPlayer != null && lOPlayer.TryLearnRuneStone(CursorItem.ID);

			if (!lbLearnt)
			{
				LastContainerRejection = UWContainerCapacity.ResultEnum.RunesOnly;
				LastContainerRejectionContainer = pOBag;

				return false;
			}

			LastContainerRejection = UWContainerCapacity.ResultEnum.Fits;
			LastContainerRejectionContainer = null;
			CursorItem = null;
			InventoryChanged?.Invoke();

			return true;
		}

		/// <summary>For UWGameUI/UWItemDrag: the item at a specific visible place in the
		/// currently open container (see OpenContainer), taking
		/// ContainerScrollOffset into account - or null if nothing lies there (yet).</summary>
		public UWObject GetContainerItem(int piSlot)
		{
			List<UWObject> lOContents = OpenContainer?.Contents;
			int liIndex = ContentIndexOfShown(lOContents, ContainerScrollOffset + piSlot);

			if (lOContents == null || piSlot < 0 || liIndex < 0 || liIndex >= lOContents.Count)
				return null;

			return lOContents[liIndex];
		}

		/// <summary>Starts an original drag from the open container: the item
		/// disappears IMMEDIATELY from its Contents list and is then in CursorItem - exactly
		/// the same behaviour as with backpack/equipment/world, no exception (confirmed by the
		/// user). The list is compact (no gaps) - unlike the backpack, following
		/// places move up one position on removal (hence, after
		/// removal, clamp the scroll offset back if the window end then
		/// lies beyond it).</summary>
		public void BeginDragFromContainer(int piSlot)
		{
			List<UWObject> lOContents = OpenContainer?.Contents;
			int liIndex = ContentIndexOfShown(lOContents, ContainerScrollOffset + piSlot);

			if (lOContents == null || piSlot < 0 || liIndex < 0 || liIndex >= lOContents.Count)
				return;

			CursorItem = lOContents[liIndex];
			lOContents.RemoveAt(liIndex);
			fClampContainerScrollOffset();
			InventoryChanged?.Invoke();
		}

		/// <summary>
		/// Puts the thing at the pointer back INTO a container's contents at a place, shifting the
		/// things behind it on - for returning it where it was taken from (UWModernBags). Not a
		/// drop onto that place: the contents are compact, so after the take the neighbour sits
		/// there, and a drop would swap with it (per user, 2026-10-03: equipping a weapon from a
		/// bag left the thing to its right on the pointer). Capacity is checked as for any drop.
		/// </summary>
		public bool InsertCursorItemInContainer(UWObject pOContainer, int piIndex)
		{
			if (CursorItem == null || pOContainer == null
				|| pOContainer.GetCategory() != UWObject.ObjectCategoryEnum.Containers)
				return false;

			if (pOContainer.Contents == null && fLevel != null)
				pOContainer.EnsureContentsLoaded(fLevel.Masterlist);

			List<UWObject> lOContents = pOContainer.Contents;

			if (lOContents == null || !fContainerAccepts(pOContainer, CursorItem))
				return false;

			int liIndex = Math.Max(0, Math.Min(piIndex, lOContents.Count));

			lOContents.Insert(liIndex, CursorItem);
			CursorItem = null;
			ExtinguishOutsideHand(lOContents[liIndex]);
			InventoryChanged?.Invoke();
			return true;
		}

		/// <summary>BeginDragFromContainer for ANY carried container (see DropCursorItemInContainerAt):
		/// the item at piIndex of its compact contents leaves for the pointer.</summary>
		public void BeginDragFromContainerItem(UWObject pOContainer, int piIndex)
		{
			List<UWObject> lOContents = pOContainer?.Contents;

			if (CursorItem != null || lOContents == null || piIndex < 0 || piIndex >= lOContents.Count)
				return;

			CursorItem = lOContents[piIndex];
			lOContents.RemoveAt(piIndex);

			if (pOContainer == OpenContainer)
				fClampContainerScrollOffset();

			InventoryChanged?.Invoke();
		}

		/// <summary>
		/// Drops CursorItem at a visible place in the open container (taking
		/// ContainerScrollOffset into account) - if the click hits an already
		/// occupied place, it is combined, stacked or swapped (as with the backpack); if it hits a free place
		/// (even in the middle of the current page, if it is not quite full), it is appended to the end
		/// of the list. Type and weight are checked first (UWContainerCapacity) - combining is
		/// exempt from it, because it produces no additional object.
		/// </summary>
		public bool DropCursorItemInContainer(int piSlot)
		{
			return fRelight(fDropCursorItemInContainer(piSlot));
		}

		private bool fDropCursorItemInContainer(int piSlot)
		{
			if (OpenContainer?.Contents == null || piSlot < 0 || piSlot >= ContainerSlotCount)
				return false;

			return DropCursorItemInContainerAt(OpenContainer, ContentIndexOfShown(OpenContainer.Contents, ContainerScrollOffset + piSlot));
		}

		/// <summary>
		/// DropCursorItemInContainer for ANY carried container, not only the open one - the modern
		/// scheme's bags show several at once (UWModernBags). piIndex counts in the compact
		/// contents list; at or past its end the item is appended.
		/// </summary>
		public bool DropCursorItemInContainerAt(UWObject pOContainer, int piIndex)
		{
			return fRelight(fDropCursorItemInContainerAt(pOContainer, piIndex));
		}

		private bool fDropCursorItemInContainerAt(UWObject pOContainer, int piIndex)
		{
			if (CursorItem == null || pOContainer == null || piIndex < 0
				|| pOContainer.GetCategory() != UWObject.ObjectCategoryEnum.Containers)
				return false;

			if (pOContainer.Contents == null && fLevel != null)
				pOContainer.EnsureContentsLoaded(fLevel.Masterlist);

			List<UWObject> lOContents = pOContainer.Contents;

			if (lOContents == null)
				return false;

			int liIndex = piIndex;

			// A CONTAINER LYING IN THIS ONE takes the item, as one in the backpack does
			// (DropCursorItemIntoContainerItem) - the rune bag learns a stone there too (per user
			// on the original, 2026-09-26). Until 2026-09-28 every other container swapped places
			// with the item instead (per user: the ingredients would not go into the bowl lying in
			// a sack).
			if (liIndex < lOContents.Count && lOContents[liIndex] != null
				&& lOContents[liIndex].GetCategory() == UWObject.ObjectCategoryEnum.Containers)
				return DropCursorItemIntoContainerItem(lOContents[liIndex], true);

			if (liIndex < lOContents.Count)
			{
				// Combining works in the container window just as in the backpack. It turns two
				// objects into one and never makes the contents heavier, so it goes before the
				// capacity test.
				if (TryCombineInto(lOContents[liIndex]))
					return true;

				// A SWAP takes the item lying there out again, so its weight does not count -
				// but stacking leaves it inside, so there it does.
				bool lbStacks = CanStack(CursorItem, lOContents[liIndex],
					fData != null ? fData.CommonObjectProperties : null);

				// The containers around this one need room as well (ItemFitsSlot, A43).
				if (!fEnclosersHaveRoom(pOContainer, CursorItem, lbStacks ? null : lOContents[liIndex]))
					return false;

				if (!fContainerAccepts(pOContainer, CursorItem, lbStacks ? null : lOContents[liIndex]))
					return false;

				if (TryStackInto(lOContents[liIndex]))
					return true;

				UWObject lODisplaced = lOContents[liIndex];
				lOContents[liIndex] = CursorItem;
				CursorItem = lODisplaced;
			}
			else
			{
				if (!fEnclosersHaveRoom(pOContainer, CursorItem) || !fContainerAccepts(pOContainer, CursorItem))
					return false;

				lOContents.Add(CursorItem);
				CursorItem = null;
			}

			ExtinguishOutsideHand(lOContents[liIndex >= 0 && liIndex < lOContents.Count ? liIndex : lOContents.Count - 1]);
			InventoryChanged?.Invoke();
			return true;
		}

		/// <summary>For the DownArrow (decreases ContainerScrollOffset, see
		/// UWItemDrag/ScrollContainer) - named after the direction of the offset, not after the
		/// arrow itself, to avoid exactly the confusion caused by the properties originally
		/// named "CanScrollContainerUp/Down" (the UpArrow
		/// INCREASES the offset, see ScrollContainer - so "Up" referred to neither of the two
		/// here).</summary>
		public bool CanDecreaseContainerScrollOffset => ContainerScrollOffset > 0;

		/// <summary>For the UpArrow (increases ContainerScrollOffset). Original special case (confirmed by
		/// the user): if the currently visible contents fill the window EXACTLY (e.g.
		/// exactly 8 items with ContainerSlotCount=8), you can still scroll one more
		/// time - the result is then a completely empty row. Hence "&lt;=" instead of "&lt;":
		/// on an exact match (offset+ContainerSlotCount==count) the arrow stays active for
		/// ONE more step, only after that (no content left, not even partially)
		/// does it disappear.</summary>
		public bool CanIncreaseContainerScrollOffset
		{
			get
			{
				List<UWObject> lOContents = OpenContainer?.Contents;
				return lOContents != null && ContainerScrollOffset + ContainerSlotCount <= ShownCount(lOContents);
			}
		}

		/// <summary>Original: the scroll arrows on the container panel (BUTTONS.GR 27/28, see
		/// UWGameUI.Init) page the 8-slot window by piDelta places - clamped to the
		/// valid range, so an attempt beyond the end/start simply has no
		/// effect instead of being an error.</summary>
		public void ScrollContainer(int piDelta)
		{
			if (OpenContainer == null)
				return;

			int liOldOffset = ContainerScrollOffset;
			ContainerScrollOffset += piDelta;
			fClampContainerScrollOffset();

			if (ContainerScrollOffset != liOldOffset)
				fRaiseQuietChange();
		}

		/// <summary>
		/// Only a safety net against negative/far out-of-range values - the
		/// actual limit of how far scrolling can go is already enforced by
		/// CanIncreaseContainerScrollOffset (the UpArrow disappears as soon as no new
		/// content would become visible). Hence deliberately clamped GENEROUSLY (last valid
		/// item index, not "count minus window size") - with the tighter formula a
		/// single row step (see ScrollContainer) would wrongly be cut off early and a
		/// partially empty last window (confirmed by the user, see ScrollContainer) would
		/// not be reachable at all.
		/// </summary>
		private void fClampContainerScrollOffset()
		{
			List<UWObject> lOContents = OpenContainer?.Contents;
			int liMaxOffset = lOContents == null ? 0 : Math.Max(0, ShownCount(lOContents) - 1);
			ContainerScrollOffset = Math.Max(0, Math.Min(liMaxOffset, ContainerScrollOffset));
		}

		/// <summary>
		/// AN OPEN CONTAINER SHOWS NO INVISIBLE THING (FixOpenBag and OpenTheBag, inv/BAGS.C of both games, skip
		/// OBJ_INVIS; per user 2026-11-20 with a picture: the box Felix gives on the second game's level 14, enchanted
		/// with Create Food, showed its spell object as "SPEL" - an enchanted container keeps its spell in its contents,
		/// invisible). The places count the shown things only: this is where the piShown-th shown thing lies in the
		/// contents, or the contents' end when there are fewer (a drop there appends).
		/// </summary>
		public static int ContentIndexOfShown(List<UWObject> pOContents, int piShown)
		{
			if (piShown < 0)
				return -1;

			// Contents not loaded yet: the place as it is (DropCursorItemInContainerAt loads them).
			if (pOContents == null)
				return piShown;

			int liShown = 0;

			for (int liAt = 0; liAt < pOContents.Count; liAt++)
			{
				if (pOContents[liAt] != null && pOContents[liAt].IsHidden)
					continue;

				if (liShown == piShown)
					return liAt;

				liShown++;
			}

			return pOContents.Count;
		}

		/// <summary>How many things of the contents are shown (ContentIndexOfShown).</summary>
		public static int ShownCount(List<UWObject> pOContents)
		{
			if (pOContents == null)
				return 0;

			int liShown = 0;

			foreach (UWObject lOItem in pOContents)
			{
				if (lOItem == null || !lOItem.IsHidden)
					liShown++;
			}

			return liShown;
		}
	}
}
