using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE UI KIT: every canvas, picture, text and group of the uGUI interface is made here. One place makes the
    /// creation helpers, so a change of the text outline or of the canvas scaler touches one file. Where the parts
    /// differ, the difference is an explicit option, so nothing looks or behaves otherwise:
    ///   - a TEXT: TextStyle says the font (the modern one, or the interface font for the original's
    ///     character and stats pages), the effect (the parts' outline, the modern HUD's shadow, none
    ///     on the stats page and the pad hints), wrapping (the modern HUD's texts), whether it follows
    ///     the font chosen with F (UWUiFonts; the layout editor and the pad hints keep theirs) and
    ///     whether it starts hidden (the two original pages);
    ///   - a PICTURE starts hidden unless told otherwise: the leathers and slot circles a part shows
    ///     at once, the question box's buttons, the pad hints' glyphs, the Classic Wide frame and the
    ///     classic inventory's number labels start shown;
    ///   - the anchor and pivot: the modern parts place from the bottom-left corner (screen pixels, y
    ///     up), the modern HUD from its own corners, the classic screens from the top-left corner of
    ///     the 320x200 frame.
    ///
    /// A THIN CREATION HELPER on purpose: it makes Unity objects
    /// and sets them up, nothing else. What to show and where belongs in the engine-free tables and
    /// view models; the canvas orders come from UWUiSorting, the fonts from UWInterfaceFont, the
    /// colours from UWModernPalette.
    /// </summary>
    public static class UWUiKit
    {
        /// <summary>The modern parts' corner: anchored and pivoted bottom-left (screen pixels, y up).</summary>
        public static readonly Vector2 BottomLeft = Vector2.zero;

        /// <summary>The classic frame's corner: anchored and pivoted top-left (y down is negative).</summary>
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        public static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);

        /// <summary>A colour of the engine-free tables (UWClassicLayout) as Unity's.</summary>
        public static Color32 Colour(UWDataImport.UWData.UWColor32 colour)
        {
            return new Color32(colour.R, colour.G, colour.B, colour.A);
        }

        /// <summary>The parts' text outline, in screen pixels to the right and down.</summary>
        public const float OutlineDistance = 1.5f;

        /// <summary>The modern HUD's text shadow (at Unity's default distance of one pixel right and down).</summary>
        public static readonly Color HudShadow = new Color(0f, 0f, 0f, 0.8f);

        public enum TextEffectEnum
        {
            /// <summary>UWModernPalette.Outline at OutlineDistance: the parts' texts.</summary>
            Outline = 0,

            /// <summary>HudShadow: the modern HUD's texts.</summary>
            Shadow = 1,

            None = 2
        }

        public enum TextFontEnum
        {
            /// <summary>UWInterfaceFont.ModernOrInterface: the modern parts' font.</summary>
            Modern = 0,

            /// <summary>UWInterfaceFont.Font: the original's character and stats pages in the modern
            /// scheme.</summary>
            Interface = 1
        }

        /// <summary>How a text is made. The default (all fields zero) is the modern parts' text: the
        /// modern font, outlined, one line running over its rect, following the font chosen, shown.</summary>
        public struct TextStyle
        {
            public TextFontEnum Font;

            public TextEffectEnum Effect;

            /// <summary>Breaks lines at the rect's width (HorizontalWrapMode.Wrap) instead of running over it.</summary>
            public bool Wraps;

            /// <summary>Not registered with UWUiFonts, so the F toggle never changes it: the port's own
            /// tools keep the modern font (the layout editor), and the pad hints
            /// never follow it.</summary>
            public bool KeepsItsFont;

            public bool StartsHidden;
        }

        /// <summary>The modern parts' text (character and rune panels, bags, action bar, minimap,
        /// conversation, question box).</summary>
        public static readonly TextStyle PartText = default;

        /// <summary>The modern HUD's texts: a shadow instead of the outline, wrapping.</summary>
        public static readonly TextStyle HudText = new TextStyle { Effect = TextEffectEnum.Shadow, Wraps = true };

        /// <summary>The layout editor's labels: the port's tool keeps the modern font.</summary>
        public static readonly TextStyle EditorText = new TextStyle { KeepsItsFont = true };

        /// <summary>The original character page's numbers (counts, weight): the interface font,
        /// hidden until placed.</summary>
        public static readonly TextStyle PageText = new TextStyle { Font = TextFontEnum.Interface, StartsHidden = true };

        /// <summary>The original stats page's lines: the interface font without an outline, hidden
        /// until placed.</summary>
        public static readonly TextStyle StatsText = new TextStyle { Font = TextFontEnum.Interface, Effect = TextEffectEnum.None, StartsHidden = true };

        /// <summary>The gamepad hint strip's words: no outline, not following the font chosen.</summary>
        public static readonly TextStyle PadHintText = new TextStyle { Effect = TextEffectEnum.None, KeepsItsFont = true };

        // ------------------------------------------------- Canvases

        /// <summary>A canvas of the modern scheme: screen space, one canvas unit per screen pixel
        /// (the parts scale themselves, UWModernUi.PixelScale).</summary>
        public static Canvas CreateOverlayCanvas(Transform parent, string name, int sortingOrder)
        {
            GameObject uiObject = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            uiObject.transform.SetParent(parent, false);

            Canvas canvas = uiObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = uiObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            return canvas;
        }

        /// <summary>A canvas of the classic 320x200 screen, fitted whole into the window by the
        /// height, by the width when narrow (UWUiFit, kept up every frame by UWFitCanvas, which also
        /// sets the scaler at once when it wakes).</summary>
        public static Canvas CreateClassicCanvas(Transform parent, string name, int sortingOrder)
        {
            GameObject uiObject = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            uiObject.transform.SetParent(parent, false);

            Canvas canvas = uiObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            UWUiFit.Apply(uiObject.GetComponent<CanvasScaler>());
            uiObject.AddComponent<UWFitCanvas>();

            return canvas;
        }

        /// <summary>A canvas inside another one with an order of its own (overrideSorting): a layer
        /// that lies over or under other canvases, such as the modern HUD's view picture.</summary>
        public static Canvas CreateLayerCanvas(Transform parent, string name, int sortingOrder)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            uiObject.transform.SetParent(parent, false);

            Canvas canvas = uiObject.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;

            return canvas;
        }

        /// <summary>The 320x200 frame in a classic canvas' centre, at the classic screen's pixel
        /// proportion (UWPixelAspectFrame): the parts placed in it lie pixel-exactly on the original's
        /// pictures.</summary>
        public static RectTransform CreateClassicFrame(Transform canvas, string name)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform));
            uiObject.transform.SetParent(canvas, false);

            RectTransform frame = (RectTransform)uiObject.transform;
            uiObject.AddComponent<UWPixelAspectFrame>();
            frame.anchorMin = Centre;
            frame.anchorMax = Centre;
            frame.pivot = Centre;
            frame.sizeDelta = new Vector2(UWScreenUi.ScreenWidth, UWScreenUi.ScreenHeight);
            frame.anchoredPosition = Vector2.zero;

            return frame;
        }

        /// <summary>A plain colour over the whole of its parent (a black backdrop or cover).</summary>
        public static Image CreateBackdrop(Transform parent, string name, Color colour)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            uiObject.transform.SetParent(parent, false);

            Stretch((RectTransform)uiObject.transform);

            Image image = uiObject.GetComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;

            return image;
        }

        // ------------------------------------------------- Groups

        /// <summary>An empty group anchored and pivoted at corner (its size stays Unity's default
        /// until set).</summary>
        public static RectTransform CreateGroup(Transform parent, string name, Vector2 corner)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform));
            uiObject.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)uiObject.transform;
            rect.anchorMin = corner;
            rect.anchorMax = corner;
            rect.pivot = corner;

            return rect;
        }

        /// <summary>An empty group at the modern parts' bottom-left corner.</summary>
        public static RectTransform CreateGroup(Transform parent, string name)
        {
            return CreateGroup(parent, name, BottomLeft);
        }

        /// <summary>An empty group over the whole of its parent; its pivot stays Unity's default, the
        /// middle.</summary>
        public static RectTransform CreateStretchedGroup(Transform parent, string name)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform));
            uiObject.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)uiObject.transform;
            Stretch(rect);

            return rect;
        }

        /// <summary>A group that clips what reaches beyond it (RectMask2D), anchored and pivoted at
        /// corner.</summary>
        public static RectTransform CreateClipArea(Transform parent, string name, Vector2 corner)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform), typeof(RectMask2D));
            uiObject.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)uiObject.transform;
            rect.anchorMin = corner;
            rect.anchorMax = corner;
            rect.pivot = corner;

            return rect;
        }

        /// <summary>A clipping group of a modern part, at the bottom-left corner.</summary>
        public static RectTransform CreateClipArea(Transform parent, string name)
        {
            return CreateClipArea(parent, name, BottomLeft);
        }

        // ------------------------------------------------- Pictures

        /// <summary>A picture anchored at anchor and pivoted at pivot, never catching clicks;
        /// hidden until its texture is set unless startsShown.</summary>
        public static RawImage CreateRawImage(Transform parent, string name, Vector2 anchor, Vector2 pivot, bool startsShown = false)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            uiObject.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)uiObject.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;

            RawImage image = uiObject.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = startsShown;

            return image;
        }

        /// <summary>A picture of a modern part, at the bottom-left corner.</summary>
        public static RawImage CreateRawImage(Transform parent, string name, bool startsShown = false)
        {
            return CreateRawImage(parent, name, BottomLeft, BottomLeft, startsShown);
        }

        /// <summary>A picture of a classic screen with its top-left corner at (left, top) in the
        /// original's pixels, hidden until its texture is set.</summary>
        public static RawImage CreateRawImageAt(Transform parent, string name, int left, int top)
        {
            RawImage image = CreateRawImage(parent, name, TopLeft, TopLeft);
            image.rectTransform.anchoredPosition = new Vector2(left, -top);

            return image;
        }

        /// <summary>A sprite or plain colour anchored at anchor and pivoted at pivot, shown,
        /// never catching clicks.</summary>
        public static Image CreateImage(Transform parent, string name, Vector2 anchor, Vector2 pivot, Color colour)
        {
            GameObject uiObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            uiObject.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)uiObject.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;

            Image image = uiObject.GetComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;

            return image;
        }

        /// <summary>A sprite or plain colour of a modern part, at the bottom-left corner.</summary>
        public static Image CreateImage(Transform parent, string name, Color colour)
        {
            return CreateImage(parent, name, BottomLeft, BottomLeft, colour);
        }

        /// <summary>A sprite of a classic screen with its top-left corner at (left, top) in the
        /// original's pixels, hidden until its sprite is set.</summary>
        public static Image CreateImageAt(Transform parent, string name, int left, int top)
        {
            Image image = CreateImage(parent, name, TopLeft, TopLeft, Color.white);
            image.rectTransform.anchoredPosition = new Vector2(left, -top);
            image.enabled = false;

            return image;
        }

        /// <summary>A sprite or plain colour of the classic frame, top-left anchored, at the anchored
        /// position (x, y) - y negative downwards - and the size given.</summary>
        public static Image CreateFrameImage(Transform parent, string name, float x, float y, float width, float height, Color colour)
        {
            Image image = CreateImage(parent, name, TopLeft, TopLeft, colour);
            SetRect(image.rectTransform, x, y, width, height);

            return image;
        }

        // ------------------------------------------------- Texts

        /// <summary>
        /// A text anchored at anchor and pivoted at pivot, made as style says, never catching
        /// clicks. A text following the font chosen is registered with UWUiFonts right after its font
        /// is set (UWUiFonts keeps that font as its modern face; it takes the running game's font from UWModernUi.Data, both
        /// games).
        /// </summary>
        public static Text CreateText(Transform parent, string name, Vector2 anchor, Vector2 pivot, TextAnchor alignment,
            Color colour, TextStyle style)
        {
            GameObject uiObject = style.Effect == TextEffectEnum.Outline
                ? new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline))
                : style.Effect == TextEffectEnum.Shadow
                    ? new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow))
                    : new GameObject(name, typeof(RectTransform), typeof(Text));

            uiObject.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)uiObject.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;

            Text text = uiObject.GetComponent<Text>();
            text.font = style.Font == TextFontEnum.Interface ? UWInterfaceFont.Font : UWInterfaceFont.ModernOrInterface;

            if (!style.KeepsItsFont)
                UWUiFonts.Register(text);

            text.alignment = alignment;
            text.color = colour;
            text.raycastTarget = false;
            text.horizontalOverflow = style.Wraps ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            if (style.StartsHidden)
                text.enabled = false;

            if (style.Effect == TextEffectEnum.Outline)
            {
                Outline outline = uiObject.GetComponent<Outline>();
                outline.effectColor = UWModernPalette.Outline;
                outline.effectDistance = new Vector2(OutlineDistance, -OutlineDistance);
            }
            else if (style.Effect == TextEffectEnum.Shadow)
            {
                uiObject.GetComponent<Shadow>().effectColor = HudShadow;
            }

            return text;
        }

        /// <summary>A text of a modern part at the bottom-left corner, made as style says.</summary>
        public static Text CreateText(Transform parent, string name, TextAnchor alignment, Color colour, TextStyle style)
        {
            return CreateText(parent, name, BottomLeft, BottomLeft, alignment, colour, style);
        }

        /// <summary>A text of a modern part at the bottom-left corner (PartText).</summary>
        public static Text CreateText(Transform parent, string name, TextAnchor alignment, Color colour)
        {
            return CreateText(parent, name, BottomLeft, BottomLeft, alignment, colour, PartText);
        }

        // ------------------------------------------------- Placement

        /// <summary>Places a rect at its anchored position with its size.</summary>
        public static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Spreads a rect over the whole of its parent.</summary>
        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
