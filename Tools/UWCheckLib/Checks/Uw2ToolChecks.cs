using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>The second game's key gem and fountain (UWToolRulesUw2) against UseKeyGem and UseMagic (uw2
    /// obj/USEITEMS.C). The oil flask and the rock hammer are the group Tools.</summary>
    public sealed partial class SelfChecks
    {
        private void CheckUw2Tools()
        {
            Check.Group("UW2 key gem and fountain: UseKeyGem, UseMagic");

            // UseKeyGem: gem 7 (0x11E) treated, on the large gem in the world: the castle clock stays, the gems' clock 1 and its
            // line, gem 7's bit is bit 5 (6 and 7 swap), vars[6] 5. Untreated, carried or on anything else: inert.
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });
            UWObject gem = new UWObject(0x11E) { Owner = 1 };
            UWToolRulesUw2.KeyGemResult fused = Session.ToolRulesUw2.UseKeyGem(gem, 0x168, false, file);
            string lines = string.Join(",", fused.Lines.ConvertAll(line => (line - 1).ToString("X")));

            Check.Str("key gem: fuses on the large gem - lines, X clocks, QB_GEMS_USED bit, vars[6]; inert otherwise",
                fused.Fused + " " + lines + " shake " + fused.ShakeRounds + " castle " + file.XClock(1) + " gems " + file.XClock(2)
                + " used " + file.GetNumbered(UWTrapRulesUw2.FirstQuestByte + UWTrapRulesUw2.GemsUsedQuestByte).ToString("X")
                + " facet " + file.GetNumbered(UWTrapRulesUw2.GemFacetVariable)
                + " | " + Session.ToolRulesUw2.UseKeyGem(new UWObject(0x11E), 0x168, false, file).Fused
                + " " + Session.ToolRulesUw2.UseKeyGem(gem, 0x168, true, file).Fused + " " + Session.ToolRulesUw2.UseKeyGem(gem, 0x12E, false, file).Fused,
                "True 152,153 shake 0 castle " + (UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "x" })).XClock(1)
                + " gems 1 used 20 facet 5 | False False False");

            // The moonstones: a new character's lie on levels 3 and 45; taking one on 3 clears its place, putting it
            // down on 7 takes the first free one, taking on 45 clears the second, a bag holding it on 9 takes it.
            UWPlayerRecordUw2 stones = UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });
            UWObject stone = new UWObject(UWMoonstoneRules.MoonstoneId);
            UWObject bag = new UWObject(0x80);
            List<string> steps = new List<string>();
            string Stones() => stones.Moonstone(0) + "/" + stones.Moonstone(1);

            bag.SetContents(new List<UWObject> { stone });
            steps.Add(Stones());
            stones.Moonstones.OnTakenFromWorld(stone, 3);
            steps.Add(Stones());
            stones.Moonstones.OnPutIntoWorld(stone, 7);
            steps.Add(Stones());
            stones.Moonstones.OnTakenFromWorld(stone, 0x2D);
            steps.Add(Stones());
            stones.Moonstones.OnPutIntoWorld(bag, 9);
            steps.Add(Stones());
            stones.Moonstones.OnPutIntoWorld(new UWObject(0x80), 11);
            steps.Add(Stones());
            Check.Str("moonstones: two places, taken clears this level's, put down takes the first free, a bag holding one counts",
                string.Join(" ", steps), "3/45 0/45 7/45 7/0 7/9 7/9");

            Check.Str("vending: go_vend's items - fish, meat, ale, leeches, water, dagger (0x03, not the battle axe 0x01), lockpick, torch",
                string.Join(",", System.Array.ConvertAll(UWTrapRulesUw2.VendItems, id => id.ToString("X"))), "B6,B0,BB,125,BC,3,101,91");
            Check.Str("vending: the price is (value + 1) / 2 + 1", UWTrapRulesUw2.VendPrice(0) + " " + UWTrapRulesUw2.VendPrice(5) + " " + UWTrapRulesUw2.VendPrice(20),
                "1 4 11");

            UWObject dry = new UWObject(UWToolRulesUw2.Fountain) { Quality = 0, HasQuantity = true, Quantity = 1 };
            UWObject wet = new UWObject(UWToolRulesUw2.Fountain) { Quality = 40, HasQuantity = true, Quantity = 1 };
            Check.Str("fountain: quality 0 dry, else the water refreshes (no shipped fountain carries a spell)",
                (Session.ToolRulesUw2.FountainLine(dry, out bool _, out int _, out int _) - 1).ToString("X") + " "
                + (Session.ToolRulesUw2.FountainLine(wet, out bool spell, out int _, out int _) - 1).ToString("X") + " " + spell,
                "93 FC False");
        }
    }
}
