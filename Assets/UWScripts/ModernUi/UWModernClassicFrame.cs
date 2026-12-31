using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// CLASSIC WIDE: the original's frame (MAIN.BYT) over the
    /// whole screen in the modern scheme - pulled to the screen's width at fixed cuts, the columns put
    /// in grown pixel by pixel (UWHudArt.BuildClassicWideFrame) -, the world in its hole, and the
    /// pieces freed for Classic+ at the frame's own places: the compass on its base, the power gem on
    /// its stand, the flasks on the right ledge, the rune hollow right of the compass, the active
    /// spell icons on the left stone by the dragon (as in the original), the message scroll
    /// along the bottom, the original's panel at the right (the character page; the stats page on the
    /// chain's pull between the flasks, as in the original; the rune tablet on the runes key), the
    /// conversation in the original's look over the view, and the dragons on the bars (UWHudDragons).
    /// The left command column stays as decoration (only the combat mode works). The modern parts - the heading strip,
    /// the minimap, the action bar, the bags' windows, the modern panels, the backs - stay away.
    ///
    /// GEOMETRY (UWModernClassicArea): a frame row is RowScale screen pixels (the screen's height over 200), a column
    /// RowScale times the original's pixel proportion (UWModernHudArt.PixelAspectX); the columns put in
    /// (Extra) fill the width. The elements take this as their size (UWModernLayout.Scale) and their
    /// places from UWModernClassicArea.TryGetPlace (UWModernLayout.Place), in the ORIGINAL'S coordinates shifted by their
    /// band's cuts (UWHudArt.ClassicWideShiftX), so they lie pixel for pixel on the frame. The camera
    /// renders into the classic scheme's area (UWGameUI: x 50 to 226, rows 17 to 138), widened, and
    /// the frame covers all of it but the hole.
    ///
    /// THE SECOND GAME'S FRAME: BYT.ARK block 4 cut by its own geometry
    /// (UWClassicWideGeometry - the right block moves whole, the ledge's hollows spread a quarter each), the camera in its
    /// view window at the original's angle (UWGameScreenUw2), its pieces at their places (the compass whole with the gem in
    /// it, the rune hollow, the active spells at their slots by the spells' hollow, the flasks on their stone, the scroll
    /// from its knobs, the pages at the panel), the gargoyle's eyes, the command bar drawn plain with the fight icon lit
    /// and working as the first game's column, the flasks' and the chain's clicks by its rule (UWClickAreasUw2.FlaskAtUw2);
    /// no dragons. THE PANEL SLIDES as the original's (UWPanelTurn.Slides): the pages moved right by the slide's
    /// columns (UWModernClassicArea.ApplySquash), the strip they leave in colour 1, the frame right of the panel laid over them so they end at
    /// its edge, the chain's pictures on their frames. THE CONVERSATION as the first game's: the frame stays wide, the
    /// original look's block over the view (UWConversationLook.Uw2Wide: a lower parchment, the answers' scroll of its own),
    /// the frame's scroll empty under it.
    /// </summary>
    public class UWModernClassicFrame : UWSceneBehaviour
    {
        /// <summary>Under the frame's picture: the weapon goes here, so the frame covers it below the hole.</summary>
        public Transform WeaponLayer { get; private set; }

        /// <summary>The panel (PANELS.GR 0 to 2, 83 x 114) and its edge picture (3), the chain's
        /// pictures (CHAINS.GR 0 to 7 between the flasks, 8 to 15 the short one above the panel) - as
        /// UWHudPanel.</summary>
        private const int PanelX = UWClassicLayout.Panel.Left;

        private const int PanelY = UWClassicLayout.Panel.Top;

        private const int PanelWidth = UWClassicLayout.Panel.Width;

        private const int PanelHeight = UWClassicLayout.Panel.Height;

        private const int ChainX = UWClassicLayout.Panel.ChainLeft;

        private const int ChainY = UWClassicLayout.Panel.ChainTop;

        private const int ShortChainY = UWClassicLayout.Panel.ShortChainTop;

        private const int ChainFrames = UWClassicLayout.Panel.ChainFrames;

        private const int ShortChainFirst = UWClassicLayout.Panel.ShortChainFirstFrame;

        private Canvas _canvas;

        private RawImage _image;

        /// <summary>The black right of the frame while it is narrowed for the help or kept at 4:3.</summary>
        private Image _gap;

        /// <summary>The black left of the frame kept at 4:3 (UWModernClassicArea.OffsetX).</summary>
        private Image _leftGap;

        /// <summary>The black below and above the frame in a narrow window (UWModernClassicArea.OffsetY).</summary>
        private Image _bottomGap;

        private Image _topGap;

        private RectTransform _dragonSpace;

        private UWHudDragons _dragons;

        /// <summary>The frame, built for the width and the colours (UWVersionedTexture).</summary>
        private readonly UWVersionedTexture _texture = new UWVersionedTexture();

        private UWClassicWideBuilder.ClassicWideFrame _frame;

        private int _extra = -1;

        // The panel's turn: when the next step comes (the steps are UWModernClassicArea.Turn's).
        private float _stepAt;

        private RawImage _panelBlack;

        private RawImage _panelPage;

        private RawImage _panelEdge;

        private RawImage _chainBlack;

        private RawImage _chain;

        private RawImage _shortChainBlack;

        private RawImage _shortChain;

        private Texture2D[] _pages;

        private Texture2D _edgeTexture;

        private Texture2D[] _chainTextures;

        private Texture2D[] _shortChainTextures;

        /// <summary>The widened frame's picture (the scroll builds its paper from its bottom rows).</summary>
        public UWPicture Picture => _frame != null ? _frame.Picture : null;

        /// <summary>The frame's places and the page in its panel.</summary>
        private UWModernClassicArea Area => Modern.ClassicArea;

        protected override void Entered()
        {
            JoinPointer(UWPointerLayer.ClassicFrame, IsOverFrame);
        }

        /// <summary>A new frame starts at rest: a turn under way is cut short.</summary>
        public void Init()
        {
            Area.Turn.Cancel();
            Area.Squash = 1f;
            Area.SlideColumns = 0;
        }

        /// <summary>Whether a screen point lies on the frame, not in its hole: no click goes into the
        /// world there (UWModernUi.IsOverUi).</summary>
        public bool IsOverFrame(Vector2 pointer)
        {
            return Area.IsActive && _canvas != null && _canvas.enabled && !Area.Hole.Contains(pointer);
        }

        // ------------------------------------------------- Drawing

        /// <summary>The dragons' canvas of their own - it draws even with the frame's switched off,
        /// so it is switched with it (else the dragons would stay in the Modern and Custom presets after
        /// Classic Wide had been chosen).</summary>
        private Canvas _dragonCanvas;

        private void SetShown(bool shown)
        {
            if (_canvas != null && _canvas.enabled != shown)
                _canvas.enabled = shown;

            if (_dragonCanvas != null && _dragonCanvas.enabled != shown)
                _dragonCanvas.enabled = shown;

            // The slide's cover is a canvas of its own as well: off with the frame (it shows only while sliding).
            if (!shown && _slideCoverCanvas != null)
                _slideCoverCanvas.enabled = false;
        }

        /// <summary>Once a frame from UWModernHud: shown with the HUD and in a conversation (the
        /// original keeps its frame there).</summary>
        public void Tick(bool shown)
        {
            if (!shown || !Area.IsActive || Modern.Session == null || Modern.Data == null)
            {
                SetShown(false);
                return;
            }

            if (_canvas == null)
                Build();

            EnsureTexture();

            if (_texture.Texture == null)
            {
                SetShown(false);
                return;
            }

            SetShown(true);

            RectTransform rect = _image.rectTransform;
            float offset = Area.OffsetX;

            float offsetY = Area.OffsetY;

            rect.anchoredPosition = new Vector2(offset, offsetY);
            rect.sizeDelta = new Vector2((UWModernClassicArea.FrameWidth + Area.Extra) * Area.ColumnScale, UWModernClassicArea.FrameHeight * Area.RowScale);

            // Black below and above a frame the width limits (UWModernClassicArea.OffsetY).
            _bottomGap.enabled = offsetY > 0.5f;
            _topGap.enabled = _bottomGap.enabled;

            if (_bottomGap.enabled)
            {
                UWUiKit.SetRect(_bottomGap.rectTransform, 0f, 0f, Screen.width, offsetY);
                UWUiKit.SetRect(_topGap.rectTransform, 0f, Area.TopY, Screen.width, Screen.height - Area.TopY);
            }

            // Black right of a frame narrowed for the help or kept at 4:3, and left of it at 4:3: the
            // camera draws only into the hole.
            float gap = Screen.width - Area.RightEdge;

            _gap.enabled = gap > 0.5f;

            if (_gap.enabled)
                UWUiKit.SetRect(_gap.rectTransform, Area.RightEdge, 0f, gap, Screen.height);

            _leftGap.enabled = offset > 0.5f;

            if (_leftGap.enabled)
                UWUiKit.SetRect(_leftGap.rectTransform, 0f, 0f, offset, Screen.height);

            // The dragons in the frame's own pixels: their pictures sized in them, the space scaled.
            _dragonSpace.localScale = new Vector3(Area.ColumnScale, Area.RowScale, 1f);
            _dragonSpace.anchoredPosition = new Vector2(offset, -offsetY);

            if (_dragons != null && !Modern.IsMapOpen && !Modern.IsConversationOpen)
                _dragons.Tick();

            // In a conversation the dragons go under it (GitHub issue 15: at 4:3 their heads covered the answers).
            int dragonOrder = Modern.IsConversationOpen ? UWUiSorting.ClassicWideDragonsTalking : UWUiSorting.ClassicWideDragons;

            if (_dragonCanvas != null && _dragonCanvas.sortingOrder != dragonOrder)
                _dragonCanvas.sortingOrder = dragonOrder;

            HoldForConversation();
            UpdateInput();
            UpdateTurn();
            UpdateFightIcon();
        }

        /// <summary>The fight icon lit (LFTI.GR 9 at 8/80, UWHudCommands) while the weapon is drawn,
        /// however it was drawn; the idle one is the frame's own.</summary>
        private void UpdateFightIcon()
        {
            if (Area.IsUw2)
            {
                UpdateCommandBarUw2();
                return;
            }

            bool lit = Modern.Session != null && Modern.Session.World.IsFightMode;

            if (lit && _fightLit == null)
                _fightLit = PictureTexture(UWTexture.TextureTypes.LFTI, FightLitArt);

            if (!lit || _fightLit == null)
            {
                _fightIcon.enabled = false;
                return;
            }

            Place(_fightIcon, _fightLit, FightX, FightY, _fightLit.width, _fightLit.height);
        }

        private const int FightLitArt = 9;

        private const int FightX = 8;

        private const int FightY = 80;

        private RawImage _fightIcon;

        private Texture2D _fightLit;

        /// <summary>
        /// THE SECOND GAME'S COMMAND BAR (decoration as the first game's column): the frame leaves its place black, so the bar
        /// is drawn plain (OPTB.GR 0 at 0xF3, row 171) with the right
        /// block, and while the weapon is drawn the fight icon lit over it (OPTB.GR 1's first icon, 26 x 15, as
        /// new_IconSelect copies it).
        /// </summary>
        private void UpdateCommandBarUw2()
        {
            if (_commandBarPlain == null)
                _commandBarPlain = OpaquePicture(UWTexture.TextureTypes.OPTB, 0, null);

            int x = UWClassicLayoutUw2.Commands.Left + Area.Geo.ShiftX(UWClassicLayoutUw2.Commands.Left, UWClassicLayoutUw2.Commands.Top, Area.Extra);

            if (_commandBarPlain != null)
                Place(_commandBar, _commandBarPlain, x, UWClassicLayoutUw2.Commands.Top, _commandBarPlain.width, _commandBarPlain.height);
            else
                _commandBar.enabled = false;

            bool lit = Modern.Session != null && Modern.Session.World.IsFightMode;

            if (lit && _fightLit == null)
                _fightLit = OpaquePicture(UWTexture.TextureTypes.OPTB, 1,
                    new UWRectInt(0, 0, UWClassicLayoutUw2.Commands.IconWidth, UWClassicLayoutUw2.Commands.IconHeight));

            if (!lit || _fightLit == null)
            {
                _fightIcon.enabled = false;
                return;
            }

            Place(_fightIcon, _fightLit, x, UWClassicLayoutUw2.Commands.Top, _fightLit.width, _fightLit.height);
        }

        private RawImage _commandBar;

        private Texture2D _commandBarPlain;

        /// <summary>A picture of the game's files whole and opaque (the second game's (0, 0, 4) black stays), cut to a
        /// rect when given, or null.</summary>
        private Texture2D OpaquePicture(UWTexture.TextureTypes type, int index, UWRectInt? cut)
        {
            UWTexture source = Find(type, index);

            if (source == null || source.Width <= 0 || source.Height <= 0)
                return null;

            UWPicture picture = UWPicture.FromOpaque(source);

            if (cut.HasValue)
                picture = picture.Crop(cut.Value);

            return UWTextureFactory.FromPicture(picture, Modern.Filter, "UWModernClassicFrame " + type + " " + index);
        }

        private void Build()
        {
            // Under the HUD's parts (40) and the conversation (39).
            _canvas = UWUiKit.CreateOverlayCanvas(transform, "Classic wide frame", UWUiSorting.ClassicWideFrame);

            // The weapon's layer first, so the frame lies over it.
            WeaponLayer = UWUiKit.CreateStretchedGroup(_canvas.transform, "Weapon layer");

            _image = UWUiKit.CreateRawImage(_canvas.transform, "Frame", true);
            UWPixelArtUI.Apply(_image);

            _gap = UWUiKit.CreateImage(_canvas.transform, "Help gap", Color.black);
            _gap.raycastTarget = false;

            _leftGap = UWUiKit.CreateImage(_canvas.transform, "Left gap", Color.black);
            _leftGap.raycastTarget = false;

            _bottomGap = UWUiKit.CreateImage(_canvas.transform, "Bottom gap", Color.black);
            _bottomGap.raycastTarget = false;

            _topGap = UWUiKit.CreateImage(_canvas.transform, "Top gap", Color.black);
            _topGap.raycastTarget = false;

            // The dragons over the parts (the rune hollow lies under the right one's head): a canvas of their own above the HUD's.
            _dragonCanvas = UWUiKit.CreateLayerCanvas(_canvas.transform, "Dragons", UWUiSorting.ClassicWideDragons);

            _dragonSpace = (RectTransform)_dragonCanvas.transform;
            _dragonSpace.anchorMin = UWUiKit.TopLeft;
            _dragonSpace.anchorMax = UWUiKit.TopLeft;
            _dragonSpace.pivot = UWUiKit.TopLeft;
            _dragonSpace.sizeDelta = Vector2.zero;

            // The turn's pictures in a space of their own, in the frame's pixels as the dragons'.
            _turnSpace = UWUiKit.CreateGroup(_canvas.transform, "Panel turn", UWUiKit.TopLeft);
            _turnSpace.sizeDelta = Vector2.zero;

            _panelBlack = TurnImage("Panel black", new Vector2(0f, 1f), Color.black);
            _panelPage = TurnImage("Panel page", new Vector2(0.5f, 1f), Color.white);
            _panelEdge = TurnImage("Panel edge", new Vector2(0.5f, 1f), Color.white);
            _chainBlack = TurnImage("Chain black", new Vector2(0f, 1f), Color.black);
            _chain = TurnImage("Chain", new Vector2(0f, 1f), Color.white);
            _shortChainBlack = TurnImage("Short chain black", new Vector2(0f, 1f), Color.black);
            _shortChain = TurnImage("Short chain", new Vector2(0f, 1f), Color.white);
            _commandBar = TurnImage("Command bar", new Vector2(0f, 1f), Color.white);
            _commandBar.enabled = false;

            // Over the pages while the second game's panel slides (UpdateSlideUw2): the frame right of the panel.
            _slideCoverCanvas = UWUiKit.CreateLayerCanvas(_canvas.transform, "Slide cover", UWUiSorting.ClassicWideSlideCover);
            UWUiKit.Stretch((RectTransform)_slideCoverCanvas.transform);
            _slideCover = UWUiKit.CreateRawImage(_slideCoverCanvas.transform, "Frame right of the panel", true);
            UWPixelArtUI.Apply(_slideCover);
            _slideCover.raycastTarget = false;
            _slideCoverGap = UWUiKit.CreateImage(_slideCoverCanvas.transform, "Black right of the frame", Color.black);
            _slideCoverGap.raycastTarget = false;
            _slideCoverCanvas.enabled = false;
            _fightIcon = TurnImage("Fight icon", new Vector2(0f, 1f), Color.white);
        }

        private RectTransform _turnSpace;

        private RawImage TurnImage(string name, Vector2 pivot, Color colour)
        {
            RawImage image = UWUiKit.CreateRawImage(_turnSpace, name, UWUiKit.TopLeft, pivot);
            image.color = colour;
            UWPixelArtUI.Apply(image);

            return image;
        }

        /// <summary>A picture of the game's files as a texture (rows bottom-up), or null.</summary>
        private Texture2D PictureTexture(UWTexture.TextureTypes type, int index)
        {
            UWTexture source = Find(type, index);

            if (source == null || source.Width <= 0 || source.Height <= 0)
                return null;

            return UWTextureFactory.FromTexture(source, Modern.Filter, "UWModernClassicFrame " + type + " " + index,
                TextureWrapMode.Clamp);
        }

        /// <summary>A picture of the game's files, or null (UWTextures.Find; no data, no picture).</summary>
        private UWTexture Find(UWTexture.TextureTypes type, int index)
        {
            return Modern.Data != null && Modern.Data.GameData.Textures != null ? Modern.Data.GameData.Textures.Find(type, index) : null;
        }

        private void EnsureTurnArt()
        {
            if (_pages != null)
                return;

            _pages = new[] { PictureTexture(UWTexture.TextureTypes.PANELS, 0), PictureTexture(UWTexture.TextureTypes.PANELS, 2), PictureTexture(UWTexture.TextureTypes.PANELS, 1) };
            _edgeTexture = PictureTexture(UWTexture.TextureTypes.PANELS, 3);
            _chainTextures = new Texture2D[ChainFrames];
            _shortChainTextures = new Texture2D[ChainFrames];

            for (int frame = 0; frame < ChainFrames; frame++)
            {
                _chainTextures[frame] = PictureTexture(UWTexture.TextureTypes.CHAINS, frame);
                _shortChainTextures[frame] = PictureTexture(UWTexture.TextureTypes.CHAINS, ShortChainFirst + frame);
            }
        }

        /// <summary>
        /// THE INVENTORY SHOWS DURING A CONVERSATION, as on the classic panel (UWHudPanel): the stats page or the
        /// rune tablet gives way to the character
        /// page without a turn, a turn under way is cut short, and afterwards the page from before is
        /// back. In a conversation one cannot turn the panel or open the rune
        /// bag, so the inventory must show for the trade.
        /// The hold is UWPanelTurn's, the classic panel's.
        /// </summary>
        private void HoldForConversation()
        {
            if (Modern.IsConversationOpen)
            {
                if (Area.Turn.HoldForConversation().TurnCut)
                {
                    Area.Squash = 1f;
                    Area.SlideColumns = 0;
                }

                return;
            }

            Area.Turn.ReleaseAfterConversation();
        }

        /// <summary>Starts the panel's turn to a page, as the original's chain does (UWHudPanel).</summary>
        internal void TurnPageTo(UWModernClassicArea.PageEnum page)
        {
            // The second game's panel slides (UWPanelTurn.Slides), the first game's turns.
            if (!Area.Turn.IsTurning)
                Area.Turn.Slides = Area.Geo.PanelSlides;

            if (!Area.Turn.Begin((UWPanelTurn.SideEnum)page))
                return;

            _stepAt = Time.unscaledTime;
        }

        /// <summary>
        /// THE PANEL'S TURN, as the classic scheme's (UWHudPanel.UpdatePanelRotation): eight steps of
        /// UWClassicLayout.Panel.TurnStepSeconds, the page's width the cosine over 180 degrees, in the middle
        /// step the panel's edge picture and the page turned; the chain turns along in its own
        /// pictures. Under the turning page the panel's place is black (the frame has the inventory's
        /// circles baked in). The pages themselves hide meanwhile (UWModernClassicArea.IsTurning).
        /// </summary>
        private void UpdateTurn()
        {
            _turnSpace.localScale = new Vector3(Area.ColumnScale, Area.RowScale, 1f);
            _turnSpace.anchoredPosition = new Vector2(Area.OffsetX, -Area.OffsetY);

            // THE SECOND GAME'S PANEL SLIDES (UW2 plan stage U7 step 2b).
            if (Area.IsUw2)
            {
                UpdateSlideUw2();
                return;
            }

            if (!Area.Turn.IsTurning)
            {
                _panelBlack.enabled = false;
                _panelPage.enabled = false;
                _panelEdge.enabled = false;
                _chainBlack.enabled = false;
                _chain.enabled = false;
                _shortChainBlack.enabled = false;
                _shortChain.enabled = false;
                return;
            }

            EnsureTurnArt();

            if (Time.unscaledTime >= _stepAt)
            {
                // The step's picture and the page's flip on the edge step: UWPanelTurn.Advance.
                UWPanelTurn.Frame frame = Area.Turn.Advance();

                if (frame.Finished)
                {
                    Area.Squash = 1f;
                    UpdateTurn();
                    return;
                }

                _stepAt = Time.unscaledTime + UWClassicLayout.Panel.TurnStepSeconds;

                bool edge = frame.OnEdge;
                float x = PanelX + Area.Extra;

                // The page itself is squeezed (UWModernClassicArea.ApplySquash); on its edge it is gone.
                Area.Squash = frame.Scale;

                Place(_panelBlack, null, x, PanelY, PanelWidth, PanelHeight);
                _panelPage.enabled = false;

                Place(_panelEdge, _edgeTexture, x + (PanelWidth * 0.5f), PanelY, _edgeTexture != null ? _edgeTexture.width : 0f,
                    _edgeTexture != null ? _edgeTexture.height : 0f);
                _panelEdge.enabled = edge && _edgeTexture != null;

                PlaceChain(_chainBlack, _chain, _chainTextures[frame.ChainFrame], ChainX + Area.Extra, ChainY);
                PlaceChain(_shortChainBlack, _shortChain, _shortChainTextures[frame.ChainFrame], ChainX + Area.Extra, ShortChainY);
            }
        }

        /// <summary>
        /// THE SECOND GAME'S PANEL SLIDE (do_panel_frame, UWPanelTurn.Slides; UW2 plan stage U7 step 2b): a frame each
        /// PanelSlide.FrameSeconds on the unscaled clock, the first at once; the page shown moved by the frame's columns
        /// (UWModernClassicArea.ApplySquash), under it the panel's place in colour 1 (the strip the page leaves), over it the frame right of the
        /// panel and black to the screen's edge (the original's page ends at the panel's edge); the chain's picture of the
        /// last frame that drew one, kept after the slide as the classic screen keeps it.
        /// </summary>
        private void UpdateSlideUw2()
        {
            _panelEdge.enabled = false;
            _chainBlack.enabled = false;
            _shortChainBlack.enabled = false;
            _shortChain.enabled = false;

            if (Area.Turn.IsTurning && Time.unscaledTime >= _stepAt)
            {
                EnsureSlideArtUw2();

                UWPanelTurn.Frame frame = Area.Turn.Advance();

                if (frame.Finished)
                    Area.SlideColumns = 0;
                else
                {
                    _stepAt = Time.unscaledTime + UWClassicLayoutUw2.PanelSlide.FrameSeconds;
                    Area.SlideColumns = frame.Offset;

                    if (frame.ChainFrame >= 0 && frame.ChainFrame < _slideChains.Length)
                        _slideChain = _slideChains[frame.ChainFrame];
                }
            }

            Area.Squash = 1f;

            int shift = Area.Geo.ShiftX(UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, Area.Extra);
            bool sliding = Area.Turn.IsTurning;

            if (_slideChain != null)
                Place(_chain, _slideChain, UWClassicLayoutUw2.PanelSlide.ChainLeft + shift, UWClassicLayoutUw2.PanelSlide.ChainTop,
                    _slideChain.width, _slideChain.height);
            else
                _chain.enabled = false;

            if (!sliding)
            {
                _panelBlack.enabled = false;
                _panelPage.enabled = false;
                _slideCoverCanvas.enabled = false;
                return;
            }

            // The panel's place in colour 1 under the page.
            _panelBlack.color = PaletteColour(UWClassicLayoutUw2.PanelSlide.StripColour);
            Place(_panelBlack, null, UWClassicLayoutUw2.Panel.Left + shift, UWClassicLayoutUw2.Panel.Top, _slidePageWidth, _slidePageHeight);
            _panelPage.enabled = false;

            // The frame right of the panel over the page, and black on to the screen's edge.
            int right = UWClassicLayoutUw2.Panel.Left + _slidePageWidth;
            int top = UWClassicLayoutUw2.Panel.Top;
            int width = UWModernClassicArea.FrameWidth + Area.Extra;
            float left = Area.X(right, top);
            float bottom = Area.Top(top + _slidePageHeight);

            _slideCoverCanvas.enabled = true;
            _slideCover.texture = _image.texture;
            _slideCover.uvRect = new Rect((right + shift) / (float)width, (UWModernClassicArea.FrameHeight - top - _slidePageHeight) / (float)UWModernClassicArea.FrameHeight,
                (width - right - shift) / (float)width, _slidePageHeight / (float)UWModernClassicArea.FrameHeight);
            UWUiKit.SetRect(_slideCover.rectTransform, left, bottom, Area.RightEdge - left, _slidePageHeight * Area.RowScale);
            UWUiKit.SetRect(_slideCoverGap.rectTransform, Area.RightEdge, bottom, Mathf.Max(0f, Screen.width - Area.RightEdge), _slidePageHeight * Area.RowScale);
        }

        /// <summary>The slide's pictures: CHAINS.GR 0 to 3 opaque, the page's size (PANELS.GR 0).</summary>
        private void EnsureSlideArtUw2()
        {
            if (_slideChains != null)
                return;

            _slideChains = new Texture2D[UWClassicLayoutUw2.PanelSlide.ChainFrames.Length];

            for (int at = 0; at < _slideChains.Length; at++)
                _slideChains[at] = OpaquePicture(UWTexture.TextureTypes.CHAINS, at, null);

            UWTexture page = null;

            try
            {
                page = Modern.Data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.PANELS, 0);
            }
            catch
            {
            }

            _slidePageWidth = page != null ? page.Width : UWStatsPageGeometry.Of(Modern.Data.GameData.Textures).PageWidth;
            _slidePageHeight = page != null ? page.Height : UWTextures.Uw2PanelEdgeHeight;
        }

        /// <summary>A colour of the game's first palette.</summary>
        private Color PaletteColour(int index)
        {
            UWPalette palette = Modern.Data != null && Modern.Data.GameData.Palettes != null ? Modern.Data.GameData.Palettes.GetPalette(0) : null;
            UWColor32 colour = palette != null ? palette.GetUWColor(index) : new UWColor32(0, 0, 0, 255);

            return new Color32(colour.R, colour.G, colour.B, 255);
        }

        private Texture2D[] _slideChains;

        private Texture2D _slideChain;

        private int _slidePageWidth;

        private int _slidePageHeight;

        private Canvas _slideCoverCanvas;

        private RawImage _slideCover;

        private Image _slideCoverGap;

        private static void Place(RawImage image, Texture2D texture, float x, float y, float width, float height)
        {
            if (texture != null)
                image.texture = texture;

            image.enabled = true;

            RectTransform rect = image.rectTransform;

            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void PlaceChain(RawImage black, RawImage chain, Texture2D texture, float x, float y)
        {
            if (texture == null)
            {
                black.enabled = false;
                chain.enabled = false;
                return;
            }

            Place(black, null, x, y, texture.width, texture.height);
            Place(chain, texture, x, y, texture.width, texture.height);
        }

        /// <summary>The frame for the screen's width, built anew when the width or the colour help
        /// changes; the dragons with it (the right one moves with the right bar).</summary>
        private void EnsureTexture()
        {
            int extra = Area.Extra;

            UWArtStamp stamp = UWVersionedTexture.Colours(extra);

            if (_texture.IsCurrent(stamp))
                return;

            _image.texture = _texture.Set(stamp, UWModernHudArt.BuildClassicWideFrame(Modern.Data.GameData.Textures, extra, Modern.Filter, out _frame));

            if (Area.Geo.HasDragons && (_extra != extra || _dragons == null))
            {
                for (int at = _dragonSpace.childCount - 1; at >= 0; at--)
                    Destroy(_dragonSpace.GetChild(at).gameObject);

                _dragons?.Release();
                _dragons = new UWHudDragons(_dragonSpace, Modern.Session.Art.DragonSprite, extra);
            }

            _extra = extra;
        }

        /// <summary>The runes key turns the panel to the tablet and back; a click with the pointer free
        /// on the flasks' area does what the original's does (UWClickRules.Flasks, FlaskAt): the
        /// vitality's or the mana's message, the chain's pull the turn to the stats - and from any
        /// other page back to the inventory.</summary>
        private void UpdateInput()
        {
            UWControlScheme scheme = Scene.ControlScheme;
            UWModernHud hud = Modern.Hud;

            if (scheme == null || scheme.IsUIModalOpen || Input.IsTextEntryActive || hud == null || hud.IsOpen
                || Modern.IsConversationOpen)
                return;

            UWControls controls = scheme.Controls;

            if (controls != null && controls.Player.ModernRunes.WasPressedThisFrame())
                TurnPageTo((UWModernClassicArea.PageEnum)Area.Turn.RuneBagTarget);

            if (!Modern.Pointer.IsFree || !Input.Pointer.HasMouse || (!Input.Mouse.LeftPressed && !Input.Mouse.RightPressed)
                || Modern.Pointer.PanelsHeld || !Scene.PointerLayers.Reaches(UWPointerLayer.InventoryPage))
                return;

            // The original's point: right of both cuts in these rows, so Extra columns off; rows from
            // the bottom, as the click table counts.
            Vector2 pointer = Input.Pointer.Position - new Vector2(Area.OffsetX, Area.OffsetY);
            int x = Mathf.FloorToInt(pointer.x / Area.ColumnScale) - Area.Extra;
            int y = Mathf.FloorToInt(pointer.y / Area.RowScale);

            if (Area.IsUw2)
            {
                ClickUw2(x, y);
                return;
            }

            // THE LEFT COMMAND COLUMN (decoration, only the fight works): its
            // area as the original's (UWClickRules.CommandIcons, CommandIconAt), left of every cut;
            // the fight icon draws or sheathes the weapon as the combat key does, with the left button.
            int leftX = Mathf.FloorToInt(pointer.x / Area.ColumnScale);
            UWClickRules.Area icons = UWClickRules.CommandIcons;

            if (icons.Contains(leftX, y))
            {
                if (Input.Mouse.LeftPressed && UWClickRules.CommandIconAt(y - icons.Y0) == UWCommandMode.Fight
                    && Modern.Session != null && !Scene.IsRoaming)
                    Modern.Session.World.ToggleFightMode();

                return;
            }

            UWClickRules.Area area = UWClickRules.Flasks;

            if (!area.Contains(x, y))
                return;

            UWClickRules.FlaskPart part = UWClickRules.FlaskAt(x - area.X0, y - area.Y0);

            if (part == UWClickRules.FlaskPart.Chain)
                TurnPageTo((UWModernClassicArea.PageEnum)Area.Turn.ChainTarget);
            else if (Modern.Session != null)
                Modern.Session.Character.DescribeFlask(part);
        }

        /// <summary>
        /// THE SECOND GAME'S CLICKS on the right block (its columns extra off, rows from the bottom): the command bar as
        /// decoration but for the fight icon, which draws or sheathes the weapon with the left button
        /// as the first game's column does; the flasks' area by the classic screen's rule
        /// (UWClickAreasUw2.FlaskAtUw2) - the vitality's or the mana's words, the chain's pull the turn to the stats and back.
        /// </summary>
        private void ClickUw2(int x, int y)
        {
            int icon = UWClickAreasUw2.CommandIconAtUw2(x, UWModernClassicArea.FrameHeight - 1 - y);

            if (icon >= 0)
            {
                if (Input.Mouse.LeftPressed && icon == UWClickAreasUw2.FightIconUw2 && Modern.Session != null && !Scene.IsRoaming)
                    Modern.Session.World.ToggleFightMode();

                return;
            }

            if (!UWClickAreasUw2.IsInFlasksUw2(x, y))
                return;

            UWClickRules.FlaskPart part = UWClickAreasUw2.FlaskAtUw2(x - UWClassicLayoutUw2.FlaskClicks.Left, y - UWClassicLayoutUw2.FlaskClicks.BottomY);

            if (part == UWClickRules.FlaskPart.Chain)
                TurnPageTo((UWModernClassicArea.PageEnum)Area.Turn.ChainTarget);
            else if (part != UWClickRules.FlaskPart.None && Modern.Session != null)
                Modern.Session.Character.DescribeFlask(part);
        }
    }
}
