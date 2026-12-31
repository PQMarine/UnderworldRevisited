using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN HUD'S BUTTONS: what a click on the
    /// HUD's parts does, in the order the HUD's Update asks them - the heading's and the compass's
    /// status, the active spells, the compass disc's movement arrows, the rune hollow, the original's
    /// stats page. Every one behind the HUD's pointer gate (UWModernUi.HudTakesPointer). A plain class the HUD makes with its parts and
    /// asks once a frame, after the right button's pointer switch (UWModernPointer.Tick).
    /// </summary>
    public class UWModernHudInput
    {
        private readonly UWModernHud _hud;

        private UWModernUi Modern => _hud.Scene.Modern;

        private UWInput Input => _hud.Scene.Input;

        private readonly UWModernActiveSpells _spells;

        private readonly UWModernHeadingStrip _heading;

        private readonly UWModernCompass _compass;

        private readonly UWModernRuneHollow _runeHollow;

        private readonly UWModernStatsPage _stats;

        private UWControlScheme Scheme => _hud.Scheme;

        /// <summary>Whether the button held on the compass disc's arrows was pressed there.</summary>
        private bool _arrowPress;

        /// <summary>The command of each arrow, as the classic frame's (UWHudCompass).</summary>
        private static readonly int[] s_arrowCommands =
        {
            UWEasyMovement.CommandTurnLeft,
            UWEasyMovement.CommandStepForward,
            UWEasyMovement.CommandTurnRight
        };

        public UWModernHudInput(UWModernHud hud, UWModernActiveSpells spells, UWModernHeadingStrip heading, UWModernCompass compass,
            UWModernRuneHollow runeHollow, UWModernStatsPage stats)
        {
            _hud = hud;
            _spells = spells;
            _heading = heading;
            _compass = compass;
            _runeHollow = runeHollow;
            _stats = stats;
        }

        /// <summary>Once a frame, in the HUD's Update.</summary>
        public void Update()
        {
            UpdateSpellClicks();
            UpdateMoveArrowClicks();
            UpdateRuneHollowClicks();

            if (_stats != null && _hud.IsShowing && !_hud.IsOpen && !Input.IsTextEntryActive && Scheme != null)
                _stats.UpdateClicks(Scheme.Controls);
        }

        /// <summary>The running game's rune page stands (IUWModernMagic.IsReady).</summary>
        private bool RunesReady()
        {
            return Modern.Session != null && Modern.Session.Magic.IsReady;
        }

        /// <summary>The pointer free over an active spell: the left button names it in the messages,
        /// the right button ends it (as one takes a buff away in an MMO; the classic page has the two
        /// the other way round).</summary>
        private void UpdateSpellClicks()
        {
            _spells.HoveredSpell = -1;
            _heading.IsHovered = false;

            if (!Modern.HudTakesPointer(_hud, out Vector2 at, out UWControls controls) || !RunesReady()
                || Modern.Pointer.PanelsHeld)
                return;

            // The heading: the status, as the classic compass's click - and the original's compass
            // the same (UWModernCompass).
            _heading.IsHovered = _heading.ScreenRect.Contains(at);

            // On the stone disc's arrows the press walks instead (UpdateMoveArrowClicks).
            bool onCompass = _compass != null && _compass.ScreenRect.Contains(at) && _compass.ArrowAt(at) < 0;

            if ((_heading.IsHovered || onCompass) && controls.Player.CursorDrag.WasPressedThisFrame())
            {
                Modern.Session.Character.ReportStatus();
                return;
            }

            int slot = _spells.SpellAt(at);

            if (slot < 0)
                return;

            _spells.HoveredSpell = slot;

            if (controls.Player.CursorDrag.WasPressedThisFrame())
                Modern.Session.Magic.DescribeActiveSpell(slot);
            else if (controls.Player.Interact.WasPressedThisFrame())
                Modern.Session.Magic.CancelActiveSpell(slot);
        }

        /// <summary>A left click anywhere in the hollow casts what lies in it, as on the frame
        /// (UWHudRunes.UpdateSpellCast: the right button does nothing, not while the view roams) -
        /// with the pointer free.</summary>
        private void UpdateRuneHollowClicks()
        {
            if (!Modern.HudTakesPointer(_hud, out Vector2 at, out UWControls controls) || _runeHollow.ScreenRect.width <= 0f
                || !RunesReady() || _hud.Scene.IsRoaming)
                return;

            if (controls.Player.CursorDrag.WasPressedThisFrame() && _runeHollow.ScreenRect.Contains(at))
                Modern.Session.Magic.CastShelf();
        }

        /// <summary>
        /// THE MOVEMENT ARROWS ON THE COMPASS'S STONE DISC (UWModernCompass.ArrowAt) work as on the
        /// classic frame (UWHudCompass.TryEasyMovement): either mouse button held on one steps or
        /// turns and repeats (UWPlayerInput.HoldEasyMovement) - with the pointer free, and only
        /// for a press that began on the arrows, so a drag from elsewhere passing over them does not
        /// walk. The arrows are no element of their own: with the disc they are not needed, and alone they look lost.
        /// </summary>
        private void UpdateMoveArrowClicks()
        {
            if (!Modern.HudTakesPointer(_hud, out Vector2 at, out UWControls controls) || _compass == null)
            {
                _arrowPress = false;
                return;
            }

            bool held = controls.Player.CursorDrag.IsPressed() || controls.Player.Interact.IsPressed();
            int arrow = _compass.ArrowAt(at);

            if (!held)
            {
                _arrowPress = false;
                return;
            }

            if (controls.Player.CursorDrag.WasPressedThisFrame() || controls.Player.Interact.WasPressedThisFrame())
                _arrowPress = arrow >= 0;

            if (!_arrowPress || arrow < 0 || _hud.Scene.PlayerMovement == null)
                return;

            _hud.Scene.PlayerMovement.PlayerInput.HoldEasyMovement(s_arrowCommands[arrow]);
        }
    }
}
