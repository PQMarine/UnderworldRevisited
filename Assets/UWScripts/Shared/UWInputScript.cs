using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// WHAT A TEST RUN PUTS IN PLACE OF THE DEVICES (the smoke run, the session trace), in one place. Nothing of it is set in play.
    /// The attack's frame and every other thing a run sets are the core's (UWRunScript, UWProgramRun.Script).
    /// </summary>
    public sealed class UWInputScript
    {
        /// <summary>The run's pointer: while set, UWPointer.Position answers it, whatever the system's mouse does. The runs go
        /// minimized, and the second game's classic missile would otherwise take its aim from wherever the mouse stands on the
        /// desktop.
        /// OURS IS DRAWN THERE, CAPTURED OR NOT: the runs go without the focus, so the pointer stays free, and Unity
        /// would draw the system pointer (ForceSoftware) into the frame where the desktop's mouse stands, so the session
        /// trace's pictures would show the cross in one run and none in the other.
        /// While set, the system pointer is hidden and given no picture (UWPointer.IsDrawn, SetPicture, WriteCursor).</summary>
        public Vector2? PointerAt;

        /// <summary>One press that pages as a key would, taken by the next UWPageInput.TryConfirm, or by a conversation's wait for
        /// any input (UWConversationInput.AnyInput), and cleared there.</summary>
        public bool PagePress;

        /// <summary>The page's press, once.</summary>
        public bool TakePagePress()
        {
            bool pressed = PagePress;

            PagePress = false;

            return pressed;
        }

        /// <summary>An input in place of the player's movement (the session trace's); null for the player's.</summary>
        public IUWMovementInput Movement;

        /// <summary>A travel of the roaming view added to the keys', forward positive; zero in play.</summary>
        public float RoamingForward;

        /// <summary>An answer to the running count prompt, taken by its next Update and cleared there: the count as typed and
        /// confirmed, a negative one cancels as Escape does.</summary>
        public int? CountAnswer;

        /// <summary>The count's answer, once.</summary>
        public int? TakeCountAnswer()
        {
            int? answer = CountAnswer;

            CountAnswer = null;

            return answer;
        }

        /// <summary>The real mouse and stick stay away from the look: a hand on the mouse, or the cursor's jump as the window takes
        /// it, would turn the body between a load and its check. The run's own turns and swings (UWPlayerLook.TurnBy, Swing) still
        /// go through.</summary>
        public bool KeepsLook;

        /// <summary>Whether the look leaves the devices alone.</summary>
        public bool HoldsLook => KeepsLook || Movement != null;
    }
}
