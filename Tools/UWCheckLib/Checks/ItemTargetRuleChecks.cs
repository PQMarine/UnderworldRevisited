using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Cleanup step 2.4 (2026-10-12): UWItemTargetRules (which carried item asks for which
    /// target and what it does there) and the own effect of a thing used in the world (UWWorldUseRules
    /// until G-f3e-2, now UseObj's dispatch UWUseDispatch), pinned with the answers the four id lists of UWItemDrag and Interaction gave
    /// before they were folded into the two tables, and the wording of the messages they print.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckItemTargetRules(DataImport pOData)
        {
            Check.Group("Item target rules (UWItemTargetRules, UWUseDispatch)");

            fCheckItemTargetClassify(pOData);
            fCheckItemTargetTable();
            fCheckWorldUseTable();

            Check.Str("message 158", UWText.General(pOData, UWItemTargetRules.PoleTriggersSwitchMessage),
                "Using the pole you trigger the switch.");
            Check.Str("message 153", UWText.General(pOData, UWClickRules.CannotUseThatMessage), "You cannot use that.");
            Check.Str("message 124", UWText.General(pOData, UWGameProfiles.Uw1.Use.LightsOnlyEquippedString),
                "Lights may only be used if equipped.");
            Check.Str("message 275", UWText.General(pOData, UWObjectMechanics.CauldronMessageIndex), "The cauldron is empty.");
            Check.Str("refusal with the item's name", UWItemMessages.CannotBeUsedOnThat(pOData, UWObjectMechanics.SpikeObjectId),
                "The spike cannot be used on that.");

            // The tools' own refusals (C4, 2026-10-15).
            Check.Str("message 159, the pole's", UWText.General(pOData, UWItemTargetRules.PoleCannotBeUsedMessage),
                "The pole cannot be used on that.");
            Check.Str("message 129, the spike's", UWText.General(pOData,
                UWItemApplications.SpikeDoor(new UWObject(0x80), false).MessageIndex), "You can only spike closed doors.");
            Check.Str("message 4, the lockpick's on a thing without a lock", UWText.General(pOData,
                UWLockRules.PickLock(null, new UWObject(0x80), UWLockRules.FindLoadedLock(new UWObject(0x80)), 30).MessageIndex),
                "There is no lock on that.");
            Check.Int("... and the key's the same line", UWLockRules.ToggleWithKey(null, null, null, false,
                new UWObject(ItemTargetKeyId)), 4);
            Check.Str("message 133, bones, orb rock, Key of Infinity", UWText.General(pOData, UWStringIds.NoEffectMessage),
                "It seems to have no effect.");
        }

        private const int ItemTargetKeyId = 0x102;

        private const int ItemTargetSwordId = 0x04;

        private static void fCheckItemTargetClassify(DataImport pOData)
        {
            fExpectClassify(pOData, "pole", UWObjectMechanics.PoleObjectId, UWItemTargetRules.TargetKind.World);
            fExpectClassify(pOData, "spike", UWObjectMechanics.SpikeObjectId, UWItemTargetRules.TargetKind.World);
            fExpectClassify(pOData, "rock hammer", UWObjectMechanics.RockHammerObjectId, UWItemTargetRules.TargetKind.World);
            fExpectClassify(pOData, "orb rock", UWObjectMechanics.OrbRockObjectId, UWItemTargetRules.TargetKind.World);
            fExpectClassify(pOData, "Key of Infinity", UWObjectMechanics.KeyOfInfinityObjectId, UWItemTargetRules.TargetKind.World);
            fExpectClassify(pOData, "bones", UWEndgameRules.FirstBonesObjectId, UWItemTargetRules.TargetKind.World);
            fExpectClassify(pOData, "a key", ItemTargetKeyId, UWItemTargetRules.TargetKind.World);
            fExpectClassify(pOData, "the lockpick", UWObjectMechanics.LockpickObjectId, UWItemTargetRules.TargetKind.World);
            fExpectClassify(pOData, "the oil flask", UWObjectMechanics.OilFlaskObjectId, UWItemTargetRules.TargetKind.Carried);
            fExpectClassify(pOData, "the lock object", UWObjectMechanics.LockObjectId, UWItemTargetRules.TargetKind.None);
            fExpectClassify(pOData, "the anvil, carried", UWObjectMechanics.AnvilObjectId, UWItemTargetRules.TargetKind.None);
            fExpectClassify(pOData, "a torch (at once)", UWObjectMechanics.TorchObjectId, UWItemTargetRules.TargetKind.None);
            fExpectClassify(pOData, "a sword", ItemTargetSwordId, UWItemTargetRules.TargetKind.None);
            fExpectInt("classify: nothing asks for nothing", (int)UWItemTargetRules.Classify(null, pOData),
                (int)UWItemTargetRules.TargetKind.None);

            fExpectInt("sort: a door", (int)UWItemTargetRules.SortOf(0x140, true), (int)UWItemTargetRules.TargetSort.Door);
            fExpectInt("sort: a chest", (int)UWItemTargetRules.SortOf(UWObjectMechanics.ChestObjectId, false),
                (int)UWItemTargetRules.TargetSort.WorldContainer);
            fExpectInt("sort: the nightstand", (int)UWItemTargetRules.SortOf(UWObjectMechanics.NightstandObjectId, false),
                (int)UWItemTargetRules.TargetSort.WorldContainer);
            fExpectInt("sort: a sack is a thing", (int)UWItemTargetRules.SortOf(0x80, false), (int)UWItemTargetRules.TargetSort.Thing);
        }

        private static void fExpectClassify(DataImport pOData, string psName, int piId, UWItemTargetRules.TargetKind peExpected)
        {
            fExpectInt("classify: " + psName + " asks for " + peExpected,
                (int)UWItemTargetRules.Classify(new UWObject((ushort)piId), pOData), (int)peExpected);
        }

        /// <summary>Every item against every sort of target, as fTryUseItemOnTarget and the anvil
        /// and oil branches answered.</summary>
        private static void fCheckItemTargetTable()
        {
            UWItemTargetRules.TargetSort[] lOSorts =
            {
                UWItemTargetRules.TargetSort.Thing, UWItemTargetRules.TargetSort.Door,
                UWItemTargetRules.TargetSort.WorldContainer, UWItemTargetRules.TargetSort.Carried
            };

            // The tools' own refusals on carried things too (C4, decided 2026-10-15): mous_in_inv
            // calls the same second half as mous_in_3d.
            fExpectRow("pole", UWObjectMechanics.PoleObjectId, lOSorts, UWItemTargetRules.Action.FireSwitch,
                UWItemTargetRules.Action.FireSwitch, UWItemTargetRules.Action.FireSwitch, UWItemTargetRules.Action.PoleOnCarried);
            fExpectRow("lockpick", UWObjectMechanics.LockpickObjectId, lOSorts, UWItemTargetRules.Action.PickLock,
                UWItemTargetRules.Action.PickLock, UWItemTargetRules.Action.PickLock, UWItemTargetRules.Action.PickLock);
            fExpectRow("key", ItemTargetKeyId, lOSorts, UWItemTargetRules.Action.ToggleLock,
                UWItemTargetRules.Action.ToggleLock, UWItemTargetRules.Action.ToggleLock, UWItemTargetRules.Action.ToggleLock);
            fExpectRow("Key of Infinity", UWObjectMechanics.KeyOfInfinityObjectId, lOSorts, UWItemTargetRules.Action.KeyOfInfinity,
                UWItemTargetRules.Action.KeyOfInfinity, UWItemTargetRules.Action.KeyOfInfinity, UWItemTargetRules.Action.NoEffect);
            fExpectRow("bones", UWEndgameRules.FirstBonesObjectId, lOSorts, UWItemTargetRules.Action.Bones,
                UWItemTargetRules.Action.Bones, UWItemTargetRules.Action.Bones, UWItemTargetRules.Action.NoEffect);
            fExpectRow("spike", UWObjectMechanics.SpikeObjectId, lOSorts, UWItemTargetRules.Action.Spike,
                UWItemTargetRules.Action.Spike, UWItemTargetRules.Action.Spike, UWItemTargetRules.Action.Spike);
            fExpectRow("rock hammer", UWObjectMechanics.RockHammerObjectId, lOSorts, UWItemTargetRules.Action.BreakRock,
                UWItemTargetRules.Action.BreakRock, UWItemTargetRules.Action.BreakRock, UWItemTargetRules.Action.Ignore);
            fExpectRow("orb rock", UWObjectMechanics.OrbRockObjectId, lOSorts, UWItemTargetRules.Action.OrbRock,
                UWItemTargetRules.Action.OrbRock, UWItemTargetRules.Action.OrbRock, UWItemTargetRules.Action.NoEffect);
            fExpectRow("anvil", UWObjectMechanics.AnvilObjectId, lOSorts, UWItemTargetRules.Action.Ignore,
                UWItemTargetRules.Action.Ignore, UWItemTargetRules.Action.Ignore, UWItemTargetRules.Action.Repair);
            fExpectRow("oil flask", UWObjectMechanics.OilFlaskObjectId, lOSorts, UWItemTargetRules.Action.Ignore,
                UWItemTargetRules.Action.Ignore, UWItemTargetRules.Action.Ignore, UWItemTargetRules.Action.Oil);
            fExpectRow("sword", ItemTargetSwordId, lOSorts, UWItemTargetRules.Action.NotApplicable,
                UWItemTargetRules.Action.NotApplicable, UWItemTargetRules.Action.NotApplicable, UWItemTargetRules.Action.Ignore);
        }

        private static void fExpectRow(string psName, int piId, UWItemTargetRules.TargetSort[] pOSorts,
            params UWItemTargetRules.Action[] pOExpected)
        {
            UWObject lOItem = new UWObject((ushort)piId);

            for (int liAt = 0; liAt < pOSorts.Length; liAt++)
            {
                fExpectInt("on target: " + psName + " on " + pOSorts[liAt] + " -> " + pOExpected[liAt],
                    (int)UWItemTargetRules.OnTarget(lOItem, pOSorts[liAt]), (int)pOExpected[liAt]);
            }
        }

        /// <summary>The cases of the former Interaction.fTryUseObjectEffect through UseObj's dispatch (UWUseDispatch with the
        /// first game's variant, G-f3e-2), and the tail: the use trigger and the spell after every handler but food's,
        /// the book's and the wand's.</summary>
        private static void fCheckWorldUseTable()
        {
            fExpectWorldUse("gravestone", UWEndgameRules.GravestoneObjectId, UWUseBranch.RectLook, true);
            fExpectWorldUse("fountain", UWObjectMechanics.FountainObjectId, UWUseBranch.Fountain, true);
            fExpectWorldUse("fountain water", UWObjectMechanics.FountainWaterObjectId, UWUseBranch.Fountain, true);
            fExpectWorldUse("silver tree", UWSilverTreeRules.TreeObjectId, UWUseBranch.SilverTree, true);
            fExpectWorldUse("cauldron", UWObjectMechanics.CauldronObjectId, UWUseBranch.Cauldron, true);
            fExpectWorldUse("shrine", UWShrineRules.ShrineObjectId, UWUseBranch.Shrine, true);
            fExpectWorldUse("anvil", UWObjectMechanics.AnvilObjectId, UWUseBranch.UseOn, true);
            fExpectWorldUse("pole on the floor", UWObjectMechanics.PoleObjectId, UWUseBranch.UseOn, true);
            fExpectWorldUse("barrel", UWObjectMechanics.BarrelObjectId, UWUseBranch.BarrelOrChest, true);
            fExpectWorldUse("chest", UWObjectMechanics.ChestObjectId, UWUseBranch.BarrelOrChest, true);
            fExpectWorldUse("nightstand (does nothing)", UWObjectMechanics.NightstandObjectId, UWUseBranch.Nothing, true);
            fExpectWorldUse("a sack", 0x80, UWUseBranch.Container, true);
            fExpectWorldUse("a container of major class 2 (0x8B)", 0x8B, UWUseBranch.Container, true);
            fExpectWorldUse("an unlit torch", UWObjectMechanics.TorchObjectId, UWUseBranch.LightLine, true);
            fExpectWorldUse("a lit torch", UWObjectMechanics.TorchObjectId + UWObjectMechanics.LitLightOffset, UWUseBranch.LightLine, true);
            fExpectWorldUse("a wand (no tail)", 0x98, UWUseBranch.Nothing, false);
            fExpectWorldUse("food (no tail)", 0xB0, UWUseBranch.Nothing, false);
            fExpectWorldUse("a book (no tail)", 0x130, UWUseBranch.Nothing, false);
            fExpectWorldUse("a sword", ItemTargetSwordId, UWUseBranch.Nothing, true);
            fExpectWorldUse("the bedroll (does nothing)", UWItemUse.BedrollObjectId, UWUseBranch.Nothing, true);
            fExpectWorldUse("a glowing rock (gathered, A48)", UWGlowingRockRules.GlowingRockId, UWUseBranch.GlowingRock, true);
            fExpectWorldUse("burning incense (its vision, A48)", UWItemUse.BurningIncenseObjectId, UWUseBranch.Incense, true);
            fExpectWorldUse("a door", 0x140, UWUseBranch.Door, true);
            fExpectWorldUse("a button (0x170)", 0x170, UWUseBranch.WallControl, true);
            fExpectWorldUse("a wall inscription", UWObjectMechanics.WritingObjectId, UWUseBranch.RectLook, true);
        }

        private static void fExpectWorldUse(string psName, int piId, UWUseBranch peExpected, bool pbTail)
        {
            UWUseBranch leBranch = UWUseDispatch.Classify(new UWObject((ushort)piId), UWGameProfiles.Uw1.Use, out bool lbTail);

            Check.Str("world use: " + psName + " -> " + peExpected + (pbTail ? "" : ", no tail"),
                leBranch + " " + lbTail, peExpected + " " + pbTail);
        }
    }
}
