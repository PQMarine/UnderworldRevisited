using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The help notes' text on the kit (UWTextArea): the notes' filter (umlauts and accents in, control codes out, as
    /// IMGUI's TextArea), line breaks from Enter and from a paste, the cursor, Backspace and Delete across a line break, a
    /// loaded text kept byte for byte. Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckTextArea()
        {
            Check.Group("Kit text area (UWTextArea - cleanup step 8b.3)");

            UWTextArea area = new UWTextArea();

            area.Set("Door\r\nkey");
            Check.Str("area: a loaded text stays as it was", area.Text, "Door\r\nkey");
            Check.Int("area: the cursor starts after the text", area.Caret, 9);

            area.Set("Lever");
            Check.Bool("area: a letter goes in", area.Insert('s'), true);
            area.NewLine();
            Check.Bool("area: an umlaut goes in", area.Insert('\u00e4'), true);
            Check.Str("area: Enter breaks the line", area.Text, "Levers\n\u00e4");
            Check.Bool("filter: a typed line break is refused", area.Insert('\n'), false);
            Check.Bool("filter: a tab is refused", area.Insert('\t'), false);
            Check.Bool("filter: a carriage return is refused", area.Insert('\r'), false);
            Check.Bool("filter: DEL is refused", area.Insert('\u007f'), false);
            Check.Bool("filter: half a surrogate pair is refused", area.Insert('\ud83d'), false);
            Check.Bool("filter: an accent is typeable", UWTextArea.IsTypeable('\u00e9'), true);
            Check.Bool("filter: the tilde is typeable", UWTextArea.IsTypeable('~'), true);

            area.Left();
            Check.Bool("area: Backspace takes the line break", area.Backspace(), true);
            Check.Str("area: the lines join", area.Text, "Levers\u00e4");
            Check.Int("area: the cursor stays before the umlaut", area.Caret, 6);
            Check.Bool("area: Delete takes the one after", area.Delete(), true);
            Check.Str("area: the umlaut went", area.Text, "Levers");

            area.MoveTo(0);
            Check.Bool("area: Backspace at the start does nothing", area.Backspace(), false);
            area.MoveTo(99);
            Check.Int("area: a place beyond the end stops at it", area.Caret, 6);
            Check.Bool("area: Delete at the end does nothing", area.Delete(), false);
            area.MoveTo(-3);
            Check.Int("area: a place before the start stops at it", area.Caret, 0);

            int pasted = area.Paste("Room 3\r\nstair\tdown\r");
            Check.Int("paste: the tab is dropped, the breaks kept", pasted, 17);
            Check.Str("paste: at the cursor, one break for CR LF", area.Text, "Room 3\nstairdown\nLevers");
            Check.Int("paste: the cursor after it", area.Caret, 17);

            area.Set(null);
            Check.Str("area: nothing is an empty text", area.Text, string.Empty);
        }
    }
}
