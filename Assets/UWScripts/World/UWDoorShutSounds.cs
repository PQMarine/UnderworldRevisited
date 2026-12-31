using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE SHUT SOUNDS OF DOORS ENDING TOGETHER: two portcullises shutting at once go "Tock, Tock" in the original. The
    /// doors' movers ask here instead of playing at once; at the frame's end the sounds of that frame go through the
    /// original's animation list order (UWAnimListRules.EndInOneStep) - the first part plays now, the rest one animation
    /// step (a quarter second of game time) later, and so on. A single door plays at once.
    /// </summary>
    public sealed class UWDoorShutSounds : UWSceneBehaviour
    {
        private struct Shut
        {
            public int Effect;

            public Vector3 At;

            public int Order;
        }

        /// <summary>The order the doors began to move in: add_animobj puts each at the list's end, so this is their list
        /// order. Unity's update order would let the two near grates of three fall together and the far one come late, one
        /// tone instead of the original's two.</summary>
        private int _started;

        /// <summary>A door begins to move: its place in the list.</summary>
        public int NextStartOrder()
        {
            return ++_started;
        }

        private readonly List<Shut> _asked = new List<Shut>();

        private List<Shut> _waiting = new List<Shut>();

        private float _waitUntil;

        private readonly List<int> _now = new List<int>();

        private readonly List<int> _left = new List<int>();

        /// <summary>A door has come to rest shut: its sound, in the original's order among the others of this frame.</summary>
        public void Request(int effect, Vector3 at, int startOrder)
        {
            _asked.Add(new Shut { Effect = effect, At = at, Order = startOrder });
        }

        private void LateUpdate()
        {
            // Game time: a held game (a conversation, the options) holds the waiting ones too.
            if (_waiting.Count > 0 && Time.time >= _waitUntil)
            {
                List<Shut> step = _waiting;

                _waiting = new List<Shut>();
                Step(step);
            }

            if (_asked.Count > 0)
            {
                List<Shut> step = new List<Shut>(_asked);

                _asked.Clear();
                step.Sort((a, b) => a.Order.CompareTo(b.Order));
                Step(step);
            }
        }

        /// <summary>One step of update_animobj over these: the ones that end now sound, the others wait a step.</summary>
        private void Step(List<Shut> step)
        {
            UWAnimListRules.EndInOneStep(step.Count, _now, _left);

            foreach (int at in _now)
                Scene.Audio.PlayEffectAt(step[at].Effect, step[at].At);

            if (_left.Count == 0)
                return;

            foreach (int at in _left)
                _waiting.Add(step[at]);

            _waitUntil = Time.time + UWAnimListRules.StepSeconds;
        }
    }
}
