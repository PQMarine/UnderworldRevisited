using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWItemTargetRules (which carried item asks for which target and what it does there) and the
    /// own effect of a thing used in the world (UseObj's dispatch, UWUseDispatch), pinned with the
    /// answers the two tables must keep and the wording of the messages they print.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckItemTargetRules(DataImport data)
        {
            Check.Group("Item target rules (UWItemTargetRules, UWUseDispatch)");

            CheckItemTargetClassify(data);
            CheckItemTargetTable();
            CheckWorldUseTable();

            Check.Str("message 158", data.GameData.Texts.General(UWItemTargetRules.PoleTriggersSwitchMessage),
                "Using the pole you trigger the switch.");
            Check.Str("message 153", data.GameData.Texts.General(UWGameProfiles.Uw1.Facts.Objects.NothingToUseString), "You cannot use that.");
            Check.Str("message 124", data.GameData.Texts.General(UWGameProfiles.Uw1.Facts.Use.LightsOnlyEquippedString),
                "Lights may only be used if equipped.");
            Check.Str("message 275", data.GameData.Texts.General(UWObjectMechanics.CauldronMessageIndex), "The cauldron is empty.");
            Check.Str("refusal with the item's name", data.GameData.Texts.Items.CannotBeUsedOnThat(UWObjectMechanics.SpikeObjectId),
                "The spike cannot be used on that.");

            // The tools' own refusals.
            Check.Str("message 159, the pole's", data.GameData.Texts.General(UWItemTargetRules.PoleCannotBeUsedMessage),
                "The pole cannot be used on that.");
            Check.Str("message 129, the spike's", data.GameData.Texts.General(129), "You can only spike closed doors.");
            Check.Str("message 4, the lockpick's on a thing without a lock", data.GameData.Texts.General(Session.LockRules.PickLock(null, new UWObject(0x80), UWLockRules.FindLock(new UWObject(0x80)), 30).MessageIndex),
                "There is no lock on that.");
            Check.Int("... and the key's the same line", Session.LockRules.ToggleWithKey(null, null, null, false,
                new UWObject(ItemTargetKeyId)), 4);
            Check.Str("message 133, bones, orb rock, Key of Infinity", data.GameData.Texts.General(UWStringIds.NoEffectMessage),
                "It seems to have no effect.");
        }

        private const int ItemTargetKeyId = 0x102;

        private const int ItemTargetSwordId = 0x04;

        private void CheckItemTargetClassify(DataImport data)
        {
            ExpectClassify(data, "pole", UWObjectMechanics.PoleObjectId, UWItemTargetRules.TargetKind.World);
            ExpectClassify(data, "spike", UWObjectMechanics.SpikeObjectId, UWItemTargetRules.TargetKind.World);
            ExpectClassify(data, "rock hammer", UWObjectMechanics.RockHammerObjectId, UWItemTargetRules.TargetKind.World);
            ExpectClassify(data, "orb rock", UWObjectMechanics.OrbRockObjectId, UWItemTargetRules.TargetKind.World);
            ExpectClassify(data, "Key of Infinity", UWObjectMechanics.KeyOfInfinityObjectId, UWItemTargetRules.TargetKind.World);
            ExpectClassify(data, "bones", UWEndgameRules.FirstBonesObjectId, UWItemTargetRules.TargetKind.World);
            ExpectClassify(data, "a key", ItemTargetKeyId, UWItemTargetRules.TargetKind.World);
            ExpectClassify(data, "the lockpick", UWObjectMechanics.LockpickObjectId, UWItemTargetRules.TargetKind.World);
            ExpectClassify(data, "the oil flask", UWObjectMechanics.OilFlaskObjectId, UWItemTargetRules.TargetKind.Carried);
            ExpectClassify(data, "the lock object", UWObjectMechanics.LockObjectId, UWItemTargetRules.TargetKind.None);
            ExpectClassify(data, "the anvil, carried", UWObjectMechanics.AnvilObjectId, UWItemTargetRules.TargetKind.None);
            ExpectClassify(data, "a torch (at once)", UWObjectMechanics.TorchObjectId, UWItemTargetRules.TargetKind.None);
            ExpectClassify(data, "a sword", ItemTargetSwordId, UWItemTargetRules.TargetKind.None);
            ExpectInt("classify: nothing asks for nothing", (int)Session.ItemTargetRules.Classify(null, data),
                (int)UWItemTargetRules.TargetKind.None);

            ExpectInt("sort: a door", (int)UWItemTargetRules.SortOf(0x140, true), (int)UWItemTargetRules.TargetSort.Door);
            ExpectInt("sort: a chest", (int)UWItemTargetRules.SortOf(UWObjectMechanics.ChestObjectId, false),
                (int)UWItemTargetRules.TargetSort.WorldContainer);
            ExpectInt("sort: the nightstand", (int)UWItemTargetRules.SortOf(UWObjectMechanics.NightstandObjectId, false),
                (int)UWItemTargetRules.TargetSort.WorldContainer);
            ExpectInt("sort: a sack is a thing", (int)UWItemTargetRules.SortOf(0x80, false), (int)UWItemTargetRules.TargetSort.Thing);
        }

        private void ExpectClassify(DataImport data, string name, int id, UWItemTargetRules.TargetKind expected)
        {
            ExpectInt("classify: " + name + " asks for " + expected,
                (int)Session.ItemTargetRules.Classify(new UWObject((ushort)id), data), (int)expected);
        }

        /// <summary>Every item against every sort of target, with the anvil
        /// and oil branches.</summary>
        private static void CheckItemTargetTable()
        {
            UWItemTargetRules.TargetSort[] sorts =
            {
                UWItemTargetRules.TargetSort.Thing, UWItemTargetRules.TargetSort.Door,
                UWItemTargetRules.TargetSort.WorldContainer, UWItemTargetRules.TargetSort.Carried
            };

            // The tools' own refusals on carried things too: mous_in_inv
            // calls the same second half as mous_in_3d.
            ExpectRow("pole", UWObjectMechanics.PoleObjectId, sorts, UWItemTargetRules.Action.FireSwitch,
                UWItemTargetRules.Action.FireSwitch, UWItemTargetRules.Action.FireSwitch, UWItemTargetRules.Action.PoleOnCarried);
            ExpectRow("lockpick", UWObjectMechanics.LockpickObjectId, sorts, UWItemTargetRules.Action.PickLock,
                UWItemTargetRules.Action.PickLock, UWItemTargetRules.Action.PickLock, UWItemTargetRules.Action.PickLock);
            ExpectRow("key", ItemTargetKeyId, sorts, UWItemTargetRules.Action.ToggleLock,
                UWItemTargetRules.Action.ToggleLock, UWItemTargetRules.Action.ToggleLock, UWItemTargetRules.Action.ToggleLock);
            ExpectRow("Key of Infinity", UWObjectMechanics.KeyOfInfinityObjectId, sorts, UWItemTargetRules.Action.KeyOfInfinity,
                UWItemTargetRules.Action.KeyOfInfinity, UWItemTargetRules.Action.KeyOfInfinity, UWItemTargetRules.Action.NoEffect);
            ExpectRow("bones", UWEndgameRules.FirstBonesObjectId, sorts, UWItemTargetRules.Action.Bones,
                UWItemTargetRules.Action.Bones, UWItemTargetRules.Action.Bones, UWItemTargetRules.Action.NoEffect);
            ExpectRow("spike", UWObjectMechanics.SpikeObjectId, sorts, UWItemTargetRules.Action.Spike,
                UWItemTargetRules.Action.Spike, UWItemTargetRules.Action.Spike, UWItemTargetRules.Action.Spike);
            ExpectRow("rock hammer", UWObjectMechanics.RockHammerObjectId, sorts, UWItemTargetRules.Action.BreakRock,
                UWItemTargetRules.Action.BreakRock, UWItemTargetRules.Action.BreakRock, UWItemTargetRules.Action.Ignore);
            ExpectRow("orb rock", UWObjectMechanics.OrbRockObjectId, sorts, UWItemTargetRules.Action.OrbRock,
                UWItemTargetRules.Action.OrbRock, UWItemTargetRules.Action.OrbRock, UWItemTargetRules.Action.NoEffect);
            ExpectRow("anvil", UWObjectMechanics.AnvilObjectId, sorts, UWItemTargetRules.Action.Ignore,
                UWItemTargetRules.Action.Ignore, UWItemTargetRules.Action.Ignore, UWItemTargetRules.Action.Repair);
            ExpectRow("oil flask", UWObjectMechanics.OilFlaskObjectId, sorts, UWItemTargetRules.Action.Ignore,
                UWItemTargetRules.Action.Ignore, UWItemTargetRules.Action.Ignore, UWItemTargetRules.Action.Oil);
            ExpectRow("sword", ItemTargetSwordId, sorts, UWItemTargetRules.Action.NotApplicable,
                UWItemTargetRules.Action.NotApplicable, UWItemTargetRules.Action.NotApplicable, UWItemTargetRules.Action.Ignore);
        }

        private static void ExpectRow(string name, int id, UWItemTargetRules.TargetSort[] sorts,
            params UWItemTargetRules.Action[] expected)
        {
            UWObject item = new UWObject((ushort)id);

            for (int at = 0; at < sorts.Length; at++)
            {
                ExpectInt("on target: " + name + " on " + sorts[at] + " -> " + expected[at],
                    (int)UWItemTargetRules.OnTarget(item, sorts[at]), (int)expected[at]);
            }
        }

        /// <summary>The cases of UseObj's dispatch (UWUseDispatch with the
        /// first game's variant), and the tail: the use trigger and the spell after every handler but food's,
        /// the book's and the wand's.</summary>
        private static void CheckWorldUseTable()
        {
            ExpectWorldUse("gravestone", UWEndgameRules.GravestoneObjectId, UWUseBranch.RectLook, true);
            ExpectWorldUse("fountain", UWObjectMechanics.FountainObjectId, UWUseBranch.Fountain, true);
            ExpectWorldUse("fountain water", UWObjectMechanics.FountainWaterObjectId, UWUseBranch.Fountain, true);
            ExpectWorldUse("silver tree", UWSilverTreeRules.TreeObjectId, UWUseBranch.SilverTree, true);
            ExpectWorldUse("cauldron", UWObjectMechanics.CauldronObjectId, UWUseBranch.Cauldron, true);
            ExpectWorldUse("shrine", UWShrineRules.ShrineObjectId, UWUseBranch.Shrine, true);
            ExpectWorldUse("anvil", UWObjectMechanics.AnvilObjectId, UWUseBranch.UseOn, true);
            ExpectWorldUse("pole on the floor", UWObjectMechanics.PoleObjectId, UWUseBranch.UseOn, true);
            ExpectWorldUse("barrel", UWObjectMechanics.BarrelObjectId, UWUseBranch.BarrelOrChest, true);
            ExpectWorldUse("chest", UWObjectMechanics.ChestObjectId, UWUseBranch.BarrelOrChest, true);
            ExpectWorldUse("nightstand (does nothing)", UWObjectMechanics.NightstandObjectId, UWUseBranch.Nothing, true);
            ExpectWorldUse("a sack", 0x80, UWUseBranch.Container, true);
            ExpectWorldUse("a container of major class 2 (0x8B)", 0x8B, UWUseBranch.Container, true);
            ExpectWorldUse("an unlit torch", UWObjectMechanics.TorchObjectId, UWUseBranch.LightLine, true);
            ExpectWorldUse("a lit torch", UWObjectMechanics.TorchObjectId + UWObjectMechanics.LitLightOffset, UWUseBranch.LightLine, true);
            ExpectWorldUse("a wand (no tail)", 0x98, UWUseBranch.Nothing, false);
            ExpectWorldUse("food (no tail)", 0xB0, UWUseBranch.Nothing, false);
            ExpectWorldUse("a book (no tail)", 0x130, UWUseBranch.Nothing, false);
            ExpectWorldUse("a sword", ItemTargetSwordId, UWUseBranch.Nothing, true);
            ExpectWorldUse("the bedroll (does nothing)", UWItemUse.BedrollObjectId, UWUseBranch.Nothing, true);
            ExpectWorldUse("a glowing rock (gathered, A48)", UWGlowingRockRules.GlowingRockId, UWUseBranch.GlowingRock, true);
            ExpectWorldUse("burning incense (its vision, A48)", UWItemUse.BurningIncenseObjectId, UWUseBranch.Incense, true);
            ExpectWorldUse("a door", 0x140, UWUseBranch.Door, true);
            ExpectWorldUse("a button (0x170)", 0x170, UWUseBranch.WallControl, true);
            ExpectWorldUse("a wall inscription", UWObjectMechanics.WritingObjectId, UWUseBranch.RectLook, true);
        }

        private static void ExpectWorldUse(string name, int id, UWUseBranch expected, bool tail)
        {
            UWUseBranch branch = new UWUseDispatch(UWGameProfiles.Uw1).Classify(new UWObject((ushort)id), out bool hasTail);

            Check.Str("world use: " + name + " -> " + expected + (tail ? "" : ", no tail"),
                branch + " " + hasTail, expected + " " + tail);
        }
    }
}
