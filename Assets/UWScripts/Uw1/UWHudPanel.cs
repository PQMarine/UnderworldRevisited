using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The HUD section "the rotatable side panel with the chain, the stats page and the rune panel".
    /// The owner hands in the game data, the frame, the character, the interaction and the inventory
    /// through _ui. UWGameUI keeps the public entry points as forwards.
    /// </summary>
    public sealed class UWHudPanel
    {
        private UWInput Input => _ui.Scene.Input;

        private readonly UWGameUI _ui;

        internal UWHudPanel(UWGameUI ui)
        {
            _ui = ui;
        }

        // ---------------------------------------------------------------- Panel

        /// <summary>
        /// The rotatable panel on the right. At rest it shows the inventory; a click on the
        /// chain between the flasks turns it to the stats page.
        ///
        /// POSITION: 236 / 7, size 83 x 114. Not estimated but measured - PANELS.GR picture 0
        /// is the inventory back side, and the same pixels are in the main screen. When
        /// sliding it over, ALL samples match at this spot.
        ///
        /// ROTATION: eight steps (UWPanelTurn.Steps), at step four you see the panel from the side and thus
        /// only a line. Implemented as squashing the width by the
        /// cosine, the content is squashed along with it and stays recognisable.
        /// </summary>
        private const float PanelLeft = UWClassicLayout.Panel.Left;

        private const float PanelTop = UWClassicLayout.Panel.Top;

        internal const float PanelWidth = UWClassicLayout.Panel.Width;

        private const float PanelHeight = UWClassicLayout.Panel.Height;

        /// <summary>Width of the panel when seen from the side.</summary>
        private const float PanelEdgeWidth = 3f;

        internal const float FrameWidth = UWClassicLayout.Screen.Width;

        internal const float FrameHeight = UWClassicLayout.Screen.Height;

        /// <summary>Node above everything belonging to the panel - only it gets squashed.</summary>
        private RectTransform _panelPivot;

        /// <summary>The inventory page as its own node - see BuildPanelPivot.</summary>
        private RectTransform _inventorySide;

        private RawImage _statsPanelImage;

        private RectTransform _statsRoot;

        /// <summary>The rune shelf, PANELS.GR picture 1 - the third page of the panel. It is reached
        /// not via the chain but via a click on the rune bag in the backpack.</summary>
        internal RectTransform _runeRoot;

        private RawImage _runePanelImage;

        internal RawImage[] _runeSlotImages;

        /// <summary>Which of the three pages the panel shows, the turn's steps and the conversation's
        /// hold on the inventory page: UWPanelTurn. This class draws
        /// them and keeps the step timing (_panelStepUntil).</summary>
        private readonly UWPanelTurn _turn = new UWPanelTurn();

        internal UWPanelTurn Turn => _turn;

        private float _panelStepUntil;

        /// <summary>Puts the turn's pictures back at rest - the page at full width, no edge, the chain
        /// at picture 0 - after the last step or a turn cut short.</summary>
        private void RestTurnPictures()
        {
            if (_panelPivot != null)
                _panelPivot.localScale = Vector3.one;

            if (_panelEdgeImage != null)
                _panelEdgeImage.enabled = false;

            SetChainFrame(0);
        }

        /// <summary>
        /// Is the inventory page currently accepting clicks?
        ///
        /// Needed because RectTransformUtility.RectangleContainsScreenPoint also hits
        /// DISABLED objects. Without this lock the hit zones of the
        /// slots keep reacting when the panel is turned to stats or runes - you could then
        /// blindly take off worn things.
        ///
        /// Also locked during a running rotation: the panel stands askew then and
        /// the zones no longer lie where they appear.
        /// </summary>
        internal bool IsInventoryClickable()
        {
            // The open map lies over everything - nothing behind it may hit any more (the same
            // case as with the stats page).
            return _turn.IsAtRestOn(UWPanelTurn.SideEnum.Inventory) && !_ui.Map.IsMapVisible;
        }

        /// <summary>
        /// Puts everything lying in the panel area under a common node.
        ///
        /// In our version the inventory elements sit directly on the game frame; without this intermediate step
        /// there would be nothing that could be squashed. Selection is by POSITION, not by
        /// name - that way something added later or coming from the prefab
        /// is captured too.
        ///
        /// The node covers the whole frame so that the children keep their coordinates;
        /// only its pivot lies in the centre of the panel, so that the squashing starts there.
        /// </summary>
        private void BuildPanelPivot()
        {
            if (_panelPivot != null || _ui._gameFrame == null)
                return;

            // The widened classic frame moved the parts already: back to their original places, so
            // the area check below reads those and the pivot moves them (UWClassicWide). Otherwise
            // they would be moved twice, off the screen.
            UWClassicWide.ReleaseAll();

            GameObject pivot = new GameObject("PanelPivot", typeof(RectTransform));
            pivot.transform.SetParent(_ui._gameFrame, false);

            _panelPivot = (RectTransform)pivot.transform;
            _panelPivot.anchorMin = Vector2.zero;
            _panelPivot.anchorMax = Vector2.one;
            _panelPivot.offsetMin = Vector2.zero;
            _panelPivot.offsetMax = Vector2.zero;

            // In the widened classic frame it stays the original's 320 wide, moved with the panel
            // (UWClassicWide).
            UWClassicWide.FrameSized(_panelPivot, (int)PanelLeft, (int)PanelTop);

            // Pivot to the centre of the panel, in fractions of the frame.
            _panelPivot.pivot = new Vector2(
                (PanelLeft + (PanelWidth * 0.5f)) / FrameWidth,
                1f - ((PanelTop + (PanelHeight * 0.5f)) / FrameHeight));

            // The inventory page gets its own node, just like stats and runes. Its elements are not
            // put directly under the rotation node and switched on and off individually when turning
            // the page, which would lose their own state. That showed on the container grid, which
            // occupies the same area and is normally switched off: after a rotation it would lie over
            // the backpack, as if a bag were open. RefreshContainerVisibility only intervenes on a
            // real change, so it would not correct that.
            GameObject side = new GameObject("InventorySide", typeof(RectTransform));
            side.transform.SetParent(_panelPivot, false);

            _inventorySide = (RectTransform)side.transform;
            _inventorySide.anchorMin = Vector2.zero;
            _inventorySide.anchorMax = Vector2.one;
            _inventorySide.offsetMin = Vector2.zero;
            _inventorySide.offsetMax = Vector2.zero;

            System.Collections.Generic.List<Transform> toMove = new System.Collections.Generic.List<Transform>();

            for (int childIndex = 0; childIndex < _ui._gameFrame.childCount; childIndex++)
            {
                RectTransform child = _ui._gameFrame.GetChild(childIndex) as RectTransform;

                if (child == null || child == _panelPivot)
                    continue;

                if (IsInPanelArea(child))
                    toMove.Add(child);
            }

            // The container window belongs to the inventory and rotates along,
            // but fails the position check: it is anchored frame-filling, so its
            // anchor point does not lie in the panel area. Therefore added explicitly.
            if (_ui.Inventory._containerPanelRect != null && !toMove.Contains(_ui.Inventory._containerPanelRect))
                toMove.Add(_ui.Inventory._containerPanelRect);

            foreach (Transform child in toMove)
                child.SetParent(_inventorySide, true);

            // The container window is the background of its slots and must go below them. When
            // reparenting, it otherwise ends up as the last child on top and covers the icons (they
            // stay clickable, just invisible).
            // The panel background later slides in front of it (see BuildPanelBackdrop), so
            // that the order reads wooden back side, container window, rest.
            if (_ui.Inventory._containerPanelRect != null)
                _ui.Inventory._containerPanelRect.SetAsFirstSibling();

            System.Text.StringBuilder moved = new System.Text.StringBuilder();

            foreach (Transform child in toMove)
                moved.Append(child.name).Append("  ");

            System.Text.StringBuilder stayed = new System.Text.StringBuilder();

            for (int childIndex = 0; childIndex < _ui._gameFrame.childCount; childIndex++)
            {
                Transform child = _ui._gameFrame.GetChild(childIndex);

                if (child != _panelPivot)
                    stayed.Append(child.name).Append("  ");
            }

            Debug.Log(string.Format("[Panel] Rotating along ({0}): {1} | Staying: {2}",
                toMove.Count, moved.ToString(), stayed.ToString()));
        }

        /// <summary>Does the anchor point of an element lie in the panel area? Computed from the
        /// top-left corner of the frame, as with all positions here.</summary>
        private static bool IsInPanelArea(RectTransform child)
        {
            Vector2 position = child.anchoredPosition;

            float x = position.x;
            float y = -position.y;

            return x >= PanelLeft - 2f && x <= PanelLeft + PanelWidth + 2f
                && y >= PanelTop - 2f && y <= PanelTop + PanelHeight + 2f;
        }

        /// <summary>
        /// The chain between the flasks. It rotates with the panel, but is not
        /// squashed - it has its own pictures.
        ///
        /// CHAINS.GR brings sixteen of them: eight positions at 10x18 for the chain itself and
        /// eight at 10x4 for the short piece. Eight positions for half a revolution match
        /// the eight rotation steps.
        ///
        /// POSITION: 272 / 121. Measured as with the panel - picture 0 slid over the main screen,
        /// transparent pixels skipped, and at this spot ALL
        /// set pixels match.
        ///
        /// As with the panel there is a black area underneath: the rest position is baked into the
        /// main screen and would otherwise shine through behind the other
        /// positions.
        /// </summary>
        private const float ChainLeft = UWClassicLayout.Panel.ChainLeft;

        private const float ChainTop = UWClassicLayout.Panel.ChainTop;

        private const int ChainFrameCount = UWClassicLayout.Panel.ChainFrames;

        /// <summary>The short piece at the top of the panel where the chain attaches. Measured the same way:
        /// 272 / 3, all sixteen set pixels match.</summary>
        private const float ShortChainTop = UWClassicLayout.Panel.ShortChainTop;

        private const int ShortChainFirstFrame = UWClassicLayout.Panel.ShortChainFirstFrame;

        private RawImage _chainImage;

        private RawImage _shortChainImage;

        private Texture2D[] _chainFrames;

        private Texture2D[] _shortChainFrames;

        private int _chainFrame = -1;

        private void BuildChain()
        {
            if (_chainImage != null || _ui._gameFrame == null || _ui._uwData == null)
                return;

            System.Collections.Generic.List<UWTexture> chains =
                _ui._uwData.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.CHAINS);

            if (chains == null || chains.Count < ChainFrameCount)
                return;

            if (chains.Count < ShortChainFirstFrame + ChainFrameCount)
                return;

            _chainFrames = BuildChainFrames(chains, 0);
            _shortChainFrames = BuildChainFrames(chains, ShortChainFirstFrame);

            _chainImage = BuildChainImage("Chain", _chainFrames, ChainTop);
            _shortChainImage = BuildChainImage("ShortChain", _shortChainFrames, ShortChainTop);

            SetChainFrame(0);
        }

        private Texture2D[] BuildChainFrames(System.Collections.Generic.List<UWTexture> chains, int first)
        {
            Texture2D[] frames = new Texture2D[ChainFrameCount];

            for (int frame = 0; frame < ChainFrameCount; frame++)
            {
                UWTexture source = chains[first + frame];

                frames[frame] = UWTextureFactory.FromTexture(source, _ui.TextureFilterMode, "UWHudPanel chain frame", TextureWrapMode.Clamp);
            }

            return frames;
        }

        private RawImage BuildChainImage(string name, Texture2D[] frames, float top)
        {
            UWUiKit.CreateFrameImage(_ui._gameFrame, name + "Blackout", ChainLeft, -top,
                frames[0].width, frames[0].height, Color.black);

            GameObject chainObject = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            chainObject.transform.SetParent(_ui._gameFrame, false);

            RectTransform rect = (RectTransform)chainObject.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(ChainLeft, -top);
            rect.sizeDelta = new Vector2(frames[0].width, frames[0].height);

            RawImage image = chainObject.GetComponent<RawImage>();
            image.raycastTarget = false;

            return image;
        }

        private void SetChainFrame(int frame)
        {
            if (_chainFrames == null)
                return;

            int clampedFrame = Mathf.Clamp(frame, 0, _chainFrames.Length - 1);

            if (clampedFrame == _chainFrame)
                return;

            _chainFrame = clampedFrame;

            ApplyChainFrame(_chainImage, _chainFrames, clampedFrame);
            ApplyChainFrame(_shortChainImage, _shortChainFrames, clampedFrame);
        }

        private static void ApplyChainFrame(RawImage image, Texture2D[] frames, int frame)
        {
            if (image == null || frames == null || frame < 0 || frame >= frames.Length)
                return;

            image.texture = frames[frame];
            ((RectTransform)image.transform).sizeDelta =
                new Vector2(frames[frame].width, frames[frame].height);
        }

        /// <summary>The narrow side of the panel, visible in the middle step of the rotation. It
        /// stands outside the rotation node, so it is not squashed along.</summary>
        private RawImage _panelEdgeImage;

        private void BuildPanelEdge()
        {
            if (_panelEdgeImage != null || _ui._gameFrame == null || _ui._uwData == null)
                return;

            System.Collections.Generic.List<UWTexture> panels =
                _ui._uwData.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.PANELS);

            if (panels == null || panels.Count < 4)
                return;

            UWTexture source = panels[3];

            GameObject panelEdgeObject = new GameObject("PanelEdge", typeof(RectTransform), typeof(RawImage));
            panelEdgeObject.transform.SetParent(_ui._gameFrame, false);

            RectTransform rect = (RectTransform)panelEdgeObject.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(PanelLeft + (PanelWidth * 0.5f), -PanelTop);
            rect.sizeDelta = new Vector2(source.Width, source.Height);

            Texture2D texture = UWTextureFactory.FromTexture(source, _ui.TextureFilterMode, "UWHudPanel panel edge", TextureWrapMode.Clamp);

            _panelEdgeImage = panelEdgeObject.GetComponent<RawImage>();
            _panelEdgeImage.texture = texture;
            _panelEdgeImage.raycastTarget = false;
            _panelEdgeImage.enabled = false;
        }

        /// <summary>
        /// Black area behind the rotatable panel, and on it the inventory back side from
        /// PANELS.GR.
        ///
        /// Needed because the inventory circles are BAKED INTO the main screen.
        /// Without the cover they would stay visible while rotating,
        /// although the panel turns away. The original does it the same way: area black, panel
        /// on top.
        ///
        /// The black area stays OUTSIDE the rotation node, the panel picture inside it - so
        /// the squashing gradually reveals the black.
        /// </summary>
        private void BuildPanelBackdrop()
        {
            if (_panelPivot == null || _ui._uwData == null || _panelBlackout != null)
                return;

            Image blackout = UWUiKit.CreateFrameImage(_ui._gameFrame, "PanelBlackout",
                PanelLeft, -PanelTop, PanelWidth, PanelHeight, Color.black);

            _panelBlackout = blackout.rectTransform;

            // Directly under the rotation node, so that it lies above the main screen but behind the
            // panel.
            _panelBlackout.SetSiblingIndex(_panelPivot.GetSiblingIndex());

            System.Collections.Generic.List<UWTexture> panels =
                _ui._uwData.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.PANELS);

            if (panels == null || panels.Count < 1)
                return;

            GameObject background = new GameObject("InventoryPanel", typeof(RectTransform), typeof(RawImage));
            background.transform.SetParent(_inventorySide, false);
            background.transform.SetAsFirstSibling();

            RectTransform rect = (RectTransform)background.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(PanelLeft, -PanelTop);
            rect.sizeDelta = new Vector2(PanelWidth, PanelHeight);

            Texture2D texture = UWTextureFactory.FromTexture(panels[0], _ui.TextureFilterMode, "UWHudPanel inventory page",
                TextureWrapMode.Clamp);

            RawImage image = background.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;

            _inventoryPanelImage = image;
        }

        private RectTransform _panelBlackout;

        private RawImage _inventoryPanelImage;

        /// <summary>Creates the stats page: background from PANELS.GR picture 2, the values on top.</summary>
        private void BuildStatsPanel()
        {
            if (_statsRoot != null || _panelPivot == null || _ui._uwData == null)
                return;

            System.Collections.Generic.List<UWTexture> panels =
                _ui._uwData.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.PANELS);

            if (panels == null || panels.Count < 3)
                return;

            GameObject root = new GameObject("StatsPanel", typeof(RectTransform), typeof(RawImage));
            root.transform.SetParent(_panelPivot, false);

            _statsRoot = (RectTransform)root.transform;
            _statsRoot.anchorMin = new Vector2(0f, 1f);
            _statsRoot.anchorMax = new Vector2(0f, 1f);
            _statsRoot.pivot = new Vector2(0f, 1f);
            _statsRoot.anchoredPosition = new Vector2(PanelLeft, -PanelTop);
            _statsRoot.sizeDelta = new Vector2(PanelWidth, PanelHeight);

            // THE LABELS AS TEXT: STR to EXP are painted into the picture. In English with
            // the original font the picture stays as it is; in a translation or with the modern font (key F) the
            // labels are painted out (UWPictureWords.Erase) and written as lines of the page, as the values, so
            // they follow the font key and the language (RefreshStatsLabels).
            UWTexture original = _ui._uwData.GameData.Textures.GetOriginalTextureByType(UWTexture.TextureTypes.PANELS, StatsPicture);
            UWPictureWords words = _ui._uwData.GameData.Textures.Words;
            UWTexture blank = words?.Erase(original, words.BoxesOf(UWTexture.TextureTypes.PANELS, StatsPicture));

            _statsWithLabels = UWTextureFactory.FromTexture(original ?? panels[2], _ui.TextureFilterMode, "UWHudPanel stats page",
                TextureWrapMode.Clamp);
            _statsWithoutLabels = blank != null
                ? UWTextureFactory.FromTexture(blank, _ui.TextureFilterMode, "UWHudPanel stats page without labels", TextureWrapMode.Clamp)
                : null;

            _statsPanelImage = root.GetComponent<RawImage>();
            _statsPanelImage.texture = _statsWithLabels;
            _statsPanelImage.raycastTarget = false;

            _statsRoot.gameObject.SetActive(false);
        }

        /// <summary>Creates the rune shelf: background from PANELS.GR picture 1, the rune slots
        /// on top (see BuildRuneSlots).</summary>
        private void BuildRunePanel()
        {
            if (_runeRoot != null || _panelPivot == null || _ui._uwData == null)
                return;

            System.Collections.Generic.List<UWTexture> panels =
                _ui._uwData.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.PANELS);

            if (panels == null || panels.Count < 2)
                return;

            GameObject root = new GameObject("RunePanel", typeof(RectTransform), typeof(RawImage));
            root.transform.SetParent(_panelPivot, false);

            _runeRoot = (RectTransform)root.transform;
            _runeRoot.anchorMin = new Vector2(0f, 1f);
            _runeRoot.anchorMax = new Vector2(0f, 1f);
            _runeRoot.pivot = new Vector2(0f, 1f);
            _runeRoot.anchoredPosition = new Vector2(PanelLeft, -PanelTop);
            _runeRoot.sizeDelta = new Vector2(PanelWidth, PanelHeight);

            Texture2D background = UWTextureFactory.FromTexture(panels[1], _ui.TextureFilterMode, "UWHudPanel rune shelf",
                TextureWrapMode.Clamp);

            _runePanelImage = root.GetComponent<RawImage>();
            _runePanelImage.texture = background;
            _runePanelImage.raycastTarget = false;

            _runeRoot.gameObject.SetActive(false);

            BuildRuneSlots();
        }

        /// <summary>
        /// The twenty-four slots on the shelf, four columns by six rows.
        ///
        /// POSITION: not counted off but measured on the picture. The grooves
        /// of the grid are dips in the mean brightness per column and row; they lie
        /// horizontally at 7, 25, 43, 61 and vertically at 4, 19, 34, 49, 64, 79, each with the
        /// opposite edge 13 pixels further. That matches the rune pictures to the pixel, whose
        /// visible part is 14x14 in size.
        ///
        /// The pictures are the inventory icons of objects 232 to 255 from OBJECTS.GR. They are
        /// 16x16 in size, the last two rows at right and bottom are transparent - therefore
        /// the corner of the picture sits exactly on the corner of the cell.
        /// </summary>
        private void BuildRuneSlots()
        {
            if (_runeSlotImages != null || _runeRoot == null || _ui._uwData == null)
                return;

            _runeSlotImages = new RawImage[UWPlayerFile.RuneCount];

            for (int rune = 0; rune < _runeSlotImages.Length; rune++)
            {
                UWTexture source = _ui._uwData.GameData.Textures.GetTextureByType(
                    UWTexture.TextureTypes.OBJECTS, UWPlayerFile.FirstRuneObjectId + rune);

                if (source == null)
                    continue;

                GameObject runeObject = new GameObject("Rune" + rune, typeof(RectTransform), typeof(RawImage));
                runeObject.transform.SetParent(_runeRoot, false);

                RectTransform rect = (RectTransform)runeObject.transform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                // The grid of the rune shelf, measured on the picture (UWRuneTabletGeometry.SlotLeft and
                // SlotTop).
                rect.anchoredPosition = new Vector2(UWRuneTabletGeometry.Uw1.SlotLeft(rune), -UWRuneTabletGeometry.Uw1.SlotTop(rune));
                rect.sizeDelta = new Vector2(source.Width, source.Height);

                RawImage image = runeObject.GetComponent<RawImage>();
                image.texture = UWIconCache.Texture(source, _ui.TextureFilterMode);
                image.raycastTarget = false;
                UWIconPalette.Apply(image);
                image.enabled = false;

                _runeSlotImages[rune] = image;
            }

            RefreshRunes();
        }

        /// <summary>Shows only the runes that are in the bag. The rest of the compartments stays empty
        /// - the shelf always has all twenty-four compartments.</summary>
        internal void RefreshRunes()
        {
            if (_runeSlotImages == null || _ui._uwData == null)
                return;

            UWPlayerFile player = _ui._uwData.Session.PlayerState.Record.FileUw1;

            for (int rune = 0; rune < _runeSlotImages.Length; rune++)
            {
                if (_runeSlotImages[rune] == null)
                    continue;

                _runeSlotImages[rune].enabled =
                    player != null && player.HasRune((UWRune)rune);
            }
        }

        /// <summary>Starts the rotation if none is already running: the chain's page
        /// (UWPanelTurn.ChainTarget - from the rune shelf back to the inventory, not on to the
        /// stats).</summary>
        public void TogglePanelSide()
        {
            StartPanelTurn(_turn.ChainTarget);
        }

        /// <summary>Turns to the rune shelf, or from there back to the inventory. Hooked to the
        /// click on the rune bag (see UWItemDrag).</summary>
        public void ToggleRunePanel()
        {
            StartPanelTurn(_turn.RuneBagTarget);
        }

        /// <summary>Turns to the given page. During a running rotation nothing
        /// happens, likewise if the page is already at the front.</summary>
        private void StartPanelTurn(UWPanelTurn.SideEnum target)
        {
            if (_turn.IsTurning || target == _turn.Side)
                return;

            BuildPanelPivot();
            BuildPanelBackdrop();
            BuildPanelEdge();
            BuildChain();
            BuildStatsPanel();
            BuildRunePanel();

            if (_panelPivot == null || _statsRoot == null || _runeRoot == null)
                return;

            _turn.Begin(target);
            _panelStepUntil = Time.unscaledTime;
        }

        /// <summary>One rotation step per time tick (UWPanelTurn.Advance: the width follows the cosine
        /// over 180 degrees, in the middle the page is switched; the last step keeps its own dwell
        /// time).</summary>
        private void UpdatePanelRotation()
        {
            if (!_turn.IsTurning || _panelPivot == null)
                return;

            if (Time.unscaledTime < _panelStepUntil)
                return;

            UWPanelTurn.Frame frame = _turn.Advance();

            if (frame.Finished)
            {
                RestTurnPictures();

                return;
            }

            _panelStepUntil = Time.unscaledTime + UWClassicLayout.Panel.TurnStepSeconds;

            // In the middle step the panel stands on its edge: instead of squashing it to zero
            // its own edge picture from PANELS.GR is shown.
            _panelPivot.localScale = new Vector3(frame.Scale, 1f, 1f);

            if (_panelEdgeImage != null)
                _panelEdgeImage.enabled = frame.OnEdge;

            // The chain rotates along, but in its own pictures instead of by squashing - one picture per
            // step, without skipping.
            SetChainFrame(frame.ChainFrame);

            // Halfway the content flips over.
            if (frame.Flipped)
                ShowPanelSide();
        }

        /// <summary>Shows the page UWPanelTurn.Side names. Only the three page nodes are switched -
        /// what is visible within a page is still decided by the page itself.</summary>
        private void ShowPanelSide()
        {
            UWPanelTurn.SideEnum side = _turn.Side;

            if (_inventorySide != null)
                _inventorySide.gameObject.SetActive(side == UWPanelTurn.SideEnum.Inventory);

            if (_statsRoot != null)
                _statsRoot.gameObject.SetActive(side == UWPanelTurn.SideEnum.Stats);

            if (_runeRoot != null)
                _runeRoot.gameObject.SetActive(side == UWPanelTurn.SideEnum.Runes);

            if (side == UWPanelTurn.SideEnum.Stats)
                RefreshStats();
            else if (side == UWPanelTurn.SideEnum.Runes)
                RefreshRunes();
        }

        /// <summary>
        /// Writes name, class, level and the six values onto the stats page.
        ///
        /// The labels STR to EXP are already in the background; their rows are measured on the
        /// picture: they begin at Y 21 and are spaced
        /// seven pixels apart. The values stand right-aligned next to them.
        ///
        /// Font is font5x6i, the italic one - in the original the font of the character values.
        ///
        /// What the lines say comes from UWCharacterSheet in the original's spelling - the name upper case
        /// and cut to fifteen, the class upper case, the level as
        /// an ordinal, "a/b"; the modern original stats page reads the same.
        /// </summary>
        private void RefreshStats()
        {
            if (_statsRoot == null || _ui._uwData == null || _ui._character == null)
                return;

            UWCharacterSheet sheet = BindSheet();

            SetStatsLine(0, sheet.Name, UWClassicLayout.Stats.NameRow, StatsAlignEnum.Centred, 0f);
            SetStatsLine(1, sheet.ClassName, UWClassicLayout.Stats.ClassRow, StatsAlignEnum.Left, 0f);
            SetStatsLine(2, sheet.LevelText, UWClassicLayout.Stats.ClassRow, StatsAlignEnum.Right, UWClassicLayout.Stats.LevelRight);

            for (int row = 0; row < UWCharacterSheet.ValueCount; row++)
            {
                SetStatsLine(3 + row, sheet.Value(row),
                    UWClassicLayout.Stats.FirstRow + (row * UWClassicLayout.Stats.RowHeight), StatsAlignEnum.Right,
                    UWClassicLayout.Stats.ValueRight);
            }

            RefreshSkillList();
            RefreshStatsLabels();
        }

        /// <summary>The stats page's sheet: the original's spelling, six rows of the skill list and
        /// their paging.</summary>
        private readonly UWCharacterSheet _sheet = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Original, UWClassicLayout.Stats.SkillRows);

        /// <summary>The sheet bound to the game's strings, the record and the live vitals.</summary>
        private UWCharacterSheet BindSheet()
        {
            DataImport data = _ui._uwData;

            return _sheet.Bind(_ui.Scene.Session.Texts, data != null ? data.Session.PlayerState.Record.FileUw1 : null,
                _ui._character != null ? _ui.Scene.Session.PlayerState.Vitals : null, _ui.Scene.Session.Game.Game);
        }

        /// <summary>The stats page picture: PANELS.GR 2.</summary>
        private const int StatsPicture = 2;

        /// <summary>The stats page as the files hold it, and with STR to EXP painted out (BuildStatsPanel).</summary>
        private Texture2D _statsWithLabels;

        private Texture2D _statsWithoutLabels;

        /// <summary>The ids of the labels, from the top (UWPictureWords' boxes of PANELS.GR 2).</summary>
        private static readonly string[] s_statsLabelIds =
        {
            "picture.stats.str", "picture.stats.dex", "picture.stats.int", "picture.stats.vit", "picture.stats.mana", "picture.stats.exp"
        };

        /// <summary>The first line of the labels among the page's lines.</summary>
        private const int StatsLabelLine = 21;

        /// <summary>The labels' left edge: the glyphs' origin in the picture (measured).</summary>
        private const int StatsLabelLeft = 7;

        /// <summary>The labels as text: a translation, or the modern font; English in the original font keeps
        /// the picture's own.</summary>
        private static bool StatsLabelsAsText()
        {
            if (UWTextLabel.UseModernFont)
                return true;

            foreach (string id in s_statsLabelIds)
            {
                if (UWText.T(id) != UWText.English(id))
                    return true;
            }

            return false;
        }

        /// <summary>The labels and the page's picture as StatsLabelsAsText says.</summary>
        private void RefreshStatsLabels()
        {
            bool asText = StatsLabelsAsText() && _statsWithoutLabels != null;

            if (_statsPanelImage != null)
                _statsPanelImage.texture = asText ? _statsWithoutLabels : _statsWithLabels;

            for (int row = 0; row < s_statsLabelIds.Length; row++)
            {
                SetStatsLine(StatsLabelLine + row, asText ? UWText.AllCaps(UWText.T(s_statsLabelIds[row])) : null,
                    UWClassicLayout.Stats.FirstRow + (row * UWClassicLayout.Stats.RowHeight), StatsAlignEnum.LeftAt, StatsLabelLeft, Color.black);
            }

            _statsModernShown = UWTextLabel.UseModernFont;
        }

        /// <summary>The font key's state the labels were drawn for.</summary>
        private bool _statsModernShown;

        /// <summary>Signature of the values shown on the stats page when it was last drawn.</summary>
        private int _statsSignature;

        /// <summary>The language the stats page was last drawn in (UWText.LanguageVersion).</summary>
        private int _statsLanguage = -1;

        /// <summary>
        /// Redraws the open stats page as soon as a shown value changes. In the original it
        /// updates while open - experience from exploring, hit points, mana. The signature keeps
        /// the text textures from being rebuilt every frame.
        /// </summary>
        internal void RefreshStatsIfChanged()
        {
            if (_turn.Side != UWPanelTurn.SideEnum.Stats || _ui._character == null)
                return;

            // Every number the page shows (UWCharacterSheet.Signature); and its words, the class and skill
            // names of the game's strings, when the language changed.
            int signature = BindSheet().Signature;

            if (signature == _statsSignature && _statsLanguage == UWText.LanguageVersion && _statsModernShown == UWTextLabel.UseModernFont)
                return;

            _statsSignature = signature;
            _statsLanguage = UWText.LanguageVersion;

            RefreshStats();
        }

        /// <summary>
        /// The skill list in the lower box of the stats page.
        ///
        /// Measured on the panel picture: the recessed box reaches from Y 63 to 104, that is
        /// exactly six rows in the same seven-pixel grid as the values above. The two
        /// paging buttons sit below at about Y 105 to 112.
        ///
        /// Twenty entries are shown: Attack and Defense, then the eighteen skills.
        /// Their names are in string block 2 from entry 32 on and match in order
        /// with UWSkill.
        /// </summary>
        private const float StatsSkillFirstRowY = UWClassicLayout.Stats.SkillFirstRow;

        private const int StatsSkillRows = UWClassicLayout.Stats.SkillRows;

        /// <summary>
        /// The two paging buttons. The VISIBLE symbols sit at about X 30 and 45,
        /// but the whole width up to the panel edge is clickable in the original - the left area reaches out
        /// to the left, the right one to the right.
        ///
        /// Read in ovr145_445 (the stats panel's click, whole): a click in the bottom
        /// 8 rows of the panel pages - left of x 37 BACK, from 37 on FORWARD, one skill per click,
        /// the offset clamped to 0..14.
        /// </summary>
        private static readonly Rect s_statsScrollUpRect = new Rect(UWClassicLayout.Stats.PageBack.X, UWClassicLayout.Stats.PageBack.Y,
            UWClassicLayout.Stats.PageBack.Width, UWClassicLayout.Stats.PageBack.Height);

        private static readonly Rect s_statsScrollDownRect = new Rect(UWClassicLayout.Stats.PageForward.X, UWClassicLayout.Stats.PageForward.Y,
            UWClassicLayout.Stats.PageForward.Width, UWClassicLayout.Stats.PageForward.Height);

        private void RefreshSkillList()
        {
            UWCharacterSheet sheet = BindSheet();

            for (int row = 0; row < StatsSkillRows; row++)
            {
                string name;
                string value;

                // Name and value of the entry at this row (UWCharacterSheet.TryGetSkill: the name
                // from UWCharacterText, the one home of the skill words; the live values).
                sheet.TryGetSkill(sheet.EntryAtRow(row), out name, out value);

                float y = StatsSkillFirstRowY + (row * UWClassicLayout.Stats.RowHeight);
                Color skillColour = UWUiKit.Colour(UWClassicLayout.Stats.SkillColour);

                SetStatsLine(9 + row, name, y, StatsAlignEnum.Left, 0f, skillColour);
                SetStatsLine(15 + row, value, y, StatsAlignEnum.Right, UWClassicLayout.Stats.ValueRight,
                    skillColour);
            }
        }

        /// <summary>Click on the two buttons below the list. Paging is by one
        /// row, as the original does (ovr145_445), with either button.</summary>
        private void UpdateStatsScrollClicks()
        {
            if (!_turn.IsAtRestOn(UWPanelTurn.SideEnum.Stats) || _statsRoot == null)
                return;

            if (!Input.Pointer.HasMouse || !(Input.Mouse.LeftPressed || Input.Mouse.RightPressed))
                return;

            Vector2 position = Input.Pointer.Position;

            int step = 0;

            if (IsInStatsRect(s_statsScrollUpRect, position))
                step = -1;
            else if (IsInStatsRect(s_statsScrollDownRect, position))
                step = 1;

            if (step == 0)
                return;

            // One entry per click, clamped to the list (UWCharacterSheet.PageSkills).
            _sheet.PageSkills(step);

            RefreshSkillList();
        }

        /// <summary>Is the pointer in a field of the stats page? Computed in
        /// panel coordinates, because the buttons have no hit areas of their own.</summary>
        private bool IsInStatsRect(Rect rect, Vector2 screenPos)
        {
            Vector2 local;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _statsRoot, screenPos, null, out local))
                return false;

            float y = -local.y;

            return local.x >= rect.x && local.x <= rect.x + rect.width
                && y >= rect.y && y <= rect.y + rect.height;
        }

        private enum StatsAlignEnum
        {
            Left,
            Right,
            Centred,

            /// <summary>From the left at the column given as the right edge's argument (the labels).</summary>
            LeftAt
        }

        /// <summary>One line on the stats page. The pictures are kept and only
        /// redrawn on changed text.</summary>
        private void SetStatsLine(int index, string text, float y, StatsAlignEnum align, float right)
        {
            SetStatsLine(index, text, y, align, right, UWUiKit.Colour(UWClassicLayout.Stats.ValueColour));
        }

        private void SetStatsLine(int index, string text, float y, StatsAlignEnum align,
            float right, Color colour)
        {
            if (_statsLines == null)
            {
                _statsLines = new RawImage[StatsLineCount];
            }

            if (index < 0 || index >= _statsLines.Length)
                return;

            if (_statsLines[index] == null)
            {
                GameObject statsLineObject = new GameObject("StatsLine" + index, typeof(RectTransform), typeof(RawImage));
                statsLineObject.transform.SetParent(_statsRoot, false);

                RectTransform rect = (RectTransform)statsLineObject.transform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);

                _statsLines[index] = statsLineObject.GetComponent<RawImage>();
                _statsLines[index].raycastTarget = false;
            }

            RawImage line = _statsLines[index];

            if (string.IsNullOrEmpty(text))
            {
                UWTextLabel.Hide(line);
                return;
            }

            UWFont font = _ui._uwData.GameData.Fonts.Get(UWFonts.FontType.Italic);

            if (font == null)
                return;

            // The texture is exactly as wide as the text. The renderer CENTRES the line
            // within the given width, so an estimated width (character count times font height plus two)
            // would make the padding right and left depend on the character count, and what got
            // right-aligned would be the texture, not the text - every line would need its own edge.
            // Example: for "18" the estimate was 18 pixels for 11 pixels of text.
            //
            // MeasureText counts one more spacing after the last character, which
            // is subtracted (UWTextRaster.TightWidth) - otherwise one pixel of padding would remain.
            //
            // The label asks UWTextTextures for a new picture only when the text changed, so
            // the old texture does not stay behind on every change (each HP or mana tick while the page is open).
            // The modern font is narrower than the pixel font and differs per letter: centred in the pixel width,
            // a line from the left would drift by its letters (MANA would stand left of STR), so the
            // lines from the left keep their left edge in it.
            bool centred = align != StatsAlignEnum.Left && align != StatsAlignEnum.LeftAt;

            UWTextLabel.Get(line).SetLine(font, text, UWTextRaster.TightWidth(font, text), colour, centred,
                _ui.TextureFilterMode, FontStyle.Italic);

            RectTransform lineRect = (RectTransform)line.transform;

            switch (align)
            {
                case StatsAlignEnum.Right:
                    lineRect.pivot = new Vector2(1f, 1f);
                    lineRect.anchoredPosition = new Vector2(right, -y);
                    break;

                case StatsAlignEnum.Centred:
                    lineRect.pivot = new Vector2(0.5f, 1f);
                    lineRect.anchoredPosition = new Vector2(PanelWidth * 0.5f, -y);
                    break;

                case StatsAlignEnum.LeftAt:
                    lineRect.pivot = new Vector2(0f, 1f);
                    lineRect.anchoredPosition = new Vector2(right, -y);
                    break;

                default:
                    lineRect.pivot = new Vector2(0f, 1f);
                    lineRect.anchoredPosition = new Vector2(UWClassicLayout.Stats.LabelLeft, -y);
                    break;
            }

            UWTextLabel.Get(line).Show();
        }

        /// <summary>Three header lines, six values, plus six skill names and their six
        /// values, and the six labels STR to EXP when they are text (StatsLabelLine).</summary>
        private const int StatsLineCount = 27;

        private RawImage[] _statsLines;

        /// <summary>Panel: the clicks on it and the running rotation. THE CHAIN HAS NO AREA OF ITS
        /// OWN: in the original it turns the panel from the flask area's middle
        /// columns (UWClickRules.FlaskAt, UWHudRunes.UpdateFlaskClicks) and from F7 (key 0x86
        /// in the key table).</summary>
        internal void Update()
        {
            // A CUTSCENE IS A MODAL LOOP in the original: nothing of the panel reacts. Otherwise a
            // click on the rune shelf would cast the prepared spell while a cutscene runs - the
            // cutscene's input lock reaches the world and the backpack, not the panel.
            UWIntroPlayer cutscene = _ui.Scene.IntroPlayer;

            if (cutscene != null && cutscene.IsPlaying)
                return;

            // As long as the map is open it is modal - no click gets past it.
            if (_ui.Map.IsMapVisible)
            {
                _ui.Map.Update();

                return;
            }

            // IN A CONVERSATION THE PANEL RESTS in the original: the options button, the chain, the runes, the
            // spell icons, the flasks and the stats scroll do not react (the compass is already out through
            // the conversation gate of UWWorldInputLoop).
            // Only a turn that is under way finishes; the backpack stays UWItemDrag's, trading
            // needs it.
            if (_ui.Scene.Screens.IsConversationOpen)
            {
                // THE INVENTORY SHOWS DURING A CONVERSATION whatever page was up before - the stats
                // page or the rune shelf - and afterwards that page is back, as in the
                // original. Switched without the turn, a turn under way is cut short.
                // The hold and the page to give back are UWPanelTurn's (HoldForConversation).
                UWPanelTurn.ConversationChange change = _turn.HoldForConversation();

                if (change.TurnCut)
                    RestTurnPictures();

                if (change.SideChanged)
                    ShowPanelSide();

                return;
            }

            if (_turn.ReleaseAfterConversation())
                ShowPanelSide();

            // BEFORE ANYTHING ELSE: as long as the options panel is open, the mouse belongs to it.
            if (_ui.Options.Update())
                return;

            if (_ui.Commands.Update())
                return;

            _ui.Runes.UpdateRuneClicks();
            _ui.Runes.UpdateSpellCast();
            _ui.Runes.UpdateSpellIconClicks();
            _ui.Runes.UpdateFlaskClicks();
            UpdateStatsScrollClicks();
            UpdatePanelRotation();
        }
    }
}
