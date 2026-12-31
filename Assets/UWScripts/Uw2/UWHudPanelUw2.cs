using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S RIGHT PANEL (UW1's is UWHudPanel): its three pages - the inventory, the statistics, the runes - behind a
    /// window that clips them, and the slide between them that the chain pulls (pull_chain): twenty frames of an eighth of a
    /// second (do_panel_frame), the old page out to the right, the new one in from the right, the chain's four pictures on the
    /// way. What a page shows is its own part's (UWHudInventoryUw2, UWHudStatisticsUw2, UWHudRunesUw2).
    /// </summary>
    internal sealed class UWHudPanelUw2
    {
        internal UWHudPanelUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private RectTransform _inventoryPage;

        private RectTransform _statisticsPage;

        // The rune page (its drawing, the shelf's and the active spells': UWHudRunesUw2).
        private RectTransform _runesPage;

        private Image _chain;

        /// <summary>The page shown, the one a slide brings in and the slide's frames (do_panel_frame): UWPanelTurn's slide, the
        /// one Classic Wide's frame runs too. Its sides are UWPanelTurn's; PageGroup gives their pages.</summary>
        internal UWPanelTurn Turn { get; } = new UWPanelTurn { Slides = true };

        /// <summary>The page a slide under way leaves (its old page, drawn on the frames out).</summary>
        private UWPanelTurn.SideEnum _slideFrom;

        private float _slideTime;

        /// <summary>The panel's pages with their places, empty until a character shows (UWClassicHudUw2.FollowCharacter), and the
        /// chain.</summary>
        internal void Build()
        {
            // The panel: a window clipping its pages as they slide, the strip they leave in colour 1 under
            // them, each page a group placed in the frame's columns and rows.
            Sprite page = UWHudKitUw2.WholeSprite(_screen.Pictures.Picture(UWTexture.TextureTypes.PANELS, 0, false));
            RectTransform window = UWHudKitUw2.CreateGroup(_screen.ClassicScreen.Frame, "PanelWindow", UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top,
                UWHudKitUw2.SpriteWidth(page), UWHudKitUw2.SpriteHeight(page));

            window.gameObject.AddComponent<RectMask2D>();
            UWUiKit.CreateFrameImage(window, "PanelStrip", 0f, 0f, UWHudKitUw2.SpriteWidth(page), UWHudKitUw2.SpriteHeight(page), _screen.Pictures.PaletteColour(UWClassicLayoutUw2.PanelSlide.StripColour));

            _inventoryPage = UWHudKitUw2.CreateGroup(window, "InventoryPage", -UWClassicLayoutUw2.Panel.Left, -UWClassicLayoutUw2.Panel.Top,
                UWUiFit.FrameWidthUnits, UWUiFit.FrameHeight);
            _statisticsPage = UWHudKitUw2.CreateGroup(window, "StatisticsPage", -UWClassicLayoutUw2.Panel.Left, -UWClassicLayoutUw2.Panel.Top,
                UWUiFit.FrameWidthUnits, UWUiFit.FrameHeight);
            _statisticsPage.gameObject.SetActive(false);

            _screen.Hud.Inventory.Build(_inventoryPage, page);

            _screen.Hud.Statistics.Build(_statisticsPage);
            _runesPage = _screen.Hud.Runes.Build(window);

            _chain = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "Chain", UWClassicLayoutUw2.PanelSlide.ChainLeft, UWClassicLayoutUw2.PanelSlide.ChainTop, 1f, 1f, null);
        }

        /// <summary>The page group of a side (PANELS.GR 0 the inventory, 2 the statistics, UWClassicLayoutUw2.Runes.PanelPage
        /// the runes).</summary>
        private RectTransform PageGroup(UWPanelTurn.SideEnum side)
        {
            return side == UWPanelTurn.SideEnum.Stats ? _statisticsPage : side == UWPanelTurn.SideEnum.Runes ? _runesPage : _inventoryPage;
        }

        /// <summary>A slide to another page, its first frame at once; none while one runs.</summary>
        internal void SlideTo(UWPanelTurn.SideEnum side)
        {
            // A conversation keeps the inventory on the right (RightPanel 0 until free_converse), so the chain does not slide to
            // the statistics.
            if (_screen.Scene.Screens.IsConversationOpen)
                return;

            UWPanelTurn.SideEnum from = Turn.Side;

            if (!Turn.Begin(side))
                return;

            _slideFrom = from;
            _slideTime = UWClassicLayoutUw2.PanelSlide.FrameSeconds;

            if (side == UWPanelTurn.SideEnum.Stats)
                _screen.Hud.Statistics.Update();

            SlideStep();
        }

        /// <summary>A page at once, without the slide (a conversation's RightPanel switch); the statistics drawn anew.</summary>
        private void ShowAtOnce(UWPanelTurn.SideEnum side)
        {
            if (_inventoryPage == null)
                return;

            Turn.Show(side);
            _slideTime = 0f;

            RectTransform shown = PageGroup(side);

            foreach (RectTransform page in new[] { _inventoryPage, _statisticsPage, _runesPage })
            {
                if (page != null && page != shown)
                    page.gameObject.SetActive(false);
            }

            ShowPage(shown, 0);

            if (side == UWPanelTurn.SideEnum.Stats)
                _screen.Hud.Statistics.Update();
        }

        /// <summary>The slide's frames on the unscaled clock, one each eighth of a second.</summary>
        internal void Update()
        {
            if (!Turn.IsTurning)
                return;

            _slideTime += Time.unscaledDeltaTime;

            while (Turn.IsTurning && _slideTime >= UWClassicLayoutUw2.PanelSlide.FrameSeconds)
                SlideStep();
        }

        /// <summary>One frame of do_panel_frame (UWPanelTurn's slide): the old page right by eight columns a frame for ten
        /// frames, then the new one in from the right; the chain's pictures on frames 1, 4, 13 and 16. The last frame ends
        /// the slide at once, as do_panel_frame does (Classic Wide's frame waits a frame more for UWPanelTurn's end).</summary>
        private void SlideStep()
        {
            _slideTime -= UWClassicLayoutUw2.PanelSlide.FrameSeconds;

            UWPanelTurn.Frame frame = Turn.Advance();
            int frameNumber = frame.Step + 1;
            RectTransform old = PageGroup(_slideFrom);
            RectTransform newGroup = PageGroup(Turn.Target);

            if (frame.ChainFrame >= 0)
                UWHudKitUw2.Place(_chain, _screen.Pictures.CachedPicture(UWTexture.TextureTypes.CHAINS, frame.ChainFrame), UWClassicLayoutUw2.PanelSlide.ChainLeft, UWClassicLayoutUw2.PanelSlide.ChainTop);

            if (frameNumber <= UWClassicLayoutUw2.PanelSlide.OutFrames)
            {
                ShowPage(old, frame.Offset);
                newGroup.gameObject.SetActive(newGroup == old);
                return;
            }

            if (old != newGroup)
                old.gameObject.SetActive(false);

            ShowPage(newGroup, frame.Offset);

            if (frameNumber >= UWClassicLayoutUw2.PanelSlide.Frames)
            {
                Turn.Advance();
                _slideTime = 0f;
            }
        }

        /// <summary>A page shown moved so many columns to the right of its place.</summary>
        private static void ShowPage(RectTransform page, int columns)
        {
            page.gameObject.SetActive(true);
            page.anchoredPosition = new Vector2(-UWClassicLayoutUw2.Panel.Left + columns, UWClassicLayoutUw2.Panel.Top);
        }

        /// <summary>RightPanelSaved (uw2 conv/CONVERSE.C:178, :236): a conversation shows the inventory on the right, the page before it comes back afterwards, drawn anew (the statistics
        /// do not stand unchanged through a trainer's lessons). UWPanelTurn's hold (the page before it: a slide's target when
        /// one runs), the pages drawn here.</summary>
        internal void HoldForConversation(bool held)
        {
            if (held)
            {
                Turn.HoldForConversation();
                ShowAtOnce(UWPanelTurn.SideEnum.Inventory);
            }
            else if (Turn.SideBeforeConversation.HasValue)
            {
                Turn.ReleaseAfterConversation();
                ShowAtOnce(Turn.Side);
            }
        }

        /// <summary>pull_chain: from the inventory to the statistics, from any other page back to the inventory.</summary>
        internal void PullChain()
        {
            SlideTo(Turn.ChainTarget);
        }
    }
}
