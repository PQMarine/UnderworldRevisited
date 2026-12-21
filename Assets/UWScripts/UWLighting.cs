using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// Lighting of the dungeon.
///
/// In Ultima Underworld 1 there is no per-tile light - bit 8 of the tile properties
/// intended for it is always 0 according to the format description - and none of the nine
/// levels contains a burning light source. All light comes from the
/// light source object the player carries. That is exactly why the abyss is pitch dark
/// without a torch.
///
/// The brightness level of the carried object is stored in OBJECTS.DAT and ranges from 0 to
/// 4; here it determines, together with the light spell (the larger of the two counts),
/// range and strength of the player lamp.
/// </summary>
public class UWLighting : MonoBehaviour
{
    /// <summary>Name of the existing light object at the player in the scene.</summary>
    private const string PlayerLightName = "PlayerLight";

    /// <summary>
    /// THE PLAYER'S LIGHT, the session player's (UWPlayerLight, UWSessionPlayer.Light; cleanup plan 2, G-f2, 2026-12-18 -
    /// this component made it, with a start id from the scene, and handed it over until then): the carried source from
    /// the session's inventory, the spell's brightness and Roaming Sight from the player's status, and the one rule that
    /// makes a level of them. This component writes what only the scene knows - the place's minimum, the crystal ball's
    /// visions, the debug's full brightness - and draws from it; its Changed sets the light up here. A new session or a
    /// new scene brings another light: this listens to whichever is the current session's (fLight).
    /// </summary>
    private UWPlayerLight mOLight;

    /// <summary>The light without a session (none has begun yet).</summary>
    private readonly UWPlayerLight mOIdleLight = new UWPlayerLight();

    private UWPlayerLight fLight
    {
        get
        {
            UWPlayerLight lOLight = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Light : mOIdleLight;

            if (!ReferenceEquals(lOLight, mOLight))
            {
                if (mOLight != null)
                    mOLight.Changed -= fApplyPlayerLight;

                mOLight = lOLight;
                mOLight.Changed += fApplyPlayerLight;
            }

            return mOLight;
        }
    }

    /// <summary>The light's state itself, for the smoke run's comparison with the session's player.</summary>
    public UWPlayerLight PlayerLightState => fLight;

    [Header("Player lamp")]
    [SerializeField]
    [Tooltip("Range per brightness level. One tile is 64 units wide.")]
    private float mfRangePerBrightness = 90f;

    [SerializeField]
    [Tooltip("Brightness at a distance of one tile. URP uses physical falloff, the actual intensity is this times 64 squared.")]
    private float mfBrightnessAtOneTile = 1.2f;

    /// <summary>How strongly the strength grows with the range. Two means equal
    /// illumination at the respective edge, zero the earlier behaviour with fixed strength.
    ///
    /// ONE, because in the original the lantern is only a little brighter than In Lor (per
    /// user, 2026-09-05) - that is five to four tiles and thus a quarter more. With
    /// two it would be half and too much.
    /// </summary>
    [SerializeField]
    private float mfIntensityRangeExponent = 1f;

    /// <summary>
    /// STOPGAP: the ranges from SHADES.DAT are multiplied by this.
    ///
    /// URP computes the falloff fixed as max(0, 1-(d²/r²)²)² - a very soft curve that
    /// leaves practically nothing long before the given range. The
    /// light sources therefore shine much shorter than the table says. Two was too little,
    /// hence FOUR here (per user, 2026-09-05) - a tuned value, not a measured one.
    ///
    /// The ratio of the light levels to each other stays correct, because all get the same
    /// factor - including the strength that results from the range.
    ///
    /// REMOVE IT as soon as the renderer is rebuilt: the original shades via the
    /// palette tables from SHADES.DAT and does not know this curve at all. A custom
    /// falloff can only be set in URP via a custom version of DistanceAttenuation in
    /// the shader library, there is no setting for it.
    /// </summary>
    [SerializeField]
    private float mfSoftFalloffRangeFactor = 4f;

    [SerializeField]
    private Color mOLightColor = new Color(.5f, 0.5f, 0.5f);

    [SerializeField]
    [Tooltip("Strength of the flicker, 0 turns it off.")]
    [Range(0f, 0.5f)]
    private float mfFlickerAmount = 0.1f;

    [SerializeField]
    private float mfFlickerSpeed = 6.5f;

    [Header("Environment")]
    [SerializeField]
    [Tooltip("Base brightness of the scene. In the original you see practically nothing without a light source.")]
    private Color mOAmbientColor = new Color(0.05f, 0.05f, 0.07f);

    /// <summary>
    /// THE SECOND GAME'S MINIMUM LIGHT AS AMBIENT LIGHT IN REMASTERED (per user 2026-11-20: the castle is lit all
    /// through, and in Remastered its light acted as a lantern carried by the player, falling off with distance and
    /// casting the player's shadows). The original reckons all light from the eye, so a level's minimum (DL.DAT,
    /// LevelMinimum) is there a light of that level the player always has; Remastered draws it as even ambient light
    /// instead - this much per light level, in this colour, scaled by the viewer's ambient light - and the player's point
    /// light is only what he carries or casts. The palette modes keep the original's way.
    /// </summary>
    [SerializeField]
    [Tooltip("Remastered: ambient light per level of the second game's minimum light (DL.DAT). 0 keeps it as the player's light.")]
    private float mfMinimumAmbientPerLevel = 0.1f;

    [SerializeField]
    [Tooltip("Remastered: the colour of the second game's minimum light as ambient light.")]
    private Color mOMinimumAmbientColor = new Color(1f, 0.95f, 0.85f);

    /// <summary>
    /// THE UNLIT LEVEL IN REMASTERED AND PALETTE COLOURS (per user 2026-12-17, "Hell, Licht bleibt"; the same day for
    /// Palette colours): the original draws the Void (UW2: levels 65 to 72 but 68) without light, every surface in
    /// its full colours (process_grid, UWRenderPathHost.IsUnlitLevel), and the palette mode does so since 2026-10-11.
    /// The URP path left it dark without a light until then. There it is an even ambient light of this colour, scaled
    /// by the viewer's ambient light, in place of the dungeon's dim one; the player's light, spells and shadows still
    /// act on top, and the fog stays (the palette mode draws nothing beyond the light's reach there either).
    /// </summary>
    [SerializeField]
    [Tooltip("Remastered and Palette colours: ambient light on an unlit level (the Void). White is the full colours.")]
    private Color mOUnlitAmbientColor = new Color(1f, 1f, 1f);

    /// <summary>Whether the environment was last set up for an unlit level (Update follows a level change).</summary>
    private bool mbAppliedUnlit;

    /// <summary>Whether this level is drawn unlit through the ambient light: the URP path on an unlit level.</summary>
    private static bool fUnlitAsAmbient => UWRenderPathHost.IsUnlitLevel
        && UWRenderPathHost.Mode == UnderworldRevisited.UWSettings.RenderModeEnum.Remastered;

    [SerializeField]
    private bool mbFogEnabled = true;

    [SerializeField]
    private Color mOFogColor = new Color(0.02f, 0.02f, 0.03f);

    [SerializeField]
    [Tooltip("Density of the exponential fog. Larger values shorten the view distance.")]
    private float mfFogDensity = 0.0035f;

    private DataImport mOData;
    private Light mOPlayerLight;
    private float mfBaseIntensity;
    public bool IsBright
        => fLight.FullBrightness;

    /// <summary>
    /// The carried light in the Remastered render mode.
    ///
    /// WHY IT SITS DIFFERENTLY THERE: at the eye it lights everything frontally, flat like a
    /// camera flash - every shadow falls exactly behind what casts it and stays
    /// invisible. With the placed lights it looked right, but no longer once the player turned on
    /// their own light (per user, 2026-09-12). Therefore: a torch or
    /// candle shines from the hand, a lantern from the belt (per user), a
    /// light spell from the other hand.
    ///
    /// ON THE SIDE IT IS CARRIED ON (per user, 2026-12-05; until then a torch was always right, the lantern in the
    /// middle, the spell left): the burning light's hand place decides - the right hand or the right shoulder right,
    /// the left ones left -, the lantern's belt place too. A burning light on the pointer shines from the main hand,
    /// a light spell that gives the light from the hand that is not the weapon hand (the character's handedness).
    /// Which light counts stays the inventory's search (UWInventoryModel.CarriedLight: the brightest, of equally
    /// bright ones the first in the original's order). The settings' offsets are mirrored by their x. In addition it becomes weaker so that it does not outshine the mood of the
    /// placed lights, and it gets the colour of its item like
    /// they do (UWLightColour).
    ///
    /// Without the Remastered effects everything stays as it was - the original position is remembered
    /// the first time and restored there.
    /// </summary>
    private void fApplyRemasterCarriedLight()
    {
        if (!mbKnowsLightPosition)
        {
            mODefaultLightPosition = mOPlayerLight.transform.localPosition;
            mbKnowsLightPosition = true;
        }

        UnderworldRevisited.UWSettings lOSettings = UnderworldRevisited.UWSettings.Instance;

        bool lbRemastered = lOSettings != null
            && UWRenderPathHost.Mode == UnderworldRevisited.UWSettings.RenderModeEnum.Remastered;

        if (!lbRemastered)
        {
            mOPlayerLight.transform.localPosition = mODefaultLightPosition;
            mbCarriedOpenFire = false;
            return;
        }

        // Which source makes the light: the carried item, unless the spell shines
        // brighter (UWPlayerLight.MagicBrightness - the original takes the larger) or a remote view has
        // its own (fBrightness).
        bool lbFromItem = fLight.CarriedLightObjectId > 0 && CarriedBrightness >= fBrightness();

        // What is carried is always the LIT number (lantern 148, torch 149, candle 150),
        // the comparisons below refer to the base number 144 to 147. The colour still comes from the
        // lit image, only there is the flame visible.
        // Without this the torch in the hand did not flicker and the lantern did not hang at the
        // belt (per user, 2026-09-13: "shadow does not move").
        int liBaseId = UWDataImport.UWData.UWObjectMechanics.IsLitLight(fLight.CarriedLightObjectId)
            ? fLight.CarriedLightObjectId - UWDataImport.UWData.UWObjectMechanics.LitLightOffset
            : fLight.CarriedLightObjectId;

        UWInventoryModel.CarriedLight lOCarried = fLight.Carried;
        bool lbLeft = !lbFromItem ? !lOCarried.IsLeftHanded
            : lOCarried.IsOnPointer ? lOCarried.IsLeftHanded
            : lOCarried.IsInLeftPlace;

        Vector3 lOOffset = fOnSide(!lbFromItem ? lOSettings.RemasterMagicLightOffset
            : liBaseId == LanternObjectId ? lOSettings.RemasterBeltLightOffset
            : lOSettings.RemasterHandLightOffset, lbLeft);

        mOPlayerLight.transform.localPosition = lOOffset;

        mOCarriedBasePosition = lOOffset;
        // Open fire by the light-source table (torch and candle; the lantern burns behind glass).
        mbCarriedOpenFire = lbFromItem && UWLightSourceTable.IsOpenFire(liBaseId);

        mOPlayerLight.color = lbFromItem
            ? UWLightColour.FromObject(mOData, fLight.CarriedLightObjectId, UWLightColour.Fallback)
            : fMagicLightColour();

        mfBaseIntensity *= lOSettings.RemasterCarriedLightFactor;
    }

    /// <summary>
    /// The light is set up anew when the Remastered values change (UWSettings.Revision: the detail
    /// level, an Inspector edit) - until 2026-10-24 a hash of six of them, the render mode among
    /// them, taken every frame. The render mode itself comes from UWRenderPathHost.OnChanged.
    /// </summary>
    private void fRefreshOnRemasterChange()
    {
        UnderworldRevisited.UWSettings lOSettings = UnderworldRevisited.UWSettings.Instance;

        if (lOSettings == null || mOPlayerLight == null)
            return;

        if (lOSettings.Revision == miRemasterRevision)
            return;

        miRemasterRevision = lOSettings.Revision;

        fApplyPlayerLight();
    }

    private int miRemasterRevision = -1;

    private void OnEnable()
    {
        UWRenderPathHost.OnChanged += fOnRenderModeChanged;
    }

    private void OnDisable()
    {
        UWRenderPathHost.OnChanged -= fOnRenderModeChanged;
    }

    /// <summary>The render path changed: the light is set up for it (its place, colour and
    /// shadows differ in Remastered, and the palette path has none).</summary>
    private void fOnRenderModeChanged(UnderworldRevisited.UWSettings.RenderModeEnum peMode)
    {
        fApplyPlayerLight();

        // The level's minimum light is ambient light in Remastered only.
        if (!fLight.FullBrightness)
            fApplyEnvironment();
    }

    /// <summary>Whether the player carries open fire in Remastered mode - then it flickers and
    /// jitters like the placed fires.</summary>
    private bool mbCarriedOpenFire;

    private Vector3 mOCarriedBasePosition;

    /// <summary>a_lantern - the only light source that hangs at the belt.</summary>
    private const int LanternObjectId = UWObjectIds.Lantern;

    /// <summary>A light spell has no item whose colour could be taken. Daylight (Vas In Lor) and
    /// what shines brighter get a cool white so that they differ from fire.</summary>
    private static readonly Color MagicLightColour = new Color(0.8f, 0.88f, 1f);

    /// <summary>The brightest spell light that still takes the torch's warm colour: In Lor's
    /// level 3 (UWPlayerLight.MagicBrightness).</summary>
    private const int WarmMagicBrightness = 3;

    /// <summary>
    /// THE SPELL'S LIGHT COLOUR (per user, 2026-10-24): Light (In Lor, level 3 and below) shines
    /// yellowish like a torch - the original lights the view by level alone and has no colour to
    /// follow; Daylight stays the cool white (MagicLightColour). The colour is the lit torch's
    /// own, from its picture as for a carried torch (UWLightColour).
    /// </summary>
    private Color fMagicLightColour()
    {
        if (fLight.MagicBrightness > WarmMagicBrightness)
            return UWLightColour.Toned(MagicLightColour);

        return UWLightColour.FromObject(mOData,
            UWDataImport.UWData.UWObjectIds.Torch + UWDataImport.UWData.UWObjectIds.LitLightOffset, UWLightColour.Fallback);
    }

    private bool mbKnowsLightPosition;

    private Vector3 mODefaultLightPosition;


    /// <summary>Sets up the player light anew - for a render mode change that alters
    /// shadow casting (see UWRemasterLights). Otherwise this only happens when the
    /// light source or spell changes.</summary>
    public void RefreshPlayerLight()
    {
        fApplyPlayerLight();
    }

    public int CarriedLightObjectId
    {
        get { return fLight.CarriedLightObjectId; }
    }

    /// <summary>Brightness level of the carried light source, 0 to 4.</summary>
    public int CarriedBrightness
    {
        get { return fLight.CarriedBrightness; }
    }

    /// <summary>
    /// The player's light level, 0 to 7 - the LARGER of carried and
    /// cast brightness, capped to the eight entries of SHADES.DAT.
    ///
    /// In the original this is the ONLY quantity from which the lighting of the whole
    /// scene results: together with the distance to the camera it determines every pixel via SHADES.DAT and
    /// LIGHT.DAT. Wall torches light up nothing, they are only bright
    /// images. Groundwork for the palette renderer, see UWShadePalette.
    ///
    /// The full brightness toggle (key B) yields the highest level here.
    /// </summary>
    public int LightLevel
    {
        get { return fLight.Level(!fMinimumAsAmbient); }
    }

    /// <summary>
    /// THE LIGHT LEVEL OF THE RULES: what the player sees by in the game's terms - the rows the light reaches for the
    /// automap's exploration (UWPlayerTerrain) and the second game's view distance (UWWorldViewUw2) - in EVERY render
    /// mode. LightLevel leaves the second game's level minimum out under Remastered, where it is drawn as ambient
    /// light instead, and until 2026-11-26 the rules read that, so the render mode changed what the player explored
    /// (cleanup plan 2, section 2 item 1). The minimum always counts here, as set_light(max(light_act, loc_lght))
    /// does (uw2 game/PLAYDATA.C:413-416).
    /// </summary>
    public int GameLightLevel
    {
        get { return fLight.RuleLevel; }
    }

    /// <summary>
    /// The player's brightness as the picture draws it - the core's rule (UWPlayerLight.Brightness, its one home),
    /// the place's minimum left out where Remastered draws it as ambient light.
    /// </summary>
    private int fBrightness()
    {
        return fLight.Brightness(!fMinimumAsAmbient);
    }

    /// <summary>Whether the level's minimum light is drawn as ambient light (Remastered) rather than as the player's
    /// light (mfMinimumAmbientPerLevel).</summary>
    private bool fMinimumAsAmbient => mfMinimumAmbientPerLevel > 0f
        && UWRenderPathHost.Mode == UnderworldRevisited.UWSettings.RenderModeEnum.Remastered;

    /// <summary>The second game's minimum light of the player's tile (UWDarknessUw2.TileMinimum, DL.DAT; UW2 plan phase 2
    /// step 3) - the session's (UWGameSession.StepLightMinimumUw2 since cleanup plan 2 G-f4c-2, UWWorldViewUw2 set it here
    /// until then); -1, none, in the first game, which has no such light.</summary>
    public int LevelMinimum => fLight.LevelMinimum;

    /// <summary>The minimum the light was last set up with; a change the session made sets it up anew (Update).</summary>
    private int miAppliedMinimum = UWDarknessUw2.NoMinimum;

    private void fFollowMinimum()
    {
        if (fLight.LevelMinimum == miAppliedMinimum)
            return;

        miAppliedMinimum = fLight.LevelMinimum;
        fApplyPlayerLight();

        if (!fLight.FullBrightness)
            fApplyEnvironment();
    }

    /// <summary>
    /// Hangs the player's light on another object - the second game's session, whose view is the noclip
    /// camera while the player is off (UW2 plan phase 2 step 3, the second test: Remastered stayed
    /// dark, its light hung on the switched-off player).
    /// </summary>
    public void AttachPlayerLightTo(Transform pOParent)
    {
        if (mOPlayerLight == null)
            mOPlayerLight = fFindPlayerLight();

        if (mOPlayerLight == null || pOParent == null)
            return;

        mOPlayerLight.transform.SetParent(pOParent, false);
        mOPlayerLight.transform.localPosition = Vector3.zero;
        fApplyPlayerLight();
    }

    /// <summary>A crystal ball vision begins (hack trap 2, UWTriggerSystem.FireCameraTrap); at the end of the last
    /// the brightness is the player's again, as crystal_ball's FixPlayerEquips makes it.</summary>
    public void BeginCrystalBallLight()
    {
        fLight.CrystalBallViews++;

        fApplyPlayerLight();
    }

    public void EndCrystalBallLight()
    {
        if (fLight.CrystalBallViews > 0)
            fLight.CrystalBallViews--;

        fApplyPlayerLight();
    }

    /// <summary>
    /// The player light at the remote view (UWRemoteCamera, every frame while a view is
    /// claimed) or back at the body (null). In the original every light is around the eye,
    /// and the eye is the remote camera then; the palette path measures from the rendering
    /// camera already, the point light of the other render modes has to be carried there.
    /// </summary>
    public void FollowRemoteView(Vector3? pOPosition)
    {
        if (mOPlayerLight == null)
            return;

        if (pOPosition.HasValue)
        {
            mbFollowsRemoteView = true;
            mOPlayerLight.transform.position = pOPosition.Value;

            return;
        }

        if (!mbFollowsRemoteView)
            return;

        mbFollowsRemoteView = false;

        fApplyPlayerLight();
    }

    private bool mbFollowsRemoteView;

    /// <summary>
    /// THE CINEMATIC CAMERA'S LIGHT (UWCinematicCamera, per user 2026-11-13: in Palette colours the flight showed no
    /// shadows): while a remote view is followed, the light goes where it stood from the walking eye
    /// (CarriedLightFromEye, measured before the flight) - turned with the view's yaw, as the body turns.
    /// FollowRemoteView puts it at the eye itself, where every shadow falls behind what casts it. Only the cinematic
    /// camera calls this, after the remote camera has placed the light; Roaming Sight and the camera trap keep the eye.
    /// </summary>
    public void PlaceAtView(Vector3 pOPosition, float pfYaw, Vector3 pOFromEye)
    {
        if (mOPlayerLight == null || !mbFollowsRemoteView)
            return;

        mOPlayerLight.transform.position = pOPosition + (Quaternion.Euler(0f, pfYaw, 0f) * pOFromEye);
    }

    /// <summary>
    /// Where the carried light stands from the eye now, in the eye's turn (yaw only, as the body turns): the light
    /// hangs at the BODY (fFindPlayerLight, the hand or belt offset from there), below the eye, and lights from
    /// below - that is what throws the long shadows. Measured by the cinematic camera before a flight (per user
    /// 2026-11-13: an offset counted from the eye put the light too high, the ledge's shadow went). Zero without one.
    /// </summary>
    public Vector3 CarriedLightFromEye(Transform pOEye)
    {
        if (mOPlayerLight == null || pOEye == null || mbFollowsRemoteView)
            return Vector3.zero;

        Quaternion lOYaw = Quaternion.Euler(0f, pOEye.eulerAngles.y, 0f);

        return Quaternion.Inverse(lOYaw) * (mOPlayerLight.transform.position - pOEye.position);
    }

    public void Init(DataImport pOData)
    {
        mOData = pOData;

        fApplyEnvironment();
        fApplyPlayerLight();
    }

    /// <summary>An offset on one side of the body: its x to the right, or mirrored to the left. The settings' offsets are
    /// taken by their size across, whichever side they were given on.</summary>
    private static Vector3 fOnSide(Vector3 pOOffset, bool pbLeft)
    {
        return new Vector3(pbLeft ? -Mathf.Abs(pOOffset.x) : Mathf.Abs(pOOffset.x), pOOffset.y, pOOffset.z);
    }

    /// <summary>
    /// Debug: bright environment without fog, independent of the carried light source - the
    /// player torch hangs at the player and drops away during noclip exploration (the player is
    /// deactivated then), leaving everything except the immediate surroundings black.
    /// </summary>
    public void ToggleDebugBrightness()
    {
        fLight.FullBrightness = !fLight.FullBrightness;

        if (fLight.FullBrightness)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.9f, 0.9f, 0.95f);
            RenderSettings.fog = false;
        }
        else
        {
            fApplyEnvironment();
        }
    }

    private void fApplyEnvironment()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        // The viewer's ambient light scales it (UWUserSettings.AmbientLight, with the materials' floor,
        // UWLevelLoader.RefreshAmbientFloor).
        mfAppliedAmbient = UWUserSettings.AmbientLight;
        mbAppliedUnlit = fUnlitAsAmbient;
        RenderSettings.ambientLight = (mbAppliedUnlit ? mOUnlitAmbientColor : mOAmbientColor) * mfAppliedAmbient;

        // The second game's minimum light, even all through in Remastered (mfMinimumAmbientPerLevel).
        if (fMinimumAsAmbient && LevelMinimum > 0)
            RenderSettings.ambientLight += mOMinimumAmbientColor * (LevelMinimum * mfMinimumAmbientPerLevel * Mathf.Max(0f, mfAppliedAmbient));

        RenderSettings.fog = mbFogEnabled;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = mOFogColor;
        RenderSettings.fogDensity = mfFogDensity;
    }

    /// <summary>What currently contributes to brightness - read-only in the Inspector. Carried
    /// and cast are shown separately so you can see which path does not arrive.
    /// </summary>
    [Header("Read only")]
    [SerializeField]
    private int miDebugCarriedLightId;

    [SerializeField]
    private int miDebugCarriedBrightness;

    [SerializeField]
    private int miDebugMagicBrightness;

    [SerializeField]
    private int miDebugAppliedBrightness;

    [SerializeField]
    private bool mbDebugHasPlayerLight;

    [SerializeField]
    private float mfDebugLightIntensity;

    [SerializeField]
    private float mfDebugLightRange;

    [SerializeField]
    private Color mODebugLightColour;

    /// <summary>How many UWLighting exist at runtime. More than one would be the bug:
    /// they drive the same lamp via GameObject.Find and overwrite each other.</summary>
    [SerializeField]
    private int miDebugInstanceCount;

    /// <summary>How often this instance has already updated the lamp.</summary>
    [SerializeField]
    private int miDebugApplyCount;

    /// <summary>
    /// Turns off the player's point light.
    ///
    /// The palette renderer has no local light sources: brightness depends
    /// solely on the light level and the distance, computed via SHADES.DAT and LIGHT.DAT.
    /// An additional URP light would double the effect. The light level itself
    /// is still maintained - the palette renderer reads it via LightLevel.
    /// </summary>
    public bool SuppressPlayerLight { get; set; }

    private void fApplyPlayerLight()
    {
        if (mOPlayerLight == null)
            mOPlayerLight = fFindPlayerLight();

        if (mOPlayerLight == null)
            return;

        if (SuppressPlayerLight)
        {
            mOPlayerLight.enabled = false;
            return;
        }

        // The LARGER of carried and cast brightness, not the sum (see
        // MagicBrightness).
        miDebugApplyCount++;
        miDebugInstanceCount = FindObjectsByType<UWLighting>().Length;
        miDebugCarriedLightId = fLight.CarriedLightObjectId;
        miDebugCarriedBrightness = CarriedBrightness;
        miDebugMagicBrightness = fLight.MagicBrightness;
        mbDebugHasPlayerLight = mOPlayerLight != null;

        int liBrightness = fBrightness();

        miDebugAppliedBrightness = liBrightness;

        if (liBrightness <= 0 && !fShowsDarkLevel)
        {
            mOPlayerLight.enabled = false;
            return;
        }

        mOPlayerLight.enabled = true;
        mOPlayerLight.type = LightType.Point;
        mOPlayerLight.color = mOLightColor;
        // The view distance is a table in SHADES.DAT, one tile per light level - the
        // original does not compute it. Two tests by the user match it exactly: In Lor
        // is level 3 and shows four tiles, the lantern is level 4 and shows five
        // (2026-09-03). The factor per level used earlier remains as a fallback in case the
        // file is missing.
        UWDataImport.UWData.UWShades.Entry lOShade;

        mOPlayerLight.range = (mOData != null && mOData.Shades != null
            && mOData.Shades.TryGet(liBrightness, out lOShade) && lOShade.ViewingDistance > 0
            ? lOShade.ViewingDistance * UWWorldScale.TileSize
            : Mathf.Max(liBrightness, 1) * mfRangePerBrightness) * mfSoftFalloffRangeFactor;
        // Shadows only in the Remastered render mode (per user, 2026-09-12: "shadows from the
        // torch light"). The original has none, and with the effect switched off nothing changes.
        UnderworldRevisited.UWSettings lORenderSettings = UnderworldRevisited.UWSettings.Instance;

        mOPlayerLight.shadows = lORenderSettings != null
            && UWRenderPathHost.Mode == UnderworldRevisited.UWSettings.RenderModeEnum.Remastered
            && lORenderSettings.RemasterTorchShadows
                ? LightShadows.Soft : LightShadows.None;

        // THE SHADOW'S BRIGHTNESS (per user, 2026-10-30, with demastering): it need not be black.
        if (lORenderSettings != null)
            mOPlayerLight.shadowStrength = 1f - Mathf.Clamp01(lORenderSettings.RemasterShadowBrightness);

        // URP uses the physical one-over-distance-squared falloff. One tile is 64
        // units wide, so the intensity has to scale with the square of that size
        // - otherwise practically nothing is left at a tile's distance.
        // The strength grows with the range, otherwise the light levels do not differ
        // visibly: with one over distance squared almost nothing is left at four tiles
        // distance already, and whether the lamp ends there or only at five cannot be
        // seen (per user, 2026-09-05: ranges 320 versus 256 correct, but in the world
        // no difference).
        //
        // With the exponent TWO the illumination at the respective edge is equal - the
        // lantern with five tiles then shines about one and a half times as strong as In Lor with
        // four. Zero restores the old behaviour.
        float lfRangeInTiles = mOPlayerLight.range / UWWorldScale.TileSize;

        mfBaseIntensity = mfBrightnessAtOneTile
            * UWWorldScale.TileSize * UWWorldScale.TileSize
            * Mathf.Pow(Mathf.Max(lfRangeInTiles, 0.001f), mfIntensityRangeExponent);

        // The strength stays a lamp's of this reach, the light itself ends sooner: a sprite is lit by so little
        // that it stayed in sight far past the walls (per user with a screenshot, 2026-11-03).
        if (liBrightness <= 0)
        {
            // The unlit level is Palette colours' ambient light, so the viewer's factor scales it too.
            mfBaseIntensity *= DarkLevelShare * Mathf.Max(0f, UWUserSettings.AmbientLight);
            mOPlayerLight.range *= DarkLevelReach;
        }

        fApplyRemasterCarriedLight();

        mOPlayerLight.intensity = mfBaseIntensity;

        mfDebugLightIntensity = mOPlayerLight.intensity;
        mfDebugLightRange = mOPlayerLight.range;
        mODebugLightColour = mOPlayerLight.color;
    }

    /// <summary>The strength of the unlit level against a lamp of its reach.</summary>
    private const float DarkLevelShare = 0.5f;

    /// <summary>The unlit level's reach against that of a lamp of its level, fitted by eye.</summary>
    private const float DarkLevelReach = 0.45f;

    /// <summary>
    /// PALETTE COLOURS WITHOUT A LIGHT (per user 2026-11-02, reported on Reddit): this mode takes its brightness from
    /// the world's light alone and the ambient light is under the table's last level, so the start of the game was
    /// black and Gamma changed nothing. The original sees SHADES.DAT's level 0 without a light, three tiles; the
    /// player's light stays on here at that level. The Remastered mode keeps its ambient light, the Palette mode
    /// shades by the table itself.
    /// </summary>
    private static bool fShowsDarkLevel
    {
        get
        {
            UnderworldRevisited.UWSettings lOSettings = UnderworldRevisited.UWSettings.Instance;

            return lOSettings != null && lOSettings.RemasterDemaster
                && UWRenderPathHost.Mode == UnderworldRevisited.UWSettings.RenderModeEnum.Remastered;
        }
    }

    private Light fFindPlayerLight()
    {
        GameObject lOExisting = GameObject.Find(PlayerLightName);

        if (lOExisting != null)
        {
            Light lOLight = lOExisting.GetComponent<Light>();

            if (lOLight != null)
                return lOLight;
        }

        // No existing light in the scene: create one at the player.
        GameObject lOPlayer = UWScene.Player;

        if (lOPlayer == null)
            return null;

        GameObject lOObject = new GameObject(PlayerLightName);
        lOObject.transform.SetParent(lOPlayer.transform, false);
        lOObject.transform.localPosition = new Vector3(0f, 16f, 0f);

        return lOObject.AddComponent<Light>();
    }

    /// <summary>The ambient light factor the environment was last set up with.</summary>
    private float mfAppliedAmbient = 1f;

    /// <summary>The light colour preset the player light was last set up with.</summary>
    private int miAppliedTone;

    private void Update()
    {
        // Anyone who changes position or strength of the carried light in the Inspector in
        // Remastered mode should see it immediately - otherwise UWLighting only sets up the light
        // anew for a new light source.
        fRefreshOnRemasterChange();

        // The second game's minimum light, which the session's step sets as the player enters a tile.
        fFollowMinimum();

        // THE VIEWER'S AMBIENT LIGHT AND LIGHT COLOUR (effects window) take effect while it is moved.
        // An unlit level (the Void) comes and goes with the level and the render mode.
        if (!fLight.FullBrightness && (!Mathf.Approximately(mfAppliedAmbient, UWUserSettings.AmbientLight)
            || mbAppliedUnlit != fUnlitAsAmbient))
        {
            fApplyEnvironment();

            if (UWScene.LevelLoader != null)
                UWScene.LevelLoader.RefreshAmbientFloor();

            if (mOPlayerLight != null)
                fApplyPlayerLight();
        }

        if (miAppliedTone != UWUserSettings.LightTone)
        {
            miAppliedTone = UWUserSettings.LightTone;

            if (mOPlayerLight != null)
                fApplyPlayerLight();
        }

        if (mOPlayerLight == null || !mOPlayerLight.enabled || mfFlickerAmount <= 0f)
            return;

        // The unlit level burns nothing, so nothing flickers (fShowsDarkLevel).
        if (fBrightness() <= 0)
        {
            mOPlayerLight.intensity = mfBaseIntensity;

            return;
        }

        // Two superimposed noise values so that the flicker does not look periodic (UWFlicker).
        float lfNoise = UWFlicker.CarriedNoise(UWLightFlicker.Perlin, Time.time, mfFlickerSpeed);

        float lfAmount = mfFlickerAmount;
        UnderworldRevisited.UWSettings lOFireSettings = mbCarriedOpenFire ? UnderworldRevisited.UWSettings.Instance : null;

        // Open fire in the hand flickers in Remastered mode like the placed fires,
        // and its light jitters so that the shadows dance (UWFlicker.Jitter, seed 0).
        if (lOFireSettings != null)
        {
            lfAmount = lOFireSettings.RemasterFireFlicker;

            UWFlicker.Jitter(UWLightFlicker.Perlin, 0f, Time.time, lOFireSettings.RemasterFireJitter,
                out float lfX, out float lfY, out float lfZ);

            mOPlayerLight.transform.localPosition = mOCarriedBasePosition + new Vector3(lfX, lfY, lfZ);
        }

        mOPlayerLight.intensity = mfBaseIntensity * UWFlicker.CarriedFactor(lfAmount, lfNoise);
    }
}
