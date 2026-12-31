using System;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The turning panel's pages and steps (UWPanelTurn), used by the
    /// classic UWHudPanel and the Classic Wide frame (UWModernClassicFrame). Pinned: the eight steps with the edge and the
    /// chain in Unity's floats, the chain's
    /// and the rune bag's targets, and a conversation holding the inventory page and giving the
    /// page back.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckPanelTurn()
        {
            Check.Group("Panel turn (UWPanelTurn - cleanup step 5.9)");

            UWPanelTurn turn = new UWPanelTurn();

            ExpectBool("turn: at rest on the inventory", turn.IsAtRestOn(UWPanelTurn.SideEnum.Inventory) && !turn.IsTurning, true);
            ExpectBool("turn: the chain goes to the stats from the inventory", turn.ChainTarget == UWPanelTurn.SideEnum.Stats, true);
            ExpectBool("turn: the rune bag goes to the runes", turn.RuneBagTarget == UWPanelTurn.SideEnum.Runes, true);
            ExpectBool("turn: no turn to the page already shown", turn.Begin(UWPanelTurn.SideEnum.Inventory), false);
            ExpectBool("turn: a turn to the stats starts", turn.Begin(UWPanelTurn.SideEnum.Stats), true);
            ExpectBool("turn: none starts while one runs", turn.Begin(UWPanelTurn.SideEnum.Runes), false);
            ExpectBool("turn: no page at rest while turning", turn.IsAtRestOn(UWPanelTurn.SideEnum.Inventory), false);

            // The eight steps as UWHudPanel.UpdatePanelRotation draws them: |cos(step/8 * pi)| in
            // Unity's floats, 0 and the edge picture on step 4, the chain's picture per step, the
            // flip there; the ninth call ends the turn.
            string scales = string.Empty;
            string chain = string.Empty;
            string edge = string.Empty;
            int flippedAt = -1;
            bool sameFloats = true;

            for (int call = 0; call < UWPanelTurn.Steps; call++)
            {
                UWPanelTurn.Frame frame = turn.Advance();
                float unity = (float)Math.Abs((float)Math.Cos((call / (float)UWPanelTurn.Steps) * (float)Math.PI));

                sameFloats &= frame.OnEdge ? frame.Scale == 0f : frame.Scale == unity;
                scales += frame.Scale.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " ";
                chain += frame.ChainFrame + " ";
                edge += frame.OnEdge ? "E" : "-";

                if (frame.Flipped)
                    flippedAt = frame.Step;

                ExpectBool("turn: step " + call + " shows " + (call < UWPanelTurn.EdgeStep ? "the old page" : "the new page"),
                    turn.Side == (call < UWPanelTurn.EdgeStep ? UWPanelTurn.SideEnum.Inventory : UWPanelTurn.SideEnum.Stats), true);
            }

            Check.Str("turn: the widths", scales.Trim(), "1.000 0.924 0.707 0.383 0.000 0.383 0.707 0.924");
            ExpectBool("turn: the widths in Unity's float steps", sameFloats, true);
            Check.Str("turn: the chain's pictures, one per step", chain.Trim(), "0 1 2 3 4 5 6 7");
            Check.Str("turn: the edge on step 4 only", edge, "----E---");
            ExpectInt("turn: the page flips on the edge step", flippedAt, 4);
            ExpectBool("turn: still turning after the eighth step (its own dwell time)", turn.IsTurning, true);

            UWPanelTurn.Frame end = turn.Advance();

            ExpectBool("turn: the ninth call ends it, at full width", end.Finished && end.Scale == 1f && !turn.IsTurning, true);
            ExpectBool("turn: at rest on the stats", turn.IsAtRestOn(UWPanelTurn.SideEnum.Stats), true);
            ExpectBool("turn: from the stats the chain goes back to the inventory", turn.ChainTarget == UWPanelTurn.SideEnum.Inventory, true);

            turn.Show(UWPanelTurn.SideEnum.Runes);
            ExpectBool("turn: from the rune shelf the chain goes to the inventory, not the stats (per user 2026-09-03)",
                turn.ChainTarget == UWPanelTurn.SideEnum.Inventory, true);
            ExpectBool("turn: from the rune shelf the rune bag goes back to the inventory", turn.RuneBagTarget == UWPanelTurn.SideEnum.Inventory, true);

            // A conversation: the inventory without a turn, the page from before it back after.
            UWPanelTurn.ConversationChange hold = turn.HoldForConversation();

            ExpectBool("conversation: the rune shelf gives way to the inventory, no turn cut",
                hold.SideChanged && !hold.TurnCut && turn.Side == UWPanelTurn.SideEnum.Inventory, true);
            hold = turn.HoldForConversation();
            ExpectBool("conversation: only the first frame changes anything", hold.SideChanged || hold.TurnCut, false);
            ExpectBool("conversation: afterwards the rune shelf is back",
                turn.ReleaseAfterConversation() && turn.Side == UWPanelTurn.SideEnum.Runes && turn.SideBeforeConversation == null, true);
            ExpectBool("conversation: outside one nothing to give back", turn.ReleaseAfterConversation(), false);

            // A turn under way is cut short and its target comes back after the conversation.
            turn.Show(UWPanelTurn.SideEnum.Inventory);
            turn.Begin(UWPanelTurn.SideEnum.Stats);
            turn.Advance();
            turn.Advance();
            hold = turn.HoldForConversation();
            ExpectBool("conversation: a turn before its edge is cut, the inventory stays",
                hold.TurnCut && !hold.SideChanged && !turn.IsTurning && turn.Side == UWPanelTurn.SideEnum.Inventory, true);
            ExpectBool("conversation: ... and the stats come after it, the turn's target",
                turn.ReleaseAfterConversation() && turn.Side == UWPanelTurn.SideEnum.Stats, true);

            turn.Begin(UWPanelTurn.SideEnum.Inventory);

            for (int call = 0; call <= UWPanelTurn.EdgeStep; call++)
                turn.Advance();

            hold = turn.HoldForConversation();
            ExpectBool("conversation: a turn to the inventory past its edge is cut, nothing to switch",
                hold.TurnCut && !hold.SideChanged && turn.Side == UWPanelTurn.SideEnum.Inventory, true);
            ExpectBool("conversation: ... and the inventory stays after it", turn.ReleaseAfterConversation(), false);

            ExpectBool("cancel: nothing to cut at rest", turn.Cancel(), false);
            ExpectBool("advance: at rest it reports the end", turn.Advance().Finished, true);
        }
    }
}
