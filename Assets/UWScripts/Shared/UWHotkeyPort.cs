using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The Unity side of a hotkey site: what every site answers alike -
    /// the scheme, the modifiers held now, an act's press or performance through UWInput, the debug
    /// tools' raw F7 and F10, whether a press came from the keyboard. Each site (UWGameUI,
    /// UWControlScheme, UWHelpWindow, UWModernPanel, DebugFunctions, UWDebugOverlay, UWDebugTools) adds
    /// its gates and handlers and routes its rows of UWHotkeys from its own Update.
    /// </summary>
    public abstract class UWHotkeyPort : IUWHotkeyPort
    {
        private readonly UWSceneObjects _scene;

        protected UWHotkeyPort(UWSceneObjects scene)
        {
            _scene = scene;
        }

        protected UWInput Input => _scene.Input;

        /// <summary>The controls the site reads its acts from (the player's, or a debug instance).</summary>
        protected abstract UWControls Controls { get; }

        public bool IsModern => _scene.IsModernScheme;

        public UWHotkeyMods Mods => Input.HeldMods;

        public virtual bool Fired(UWHotkeyRow row)
        {
            switch (row.Trigger)
            {
                case UWHotkeyTrigger.Pressed:
                    return Input.Pressed(Controls, row.Act);

                case UWHotkeyTrigger.Performed:
                    return Input.Performed(Controls, row.Act);

                case UWHotkeyTrigger.Always:
                    return true;

                case UWHotkeyTrigger.RawKey:
                    return RawKeyPressed(row.Act);

                default:
                    // The back press is the site's own (UWGameUI).
                    return false;
            }
        }

        /// <summary>The key in force of an act's binding (the binding part of a composite; the player's own
        /// key where there is one) pressed this frame, read off the device - also while the act is locked
        /// (the debug tools' keys, UWHotkeyTrigger.RawKey; F7 and F10 themselves).</summary>
        private bool RawKeyPressed(UWAct act)
        {
            InputAction action = Input.Action(Controls, act);

            if (action == null)
                return false;

            for (int at = 0; at < action.bindings.Count; at++)
            {
                InputBinding binding = action.bindings[at];

                if (binding.isComposite || (binding.isPartOfComposite && !string.Equals(binding.name, "Binding", System.StringComparison.OrdinalIgnoreCase)))
                    continue;

                if (!string.IsNullOrEmpty(binding.effectivePath) && InputSystem.FindControl(binding.effectivePath) is ButtonControl button
                    && button.wasPressedThisFrame)
                    return true;
            }

            return false;
        }

        public bool FromKeyboard(UWAct act)
        {
            InputAction action = Input.Action(Controls, act);

            return action != null && action.activeControl?.device is Keyboard;
        }

        /// <summary>The router asks the gates here: the ones every site answers alike first - the wait for a
        /// key of the Controls window -, then the site's own (Gate).</summary>
        bool IUWHotkeyPort.Gate(UWHotkeyGate gate, UWHotkeyRow row)
        {
            if (gate == UWHotkeyGate.Rebinding)
                return Input.Bindings.HoldsKeys;

            if (gate == UWHotkeyGate.DebugKeysOff)
                return !_scene.Settings.DebugKeys;

            return Gate(gate, row);
        }

        public abstract bool Gate(UWHotkeyGate gate, UWHotkeyRow row);

        public abstract bool Run(UWHotkeyHandler handler);
    }
}
