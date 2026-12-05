using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// Dropping and throwing the item at the pointer into the 3D view, following UW.EXE
/// (DropOrThrowByPlayer_seg025_355, 2026-09-14).
///
/// THE ORDER IN UW.EXE:
///
/// 1. The pointer position in the view window decides (InitPlayerProjectilesValues_seg025_D):
///    from row 37 of 113, counted from the bottom, it is a THROW, below that a DROP. That is
///    the lower third the user had observed.
/// 2. A throw turns the item into a projectile (PrepareProjectileObject_seg025_791). If that
///    fails - the start point in front of the player is blocked - the item is DROPPED
///    instead, not refused.
/// 3. A drop goes in the player's own facing, not towards the pointer.
///
/// All positions are computed in the original's units - eighth tiles for x/y, zpos for the
/// height - and only converted to world units at the end (UWViewpoint). That keeps the
/// rounding of the original, which works on the eighth grid.
///
/// In flight a thrown item moves as an object of UW.EXE - bouncing, sliding, hopping off
/// objects, pushing creatures, breaking - on the motion core, see UWMotionHost and UWMissiles.
/// </summary>
public static class UWPlayerThrow
{
    /// <summary>Pointer rows from the bottom of the view window up to which it drops - UW.EXE
    /// compares with 0x25 (seg025_9B).</summary>
    public const int ThrowThresholdRow = 0x25;

    /// <summary>Size of the view window in the original's pointer coordinates, after
    /// clamping: X 0 to 0xAC, Y 0 to 0x71 (InitPlayerProjectilesValues_seg025_D).</summary>
    private const int ViewMaxX = 0xAC;

    private const int ViewMaxY = 0x71;

    /// <summary>
    /// Offsets UW.EXE subtracts from the screen pointer: 0x34 horizontally, 0x43 vertically
    /// (counted from the bottom of the 320x200 screen).
    ///
    /// Our view hole was measured at X 50-225 and Y 17-137 from the top (UWGameUI), i.e. 176
    /// by 121 pixels. Its left edge is therefore X = 50 - 52 = -2, its bottom edge
    /// Y = (200 - 137) - 67 = -4. Both clamp to zero, so the corners of the hole are the
    /// corners of the original's window.
    /// </summary>
    private const int HoleWidthPixels = 176;

    private const int HoleHeightPixels = 121;

    private const int HoleLeftInWindow = -2;

    private const int HoleBottomInWindow = -4;

    /// <summary>The ammunition type UW.EXE gives every thrown item (seg025_3B3) - it is the
    /// momentum factor, see ThrowSpeed.</summary>
    private const int ThrownAmmoType = 0xF;

    /// <summary>The player's object number while playing, see UWObjectMechanics.AdventurerObjectId
    /// - with the saved 63 the start height branch of PrepareProjectileObject would be skipped and
    /// every throw would start at the feet.</summary>
    private const int RuntimePlayerObjectId = UWObjectMechanics.AdventurerObjectId;

    /// <summary>The original message when nothing fits in front of the player - string 0xFD
    /// of block 1 (seg025_711), "There is no space to drop that."; our numbering one higher. Taken
    /// from the strings since translation step 3A (2026-10-26; a literal until then), so a game-text
    /// pack gives it.</summary>
    public const int NoSpaceMessage = 0xFD + 1;

    /// <summary>The drop without room: effect 0xF at volume -10 (uw1 combat/MISSILE.C:229).</summary>
    private const int NoSpaceDropVolume = -10;

    /// <summary>
    /// Drops or throws the item at the pointer. Returns false if it stays at the pointer.
    /// </summary>
    public static bool TryDropOrThrow(Vector2 pOMousePos, Transform pOCamera, UWInventory pOInventory,
        UWLevelLoader pOLevelLoader, UWGameUI pOGameUi, Interaction pOInteraction)
    {
        if (pOInventory == null || pOInventory.CursorItem == null || pOLevelLoader == null
            || pOGameUi == null || pOCamera == null)
            return false;

        int liX;
        int liY;

        GetPointerInView(pOGameUi, pOMousePos, out liX, out liY);

        return TryDropOrThrowAtView(liX, liY, pOCamera, pOInventory, pOLevelLoader, pOInteraction);
    }

    /// <summary>
    /// TryDropOrThrow with the pointer already in the view window's coordinates (see
    /// GetPointerInView) - for the modern scheme, whose whole screen is the view and which maps
    /// the pointer onto the window itself (UWModernBags).
    /// </summary>
    public static bool TryDropOrThrowAtView(int piX, int piY, Transform pOCamera, UWInventory pOInventory,
        UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        if (pOInventory == null || pOInventory.CursorItem == null || pOLevelLoader == null || pOCamera == null)
            return false;

        UWObject lOItem = pOInventory.CursorItem;

        if (piY >= ThrowThresholdRow
            && fTryThrow(lOItem, piX, piY, pOCamera, pOLevelLoader, pOInteraction))
        {
            pOInventory.TakeCursorItem();

            // It no longer lights the player's way, even while it still burns in flight.
            pOInventory.ApplyCarriedLight();

            fNoteMoonstone(lOItem, pOLevelLoader);

            return true;
        }

        if (!fTryDrop(lOItem, pOCamera, pOInventory, pOLevelLoader, pOInteraction))
            return false;

        fNoteMoonstone(lOItem, pOLevelLoader);

        return true;
    }

    /// <summary>The moonstone, or what holds it, went into the world on this level - Gate Travel
    /// goes here now (UWMoonstoneRules; in the original right after DropOrThrowByPlayer).</summary>
    private static void fNoteMoonstone(UWObject pOItem, UWLevelLoader pOLevelLoader)
    {
        UWMoonstoneRules.OnPutIntoWorld(pOItem, pOLevelLoader.CurrentLevelIndex + 1);
    }

    /// <summary>
    /// The pointer in the original's view window coordinates: X 0 to 172 from the left,
    /// Y 0 to 113 from the BOTTOM.
    /// </summary>
    public static void GetPointerInView(UWGameUI pOGameUi, Vector2 pOMousePos, out int piX, out int piY)
    {
        int liPixelX = Mathf.Min(Mathf.FloorToInt(pOGameUi.ClassicScreen.GetHorizontalFractionInGameArea(pOMousePos) * HoleWidthPixels),
            HoleWidthPixels - 1);
        int liPixelY = Mathf.Min(Mathf.FloorToInt(pOGameUi.ClassicScreen.GetVerticalFractionInGameArea(pOMousePos) * HoleHeightPixels),
            HoleHeightPixels - 1);

        piX = Mathf.Clamp(liPixelX + HoleLeftInWindow, 0, ViewMaxX);
        piY = Mathf.Clamp(liPixelY + HoleBottomInWindow, 0, ViewMaxY);
    }

    /// <summary>
    /// The pointer in the view window's coordinates when the whole screen is the view (modern
    /// scheme): the screen's width and height stretched over the window's X 0 to 0xAC and Y 0 to
    /// 0x71 from the bottom.
    /// </summary>
    public static void GetPointerInFullScreenView(Vector2 pOMousePos, out int piX, out int piY)
    {
        float lfX = Screen.width > 0 ? Mathf.Clamp01(pOMousePos.x / Screen.width) : 0.5f;
        float lfY = Screen.height > 0 ? Mathf.Clamp01(pOMousePos.y / Screen.height) : 0.5f;

        piX = Mathf.Clamp(Mathf.FloorToInt(lfX * (ViewMaxX + 1)), 0, ViewMaxX);
        piY = Mathf.Clamp(Mathf.FloorToInt(lfY * (ViewMaxY + 1)), 0, ViewMaxY);
    }

    /// <summary>
    /// Where a missile of the player goes, from the pointer in view window coordinates
    /// (GetPointerInView) - the throw and the spell projectile alike: the original computes
    /// both in the same routine (InitPlayerProjectilesValues_seg025_D, called from
    /// DropOrThrowByPlayer_seg025_355 and ProjectileSpell_seg025_2B1).
    /// piHeading is absolute, in 256ths of the circle, 0 north clockwise; piPitch is the
    /// missile pitch, positive up, clamped to the five-bit field.
    /// </summary>
    public static void GetMissileAim(int piX, int piY, Transform pOCamera, out int piHeading, out int piPitch)
    {
        // Direction relative to the player, in 256ths of the circle:
        //     1 + ((X - 86) * 5) / 13
        // integer division truncating towards zero, like idiv. Clockwise is positive, the same
        // as the heading itself (GetCoordinateInDirection turns 0x40 - heading into a maths angle).
        // Pitch: camera pitch / 0x300 plus (Y - 56) / 6, positive is UP. The camera pitch is a
        // 16 bit angle there (UWViewpoint.PitchToDegrees has the sign).
        fAim(1 + (((piX - 0x56) * 5) / 0xD), (piY - 0x38) / 6, pOCamera, out piHeading, out piPitch);
    }

    /// <summary>GetMissileAim from the pointer in the second game's window (player_settr, the same routine
    /// over another window, UWClassicLayoutUw2.MissileAim).</summary>
    public static void GetMissileAimUw2(int piX, int piY, Transform pOCamera, out int piHeading, out int piPitch)
    {
        fAim(1 + (((piX - UWClassicLayoutUw2.MissileAim.CentreX) * 5) / 0xD), (piY - UWClassicLayoutUw2.MissileAim.CentreY) / 6,
            pOCamera, out piHeading, out piPitch);
    }

    private static void fAim(int piMissileHeading, int piPitchOffset, Transform pOCamera, out int piHeading, out int piPitch)
    {
        piPitch = (GetOriginalCameraPitch(pOCamera) / 0x300) + piPitchOffset;

        // Projectile_Pitch is a five bit field with 16 as level. UW.EXE would wrap a value
        // outside it; our camera looks further up and down than the original's, so a wrap
        // would throw backwards through the floor - clamped instead.
        piPitch = Mathf.Clamp(piPitch, -16, 15);

        piHeading = (GetPlayerHeading(pOCamera) + piMissileHeading + 0x100) & 0xFF;
    }

    /// <summary>
    /// The throw. Returns false if the start point in front of the player is blocked - then
    /// UW.EXE drops the item instead. The item is a mobile record on the motion core since
    /// 2026-10-05 (UWMissiles.LaunchFromPlayer): it flies at the ammunition type 0x0F,
    /// its life the item's quality, and lies where it comes to rest with everything it carries.
    /// </summary>
    private static bool fTryThrow(UWObject pOItem, int piX, int piY, Transform pOCamera,
        UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        if (pOLevelLoader.UWDataImporter == null)
            return false;

        GetMissileAim(piX, piY, pOCamera, out int liHeading, out int liMissilePitch);

        return fThrowAlong(pOItem, liHeading, liMissilePitch, pOLevelLoader, pOInteraction);
    }

    /// <summary>The second game's throw (ReturnObject): from the row of its window up the thing flies. False
    /// when the pointer is lower or the start is blocked; then it is dropped.</summary>
    public static bool TryThrowUw2(UWObject pOItem, int piX, int piY, Transform pOCamera, UWLevelLoader pOLevelLoader, IUWMissileHost pIShooter)
    {
        if (piY < UWClassicLayoutUw2.MissileAim.ThrowRow || pOLevelLoader.UWDataImporter == null)
            return false;

        GetMissileAimUw2(piX, piY, pOCamera, out int liHeading, out int liMissilePitch);

        return fThrowAlong(pOItem, liHeading, liMissilePitch, pOLevelLoader, pIShooter);
    }

    private static bool fThrowAlong(UWObject pOItem, int piHeading, int piPitch, UWLevelLoader pOLevelLoader, IUWMissileHost pIShooter)
    {
        // Missile objects - major class 0, minor class 1 - are the only ones that hurt what they
        // hit (UWMissileHitRules.HurtsWhatItHits, one rule with the hit since 2026-10-17).
        bool lbMissile = UWMissileHitRules.HurtsWhatItHits(pOItem.ID);

        // A thrown class 1 object hits with its own table type, -ammo (missile_newhit); only
        // ammunition is skill-scaled and of type 0x40 (2026-10-12, see
        // UWPlayerAttack.GetThrownMissileBaseDamage). The flight carries the base, its dice are
        // rolled at the hit; a throw of what is no missile carries none (since cleanup step 4.9b,
        // 2026-10-18; 0 rolled damage until then).
        bool lbTyped = lbMissile && pIShooter != null;

        return UWMissiles.Ensure(pOLevelLoader).LaunchFromPlayer(pOItem, pOItem.ID, piHeading, piPitch,
            ThrownAmmoType, lbTyped ? pIShooter.GetThrownMissileBaseDamage(pOItem.ID) : UWAttackResolution.NoMissileDamage,
            lbTyped ? pIShooter.GetThrownMissileDamageType(pOItem.ID) : UWDamageTypes.Missile, -1, pIShooter,
            pOItem.Quality, UWGameSession.Current.Game.Combat.ThrowSound) != null;
    }

    /// <summary>
    /// The drop, in the player's own facing.
    ///
    /// UW.EXE first tries (player radius + item radius + 1) eighth tiles ahead. Only if the item
    /// FITS there does it move three eighths further and test again, and it is the second test
    /// that counts (seg025_5CC to seg025_636). The item has to fit at both spots.
    ///
    /// THE HEIGHT (a deviation, bug plan B, per user 2026-11-03, not behind the option): ReturnObject
    /// puts the item at the player's z and settles it there with obj_deal, whose step height is the
    /// item's radius - dropped uphill from a slope (up to the tolerance of four) it lies inside the
    /// floor and is deleted unless the culling test spares it; level 2, 54/60 facing east, lost ale
    /// every time and a key one time in six. Ours puts it on the floor of the spot
    /// (DropCursorItemInWorld, UWLevelLoader.fSpawnObjectAt) without that test (Docs/DEVIATIONS.md),
    /// or on what can_place stood it on (a bridge's planks, a table). No ban on slopes of our own any
    /// more: can_place decides them (phase D2 W10b, 2026-12-02).
    /// </summary>
    private static bool fTryDrop(UWObject pOItem, Transform pOCamera, UWInventory pOInventory,
        UWLevelLoader pOLevelLoader, Interaction pOInteraction)
    {
        DataImport lOData = pOLevelLoader.UWDataImporter;

        if (lOData == null)
            return false;

        if (!TryFindDropSpot(pOItem, pOCamera, pOLevelLoader, out Vector3 lOSpot, out int liRestZPos))
        {
            pOInteraction?.AddGeneralMessage(NoSpaceMessage);

            // play_effect_here(0xF, 0x40, -10) (uw1 combat/MISSILE.C:229; cleanup plan 2, G14, 2026-11-28 - until then at
            // its full volume).
            UWAudioService.PlayEffect(UWSoundEffectId.Landing, NoSpaceDropVolume);

            return false;
        }

        // A burning light goes out when it is put down - only after it is sure to fit, otherwise
        // it would stay at the pointer doused.
        // A lit taper keeps burning on the ground (ExtinguishInWorld) - its light leaves the
        // pointer with it once it is down.
        bool lbWasLit = UWObjectMechanics.IsLitLight(pOItem.ID);

        if (UWObjectMechanics.ExtinguishInWorld(pOItem, lOData.Textures))
            pOInventory.ApplyCarriedLight();

        // Arrows and bolts lie in the facing (per user, 2026-09-07) - see SpawnDroppedObject.
        bool lbDropped = pOInventory.DropCursorItemInWorld(lOSpot, false, UWLevelLoader.HeadingFromDirection(pOCamera.forward),
            liRestZPos);

        if (lbWasLit)
            pOInventory.ApplyCarriedLight();

        return lbDropped;
    }

    /// <summary>
    /// The drop's spot (ReturnObject, the same in both games): the core's UWPlacement.FindDropSpot from the
    /// player's eighth, feet and 256-step heading - (player radius + item radius + 1) eighths ahead, and if
    /// the item fits there (can_place) three eighths further, where it must fit again. False when it does
    /// not - the spot is then where it was tried. piRestZPos is the top of what it would stand on there (a
    /// bridge's planks, a table), -1 for the floor. The second game's session drops through it too
    /// (UWGameScreenUw2, UW2 plan phase 3 step 3). Until phase D2 W10b (2026-12-02) an approximation stood
    /// here: a flat-tile rule, a floor check, an overlap sphere on the drawn bodies and a camera ray.
    /// </summary>
    public static bool TryFindDropSpot(UWObject pOItem, Transform pOCamera, UWLevelLoader pOLevelLoader, out Vector3 pOSpot,
        out int piRestZPos)
    {
        DataImport lOData = pOLevelLoader.UWDataImporter;
        Vector3 lOFeet = GetFeet(pOCamera);

        fGetSize(lOData, RuntimePlayerObjectId, out int liPlayerRadius, out int _);
        fGetSize(lOData, pOItem.ID, out int liItemRadius, out int _);

        int liX8 = UWViewpoint.WorldToOriginalX(lOFeet.x) >> 5;
        int liY8 = UWViewpoint.WorldToOriginalY(lOFeet.z) >> 5;
        int liSpotX8 = liX8;
        int liSpotY8 = liY8;

        piRestZPos = -1;

        UWMotionHost lOWorld = UWMotionHost.Ensure(pOLevelLoader);

        bool lbFits = lOWorld != null && lOWorld.FindDropSpot(pOItem.ID, liPlayerRadius, liItemRadius, liX8, liY8,
            UWUnits.WorldToZPos(lOFeet.y), GetPlayerHeading(pOCamera), out liSpotX8, out liSpotY8, out piRestZPos);

        pOSpot = fEighthToWorld(liSpotX8, liSpotY8, pOCamera.position.y);

        return lbFits;
    }

    /// <summary>The player's heading in 256ths of the circle, 0 is north, clockwise - the
    /// object's heading bits times 32 plus its fine heading (seg025_57C), which the original
    /// writes as PlayerFacing &gt;&gt; 8: UWHeadings.DegreesToHeadingByte, the truncation this
    /// method always did and the compass shares since 2026-10-12 (decision 23); the shift of the 16-bit facing
    /// since 2026-12-04.</summary>
    public static int GetPlayerHeading(Transform pOCamera)
    {
        return UWHeadings.DegreesToHeadingByte(pOCamera.eulerAngles.y);
    }

    /// <summary>
    /// The camera pitch as the original's 16 bit angle, positive is up. ROUNDED to the unit since 2026-12-04: the
    /// camera gives an angle back a hair short - three steps down of the classic look, 16.875 degrees, as 16.874998 -
    /// and the truncation this had made 0xBFF of the original's 0xC00, of which the aim's part (a 0x300th) is 3 and
    /// not 4. Found by the smoke run's measure of cleanup plan 2, phase E step E2c; the smoke step 'throw aim'
    /// checks every step of the classic look. The same trap as the yaw's (UWHeadings.DegreesToAngleUnits).
    /// </summary>
    public static int GetOriginalCameraPitch(Transform pOCamera)
    {
        float lfPitch = pOCamera.eulerAngles.x;

        if (lfPitch > 180f)
            lfPitch -= 360f;

        return -Mathf.RoundToInt(lfPitch * UWWorldScale.FullCircleUnits / 360f);
    }

    /// <summary>Where the player's feet are - the zpos of the player object.</summary>
    public static Vector3 GetFeet(Transform pOCamera)
    {
        UWPlayerMovement lOBody = pOCamera.GetComponentInParent<UWPlayerMovement>();

        return lOBody != null ? lOBody.BodyBottom : pOCamera.position;
    }

    /// <summary>An eighth-tile position as a world point: the one eighth-spot formula, the
    /// original's (tile &lt;&lt; 8) + (xpos &lt;&lt; 5) + 0xF, 3.75 units into the step
    /// (UWUnits.EighthsToWorldAxis, see UWPlacement). Until 2026-10-12 the drop went one unit
    /// into the step instead, "so that the rounding of the level loader lands on this spot and
    /// not on the neighbouring tile at xpos 0" - the loader rounds to the nearest spot, which
    /// the common formula hits exactly; decision 22 of the cleanup plan (the item put down
    /// in front of the player and the fit test's spot move 2.75 units into their eighth, the
    /// user tests a drop onto a floor edge before and after).</summary>
    private static Vector3 fEighthToWorld(int piEighthX, int piEighthY, float pfHeight)
    {
        return new Vector3(UWUnits.EighthsToWorldAxis(piEighthX), pfHeight, UWUnits.EighthsToWorldAxis(piEighthY));
    }

    private static void fGetSize(DataImport pOData, int piObjectId, out int piRadius, out int piHeight)
    {
        UWCommonObjectProperties.Entry lOEntry;

        if (pOData.CommonObjectProperties != null && pOData.CommonObjectProperties.TryGet(piObjectId, out lOEntry))
        {
            piRadius = lOEntry.Radius;
            piHeight = lOEntry.Height;

            return;
        }

        piRadius = 0;
        piHeight = 0;
    }
}
