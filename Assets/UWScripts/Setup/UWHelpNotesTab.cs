using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>The help's NOTES tab: the player's free notes, kept with the save game (UWHelpNotes).
    /// While the player types, the game's keys stay silent (CapturesKeys, see
    /// UWInputLayers.HoldsLetters). A text area of several lines on UWTextEntry and UWTypedKeys (OnDrawKit).
    /// </summary>
    public sealed class UWHelpNotesTab : UWHelpTab
    {
        private const string NotesControl = "UWHelpNotes";

        private bool _typing;

        public override UWHelpTabId Id => UWHelpTabId.Notes;

        public override string TitleId => "help.tab.notes";

        public override bool CapturesKeys => _typing;

        public override bool Scrolls => false;

        /// <summary>
        /// THE NOTES ON THE KIT: a line and then the notes
        /// as a text area of several lines filling the room (UWKitRows.TextArea): a click gives it the keys,
        /// Enter breaks the line, the arrows, Home and End move the cursor, the wheel and the bar scroll and
        /// the cursor stays in view. TAB CLOSES THE HELP while typing too, without typing a tab (the game's
        /// keys are silent then; with Alt it is the switch to another program and left alone). Typing on
        /// Linux comes through UWTypedKeys, where no text events arrive.
        /// </summary>
        protected override void OnDrawKit(UWHelpKitFlow flow)
        {
            flow.Line(UWText.T("help.notes.intro"), UWHelpLookEnum.Dim);
            flow.Space(6f);

            UWKitRows kit = flow.Kit;
            Vector2 scroll = Scroll;
            UWKitRows.HelpLook look = UWHelpKitFlow.Look(UWHelpLookEnum.Text);

            // The notes as typed: no tags read (IMGUI's Notes style had richText off).
            look.Rich = false;

            Scene.Game.Notes.Notes = kit.TextArea(flow.Rest(), NotesControl, Scene.Game.Notes.Notes ?? string.Empty, look,
                UWGuiTheme.HelpNotesPadding, ref scroll);
            Scroll = scroll;

            if (kit.TabIn(NotesControl))
                _context.Window.CloseByPlayer();

            _typing = kit.AreaHasKeys;
        }

        /// <summary>The tab left the screen: no more typing (the kit's area lets go in the window).</summary>
        public override void OnHidden()
        {
            _typing = false;
        }
    }
}
