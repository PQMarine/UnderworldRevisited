using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE OIL FLASK AND THE ROCK HAMMER (UWToolRules over UWToolRows: both games' UseOilOn and UseRockHammerOn as one
        /// rule). Neither the smoke run nor the trace uses them, so the rows are checked here for both games: each oil case
        /// with its line, the stack the second game splits and the first oils whole, the rock hammer's scaled coin rolls, the
        /// pieces' spread, and the lines' texts in each game's string block 1.
        /// </summary>
        private void CheckTools(CheckContext context)
        {
            Check.Group("Tools (UWToolRules: uw1 and uw2 obj/USEITEMS.C UseOilOn, UseRockHammerOn)");

            string Oil(int id, int quality, UWToolRows rows)
            {
                UWToolRules.OilResult result = Session.ToolRules.Oil(id, quality, rows);
                string qualityText = result.NewQuality < 0 ? "kept" : result.NewQuality.ToString("X");

                return string.Format("{0:X}:{1}{2}", result.Message - 1, result.Changes ? string.Format("->{0:X}/{1}", result.NewId, qualityText) : "",
                    result.FlaskUsed ? "+" : "");
            }

            string OilCases(UWToolRows rows)
            {
                int litCandle = UWObjectIds.Candle + UWObjectIds.LitLightOffset;

                return string.Join(" ", Oil(0xCC, 0x11, rows), Oil(0x90, 0x10, rows), Oil(0x91, 0x30, rows), Oil(0x90, 0x3F, rows),
                    Oil(0x94, 5, rows), Oil(0x95, 5, rows), Oil(litCandle, 5, rows), Oil(1, 40, rows));
            }

            // The lines are the game's, the lantern's lit, refuelled and full in a row and the torch's four after; a lit candle
            // is no lit lantern or torch in either original and gets the refusal.
            Check.Str("uw1 oil: wood -> torch keeping its quality, lantern +0x20, torch capped at 0x3F, full, lit lantern, lit torch, lit candle, other",
                OilCases(UWToolRows.Uw1), "B5:->91/kept+ B3:->90/30+ B7:->91/3F+ B4: B2: B6: B1: B1:");
            Check.Str("uw2 oil: wood -> torch of 0x28, the rest as the first game with its own lines",
                OilCases(UWToolRows.Uw2), "C4:->91/28+ C2:->90/30+ C6:->91/3F+ C3: C1: C5: C0: C0:");

            OilStack(UWToolRows.Uw1, "uw1", "torch x3 of 11 in the pack, the pointer empty");
            OilStack(UWToolRows.Uw2, "uw2", "wood x2 of 11 in the pack, torch x1 of 28 on the pointer");

            // The coin is rand() * 2 / 0x8000, the draw's high bit: a draw of 1 is 0.
            Session.Random.Use(new ScriptedAreaRandom(0x4000, 1, 0x4000, 0x7FFF, 0x3FFF, 0, 0x4000, 0x4000, 2));

            try
            {
                // Large 0x153: 1 + 2 + 1 = 4 pieces, sizes 0, 1, 1, 0 -> 0x154, 0x155, 0x155, 0x154.
                List<UWToolRules.RockPiece> large = Session.ToolRules.BreakRock(0x153, out bool largeBroken);
                // Small 0x156: 0 - 1 + 1 = 0 pieces (the draw 0); again with 1: one piece, size 1 -> 0x158, beyond the small
                // boulder: a pile of 2 + 3 = 5 sling stones.
                List<UWToolRules.RockPiece> gone = Session.ToolRules.BreakRock(0x156, out bool goneBroken);
                List<UWToolRules.RockPiece> small = Session.ToolRules.BreakRock(0x156, out bool smallBroken);

                string Pieces(List<UWToolRules.RockPiece> pieces)
                {
                    List<string> text = new List<string>();

                    foreach (UWToolRules.RockPiece piece in pieces)
                        text.Add(piece.ObjectId.ToString("X") + (piece.Quantity > 0 ? "x" + piece.Quantity : ""));

                    return string.Join(",", text);
                }

                Session.ToolRules.BreakRock(0x10, out bool other);
                Check.Str("rock hammer: large boulder in 4 by the scaled coins, small boulder gone or a pile of sling stones, else nothing",
                    largeBroken + " " + Pieces(large) + " | " + goneBroken + " " + Pieces(gone) + " | " + smallBroken + " " + Pieces(small) + " | " + other,
                    "True 154,155,155,154 | True  | True 10x5 | False");
            }
            finally
            {
                Session.Random.Use(null);
            }

            CheckBrokenBoulder(UWObjectIds.LargeBoulderA, 3, 4);
            CheckBrokenBoulder(UWObjectIds.LargeBoulderB, 2, 3);
            CheckBrokenBoulder(UWObjectIds.MediumBoulder, 1, 2);
            CheckBrokenBoulder(UWObjectIds.SmallBoulder, 0, 1);

            Check.Str("rows: the first game's pieces copy the boulder and it goes last, the second game's are new and it goes first",
                UWToolRows.Uw1.PiecesCopyBoulder + " " + UWToolRows.Uw2.PiecesCopyBoulder, "True False");

            // The lines' texts: the same sentences in both games' string block 1.
            DataImport uw1 = context.Data;
            DataImport uw2 = context.Uw2DataPath != null ? new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2) : null;

            Check.Str("uw1 lines: no oil, no effect, the rock breaks", ToolTexts(uw1, UWToolRows.Uw1),
                "You cannot use oil on that.|It seems to have no effect.|The rock breaks into smaller pieces.");

            if (uw2 == null)
            {
                Check.Pass("uw2 lines", "no second game here: skipped");

                return;
            }

            Check.Str("uw2 lines: the same", ToolTexts(uw2, UWToolRows.Uw2),
                "You cannot use oil on that.|It seems to have no effect.|The rock breaks into smaller pieces.");

            List<string> differ = new List<string>();

            for (int at = 0; at <= 8; at++)
            {
                string first = uw1.GameData.Texts.Block(1, UWToolRows.Uw1.CannotOilLine + at);
                string second = uw2.GameData.Texts.Block(1, UWToolRows.Uw2.CannotOilLine + at);

                if (first != second || first.Length == 0)
                    differ.Add(at + ": " + first + " / " + second);
            }

            Check.Str("oil: the nine lines read the same in both games", string.Join(" | ", differ), "");
            Check.Str("oil: the wood's line is the torch's", uw2.GameData.Texts.Block(1, UWToolRows.Uw2.WoodTorchLine),
                "Dousing a cloth with oil and applying it to the wood, you make a torch.");
        }

        private static string ToolTexts(DataImport data, UWToolRows rows)
        {
            return data.GameData.Texts.Block(1, rows.CannotOilLine) + "|" + data.GameData.Texts.Block(1, rows.NoEffectLine) + "|"
                + data.GameData.Texts.Block(1, rows.RockBreaksLine);
        }

        /// <summary>Oil on a pile of three pieces of wood in the pack: the second game takes one onto the free pointer and
        /// makes that the torch, the first makes the whole pile a torch. The flask is used up either way.</summary>
        private void OilStack(UWToolRows rows, string game, string expected)
        {
            UWInventoryModel model = new UWInventoryModel(() => null, () => null, Session);
            UWObject wood = new UWObject(0xCC) { HasQuantity = true, Quantity = 3, Quality = 0x11 };
            List<int> lines = new List<int>();
            bool used = false;

            model.Backpack[0] = wood;
            Session.ToolRules.ApplyOil(new UWObject(0x12D), wood, rows, null, model, flask => used = true, lines.Add);

            string Pile(UWObject pile) => pile == null ? "none"
                : (pile.ID == UWObjectIds.Torch ? "torch" : "wood") + " x" + pile.PieceCount + " of " + pile.Quality.ToString("X");

            UWObject cursor = model.CursorItem;

            Check.Str(game + " oil on a pile: " + expected,
                Pile(model.Backpack[0]) + " in the pack, " + (cursor == null ? "the pointer empty" : Pile(cursor) + " on the pointer"),
                expected);
            Check.Str(game + " oil on a pile: ... the wood's line, the flask used", string.Join(",", lines) + " " + used,
                rows.WoodTorchLine + " True");
        }

        /// <summary>A boulder broken 400 times: the piece count stays within its range and reaches both ends, every piece is
        /// one or two sizes smaller, and a stone pile holds 3 to 8.</summary>
        private void CheckBrokenBoulder(int boulder, int fewest, int most)
        {
            bool inRange = true;
            bool piecesFit = true;
            bool sawFewest = false;
            bool sawMost = false;

            for (int at = 0; at < 400; at++)
            {
                List<UWToolRules.RockPiece> pieces = Session.ToolRules.BreakRock(boulder, out bool broken);
                int count = pieces.Count;

                inRange &= broken && count >= fewest && count <= most;
                sawFewest |= count == fewest;
                sawMost |= count == most;

                foreach (UWToolRules.RockPiece piece in pieces)
                {
                    if (piece.ObjectId == UWObjectMechanics.SlingStoneObjectId)
                        piecesFit &= boulder >= UWObjectIds.MediumBoulder && piece.Quantity >= 3 && piece.Quantity <= 8;
                    else
                        piecesFit &= (piece.ObjectId == boulder + 1 || piece.ObjectId == boulder + 2)
                            && piece.ObjectId <= UWObjectIds.SmallBoulder && piece.Quantity == 0;
                }
            }

            string name = "hammer: boulder 0x" + boulder.ToString("X");

            Check.Bool(name + " breaks into " + fewest + " to " + most + " pieces", inRange, true);
            Check.Bool(name + " ... both ends occur", sawFewest && sawMost, true);
            Check.Bool(name + " ... each one or two sizes smaller, stones 3 to 8", piecesFit, true);
        }
    }
}
