using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>The second game's key gem and fountain (UWToolRulesUw2, G4 rest part 2, 2026-11-16) against UseKeyGem and
    /// UseMagic (uw2 obj/USEITEMS.C). The oil flask and the rock hammer are the group Tools since twins Z4.</summary>
    public static partial class SelfChecks
    {
        private static void fCheckUw2Tools()
        {
            Check.Group("UW2 key gem and fountain: UseKeyGem, UseMagic");

            // UseKeyGem: gem 7 (0x11E) treated, on the large gem in the world: the castle clock stays, the gems' clock 1 and its
            // line, gem 7's bit is bit 5 (6 and 7 swap), vars[6] 5. Untreated, carried or on anything else: inert.
            UWPlayerFile lOFile = UWPlayerRecordUw2.NewCharacter(new UWPlayerData.NewCharacter { Name = "Selfcheck" });
            UWObject lOGem = new UWObject(0x11E) { Owner = 1 };
            UWToolRulesUw2.KeyGemResult lOFused = UWToolRulesUw2.UseKeyGem(lOGem, 0x168, false, lOFile);
            string lsLines = string.Join(",", lOFused.Lines.ConvertAll(piLine => (piLine - 1).ToString("X")));

            Check.Str("key gem: fuses on the large gem - lines, X clocks, QB_GEMS_USED bit, vars[6]; inert otherwise",
                lOFused.Fused + " " + lsLines + " shake " + lOFused.ShakeRounds + " castle " + UWPlayerRecordUw2.XClock(lOFile, 1) + " gems " + UWPlayerRecordUw2.XClock(lOFile, 2)
                + " used " + UWPlayerRecordUw2.GetNumbered(lOFile, UWTrapRulesUw2.FirstQuestByte + UWTrapRulesUw2.GemsUsedQuestByte).ToString("X")
                + " facet " + UWPlayerRecordUw2.GetNumbered(lOFile, UWTrapRulesUw2.GemFacetVariable)
                + " | " + UWToolRulesUw2.UseKeyGem(new UWObject(0x11E), 0x168, false, lOFile).Fused
                + " " + UWToolRulesUw2.UseKeyGem(lOGem, 0x168, true, lOFile).Fused + " " + UWToolRulesUw2.UseKeyGem(lOGem, 0x12E, false, lOFile).Fused,
                "True 152,153 shake 0 castle " + UWPlayerRecordUw2.XClock(UWPlayerRecordUw2.NewCharacter(new UWPlayerData.NewCharacter { Name = "x" }), 1)
                + " gems 1 used 20 facet 5 | False False False");

            // The moonstones (part 3b): a new character's lie on levels 3 and 45; taking one on 3 clears its place, putting it
            // down on 7 takes the first free one, taking on 45 clears the second, a bag holding it on 9 takes it.
            UWPlayerFile lOStones = UWPlayerRecordUw2.NewCharacter(new UWPlayerData.NewCharacter { Name = "Selfcheck" });
            UWObject lOStone = new UWObject(UWMoonstoneRules.MoonstoneId);
            UWObject lOBag = new UWObject(0x80);
            List<string> lOSteps = new List<string>();
            string fStones() => UWPlayerRecordUw2.Moonstone(lOStones, 0) + "/" + UWPlayerRecordUw2.Moonstone(lOStones, 1);

            lOBag.SetContents(new List<UWObject> { lOStone });
            lOSteps.Add(fStones());
            UWMoonstoneRulesUw2.OnTakenFromWorld(lOStones, lOStone, 3);
            lOSteps.Add(fStones());
            UWMoonstoneRulesUw2.OnPutIntoWorld(lOStones, lOStone, 7);
            lOSteps.Add(fStones());
            UWMoonstoneRulesUw2.OnTakenFromWorld(lOStones, lOStone, 0x2D);
            lOSteps.Add(fStones());
            UWMoonstoneRulesUw2.OnPutIntoWorld(lOStones, lOBag, 9);
            lOSteps.Add(fStones());
            UWMoonstoneRulesUw2.OnPutIntoWorld(lOStones, new UWObject(0x80), 11);
            lOSteps.Add(fStones());
            Check.Str("moonstones: two places, taken clears this level's, put down takes the first free, a bag holding one counts",
                string.Join(" ", lOSteps), "3/45 0/45 7/45 7/0 7/9 7/9");

            Check.Str("vending: go_vend's items - fish, meat, ale, leeches, water, dagger (0x03, not the battle axe 0x01), lockpick, torch",
                string.Join(",", System.Array.ConvertAll(UWTrapRulesUw2.VendItems, piId => piId.ToString("X"))), "B6,B0,BB,125,BC,3,101,91");
            Check.Str("vending: the price is (value + 1) / 2 + 1", UWTrapRulesUw2.VendPrice(0) + " " + UWTrapRulesUw2.VendPrice(5) + " " + UWTrapRulesUw2.VendPrice(20),
                "1 4 11");

            UWObject lODry = new UWObject(UWToolRulesUw2.Fountain) { Quality = 0, HasQuantity = true, Quantity = 1 };
            UWObject lOWet = new UWObject(UWToolRulesUw2.Fountain) { Quality = 40, HasQuantity = true, Quantity = 1 };
            Check.Str("fountain: quality 0 dry, else the water refreshes (no shipped fountain carries a spell)",
                (UWToolRulesUw2.FountainLine(lODry, null, out bool _, out int _, out int _) - 1).ToString("X") + " "
                + (UWToolRulesUw2.FountainLine(lOWet, null, out bool lbSpell, out int _, out int _) - 1).ToString("X") + " " + lbSpell,
                "93 FC False");
        }
    }
}
