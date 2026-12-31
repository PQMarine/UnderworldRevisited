using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S INVENTORY PAGE on the classic screen (UW1's counterpart is UWHudInventory): the page's picture, the
    /// paperdoll's body and armour, the displays with their objects and counts, the open bag with its arrows and the weight
    /// left, drawn from the session's model. The panel's window, its pages and their slide are UWHudPanelUw2's, the presses on
    /// the page UWInventoryClicksUw2's.
    /// </summary>
    internal sealed class UWHudInventoryUw2
    {
        internal UWHudInventoryUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private UWInventoryModel Inventory => _screen.Inventory;

        private Image _panel;

        private Image _body;

        private Image[] _displays;

        private RawImage[] _counts;

        private RawImage _weight;

        // The open bag.
        private Image _bagBack;

        private Image _openBag;

        private Image _upArrow;

        private Image _downArrow;

        /// <summary>The page's places on its group (the panel's inventory page, its picture picture): the picture, the body,
        /// the open bag's back, the displays (the armour in DisplayInvSpecial's order), the open bag and its arrows, the
        /// counts and the weight left - empty until a character shows.</summary>
        internal void Build(RectTransform page, Sprite picture)
        {
            _panel = UWHudKitUw2.ImageIn(page, "PanelPage", UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, UWHudKitUw2.SpriteWidth(picture), UWHudKitUw2.SpriteHeight(picture), picture);
            _body = UWHudKitUw2.ImageIn(page, "Body", DisplayLeft(0), DisplayTop(0), 1f, 1f, null);

            Sprite bagBack = UWHudKitUw2.WholeSprite(_screen.Pictures.Picture(UWTexture.TextureTypes.INV, UWClassicLayoutUw2.Inventory.OpenBagBackPicture, false));

            _bagBack = UWHudKitUw2.ImageIn(page, "OpenBagBack", UWClassicLayoutUw2.Inventory.OpenBagBackLeft, UWClassicLayoutUw2.Inventory.OpenBagBackTop,
                UWHudKitUw2.SpriteWidth(bagBack), UWHudKitUw2.SpriteHeight(bagBack), bagBack);
            _bagBack.enabled = false;

            _displays = new Image[UWClassicLayoutUw2.Inventory.LastItemDisplay + 1];
            _counts = new RawImage[_displays.Length];

            for (int display = 1; display < _displays.Length; display++)
                _displays[display] = UWHudKitUw2.ImageIn(page, "Display" + display, DisplayLeft(display), DisplayTop(display), 1f, 1f, null);

            // THE ARMOUR IN DisplayInvSpecial's ORDER (ArmorSlots 1, 3, 5, 4, 2): the helmet last. In the original the
            // mail cowl hangs over the leather vest, so the displays are not drawn in their numbers' order.
            int firstArmour = _displays[1].transform.GetSiblingIndex();

            for (int at = 0; at < UWClassicLayoutUw2.Inventory.ArmourDisplays.Length; at++)
                _displays[UWClassicLayoutUw2.Inventory.ArmourDisplays[at]].transform.SetSiblingIndex(firstArmour + at);

            _openBag = UWHudKitUw2.ImageIn(page, "OpenBag", DisplayLeft(UWClassicLayoutUw2.Inventory.OpenBagDisplay),
                DisplayTop(UWClassicLayoutUw2.Inventory.OpenBagDisplay), 1f, 1f, null);
            _upArrow = UWHudKitUw2.ImageIn(page, "UpArrow", DisplayLeft(UWClassicLayoutUw2.Inventory.UpArrowDisplay),
                DisplayTop(UWClassicLayoutUw2.Inventory.UpArrowDisplay), 1f, 1f, null);
            _downArrow = UWHudKitUw2.ImageIn(page, "DownArrow", DisplayLeft(UWClassicLayoutUw2.Inventory.DownArrowDisplay),
                DisplayTop(UWClassicLayoutUw2.Inventory.DownArrowDisplay), 1f, 1f, null);

            for (int display = UWClassicLayoutUw2.Inventory.FirstItemDisplay; display < _displays.Length; display++)
                _counts[display] = UWHudKitUw2.TextImage(page, "Count" + display, DisplayLeft(display) + 3, DisplayTop(display) + 1);

            _weight = UWHudKitUw2.TextImage(page, "WeightLeft", UWClassicLayoutUw2.Inventory.WeightCentreX, UWClassicLayoutUw2.Inventory.WeightTop);
        }

        /// <summary>The character of the session onto the page: the picture, then the body (BODIES.GR, female * 5 + body;
        /// load_inventory_pix).</summary>
        internal void ShowCharacter(UWPlayerRecordUw2 player)
        {
            _panel.enabled = _panel.sprite != null;

            // The paperdoll: BODIES.GR female * 5 + body (load_inventory_pix), then the armour.
            Sprite body = player != null
                ? _screen.Pictures.CachedPicture(UWTexture.TextureTypes.BODIES, (player.IsFemale ? 5 : 0) + player.Body)
                : null;

            UWHudKitUw2.Place(_body, body, DisplayLeft(0), DisplayTop(0));
        }

        private static float DisplayLeft(int display) => UWClassicLayoutUw2.Inventory.PictureX[display];

        /// <summary>A display's top row: its y counted up turned around.</summary>
        private static float DisplayTop(int display) => UWUiFit.FrameHeight - 1 - UWClassicLayoutUw2.Inventory.PictureY[display];

        /// <summary>The object a display shows: DisplayToSlot's Inventory[] place in the model - the eleven of
        /// the paperdoll in the save's order, then the backpack's eight, or the open bag's contents from its
        /// first shown (Inventory[20] to [27]); display 20 the open bag itself.</summary>
        internal UWObject DisplayItem(int display)
        {
            if (Inventory == null || display < 1)
                return null;

            if (display == UWClassicLayoutUw2.Inventory.OpenBagDisplay)
                return Inventory.OpenContainer;

            if (display >= UWClassicLayoutUw2.Inventory.DisplayToSlot.Length)
                return null;

            int slot = UWClassicLayoutUw2.Inventory.DisplayToSlot[display];

            if (slot < UWInventoryWorkspace.EquipmentSlotCount)
                return Inventory.EquipSlots[(int)UWInventoryModel.FromSavegameSlot(slot)];

            int pack = slot - UWInventoryWorkspace.EquipmentSlotCount;

            if (Inventory.OpenContainer != null)
                return Inventory.GetContainerItem(pack);

            return pack < Inventory.Backpack.Length ? Inventory.Backpack[pack] : null;
        }

        /// <summary>The paperdoll's armour, the objects with their counts and the weight left, from the model
        /// (DisplayInvSpecial, displayInventoryArray, displayEnc).</summary>
        internal void Show()
        {
            UWPlayerRecordUw2 player = _screen.Record;

            for (int display = 1; display < _displays.Length; display++)
            {
                UWObject item = DisplayItem(display);
                Sprite picture = null;

                if (item != null && display < UWClassicLayoutUw2.Inventory.FirstItemDisplay)
                {
                    // DisplayInvSpecial: the type and the condition, condition 3 above type 14.
                    int type = item.ID & 0x1F;
                    int condition = type > UWClassicLayoutUw2.Inventory.LastConditionedType ? 3 : item.Quality >> 4;

                    picture = _screen.Pictures.CachedPicture(player.IsFemale ? UWTexture.TextureTypes.ARMOR_F : UWTexture.TextureTypes.ARMOR_M,
                        type + (condition * UWClassicLayoutUw2.Inventory.ArmourPicturesPerCondition));
                }
                else if (item != null)
                {
                    picture = _screen.Pictures.CachedPicture(UWTexture.TextureTypes.OBJECTS, item.ID);
                }

                UWHudKitUw2.Place(_displays[display], picture, DisplayLeft(display), DisplayTop(display));

                if (_counts[display] != null)
                {
                    int count = item != null ? item.StackCount : 1;

                    _screen.Pictures.SetText(_counts[display], UWFonts.FontType.Small, count > 1 ? count.ToString() : null,
                        UWClassicLayoutUw2.Inventory.CountColour, UWHudPicturesUw2.AlignEnum.Left, DisplayLeft(display) + 3);
                }
            }

            // The open bag: INV.GR 6 over the backpack's rows, the bag's open picture on display 20, the
            // arrows while there is more to show either way.
            UWObject open = Inventory != null ? Inventory.OpenContainer : null;
            Sprite openPicture = null;

            // The open item's picture (OpenTheBag: the even class turns odd; UWObjectAppearance.OpenContainerPicture).
            if (open != null)
                openPicture = _screen.Pictures.CachedPicture(UWTexture.TextureTypes.OBJECTS, UWObjectIds.OpenPicture(open.ID));

            _bagBack.enabled = open != null && _bagBack.sprite != null;
            UWHudKitUw2.Place(_openBag, openPicture, DisplayLeft(UWClassicLayoutUw2.Inventory.OpenBagDisplay), DisplayTop(UWClassicLayoutUw2.Inventory.OpenBagDisplay));
            UWHudKitUw2.Place(_upArrow, open != null && Inventory.CanIncreaseContainerScrollOffset
                    ? _screen.Pictures.CachedPicture(UWTexture.TextureTypes.BUTTONS, UWClassicLayoutUw2.Inventory.UpArrowPicture) : null,
                DisplayLeft(UWClassicLayoutUw2.Inventory.UpArrowDisplay), DisplayTop(UWClassicLayoutUw2.Inventory.UpArrowDisplay));
            UWHudKitUw2.Place(_downArrow, open != null && Inventory.CanDecreaseContainerScrollOffset
                    ? _screen.Pictures.CachedPicture(UWTexture.TextureTypes.BUTTONS, UWClassicLayoutUw2.Inventory.DownArrowPicture) : null,
                DisplayLeft(UWClassicLayoutUw2.Inventory.DownArrowDisplay), DisplayTop(UWClassicLayoutUw2.Inventory.DownArrowDisplay));

            // The weight left: the most the character carries less the model's running total.
            int carried = Inventory != null && _screen.Data.GameData.CommonObjectProperties != null
                ? Inventory.GetCarriedTenthStones() : 0;

            _screen.Pictures.SetText(_weight, UWFonts.FontType.Normal, player != null ? ((player.MaxWeight - carried) / 10).ToString() : null,
                UWClassicLayoutUw2.Inventory.WeightColour, UWHudPicturesUw2.AlignEnum.Centre, UWClassicLayoutUw2.Inventory.WeightCentreX);
        }
    }
}
