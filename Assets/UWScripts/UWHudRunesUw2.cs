using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S RUNES on the classic screen (cleanup plan 2 phase F step F-e6: out of UWGameScreenUw2, the code as
/// it was; UW1's UWHudRunes): the rune page with the runes in the bag, the shelf's three places and the active spells'
/// three, drawn from the session (the shelf is UWSessionControllerUw2's, F-c2). The page's place in the panel's slide,
/// the clicks on the page, the shelf and the spells (fClickRunes, fClickActiveSpell) stay the screen's.
/// </summary>
internal sealed class UWHudRunesUw2
{
    internal UWHudRunesUw2(UWGameScreenUw2 pOScreen)
    {
        mOScreen = pOScreen;
    }

    private readonly UWGameScreenUw2 mOScreen;

    private static readonly UWSessionControllerUw2 msOSession = UWSessionControllerUw2.Current;

    private RectTransform mORunesPage;

    private Image[] mORuneImages;

    private Image[] mOShelfImages;

    private Image[] mOSpellImages;

    /// <summary>The rune page (PANELS.GR 1 and the 24 runes' places), the shelf's three places and the
    /// active spells' three on the frame; the page comes back for the panel's slide.</summary>
    internal RectTransform Build(RectTransform pOWindow)
    {
        mORunesPage = UWGameScreenUw2.CreateGroup(pOWindow, "RunesPage", -UWClassicLayoutUw2.Panel.Left, -UWClassicLayoutUw2.Panel.Top,
            UWUiFit.FrameWidthUnits, UWUiFit.FrameHeight);
        mORunesPage.gameObject.SetActive(false);

        Sprite lOPage = UWGameScreenUw2.WholeSprite(mOScreen.Picture(UWTexture.TextureTypes.PANELS, UWClassicLayoutUw2.Runes.PanelPage, false));

        UWGameScreenUw2.ImageIn(mORunesPage, "RunesPicture", UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, UWGameScreenUw2.SpriteWidth(lOPage), UWGameScreenUw2.SpriteHeight(lOPage), lOPage);
        mORuneImages = new Image[UWPlayerRecordUw2.RuneCount];

        for (int liRune = 0; liRune < mORuneImages.Length; liRune++)
        {
            Sprite lORune = mOScreen.CachedPicture(UWTexture.TextureTypes.OBJECTS, UWClassicLayoutUw2.Runes.FirstRunestone + liRune);

            mORuneImages[liRune] = UWGameScreenUw2.ImageIn(mORunesPage, "Rune" + liRune, UWClassicLayoutUw2.Runes.Left + ((liRune & 3) * UWClassicLayoutUw2.Runes.StepX),
                UWGameScreenUw2.Row(UWClassicLayoutUw2.Runes.TopY - ((liRune >> 2) * UWClassicLayoutUw2.Runes.StepY)), UWGameScreenUw2.SpriteWidth(lORune), UWGameScreenUw2.SpriteHeight(lORune), lORune);
            mORuneImages[liRune].enabled = false;
        }

        mOShelfImages = new Image[UWClassicLayoutUw2.Runes.ShelfX.Length];
        mOSpellImages = new Image[UWClassicLayoutUw2.Runes.SpellX.Length];

        for (int liAt = 0; liAt < mOShelfImages.Length; liAt++)
            mOShelfImages[liAt] = mOScreen.FrameImage("Shelf" + liAt, UWClassicLayoutUw2.Runes.ShelfX[liAt], UWGameScreenUw2.Row(UWClassicLayoutUw2.Runes.ShelfY), 1f, 1f, null);

        // Through the palette shader, so the palette rotation moves them as the original's (per user 2026-11-22: the
        // daylight icon stood still; UWIconPalette, as the first game's shelf).
        for (int liAt = 0; liAt < mOSpellImages.Length; liAt++)
        {
            mOSpellImages[liAt] = mOScreen.FrameImage("ActiveSpell" + liAt, UWClassicLayoutUw2.Runes.SpellX[liAt], UWGameScreenUw2.Row(UWClassicLayoutUw2.Runes.SpellY), 1f, 1f, null);
            UWIconPalette.Apply(mOSpellImages[liAt]);

            // Their top lies above the hollow, in the view's band: they move with the hollow (UWClassicWide).
            UWClassicWide.PlacedAs(mOSpellImages[liAt].rectTransform, UWClassicLayoutUw2.SpellHollow.Left, UWClassicLayoutUw2.SpellHollow.Top);
        }

        return mORunesPage;
    }

    /// <summary>The runes in the bag, the shelf and the active spells (RedispRune, set_runes,
    /// active_spells).</summary>
    internal void Show()
    {
        UWPlayerFile lOPlayer = msOSession.Player;

        for (int liRune = 0; liRune < mORuneImages.Length; liRune++)
            mORuneImages[liRune].enabled = lOPlayer != null && UWPlayerRecord.HasRune(lOPlayer, liRune) && mORuneImages[liRune].sprite != null;

        for (int liAt = 0; liAt < mOShelfImages.Length; liAt++)
        {
            int liRune = lOPlayer != null ? msOSession.ShelfRune(liAt) : UWPlayerRecordUw2.NoRune;

            UWGameScreenUw2.Place(mOShelfImages[liAt], liRune < UWPlayerRecordUw2.RuneCount
                ? mOScreen.CachedPicture(UWTexture.TextureTypes.OBJECTS, UWClassicLayoutUw2.Runes.FirstRunestone + liRune) : null,
                UWClassicLayoutUw2.Runes.ShelfX[liAt], UWGameScreenUw2.Row(UWClassicLayoutUw2.Runes.ShelfY));
        }

        // parse_aspells: the class's first picture plus the subclass, for as many as are active.
        for (int liAt = 0; liAt < mOSpellImages.Length; liAt++)
        {
            int liPicture = UWClassicLayoutUw2.Runes.NoSpellPicture;

            if (lOPlayer != null && liAt < UWPlayerRecordUw2.ActiveSpellCount(lOPlayer))
            {
                int liWord = UWPlayerRecordUw2.ActiveSpell(lOPlayer, liAt);

                // In a byte, as parse_aspells adds it: the motion class's 0xFF plus the subclass wraps to 0 to 5.
                liPicture = (UWClassicLayoutUw2.Runes.SpellClassFirst[liWord & 0xF] + ((liWord & 0xF0) >> 4)) & 0xFF;
            }

            UWGameScreenUw2.Place(mOSpellImages[liAt], liPicture < UWClassicLayoutUw2.Runes.NoSpellPicture ? fSpellIcon(liPicture) : null,
                UWClassicLayoutUw2.Runes.SpellX[liAt], UWGameScreenUw2.Row(UWClassicLayoutUw2.Runes.SpellY));
        }
    }

    /// <summary>The active spells' pictures for the palette shader (SPELLS.GR, index 0 clear), made once each.</summary>
    private readonly Dictionary<int, Sprite> mOSpellIcons = new Dictionary<int, Sprite>();

    private Sprite fSpellIcon(int piIndex)
    {
        if (!mOSpellIcons.TryGetValue(piIndex, out Sprite lOSprite))
        {
            UWTexture lOPicture = mOScreen.Data.Textures != null ? mOScreen.Data.Textures.GetTextureByType(UWTexture.TextureTypes.SPELLS, piIndex) : null;

            lOSprite = lOPicture != null && lOPicture.Width > 0 && lOPicture.Height > 0
                ? UWGameScreenUw2.WholeSprite(mOScreen.Own(UWTextureFactory.Upload(UWUploadPixels.IconIndicesZeroClear(lOPicture), lOPicture.Width, lOPicture.Height,
                    FilterMode.Point, TextureWrapMode.Clamp, "UW2 spell icon " + piIndex, true)))
                : null;
            mOSpellIcons[piIndex] = lOSprite;
        }

        return lOSprite;
    }
}
