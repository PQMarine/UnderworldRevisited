#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A GAME'S LINES AND WAYS FOR THE OIL FLASK AND THE ROCK HAMMER: string block 1 in our numbering,
    /// and the three things the two originals do differently (uw1 and uw2 obj/USEITEMS.C, UseOilOn and UseRockHammerOn).
    /// </summary>
    public sealed class UWToolRows
    {
        /// <summary>The first game's (its strings 0xB1-0xB9, 0x87, 0x84): the torch made of wood keeps the wood's
        /// quality, a stack is oiled whole, the pieces of a boulder are copies of its record and the boulder goes last.</summary>
        public static readonly UWToolRows Uw1 = new UWToolRows(UWStringIds.CannotUseOilMessage, 0xB2 + 1, 0xB5 + 1, -1, false,
            0x87 + 1, UWStringIds.NoEffectMessage, true);

        /// <summary>The second game's (its strings 0xC0-0xC8, 0x95, 0x92): the torch made of wood gets quality 0x28, one is
        /// taken off a stack onto the pointer before it changes, the pieces are new things and the boulder goes first.</summary>
        public static readonly UWToolRows Uw2 = new UWToolRows(0xC0 + 1, 0xC1 + 1, 0xC4 + 1, 0x28, true, 0x95 + 1, 0x92 + 1, false);

        public UWToolRows(int cannotOil, int litLantern, int woodTorch, int woodTorchQuality, bool splitsStack,
            int rockBreaks, int noEffect, bool piecesCopyBoulder)
        {
            CannotOilLine = cannotOil;
            LitLanternLine = litLantern;
            WoodTorchLine = woodTorch;
            WoodTorchQuality = woodTorchQuality;
            SplitsStackForOil = splitsStack;
            RockBreaksLine = rockBreaks;
            NoEffectLine = noEffect;
            PiecesCopyBoulder = piecesCopyBoulder;
        }

        /// <summary>"You cannot use oil on that."</summary>
        public int CannotOilLine { get; }

        /// <summary>The lantern's first line (lit); refuelled one after, full two after, the torch's four after each.</summary>
        public int LitLanternLine { get; }

        /// <summary>"Dousing a cloth with oil and applying it to the wood, you make a torch."</summary>
        public int WoodTorchLine { get; }

        /// <summary>The quality of a torch made of wood, -1 to keep the wood's.</summary>
        public int WoodTorchQuality { get; }

        /// <summary>One is taken off a stack onto the pointer before it is oiled (InvRemoveOneObject).</summary>
        public bool SplitsStackForOil { get; }

        /// <summary>"The rock breaks into smaller pieces."</summary>
        public int RockBreaksLine { get; }

        /// <summary>"It seems to have no effect."</summary>
        public int NoEffectLine { get; }

        /// <summary>The pieces copy the boulder's record and the boulder goes after them (the first game); else the pieces
        /// are new things and the boulder goes first.</summary>
        public bool PiecesCopyBoulder { get; }
    }

    /// <summary>
    /// THE OIL FLASK AND THE ROCK HAMMER, ONE RULE FOR BOTH GAMES. Both originals' UseOilOn and UseRockHammerOn are the
    /// same routine; what differs is UWToolRows'.
    ///
    ///   - THE OIL FLASK on a carried thing: a piece of wood (0xCC, 0xCD) becomes a torch; an unlit lantern or torch takes
    ///     0x20 more quality up to 0x3F, or says it is full and keeps the flask; a lit lantern or torch says so and keeps
    ///     it; anything else "You cannot use oil on that." The torch's lines are four after the lantern's. The flask is
    ///     used up when it changed something. Both originals name only the lit lantern and the lit torch, so a lit candle
    ///     or taper gets the generic line.
    ///   - THE ROCK HAMMER on a boulder in the world: rand(0..1) + (0x155 - id) + 1 pieces, each one or two sizes smaller,
    ///     one below the small boulder a pile of 3 to 8 sling stones, put down 6 eighths around the boulder's spot; anything
    ///     else "It seems to have no effect." The two coin rolls are rand() * 2 / 0x8000, as both originals draw them.
    /// </summary>
    public sealed class UWToolRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ToolRules).</summary>
        public UWToolRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The torch's lines are four after the lantern's.</summary>
        public const int TorchLines = 4;

        /// <summary>put_at's range for the pieces, in eighths of a tile.</summary>
        public const int PieceScatter = 6;

        /// <summary>A pile of sling stones holds 3 + rand() % 6.</summary>
        public const int SlingStoneMinimum = 3;

        public const int SlingStoneSpread = 6;

        public struct OilResult
        {
            /// <summary>The line (our numbering).</summary>
            public int Message;

            /// <summary>The thing changes (one is taken off a stack first where the game does that).</summary>
            public bool Changes;

            /// <summary>The id it gets (its own when only the quality changes).</summary>
            public int NewId;

            /// <summary>The quality it gets, -1 to keep its own.</summary>
            public int NewQuality;

            /// <summary>The flask is used up.</summary>
            public bool FlaskUsed;
        }

        /// <summary>UseOilOn on a carried thing of this id and quality.</summary>
        public OilResult Oil(int id, int quality, UWToolRows rows)
        {
            int lantern = UWObjectMechanics.LanternObjectId;
            int torch = UWObjectMechanics.TorchObjectId;
            int lit = UWObjectMechanics.LitLightOffset;
            int off = id == lantern || id == lantern + lit ? 0 : TorchLines;

            if (id >= UWObjectMechanics.FirstWoodObjectId && id <= UWObjectMechanics.LastWoodObjectId)
                return new OilResult { Message = rows.WoodTorchLine, Changes = true, NewId = torch, NewQuality = rows.WoodTorchQuality, FlaskUsed = true };

            if (id == lantern || id == torch)
            {
                if (quality >= UWObjectMechanics.FullLightQuality)
                    return new OilResult { Message = rows.LitLanternLine + off + 2, NewQuality = -1 };

                int filled = quality + _session.Rules.Lights.OilFlaskFill;

                return new OilResult
                {
                    Message = rows.LitLanternLine + off + 1,
                    Changes = true,
                    NewId = id,
                    NewQuality = Math.Min(filled, UWObjectMechanics.FullLightQuality),
                    FlaskUsed = true
                };
            }

            if (id == lantern + lit || id == torch + lit)
                return new OilResult { Message = rows.LitLanternLine + off, NewQuality = -1 };

            return new OilResult { Message = rows.CannotOilLine, NewQuality = -1 };
        }

        /// <summary>
        /// The oil flask on a carried thing, carried out: one off a stack onto the free pointer first where the game does
        /// that, the line, the flask used up (useUp), the thing changed and the pack told. say takes a line of string
        /// block 1 (our numbering).
        /// </summary>
        public void ApplyOil(UWObject flask, UWObject target, UWToolRows rows, UWTextures? textures,
            UWInventoryModel? inventory, Action<UWObject> useUp, Action<int> say)
        {
            if (inventory == null)
                return;

            OilResult result = Oil(target.ID, target.Quality, rows);
            UWObject changed = target;

            if (result.Changes && rows.SplitsStackForOil && target.IsStack && inventory.CursorItem == null)
            {
                changed = target.CloneWithQuantity(1);
                target.TryTakeOne();
                inventory.PickUpToCursor(changed);
            }

            say(result.Message);

            if (result.FlaskUsed)
                useUp(flask);

            if (!result.Changes)
                return;

            if (result.NewId != changed.ID)
                UWObjectMechanics.SetObjectId(changed, result.NewId, textures);

            if (result.NewQuality >= 0)
                changed.Quality = (ushort)result.NewQuality;

            inventory.NotifyChanged();
        }

        /// <summary>One piece of a broken boulder: its id, and the count of a sling stone pile (0 for none).</summary>
        public struct RockPiece
        {
            public int ObjectId;

            public int Quantity;
        }

        /// <summary>UseRockHammerOn on a thing of this id in the world: the pieces, none for no boulder (then broken false).
        /// The small boulder may break into nothing.</summary>
        public List<RockPiece> BreakRock(int id, out bool broken)
        {
            List<RockPiece> pieces = new List<RockPiece>();

            broken = UWObjectIds.IsBoulder(id);

            if (!broken)
                return pieces;

            for (int count = Coin() + (UWObjectIds.MediumBoulder - id) + 1; count > 0; count--)
            {
                int piece = id + Coin() + 1;

                pieces.Add(piece > UWObjectIds.SmallBoulder
                    ? new RockPiece { ObjectId = UWObjectMechanics.SlingStoneObjectId, Quantity = SlingStoneMinimum + _session.Random.Next(SlingStoneSpread) }
                    : new RockPiece { ObjectId = piece });
            }

            return pieces;
        }

        /// <summary>rand() * 2 / 0x8000: 0 or 1 by the draw's high bit.</summary>
        private int Coin()
        {
            return (int)((long)_session.Random.Next(UWOriginalRandom.Range) * 2 / UWOriginalRandom.Range);
        }
    }
}
