using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The anvil (UWRepairRules): get_rep_diff, do_repair
    /// and repair_item of event/WORLDEV.C (UnderworldExhumed).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int RepairSlingId = 0x18;

        private const int RepairBowId = 0x19;

        private const int RepairCrossbowId = 0x1A;

        private const int RepairSwordId = 0x04;

        private const int RepairLeatherArmourId = 0x20;

        private void CheckRepair(DataImport data)
        {
            Check.Group("Repair at the anvil (UWRepairRules)");

            CheckRepairDurability(data);
            CheckRepairResolve();
            CheckRepairAttempt(data);
        }

        /// <summary>do_repair after the skill check, with scripted rolls.</summary>
        private void CheckRepairResolve()
        {
            ExpectResolve("critical failure: 61 beats quality 40 plus skill 20, destroyed, quality kept",
                40, 20, UWSkillCheck.ResultEnum.CriticalFailure, new[] { 61 }, UWRepairRules.OutcomeEnum.Destroyed, 40, "64");
            ExpectResolve("critical failure: 60 does not beat it, loses 4 + 7",
                40, 20, UWSkillCheck.ResultEnum.CriticalFailure, new[] { 60, 7 }, UWRepairRules.OutcomeEnum.Damaged, 29, "64 8");
            ExpectResolve("critical failure: quality plus skill 63 never breaks by the roll",
                30, 33, UWSkillCheck.ResultEnum.CriticalFailure, new[] { 63, 0 }, UWRepairRules.OutcomeEnum.Damaged, 26, "64 8");
            ExpectResolve("critical failure: a loss that leaves nothing destroys, quality 0",
                5, 0, UWSkillCheck.ResultEnum.CriticalFailure, new[] { 0, 3 }, UWRepairRules.OutcomeEnum.Destroyed, 0, "64 8");
            ExpectResolve("success: landing on exactly 63 is partially",
                55, 25, UWSkillCheck.ResultEnum.Success, new int[0], UWRepairRules.OutcomeEnum.Partially, 63, "");
            ExpectResolve("success: going past 63 is fully, held at 63",
                56, 25, UWSkillCheck.ResultEnum.Success, new int[0], UWRepairRules.OutcomeEnum.Fully, 63, "");
            ExpectResolve("critical success: fully",
                10, 0, UWSkillCheck.ResultEnum.CriticalSuccess, new int[0], UWRepairRules.OutcomeEnum.Fully, 63, "");
            ExpectResolve("failure: no effect",
                10, 0, UWSkillCheck.ResultEnum.Failure, new int[0], UWRepairRules.OutcomeEnum.NoEffect, 10, "");
        }

        private void ExpectResolve(string name, int quality, int skill, UWSkillCheck.ResultEnum check,
            int[] rolls, UWRepairRules.OutcomeEnum expected, int expectedQuality, string expectedRanges)
        {
            RecordingRandom random = new RecordingRandom(rolls);
            UWObject item = new UWObject(RepairSwordId) { Quality = (ushort)quality };

            Session.Random.Use(random);

            try
            {
                UWRepairRules.OutcomeEnum outcome = Session.RepairRules.Resolve(item, check, skill);

                Check.Str("repair: " + name, outcome + " " + item.Quality + " [" + string.Join(" ", random.Ranges) + "]",
                    expected + " " + expectedQuality + " [" + expectedRanges + "]");
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>repair_item's line and the fate of a destroyed item: the skill roll (0..30),
        /// the destruction roll, then Obj_Elem_Fate's two draws of 0..0x7FFF.</summary>
        private void CheckRepairAttempt(DataImport data)
        {
            string name = data.GameData.Texts.ObjectName(RepairSwordId);
            UWObject item = new UWObject(RepairSwordId) { Quality = 0 };
            UWRepairRules.Result result = AttemptWith(item, data, 0, 0, 63, 0, 0);

            Check.Str("attempt: destroyed, with the name and a full stop", result.Message,
                data.GameData.Texts.General(UWRepairRules.CannotRepairMessage - 2) + name + ".");
            ExpectBool("attempt: ... and it leaves", result.Destroyed, true);

            item = new UWObject(RepairSwordId) { Quality = 20, DoorDirection = true };
            result = AttemptWith(item, data, 0, 0, 63, 0, 0);

            Check.Str("attempt: a tenacious item survives: \"You cannot repair that.\" without a name", result.Message,
                data.GameData.Texts.General(UWRepairRules.CannotRepairMessage));
            ExpectBool("attempt: ... it stays", result.Destroyed, false);
            ExpectInt("attempt: ... with its quality", item.Quality, 20);

            result = AttemptWith(new UWObject(RepairBowId), data, 30, 30);
            ExpectInt("attempt: a bow takes no time", result.Minutes, 0);
            Check.Str("attempt: ... and cannot be repaired", result.Message, data.GameData.Texts.General(UWRepairRules.CannotRepairMessage));
        }

        private UWRepairRules.Result AttemptWith(UWObject item, DataImport data, int skill, params int[] rolls)
        {
            Session.Random.Use(new RecordingRandom(rolls));

            try
            {
                return Session.RepairRules.Attempt(item, skill);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>get_rep_diff: the minor class 0x10-0x1F answers -1, launchers included.</summary>
        private static void CheckRepairDurability(DataImport data)
        {
            ExpectInt("durability: a sling cannot be repaired", data.Session.RepairRules.GetDurability(new UWObject(RepairSlingId)), -1);
            ExpectInt("durability: a bow cannot be repaired", data.Session.RepairRules.GetDurability(new UWObject(RepairBowId)), -1);
            ExpectInt("durability: a crossbow cannot be repaired", data.Session.RepairRules.GetDurability(new UWObject(RepairCrossbowId)), -1);
            ExpectBool("durability: a sword has one", data.Session.RepairRules.GetDurability(new UWObject(RepairSwordId)) >= 0, true);
            ExpectBool("durability: leather armour has one",
                data.Session.RepairRules.GetDurability(new UWObject(RepairLeatherArmourId)) >= 0, true);

            string question;

            ExpectBool("question: none for the bow", data.Session.RepairRules.TryGetQuestion(new UWObject(RepairBowId), 10, out question), false);
            Check.Str("message 143", data.GameData.Texts.General(UWRepairRules.CannotRepairMessage), "You cannot repair that.");
        }
    }
}
