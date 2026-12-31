using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>The first game's port of the use and the look: the look's pictures, the use-on mode, the
    /// instruments.</summary>
    public sealed class UWUsePortUw1 : UWUsePort
    {
        public UWUsePortUw1(UWGameSession session, UWSceneObjects scene)
            : base(session, scene)
        {
        }

        /// <summary>The anvil and the pole lying on the floor enter use mode as if clicked in the pack: the icon on the
        /// pointer, "Use ... on what?" (UWPlayerUseOn.Begin; the modern scheme's bag windows open for the click).</summary>
        public override void BeginUseOn(UWObject tool)
        {
            if (Scene.Inventory == null)
                return;

            UseOn.Begin(tool, UWPlayerUseOn.FromEnum.World);
        }

        /// <summary>The gravestone shows its inscription and picture as looking does; a wall inscription shows its wording;
        /// the bridge is the core's (UWSessionLook.RectLook).</summary>
        public override void RectLook(UWObject picture)
        {
            UWEntityInfo entity = EntityOf(picture);

            if (entity == null)
                return;

            if (picture.ID == UWEndgameRules.GravestoneObjectId && Look.TryShowGravestone(entity))
                return;

            if (entity.ShowDescriptionVerbatim)
                UWPresentationPort.Of(Session).AddMessage(entity.Description);
        }

        /// <summary>UseCont: the bag opens in the panel's rows (UWInventoryModel.TryOpenContainer).</summary>
        public override void OpenContainer(UWObject bag)
        {
            UWInventory inventory = Scene.Inventory;

            if (inventory != null)
                inventory.Model.TryOpenContainer(bag);
        }

        /// <summary>The rune bag shows its runes: the classic panel flips to the rune shelf, the modern
        /// scheme opens its rune panel (UWModernUi.OpenRunes).</summary>
        public override void OpenRuneBag(UWObject runeBag)
        {
            if (!Scene.IsModernScheme)
            {
                UWGameUI gameUi = Scene.GameUi;

                if (gameUi != null && gameUi.Panel != null)
                    gameUi.Panel.ToggleRunePanel();
            }
            else
                Scene.Modern.OpenRunes();
        }

        /// <summary>UseThing: "Use ... on what?" on the classic pointer or in the modern bags (UWPlayerUseOn.Begin; the action
        /// bar's carried tool opens the bags for its click). The pole's status pass is the core's (UWSessionUse.BeginUseOn).</summary>
        public override void BeginUseOnCarried(UWObject tool)
        {
            UseOn.Begin(tool, UseOn.From == UWPlayerUseOn.FromEnum.Carried ? UWPlayerUseOn.FromEnum.Carried
                : UWPlayerUseOn.FromEnum.World);
        }

        /// <summary>The overview map of the current level, full screen, with no message.</summary>
        public override void OpenMap()
        {
            UWItemDrag drag = Scene.ItemDrag;

            if (drag != null)
                drag.OpenMap();
        }

        /// <summary>UseBook: the scroll or book is read, or plays its cutscene (UWLookService.TryReadBook).</summary>
        public override bool ReadBook(UWObject book)
        {
            return Look.TryReadBook(book, false);
        }

        /// <summary>The first game reads through ReadBook.</summary>
        public override void ShowReading(UWObject book, UWReadRulesUw2.Reading read)
        {
        }

        public override void UseUpClicked(UWObject item)
        {
            if (Scene.ItemDrag != null)
                Scene.ItemDrag.UseUpClicked(item);
        }

        /// <summary>The mandolin and the flute (UWInstrumentPlayer); the first game has no other tool of the front end's.</summary>
        public override bool UseTool(UWObject tool)
        {
            return Scene.GameUi != null && UWInstrumentPlayer.Begin(Scene, Scene.GameUi.gameObject, tool);
        }

        public override UWHudPictures LookPictures => Scene.GameUi != null ? Scene.GameUi.Pictures : null;

        /// <summary>A book or scroll is read with its look line (the message box takes it into a conversation's scroll);
        /// anything else is described with its Lore roll (UWLookService.AddItemLookMessages).</summary>
        public override void SayCarriedLook(UWObject obj)
        {
            if (Look.TryReadBook(obj, true))
                return;

            try
            {
                Look.AddItemLookMessages(obj);
            }
            catch
            {
                // A missing string block entry is not an error, simply no message.
            }
        }

        // ------------------------------------------------- The use-on mode's presentation (UWPlayerUseOn)

        /// <summary>The scheme without the inventory on the frame is the modern one: its bag windows show the thing.</summary>
        public override UWModernBags BagsForUse => Scene.UiScheme.Policy.InventoryOnFrame ? null : Scene.Modern.Bags;

        /// <summary>The classic drag holds what is on the pointer (UWItemDrag).</summary>
        public override bool TakeOntoPointer(UWEntityInfo thing)
        {
            return Scene.ItemDrag != null && Scene.ItemDrag.TryBeginWorldDrag(thing);
        }

        public override void HoldOnPointer(UWObject item)
        {
            if (Scene.ItemDrag != null)
                Scene.ItemDrag.HoldUseIcon(item);
        }

        public override void ReleasePointer()
        {
            if (Scene.ItemDrag != null)
                Scene.ItemDrag.ReleaseUseIcon();
        }
    }
}
