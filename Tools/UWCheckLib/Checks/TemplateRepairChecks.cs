using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
	/// <summary>
	/// THE DYING TEMPLATES OF OLD SAVES (UWTemplateRepair, 2026-11-28): the game's own level 1 as a save, the giant rat's
	/// template (slot 255, the creation trap at 3/17) given the dying animation and a fight's state as the shared bytes of
	/// before 2026-10-11 left it; the repair restores exactly its nineteen creature bytes and touches an intact save not.
	/// </summary>
	public static partial class SelfChecks
	{
		private static void fCheckTemplateRepair(CheckContext pOContext)
		{
			Check.Group("Template repair: a dying creation-trap template of an old save restored from the game's data");

			string lsData = pOContext.DataPath != null ? Path.Combine(pOContext.DataPath, "LEV.ARK") : null;

			if (lsData == null || !File.Exists(lsData))
			{
				Check.Pass("template repair", "no LEV.ARK in the data folder - skipped");
				return;
			}

			byte[] lyData = File.ReadAllBytes(lsData);
			UWLevArkFile lOFile = UWGameProfiles.Uw1.LevArk;

			Check.Str("an intact save: nothing repaired", string.Join(", ", UWTemplateRepair.Repair((byte[])lyData.Clone(), lyData, lOFile)), string.Empty);

			byte[] lySave = (byte[])lyData.Clone();
			int liRecord = (int)UWLevArkCodec.ReadBlockOffsets(lySave)[lOFile.MapBlock(0)] + UWLevArkLayout.MobileBase + 255 * UWLevArkLayout.MobileRecordSize;
			byte[] lyFight = { 0x08, 0xa0, 0x04, 0x08, 0x30, 0x90, 0x80, 0x82, 0x24, 0x08, 0x01, 0x02, 0x84, 0x0c, 0x10, 0x0d, 0x1c, 0x01, 0x00 };

			System.Array.Copy(lyFight, 0, lySave, liRecord + 8, lyFight.Length);

			string lsRepaired = string.Join(", ", UWTemplateRepair.Repair(lySave, lyData, lOFile));
			bool lbSame = true;

			for (int liAt = 0; liAt < lySave.Length; liAt++)
				lbSame &= lySave[liAt] == lyData[liAt];

			Check.Str("the rat's template dying (as SAVE4 of 2026-11-28 had it): repaired, the save as the data again",
				lsRepaired + " | " + lbSame, "level 1 slot 255 (id 0x43) | True");

			// A dying record that is no creation trap's template stays (a creature dying in the world when saved).
			byte[] lyOther = (byte[])lyData.Clone();
			int liLevel = (int)UWLevArkCodec.ReadBlockOffsets(lyOther)[lOFile.MapBlock(0)];
			int liActive = UWLevArkCodec.ReadActiveMobiles(lyOther, liLevel)[2];

			lyOther[liLevel + UWLevArkLayout.MobileBase + liActive * UWLevArkLayout.MobileRecordSize + 0x15] = 0x0C;
			Check.Str("a creature in the world dying when saved: left alone", string.Join(", ", UWTemplateRepair.Repair(lyOther, lyData, lOFile)), string.Empty);
		}
	}
}
