using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// An animated object of the level whose entry on the animation list has frames left
    /// (UWAnimationOverlay.Fate): when they run out, update_animobj's toast_animobj takes it off the
    /// map (EFFECT.C, rem_anim_from_map) or, for a class without the remove flag, leaves it standing
    /// on its picture. Only a save made while such an effect ran brings one in - a blow's blood
    /// (put_effect, length 2) saved within a moment (in the original it plays once after loading and goes).
    ///
    /// ON THE GAME'S CLOCK: it ends when
    /// the session clock's running ticks (UWSessionClock.RunTicks - the frames' time, none while held or in a conversation)
    /// have passed its length. THE END IS THE SESSION'S STEP (UWGameSession.StepAnimationExpiry over its Expiries): the
    /// level's list and the world are the step's, the picture stops or goes here. A session that
    /// changed under it ends it at once.
    /// </summary>
    public class UWAnimationExpiry : MonoBehaviour, IUWTickLoop
    {
        private UWSceneObjects _scene;

        private UWObject _object;

        private bool _goes;

        /// <summary>The session the animation was put on (its Expiries hold it).</summary>
        private UWGameSession _session;

        public void Initialise(UWSceneObjects scene, UWObject animation, int pitTicks, bool goes)
        {
            _scene = scene;
            _object = animation;
            _session = scene.Session;
            _goes = goes;
            _session.Expiries.Add(animation, _session.Clock.RunTicks, pitTicks, goes);
        }

        /// <summary>The game tick runs this loop's stages.</summary>
        private void Start()
        {
            _scene.Stages.Join(this, UWTickStage.AnimationExpiry);
        }

        /// <summary>The animations' stage of the game tick: the session ends the ones due.</summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            return true;
        }

        /// <summary>This picture after the session's step: stopped, or gone with its object.</summary>
        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
            UWGameSession session = _scene.Session;

            // A session that changed under it ends it at once.
            if (_session != session)
            {
                enabled = false;
                EndHere();

                return;
            }

            if (session.Expiries.IsPending(_object))
                return;

            enabled = false;

            // The level's animation list and the world are the session step's; the picture stops, or goes when the world had
            // no object to take.
            if (!_goes)
            {
                StopPicture();

                return;
            }

            if (!session.Expiries.Removed.Contains(_object))
                ForgetPicture();
        }

        private void StopPicture()
        {
            UWAnimatedBillboard animated = GetComponent<UWAnimatedBillboard>();

            if (animated != null)
                animated.enabled = false;
        }

        /// <summary>The picture of an object the world did not hold.</summary>
        private void ForgetPicture()
        {
            UWEntityInfo entity = GetComponent<UWEntityInfo>();

            if (_object == null || entity == null)
                return;

            _scene.Session.World.Edit.Forget(_object);
            Destroy(entity.gameObject);
        }

        /// <summary>The whole end without the session's list: its session is gone.</summary>
        private void EndHere()
        {
            if (!_goes)
            {
                StopPicture();

                _scene.Level?.Animations.Remove(_object);

                return;
            }

            if (_object != null && !_scene.Session.World.OwnWorld.Objects.Remove(_object))
                ForgetPicture();
        }
    }
}
