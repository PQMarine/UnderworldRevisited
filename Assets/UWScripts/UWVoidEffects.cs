using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// The effects of the Ethereal Void on level 9 (per user, 2026-09-13: "Do the effects
/// on level 9"), as the picture shows them: the rule, its ticks, its odds, its order of draws and
/// the drain are the session's Void step (UWGameSession.StepVoid, phase E step E4-6, 2026-12-06;
/// UWVoidRules since cleanup step 4.5); this calls it from its old slot and shows each effect it
/// raises (VoidEffectDue): the flash, the quake, the compass.
///
/// THE COMPASS does not follow the view direction on level 9 (reference playerdatloop: UpdateCompass
/// only outside level 9). It stays where it was on entering and only jumps
/// on an effect.
/// </summary>
public class UWVoidEffects : MonoBehaviour, IUWTickLoop
{
    private UWGameUI mOGameUi;

    /// <summary>The session whose VoidEffectDue this listens to.</summary>
    private UWGameSession mOListening;

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.Void);
    }

    /// <summary>The Void's stage of the game tick (phase E step E4-11): this listens to the session's effects; the session
    /// runs the Void's step (E4-6).</summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (mOListening != lOSession)
        {
            if (mOListening != null)
                mOListening.VoidEffectDue -= fApplyEffects;

            mOListening = lOSession;
            lOSession.VoidEffectDue += fApplyEffects;
        }

        if (mOGameUi == null)
            mOGameUi = UWScene.GameUi;

        return true;
    }

    /// <summary>In the Void the compass stands still.</summary>
    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbInVoid)
    {
        if (mOGameUi != null)
            mOGameUi.Compass.FreezeCompass(pbInVoid);
    }

    private void OnDestroy()
    {
        if (mOListening != null)
            mOListening.VoidEffectDue -= fApplyEffects;

        mOListening = null;
    }

    /// <summary>The session's VoidEffectDue: the flash, the quake and the compass (the drain is the step's).</summary>
    private void fApplyEffects(UWVoidRules.Effect pOEffect)
    {
        if (mOGameUi == null)
            return;

        mOGameUi.Pictures.FlashWindowColour(UWVoidRules.FlashColour, UWVoidRules.FlashSeconds);

        if (pOEffect.QuakeTicks > 0)
        {
            UWScreenShake lOShake = UWScreenShake.Ensure();

            if (lOShake != null)
                lOShake.Shake(UWScreenShake.LargeChannel, pOEffect.QuakeTicks);
        }

        mOGameUi.Compass.SetFrozenCompassStep(pOEffect.CompassStep);
    }
}
