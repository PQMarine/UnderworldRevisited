using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

/// <summary>
/// The HUD section "the pictures in the 3D window (window views, scrolls, gravestones) and the window flash".
/// Its own class since 2026-09-18 (stage two of the HUD rebuild); the owner hands in the game
/// data, the frame, the character, the interaction and the inventory through mOUi. UWGameUI
/// keeps the public entry points as forwards.
/// </summary>
public sealed class UWHudPictures
{
    private readonly UWGameUI mOUi;

    internal UWHudPictures(UWGameUI pOUi)
    {
        mOUi = pOUi;
        Black = new UWViewBlack(new WindowSurface(this), new UWViewBlack.StyleRow
        {
            NightFades = false,
            BlinkRidesNight = false,
            NightHoldsModal = () => !UWControlScheme.Ui.Policy.FlashFillsScreen
        });
        Black.Started += fStartBlackDriver;
    }

    internal Image mWindowPictureImage;

    private Sprite[] mOWindowPictures;

    /// <summary>Top-left corner of the window picture in the viewport, computed from the position of the painted
    /// area within the cutout (see fBuildWindowPictures).</summary>
    private Vector2 mOWindowPictureCorner;

    /// <summary>Whether a window picture is currently shown - as long as it is, the display is modal,
    /// the next key press or click only hides it again (see
    /// Interaction.Update).</summary>
    public bool IsWindowPictureVisible
    {
        get { return mWindowPictureImage != null && mWindowPictureImage.enabled; }
    }

    /// <summary>The picture shown in the view window now, null for none - the modern scheme shows
    /// it in a frame of its own (UWModernHud), its classic window being hidden.</summary>
    public Sprite CurrentWindowPicture => IsWindowPictureVisible ? mWindowPictureImage.sprite : null;

    /// <summary>Shows the window picture of the given level in the viewport. Returns false
    /// if the cutscene file is missing (incomplete game data - the CUTS folder often lies
    /// only in the CD image), then only the plain look text remains.</summary>
    public bool ShowWindowPicture(int piLevelIndex)
    {
        if (mWindowPictureImage == null)
            return false;

        Sprite lOSprite = fGetWindowPicture(UWObjectMechanics.GetWindowFrame(piLevelIndex));

        if (lOSprite == null)
            return false;

        Vector2 lOSize = lOSprite.rect.size;
        RectTransform lORect = (RectTransform)mWindowPictureImage.transform;

        mWindowPictureImage.sprite = lOSprite;
        lORect.sizeDelta = lOSize;
        // The position is set here on every display and thus deliberately overwrites what
        // is in the prefab: moving it in the prefab has no effect.
        lORect.anchoredPosition = new Vector2(mOWindowPictureCorner.x, -mOWindowPictureCorner.y);

        mWindowPictureImage.enabled = true;
        fSyncPictureBackdrop();

        return true;
    }

    /// <summary>
    /// Shows the picture of a scroll's cutscene in the viewport (UWObjectMechanics.GetBookCutscene,
    /// the map piece's 0x108) - the same area and the same modal handling as for the windows,
    /// only from a different cutscene; the first image of its first page, where the original
    /// plays it.
    ///
    /// Returns false if the file is missing (the CUTS folder often lies only in the CD image).
    /// </summary>
    public bool ShowScrollPicture(int piCutscene)
    {
        if (mWindowPictureImage == null || mOUi.mOUWData == null || piCutscene < 0)
            return false;

        string lsFile = UWCutscene.FileName(piCutscene, 1);

        if (mOScrollPicture == null || msScrollPictureFile != lsFile)
        {
            mOScrollPicture = null;
            msScrollPictureFile = lsFile;

            UWCutscene lOCutscene = mOUi.mOUWData.GetCutscene(lsFile);

            if (lOCutscene == null)
            {
                Debug.LogWarning("UWGameUI: " + lsFile
                    + " not found - picture scrolls stay empty. The CUTS folder belongs next to DATA.");

                return false;
            }

            Vector2 lOContentMin;
            Vector2 lOContentSize;

            fMeasureWindowContent(lOCutscene, out lOContentMin, out lOContentSize);

            mOScrollPicture = fBuildCutsceneSprite(lOCutscene, 0,
                (int)lOContentMin.x, (int)lOContentMin.y,
                (int)lOContentSize.x, (int)lOContentSize.y);

            mOScrollPictureCorner = UWClassicScreen.GetViewportPictureCorner(lOContentSize);
        }

        if (mOScrollPicture == null)
            return false;

        RectTransform lORect = (RectTransform)mWindowPictureImage.transform;

        mWindowPictureImage.sprite = mOScrollPicture;
        lORect.sizeDelta = mOScrollPicture.rect.size;
        lORect.anchoredPosition = new Vector2(mOScrollPictureCorner.x, -mOScrollPictureCorner.y);

        mWindowPictureImage.enabled = true;
        fSyncPictureBackdrop();

        return true;
    }

    private Sprite mOScrollPicture;

    /// <summary>The cutscene page mOScrollPicture was cut from.</summary>
    private string msScrollPictureFile;

    private Vector2 mOScrollPictureCorner;

    /// <summary>Cuts a picture section out of a cutscene and makes a sprite
    /// of it. Drawn opaque, including the transparency marker - for the same reason as with
    /// the window pictures, see fBuildWindowPictures.</summary>
    private Sprite fBuildCutsceneSprite(UWCutscene pOCutscene, int piFrame,
        int piMinX, int piMinY, int piWidth, int piHeight)
    {
        byte[] lyPixels = pOCutscene.GetFrame(piFrame);

        if (lyPixels == null || piWidth <= 0 || piHeight <= 0)
            return null;

        Texture2D lOTexture = new Texture2D(piWidth, piHeight, TextureFormat.RGBA32, false);
        lOTexture.name = "UWHudPictures cutscene sprite";
        lOTexture.filterMode = mOUi.TextureFilterMode;
        lOTexture.wrapMode = TextureWrapMode.Clamp;

        for (int liY = 0; liY < piHeight; liY++)
        {
            for (int liX = 0; liX < piWidth; liX++)
            {
                byte lyIndex = lyPixels[((piMinY + liY) * pOCutscene.Width) + piMinX + liX];

                lOTexture.SetPixel(liX, piHeight - 1 - liY, new Color32(
                    pOCutscene.PaletteRgb[(lyIndex * 3) + 0],
                    pOCutscene.PaletteRgb[(lyIndex * 3) + 1],
                    pOCutscene.PaletteRgb[(lyIndex * 3) + 2],
                    255));
            }
        }

        lOTexture.Apply();

        return Sprite.Create(lOTexture, new Rect(0f, 0f, piWidth, piHeight), Vector2.zero, 1f);
    }

    /// <summary>
    /// Shows the picture of a gravestone from CS401.N01 in the viewport - the same area and
    /// the same modal handling as for the windows (per user, 2026-09-13: "the pictures
    /// that are shown when you look at a gravestone. Similar to the windows").
    ///
    /// Each picture has its own painted block, therefore it is measured per picture. The
    /// reference draws mOUi file transparently over a disabled 3D picture, i.e. onto
    /// black - the background becomes black here. Placement as with the window pictures.
    /// </summary>
    public bool ShowGravePicture(int piFrame)
    {
        if (mWindowPictureImage == null || mOUi.mOUWData == null || piFrame < 0)
            return false;

        Sprite lOSprite;
        Vector2 lOCorner;

        if (!mOGravePictures.TryGetValue(piFrame, out lOSprite))
        {
            UWCutscene lOCutscene = mOUi.mOUWData.GetCutscene(GraveCutsceneFile);

            if (lOCutscene == null || piFrame >= lOCutscene.FrameCount)
            {
                mOGravePictures[piFrame] = null;
                return false;
            }

            lOSprite = fBuildGraveSprite(lOCutscene, piFrame);
            mOGravePictures[piFrame] = lOSprite;
        }

        if (lOSprite == null)
            return false;

        Vector2 lOSize = lOSprite.rect.size;

        // The same spot as the window pictures (fBuildWindowPictures): the grave pictures lie
        // on the canvas likewise at bottom right, with the same block - horizontally centred,
        // vertically with the measured distance from the top.
        lOCorner = UWClassicScreen.GetViewportPictureCorner(lOSize);

        RectTransform lORect = (RectTransform)mWindowPictureImage.transform;

        mWindowPictureImage.sprite = lOSprite;
        lORect.sizeDelta = lOSize;
        lORect.anchoredPosition = new Vector2(lOCorner.x, -lOCorner.y);

        mWindowPictureImage.enabled = true;
        fSyncPictureBackdrop();

        return true;
    }

    private const string GraveCutsceneFile = "CS401.N01";

    private readonly System.Collections.Generic.Dictionary<int, Sprite> mOGravePictures
        = new System.Collections.Generic.Dictionary<int, Sprite>();

    /// <summary>Cut out the painted block of a grave picture; background (colour of the
    /// top-left corner) becomes black.</summary>
    private Sprite fBuildGraveSprite(UWCutscene pOCutscene, int piFrame)
    {
        byte[] lyPixels = pOCutscene.GetFrame(piFrame);

        if (lyPixels == null || lyPixels.Length < pOCutscene.Width * pOCutscene.Height)
            return null;

        byte lyBackground = lyPixels[0];
        int liMinX = pOCutscene.Width;
        int liMinY = pOCutscene.Height;
        int liMaxX = -1;
        int liMaxY = -1;

        for (int liY = 0; liY < pOCutscene.Height; liY++)
        {
            for (int liX = 0; liX < pOCutscene.Width; liX++)
            {
                if (lyPixels[(liY * pOCutscene.Width) + liX] == lyBackground)
                    continue;

                liMinX = Mathf.Min(liMinX, liX);
                liMaxX = Mathf.Max(liMaxX, liX);
                liMinY = Mathf.Min(liMinY, liY);
                liMaxY = Mathf.Max(liMaxY, liY);
            }
        }

        if (liMaxX < liMinX)
            return null;

        int liWidth = liMaxX - liMinX + 1;
        int liHeight = liMaxY - liMinY + 1;

        Texture2D lOTexture = new Texture2D(liWidth, liHeight, TextureFormat.RGBA32, false);
        lOTexture.name = "UWHudPictures grave picture";
        lOTexture.filterMode = mOUi.TextureFilterMode;
        lOTexture.wrapMode = TextureWrapMode.Clamp;

        for (int liY = 0; liY < liHeight; liY++)
        {
            for (int liX = 0; liX < liWidth; liX++)
            {
                byte lyIndex = lyPixels[((liMinY + liY) * pOCutscene.Width) + liMinX + liX];

                Color32 lOColour = lyIndex == lyBackground
                    ? new Color32(0, 0, 0, 255)
                    : new Color32(pOCutscene.PaletteRgb[lyIndex * 3], pOCutscene.PaletteRgb[(lyIndex * 3) + 1],
                        pOCutscene.PaletteRgb[(lyIndex * 3) + 2], 255);

                lOTexture.SetPixel(liX, liHeight - 1 - liY, lOColour);
            }
        }

        lOTexture.Apply();

        return Sprite.Create(lOTexture, new Rect(0f, 0f, liWidth, liHeight), Vector2.zero, 1f);
    }

    public void HideWindowPicture()
    {
        if (mWindowPictureImage != null)
            mWindowPictureImage.enabled = false;

        fSyncPictureBackdrop();
    }

    /// <summary>Builds the window pictures once from CS400.N01. The frames are
    /// delta-compressed, so decoding from the start is needed anyway - here all
    /// seven at once. From each frame only the painted block is cut out
    /// (the 320x200 canvas is empty all around), so that the result fits the viewport
    /// exactly.</summary>
    private Sprite fGetWindowPicture(int piFrame)
    {
        if (mOWindowPictures == null)
        {
            UWCutscene lOCutscene = mOUi.mOUWData == null
                ? null
                : mOUi.mOUWData.GetCutscene(UWObjectMechanics.WindowCutsceneFile);

            if (lOCutscene == null)
            {
                mOWindowPictures = new Sprite[0];
                Debug.LogWarning("UWGameUI: " + UWObjectMechanics.WindowCutsceneFile
                    + " not found - window pictures stay off. The CUTS folder belongs next to DATA.");
            }
            else
            {
                mOWindowPictures = fBuildWindowPictures(lOCutscene);
            }
        }

        if (piFrame < 0 || piFrame >= mOWindowPictures.Length)
            return null;

        return mOWindowPictures[piFrame];
    }

    /// <summary>Finds the painted block on the canvas (position and size), measured on frame 0.
    ///
    /// The background is the palette index of the top-left corner, not a fixed zero.
    /// In CS400 that corner is index 0, the transparency marker (R0 G0 B7, the known dark blue
    /// of mOUi project, see UWPalette); real black in that cutscene lies on indices 1 and 3
    /// (R0 G0 B0).
    /// For CS400 that is the same, for CS410 - the picture scroll - it is not: its canvas is
    /// filled all around with a REAL colour. With the fixed zero the block there covered
    /// the whole canvas, and the picture came out much too big and misplaced (per user
    /// with screenshot, 2026-09-03).</summary>
    private static void fMeasureWindowContent(UWCutscene pOCutscene, out Vector2 pOMin, out Vector2 pOSize)
    {
        byte[] lyPixels = pOCutscene.GetFrame(0);

        byte lyBackground = lyPixels.Length > 0 ? lyPixels[0] : (byte)0;
        int liMinX = pOCutscene.Width;
        int liMinY = pOCutscene.Height;
        int liMaxX = -1;
        int liMaxY = -1;

        for (int liY = 0; liY < pOCutscene.Height; liY++)
        {
            for (int liX = 0; liX < pOCutscene.Width; liX++)
            {
                if (lyPixels[(liY * pOCutscene.Width) + liX] == lyBackground)
                    continue;

                if (liX < liMinX) liMinX = liX;
                if (liX > liMaxX) liMaxX = liX;
                if (liY < liMinY) liMinY = liY;
                if (liY > liMaxY) liMaxY = liY;
            }
        }

        if (liMaxX < liMinX || liMaxY < liMinY)
        {
            pOMin = Vector2.zero;
            pOSize = new Vector2(pOCutscene.Width, pOCutscene.Height);
            return;
        }

        pOMin = new Vector2(liMinX, liMinY);
        pOSize = new Vector2(liMaxX - liMinX + 1, liMaxY - liMinY + 1);
    }

    private Sprite[] fBuildWindowPictures(UWCutscene pOCutscene)
    {
        // What is cut out is EXACTLY the painted area (172x112), no more.
        //
        // In between the cutout was hole-sized, i.e. with the black of the empty
        // canvas all around. In the game mOUi put black bars left and top in the
        // viewport that do not exist in the original (reported per user with screenshot,
        // 2026-08-29). The bigger cutout was a misdiagnosis: the transparent
        // line that led to it did not come from a too small cutout, but from the
        // then still wrong position - which has since been measured pixel-exactly.
        //
        // What the original shows in the few pixels between picture edge and hole edge is
        // thus open again; see follow-up question to the user.
        Vector2 lOContentMin;
        Vector2 lOContentSize;

        fMeasureWindowContent(pOCutscene, out lOContentMin, out lOContentSize);

        int liMinX = (int)lOContentMin.x;
        int liMinY = (int)lOContentMin.y;
        int liWidth = (int)lOContentSize.x;
        int liHeight = (int)lOContentSize.y;

        // Horizontally the centring in the inclusively counted hole works out (2 pixels
        // left and right, CONFIRMED per user test). VERTICALLY NOT: centred would be 5
        // pixels at the top, measured in it is 2 (four rounds of user tests, 2026-08-29). Which
        // rule the original uses is open - the value is measured, not derived.
        mOWindowPictureCorner = UWClassicScreen.GetViewportPictureCorner(lOContentSize);

        // Frame 7 is the delta back to frame 0 (animator loop), not a picture of its own.
        int liCount = Mathf.Min(pOCutscene.FrameCount, 7);
        Sprite[] lOResult = new Sprite[liCount];

        for (int liFrame = 0; liFrame < liCount; liFrame++)
        {
            byte[] lyPixels = pOCutscene.GetFrame(liFrame);
            Texture2D lOTexture = new Texture2D(liWidth, liHeight, TextureFormat.RGBA32, false);
            lOTexture.name = "UWHudPictures window picture";
            lOTexture.filterMode = mOUi.TextureFilterMode;
            lOTexture.wrapMode = TextureWrapMode.Clamp;

            for (int liY = 0; liY < liHeight; liY++)
            {
                for (int liX = 0; liX < liWidth; liX++)
                {
                    byte lyIndex = lyPixels[((liMinY + liY) * pOCutscene.Width) + liMinX + liX];

                    // Drawn opaque, including the transparency marker (index 0, R0 G0 B7): it
                    // fills the dark area behind the bars in the picture, and that is
                    // black in the original. Leaving it transparent here would show the same
                    // area, provided black lies behind it - the difference would only become visible
                    // if the original let the 3D view shine through there,
                    // which it does not.
                    lOTexture.SetPixel(liX, liHeight - 1 - liY, new Color32(
                        pOCutscene.PaletteRgb[(lyIndex * 3) + 0],
                        pOCutscene.PaletteRgb[(lyIndex * 3) + 1],
                        pOCutscene.PaletteRgb[(lyIndex * 3) + 2],
                        255));
                }
            }

            lOTexture.Apply();
            lOResult[liFrame] = Sprite.Create(lOTexture, new Rect(0f, 0f, liWidth, liHeight), Vector2.zero, 1f);
        }

        return lOResult;
    }

    // ------------------------------------------------- The view's black (cleanup plan 2 E10a)

    /// <summary>
    /// The first game's view black (UWViewBlack, E10a): the night's (UWSleepRules' ShowNightBlack: "when sleeping if no
    /// dream comes: two seconds of black in the viewport", only the window - the frame with backpack and compass stays),
    /// the move's blink (new_player_pos with NewPlyFade 3: the stairs, the teleport trap, Gate Travel; D45) and the
    /// palette flashes (a cursed thing's 0xA8, the Void's), in the frame's hole in the classic scheme and over the whole
    /// screen in the modern one, whose view it is (per user, 2026-10-04: asleep nothing went dark there). The first game's
    /// look: the night a hard black without fades, a move waits for it, the classic night's hold a modal one (the pointer
    /// shows, as for the conversation and the cutscene).
    /// </summary>
    public UWViewBlack Black { get; }

    private Coroutine mOBlackDriver;

    /// <summary>The black's frames on a coroutine of the UI, where the first game's blink and night ran before E10a.</summary>
    private void fStartBlackDriver()
    {
        if (mOBlackDriver == null && mOUi != null && mOUi.isActiveAndEnabled)
            mOBlackDriver = mOUi.StartCoroutine(fRunBlackDriver());
    }

    /// <summary>The UI goes off (noclip turns the body's object off): Unity stops its coroutines, so the driver is gone. Until
    /// 2026-12-13 the dead driver's reference stayed, no black started it again, and a flash caught by noclip stayed red
    /// on the screen until a load (per user).</summary>
    internal void OnUiDisabled()
    {
        mOBlackDriver = null;
    }

    /// <summary>The UI is back: a black or a flash it left goes on to its end.</summary>
    internal void OnUiEnabled()
    {
        if (Black.IsActive)
            fStartBlackDriver();
    }

    private System.Collections.IEnumerator fRunBlackDriver()
    {
        while (Black.IsActive)
        {
            yield return null;

            Black.Step();
        }

        mOBlackDriver = null;
    }

    private Image mOModernFlashImage;

    /// <summary>The first game's surface: the whole screen in the modern scheme, the frame's hole in the classic one,
    /// chosen each frame it shows (the other one off).</summary>
    private sealed class WindowSurface : UWViewBlack.IUWViewBlackSurface
    {
        private readonly UWHudPictures mOOwner;

        public WindowSurface(UWHudPictures pOOwner)
        {
            mOOwner = pOOwner;
        }

        /// <summary>The UI is up (off in noclip: its frame driver could not run) and has the picture it draws on.</summary>
        public bool CanShow => mOOwner.mOUi != null && mOOwner.mOUi.isActiveAndEnabled
            && (UWControlScheme.Ui.Policy.FlashFillsScreen || mOOwner.mOUi.mGameFrame != null);

        public void Show(Color pOColour)
        {
            Image lOImage;
            Image lOOther;

            if (UWControlScheme.Ui.Policy.FlashFillsScreen)
            {
                mOOwner.fEnsureModernFlashImage();
                lOImage = mOOwner.mOModernFlashImage;
                lOOther = mOOwner.mWindowFlashImage;
            }
            else
            {
                if (mOOwner.mOUi.mGameFrame == null)
                    return;

                mOOwner.fEnsureWindowFlashImage();
                lOImage = mOOwner.mWindowFlashImage;
                lOOther = mOOwner.mOModernFlashImage;
            }

            if (lOOther != null)
                lOOther.enabled = false;

            lOImage.color = pOColour;
            lOImage.enabled = true;
        }

        public void Hide()
        {
            if (mOOwner.mOModernFlashImage != null)
                mOOwner.mOModernFlashImage.enabled = false;

            if (mOOwner.mWindowFlashImage != null)
                mOOwner.mWindowFlashImage.enabled = false;
        }

        public Color32? PaletteColour(int piIndex)
        {
            DataImport lOData = mOOwner.mOUi.mOUWData;

            if (lOData == null || lOData.Palettes == null)
                return null;

            UWDataImport.UWData.UWColor32 lOColour = lOData.Palettes.GetPalette(0).GetUWColor(piIndex);

            return new Color32(lOColour.R, lOColour.G, lOColour.B, 255);
        }
    }


    private void fEnsureModernFlashImage()
    {
        if (mOModernFlashImage != null)
            return;

        // Its scaler was left at Unity's defaults, which are the kit's one pixel per unit.
        Canvas lOCanvas = UWUiKit.CreateOverlayCanvas(mOUi.transform, "Modern flash", UWUiSorting.ModernFlash);

        // Coloured by who shows it: black, or the palette colour of the flash.
        mOModernFlashImage = UWUiKit.CreateBackdrop(lOCanvas.transform, "Black", Color.white);
        mOModernFlashImage.enabled = false;
    }

    private void fEnsureWindowFlashImage()
    {
        if (mWindowFlashImage != null)
            return;

        mWindowFlashImage = UWUiKit.CreateFrameImage(mOUi.mGameFrame, "WindowFlash",
            UWClassicLayout.Frame.WindowHoleLeft, -UWClassicLayout.Frame.WindowHoleTop, UWClassicLayout.Frame.WindowHoleWidth, UWClassicLayout.Frame.WindowHoleHeight, Color.black);

        // IN FRONT of the frame picture, so that the frame still lies above and the black
        // area sits cleanly in the hole - just like the window picture (see there).
        mWindowFlashImage.transform.SetSiblingIndex(mOUi.mMainFrameImage.transform.GetSiblingIndex());
        mWindowFlashImage.enabled = false;

        // THE WHOLE WIDENED HOLE (found in hand test 387, 2026-12-14): the black had the original hole's width, and with
        // Classic Wide the columns put in at the right showed the world through a fade.
        UWClassicWide.Widened(mWindowFlashImage.rectTransform);
    }

    private Image mWindowFlashImage;

    /// <summary>The picture in the 3D window - created before the main frame so that it sits IN the hole and the frame lies above it, exactly as in the original, where the UI around it stays visible.</summary>
    internal void Build()
    {
        mWindowPictureImage = UWUiKit.CreateFrameImage(mOUi.mGameFrame, "WindowPicture",
            UWClassicLayout.Frame.WindowHoleLeft, -UWClassicLayout.Frame.WindowHoleTop, 1f, 1f, Color.white);
        mWindowPictureImage.enabled = false;

        fBuildPictureBackdrop();
    }

    // ------------------------------------------------- The hole black behind a picture

    /// <summary>
    /// THE HOLE BLACK BEHIND A PICTURE (found in hand test 387, 2026-12-14, D81 (a) per user: "centred, the rest black",
    /// then "the whole hole" also at the original's 320): a picture in the view (a window, a scroll, a grave) and a
    /// cutscene in the view keep the original's size and stand in the middle of the hole (widened by Classic Wide,
    /// UWClassicWide.InHole; the cutscene's crop likewise); the rest of the hole is black while one shows. The original
    /// draws its view only into 172 x 113 at 52/19, so a picture covers all of it and the hole around stays black; our
    /// camera fills the whole hole, and its edge (two columns left, three right, seven rows below) and the columns
    /// Classic Wide puts in showed the world beside the picture. Over the hole, widened with it (UWClassicWide.Widened),
    /// behind the window picture and the frame.
    /// </summary>
    internal RectTransform PictureBackdrop { get; private set; }

    /// <summary>A cutscene plays in the classic view (UWCutsceneView), set on a change by it.</summary>
    private bool mbCutsceneInView;

    private void fBuildPictureBackdrop()
    {
        Image lOBlack = UWUiKit.CreateFrameImage(mOUi.mGameFrame, "PictureBackdrop",
            UWClassicLayout.Frame.WindowHoleLeft, -UWClassicLayout.Frame.WindowHoleTop, UWClassicLayout.Frame.WindowHoleWidth, UWClassicLayout.Frame.WindowHoleHeight, Color.black);

        PictureBackdrop = lOBlack.rectTransform;
        PictureBackdrop.gameObject.SetActive(false);
    }

    /// <summary>Just behind the window picture and the frame picture, whichever comes first, once the frame's parts have
    /// their order (UWClassicHud.BuildAfterCanvas): the frame's parts reaching into the hole (the dragons) stay above it.
    /// </summary>
    internal void PlaceBackdropBehindPicture()
    {
        if (PictureBackdrop == null || mWindowPictureImage == null || mOUi.mMainFrameImage == null)
            return;

        int liBefore = Mathf.Min(mWindowPictureImage.transform.GetSiblingIndex(), mOUi.mMainFrameImage.transform.GetSiblingIndex());
        int liAt = PictureBackdrop.GetSiblingIndex();

        if (liAt > liBefore)
            PictureBackdrop.SetSiblingIndex(liBefore);
        else if (liAt < liBefore - 1)
            PictureBackdrop.SetSiblingIndex(liBefore - 1);
    }

    /// <summary>The black shows while a picture or a cutscene is in the view.</summary>
    private void fSyncPictureBackdrop()
    {
        bool lbOn = IsWindowPictureVisible || mbCutsceneInView;

        if (PictureBackdrop != null && PictureBackdrop.gameObject.activeSelf != lbOn)
            PictureBackdrop.gameObject.SetActive(lbOn);
    }

    /// <summary>A cutscene plays in the classic view or no longer (UWCutsceneView.LateUpdate).</summary>
    internal void SetCutsceneInView(bool pbOn)
    {
        mbCutsceneInView = pbOn;
        fSyncPictureBackdrop();
    }
}
