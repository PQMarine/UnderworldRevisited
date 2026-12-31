using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// A being of the Ethereal Void (level 9): skull, lightning and eye (0x4F, 0x7D, 0x7E).
    /// Without vitality in the creature table, with goal 0xB in the level data.
    ///
    /// The reference npcai.cs, goal 0xB: on every pass speed 4, a random direction, a
    /// slight pitch and the next image. The images are advanced by UWCritterAnimator; here
    /// only the drifting around. The reference does not limit how far it moves away from its
    /// starting point - with a direction re-rolled every round it stays nearby anyway.
    /// Here the distance is limited nonetheless (UWSettings.VoidCreatureDriftRadius), so that none
    /// drifts into a wall. Speed and interval are judged by eye.
    /// </summary>
    public class UWVoidCreature : UWSceneBehaviour
    {
        /// <summary>Goal 0xB in the level data.</summary>
        public const int VoidGoal = 0xB;

        private Vector3 _home;

        private Vector3 _direction;

        private float _nextTurn;

        private void Start()
        {
            _home = transform.position;
            PickDirection();
        }

        private void Update()
        {
            if (Scene.Session.PlayerState.IsTimeFrozen)
                return;

            UWSettings settings = Scene.Tuning;
            float speed = settings != null ? settings.VoidCreatureDriftSpeed : 8f;
            float radius = (settings != null ? settings.VoidCreatureDriftRadius : 0.5f) * UWWorldScale.TileSize;
            float turnSeconds = settings != null ? settings.VoidCreatureTurnSeconds : 0.5f;

            if (Time.time >= _nextTurn)
            {
                _nextTurn = Time.time + turnSeconds;
                PickDirection();
            }

            Vector3 position = transform.position + (_direction * speed * Time.deltaTime);
            Vector3 offset = position - _home;

            // At the edge, head back towards the centre instead of sticking there.
            if (offset.magnitude > radius)
            {
                position = _home + (offset.normalized * radius);
                _direction = -offset.normalized;
            }

            transform.position = position;
        }

        /// <summary>Any horizontal direction, plus a little up or down (the reference
        /// rolls the pitch 0xF to 0x11).</summary>
        private void PickDirection()
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);

            _direction = new Vector3(Mathf.Cos(angle), Random.Range(-0.15f, 0.15f), Mathf.Sin(angle)).normalized;
        }
    }
}
