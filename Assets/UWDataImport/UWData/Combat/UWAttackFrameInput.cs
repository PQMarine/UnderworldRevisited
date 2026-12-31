#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>What the kind of a blow - overhead bash, slash, thrust - is read from when the
    /// weapon button goes down (IUWUiScheme.AttackKindSource).</summary>
    public enum UWAttackKindSource
    {
        /// <summary>The pointer's third of the view window, and its column (the original's ninths).</summary>
        PointerThirdsInView,

        /// <summary>The view's pitch: looking up a bash, down a thrust, straight a slash.</summary>
        ViewPitch,

        /// <summary>The pointer's third of the whole screen (the view fills it).</summary>
        PointerThirdsOnScreen
    }

    /// <summary>
    /// WHAT THE ATTACK BUTTON DID THIS FRAME, the one input both games' attack reads. Each game's input layer fills it from the devices (IUWAttackPort.WriteInput into
    /// UWSessionAttack, over each game's port) with the answers its attack asks the devices and the scheme; the
    /// smoke run and the session trace fill it themselves (UWRunScript.Attack) to strike a real blow - the press, the charge, the
    /// release and the hit frame. What the frame does with it stays each game's
    /// state (a conversation, a page of text, the cursor's item, the fight command).
    /// </summary>
    public struct UWAttackFrameInput
    {
        /// <summary>Column for 'no clicked column': the kind's middle one (UWPlayerAttackState.SetKind).</summary>
        public const int NoColumn = -1;

        /// <summary>The button went down this frame.</summary>
        public bool WentDown;

        /// <summary>The button is down.</summary>
        public bool Held;

        /// <summary>The button came up this frame.</summary>
        public bool WentUp;

        /// <summary>The press came from the pad (and not as the pad's pointer); read when it went down.</summary>
        public bool FromPad;

        /// <summary>Where the press went down aims at the world - the view window, or the modern world and not one of its
        /// windows; read when it went down.</summary>
        public bool AimsAtWorld;

        /// <summary>The pointer stands where a shot may go off on the release (the first game asks the scheme for a mouse
        /// press there, the second game's modern scheme anywhere).</summary>
        public bool PointerAimsAtWorld;

        /// <summary>The mouse buttons act in the world now (the first game's begin with the mouse).</summary>
        public bool PointerInWorld;

        /// <summary>The kind a blow begun now takes, by the scheme's source (the pointer's third or the view's pitch).</summary>
        public AttackTypes Kind;

        /// <summary>The clicked column (UWPlayerAttackState.ColumnOfThird), NoColumn where the scheme keeps the middle.</summary>
        public int Column;

        /// <summary>
        /// THE KIND AND THE COLUMN BY THE SCHEME'S SOURCE, once for both games: the classic pointer's third of the view and its column - the original's ninths, the right column a third
        /// higher (resolve_attack's towhere / 3); the modern free pointer's third of the screen; the modern locked view's pitch, the session player's (UWSessionPlayer.ViewPitch). Fractions 0 the bottom or the left.
        /// </summary>
        public void AimBy(UWAttackKindSource source, float upInView, float acrossInView, float upOnScreen, int viewPitch)
        {
            Column = NoColumn;

            switch (source)
            {
                case UWAttackKindSource.PointerThirdsOnScreen:
                    Kind = UWPlayerAttackState.KindOfThird(upOnScreen);
                    break;

                case UWAttackKindSource.ViewPitch:
                    Kind = UWPlayerAttackState.KindOfViewPitch(viewPitch);
                    break;

                default:
                    Kind = UWPlayerAttackState.KindOfThird(upInView);
                    Column = UWPlayerAttackState.ColumnOfThird(acrossInView);
                    break;
            }
        }
    }
}
