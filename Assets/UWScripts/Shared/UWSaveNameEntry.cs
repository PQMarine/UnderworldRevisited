using System;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A SAVE GAME'S NAME TYPED IN THE CLASSIC OPTIONS of both games (SaveGame's wdialog): the scroll cleared, "Please enter a
    /// save file description:" in green, below it ">" and the slot's name - "&lt;not used yet&gt;" for an empty one, as the
    /// original hands it over - which the first typed character replaces and Backspace edits (UWSaveNameLine). Enter or a mouse
    /// button saves, Escape aborts; either way back into the game, not into the save screen: the panel closes (closed).
    /// The character's controls are off meanwhile. The text cursor is the scroll's.
    /// </summary>
    internal sealed class UWSaveNameEntry
    {
        private UWInput Input => _scene.Input;

        internal UWSaveNameEntry(UWSceneObjects scene, Action closed)
        {
            _scene = scene;
            _line = new UWSaveNameLine(UWSaveFacts.DescriptionLength);
            _closed = closed;
            _keys = new UWTextEntry(_scene.Input, Type);
        }

        private readonly UWSceneObjects _scene;

        private readonly UWSaveNameLine _line;

        private readonly Action _closed;

        /// <summary>The typing (UWTextEntry: the text events, the keys where none arrive, one filter).</summary>
        private readonly UWTextEntry _keys;

        /// <summary>The slot (1 to 4) whose name is typed, 0 for none.</summary>
        private int _slot;

        internal bool IsTyping => _slot != 0;

        internal string Text => _line.Text;

        internal void Begin(int slot)
        {
            _slot = slot;
            _line.Begin(_scene.Saves.SlotName(slot));

            // The character must not start walking while typing - the same lock as for the input line of the debug console.
            if (_scene.PlayerControls != null)
                _scene.PlayerControls.Disable();

            _keys.Begin();

            _scene.Scroll.ResetMessages();
            _scene.Scroll.AddMessage(_scene.Session.Texts.General(_scene.Session.Game.Texts.GeneralMessage(UWStringIds.SaveDescriptionMessage)));

            // mouse_hide.
            Input.Pointer.IsShown = false;

            ShowLine();
        }

        /// <summary>The input line: ">" and the name, in the prompt's green, which holds across the scroll's lines. The text
        /// cursor follows the running line while the question runs.</summary>
        private void ShowLine()
        {
            _scene.Scroll.SetPromptMessage(">" + _line.Text);
        }

        /// <summary>A character typed.</summary>
        internal void Type(char character)
        {
            if (IsTyping && _line.Type(character))
                ShowLine();
        }

        /// <summary>The keys and buttons during the typing, once a frame. True as long as typing is going on.</summary>
        internal bool Update()
        {
            if (!IsTyping)
                return false;

            // Left as well as right mouse button confirm the name, although the pointer is not visible - as with the quantity
            // input in the original. The click that chose the slot was in an earlier frame and no longer counts.
            if (Input.Pointer.HasMouse && (Input.Mouse.LeftPressed || Input.Mouse.RightPressed))
            {
                Confirm();
            }
            else if (_scene.InputLayers.Takes(UWInputLayer.ClassicSaveName))
            {
                Abort();
            }
            else if (UWTextEntry.BackspacePressed)
            {
                _line.Backspace();
                ShowLine();
            }
            else if (UWTextEntry.EnterPressed)
            {
                Confirm();
            }
            else
            {
                // Where no text events arrive (Linux), the keys themselves (UWTypedKeys).
                _keys.ReadKeys();
            }

            return true;
        }

        /// <summary>Enter or a mouse button: the save made (UWSessionSaves.Write with the name as typed, untrimmed), its outcome
        /// alone in the scroll.</summary>
        internal void Confirm()
        {
            int slot = _slot;
            string name = _line.Text;

            End();
            _scene.Saves.Report(_scene.Saves.Write(slot, name));
            _closed();
        }

        /// <summary>Escape: its line, nothing saved.</summary>
        internal void Abort()
        {
            End();
            _scene.Saves.ReportAborted();
            _closed();
        }

        /// <summary>The typing is over without a word; nothing when none runs.</summary>
        internal void End()
        {
            if (!IsTyping)
                return;

            _keys.End();

            if (_scene.PlayerControls != null)
                _scene.PlayerControls.Enable();

            _slot = 0;
            _scene.Scroll.EndPromptMessage();

            Input.Pointer.IsShown = true;
        }
    }
}
