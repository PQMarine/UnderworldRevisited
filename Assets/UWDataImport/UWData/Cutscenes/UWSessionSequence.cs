#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE CUTSCENE'S PICTURE: the session's sequence (UWSessionSequence) shown by the front end's cutscene player.
    /// Each game's front end is one. Without a port the sequence is the session's all the same and plays until the run ends
    /// it.
    /// </summary>
    public interface IUWSequencePort
    {
        /// <summary>Whether a cutscene can be shown now (a cutscene player is there).</summary>
        bool CanShow { get; }

        /// <summary>Shows the cutscene; ended is called at its own end (the last frame, Escape), and at once when nothing can
        /// show it.</summary>
        void Show(int cutscene, Action ended);

        /// <summary>The sequence ended on the session: the cutscene's picture goes where it still shows.</summary>
        void Stop(int cutscene);
    }

    /// <summary>
    /// THE SEQUENCE ON THE CORE: a cutscene the rules ask for in the game (the night's dream, the death's return and end, a
    /// trap's, the anvil's) is the session's while it plays - its number and what runs after it. The front end's port shows it
    /// and ends it at its own end; a run without pictures (the trace's script) ends it itself. It holds what was held
    /// before: the death's clock is the death's hold (UWClockHolds), the dream holds nothing.
    ///
    /// ONE AT A TIME: a sequence asked while one plays takes its place, and the one before is forgotten with what was to run
    /// after it.
    /// </summary>
    public sealed class UWSessionSequence
    {
        private readonly UWGameSession _session;

        private Action? _then;

        /// <summary>The service of one game session (UWGameSession.Sequence).</summary>
        public UWSessionSequence(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>A sequence plays.</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>The cutscene playing or played last, -1 before the first.</summary>
        public int Cutscene { get; private set; } = -1;

        /// <summary>Counts the sequences asked: the picture's end of one belongs to it alone.</summary>
        public int Serial { get; private set; }

        /// <summary>The sequence begins and is shown; then runs at its end (not when another takes its place).</summary>
        public void Play(int cutscene, Action? then)
        {
            int serial = Serial + 1;

            Serial = serial;
            Cutscene = cutscene;
            IsPlaying = true;
            _then = then;

            _session.Ports.Sequence?.Show(cutscene, () =>
            {
                if (Serial == serial)
                    End();
            });
        }

        /// <summary>The sequence playing ends: its picture goes, then what was to run after it. Nothing when none
        /// plays.</summary>
        public void End()
        {
            if (!IsPlaying)
                return;

            IsPlaying = false;

            Action? then = _then;

            _then = null;
            _session.Ports.Sequence?.Stop(Cutscene);
            then?.Invoke();
        }
    }

    public sealed partial class UWGameSession
    {
        private UWSessionSequence? _sequence;

        /// <summary>The cutscene the rules asked for, while it plays.</summary>
        public UWSessionSequence Sequence => _sequence ?? (_sequence = new UWSessionSequence(this));
    }
}
