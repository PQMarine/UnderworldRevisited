using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S FLASKS on the classic screen (cleanup plan 2 phase F step F-e4: out of UWGameScreenUw2, the code as
/// it was; UW1's flasks are drawn by UWClassicHud itself): the two flasks, each one picture composed in the core
/// (UWFlasksUw2.Compose with the backdrop kept, D72) and cached by its key, following the session's shared gauge
/// (UWFlaskGauge). A click on a flask (fSayFlask) stays the screen's input.
/// </summary>
internal sealed class UWHudFlasksUw2
{
    internal UWHudFlasksUw2(UWGameScreenUw2 pOScreen)
    {
        mOScreen = pOScreen;
    }

    private readonly UWGameScreenUw2 mOScreen;

    private static readonly UWSessionControllerUw2 msOSession = UWSessionControllerUw2.Current;

    /// <summary>The two flasks, each one picture (UWFlasksUw2.Compose with the backdrop kept, F-c4).</summary>
    private Image[] mOFlasks;

    /// <summary>The flasks' places, empty (and hidden) until a character shows.</summary>
    internal void Build()
    {
        mOFlasks = new Image[2];

        for (int liFlask = 0; liFlask < 2; liFlask++)
        {
            int liLeft = liFlask == 0 ? UWClassicLayoutUw2.Flasks.HealthLeft : UWClassicLayoutUw2.Flasks.ManaLeft;
            Sprite lOEmpty = UWGameScreenUw2.WholeSprite(mOScreen.Picture(UWTexture.TextureTypes.FLASKS, UWClassicLayoutUw2.Flasks.Empty, false));

            mOFlasks[liFlask] = mOScreen.FrameImage("Flask" + liFlask, liLeft, UWClassicLayoutUw2.Flasks.Top, UWGameScreenUw2.SpriteWidth(lOEmpty),
                UWGameScreenUw2.SpriteHeight(lOEmpty), null);
            mOFlasks[liFlask].enabled = false;
        }
    }

    /// <summary>What the flasks show, to see when it moved.</summary>
    private long mlFlasksShown = -1;

    /// <summary>The flasks follow the record (per user, 2026-11-02: drawn when a character came on screen only, they
    /// stayed full and red through blows and poison in the classic scheme; the modern HUD reads them every frame). THE
    /// SHARED GAUGE (UWFlaskGauge, 2026-11-25, UW2 beta gate 220.7, per user: the flasks did not bubble, and one path for
    /// both games): the shown levels step and the bubbles run on the original's slow update, as in the first game; the
    /// modern scheme reads the same gauge (FlaskGauge).</summary>
    internal void Follow()
    {
        // The session's tick stepped the gauge (UWGameSession.StepFlasks, cleanup plan 2 G-f4c-2; here on the engine's frame
        // time until then).
        UWPlayerFile lOPlayer = msOSession.Player;
        bool lbMoved = lOPlayer != null && UWSessionPlayer.Current != null && UWSessionPlayer.Current.FlasksMoved;

        if (lbMoved || fFlaskState() != mlFlasksShown)
            Show();
    }

    private long fFlaskState()
    {
        UWPlayerFile lOPlayer = msOSession.Player;

        if (lOPlayer == null)
            return 0;

        return UWPlayerRecordUw2.Vitality(lOPlayer) | ((long)UWPlayerRecordUw2.MaxVitality(lOPlayer) << 8) | ((long)UWPlayerRecordUw2.Mana(lOPlayer) << 16)
            | ((long)UWPlayerRecordUw2.MaxMana(lOPlayer) << 24) | ((UWPlayerRecordUw2.IsPoisoned(lOPlayer) ? 1L : 0L) << 32)
            | ((UWUserSettings.MarkPoison ? 1L : 0L) << 33);
    }

    internal void Show()
    {
        UWPlayerFile lOPlayer = msOSession.Player;

        mlFlasksShown = fFlaskState();

        if (lOPlayer != null && msOSession.FlaskGauge.ShownHealthLevel < 0)
            msOSession.FlaskGauge.Advance(0f, UWPlayerRecordUw2.Vitality(lOPlayer), UWPlayerRecordUw2.MaxVitality(lOPlayer),
                UWPlayerRecordUw2.Mana(lOPlayer), UWPlayerRecordUw2.MaxMana(lOPlayer), false);

        fShowFlask(0, lOPlayer != null ? msOSession.FlaskGauge.ShownHealthLevel : 0, lOPlayer != null ? msOSession.FlaskGauge.HealthBubbleFrame : -1,
            lOPlayer != null && UWPlayerRecordUw2.IsPoisoned(lOPlayer) ? UWClassicLayoutUw2.Flasks.PoisonFirst : UWClassicLayoutUw2.Flasks.HealthFirst);
        fShowFlask(1, lOPlayer != null ? msOSession.FlaskGauge.ShownManaLevel : 0, lOPlayer != null ? msOSession.FlaskGauge.ManaBubbleFrame : -1,
            UWClassicLayoutUw2.Flasks.ManaFirst);
    }

    /// <summary>A flask at its twelfths (set_flask): the empty flask, then a slice for each twelfth filled; over the
    /// topmost the bubble picture piBubble (adjust_flasks, -1 none) with the glass's rows over it - one picture, composed
    /// in the core (UWFlasksUw2.Compose with the backdrop kept, D72; until F-c4 a picture per layer here, which
    /// FlaskComposePin compares with it). The hatch while poisoned is the colour help's switch (UWUserSettings.MarkPoison).</summary>
    private void fShowFlask(int piFlask, int piLevel, int piBubble, int piFirst)
    {
        int liLeft = piFlask == 0 ? UWClassicLayoutUw2.Flasks.HealthLeft : UWClassicLayoutUw2.Flasks.ManaLeft;
        bool lbHatch = piFirst == UWClassicLayoutUw2.Flasks.PoisonFirst && UWUserSettings.MarkPoison;
        Sprite lOFlask = msOSession.Player != null ? fComposedFlask(piFirst, Mathf.Clamp(piLevel, 0, UWClassicLayoutUw2.Flasks.Levels), lbHatch, piBubble) : null;

        UWGameScreenUw2.Place(mOFlasks[piFlask], lOFlask, liLeft, UWClassicLayoutUw2.Flasks.Top);
    }

    /// <summary>Each composed flask once, by its key: the first slice, the level, the hatch and the bubble frame.</summary>
    private readonly Dictionary<int, Sprite> mOFlaskPictures = new Dictionary<int, Sprite>();

    private Sprite fComposedFlask(int piFirst, int piLevel, bool pbHatch, int piBubble)
    {
        int liBubble = piBubble > 0 && piLevel > 0 ? piBubble : 0;
        int liKey = (piFirst << 16) | (piLevel << 8) | (liBubble << 1) | (pbHatch ? 1 : 0);

        if (!mOFlaskPictures.TryGetValue(liKey, out Sprite lOSprite))
        {
            UWTexture lOPicture = mOScreen.Data.Textures != null ? UWFlasksUw2.Compose(mOScreen.Data.Textures, piFirst, piLevel, pbHatch, liBubble > 0 ? liBubble : -1, true) : null;

            lOSprite = lOPicture != null ? UWGameScreenUw2.WholeSprite(mOScreen.PictureOf(lOPicture, false, "UW2 flask " + liKey.ToString("X"))) : null;
            mOFlaskPictures[liKey] = lOSprite;
        }

        return lOSprite;
    }
}
