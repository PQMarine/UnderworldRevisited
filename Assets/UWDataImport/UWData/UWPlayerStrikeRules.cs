using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>What the player's blow asks of the game around it that the core does not hold: the lines, the attack bonus
	/// and the poison share of the status, and the status pass after a piece wore. Interaction answers for the first game,
	/// UWAttackUw2 for the second (through IUWMeleeHost).</summary>
	public interface IUWStrikeHost : IUWMessageSink
	{
		/// <summary>The status's accuracy bonus for the blow (DoPlayerWeapon's).</summary>
		int MeleeAttackBonus { get; }

		/// <summary>Poison Weapon's share for a sharp weapon on a creature that bleeds.</summary>
		int PoisonWeaponShare { get; }

		/// <summary>A piece of equipment wore: the status pass runs again.</summary>
		void EquipmentWorn();
	}

	/// <summary>THE BLOW'S PROBE in the original's units (resolve_attack): the attacker's eighth cell and the probe's centre
	/// after move_along, the heading in 256ths, the feet's zpos, the weapon's size (the fist's for anything outside class 0),
	/// the avatar's height, the bottom above the feet and the height.</summary>
	public struct UWStrikeProbe
	{
		public UWTilePos From;

		public UWTilePos At;

		public int Heading;

		public int FeetZPos;

		public int Radius;

		public int AvatarHeight;

		/// <summary>The bottom above the feet: the swing's third of the avatar plus the view's pitch over 0x200, truncated as
		/// the original's division.</summary>
		public int OffsetZ;

		/// <summary>OffsetZ with the pitch's fraction kept, for the pictures.</summary>
		public float OffsetExact;

		public int HeightZ;

		public int BottomZ => FeetZPos + OffsetZ;

		public int TopZ => BottomZ + HeightZ;

		/// <summary>hitz above the probe's bottom (COMBAT.C): a sixth of the attacker's height.</summary>
		public int HitAboveBottom => AvatarHeight / 6;
	}

	/// <summary>What became of a blow.</summary>
	public enum UWStrikeKind
	{
		/// <summary>Nothing in the probe and no wall the walk reached: the miss sound.</summary>
		Air,

		/// <summary>Nothing in the probe, a wall the walk reached: the spark and its sound, the miss sound by the game.</summary>
		Wall,

		/// <summary>Things in the probe, none in the blow's height: the miss sound, the terrain is not asked.</summary>
		StruckNothing,

		/// <summary>A target without a body that takes blows: the miss sound.</summary>
		NoBlows,

		/// <summary>The weapon has no row: nothing at all.</summary>
		NoWeapon,

		/// <summary>The check failed: the blocked sound at the target; a creature notices the blow.</summary>
		Blocked,

		/// <summary>The blow landed.</summary>
		Hit
	}

	/// <summary>
	/// THE BLOW FOR THE SHOW (phase G step G-b6 part c): what the pictures and the sounds need, nothing they decide. The
	/// target is the struck object (a creature's own record object, UWCreatureActor.Npc) and the actor when it is one.
	/// </summary>
	public sealed class UWStrikeResult
	{
		public UWStrikeKind Kind;

		public UWStrikeProbe Probe;

		/// <summary>The miss sound (effect 0x0A) after whatever else: always but at a wall, where the game decides.</summary>
		public bool MissSound;

		public int WallX8;

		public int WallY8;

		public int WallZ;

		public int WallSound;

		public UWObject Target;

		public UWCreatureActor Actor;

		public UWBody Body;

		public int Part = UWAttackResolution.NoPart;

		public int Damage;

		public bool Critical;

		/// <summary>The creature bleeds when hit (its row's blood): a critical that draws blood splashes twice.</summary>
		public bool Bleeds;

		public int HitSound;

		public int HitVolume;

		public int BlockedSound;

		public int WeaponPower;

		/// <summary>The special weapon's power fires after the hit (player_attack, COMBAT.C:790).</summary>
		public bool PowerFires;

		/// <summary>The numbers of the check, for the attack log.</summary>
		public UWPlayerAttack.MeleeResult Numbers;
	}

	/// <summary>
	/// THE PLAYER'S BLOW AT ITS HIT FRAME (resolve_attack, AttackerAppliesFinalDamage, find_wall_coll, do_miss; UnderworldExhumed
	/// combat/COMBAT.C) - the core's since cleanup plan 2 phase G step G-b6 (2026-12-18); UWPlayerMelee (Unity) held it until
	/// then and asked the pictures' components for the target, the body, the part and the facing.
	///
	/// (a) THE PROBE AND THE TARGET: the probe from the session player's motion core (his eighth cell, his heading, his feet)
	/// and the look's pitch, the swing's ninth and the weapon's size; the target from the level data's boxes
	/// (UWMobileWorld.FindBlowTarget: the lying objects and the creatures' live records), its body by the data (the actor's,
	/// UWBodies for a thing). Nothing there: find_wall_coll's walk (UWMobileWorld.FindWallImpact).
	/// (b) THE HIT, THE WEAR AND THE DAGGER: the part picked against the probe, the flank from both headings, the weapon's
	/// enchantments and power, the poison share, the check and the dice (UWPlayerAttack.ResolveMelee, whose draws keep the
	/// original's order), the weapon's wear inside the check (frp_check), the blow through the world - a miss as the player's
	/// blow with 0 on a creature -, Altara's dagger broken by the Listener's death while it lands. A critical hit on the
	/// player wears the piece the part picks (WearOnCriticalHit); a destroyed piece lies as debris at his feet.
	/// (c) THE RESULT for the show (UWStrikeResult): sounds, the spark's spot, the target, part, damage, critical, blood,
	/// the power.
	/// </summary>
	public static class UWPlayerStrikeRules
	{
		/// <summary>Object 127 is the avatar; its height from COMOBJ.DAT is the blow's measure.</summary>
		public const int AvatarObjectId = 127;

		/// <summary>The avatar's height when COMOBJ.DAT has none.</summary>
		public const int FallbackAvatarHeight = 32;

		/// <summary>
		/// THE PROBE as resolve_attack builds it: a box (radius + 1) eighths to each side, (radius * 2 + 1) * 4 high, its bottom
		/// the swing's third of the avatar - towhere / 3 of the clicked ninth, a bash in the top corner above the head - plus the
		/// view's pitch / 0x200, centred (radius + 3) eighths ahead by move_along. False without a session player's motion.
		/// </summary>
		public static bool TryGetProbe(DataImport pOData, UWInventoryModel pOInventory, UWPlayerAttackState pOState, out UWStrikeProbe pOProbe)
		{
			pOProbe = default;

			UWSessionPlayer lOPlayer = UWSessionPlayer.Current;
			UWPlayerMotion lOMotion = lOPlayer != null ? lOPlayer.Motion : null;

			if (lOMotion == null || pOData == null)
				return false;

			UWObject lOWeapon = pOInventory != null ? pOInventory.GetEquipped(pOInventory.MainHandSlot) : null;
			int liWeaponId = lOWeapon == null || lOWeapon.ID > UWPlayerCritterRow.MeleeLastId ? UWCombat.FistObjectId : lOWeapon.ID;
			int liRadius = 0;
			int liAvatarHeight = FallbackAvatarHeight;

			if (pOData.CommonObjectProperties != null)
			{
				if (pOData.CommonObjectProperties.TryGet(liWeaponId, out UWCommonObjectProperties.Entry lOWeaponEntry))
					liRadius = lOWeaponEntry.Radius;

				if (pOData.CommonObjectProperties.TryGet(AvatarObjectId, out UWCommonObjectProperties.Entry lOAvatar) && lOAvatar.Height > 0)
					liAvatarHeight = lOAvatar.Height;
			}

			pOProbe = ProbeAt(new UWTilePos(lOMotion.Params.X >> 5, lOMotion.Params.Y >> 5), (lOMotion.CameraYaw >> 8) & 0xFF, lOMotion.FeetZPos,
				liRadius, liAvatarHeight, pOState != null ? pOState.PendingNinth : UWPlayerAttackState.MiddleNinth, lOPlayer.ViewPitch);

			return true;
		}

		/// <summary>The probe from the attacker's eighth cell, heading (256ths), feet, weapon size, avatar height, the clicked
		/// ninth (1 to 9) and the view's pitch (16 bit units, positive up).</summary>
		public static UWStrikeProbe ProbeAt(UWTilePos pOFrom, int piHeading, int piFeetZPos, int piRadius, int piAvatarHeight, int piNinth,
			int piPitch)
		{
			return new UWStrikeProbe
			{
				From = pOFrom,
				At = UWAreaSpellRules.MoveAlong(pOFrom, piHeading, piRadius + 3),
				Heading = piHeading,
				FeetZPos = piFeetZPos,
				Radius = piRadius,
				AvatarHeight = piAvatarHeight,
				OffsetZ = (piAvatarHeight * (piNinth / 3) / 3) + (piPitch / 0x200),
				OffsetExact = (piAvatarHeight * (piNinth / 3) / 3) + (piPitch / (float)0x200),
				HeightZ = ((piRadius * 2) + 1) * 4
			};
		}

		/// <summary>find_wall_coll on the probe (UWMobileWorld.FindWallImpact): where the walk first enters a wall, the spark
		/// at the eighth's spot, z + 8; false when the probe touches none or the walk does not reach it.</summary>
		public static bool FindWall(UWMobileWorld pOMobile, UWStrikeProbe pOProbe, out int piX8, out int piY8, out int piZ)
		{
			piX8 = 0;
			piY8 = 0;
			piZ = 0;

			return pOMobile != null && pOMobile.FindWallImpact(pOProbe.At.X, pOProbe.At.Y, pOProbe.BottomZ, pOProbe.Radius, pOProbe.HeightZ,
				pOProbe.From.X, pOProbe.From.Y, pOProbe.Heading, out piX8, out piY8, out piZ);
		}

		/// <summary>
		/// THE BLOW at its hit frame. pOMobile is the level's mobile world (the boxes and the walk), pOPlacement the level's
		/// placement (a worn-out piece's debris). The result tells the show what became of it.
		/// </summary>
		public static UWStrikeResult Strike(IUWWorld pIWorld, UWMobileWorld pOMobile, UWWorldPlacement pOPlacement, DataImport pOData,
			UWInventoryModel pOInventory, UWPlayerVitals pOVitals, UWPlayerAttackState pOState, IUWStrikeHost pIHost)
		{
			UWStrikeResult lOResult = new UWStrikeResult { Kind = UWStrikeKind.Air, MissSound = true };
			IUWCombatVariant lICombat = UWGameSession.Current.Game.Combat;

			if (!TryGetProbe(pOData, pOInventory, pOState, out UWStrikeProbe lOProbe) || pOMobile == null)
				return lOResult;

			lOResult.Probe = lOProbe;

			UWObject lOObject = null;
			UWCreatureActor lOActor = null;
			int liFound = UWPlayerAttack.BlowFoundNothing;

			if (pOVitals != null)
				liFound = pOMobile.FindBlowTarget(lOProbe.At.X, lOProbe.At.Y, lOProbe.BottomZ, lOProbe.Radius + 1, lOProbe.HeightZ,
					lOProbe.From.X, lOProbe.From.Y, out lOObject, out lOActor);

			UWObject lOTarget = lOActor != null ? lOActor.Npc : lOObject;

			if (lOTarget == null)
			{
				// resolve_attack asks the terrain only when its probe met no object at all (find_wall_coll).
				if (liFound != UWPlayerAttack.BlowFoundNothing)
				{
					lOResult.Kind = UWStrikeKind.StruckNothing;

					return lOResult;
				}

				if (FindWall(pOMobile, lOProbe, out int liX8, out int liY8, out int liZ))
				{
					lOResult.Kind = UWStrikeKind.Wall;
					lOResult.WallX8 = liX8;
					lOResult.WallY8 = liY8;
					lOResult.WallZ = liZ;
					lOResult.WallSound = lICombat.WallSound(fWeaponKind(pOInventory, lICombat));
					lOResult.MissSound = lICombat.MissSoundsAtWall;
				}

				return lOResult;
			}

			UWSessionWorld lOSession = pIWorld != null && pIWorld.Session != null ? pIWorld.Session.World : null;
			UWBody lOBody = lOActor != null ? lOActor.Body
				: lOSession != null ? lOSession.Bodies.Of(lOObject, lOSession.Actors, pIWorld.Level) : null;

			lOResult.Target = lOTarget;
			lOResult.Actor = lOActor;
			lOResult.Body = lOBody;

			if (lOBody == null || !lOBody.TakesBlows)
			{
				lOResult.Kind = UWStrikeKind.NoBlows;

				return lOResult;
			}

			fApplyHit(pIWorld, pOPlacement, pOData, pOInventory, pOVitals, pOState, pIHost, lICombat, lOResult);

			return lOResult;
		}

		/// <summary>The kind of the weapon in the hand, as the second game's sounds ask for it.</summary>
		private static int fWeaponKind(UWInventoryModel pOInventory, IUWCombatVariant pICombat)
		{
			UWObject lOWeapon = pOInventory != null ? pOInventory.GetEquipped(pOInventory.MainHandSlot) : null;

			return pICombat.PlayerWeaponKind(lOWeapon != null ? lOWeapon.ID : UWCombat.FistObjectId);
		}

		/// <summary>Whether the creature of this object bleeds when hit (its row's blood).</summary>
		public static bool Bleeds(DataImport pOData, UWObject pOTarget)
		{
			return pOTarget != null && pOData != null && pOData.ObjectClassProperties != null
				&& pOData.ObjectClassProperties.TryGetCritter(pOTarget.ID, out UWObjectClassProperties.Critter lOCritter) && lOCritter.BleedsOnHit;
		}

		private static void fApplyHit(IUWWorld pIWorld, UWWorldPlacement pOPlacement, DataImport pOData, UWInventoryModel pOInventory,
			UWPlayerVitals pOVitals, UWPlayerAttackState pOState, IUWStrikeHost pIHost, IUWCombatVariant pICombat, UWStrikeResult pOResult)
		{
			UWStrikeProbe lOProbe = pOResult.Probe;
			UWCreatureActor lOActor = pOResult.Actor;
			UWObject lOTarget = pOResult.Target;
			UWObject lOWeapon = pOInventory != null ? pOInventory.GetEquipped(pOInventory.MainHandSlot) : null;
			int liWeaponId = lOWeapon == null ? UWCombat.FistObjectId : lOWeapon.ID;

			// A CREATURE'S ARMOUR IS THAT OF THE PART HIT, the actor the defender; a thing takes no armour.
			IUWAttackDefender lIDefender = lOActor != null ? lOActor : UWAttackResolution.ObjectDefender;
			int liFlank = 0;
			int liPart = UWAttackResolution.NoPart;

			if (lOActor != null && pOVitals != null)
			{
				// THE PART IS PICKED AGAINST THE BLOW'S PROBE (resolve_attack hands pickloc the probe; combat C3, 2026-10-12).
				liPart = lOActor.PickPartHitBy(lOProbe.BottomZ, lOProbe.TopZ);

				// CalcFlankingBonus from both headings in eighths: 0 face to face, 4 from behind.
				liFlank = UWCritterRules.GetFlankingBonus(lOProbe.Heading >> 5, lOActor.Record != null ? lOActor.Record.FacingEighth : 0);
			}
			else if (pOVitals != null && lOTarget != null)
			{
				// compute_hitangle takes any target's heading - a door or a bench struck from its back takes more.
				liFlank = UWCritterRules.GetFlankingBonus(lOProbe.Heading >> 5, lOTarget.Heading);
			}

			// The wielded weapon's Accuracy or Damage enchantment (DoPlayerWeapon), and a special weapon's power (specweap).
			IList<UWObject> lORecords = pOData.Session != null && pOData.Session.PlayerState.Record.CharacterUw1 != null
				? pOData.Session.PlayerState.Record.CharacterUw1.InventoryRecords : null;

			UWPlayerAttack.GetWeaponEnchantment(lOWeapon, lORecords, out int liEnchantAccuracy, out int liEnchantDamage);

			int liWeaponPower = UWPlayerAttack.GetSpecialWeapon(lOWeapon, lORecords);
			int liWeaponKind = fWeaponKind(pOInventory, pICombat);
			bool lbBleeds = lOActor != null && Bleeds(pOData, lOTarget);

			// Poison Weapon: frp_check adds its share for a sharp weapon on a creature that bleeds.
			int liPoisonShare = lbBleeds && liWeaponKind == UWCombatVariantUw2.SharpWeapon && pIHost != null ? pIHost.PoisonWeaponShare : 0;

			UWPlayerAttack.MeleeResult lONumbers = UWPlayerAttack.ResolveMelee(pOData, liWeaponId,
				UWPlayerAttackState.CombatKindOf(pOState != null ? pOState.PendingKind : AttackTypes.Ready),
				pOState != null ? pOState.PendingCharge : 0f,
				pOVitals != null ? pOVitals.Strength : 0,
				pOVitals != null ? pOVitals.Attack : 0,
				pOVitals != null ? pOVitals.Dexterity : 0,
				pOVitals != null ? pOVitals.GetSkill(UWPlayerData.Skill.Unarmed) : 0,
				pOVitals != null ? (System.Func<UWPlayerData.Skill, int>)pOVitals.GetSkill : null,
				lIDefender, liPart,
				pOVitals != null && pOVitals.IsEasyDifficulty, liFlank, liEnchantAccuracy + (pIHost != null ? pIHost.MeleeAttackBonus : 0), liEnchantDamage,
				lOTarget != null ? lOTarget.ID : -1, lOActor != null && lOActor.WearsWeaponOnCriticalFailure,
				(piCount, piRange) => fWearWeapon(pIWorld, pOPlacement, pOData, pOInventory, pIHost, piCount, piRange), liWeaponKind, liPoisonShare);

			pOResult.Numbers = lONumbers;
			pOResult.Part = liPart;
			pOResult.Bleeds = lbBleeds;
			pOResult.WeaponPower = liWeaponPower;
			pOResult.MissSound = false;

			if (lONumbers.NoWeapon)
			{
				pOResult.Kind = UWStrikeKind.NoWeapon;

				return;
			}

			if (!lONumbers.Hit)
			{
				// Blocked: the sound at the target (do_miss, by the player's own row's kinds); the creature still notices the
				// strike - the player's blow with 0 through the world.
				pOResult.Kind = UWStrikeKind.Blocked;
				pOResult.BlockedSound = lONumbers.Outcome.BlockedSound;

				if (lOActor != null && pIWorld != null)
					pIWorld.Damage(UWDamageTarget.Creature(lOActor.Index, lOActor.Body), lONumbers.Outcome.Blow);

				return;
			}

			pOResult.Kind = UWStrikeKind.Hit;
			pOResult.Damage = lONumbers.Damage;
			pOResult.Critical = lONumbers.Check == UWSkillCheck.ResultEnum.CriticalSuccess;

			// The hit sound louder by the damage BEFORE the armour (label 938, the armour only at A04-A10).
			pOResult.HitSound = pICombat.MeleeHitSound(liWeaponKind);
			pOResult.HitVolume = lONumbers.Outcome.HitVolume;

			// using_altaras_dagger (uw2 combat/COMBAT.C:625): while a blow with the jewelled dagger lands, the Listener's
			// death_check may break it; cleared after the blow.
			UWSpecialDeathsUw2.AltarasDaggerStrike = lOWeapon != null && lOWeapon.ID == pICombat.AltarasDaggerId
				? (System.Action)(() => fBreakAltarasDagger(pIWorld, pOData, pOInventory, lOWeapon))
				: null;

			try
			{
				// The player's own strike is bash damage, through the world: the creature is not told, its damage event
				// charges the player (UWBlow.PlayerBlow).
				if (pIWorld != null)
					pIWorld.Damage(lOActor != null ? UWDamageTarget.Creature(lOActor.Index, lOActor.Body) : UWDamageTarget.ObjectOf(null, pOResult.Body),
						lONumbers.Outcome.Blow);
			}
			finally
			{
				UWSpecialDeathsUw2.AltarasDaggerStrike = null;
			}

			// criti as the original keeps it (UWAttackResolution.LastCritical): this blow's against a creature, the last
			// roll's against a thing.
			pOResult.PowerFires = UWCombatVariantUw2.PowerFires(liWeaponPower, UWAttackResolution.LastCritical);
		}

		/// <summary>
		/// A critical hit on the player wears the piece the body part picks by 2d4 (UWEquipmentWear) - the creature's blow.
		/// </summary>
		public static void WearOnCriticalHit(IUWWorld pIWorld, UWWorldPlacement pOPlacement, DataImport pOData, UWInventoryModel pOInventory,
			IUWStrikeHost pIHost, int piPart)
		{
			if (pOInventory == null)
				return;

			int liSlot = UWCritterCombat.GetCriticalEquipmentSlot(piPart, !pOInventory.IsLeftHanded, UWRandom.Next(0, 5));

			fWearEquipment(pIWorld, pOPlacement, pOData, pOInventory, pIHost, UWInventoryModel.FromSavegameSlot(liSlot),
				UWRandom.RollDice(UWEquipmentWear.CriticalHitDiceCount, UWEquipmentWear.CriticalHitDiceRange), false);
		}

		/// <summary>The weapon hand wears by count d range - only a melee weapon does.</summary>
		private static void fWearWeapon(IUWWorld pIWorld, UWWorldPlacement pOPlacement, DataImport pOData, UWInventoryModel pOInventory,
			IUWStrikeHost pIHost, int piDiceCount, int piDiceRange)
		{
			if (pOInventory != null)
				fWearEquipment(pIWorld, pOPlacement, pOData, pOInventory, pIHost, pOInventory.MainHandSlot, UWRandom.RollDice(piDiceCount, piDiceRange),
					true);
		}

		/// <summary>
		/// ovr120_C0F: the piece in the slot takes the damage, the line goes to the scroll, and a destroyed piece leaves the
		/// inventory and lies as a NEW pile of debris at the player's feet (CreateObj's quality, near_mob_put_at: the tail of
		/// the square's list).
		/// </summary>
		private static void fWearEquipment(IUWWorld pIWorld, UWWorldPlacement pOPlacement, DataImport pOData, UWInventoryModel pOInventory,
			IUWStrikeHost pIHost, UWArmorItemMap.BodySlot peSlot, int piDamage, bool pbWeaponTest)
		{
			if (pOInventory == null || pOData == null)
				return;

			UWObject lOItem = pOInventory.GetEquipped(peSlot);

			if (pbWeaponTest ? !UWEquipmentWear.IsWearableWeapon(lOItem) : !UWEquipmentWear.IsWearableArmour(lOItem, peSlot))
				return;

			UWEquipmentWear.Outcome leOutcome = UWEquipmentWear.Wear(lOItem, piDamage, pOData, out string lsMessage);

			if (leOutcome == UWEquipmentWear.Outcome.None)
				return;

			if (pIHost != null)
				pIHost.AddMessage(lsMessage);

			if (leOutcome == UWEquipmentWear.Outcome.Destroyed)
			{
				pOInventory.RemoveItem(lOItem);

				UWPlayerMotion lOMotion = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Motion : null;

				if (pOPlacement != null && lOMotion != null)
				{
					int liTileX = lOMotion.Params.X >> 8;
					int liTileY = lOMotion.Params.Y >> 8;
					int liXPos = (lOMotion.Params.X >> 5) & 7;
					int liYPos = (lOMotion.Params.Y >> 5) & 7;
					UWObject lOPile = pOPlacement.PrepareNew(UWGameSession.Current.Game.Combat.DebrisOf(lOItem.ID, UWDamageTypes.Physical, pOData),
						liTileX, liTileY, 0, -1, null);

					if (lOPile != null)
						pOPlacement.PlaceAtFloor(lOPile, liTileX, liTileY, liXPos, liYPos, pOPlacement.FloorZPosAtPoint(liTileX, liTileY,
							UWUnits.SubTileToWorldAxis(liTileX, liXPos), UWUnits.SubTileToWorldAxis(liTileY, liYPos)), UWWorldEdit.Arrival.PutDown);
				}
			}

			pOInventory.NotifyChanged();

			if (pIHost != null)
				pIHost.EquipmentWorn();
		}

		/// <summary>
		/// The Listener's death by Altara's dagger (death_check, uw2 event/WORLDEV.C:834): the dagger leaves the hand, becomes
		/// a broken dagger (0xC7) with its picture from the new id and is put down beside the player (near_mob_put_at with
		/// radius 6, ours DropAroundPlayer's 5).
		/// </summary>
		private static void fBreakAltarasDagger(IUWWorld pIWorld, DataImport pOData, UWInventoryModel pOInventory, UWObject pODagger)
		{
			if (pOInventory == null || pODagger == null)
				return;

			pOInventory.RemoveItem(pODagger);
			pODagger.ID = (ushort)UWSpecialDeathsUw2.BrokenDaggerId;

			if (pOData != null)
				UWObjectAppearance.Apply(pODagger, pOData.Textures, pIWorld != null && pIWorld.Level != null ? pIWorld.Level.TextureInfos : null);

			if (pIWorld != null)
				pIWorld.DropAroundPlayer(pODagger);

			pOInventory.NotifyChanged();
		}
	}
}
