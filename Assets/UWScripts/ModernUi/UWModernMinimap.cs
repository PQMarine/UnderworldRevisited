using System.Collections.Generic;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S MINIMAP: a square at the top right, as
    /// wide as the opened character panel (UWModernPanel), which hides it while it is open.
    ///
    ///   - The map in the original's look - the parchment, the discovered tiles, the notes - as the
    ///     help window's map tab draws it (UWAutomapPictures), around the character, refreshed every half
    ///     second and on every step. Only with the map carried, as the real one.
    ///   - North up by default; turning with the view is an option of the layout editor's inspector
    ///     on the minimap (UWUserSettings.MinimapTurns).
    ///   - Zoom with the + and - on it and with the mouse wheel over it (UWUserSettings.MinimapZoom,
    ///     whole screen pixels per map pixel, so the pixels stay hard).
    ///   - A click on the map opens the big map, full screen as in the original (UWGameUI.OpenBigMap).
    ///   - The buttons need the free pointer (the right button), as everything clickable here.
    ///   - With the character panel PINNED it lies in the panel's head, without its own frame
    ///     (UWModernPanel.TryGetMinimapArea) - after the panel in the frame, so it follows at once.
    /// </summary>
    [DefaultExecutionOrder(UWUpdateOrder.ModernMinimap)]
    public class UWModernMinimap : UWSceneBehaviour
    {
        /// <summary>The layout in original pixels.</summary>
        public const int Size = 96;

        private const int Margin = 4;

        /// <summary>How many tiles across the default zoom shows.</summary>
        private const int DefaultTilesAcross = 16;

        private const int MinZoom = 1;

        private const int MaxZoom = 24;

        private const float RefreshSeconds = 0.5f;

        private const float ArrowSize = 6f;

        private const float ButtonSize = 7f;

        /// <summary>The map screen (BLNKMAP) the tiles and notes are placed on.</summary>
        private const float MapWidth = 320f;

        private const float MapHeight = 200f;

        private UWControlScheme _scheme;

        private UWHelpWindow _help;

        private Canvas _canvas;

        private RawImage _frame;

        private RectTransform _viewport;

        private RectTransform _content;

        private RawImage _parchment;

        private RawImage _tiles;

        private readonly List<RawImage> _notes = new List<RawImage>();

        private RawImage _arrow;

        private Text _north;

        private Text _level;

        private Text _noMap;

        private RawImage[] _buttons;

        private Text[] _buttonTexts;

        /// <summary>The frame's leather, built for the colours and backs (UWVersionedTexture).</summary>
        private readonly UWVersionedTexture _frameArt = new UWVersionedTexture();

        private Texture2D _arrowTexture;

        private Texture2D _discTexture;

        private float _scale = 1f;

        private Rect _rect;

        private readonly Rect[] _buttonRects = new Rect[2];

        private Vector2 _builtAt = new Vector2(-1f, -1f);

        private float _builtTime = -1f;

        private bool _shown;

        /// <summary>Drawn in the pinned character panel's head, over the panel - else on its own, under it.</summary>
        private bool _isInHead;

        protected override void Entered()
        {
            JoinPointer(UWPointerLayer.MinimapInHead, at => _isInHead && Contains(at));
            JoinPointer(UWPointerLayer.Minimap, at => !_isInHead && Contains(at));
        }

        private void OnDestroy()
        {
            _frameArt.Release();

            foreach (Texture2D texture in new[] { _arrowTexture, _discTexture })
            {
                if (texture != null)
                    Destroy(texture);
            }
        }

        private void Start()
        {
            _help = GetComponent<UWHelpWindow>();
            _scheme = GetComponentInParent<UWControlScheme>();
        }

        /// <summary>Whether the minimap is on screen: the modern HUD shows and the character panel
        /// is shut - or pinned with the minimap in its head (head, else zero).</summary>
        private bool IsShown(out Rect head)
        {
            head = Rect.zero;

            // Switched off in the layout editor (some will not want it at all) -
            // a choice of the own layout, the Modern preset shows it.
            if (Modern.Layout.IsMinimapHidden || !Modern.IsActive
                || !Modern.IsShowing)
                return false;

            UWModernPanel panel = Modern.Panel;

            if (panel != null && panel.TryGetMinimapArea(out head))
                return true;

            head = Rect.zero;

            // AN OPEN PANEL OVER IT hides it, wherever the two lie (else it shines
            // through the help and takes its clicks there) - the character panel and the rune panel.
            UWModernRunePanel runes = Modern.Runes;

            // Not in the layout editor: dragged near a panel there it would vanish.
            if (Modern.Layout.IsEditing)
                return true;

            // Only a minimap the player placed: at its default place it moves left of the open character
            // panel instead (a hidden minimap's place is not worked out anew and it would stay
            // hidden under the panel).
            if (_rect.width > 0f && panel != null && Modern.Layout.IsPlaced(UWModernLayout.ElementEnum.Minimap)
                && panel.OpenRect.Overlaps(_rect))
                return false;

            return !(_rect.width > 0f && runes != null && runes.IsOpen && runes.ScreenRect.Overlaps(_rect));
        }


        /// <summary>Where the minimap is on the screen, empty while hidden (the active spells keep left
        /// of it, UWModernHud).</summary>
        public Rect ScreenRect => _shown ? _rect : Rect.zero;

        /// <summary>Whether a screen point lies on the minimap - nothing goes into the world through it.</summary>
        public bool Contains(Vector2 pointer)
        {
            return _shown && _rect.Contains(pointer);
        }

        private int Zoom()
        {
            int zoom = Settings.MinimapZoom;

            if (zoom >= MinZoom)
                return Mathf.Clamp(zoom, MinZoom, MaxZoom);

            float inner = (Size - UWModernHudArt.LeatherLeft - UWModernHudArt.LeatherRight) * _scale;

            return Mathf.Clamp(Mathf.RoundToInt(inner / (DefaultTilesAcross * UWAutomapPictures.TilePixels)), MinZoom, MaxZoom);
        }

        private void SetZoom(int zoom)
        {
            int clampedZoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);

            if (Settings.MinimapZoom == clampedZoom)
                return;

            Settings.MinimapZoom = clampedZoom;
            Settings.Save();
        }

        // ------------------------------------------------- Input

        private void Update()
        {
            if (!_shown || _scheme == null || !_scheme.IsPointerFree || !Input.Pointer.HasMouse)
                return;

            if (Modern.IsMenuOpen || Input.IsTextEntryActive)
                return;

            Vector2 pointer = Input.Pointer.Position;

            if (!_rect.Contains(pointer) || !Scene.PointerLayers.Reaches(_isInHead ? UWPointerLayer.MinimapInHead : UWPointerLayer.Minimap))
                return;

            float wheel = Input.Pointer.Scroll.y;

            if (Mathf.Abs(wheel) > 0.01f)
                SetZoom(Zoom() + (wheel > 0f ? 1 : -1));

            UWControls controls = _scheme.Controls;

            if (controls == null || !controls.Player.CursorDrag.WasPressedThisFrame() || Modern.Pointer.PanelsHeld)
                return;

            // A thing on the pointer is not put down through the map (UWModernBags asks Contains).
            UWInventoryModel inventory = Modern.Inventory;

            if (inventory != null && inventory.CursorItem != null)
                return;

            if (_buttonRects[0].Contains(pointer))
                SetZoom(Zoom() + 1);
            else if (_buttonRects[1].Contains(pointer))
                SetZoom(Zoom() - 1);
            // The big map, as the original's full-screen one; without the map
            // carried the help's map tab.
            else if (Modern.Session.World.OpenMap())
                return;
            else if (Modern.Panel != null)
            {
                if (_help != null)
                    _help.ShowTab(UWHelpTabId.Map);

                Modern.Panel.Open(UWModernPanel.TabEnum.Help);
            }
        }

        // ------------------------------------------------- Drawing

        private void LateUpdate()
        {
            // Hidden with the interface (H, UWInterfaceHide) too.
            _shown = IsShown(out Rect head) && !Modern.InterfaceHide.IsHidden;

            if (!_shown)
            {
                if (_canvas != null)
                    _canvas.enabled = false;

                return;
            }

            if (_canvas == null)
                Build();

            _canvas.enabled = true;

            _isInHead = head.width > 0f;

            // Its own size and place (UWModernLayout, the layout editor) - not in the pinned panel's head.
            _scale = Modern.PixelScale * (_isInHead ? 1f : Modern.Layout.Scale(UWModernLayout.ElementEnum.Minimap));

            EnsureArt();

            float scale = _scale;
            float size = Size * scale;

            // Over the pinned panel, which shares the sorting order otherwise.
            _canvas.sortingOrder = _isInHead ? UWUiSorting.ModernMinimapInHead : UWUiSorting.ModernMinimap;
            _frame.enabled = !_isInHead;

            // The map's window inside the leather frame - or in the panel's head.
            float width = (Size - UWModernHudArt.LeatherLeft - UWModernHudArt.LeatherRight) * scale;
            float height = (Size - UWModernHudArt.LeatherTop - UWModernHudArt.LeatherBottom) * scale;

            if (_isInHead)
            {
                width = head.width;
                height = head.height;
                _rect = head;
                UWUiKit.SetRect(_viewport, head.x, head.y, width, height);
                Modern.Layout.Report(UWModernLayout.ElementEnum.Minimap, head);
            }
            else
            {
                float margin = Margin * Modern.PixelScale;
                Rect fallbackRect = new Rect(Screen.width - margin - size, Screen.height - margin - size, size, size);

                // LEFT OF THE CHARACTER PANEL'S HANDLE where that was moved up beside it (else the
                // minimap lies over the handle).
                Rect handle = Modern.Panel != null ? Modern.Panel.EdgeHandleRect : Rect.zero;

                if (handle.width > 0f && handle.yMin < fallbackRect.yMax && handle.yMax > fallbackRect.yMin)
                    fallbackRect.x = handle.xMin - margin - size;

                // LEFT OF THE OPEN CHARACTER PANEL where it reaches up to it, instead of hiding (the
                // parts make room); the active spells keep left of it in turn. A minimap
                // the player placed is still hidden by a panel over it.
                UWModernPanel openPanel = Modern.Panel;
                Rect open = openPanel != null ? openPanel.OpenRect : Rect.zero;

                // (Its tab row stands above it: about nine pixels of the UI's.)
                if (open.width > 0f && open.yMin < fallbackRect.yMax && open.yMax + (9f * Modern.PixelScale) > fallbackRect.yMin)
                    fallbackRect.x = Mathf.Min(fallbackRect.x, Mathf.Min(open.xMin, openPanel.LeftEdge) - margin - size);

                _rect = Modern.Layout.Place(UWModernLayout.ElementEnum.Minimap, fallbackRect);
                Modern.Layout.Report(UWModernLayout.ElementEnum.Minimap, _rect);
                UWUiKit.SetRect(_frame.rectTransform, _rect.x, _rect.y, size, size);
                UWUiKit.SetRect(_viewport, _rect.x + (UWModernHudArt.LeatherLeft * scale), _rect.y + (UWModernHudArt.LeatherBottom * scale),
                    width, height);
            }

            Vector2 centre = new Vector2(width * 0.5f, height * 0.5f);
            // The player's heading from the motion core, not the drawn camera.
            UWPlayerMotion motion = Scene.Session.PlayerState.Motion;
            float heading = motion != null ? Mathf.Repeat(UWUnits.AngleToDegrees(motion.CameraYaw), 360f) : 0f;
            bool turns = Settings.MinimapTurns;
            IUWMinimapPictures map = Modern.Session.World.Automap;
            bool hasMap = Modern.Session.World.CarriesMap && map != null && map.TryGetPlayerPixel(out Vector2 player);

            _content.gameObject.SetActive(hasMap);
            _arrow.enabled = hasMap;
            _noMap.enabled = !hasMap;
            _noMap.text = UWText.T("hud.minimap.no_map");
            _noMap.fontSize = Mathf.Max(10, Mathf.RoundToInt(4f * scale));
            UWUiKit.SetRect(_noMap.rectTransform, 0f, 0f, width, height);

            if (hasMap)
            {
                map.TryGetPlayerPixel(out player);
                LayoutMap(map, player, centre, turns ? heading : 0f);
            }

            // The character's arrow: it turns with the view on a north-up map, it points up on a
            // turning one.
            float arrow = ArrowSize * scale;

            _arrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _arrow.rectTransform.anchoredPosition = centre;
            _arrow.rectTransform.sizeDelta = new Vector2(arrow, arrow);
            _arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turns ? 0f : -heading);

            // North: at the top, or where north lies on a turning map.
            float north = turns ? heading * Mathf.Deg2Rad : 0f;
            float radius = (Mathf.Min(width, height) * 0.5f) - (4f * scale);
            Vector2 northAt = centre + new Vector2(-Mathf.Sin(north), Mathf.Cos(north)) * radius;

            _north.fontSize = Mathf.Max(10, Mathf.RoundToInt(4.5f * scale));
            _north.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _north.rectTransform.anchoredPosition = northAt;
            _north.rectTransform.sizeDelta = new Vector2(8f * scale, 8f * scale);

            _level.text = Scene.Level != null ? UWText.F("hud.minimap.level", Scene.LevelIndex + 1) : string.Empty;
            _level.fontSize = Mathf.Max(9, Mathf.RoundToInt(3.6f * scale));
            UWUiKit.SetRect(_level.rectTransform, 0f, scale, width - (2f * scale), 6f * scale);

            // + and - at the bottom left.
            float buttonSize = ButtonSize * scale;

            for (int button = 0; button < _buttons.Length; button++)
            {
                float x = (2f * scale) + (button * (buttonSize + scale));
                float y = 2f * scale;

                UWUiKit.SetRect(_buttons[button].rectTransform, x, y, buttonSize, buttonSize);
                // The disc's own rect: the sign is centred by its ink (UWCentredGlyph); a fixed nudge up
                // would put it too high.
                UWUiKit.SetRect(_buttonTexts[button].rectTransform, x, y, buttonSize, buttonSize);
                _buttonTexts[button].fontSize = Mathf.Max(10, Mathf.RoundToInt(5.5f * scale));
                _buttons[button].enabled = hasMap;
                _buttonTexts[button].enabled = hasMap;
                _buttonRects[button] = hasMap ? new Rect(_viewport.anchoredPosition.x + x, _viewport.anchoredPosition.y + y, buttonSize, buttonSize)
                    : Rect.zero;
            }
        }

        /// <summary>The parchment, the tiles and the notes, the character's tile in the middle,
        /// turned by turn degrees (counter-clockwise, so the heading points up) - the game's pictures
        /// (IUWMinimapPictures: the second game's tiles are the whole map screen, without a parchment).</summary>
        private void LayoutMap(IUWMinimapPictures map, Vector2 player, Vector2 centre, float turn)
        {
            int zoom = Zoom();

            if (player != _builtAt || Time.unscaledTime - _builtTime >= RefreshSeconds || _tiles.texture == null || Scene.Program.Script.BuildsMinimapEveryFrame)
            {
                _tiles.texture = map.BuildTiles(false);
                _builtAt = player;
                _builtTime = Time.unscaledTime;
            }

            Texture2D parchment = map.GetParchment();

            _parchment.texture = parchment;
            _parchment.enabled = parchment != null;

            // The content is the 320 x 200 map screen at the zoom, its pivot on the character.
            _content.pivot = new Vector2(player.x / MapWidth, 1f - (player.y / MapHeight));
            _content.anchoredPosition = centre;
            _content.sizeDelta = new Vector2(MapWidth * zoom, MapHeight * zoom);
            _content.localRotation = Quaternion.Euler(0f, 0f, turn);

            // The map at the original's pixel proportion (UWModernHudArt.PixelAspectX): narrowed in its
            // own space, so it turns with it; the pivot on the character keeps it in the middle.
            _content.localScale = new Vector3(UWModernHudArt.PixelAspectX, 1f, 1f);

            UWUiKit.SetRect(_parchment.rectTransform, 0f, 0f, MapWidth * zoom, MapHeight * zoom);

            Rect tiles = map.TilesRect;

            _tiles.enabled = _tiles.texture != null;
            UWUiKit.SetRect(_tiles.rectTransform, tiles.x * zoom, (MapHeight - tiles.y - tiles.height) * zoom, tiles.width * zoom,
                tiles.height * zoom);

            List<UWAutomapPictures.Note> notes = map.GetNotes();

            while (_notes.Count < notes.Count)
            {
                RawImage note = UWUiKit.CreateRawImage(_content, "Note");

                UWPixelArtUI.ApplyOriginal(note);
                _notes.Add(note);
            }

            for (int noteIndex = 0; noteIndex < _notes.Count; noteIndex++)
            {
                RawImage image = _notes[noteIndex];

                if (noteIndex >= notes.Count || notes[noteIndex].Texture == null)
                {
                    image.enabled = false;
                    continue;
                }

                UWAutomapPictures.Note note = notes[noteIndex];

                image.texture = note.Texture;
                image.enabled = true;
                UWUiKit.SetRect(image.rectTransform, note.TopLeft.x * zoom,
                    (MapHeight - note.TopLeft.y - note.Texture.height) * zoom,
                    note.Texture.width * zoom, note.Texture.height * zoom);
            }
        }

        private void EnsureArt()
        {
            UWArtStamp stamp = UWVersionedTexture.Backs();

            if (_frameArt.IsCurrent(stamp))
                return;

            _frame.texture = _frameArt.Set(stamp,
                UWModernHudArt.BuildPartLeather(Modern.BackOf(UWModernLayout.ElementEnum.Minimap), Modern.Data.GameData.Textures, Size, Size, Modern.Filter));

            if (_arrowTexture == null)
                _arrowTexture = PaintArrow(64);

            if (_discTexture == null)
                _discTexture = BuildDisc(64);

            _arrow.texture = _arrowTexture;

            foreach (RawImage button in _buttons)
                button.texture = _discTexture;
        }

        /// <summary>The character's arrow, pointing up: a light head with a dark rim.</summary>
        internal static Texture2D BuildArrow(int size)
        {
            return PaintArrow(size);
        }

        private static Texture2D PaintArrow(int size)
        {
            Color32[] pixels = new Color32[size * size];
            Vector2 tip = new Vector2(0.5f, 0.95f);
            Vector2 left = new Vector2(0.14f, 0.08f);
            Vector2 notch = new Vector2(0.5f, 0.3f);
            Vector2 right = new Vector2(0.86f, 0.08f);
            Color32 fill = new Color32(250, 236, 190, 255);
            Color32 rimColour = new Color32(40, 22, 10, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 at = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    bool inside = InArrow(at, tip, left, notch, right, 0f);
                    bool rim = !inside && InArrow(at, tip, left, notch, right, 0.06f);

                    pixels[(y * size) + x] = inside ? fill : rim ? rimColour : new Color32(0, 0, 0, 0);
                }
            }

            return UWTextureFactory.FromColours(pixels, size, size, FilterMode.Bilinear, TextureWrapMode.Clamp, "UWModernMinimap arrow");
        }

        /// <summary>Inside the arrow (two triangles meeting at the notch), grown by grow.</summary>
        private static bool InArrow(Vector2 at, Vector2 tip, Vector2 left, Vector2 notch, Vector2 right, float grow)
        {
            return InTriangle(at, tip, left, notch, grow) || InTriangle(at, tip, notch, right, grow);
        }

        private static bool InTriangle(Vector2 at, Vector2 a, Vector2 b, Vector2 c, float grow)
        {
            float ab = Edge(at, a, b);
            float bc = Edge(at, b, c);
            float ca = Edge(at, c, a);
            bool clockwise = Edge(c, a, b) < 0f;

            if (clockwise)
            {
                ab = -ab;
                bc = -bc;
                ca = -ca;
            }

            return ab >= -grow && bc >= -grow && ca >= -grow;
        }

        /// <summary>The signed distance of a point from the line through two points.</summary>
        private static float Edge(Vector2 at, Vector2 a, Vector2 b)
        {
            Vector2 direction = (b - a).normalized;

            return (direction.x * (at.y - a.y)) - (direction.y * (at.x - a.x));
        }

        /// <summary>A round button: dark leather with a gold rim, as the bags' number badges.</summary>
        private static Texture2D BuildDisc(int size)
        {
            Color32[] pixels = new Color32[size * size];
            float centre = (size - 1) * 0.5f;
            float radius = (size * 0.5f) - 3f;
            float rim = size * 0.055f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Mathf.Sqrt(((x - centre) * (x - centre)) + ((y - centre) * (y - centre)));
                    Color colour = Color.Lerp(UWModernPalette.BadgeFill, UWModernPalette.Gold, Mathf.Clamp01(distance - (radius - rim) + 0.5f));

                    colour.a = 1f - Mathf.Clamp01(distance - radius + 0.5f);
                    pixels[(y * size) + x] = colour;
                }
            }

            return UWTextureFactory.FromColours(pixels, size, size, FilterMode.Bilinear, TextureWrapMode.Clamp, "UWModernMinimap button");
        }

        // ------------------------------------------------- Building

        private void Build()
        {
            _canvas = UWUiKit.CreateOverlayCanvas(transform, "Modern minimap", UWUiSorting.ModernMinimap);

            RectTransform rootRect = (RectTransform)_canvas.transform;

            _frame = UWUiKit.CreateRawImage(rootRect, "Leather", true);
            UWPixelArtUI.Apply(_frame);

            _viewport = UWUiKit.CreateClipArea(rootRect, "Map window");

            // Only anchored here: its pivot follows the player's place, about which the map turns.
            GameObject content = new GameObject("Map", typeof(RectTransform));
            content.transform.SetParent(_viewport, false);
            _content = (RectTransform)content.transform;
            _content.anchorMin = Vector2.zero;
            _content.anchorMax = Vector2.zero;

            _parchment = UWUiKit.CreateRawImage(_content, "Parchment");
            _tiles = UWUiKit.CreateRawImage(_content, "Tiles");

            // Hard texels also when the map turns (UWPixelArtUI).
            // The map's pictures of the original follow the hallucination's palette; the leather frame is the port's.
            UWPixelArtUI.ApplyOriginal(_parchment);
            UWPixelArtUI.ApplyOriginal(_tiles);

            _arrow = UWUiKit.CreateRawImage(_viewport, "Character");

            _north = UWUiKit.CreateText(_viewport, "North", TextAnchor.MiddleCenter, UWModernPalette.Text);
            _north.text = "N";

            _level = UWUiKit.CreateText(_viewport, "Level", TextAnchor.LowerRight, UWModernPalette.Text);

            _noMap = UWUiKit.CreateText(_viewport, "No map", TextAnchor.MiddleCenter, UWModernPalette.Text);
            _noMap.text = UWText.T("hud.minimap.no_map");

            _buttons = new RawImage[2];
            _buttonTexts = new Text[2];

            string[] buttons = { "+", "−" };

            for (int button = 0; button < 2; button++)
            {
                _buttons[button] = UWUiKit.CreateRawImage(_viewport, "Zoom " + buttons[button]);
                _buttonTexts[button] = UWUiKit.CreateText(_viewport, "Zoom text", TextAnchor.MiddleCenter, UWModernPalette.Text);
                _buttonTexts[button].text = buttons[button];
                // The sign in the disc's middle by its ink, whatever the font (UWCentredGlyph).
                _buttonTexts[button].gameObject.AddComponent<UWCentredGlyph>();
            }
        }
    }
}
