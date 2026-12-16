using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S OPTIONS PANEL on the classic screen, ITS DRAWING (cleanup plan 2 phase F step F-e7: out of
/// UWGameScreenUw2, the code as it was; UW1's UWHudOptions): the group's picture, the sound page's title, the message row
/// and the lit button, cut from OPTBTNS.GR and kept once made, as the model (UWOptionsPanelUw2) has them. The panel's
/// opening and closing, its presses, keys, the save list and the typed description stay the screen's.
/// </summary>
internal sealed class UWHudOptionsUw2
{
    internal UWHudOptionsUw2(UWGameScreenUw2 pOScreen)
    {
        mOScreen = pOScreen;
    }

    private readonly UWGameScreenUw2 mOScreen;

    private RectTransform mOOptionsGroup;

    private Image mOOptionsBase;

    private Image mOOptionsTitle;

    private Image mOOptionsMessage;

    private Image mOOptionsLit;

    /// <summary>OPTBTNS.GR's pictures by index, opaque, and the parts of them shown, by picture, row and width.</summary>
    private readonly Dictionary<int, Texture2D> mOOptionsPictures = new Dictionary<int, Texture2D>();

    private readonly Dictionary<int, Sprite> mOOptionsSprites = new Dictionary<int, Sprite>();

    /// <summary>The panel's images over the right panel, hidden until it opens: the group's picture, the
    /// sound page's title over button 1, the message row over button 0 and the lit button.</summary>
    internal void Build()
    {
        mOOptionsGroup = UWGameScreenUw2.CreateGroup(mOScreen.Frame, "Options", UWClassicLayoutUw2.Options.Left, UWClassicLayoutUw2.Options.Top,
            UWClassicLayoutUw2.Options.Width, UWClassicLayoutUw2.Options.Height);
        mOOptionsBase = UWGameScreenUw2.ImageIn(mOOptionsGroup, "Group", 0f, 0f, 1f, 1f, null);
        mOOptionsTitle = UWGameScreenUw2.ImageIn(mOOptionsGroup, "SoundTitle", 0f, 0f, 1f, 1f, null);
        mOOptionsMessage = UWGameScreenUw2.ImageIn(mOOptionsGroup, "Message", 0f, 0f, 1f, 1f, null);
        mOOptionsLit = UWGameScreenUw2.ImageIn(mOOptionsGroup, "Lit", 0f, 0f, 1f, 1f, null);
        mOOptionsGroup.gameObject.SetActive(false);
    }

    /// <summary>Rows piTop to piTop + piHeight - 1 of an OPTBTNS.GR picture, its first piWidth columns.</summary>
    private Sprite fOptionsSprite(int piPicture, int piTop, int piWidth, int piHeight)
    {
        int liKey = (piPicture << 20) | (piTop << 10) | piWidth;

        if (mOOptionsSprites.TryGetValue(liKey, out Sprite lOSprite))
            return lOSprite;

        if (!mOOptionsPictures.TryGetValue(piPicture, out Texture2D lOPicture))
        {
            lOPicture = mOScreen.Picture(UWTexture.TextureTypes.OPTBTNS, piPicture, false);
            mOOptionsPictures[piPicture] = lOPicture;
        }

        lOSprite = lOPicture != null && piTop + piHeight <= lOPicture.height && piWidth <= lOPicture.width
            ? UWGameScreenUw2.PartSprite(lOPicture, 0, piTop, piWidth, piHeight) : null;
        mOOptionsSprites[liKey] = lOSprite;

        return lOSprite;
    }

    /// <summary>Button b's first row in the group's picture and below the panel's top.</summary>
    private static int fButtonTop(int piButton)
    {
        return UWClassicLayoutUw2.Options.ButtonOffset + (piButton * UWClassicLayoutUw2.Options.ButtonStep);
    }

    /// <summary>The panel as the model has it: the group's unlit picture (install_buttongroup), on the sound
    /// page OPTBTNS.GR 14's title over button 1 (load_buttongroup_images), the message row over button 0
    /// (load_message) and the lit button from the group's lit picture (draw_button), from the screen's model.</summary>
    internal void Show(UWOptionsPanelUw2 pOOptions)
    {
        int liGroup = (int)pOOptions.Group;
        int liMessagePicture = UWClassicLayoutUw2.Options.MessagePictures[liGroup];
        int liLit = pOOptions.Highlight;

        UWGameScreenUw2.Place(mOOptionsBase, fOptionsSprite(UWClassicLayoutUw2.Options.FirstUnlitPicture + liGroup, 0,
            UWClassicLayoutUw2.Options.Width, UWClassicLayoutUw2.Options.Height), 0f, 0f);
        UWGameScreenUw2.Place(mOOptionsTitle, pOOptions.Group == UWOptionsPanelUw2.GroupEnum.MusicSound && pOOptions.SoundPage
            ? fOptionsSprite(UWClassicLayoutUw2.Options.SoundTitlePicture, UWClassicLayoutUw2.Options.SoundTitleRow,
                UWClassicLayoutUw2.Options.ButtonWidth, UWClassicLayoutUw2.Options.ButtonHeight) : null,
            0f, fButtonTop(UWClassicLayoutUw2.Options.SoundTitleButton));
        UWGameScreenUw2.Place(mOOptionsMessage, pOOptions.MessageRow != UWOptionsPanelUw2.None && liMessagePicture >= 0
            ? fOptionsSprite(liMessagePicture, pOOptions.MessageRow * UWClassicLayoutUw2.Options.MessageStep,
                UWClassicLayoutUw2.Options.ButtonWidth, UWClassicLayoutUw2.Options.ButtonHeight) : null,
            0f, fButtonTop(0));
        UWGameScreenUw2.Place(mOOptionsLit, liLit != UWOptionsPanelUw2.None
            ? fOptionsSprite(UWClassicLayoutUw2.Options.FirstLitPicture + liGroup, fButtonTop(liLit),
                UWClassicLayoutUw2.Options.ButtonWidth, UWClassicLayoutUw2.Options.ButtonHeight) : null,
            0f, fButtonTop(liLit));
    }

    /// <summary>The panel shown or hidden as it opens and closes.</summary>
    internal void SetShown(bool pbShown)
    {
        mOOptionsGroup.gameObject.SetActive(pbShown);
    }
}
