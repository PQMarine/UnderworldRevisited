using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN HUD'S FRAMES as Unity textures. The pictures themselves - the leather, the slot
    /// circle, the stone shelf, the heading strip with the gargoyle, the paperdoll page, the keep
    /// masks of the flasks and the gem - are composed engine-free in UWHudArt (reusable for UW2 or
    /// another engine); here they only become textures,
    /// with the colour help applied (UWTextureFactory.FromPicture). Callers rebuild
    /// when UWColourVision.Version changes.
    /// </summary>
    public static class UWModernHudArt
    {
        public const int LeatherLeft = UWHudArt.LeatherLeft;

        public const int LeatherRight = UWHudArt.LeatherRight;

        public const int LeatherTop = UWHudArt.LeatherTop;

        public const int LeatherBottom = UWHudArt.LeatherBottom;

        public const int SlotSize = UWHudArt.SlotSize;

        public const int PaperdollPageWidth = UWHudArt.PaperdollPageWidth;

        public const int PaperdollShift = UWHudArt.PaperdollShift;

        public const int StripHeight = UWHudArt.StripHeight;

        public const int StripClosedWidth = UWHudArt.StripClosedWidth;

        public const int StripMinOpenHalf = UWHudArt.StripMinOpenHalf;

        public const int BrandTop = UWHudArt.BrandTop;

        public const int EyesLeftInBrand = UWHudArt.EyesLeftInBrand;

        public const int EyesTopInBrand = UWHudArt.EyesTopInBrand;

        /// <summary>The paperdoll page's place in MAIN.BYT (rows from the top).</summary>
        public static readonly RectInt PaperdollPage = new RectInt(UWHudArt.PaperdollPage.X, UWHudArt.PaperdollPage.Y,
            UWHudArt.PaperdollPage.Width, UWHudArt.PaperdollPage.Height);

        /// <summary>Where the shelf picture puts the flasks and the gem, top-left corners in its
        /// own pixels, rows counted from the top.</summary>
        public struct ShelfLayout
        {
            public Vector2Int HealthFlask;

            public Vector2Int ManaFlask;

            public Vector2Int Gem;

            public int Width;

            public int Height;
        }

        public static int PageColumnToMain(int column)
        {
            return UWHudArt.PageColumnToMain(column);
        }

        public static int BrandLeft(int width, int openHalf)
        {
            return UWHudArt.BrandLeft(width, openHalf);
        }

        public static Texture2D BuildLeather(UWTextures textures, int width, int height, FilterMode filter, int variant = 0)
        {
            return ToTexture(UWHudArt.BuildLeather(textures, width, height, variant), filter, "UWModernHudArt leather");
        }

        public static Texture2D BuildLeatherTab(UWTextures textures, int width, int height, FilterMode filter)
        {
            return ToTexture(UWHudArt.BuildLeatherTab(textures, width, height), filter, "UWModernHudArt tab");
        }

        public static Texture2D BuildPaperdollPage(UWTextures textures, FilterMode filter)
        {
            return ToTexture(UWHudArt.BuildPaperdollPage(textures), filter, "UWModernHudArt paperdoll");
        }

        public static Texture2D BuildHeadingStrip(UWTextures textures, int width, int openHalf, FilterMode filter,
            int closedWidth = UWHudArt.StripClosedWidth)
        {
            return ToTexture(UWHudArt.BuildHeadingStrip(textures, width, openHalf, closedWidth), filter, "UWModernHudArt heading strip");
        }

        public static Texture2D BuildHeadingStripWithBrandAt(UWTextures textures, int width, int brandLeft, FilterMode filter)
        {
            return ToTexture(UWHudArt.BuildHeadingStripWithBrandAt(textures, width, brandLeft), filter, "UWModernHudArt heading strip");
        }

        public static Texture2D BuildSlotCircle(UWTextures textures, FilterMode filter)
        {
            return ToTexture(UWHudArt.BuildSlotCircle(textures), filter, "UWModernHudArt slot");
        }

        public static Texture2D BuildShelf(UWTextures textures, FilterMode filter, out ShelfLayout layout, bool gemApart = false)
        {
            UWPicture shelf = UWHudArt.BuildShelf(textures, out UWShelfBuilder.ShelfLayout built, gemApart);

            layout = new ShelfLayout
            {
                HealthFlask = new Vector2Int(built.HealthFlaskX, built.HealthFlaskY),
                ManaFlask = new Vector2Int(built.ManaFlaskX, built.ManaFlaskY),
                Gem = new Vector2Int(built.GemX, built.GemY),
                Width = built.Width,
                Height = built.Height
            };

            return ToTexture(shelf, filter, "UWModernHudArt shelf");
        }

        /// <summary>The stone shelf deco panel at a width in its own pixels (UWHudArt.BuildStoneShelf).</summary>
        public static Texture2D BuildStoneShelf(UWTextures textures, int width, FilterMode filter)
        {
            return ToTexture(UWHudArt.BuildStoneShelf(textures, width), filter, "UWModernHudArt stone shelf");
        }

        /// <summary>The classic frame widened by extra columns (UWHudArt.BuildClassicWideFrame), and
        /// what was built (its picture and cuts) for the parts laid on it.</summary>
        public static Texture2D BuildClassicWideFrame(UWTextures textures, int extra, FilterMode filter, out UWClassicWideBuilder.ClassicWideFrame frame)
        {
            frame = UWHudArt.BuildClassicWideFrame(textures, extra);

            return ToTexture(frame.Picture, filter, "UWModernHudArt classic wide " + extra);
        }

        /// <summary>The original's conversation top, its sample names and portraits gone (UWHudArt.BuildConversationHeader).</summary>
        public static Texture2D BuildConversationHeader(UWTextures textures, FilterMode filter, bool outline = false)
        {
            return ToTexture(UWHudArt.PadAndOutline(UWHudArt.BuildConversationHeader(textures), outline), filter, "UWModernHudArt conversation top");
        }

        /// <summary>The original's conversation parchment at a height (UWHudArt.BuildConversationParchment).</summary>
        public static Texture2D BuildConversationParchment(UWTextures textures, int rows, FilterMode filter, bool knobRollers = false,
            bool outline = false, int width = -1)
        {
            return ToTexture(UWHudArt.PadAndOutline(UWHudArt.BuildConversationParchment(textures, rows, knobRollers, width), outline), filter,
                "UWModernHudArt conversation parchment " + rows);
        }

        /// <summary>The rune hollow cut out of the frame (UWHudArt.BuildRuneHollow).</summary>
        public static Texture2D BuildRuneHollow(UWTextures textures, bool outline, FilterMode filter)
        {
            return ToTexture(UWHudArt.BuildRuneHollow(textures, outline), filter, "UWModernHudArt rune hollow");
        }

        /// <summary>The compass's stone disc without the cross (UWHudArt.BuildCompassDisc).</summary>
        public static Texture2D BuildCompassDisc(UWTextures textures, bool outline, FilterMode filter)
        {
            return ToTexture(UWHudArt.BuildCompassDisc(textures, outline), filter, "UWModernHudArt compass disc");
        }

        /// <summary>The power gem's own stand (UWHudArt.BuildGemStand); gem is where the gem lies on it.</summary>
        public static Texture2D BuildGemStand(UWTextures textures, FilterMode filter, out Vector2Int gem)
        {
            UWPicture stand = UWHudArt.BuildGemStand(textures, out int x, out int y);

            gem = new Vector2Int(x, y);

            return ToTexture(stand, filter, "UWModernHudArt gem stand");
        }

        public static bool[] BuildFlaskMask(UWFlasks flasks)
        {
            return UWHudArt.BuildFlaskMask(flasks);
        }

        /// <summary>The flask standing free, without the shelf's stone (UWHudArt.BuildFreeFlaskMask).</summary>
        public static bool[] BuildFreeFlaskMask(UWFlasks flasks)
        {
            return UWHudArt.BuildFreeFlaskMask(flasks);
        }

        public static bool[] BuildGemMask(UWPowerGem gem)
        {
            return UWHudArt.BuildGemMask(gem);
        }

        /// <summary>
        /// THE ORIGINAL'S PIXEL PROPORTION: its pictures were drawn for a screen
        /// whose pixels are 1.2 times taller than wide (the classic scheme's 4:3 fix, UWDisplayAspect);
        /// with square pixels the paperdoll looks chubbier and a shield too wide. The modern scheme
        /// keeps the heights and draws the original's figure and things this much as wide - the same
        /// proportion without changing any part's height. Leather, frames and generated backs are not affected.
        /// </summary>
        public const float PixelAspectX = 1f / 1.2f;

        /// <summary>A part's generated back (UWBackdropArt, UWModernBacks).</summary>
        public static Texture2D BuildBackdrop(UWTextures textures, int width, int height, UWModernBacks.Back back, FilterMode filter,
            int variant = 0)
        {
            return ToTexture(UWBackdropArt.Build(textures, width, height, back.Shape, back.Colour, back.Pattern, back.Border,
                variant), filter, "UWModernHudArt back");
        }

        /// <summary>A rectangular back in the shades given (UWBackdropArt.Build).</summary>
        public static Texture2D BuildRampBack(UWTextures textures, int width, int height, List<UWColor32> ramp, UWModernBacks.Back back,
            FilterMode filter, int variant)
        {
            return ToTexture(UWBackdropArt.Build(textures, width, height, UWBackdropArt.ShapeEnum.Rect, ramp, back.Pattern, back.Border,
                variant), filter, "UWModernHudArt back");
        }

        /// <summary>A leather part's leather - or its back in the leather's place, a rectangle, when it
        /// has one (UWModernBacks.IsLeatherPart).</summary>
        public static Texture2D BuildPartLeather(UWModernBacks.Back back, UWTextures textures, int width, int height,
            FilterMode filter, int variant = 0)
        {
            if (back.Shape == UWBackdropArt.ShapeEnum.None)
                return BuildLeather(textures, width, height, filter, variant);

            back.Shape = UWBackdropArt.ShapeEnum.Rect;

            return BuildBackdrop(textures, width, height, back, filter, variant);
        }

        /// <summary>A leather part's tab, open on the right (BuildLeatherTab) - or its back's: the
        /// rectangle made wider and its right part cut off, so the border stays open there.</summary>
        public static Texture2D BuildPartLeatherTab(UWModernBacks.Back back, UWTextures textures, int width, int height,
            FilterMode filter)
        {
            if (back.Shape == UWBackdropArt.ShapeEnum.None)
                return BuildLeatherTab(textures, width, height, filter);

            UWPicture wide = UWBackdropArt.Build(textures, width + 4, height, UWBackdropArt.ShapeEnum.Rect, back.Colour, back.Pattern,
                back.Border);

            return ToTexture(wide.Crop(new UWRectInt(0, 0, width, height)), filter, "UWModernHudArt back tab");
        }

        /// <summary>A leather part's slot circle - or, on a back of its own, the ring alone carved into
        /// the back, the slot a light shadow (UWHudArt.BuildSlotRing): the full circles
        /// would show squares of leather on a back.</summary>
        public static Texture2D BuildPartSlot(UWModernBacks.Back back, UWTextures textures, FilterMode filter)
        {
            if (back.Shape == UWBackdropArt.ShapeEnum.None)
                return BuildSlotCircle(textures, filter);

            return ToTexture(UWHudArt.BuildSlotRing(textures, UWBackdropArt.Ramp(textures, back.Colour)), filter, "UWModernHudArt slot ring");
        }

        /// <summary>The character panel's page - or, on a back of its own, only its circles carved into
        /// the back, without the weight's stone (UWHudArt.BuildPaperdollMarks).</summary>
        public static Texture2D BuildPartPaperdollPage(UWModernBacks.Back back, UWTextures textures, FilterMode filter)
        {
            if (back.Shape == UWBackdropArt.ShapeEnum.None)
                return BuildPaperdollPage(textures, filter);

            return ToTexture(UWHudArt.BuildPaperdollMarks(textures, UWBackdropArt.Ramp(textures, back.Colour)), filter,
                "UWModernHudArt paperdoll marks");
        }

        /// <summary>The paperdoll's figure - the body (BODIES.GR index) and the armour in the classic
        /// order (helmet, gloves, legs, chest, boots) with their places on MAIN.BYT - without the page,
        /// for a back of the character panel's own (UWHudArt.ComposePaperdoll); origin is where it
        /// lies on MAIN.BYT.</summary>
        public static Texture2D BuildFreeFigure(UWTextures textures, int body, UWTexture[] armour, Vector2Int[] at, FilterMode filter,
            out Vector2Int origin)
        {
            var pictures = new System.Collections.Generic.List<UWPicture>();
            var places = new System.Collections.Generic.List<(int X, int Y)>();

            for (int index = 0; index < armour.Length; index++)
            {
                // The second game's armour pictures carry their clear colour as colour 0 (UWPaperdollBuilder.PieceUw2).
                pictures.Add(armour[index] == null ? null
                    : textures.Game == UWGame.Uw2 ? UWPaperdollBuilder.PieceUw2(armour[index]) : UWPicture.From(armour[index]));
                places.Add((at[index].x, at[index].y));
            }

            UWPicture figure = UWHudArt.ComposePaperdoll(textures, body, pictures, places, out int x, out int y);

            origin = new Vector2Int(x, y);

            return ToTexture(figure, filter, "UWModernHudArt figure");
        }

        /// <summary>A picture (rows top down) as a Unity texture (rows bottom up), the colour help
        /// applied (UWTextureFactory.FromPicture).</summary>
        private static Texture2D ToTexture(UWPicture picture, FilterMode filter, string name)
        {
            return UWTextureFactory.FromPicture(picture, filter, name);
        }
    }
}
