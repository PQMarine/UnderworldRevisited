using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLAYER AS THE DEFENDER of a blow or a missile, ONCE FOR BOTH GAMES (cleanup plan 2, phase E step E3a,
	/// 2026-12-04): what UWAttackResolution asks of the struck body, answered from the session's player - his
	/// defence, his enchantment protection and armour of a part, whether the piece on a part is metal (do_miss), and
	/// the wear of that piece on a critical hit (frp_check).
	///
	/// Until this step it stood twice with the same lines: UWPlayerCombatant over the first game's UWCharacter
	/// (cleanup step 4.9) and the class Defender nested in UWVitalsUw2. Both read the vitals, the worn status and the
	/// inventory model that the session's player holds since step E2a - the very objects, as the smoke run's step
	/// 'session player' checks in every frame. What differs is who wears the piece down, a hook of the game around it.
	///
	/// THE STATUS IS READ AS IT STANDS: whoever hands this to a blow refreshes it first, as before (the first game's
	/// UWCreatureWorld, the second game's UWVitalsUw2.Combatant).
	/// </summary>
	public sealed class UWPlayerDefender : IUWAttackDefender
	{
		private readonly UWSessionPlayer mOPlayer;

		/// <summary>The piece of the struck part wears down (UWEquipmentWear through the game's own way: the first
		/// game's Interaction, the second game's attack host). Null: nothing wears.</summary>
		public Action<int> WearOnCriticalHit;

		public UWPlayerDefender(UWSessionPlayer pOPlayer)
		{
			mOPlayer = pOPlayer;
		}

		public UWDefenderKind DefenderKind => UWDefenderKind.Player;

		/// <summary>THE CHECK VALUE IS THE PLAYER'S ROW BYTE 0x12, not his Defence skill: the original puts the
		/// skill plus half the skill of the weapon in hand there (PlayerStatusUpdate_ovr133_784, labels 86A-938,
		/// see UWPlayerCritterRow). 0 without vitals.</summary>
		public int Defence
		{
			get
			{
				UWPlayerVitals lOVitals = mOPlayer.Vitals;
				UWArmourProtection.Status lOStatus = mOPlayer.Status;

				return lOVitals != null && lOStatus != null
					? UWPlayerCritterRow.GetDefence(lOVitals.Defence, lOVitals.GetSkill(lOStatus.WeaponSkill))
					: 0;
			}
		}

		/// <summary>How much protection an enchantment gives at this part - it lowers the hit chance, not the
		/// damage (UWArmourProtection).</summary>
		public int ProtectionAt(int piPart)
		{
			UWArmourProtection.Status lOStatus = mOPlayer.Status;

			return lOStatus != null && piPart >= 0 && piPart < lOStatus.Protection.Length ? lOStatus.Protection[piPart] : 0;
		}

		/// <summary>His armour of the part - the damage pipeline subtracts it (UWDamageRequest).</summary>
		public int ArmourAt(int piPart)
		{
			UWArmourProtection.Status lOStatus = mOPlayer.Status;

			return lOStatus != null && piPart >= 0 && piPart < lOStatus.Armour.Length ? lOStatus.Armour[piPart] : 0;
		}

		/// <summary>Whether the player's piece on this part is metal for do_miss: the slot of the part ((part + 1)
		/// &amp; 3 of helm, chest, gloves, leggings), not empty, not leather.</summary>
		public bool IsArmourMetalAt(int piPart)
		{
			UWInventoryModel lOInventory = mOPlayer.Inventory;

			if (lOInventory == null)
				return false;

			UWArmorItemMap.BodySlot leSlot;

			switch (piPart)
			{
				case UWArmourProtection.PartBody: leSlot = UWArmorItemMap.BodySlot.Chest; break;
				case UWArmourProtection.PartHands: leSlot = UWArmorItemMap.BodySlot.Gloves; break;
				case UWArmourProtection.PartLegs: leSlot = UWArmorItemMap.BodySlot.Legs; break;
				default: leSlot = UWArmorItemMap.BodySlot.Helmet; break;
			}

			UWObject lOPiece = lOInventory.GetEquipped(leSlot);

			return lOPiece != null && !UWCritterCombat.IsLeatherArmour(lOPiece.ID);
		}

		/// <summary>The piece in the slot of UWCritterCombat.GetCriticalEquipmentSlot wears by 2d4 (UWEquipmentWear).</summary>
		public void OnCriticalHit(int piPart)
		{
			WearOnCriticalHit?.Invoke(piPart);
		}
	}
}
