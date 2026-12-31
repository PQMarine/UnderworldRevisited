using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>A host for the router: the acts pressed, the gates holding, the handlers run.</summary>
        private sealed class FakeHotkeyPort : IUWHotkeyPort
        {
            public bool Modern;

            public UWHotkeyMods HeldMods;

            public readonly HashSet<UWAct> PressedActs = new HashSet<UWAct>();

            public readonly HashSet<UWAct> FromPad = new HashSet<UWAct>();

            /// <summary>The owners the Escape chain gives this frame's back press to.</summary>
            public readonly HashSet<UWInputLayer> BackTakers = new HashSet<UWInputLayer>();

            public bool RawF7;

            public bool RawF10;

            public UWHotkeyGate Holding;

            /// <summary>What CloseChain finds to close.</summary>
            public int Closables;

            public readonly List<string> Ran = new List<string>();

            public bool IsModern => Modern;

            public UWHotkeyMods Mods => HeldMods;

            public bool Fired(UWHotkeyRow row)
            {
                switch (row.Trigger)
                {
                    case UWHotkeyTrigger.Pressed:
                    case UWHotkeyTrigger.Performed:
                        return PressedActs.Contains(row.Act);
                    case UWHotkeyTrigger.Always:
                        return true;
                    case UWHotkeyTrigger.Back:
                        return BackTakers.Contains(row.BackLayer);
                    // The tools' keys read off the device: F7 the jump's, F10 the search's.
                    case UWHotkeyTrigger.RawKey:
                        return row.Act == UWAct.DebugJump ? RawF7 : row.Act == UWAct.DebugSearch && RawF10;
                    default:
                        return false;
                }
            }

            public bool FromKeyboard(UWAct act)
            {
                return !FromPad.Contains(act);
            }

            public bool Gate(UWHotkeyGate gate, UWHotkeyRow row)
            {
                return (Holding & gate) != 0;
            }

            public bool Run(UWHotkeyHandler handler)
            {
                // The handlers that change what later rows see, as the game's do; a barrier does nothing.
                switch (handler)
                {
                    case UWHotkeyHandler.None:
                        return true;
                    case UWHotkeyHandler.CloseChain:
                        if (Closables == 0)
                            return false;

                        Closables--;
                        break;
                    case UWHotkeyHandler.ToggleMap:
                        Holding ^= UWHotkeyGate.MapVisible;
                        break;
                    case UWHotkeyHandler.HideMap:
                        Holding &= ~UWHotkeyGate.MapVisible;
                        break;
                    case UWHotkeyHandler.OpenOptions:
                        Holding |= UWHotkeyGate.OptionsOpen;
                        break;
                    case UWHotkeyHandler.ToggleModernMenu:
                        Holding ^= UWHotkeyGate.MenuOpen;
                        break;
                }

                Ran.Add(handler.ToString());
                return true;
            }
        }
    }
}
