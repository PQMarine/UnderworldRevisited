using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>The second game's port of the use and the look: the carried look, the tools' use-on
    /// (UWToolUseUw2).</summary>
    public sealed class UWUsePortUw2 : UWUsePort
    {
        private UWSceneUw2 Uw2 => Scene.Uw2;

        public UWUsePortUw2(UWGameSession session, UWSceneObjects scene)
            : base(session, scene)
        {
            _tools = new UWToolUseUw2(session, scene);
        }

        /// <summary>The class 0x12 things.</summary>
        private readonly UWToolUseUw2 _tools;

        /// <summary>UseUtil in the world (how 0): the anvil and the pole ask for their target there too, the anvil standing where
        /// it is and the clicked thing in the pack repaired. The modern scheme opens the bags and frees the pointer for it.</summary>
        public override void BeginUseOn(UWObject tool)
        {
            UseOn.Begin(tool, UWPlayerUseOn.FromEnum.World);
        }

        /// <summary>RectLook with look -1: the bridge, the gravestone and the plaque speak through the look (USEITEMS.C:913).</summary>
        public override void RectLook(UWObject picture)
        {
            SayLook(picture);
        }

        /// <summary>UseCont: the bag opens in the pack's rows.</summary>
        public override void OpenContainer(UWObject bag)
        {
            if (Session.PlayerState.Inventory != null)
                Session.PlayerState.Inventory.TryOpenContainer(bag);
        }

        /// <summary>The rune bag (class 0xF) slides the panel to the runes (OpenTheBag); the modern scheme opens the rune
        /// panel on its Runes tab (UWModernUi.OpenRunes).</summary>
        public override void OpenRuneBag(UWObject runeBag)
        {
            if (Uw2.IsModernScheme)
                Scene.Modern.OpenRunes();
            else if (Uw2.Screen != null)
                Uw2.Screen.Hud.Panel.SlideTo(UWPanelTurn.SideEnum.Runes);
        }

        /// <summary>UseKey: a key or the lockpick asks for its lock (UWPlayerUseOn.Begin); UseUtil's and UseMagic's tools
        /// and UseUnique's key gems ask for their target (UWToolUseUw2).</summary>
        public override void BeginUseOnCarried(UWObject tool)
        {
            if (UWToolRulesUw2.IsKeyOrLockpick(tool))
                UseOn.Begin(tool, UseOn.From);
            else
                UseTool(tool);
        }

        public override void OpenMap()
        {
            if (Uw2.Screen != null)
                Uw2.Screen.OpenMapScreen();
        }

        /// <summary>The second game reads through ShowReading.</summary>
        public override bool ReadBook(UWObject book)
        {
            return false;
        }

        /// <summary>
        /// What a read shows (UWReadRulesUw2): a cutscene, or "You read the &lt;name&gt;..." and the text from
        /// block 3, or the text alone. The use from the pack and the look with detail (BookLook) both
        /// come here.
        /// </summary>
        public override void ShowReading(UWObject book, UWReadRulesUw2.Reading read)
        {
            if (Uw2.Screen == null)
                return;

            switch (read.Kind)
            {
                case UWReadRulesUw2.ReadEnum.Cutscene:
                    if (Scene.IntroPlayer != null)
                        Session.Sequence.Play(read.Cutscene, null);
                    break;

                case UWReadRulesUw2.ReadEnum.HeaderAndText:
                    Scene.Scroll.AddMessage(Session.Texts.Items.ReadHeader(book.ID));
                    Scene.Scroll.ShowPagedText(Uw2.Screen.Data.GameData.GetBookText(read.Text + 1));
                    break;

                case UWReadRulesUw2.ReadEnum.TextAlone:
                    Scene.Scroll.ShowPagedText(Uw2.Screen.Data.GameData.GetBookText(read.Text + 1));
                    break;
            }
        }

        /// <summary>The second game's bodies take the used piece out of the pack themselves (UWCarriedUseUw2).</summary>
        public override void UseUpClicked(UWObject item)
        {
        }

        /// <summary>UseMagic, UseUtil and UseUnique: the instruments, the bottle, the horn, and the tools that ask for their
        /// target (UWToolUseUw2.Use).</summary>
        public override bool UseTool(UWObject tool)
        {
            if (Uw2.Screen != null)
                _tools.Use(tool, Uw2.Screen.gameObject, UseOn.From);

            return true;
        }

        /// <summary>The second game's windows, gravestones and scrolls show no picture in the view window.</summary>
        public override UWHudPictures LookPictures => null;

        /// <summary>The sentences, then SpecialLook's BookLook: a carried book or scroll is read with its look (the inventory's
        /// look has detail).</summary>
        public override void SayCarriedLook(UWObject obj)
        {
            Look.AddItemLookMessages(obj);

            Session.CarriedUseUw2.ShowReading(this, obj, UWReadRulesUw2.Look(obj));
        }

        // ------------------------------------------------- The use-on mode's presentation (UWPlayerUseOn)

        /// <summary>THE MODERN SCHEME WAITS AS THE FIRST GAME DOES: the bag windows hold the thing, so a key is kept waiting
        /// after the right button.</summary>
        public override UWModernBags BagsForUse => Uw2.IsModernScheme ? Scene.Modern.Bags : null;

        /// <summary>The screen draws the pointer's thing from the inventory: the hand alone takes it.</summary>
        public override bool TakeOntoPointer(UWEntityInfo thing)
        {
            Session.Hand.Take(thing.ObjectData, UWSessionHand.AskCount, UWTakeDestination.Pointer);

            return true;
        }

        /// <summary>The screen draws its pointer from UWPlayerUseOn.PointerItem every frame (force_mouse_cursor(item)).</summary>
        public override void HoldOnPointer(UWObject item)
        {
        }

        public override void ReleasePointer()
        {
        }
    }
}
