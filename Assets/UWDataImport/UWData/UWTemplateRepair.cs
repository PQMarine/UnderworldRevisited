using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE DYING TEMPLATES OF OLD SAVES (per user 2026-11-28: the giant rat generator of UW1 level 1 at 3/17 made a rat
	/// every few nights, and every rat died at its first tick near the player, while the bat of the same night lived).
	///
	/// A creation trap copies its template creature byte for byte (UWTrapRules, UWObject.Clone). Until 2026-10-11 the copy
	/// shared the template's nineteen creature bytes, so a copy that fought and died wrote its state - the dying animation
	/// 0x0C among it - into the template, and the save kept it. Every copy made from such a template since inherits the
	/// dying animation and finishes its death at its first tick. The code is fixed; the saves made with it before are not.
	///
	/// THE REPAIR, when a first-game save's LEV.ARK is read (UWSaveCodec): a creation trap's template - a mobile record
	/// its link names, lying in no square's list and not on the active list - whose animation is the dying one gets its
	/// nineteen creature bytes back from the game's own DATA\LEV.ARK, where the same slot holds the same kind. The template
	/// is never shown or moved, so its only state is the one its copies take; the original's templates never die. A
	/// template whose kind the data holds elsewhere is left alone.
	/// </summary>
	public static class UWTemplateRepair
	{
		/// <summary>The animation of a dying creature (UWCritterBrain.AnimDying).</summary>
		private const int DyingAnimation = UWCritterBrain.AnimDying;

		/// <summary>Bits 0-5 of the animation byte.</summary>
		private const int AnimationMask = 0x3F;

		/// <summary>The creature bytes start here in a mobile record.</summary>
		private const int CreatureBytesStart = UWLevArkLayout.MobileRecordSize - UWNpcRecordCodec.ByteCount;

		/// <summary>
		/// Repairs the dying templates of the first game's levels in pySave (a save's LEV.ARK, changed in place) from pyData
		/// (the game's DATA\LEV.ARK). The block offsets are those of pOFile's map blocks. Returns the repaired templates as
		/// "level n slot s (id 0x..)", empty when there was nothing to do or no data to repair from.
		/// </summary>
		public static List<string> Repair(byte[] pySave, byte[] pyData, UWLevArkFile pOFile)
		{
			List<string> lORepaired = new List<string>();

			if (pySave == null || pyData == null || pOFile == null)
				return lORepaired;

			List<uint> lOSave = UWLevArkCodec.ReadBlockOffsets(pySave);
			List<uint> lOData = UWLevArkCodec.ReadBlockOffsets(pyData);

			for (int liLevel = 0; liLevel < pOFile.LevelCount; liLevel++)
			{
				int liBlock = pOFile.MapBlock(liLevel);

				if (liBlock >= lOSave.Count || liBlock >= lOData.Count)
					continue;

				int liSave = (int)lOSave[liBlock];
				int liData = (int)lOData[liBlock];

				if (liSave <= 0 || liData <= 0 || liSave + UWLevArkLayout.CommonBlockSize > pySave.Length
					|| liData + UWLevArkLayout.CommonBlockSize > pyData.Length)
					continue;

				fRepairLevel(pySave, liSave, pyData, liData, liLevel + 1, lORepaired);
			}

			return lORepaired;
		}

		private static void fRepairLevel(byte[] pySave, int piSave, byte[] pyData, int piData, int piLevel, List<string> pORepaired)
		{
			HashSet<int> lOListed = fListed(pySave, piSave);

			for (int liStatic = UWLevArkLayout.MobileCount; liStatic < UWLevArkLayout.ObjectCount; liStatic++)
			{
				int liAt = piSave + UWLevArkLayout.StaticBase + (liStatic - UWLevArkLayout.MobileCount) * UWLevArkLayout.StaticRecordSize;
				int liWord0 = UWBinary.ReadU16(pySave, liAt);
				int liWord3 = UWBinary.ReadU16(pySave, liAt + 6);

				// A creation trap in a square's list, its link a template (no quantity bit, a mobile slot).
				if ((liWord0 & 0x1FF) != UWObjectMechanics.CreateObjectTrapId || (liWord0 & 0x8000) != 0 || !lOListed.Contains(liStatic))
					continue;

				int liTemplate = liWord3 >> 6;

				if (liTemplate < UWLevArkLayout.FirstFreeMobileSlot || liTemplate >= UWLevArkLayout.MobileCount || lOListed.Contains(liTemplate)
					|| fIsActive(pySave, piSave, liTemplate))
					continue;

				int liRecord = piSave + UWLevArkLayout.MobileBase + liTemplate * UWLevArkLayout.MobileRecordSize;
				int liOriginal = piData + UWLevArkLayout.MobileBase + liTemplate * UWLevArkLayout.MobileRecordSize;

				if ((pySave[liRecord + CreatureBytesStart + UWNpcRecordCodec.AnimationByte] & AnimationMask) != DyingAnimation)
					continue;

				int liKind = UWBinary.ReadU16(pySave, liRecord) & 0x1FF;

				if ((UWBinary.ReadU16(pyData, liOriginal) & 0x1FF) != liKind)
					continue;

				System.Array.Copy(pyData, liOriginal + CreatureBytesStart, pySave, liRecord + CreatureBytesStart, UWNpcRecordCodec.ByteCount);
				pORepaired.Add(string.Format("level {0} slot {1} (id 0x{2:X})", piLevel, liTemplate, liKind));
			}
		}

		/// <summary>Every object in a square's list (the lists' chains through word 2, not into contents).</summary>
		private static HashSet<int> fListed(byte[] pyArk, int piBlock)
		{
			HashSet<int> lOListed = new HashSet<int>();

			for (int liTile = 0; liTile < UWLevArkLayout.TileCount; liTile++)
			{
				int liIndex = (int)(UWBinary.Read32(pyArk, piBlock + liTile * UWLevArkLayout.TileRecordSize) >> UWLevArkLayout.TileFirstObjectShift);

				for (int liSteps = 0; liIndex > 0 && liIndex < UWLevArkLayout.ObjectCount && liSteps < UWLevArkLayout.ObjectCount; liSteps++)
				{
					if (!lOListed.Add(liIndex))
						break;

					int liAt = liIndex < UWLevArkLayout.MobileCount
						? piBlock + UWLevArkLayout.MobileBase + liIndex * UWLevArkLayout.MobileRecordSize
						: piBlock + UWLevArkLayout.StaticBase + (liIndex - UWLevArkLayout.MobileCount) * UWLevArkLayout.StaticRecordSize;

					liIndex = UWBinary.ReadU16(pyArk, liAt + 4) >> 6;
				}
			}

			return lOListed;
		}

		/// <summary>Whether a mobile slot is on the level's active list (a creature or a thing in the world).</summary>
		private static bool fIsActive(byte[] pyArk, int piBlock, int piSlot)
		{
			return UWLevArkCodec.ReadActiveMobiles(pyArk, piBlock).Contains(piSlot);
		}
	}
}
