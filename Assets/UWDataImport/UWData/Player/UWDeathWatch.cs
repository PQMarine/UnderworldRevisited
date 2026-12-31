#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER'S DEATH, DETECTED: one detection for both games. The vitals' Died
    /// marks a death pending (an event, not a poll), and the death is due on the first frame its gates let it, if the hit
    /// points are still at zero then (healed in the meantime: no death). Vitals taken while already at zero count as a
    /// death. What a death does - the first game's spared, resurrection or end, the second game's jail, the Void's
    /// waking, the gem - stays with the flows; they hear DeathDue.
    /// </summary>
    public sealed class UWDeathWatch
    {
        private UWPlayerVitals? _vitals;

        /// <summary>Died came (or the vitals were taken at zero) and the death is not handled yet.</summary>
        public bool IsPending { get; private set; }

        /// <summary>The death is due: the flow of the running game takes it.</summary>
        public event Action? DeathDue;

        /// <summary>The vitals to listen to (the session player's). Others than before: listened to instead, the death
        /// pending if they are at zero. None: the pending mark stays for the next ones.</summary>
        public void Watch(UWPlayerVitals? vitals)
        {
            if (vitals == _vitals)
                return;

            if (_vitals != null)
                _vitals.Died -= OnDied;

            _vitals = vitals;

            if (_vitals == null)
                return;

            _vitals.Died += OnDied;
            IsPending = _vitals.CurrentHP <= 0;
        }

        /// <summary>Pending again while the hit points are at zero: the second game's waking from the Void leaves them, so
        /// the death comes again where the player lay (player_is_dead asked again on the next frame).</summary>
        public void Rearm()
        {
            IsPending = _vitals != null && _vitals.CurrentHP <= 0;
        }

        /// <summary>Lets go of the vitals (the session ends).</summary>
        public void Release()
        {
            Watch(null);
        }

        /// <summary>A pending death taken where mayHandle (the gates are open): due if the hit points are still at
        /// zero, DeathDue raised. Shut gates keep it pending.</summary>
        public bool Take(bool mayHandle)
        {
            if (!IsPending || !mayHandle || _vitals == null)
                return false;

            IsPending = false;

            if (_vitals.CurrentHP > 0)
                return false;

            DeathDue?.Invoke();

            return true;
        }

        private void OnDied()
        {
            IsPending = true;
        }
    }
}
