using UnityEngine;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// The weapon hand and the power gem as textures (cleanup step 4.6, 2026-10-18; part of
/// UWCharacter until then). The swing itself is engine-free (UWWeaponSwing) and the session
/// player's since cleanup plan 2 G-f3d-2 (UWSessionPlayer.Swing; this class made and stepped it
/// until then): the session steps it, this class converts the pictures it chooses (Sync) and
/// answers its events: the music on drawing and sheathing. The classic HUD and the modern scheme
/// read the textures through UWCharacter.Weapon.
/// </summary>
public sealed class UWWeaponView
{
    /// <summary>The swing itself (engine-free): the current session player's.</summary>
    public UWWeaponSwing Swing => UWGameSession.Current.PlayerState.Swing;

    private UWWeaponSwing mOSwing => Swing;

    /// <summary>The swing whose events this view answers (one per session player).</summary>
    private UWWeaponSwing mOHeard;

    private FilterMode meFilterMode = FilterMode.Point;

    private static void fOnDrawn()
    {
        UWAudioService.MusicUw1?.WeaponDrawn(true);
    }

    private static void fOnSheathed()
    {
        UWAudioService.MusicUw1?.WeaponDrawn(false);
    }

    /// <summary>
    /// The session's hand taken up for showing: its pictures from the data, its drawing heard for the music. The hand
    /// itself began with the session (UWSessionPlayer.UseGameData: sheathed, the axe, the gem inactive); this view
    /// initialised it again with the scene's start weapon until cleanup plan 2 G-f4c-2.
    /// </summary>
    public void Init(DataImport pOData, FilterMode peFilterMode)
    {
        meFilterMode = peFilterMode;
        mOTextures = pOData.Textures;

        if (mOHeard != mOSwing)
        {
            if (mOHeard != null)
            {
                mOHeard.CombatModeEntered -= fOnDrawn;
                mOHeard.CombatModeLeft -= fOnSheathed;
            }

            mOHeard = mOSwing;
            mOHeard.CombatModeEntered += fOnDrawn;
            mOHeard.CombatModeLeft += fOnSheathed;
        }

        // Another session player's hand: its frames counted anew.
        miShownFrameVersion = -1;
        fSync();
    }

    /// <summary>The hand's pictures after its step (UWCharacter's WeaponSteps picture; the session steps the hand,
    /// UWGameSession.StepWeaponSteps, and the attack reads it, UWSessionAttack).</summary>
    public void Sync()
    {
        fSync();
    }

    /// <summary>See UWWeaponSwing.SetWeaponType.</summary>
    public void SetWeaponType(WeaponTypes peWeapon, bool pbNothingVisible = false)
    {
        mOSwing.SetWeaponType(peWeapon, pbNothingVisible);
        fSync();
    }

    /// <summary>See UWWeaponSwing.HasRangedWeapon.</summary>
    public bool HasRangedWeapon
    {
        get { return mOSwing.HasRangedWeapon; }
        set { mOSwing.HasRangedWeapon = value; }
    }

    /// <summary>The swing of the blow, chosen at the press (UWWeaponSwing.BeginSwing).</summary>
    public AttackTypes AttackType => mOSwing.AttackType;

    public bool DrawWWeapon => mOSwing.DrawWWeapon;

    public bool CanAttack => mOSwing.CanAttack;

    public bool IsWindupComplete => mOSwing.IsWindupComplete;

    /// <summary>How far the weapon is drawn, 0 to 1.</summary>
    public float CurrentReadyWeaponTime => mOSwing.CurrentReadyWeaponTime;

    public WeaponCoordinate GetWeaponOffset()
    {
        return mOSwing.GetWeaponOffset();
    }

    public Texture2D CurrentWeaponTexture { get; private set; }

    /// <summary>The weapon picture's size in the original's pixels: what the HUDs lay out with. The texture is larger
    /// with the sprites' xBR (UWSpriteXbr.WeaponPasses, per user 2026-11-22).</summary>
    public Vector2 CurrentWeaponSize { get; private set; }

    /// <summary>
    /// THE FRAME AS A MOD EXTENDS IT (Docs/WIDESCREEN-WEAPONS-PLAN.md step 3, 2026-11-09), null where no mod
    /// does: the larger picture, with the original's top left at (CurrentWeaponExtendedLeft, ...Top) in it.
    /// The modern scheme and Classic Wide draw it; the classic scheme keeps the original, its frame covers
    /// everything outside the view anyway.
    /// </summary>
    public Texture2D CurrentWeaponExtended { get; private set; }

    public int CurrentWeaponExtendedLeft { get; private set; }

    public int CurrentWeaponExtendedTop { get; private set; }

    /// <summary>The mod's larger picture's size in the original's pixels (CurrentWeaponSize's twin).</summary>
    public Vector2 CurrentWeaponExtendedSize { get; private set; }

    /// <summary>The xBR passes the shown pictures were made with (UWSpriteXbr.WeaponPasses).</summary>
    private int miShownPasses = -1;

    private UWTextures mOTextures;

    public Texture2D PowerGemTeture { get; private set; }

    private int miShownFrameVersion = -1;

    /// <summary>The colour help the shown pictures were taken with (UWColourVision.Version).</summary>
    private int miShownColours = -1;

    /// <summary>Converts what the swing chose since the last call: the weapon picture whenever it
    /// was chosen anew (UWCharacter.fUpdateWeapon converted on every call), the gem when its
    /// picture changed - and both when the colour help changed (2026-10-19: the gem kept the
    /// colours it was first built with, and a weapon held still kept its picture until the next
    /// frame).</summary>
    private void fSync()
    {
        bool lbColours = UWColourVision.Version != miShownColours;
        int liPasses = UWSpriteXbr.WeaponPasses;

        if (mOSwing.FrameVersion != miShownFrameVersion || lbColours || liPasses != miShownPasses)
        {
            miShownFrameVersion = mOSwing.FrameVersion;
            miShownPasses = liPasses;
            fGetCurrentWeaponTexture();
        }

        if (lbColours)
        {
            miShownColours = UWColourVision.Version;
            mOCurrentPowerGemSource = null;
        }

        fUpdatePowerGemTeture(mOSwing.GemPicture);
    }

    /// <summary>
    /// The weapon image as a texture - each frame converted once and kept.
    ///
    /// LEAK FIXED (per user, 2026-09-13: after long play the screen went dark and the
    /// inventory disappeared, in the log "Resource ID out of range in GetResource ... max is
    /// 1048575"): here every frame change of the weapon created a new texture that was never
    /// released - eight per second in combat. Unity eventually runs out of IDs for
    /// graphics resources, and then no texture can be created any more.
    /// </summary>
    private void fGetCurrentWeaponTexture()
    {
        UWTexture lOFrame = mOSwing.Frame;

        CurrentWeaponTexture = fGetCachedTexture(lOFrame);
        CurrentWeaponSize = lOFrame != null ? new Vector2(lOFrame.Width, lOFrame.Height) : Vector2.zero;

        UWExtendedPicture lOExtended = lOFrame != null && mOTextures != null
            ? mOTextures.GetExtendedByType(lOFrame.TextureType, lOFrame.Index) : null;

        CurrentWeaponExtended = lOExtended != null ? fGetCachedTexture(lOExtended.Picture) : null;
        CurrentWeaponExtendedLeft = lOExtended != null ? lOExtended.Left : 0;
        CurrentWeaponExtendedTop = lOExtended != null ? lOExtended.Top : 0;
        CurrentWeaponExtendedSize = lOExtended != null ? new Vector2(lOExtended.Picture.Width, lOExtended.Picture.Height) : Vector2.zero;
    }

    /// <summary>Convert a UI texture once and keep it, as with the power orb.
    /// </summary>
    private Texture2D fGetCachedTexture(UWTexture pOTexture)
    {
        if (pOTexture == null)
            return null;

        // A change of the colour help makes every cached picture stale (the stamp, UWArtCache).
        UWArtStamp lOStamp = UWVersionedTexture.Colours();

        // The plain and the xBR pictures in caches of their own (UWSpriteXbr.WeaponPasses).
        int liPasses = System.Math.Max(0, miShownPasses);
        UWArtCache<UWTexture> lOCache = liPasses > 0 ? mOScaledTextureCache : mOUiTextureCache;

        if (!lOCache.TryGet(pOTexture, lOStamp, out Texture2D lOCached))
            lOCached = lOCache.Set(pOTexture, lOStamp, UWSpriteXbr.FromTexture(pOTexture, meFilterMode, "UWWeaponView weapon", liPasses));

        return lOCached;
    }

    private readonly UWArtCache<UWTexture> mOUiTextureCache = new UWArtCache<UWTexture>();

    private readonly UWArtCache<UWTexture> mOScaledTextureCache = new UWArtCache<UWTexture>();

    /// <summary>
    /// Sets the image of the power orb.
    ///
    /// Previously EVERY call created a new texture here, converted the pixels
    /// and called Apply() - and the call is in Update, so it ran every frame. As long as
    /// the orb showed the same image most of the time, this went unnoticed; since it fills over
    /// the whole charge time, it became visible (per user, 2026-09-01: "choppy").
    ///
    /// Now each of the fourteen orb images is converted once and kept, and a
    /// change only happens when the image really changes.
    ///
    /// Since 2026-10-19 the images carry the stamp of the colour help they were made with
    /// (UWArtCache, as the weapon's frames): after a change each is made anew once and the old
    /// one destroyed.
    /// </summary>
    private void fUpdatePowerGemTeture(UWTexture pTexture)
    {
        if (pTexture == null || pTexture == mOCurrentPowerGemSource)
            return;

        mOCurrentPowerGemSource = pTexture;

        UWArtStamp lOStamp = UWVersionedTexture.Colours();

        if (!mOPowerGemTextures.TryGet(pTexture, lOStamp, out Texture2D lOCached))
            lOCached = mOPowerGemTextures.Set(pTexture, lOStamp, UWTextureFactory.FromTexture(pTexture, meFilterMode, "UWWeaponView gem"));

        PowerGemTeture = lOCached;
    }

    private readonly UWArtCache<UWTexture> mOPowerGemTextures = new UWArtCache<UWTexture>();

    private UWTexture mOCurrentPowerGemSource;
}
