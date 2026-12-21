using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE OIL FLASK AND THE ROCK HAMMER (UWToolRules over UWToolRows, twins Z4, 2026-12-16: both games' UseOilOn and
        /// UseRockHammerOn as one rule). Neither the smoke run nor the trace uses them, so the rows are checked here for
        /// both games: each oil case with its line, the stack the second game splits and the first oils whole, the rock
        /// hammer's scaled coin rolls, the pieces' spread, and the lines' texts in each game's string block 1.
        /// </summary>
        private static void fCheckTools(CheckContext pOContext)
        {
            Check.Group("Tools (UWToolRules: uw1 and uw2 obj/USEITEMS.C UseOilOn, UseRockHammerOn)");

            string fOil(int piId, int piQuality, UWToolRows pORows)
            {
                UWToolRules.OilResult lOResult = UWToolRules.Oil(piId, piQuality, pORows);
                string lsQuality = lOResult.NewQuality < 0 ? "kept" : lOResult.NewQuality.ToString("X");

                return string.Format("{0:X}:{1}{2}", lOResult.Message - 1, lOResult.Changes ? string.Format("->{0:X}/{1}", lOResult.NewId, lsQuality) : "",
                    lOResult.FlaskUsed ? "+" : "");
            }

            string fOilCases(UWToolRows pORows)
            {
                int liLitCandle = UWObjectIds.Candle + UWObjectIds.LitLightOffset;

                return string.Join(" ", fOil(0xCC, 0x11, pORows), fOil(0x90, 0x10, pORows), fOil(0x91, 0x30, pORows), fOil(0x90, 0x3F, pORows),
                    fOil(0x94, 5, pORows), fOil(0x95, 5, pORows), fOil(liLitCandle, 5, pORows), fOil(1, 40, pORows));
            }

            // The lines are the game's, the lantern's lit, refuelled and full in a row and the torch's four after; a lit candle
            // is no lit lantern or torch in either original and gets the refusal (ours sent it to the lit torch's line until
            // twins Z4).
            Check.Str("uw1 oil: wood -> torch keeping its quality, lantern +0x20, torch capped at 0x3F, full, lit lantern, lit torch, lit candle, other",
                fOilCases(UWToolRows.Uw1), "B5:->91/kept+ B3:->90/30+ B7:->91/3F+ B4: B2: B6: B1: B1:");
            Check.Str("uw2 oil: wood -> torch of 0x28, the rest as the first game with its own lines",
                fOilCases(UWToolRows.Uw2), "C4:->91/28+ C2:->90/30+ C6:->91/3F+ C3: C1: C5: C0: C0:");

            fOilStack(UWToolRows.Uw1, "uw1", "torch x3 of 11 in the pack, the pointer empty");
            fOilStack(UWToolRows.Uw2, "uw2", "wood x2 of 11 in the pack, torch x1 of 28 on the pointer");

            // The coin is rand() * 2 / 0x8000, the draw's high bit: a draw of 1 is 0 (rand() % 2 read it as 1 until twins Z4).
            UWRandom.Use(new ScriptedAreaRandom(0x4000, 1, 0x4000, 0x7FFF, 0x3FFF, 0, 0x4000, 0x4000, 2));

            try
            {
                // Large 0x153: 1 + 2 + 1 = 4 pieces, sizes 0, 1, 1, 0 -> 0x154, 0x155, 0x155, 0x154.
                List<UWToolRules.RockPiece> lOLarge = UWToolRules.BreakRock(0x153, out bool lbLarge);
                // Small 0x156: 0 - 1 + 1 = 0 pieces (the draw 0); again with 1: one piece, size 1 -> 0x158, beyond the small
                // boulder: a pile of 2 + 3 = 5 sling stones.
                List<UWToolRules.RockPiece> lOGone = UWToolRules.BreakRock(0x156, out bool lbGone);
                List<UWToolRules.RockPiece> lOSmall = UWToolRules.BreakRock(0x156, out bool lbSmall);

                string fPieces(List<UWToolRules.RockPiece> pOPieces)
                {
                    List<string> lOText = new List<string>();

                    foreach (UWToolRules.RockPiece lOPiece in pOPieces)
                        lOText.Add(lOPiece.ObjectId.ToString("X") + (lOPiece.Quantity > 0 ? "x" + lOPiece.Quantity : ""));

                    return string.Join(",", lOText);
                }

                UWToolRules.BreakRock(0x10, out bool lbOther);
                Check.Str("rock hammer: large boulder in 4 by the scaled coins, small boulder gone or a pile of sling stones, else nothing",
                    lbLarge + " " + fPieces(lOLarge) + " | " + lbGone + " " + fPieces(lOGone) + " | " + lbSmall + " " + fPieces(lOSmall) + " | " + lbOther,
                    "True 154,155,155,154 | True  | True 10x5 | False");
            }
            finally
            {
                UWRandom.Use(null);
            }

            fCheckBrokenBoulder(UWObjectIds.LargeBoulderA, 3, 4);
            fCheckBrokenBoulder(UWObjectIds.LargeBoulderB, 2, 3);
            fCheckBrokenBoulder(UWObjectIds.MediumBoulder, 1, 2);
            fCheckBrokenBoulder(UWObjectIds.SmallBoulder, 0, 1);

            Check.Str("rows: the first game's pieces copy the boulder and it goes last, the second game's are new and it goes first",
                UWToolRows.Uw1.PiecesCopyBoulder + " " + UWToolRows.Uw2.PiecesCopyBoulder, "True False");

            // The lines' texts: the same sentences in both games' string block 1.
            DataImport lOUw1 = pOContext.Data;
            DataImport lOUw2 = pOContext.Uw2DataPath != null ? new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2) : null;

            Check.Str("uw1 lines: no oil, no effect, the rock breaks", fToolTexts(lOUw1, UWToolRows.Uw1),
                "You cannot use oil on that.|It seems to have no effect.|The rock breaks into smaller pieces.");

            if (lOUw2 == null)
            {
                Check.Pass("uw2 lines", "no second game here: skipped");

                return;
            }

            Check.Str("uw2 lines: the same", fToolTexts(lOUw2, UWToolRows.Uw2),
                "You cannot use oil on that.|It seems to have no effect.|The rock breaks into smaller pieces.");

            List<string> lODiffer = new List<string>();

            for (int liAt = 0; liAt <= 8; liAt++)
            {
                string lsFirst = UWText.Block(lOUw1, 1, UWToolRows.Uw1.CannotOilLine + liAt);
                string lsSecond = UWText.Block(lOUw2, 1, UWToolRows.Uw2.CannotOilLine + liAt);

                if (lsFirst != lsSecond || lsFirst.Length == 0)
                    lODiffer.Add(liAt + ": " + lsFirst + " / " + lsSecond);
            }

            Check.Str("oil: the nine lines read the same in both games", string.Join(" | ", lODiffer), "");
            Check.Str("oil: the wood's line is the torch's", UWText.Block(lOUw2, 1, UWToolRows.Uw2.WoodTorchLine),
                "Dousing a cloth with oil and applying it to the wood, you make a torch.");
        }

        private static string fToolTexts(DataImport pOData, UWToolRows pORows)
        {
            return UWText.Block(pOData, 1, pORows.CannotOilLine) + "|" + UWText.Block(pOData, 1, pORows.NoEffectLine) + "|"
                + UWText.Block(pOData, 1, pORows.RockBreaksLine);
        }

        /// <summary>Oil on a pile of three pieces of wood in the pack: the second game takes one onto the free pointer and
        /// makes that the torch, the first makes the whole pile a torch. The flask is used up either way.</summary>
        private static void fOilStack(UWToolRows pORows, string psGame, string psExpected)
        {
            UWInventoryModel lOModel = new UWInventoryModel(() => null, () => null);
            UWObject lOWood = new UWObject(0xCC) { HasQuantity = true, Quantity = 3, Quality = 0x11 };
            List<int> lOLines = new List<int>();
            bool lbUsed = false;

            lOModel.Backpack[0] = lOWood;
            UWToolRules.ApplyOil(new UWObject(0x12D), lOWood, pORows, null, lOModel, pOFlask => lbUsed = true, lOLines.Add);

            string fPile(UWObject pOPile) => pOPile == null ? "none"
                : (pOPile.ID == UWObjectIds.Torch ? "torch" : "wood") + " x" + UWStackRules.CountAtLeastOne(pOPile) + " of " + pOPile.Quality.ToString("X");

            UWObject lOCursor = lOModel.CursorItem;

            Check.Str(psGame + " oil on a pile: " + psExpected,
                fPile(lOModel.Backpack[0]) + " in the pack, " + (lOCursor == null ? "the pointer empty" : fPile(lOCursor) + " on the pointer"),
                psExpected);
            Check.Str(psGame + " oil on a pile: ... the wood's line, the flask used", string.Join(",", lOLines) + " " + lbUsed,
                pORows.WoodTorchLine + " True");
        }

        /// <summary>A boulder broken 400 times: the piece count stays within its range and reaches both ends, every piece is
        /// one or two sizes smaller, and a stone pile holds 3 to 8.</summary>
        private static void fCheckBrokenBoulder(int piBoulder, int piFewest, int piMost)
        {
            bool lbInRange = true;
            bool lbPiecesFit = true;
            bool lbSawFewest = false;
            bool lbSawMost = false;

            for (int liAt = 0; liAt < 400; liAt++)
            {
                List<UWToolRules.RockPiece> lOPieces = UWToolRules.BreakRock(piBoulder, out bool lbBroken);
                int liCount = lOPieces.Count;

                lbInRange &= lbBroken && liCount >= piFewest && liCount <= piMost;
                lbSawFewest |= liCount == piFewest;
                lbSawMost |= liCount == piMost;

                foreach (UWToolRules.RockPiece lOPiece in lOPieces)
                {
                    if (lOPiece.ObjectId == UWObjectMechanics.SlingStoneObjectId)
                        lbPiecesFit &= piBoulder >= UWObjectIds.MediumBoulder && lOPiece.Quantity >= 3 && lOPiece.Quantity <= 8;
                    else
                        lbPiecesFit &= (lOPiece.ObjectId == piBoulder + 1 || lOPiece.ObjectId == piBoulder + 2)
                            && lOPiece.ObjectId <= UWObjectIds.SmallBoulder && lOPiece.Quantity == 0;
                }
            }

            string lsName = "hammer: boulder 0x" + piBoulder.ToString("X");

            Check.Bool(lsName + " breaks into " + piFewest + " to " + piMost + " pieces", lbInRange, true);
            Check.Bool(lsName + " ... both ends occur", lbSawFewest && lbSawMost, true);
            Check.Bool(lsName + " ... each one or two sizes smaller, stones 3 to 8", lbPiecesFit, true);
        }
    }
}
