#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace UWDataImport.UWData
{
    /// <summary>
    /// How often one move trigger fires at most while a mover stays in its reach.
    ///
    /// From PlayerTriggerSpacingSeconds: once per 16 PIT ticks, the original's frame at the
    /// DOSBox reference. The original fires per scan, so its rate follows its
    /// frame rate; ours runs the motion once per rendered frame in Smooth mode, and at 144 frames a
    /// second a damage trigger would hurt nine times as often.
    ///
    /// ON THE GAME'S CLOCK: game logic never depends on the
    /// frame rate. A trigger fires again once the scheduler's clock (UWWorldScheduler.Now) has
    /// crossed into a new unit of 16 ticks since its last firing - once per original frame. A test of "at least
    /// 1/16 s since" would overshoot by up to a frame at every firing, so the
    /// rate it allowed would depend on the frame rate; per unit it is 16 a second at any frame rate above 16.
    /// The clock is the session's game time, which runs under Freeze Time and Speed
    /// and stands still with the game clock.
    /// </summary>
    public sealed class UWTriggerPacer
    {
        /// <summary>The spacing: one clock unit, 16 PIT ticks (16/256 s).</summary>
        public const int SpacingTicks = UWWorldScheduler.TicksPerUnit;

        private struct Key
        {
            public object Trigger;

            public int Mover;
        }

        private sealed class KeyComparer : IEqualityComparer<Key>
        {
            public bool Equals(Key a, Key b)
            {
                return ReferenceEquals(a.Trigger, b.Trigger) && a.Mover == b.Mover;
            }

            public int GetHashCode(Key key)
            {
                return (RuntimeHelpers.GetHashCode(key.Trigger) * 397) ^ key.Mover;
            }
        }

        private readonly Dictionary<Key, long> _firedAt = new Dictionary<Key, long>(new KeyComparer());

        private readonly int _forgetAbove;

        /// <param name="forgetAbove">BeginBatch forgets every firing once more than this many
        /// are remembered (64 for the player's triggers, 256 for the others', as before).</param>
        public UWTriggerPacer(int forgetAbove)
        {
            _forgetAbove = forgetAbove;
        }

        /// <summary>How many firings are remembered.</summary>
        public int Count => _firedAt.Count;

        /// <summary>At the start of a batch of queued triggers: keeps the memory small.</summary>
        public void BeginBatch()
        {
            if (_firedAt.Count > _forgetAbove)
                _firedAt.Clear();
        }

        /// <summary>May this mover's trigger fire at now (PIT ticks)? Yes when it never fired,
        /// when the clock crossed into a new unit since, or when the clock started afresh.</summary>
        public bool IsReady(object trigger, int mover, long now)
        {
            long last;

            if (trigger == null || !_firedAt.TryGetValue(new Key { Trigger = trigger, Mover = mover }, out last))
                return true;

            return IsSpaced(last, now);
        }

        /// <summary>Remembers that the trigger fired at now.</summary>
        public void MarkFired(object trigger, int mover, long now)
        {
            if (trigger != null)
                _firedAt[new Key { Trigger = trigger, Mover = mover }] = now;
        }

        /// <summary>The spacing rule alone: a later unit than the last firing's, or a clock that
        /// went back (a new session starts at zero).</summary>
        public static bool IsSpaced(long last, long now)
        {
            return now < last || (now / SpacingTicks) != (last / SpacingTicks);
        }
    }
}
