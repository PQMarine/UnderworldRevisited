#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// HOW THE CONVERSATION WRITES: how the history wraps - the line break that
    /// ends a line and indents what follows, the page marks -, whose words a line is, and the first game's
    /// trade slots' hit test and portraits' choice. Engine-free: UWConversationView keeps the state, the text's
    /// measures and colours are the game's (UWConversationMeasures).
    ///
    /// Coordinates are the original's screen pixels, x from the left and y from the TOP.
    /// </summary>
    public static class UWConversationLayout
    {
        // ------------------------------------------------- The names

        /// <summary>
        /// NO CLIP: the original prints both names with string_to_screen at 0x30 and 0x90
        /// (UnderworldExhumed CONVERSE.C), which draws the whole string - a long name runs on towards
        /// the screen's edge (a name may have 29 characters). Each name has the room to the screen's right edge.
        /// </summary>
        public static int NameRoom(int left)
        {
            return UWClassicLayout.Screen.Width - left;
        }

        // ------------------------------------------------- Wrapping

        /// <summary>The markers in the text at which the original pauses: "\m" pages with [MORE], "\p" waits a fixed time
        /// (TimedPauseTicks; uw1 ui/SCROLLIO.C, uw2 ui/SCROLL.C scroll_print2).
        /// </summary>
        public static readonly string[] PageBreaks = { "\\m", "\\p" };

        /// <summary>npc_say's \P before a partner's line: scroll_wait(0xC8), a key or a click cuts it short.</summary>
        public const int PartnerHoldTicks = 0xC8;

        /// <summary>\p's scroll_wait(0x190 + 0xC8).</summary>
        public const int TimedPauseTicks = 0x190 + 0xC8;

        /// <summary>For each marker in the text in order: true for a timed \p, false for a paging \m.</summary>
        public static List<bool> TimedBreaks(string text)
        {
            List<bool> timed = new List<bool>();

            for (int at = 0; at + 1 < text.Length; at++)
            {
                if (text[at] != '\\' || (text[at + 1] != 'm' && text[at + 1] != 'p'))
                    continue;

                timed.Add(text[at + 1] == 'p');
                at++;
            }

            return timed;
        }

        private static readonly string[] s_lineBreaks = { "\r\n", "\n" };

        /// <summary>A history entry for a history that scrolls (the modern one, which never pauses):
        /// the page marks dropped, no carriage returns, trimmed; its line breaks stay.</summary>
        public static string WithoutPageBreaks(string text)
        {
            string cleaned = text ?? string.Empty;

            foreach (string pageBreak in PageBreaks)
                cleaned = cleaned.Replace(pageBreak, string.Empty);

            return cleaned.Replace("\r", string.Empty).Trim();
        }

        /// <summary>
        /// A LINE BREAK IN THE TEXT STARTS A NEW LINE, and what follows keeps its leading space
        /// (Ketchaval's "the Gray tribe.\n Years ago," - the original ends the line after "tribe."
        /// and indents " Years ago," by that space). The original font draws the break as nothing,
        /// so the wrap must not run over it.
        /// </summary>
        public static List<string> WrapWithBreaks(UWFont font, string text, int width)
        {
            List<string> lines = new List<string>();

            if (string.IsNullOrEmpty(text))
                return lines;

            // AN EMPTY PART IS AN EMPTY LINE (a newline at the end or two in a row, as in Miranda's list):
            // the original's scroll moves on by a line for each.
            foreach (string part in text.Split(s_lineBreaks, StringSplitOptions.None))
            {
                if (part.Length == 0)
                    lines.Add(string.Empty);
                else
                    lines.AddRange(UWTextLayout.WrapText(font, part, width));
            }

            return lines;
        }

        // ------------------------------------------------- The trade areas

        /// <summary>
        /// Which slot of a trade area lies under the point (original pixels), -1 if none. ONLY THE
        /// SLOT SQUARE (play_slot_hit_abs and npc_slot_hit_abs, BARTER.C): the cross
        /// beside a slot is a drawn mark, not a button - a click on the item marks it. 17 by 17,
        /// both edges included, as the original's ovr095_52F tests.
        /// </summary>
        public static int TradeSlotAt(bool npc, float x, float y)
        {
            (int X, int Y)[] slots = npc ? UWClassicLayout.Conversation.NpcTradeSlots : UWClassicLayout.Conversation.PlayerTradeSlots;

            for (int slot = 0; slot < slots.Length; slot++)
            {
                if (x >= slots[slot].X && x < slots[slot].X + UWClassicLayout.Conversation.TradeSlotClickSize
                    && y >= slots[slot].Y && y < slots[slot].Y + UWClassicLayout.Conversation.TradeSlotClickSize)
                    return slot;
            }

            return -1;
        }

        /// <summary>A trade item's picture, centred in its circle: its top left.</summary>
        public static (int X, int Y) TradeItemPlace((int X, int Y) slot, int width, int height)
        {
            return (slot.X + ((UWClassicLayout.Conversation.TradeSlotSize - width) / 2),
                slot.Y + ((UWClassicLayout.Conversation.TradeSlotSize - height) / 2));
        }

        // ------------------------------------------------- The portraits

        /// <summary>Characters with their own face in CHARHEAD.GR.</summary>
        public const int LastNamedPortrait = 28;

        /// <summary>Female bodies lie in HEADS.GR five places after the male ones.
        /// </summary>
        public const int FemalePortraitOffset = 5;

        /// <summary>The partner's portrait: characters with their own face (whoami 1 to 28) from
        /// CHARHEAD.GR, all others from GENHEAD.GR by their object number (reference:
        /// conversationinitialisation.NPCPortrait and SetupConversationUI).</summary>
        public static void PartnerPortrait(int slot, UWNpc npc, out UWTexture.TextureTypes type, out int index)
        {
            if (slot > 0 && slot <= LastNamedPortrait)
            {
                type = UWTexture.TextureTypes.CHARHEAD;
                index = slot - 1;
            }
            else
            {
                type = UWTexture.TextureTypes.GENHEAD;
                index = npc != null ? (npc.ID & 0x3F) : 0;
            }
        }

        /// <summary>The player character's portrait in HEADS.GR, by body type and gender.</summary>
        public static int PlayerPortrait(int bodyType, bool isFemale)
        {
            return bodyType + (isFemale ? FemalePortraitOffset : 0);
        }

        // ------------------------------------------------- Whose words

        /// <summary>Who a line of the history belongs to; Ui is the interface's own hint ([MORE]).</summary>
        public enum RoleEnum
        {
            Npc = 0,
            Player = 1,
            Narrator = 2,
            Ui = 3
        }

        /// <summary>The role of a history entry: partner, player or narrator.</summary>
        public static RoleEnum RoleOf(UWConversationSession.Line line)
        {
            if (line.IsNpc)
                return RoleEnum.Npc;

            return line.IsPlayer ? RoleEnum.Player : RoleEnum.Narrator;
        }
    }
}
