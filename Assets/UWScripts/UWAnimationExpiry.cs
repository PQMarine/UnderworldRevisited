using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// An animated object of the level whose entry on the animation list has frames left
/// (UWAnimationOverlay.Fate): when they run out, update_animobj's toast_animobj takes it off the
/// map (EFFECT.C, rem_anim_from_map) or, for a class without the remove flag, leaves it standing
/// on its picture. Only a save made while such an effect ran brings one in - a blow's blood
/// (put_effect, length 2) saved within a moment (per user in the original, 2026-10-17: it plays
/// once after loading and goes; ours looped it for ever).
///
/// ON THE GAME'S CLOCK (cleanup plan 2, phase E step E1d, 2026-12-04; the engine's scaled time until then): it ends when
/// the session clock's running ticks (UWSessionClock.RunTicks - the frames' time, none while held or in a conversation)
/// have passed its length. THE END IS THE SESSION'S STEP (UWGameSession.StepAnimationExpiry over its Expiries, phase E
/// step E4-7, 2026-12-07): the level's list and the world are the step's, the picture stops or goes here. A session that
/// changed under it ends it at once.
/// </summary>
public class UWAnimationExpiry : MonoBehaviour, IUWTickLoop
{
    private UWLevelLoader mOLevelLoader;

    private UWObject mOObject;

    private bool mbGoes;

    /// <summary>The session the animation was put on (its Expiries hold it).</summary>
    private UWGameSession mOSession;

    public void Initialise(UWLevelLoader pOLevelLoader, UWObject pOObject, int piPitTicks, bool pbGoes)
    {
        mOLevelLoader = pOLevelLoader;
        mOObject = pOObject;
        mOSession = UWGameSession.Current;
        mbGoes = pbGoes;
        mOSession.Expiries.Add(pOObject, mOSession.Clock.RunTicks, piPitTicks, pbGoes);
    }

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.AnimationExpiry);
    }

    /// <summary>The animations' stage of the game tick (phase E step E4-11): the session ends the ones due (E4-7c).</summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        return true;
    }

    /// <summary>This picture after the session's step: stopped, or gone with its object.</summary>
    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
        UWGameSession lOSession = UWGameSession.Current;

        // A session that changed under it ends it at once.
        if (mOSession != lOSession)
        {
            enabled = false;
            fEndHere();

            return;
        }

        if (lOSession.Expiries.IsPending(mOObject))
            return;

        enabled = false;

        // The level's animation list and the world are the session step's; the picture stops, or goes when the world had
        // no object to take.
        if (!mbGoes)
        {
            fStopPicture();

            return;
        }

        if (!lOSession.Expiries.Removed.Contains(mOObject))
            fForgetPicture();
    }

    private void fStopPicture()
    {
        UWAnimatedBillboard lOAnimated = GetComponent<UWAnimatedBillboard>();

        if (lOAnimated != null)
            lOAnimated.enabled = false;
    }

    /// <summary>The picture of an object the world did not hold (UWDebris.Remove's other way).</summary>
    private void fForgetPicture()
    {
        UWEntityInfo lOEntity = GetComponent<UWEntityInfo>();

        if (mOLevelLoader == null || mOObject == null || lOEntity == null)
            return;

        mOLevelLoader.ForgetObjectData(mOObject);
        Destroy(lOEntity.gameObject);
    }

    /// <summary>The whole end without the session's list: its session is gone.</summary>
    private void fEndHere()
    {
        if (!mbGoes)
        {
            fStopPicture();

            if (mOLevelLoader != null && mOLevelLoader.CurrentLevel != null)
                mOLevelLoader.CurrentLevel.Animations.Remove(mOObject);

            return;
        }

        UWDebris.Remove(mOLevelLoader, GetComponent<UWEntityInfo>(), mOObject);
    }
}
