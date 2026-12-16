using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S INVENTORY PAGE on the classic screen (cleanup plan 2 phase F step F-e5: out of UWGameScreenUw2, the
/// code as it was; UW1's UWHudInventory): the page's picture, the paperdoll's body and armour, the displays with their
/// objects and counts, the open bag with its arrows and the weight left, drawn from the session's model. The panel's
/// window, its pages and their slide, the presses on the page (fClickInventory, fFollowInventoryPress) and the word that
/// the model changed stay the screen's.
/// </summary>
internal sealed class UWHudInventoryUw2
{
    internal UWHudInventoryUw2(UWGameScreenUw2 pOScreen)
    {
        mOScreen = pOScreen;
    }

    private readonly UWGameScreenUw2 mOScreen;

    private static readonly UWSessionControllerUw2 msOSession = UWSessionControllerUw2.Current;

    private Image mOPanel;

    private Image mOBody;

    private Image[] mODisplays;

    private RawImage[] mOCounts;

    private RawImage mOWeight;

    // The open bag (step 3 part C).
    private Image mOBagBack;

    private Image mOOpenBag;

    private Image mOUpArrow;

    private Image mODownArrow;

    /// <summary>The page's places on its group (the panel's inventory page, its picture pOPicture): the picture, the body,
    /// the open bag's back, the displays (the armour in DisplayInvSpecial's order), the open bag and its arrows, the
    /// counts and the weight left - empty until a character shows.</summary>
    internal void Build(RectTransform pOPage, Sprite pOPicture)
    {
        mOPanel = UWGameScreenUw2.ImageIn(pOPage, "PanelPage", UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, UWGameScreenUw2.SpriteWidth(pOPicture), UWGameScreenUw2.SpriteHeight(pOPicture), pOPicture);
        mOBody = UWGameScreenUw2.ImageIn(pOPage, "Body", fDisplayLeft(0), fDisplayTop(0), 1f, 1f, null);

        Sprite lOBagBack = UWGameScreenUw2.WholeSprite(mOScreen.Picture(UWTexture.TextureTypes.INV, UWClassicLayoutUw2.Inventory.OpenBagBackPicture, false));

        mOBagBack = UWGameScreenUw2.ImageIn(pOPage, "OpenBagBack", UWClassicLayoutUw2.Inventory.OpenBagBackLeft, UWClassicLayoutUw2.Inventory.OpenBagBackTop,
            UWGameScreenUw2.SpriteWidth(lOBagBack), UWGameScreenUw2.SpriteHeight(lOBagBack), lOBagBack);
        mOBagBack.enabled = false;

        mODisplays = new Image[UWClassicLayoutUw2.Inventory.LastItemDisplay + 1];
        mOCounts = new RawImage[mODisplays.Length];

        for (int liDisplay = 1; liDisplay < mODisplays.Length; liDisplay++)
            mODisplays[liDisplay] = UWGameScreenUw2.ImageIn(pOPage, "Display" + liDisplay, fDisplayLeft(liDisplay), fDisplayTop(liDisplay), 1f, 1f, null);

        // THE ARMOUR IN DisplayInvSpecial's ORDER (ArmorSlots 1, 3, 5, 4, 2; UW2 beta gate 220.1, 2026-11-25, the user's
        // throne room pair: the leather vest lay over the mail cowl's hem, in the original the cowl hangs over the vest):
        // the helmet last. Until then the displays lay in their numbers' order, the helmet under the chest.
        int liFirstArmour = mODisplays[1].transform.GetSiblingIndex();

        for (int liAt = 0; liAt < UWClassicLayoutUw2.Inventory.ArmourDisplays.Length; liAt++)
            mODisplays[UWClassicLayoutUw2.Inventory.ArmourDisplays[liAt]].transform.SetSiblingIndex(liFirstArmour + liAt);

        mOOpenBag = UWGameScreenUw2.ImageIn(pOPage, "OpenBag", fDisplayLeft(UWClassicLayoutUw2.Inventory.OpenBagDisplay),
            fDisplayTop(UWClassicLayoutUw2.Inventory.OpenBagDisplay), 1f, 1f, null);
        mOUpArrow = UWGameScreenUw2.ImageIn(pOPage, "UpArrow", fDisplayLeft(UWClassicLayoutUw2.Inventory.UpArrowDisplay),
            fDisplayTop(UWClassicLayoutUw2.Inventory.UpArrowDisplay), 1f, 1f, null);
        mODownArrow = UWGameScreenUw2.ImageIn(pOPage, "DownArrow", fDisplayLeft(UWClassicLayoutUw2.Inventory.DownArrowDisplay),
            fDisplayTop(UWClassicLayoutUw2.Inventory.DownArrowDisplay), 1f, 1f, null);

        for (int liDisplay = UWClassicLayoutUw2.Inventory.FirstItemDisplay; liDisplay < mODisplays.Length; liDisplay++)
            mOCounts[liDisplay] = mOScreen.TextImage(pOPage, "Count" + liDisplay, fDisplayLeft(liDisplay) + 3, fDisplayTop(liDisplay) + 1);

        mOWeight = mOScreen.TextImage(pOPage, "WeightLeft", UWClassicLayoutUw2.Inventory.WeightCentreX, UWClassicLayoutUw2.Inventory.WeightTop);
    }

    /// <summary>The character of the session onto the page: the picture, then the body (BODIES.GR, female * 5 + body;
    /// load_inventory_pix).</summary>
    internal void ShowCharacter(UWPlayerFile pOPlayer)
    {
        mOPanel.enabled = mOPanel.sprite != null;

        // The paperdoll: BODIES.GR female * 5 + body (load_inventory_pix), then the armour.
        Sprite lOBody = pOPlayer != null
            ? mOScreen.CachedPicture(UWTexture.TextureTypes.BODIES, (UWPlayerRecordUw2.IsFemale(pOPlayer) ? 5 : 0) + UWPlayerRecordUw2.Body(pOPlayer))
            : null;

        UWGameScreenUw2.Place(mOBody, lOBody, fDisplayLeft(0), fDisplayTop(0));
    }

    private static float fDisplayLeft(int piDisplay) => UWClassicLayoutUw2.Inventory.PictureX[piDisplay];

    /// <summary>A display's top row: its y counted up turned around.</summary>
    private static float fDisplayTop(int piDisplay) => UWUiFit.FrameHeight - 1 - UWClassicLayoutUw2.Inventory.PictureY[piDisplay];

    /// <summary>The object a display shows: DisplayToSlot's Inventory[] place in the model - the eleven of
    /// the paperdoll in the save's order, then the backpack's eight, or the open bag's contents from its
    /// first shown (Inventory[20] to [27]); display 20 the open bag itself.</summary>
    internal UWObject DisplayItem(int piDisplay)
    {
        if (msOSession.Inventory == null || piDisplay < 1)
            return null;

        if (piDisplay == UWClassicLayoutUw2.Inventory.OpenBagDisplay)
            return msOSession.Inventory.OpenContainer;

        if (piDisplay >= UWClassicLayoutUw2.Inventory.DisplayToSlot.Length)
            return null;

        int liSlot = UWClassicLayoutUw2.Inventory.DisplayToSlot[piDisplay];

        if (liSlot < UWInventoryWorkspace.EquipmentSlotCount)
            return msOSession.Inventory.EquipSlots[(int)UWInventoryModel.FromSavegameSlot(liSlot)];

        int liPack = liSlot - UWInventoryWorkspace.EquipmentSlotCount;

        if (msOSession.Inventory.OpenContainer != null)
            return msOSession.Inventory.GetContainerItem(liPack);

        return liPack < msOSession.Inventory.Backpack.Length ? msOSession.Inventory.Backpack[liPack] : null;
    }

    /// <summary>The paperdoll's armour, the objects with their counts and the weight left, from the model
    /// (DisplayInvSpecial, displayInventoryArray, displayEnc).</summary>
    internal void Show()
    {
        UWPlayerFile lOPlayer = msOSession.Player;

        for (int liDisplay = 1; liDisplay < mODisplays.Length; liDisplay++)
        {
            UWObject lOItem = DisplayItem(liDisplay);
            Sprite lOPicture = null;

            if (lOItem != null && liDisplay < UWClassicLayoutUw2.Inventory.FirstItemDisplay)
            {
                // DisplayInvSpecial: the type and the condition, condition 3 above type 14.
                int liType = lOItem.ID & 0x1F;
                int liCondition = liType > UWClassicLayoutUw2.Inventory.LastConditionedType ? 3 : lOItem.Quality >> 4;

                lOPicture = mOScreen.CachedPicture(UWPlayerRecordUw2.IsFemale(lOPlayer) ? UWTexture.TextureTypes.ARMOR_F : UWTexture.TextureTypes.ARMOR_M,
                    liType + (liCondition * UWClassicLayoutUw2.Inventory.ArmourPicturesPerCondition));
            }
            else if (lOItem != null)
            {
                lOPicture = mOScreen.CachedPicture(UWTexture.TextureTypes.OBJECTS, lOItem.ID);
            }

            UWGameScreenUw2.Place(mODisplays[liDisplay], lOPicture, fDisplayLeft(liDisplay), fDisplayTop(liDisplay));

            if (mOCounts[liDisplay] != null)
            {
                int liCount = lOItem != null ? UWStackRules.Count(lOItem) : 1;

                mOScreen.SetText(mOCounts[liDisplay], UWFonts.FontType.Small, liCount > 1 ? liCount.ToString() : null,
                    UWClassicLayoutUw2.Inventory.CountColour, UWGameScreenUw2.AlignEnum.Left, fDisplayLeft(liDisplay) + 3);
            }
        }

        // The open bag: INV.GR 6 over the backpack's rows, the bag's open picture on display 20, the
        // arrows while there is more to show either way.
        UWObject lOOpen = msOSession.Inventory != null ? msOSession.Inventory.OpenContainer : null;
        Sprite lOOpenPicture = null;

        // The open item's picture (OpenTheBag: the even class turns odd; UWObjectAppearance.OpenContainerPicture).
        if (lOOpen != null)
            lOOpenPicture = mOScreen.CachedPicture(UWTexture.TextureTypes.OBJECTS, UWObjectIds.OpenPicture(lOOpen.ID));

        mOBagBack.enabled = lOOpen != null && mOBagBack.sprite != null;
        UWGameScreenUw2.Place(mOOpenBag, lOOpenPicture, fDisplayLeft(UWClassicLayoutUw2.Inventory.OpenBagDisplay), fDisplayTop(UWClassicLayoutUw2.Inventory.OpenBagDisplay));
        UWGameScreenUw2.Place(mOUpArrow, lOOpen != null && msOSession.Inventory.CanIncreaseContainerScrollOffset
                ? mOScreen.CachedPicture(UWTexture.TextureTypes.BUTTONS, UWClassicLayoutUw2.Inventory.UpArrowPicture) : null,
            fDisplayLeft(UWClassicLayoutUw2.Inventory.UpArrowDisplay), fDisplayTop(UWClassicLayoutUw2.Inventory.UpArrowDisplay));
        UWGameScreenUw2.Place(mODownArrow, lOOpen != null && msOSession.Inventory.CanDecreaseContainerScrollOffset
                ? mOScreen.CachedPicture(UWTexture.TextureTypes.BUTTONS, UWClassicLayoutUw2.Inventory.DownArrowPicture) : null,
            fDisplayLeft(UWClassicLayoutUw2.Inventory.DownArrowDisplay), fDisplayTop(UWClassicLayoutUw2.Inventory.DownArrowDisplay));

        // The weight left: the most the character carries less the model's running total.
        int liCarried = msOSession.Inventory != null && mOScreen.Data.CommonObjectProperties != null
            ? msOSession.Inventory.GetCarriedTenthStones(mOScreen.Data.CommonObjectProperties) : 0;

        mOScreen.SetText(mOWeight, UWFonts.FontType.Normal, lOPlayer != null ? ((UWPlayerRecord.MaxWeight(lOPlayer) - liCarried) / 10).ToString() : null,
            UWClassicLayoutUw2.Inventory.WeightColour, UWGameScreenUw2.AlignEnum.Centre, UWClassicLayoutUw2.Inventory.WeightCentreX);
    }
}
