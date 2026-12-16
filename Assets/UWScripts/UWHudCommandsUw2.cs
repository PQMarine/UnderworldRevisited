using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;
using CommandEnum = UWSessionControllerUw2.CommandEnum;

/// <summary>
/// THE SECOND GAME'S COMMAND BAR on the classic screen (cleanup plan 2 phase F step F-e3: out of UWGameScreenUw2, the
/// code as it was; UW1's UWHudCommands): the bar plain (OPTB.GR 0) or open for the options (OPTBTNS.GR), and the chosen
/// command's icon of the lit bar (OPTB.GR 1) over it. The choice itself (keys and clicks, fChooseCommand) stays the
/// screen's input.
/// </summary>
internal sealed class UWHudCommandsUw2
{
    internal UWHudCommandsUw2(UWGameScreenUw2 pOScreen)
    {
        mOScreen = pOScreen;
    }

    private readonly UWGameScreenUw2 mOScreen;

    private Image mOIconLit;

    private Sprite[] mOLitIcons;

    private CommandEnum meShownCommand = CommandEnum.None;

    private Image mOCommandBar;

    private Sprite mOBarPlain;

    private Sprite mOBarOpen;

    /// <summary>The bar plain (OPTB.GR 0) and one icon's rectangle of the lit bar (OPTB.GR 1) over it
    /// for the chosen command.</summary>
    internal void Build()
    {
        Sprite lOPlain = UWGameScreenUw2.WholeSprite(mOScreen.Picture(UWTexture.TextureTypes.OPTB, 0, false));

        mOCommandBar = mOScreen.FrameImage("CommandBar", UWClassicLayoutUw2.Commands.Left, UWClassicLayoutUw2.Commands.Top, UWGameScreenUw2.SpriteWidth(lOPlain), UWGameScreenUw2.SpriteHeight(lOPlain), lOPlain);
        mOBarPlain = lOPlain;
        mOBarOpen = UWGameScreenUw2.WholeSprite(mOScreen.Picture(UWTexture.TextureTypes.OPTBTNS, UWClassicLayoutUw2.Options.OpenBarPicture, false));

        Texture2D lOLit = mOScreen.Picture(UWTexture.TextureTypes.OPTB, 1, false);

        mOLitIcons = new Sprite[(int)CommandEnum.Options + 1];

        for (int liIcon = 0; lOLit != null && liIcon < mOLitIcons.Length; liIcon++)
        {
            RectInt lORect = fIconRect(liIcon, lOLit.width, lOLit.height);

            mOLitIcons[liIcon] = lORect.width > 0 && lORect.height > 0 ? UWGameScreenUw2.PartSprite(lOLit, lORect.x, lORect.y, lORect.width, lORect.height) : null;
        }

        mOIconLit = mOScreen.FrameImage("CommandLit", 0f, 0f, 1f, 1f, null);
        mOIconLit.enabled = false;
    }

    /// <summary>An icon's rectangle in the bar's picture (top down): 26 x 15, the last column and row
    /// one pixel short where the 77 x 29 picture ends (new_IconSelect's urectangle).</summary>
    private static RectInt fIconRect(int piIcon, int piWidth, int piHeight)
    {
        int liX = (piIcon % 3) * UWClassicLayoutUw2.Commands.IconWidth;
        int liY = (piIcon / 3) * UWClassicLayoutUw2.Commands.IconHeight;

        return new RectInt(liX, liY, Mathf.Min(UWClassicLayoutUw2.Commands.IconWidth, piWidth - liX),
            Mathf.Min(UWClassicLayoutUw2.Commands.IconHeight, piHeight - liY));
    }

    /// <summary>new_IconSelect: the chosen command's icon lit over the bar, once it changed; not while the options panel
    /// is open (its bar is the open one).</summary>
    internal void Update(bool pbOptionsOpen)
    {
        if (pbOptionsOpen || meShownCommand == UWSessionControllerUw2.Current.Command || mOIconLit == null || mOLitIcons == null)
            return;

        meShownCommand = UWSessionControllerUw2.Current.Command;

        int liIcon = (int)UWSessionControllerUw2.Current.Command;

        if (liIcon < 0 || liIcon >= mOLitIcons.Length || mOLitIcons[liIcon] == null)
        {
            mOIconLit.enabled = false;

            return;
        }

        UWGameScreenUw2.Place(mOIconLit, mOLitIcons[liIcon], UWClassicLayoutUw2.Commands.Left + ((liIcon % 3) * UWClassicLayoutUw2.Commands.IconWidth),
            UWClassicLayoutUw2.Commands.Top + ((liIcon / 3) * UWClassicLayoutUw2.Commands.IconHeight));
    }

    /// <summary>The options panel opens: the open bar, no icon lit.</summary>
    internal void ShowOptionsOpen()
    {
        if (mOCommandBar != null && mOBarOpen != null)
            mOCommandBar.sprite = mOBarOpen;

        if (mOIconLit != null)
            mOIconLit.enabled = false;
    }

    /// <summary>The options panel closes: the bar plain again, the chosen command lit on the next Update.</summary>
    internal void ShowOptionsClosed()
    {
        if (mOCommandBar != null)
            mOCommandBar.sprite = mOBarPlain;

        // Update lights the chosen command again.
        meShownCommand = CommandEnum.None;
    }
}
