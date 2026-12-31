using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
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
    public class UWLighting : UWSceneBehaviour
    {
        /// <summary>Name of the existing light object at the player in the scene.</summary>
        private const string PlayerLightName = "PlayerLight";

        /// <summary>
        /// THE PLAYER'S LIGHT, the session player's (UWPlayerLight, UWSessionPlayer.Light): the carried source from
        /// the session's inventory, the spell's brightness and Roaming Sight from the player's status, and the one rule that
        /// makes a level of them. This component writes what only the scene knows - the place's minimum, the crystal ball's
        /// visions, the debug's full brightness - and draws from it; its Changed sets the light up here. A new session or a
        /// new scene brings another light: this listens to whichever is the current session's (PlayerLight).
        /// </summary>
        private UWPlayerLight _light;

        internal UWPlayerLight PlayerLight
        {
            get
            {
                UWPlayerLight light = Scene.Session.PlayerState.Light;

                if (!ReferenceEquals(light, _light))
                {
                    if (_light != null)
                        _light.Changed -= ApplyPlayerLight;

                    _light = light;
                    _light.Changed += ApplyPlayerLight;
                }

                return _light;
            }
        }

        [Header("Player lamp")]
        [SerializeField]
        [Tooltip("Range per brightness level. One tile is 64 units wide.")]
        private float _rangePerBrightness = 90f;

        [SerializeField]
        [Tooltip("Brightness at a distance of one tile. URP uses physical falloff, the actual intensity is this times 64 squared.")]
        private float _brightnessAtOneTile = 1.2f;

        /// <summary>How strongly the strength grows with the range. Two means equal
        /// illumination at the respective edge, zero fixed strength.
        ///
        /// ONE, because in the original the lantern is only a little brighter than In Lor - that is five to four tiles and
        /// thus a quarter more. With two it would be half and too much.
        /// </summary>
        [SerializeField]
        private float _intensityRangeExponent = 1f;

        /// <summary>
        /// STOPGAP: the ranges from SHADES.DAT are multiplied by this.
        ///
        /// URP computes the falloff fixed as max(0, 1-(d²/r²)²)² - a very soft curve that
        /// leaves practically nothing long before the given range. The
        /// light sources therefore shine much shorter than the table says. Two was too little,
        /// hence FOUR here - a tuned value, not a measured one.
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
        private float _softFalloffRangeFactor = 4f;

        [SerializeField]
        private Color _lightColor = new Color(.5f, 0.5f, 0.5f);

        [SerializeField]
        [Tooltip("Strength of the flicker, 0 turns it off.")]
        [Range(0f, 0.5f)]
        private float _flickerAmount = 0.1f;

        [SerializeField]
        private float _flickerSpeed = 6.5f;

        [Header("Environment")]
        [SerializeField]
        [Tooltip("Base brightness of the scene. In the original you see practically nothing without a light source.")]
        private Color _ambientColor = new Color(0.05f, 0.05f, 0.07f);

        /// <summary>
        /// THE SECOND GAME'S MINIMUM LIGHT AS AMBIENT LIGHT IN REMASTERED (the castle is lit all through; as a point light it
        /// acted as a lantern carried by the player, falling off with distance and casting the player's shadows). The original
        /// reckons all light from the eye, so a level's minimum (DL.DAT, LevelMinimum) is there a light of that level the player
        /// always has; Remastered draws it as even ambient light instead - this much per light level, in this colour, scaled by
        /// the viewer's ambient light - and the player's point light is only what he carries or casts. The palette modes keep
        /// the original's way.
        /// </summary>
        [SerializeField]
        [Tooltip("Remastered: ambient light per level of the second game's minimum light (DL.DAT). 0 keeps it as the player's light.")]
        private float _minimumAmbientPerLevel = 0.1f;

        [SerializeField]
        [Tooltip("Remastered: the colour of the second game's minimum light as ambient light.")]
        private Color _minimumAmbientColor = new Color(1f, 0.95f, 0.85f);

        /// <summary>
        /// THE UNLIT LEVEL IN REMASTERED AND PALETTE COLOURS: the original draws the Void (UW2: levels 65 to 72 but 68)
        /// without light, every surface in its full colours (process_grid, UWRenderPathHost.IsUnlitLevel), and the palette mode
        /// does so too. In Remastered it is an even ambient light of this colour, scaled
        /// by the viewer's ambient light, in place of the dungeon's dim one; the player's light, spells and shadows still
        /// act on top, and the fog stays (the palette mode draws nothing beyond the light's reach there either).
        /// </summary>
        [SerializeField]
        [Tooltip("Remastered and Palette colours: ambient light on an unlit level (the Void). White is the full colours.")]
        private Color _unlitAmbientColor = new Color(1f, 1f, 1f);

        /// <summary>Whether the environment was last set up for an unlit level (Update follows a level change).</summary>
        private bool _appliedUnlit;

        /// <summary>Whether this level is drawn unlit through the ambient light: the URP path on an unlit level.</summary>
        private bool UnlitAsAmbient => Scene.RenderPaths != null && Scene.RenderPaths.IsUnlitLevel()
            && Scene.Graphics.DrawnPath == UWSettings.RenderModeEnum.Remastered;

        [SerializeField]
        private bool _fogEnabled = true;

        [SerializeField]
        private Color _fogColor = new Color(0.02f, 0.02f, 0.03f);

        [SerializeField]
        [Tooltip("Density of the exponential fog. Larger values shorten the view distance.")]
        private float _fogDensity = 0.0035f;

        private DataImport _data;
        private Light _playerLight;
        private float _baseIntensity;
        public bool IsBright
            => PlayerLight.FullBrightness;

        /// <summary>
        /// The carried light in the Remastered render mode.
        ///
        /// WHY IT SITS DIFFERENTLY THERE: at the eye it lights everything frontally, flat like a
        /// camera flash - every shadow falls exactly behind what casts it and stays
        /// invisible. With the placed lights that looked right, but not once the player turns on
        /// their own light. Therefore: a torch or
        /// candle shines from the hand, a lantern from the belt, a
        /// light spell from the other hand.
        ///
        /// ON THE SIDE IT IS CARRIED ON: the burning light's hand place decides - the right hand or the right shoulder right,
        /// the left ones left -, the lantern's belt place too. A burning light on the pointer shines from the main hand,
        /// a light spell that gives the light from the hand that is not the weapon hand (the character's handedness).
        /// Which light counts is the inventory's search (UWInventoryModel.CarriedLight: the brightest, of equally
        /// bright ones the first in the original's order). The settings' offsets are mirrored by their x. In addition it becomes weaker so that it does not outshine the mood of the
        /// placed lights, and it gets the colour of its item like
        /// they do (UWLightColour).
        ///
        /// Without the Remastered effects the light stays where it is - the original position is remembered
        /// the first time and restored there.
        /// </summary>
        private void ApplyRemasterCarriedLight()
        {
            if (!_knowsLightPosition)
            {
                _defaultLightPosition = _playerLight.transform.localPosition;
                _knowsLightPosition = true;
            }

            UWSettings settings = Scene.Tuning;

            bool remastered = settings != null
                && Scene.Graphics.DrawnPath == UWSettings.RenderModeEnum.Remastered;

            if (!remastered)
            {
                _playerLight.transform.localPosition = _defaultLightPosition;
                _carriedOpenFire = false;
                return;
            }

            // Which source makes the light: the carried item, unless the spell shines
            // brighter (UWPlayerLight.MagicBrightness - the original takes the larger) or a remote view has
            // its own (Brightness).
            bool fromItem = PlayerLight.CarriedLightObjectId > 0 && CarriedBrightness >= Brightness();

            // What is carried is always the LIT number (lantern 148, torch 149, candle 150),
            // the comparisons below refer to the base number 144 to 147. The colour still comes from the
            // lit image, only there is the flame visible.
            int baseId = UWDataImport.UWData.UWObjectMechanics.IsLitLight(PlayerLight.CarriedLightObjectId)
                ? PlayerLight.CarriedLightObjectId - UWDataImport.UWData.UWObjectMechanics.LitLightOffset
                : PlayerLight.CarriedLightObjectId;

            UWInventoryModel.CarriedLight carried = PlayerLight.Carried;
            bool left = !fromItem ? !carried.IsLeftHanded
                : carried.IsOnPointer ? carried.IsLeftHanded
                : carried.IsInLeftPlace;

            Vector3 offset = OnSide(!fromItem ? settings.RemasterMagicLightOffset
                : baseId == LanternObjectId ? settings.RemasterBeltLightOffset
                : settings.RemasterHandLightOffset, left);

            _playerLight.transform.localPosition = offset;

            _carriedBasePosition = offset;
            // Open fire by the light-source table (torch and candle; the lantern burns behind glass).
            _carriedOpenFire = fromItem && Scene.Session.LightSourceTable.IsOpenFire(baseId);

            _playerLight.color = fromItem
                ? UWLightColour.FromObject(Scene.Session, PlayerLight.CarriedLightObjectId, UWLightColour.Fallback, Settings.LightTone)
                : CurrentMagicLightColour();

            _baseIntensity *= settings.RemasterCarriedLightFactor;
        }

        /// <summary>
        /// The light is set up anew when the Remastered values change (UWSettings.Revision: the detail
        /// level, an Inspector edit). The render mode itself comes from UWGraphicsDetail.PathChanged.
        /// </summary>
        private void RefreshOnRemasterChange()
        {
            UWSettings settings = Scene.Tuning;

            if (settings == null || _playerLight == null)
                return;

            if (settings.Revision == _remasterRevision)
                return;

            _remasterRevision = settings.Revision;

            ApplyPlayerLight();
        }

        private int _remasterRevision = -1;

        protected override void Entered()
        {
            Scene.Graphics.PathChanged += OnRenderModeChanged;
        }

        private void OnDestroy()
        {
            if (Scene != null)
                Scene.Graphics.PathChanged -= OnRenderModeChanged;
        }

        /// <summary>The render path changed: the light is set up for it (its place, colour and
        /// shadows differ in Remastered, and the palette path has none).</summary>
        private void OnRenderModeChanged(UWSettings.RenderModeEnum mode)
        {
            ApplyPlayerLight();

            // The level's minimum light is ambient light in Remastered only.
            if (!PlayerLight.FullBrightness)
                ApplyEnvironment();
        }

        /// <summary>Whether the player carries open fire in Remastered mode - then it flickers and
        /// jitters like the placed fires.</summary>
        private bool _carriedOpenFire;

        private Vector3 _carriedBasePosition;

        /// <summary>a_lantern - the only light source that hangs at the belt.</summary>
        private const int LanternObjectId = UWObjectIds.Lantern;

        /// <summary>A light spell has no item whose colour could be taken. Daylight (Vas In Lor) and
        /// what shines brighter get a cool white so that they differ from fire.</summary>
        private static readonly Color s_magicLightColour = new Color(0.8f, 0.88f, 1f);

        /// <summary>The brightest spell light that still takes the torch's warm colour: In Lor's
        /// level 3 (UWPlayerLight.MagicBrightness).</summary>
        private const int WarmMagicBrightness = 3;

        /// <summary>
        /// THE SPELL'S LIGHT COLOUR: Light (In Lor, level 3 and below) shines
        /// yellowish like a torch - the original lights the view by level alone and has no colour to
        /// follow; Daylight stays the cool white (s_magicLightColour). The colour is the lit torch's
        /// own, from its picture as for a carried torch (UWLightColour).
        /// </summary>
        private Color CurrentMagicLightColour()
        {
            if (PlayerLight.MagicBrightness > WarmMagicBrightness)
                return UWLightColour.Toned(s_magicLightColour, Settings.LightTone);

            return UWLightColour.FromObject(Scene.Session,
                UWDataImport.UWData.UWObjectIds.Torch + UWDataImport.UWData.UWObjectIds.LitLightOffset, UWLightColour.Fallback, Settings.LightTone);
        }

        private bool _knowsLightPosition;

        private Vector3 _defaultLightPosition;


        /// <summary>Sets up the player light anew - for a render mode change that alters
        /// shadow casting (see UWRemasterLights). Otherwise this only happens when the
        /// light source or spell changes.</summary>
        public void RefreshPlayerLight()
        {
            ApplyPlayerLight();
        }

        public int CarriedLightObjectId
        {
            get { return PlayerLight.CarriedLightObjectId; }
        }

        /// <summary>Brightness level of the carried light source, 0 to 4.</summary>
        public int CarriedBrightness
        {
            get { return PlayerLight.CarriedBrightness; }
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
            get { return PlayerLight.Level(!MinimumAsAmbient); }
        }

        /// <summary>
        /// The player's brightness as the picture draws it - the core's rule (UWPlayerLight.Brightness, its one home),
        /// the place's minimum left out where Remastered draws it as ambient light.
        /// </summary>
        private int Brightness()
        {
            return PlayerLight.Brightness(!MinimumAsAmbient);
        }

        /// <summary>Whether the level's minimum light is drawn as ambient light (Remastered) rather than as the player's
        /// light (_minimumAmbientPerLevel).</summary>
        private bool MinimumAsAmbient => _minimumAmbientPerLevel > 0f
            && Scene.Graphics.DrawnPath == UWSettings.RenderModeEnum.Remastered;

        /// <summary>The second game's minimum light of the player's tile (UWDarknessUw2.TileMinimum, DL.DAT) - the
        /// session's (UWGameSession.StepLightMinimumUw2); -1, none, in the first game, which has no such light.</summary>
        public int LevelMinimum => PlayerLight.LevelMinimum;

        /// <summary>The minimum the light was last set up with; a change the session made sets it up anew (Update).</summary>
        private int _appliedMinimum = UWDarknessUw2.NoMinimum;

        private void FollowMinimum()
        {
            if (PlayerLight.LevelMinimum == _appliedMinimum)
                return;

            _appliedMinimum = PlayerLight.LevelMinimum;
            ApplyPlayerLight();

            if (!PlayerLight.FullBrightness)
                ApplyEnvironment();
        }

        /// <summary>
        /// Hangs the player's light on another object - the second game's session, whose view is the noclip
        /// camera while the player is off (UW2 plan phase 2 step 3, the second test: Remastered stayed
        /// dark, its light hung on the switched-off player).
        /// </summary>
        public void AttachPlayerLightTo(Transform parent)
        {
            if (_playerLight == null)
                _playerLight = FindPlayerLight();

            if (_playerLight == null || parent == null)
                return;

            _playerLight.transform.SetParent(parent, false);
            _playerLight.transform.localPosition = Vector3.zero;
            ApplyPlayerLight();
        }

        /// <summary>A crystal ball vision begins (hack trap 2, UWTrapPort.ShowVision); at the end of the last
        /// the brightness is the player's again, as crystal_ball's FixPlayerEquips makes it.</summary>
        public void BeginCrystalBallLight()
        {
            PlayerLight.CrystalBallViews++;

            ApplyPlayerLight();
        }

        public void EndCrystalBallLight()
        {
            if (PlayerLight.CrystalBallViews > 0)
                PlayerLight.CrystalBallViews--;

            ApplyPlayerLight();
        }

        /// <summary>
        /// The player light at the remote view (UWRemoteCamera, every frame while a view is
        /// claimed) or back at the body (null). In the original every light is around the eye,
        /// and the eye is the remote camera then; the palette path measures from the rendering
        /// camera already, the point light of the other render modes has to be carried there.
        /// </summary>
        public void FollowRemoteView(Vector3? position)
        {
            if (_playerLight == null)
                return;

            if (position.HasValue)
            {
                _followsRemoteView = true;
                _playerLight.transform.position = position.Value;

                return;
            }

            if (!_followsRemoteView)
                return;

            _followsRemoteView = false;

            ApplyPlayerLight();
        }

        private bool _followsRemoteView;

        /// <summary>
        /// THE CINEMATIC CAMERA'S LIGHT (UWCinematicCamera): in Palette colours a flight would show no
        /// shadows otherwise. While a remote view is followed, the light goes where it stood from the walking eye
        /// (CarriedLightFromEye, measured before the flight) - turned with the view's yaw, as the body turns.
        /// FollowRemoteView puts it at the eye itself, where every shadow falls behind what casts it. Only the cinematic
        /// camera calls this, after the remote camera has placed the light; Roaming Sight and the camera trap keep the eye.
        /// </summary>
        public void PlaceAtView(Vector3 position, float yaw, Vector3 fromEye)
        {
            if (_playerLight == null || !_followsRemoteView)
                return;

            _playerLight.transform.position = position + (Quaternion.Euler(0f, yaw, 0f) * fromEye);
        }

        /// <summary>
        /// Where the carried light stands from the eye now, in the eye's turn (yaw only, as the body turns): the light
        /// hangs at the BODY (FindPlayerLight, the hand or belt offset from there), below the eye, and lights from
        /// below - that is what throws the long shadows. Measured by the cinematic camera before a flight, because an
        /// offset counted from the eye would put the light too high. Zero without one.
        /// </summary>
        public Vector3 CarriedLightFromEye(Transform eye)
        {
            if (_playerLight == null || eye == null || _followsRemoteView)
                return Vector3.zero;

            Quaternion yaw = Quaternion.Euler(0f, eye.eulerAngles.y, 0f);

            return Quaternion.Inverse(yaw) * (_playerLight.transform.position - eye.position);
        }

        public void Init(DataImport data)
        {
            _data = data;

            ApplyEnvironment();
            ApplyPlayerLight();
        }

        /// <summary>An offset on one side of the body: its x to the right, or mirrored to the left. The settings' offsets are
        /// taken by their size across, whichever side they were given on.</summary>
        private static Vector3 OnSide(Vector3 offset, bool left)
        {
            return new Vector3(left ? -Mathf.Abs(offset.x) : Mathf.Abs(offset.x), offset.y, offset.z);
        }

        /// <summary>
        /// Debug: bright environment without fog, independent of the carried light source - the
        /// player torch hangs at the player and drops away during noclip exploration (the player is
        /// deactivated then), leaving everything except the immediate surroundings black.
        /// </summary>
        public void ToggleDebugBrightness()
        {
            PlayerLight.FullBrightness = !PlayerLight.FullBrightness;

            if (PlayerLight.FullBrightness)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.9f, 0.9f, 0.95f);
                RenderSettings.fog = false;
            }
            else
            {
                ApplyEnvironment();
            }
        }

        private void ApplyEnvironment()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            // The viewer's ambient light scales it (UWUserSettings.AmbientLight, with the materials' floor,
            // UWLevelMaterials.RefreshAmbientFloor).
            _appliedAmbient = Settings.AmbientLight;
            _appliedUnlit = UnlitAsAmbient;
            RenderSettings.ambientLight = (_appliedUnlit ? _unlitAmbientColor : _ambientColor) * _appliedAmbient;

            // The second game's minimum light, even all through in Remastered (_minimumAmbientPerLevel).
            if (MinimumAsAmbient && LevelMinimum > 0)
                RenderSettings.ambientLight += _minimumAmbientColor * (LevelMinimum * _minimumAmbientPerLevel * Mathf.Max(0f, _appliedAmbient));

            RenderSettings.fog = _fogEnabled;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogDensity = _fogDensity;
        }

        /// <summary>What currently contributes to brightness - read-only in the Inspector. Carried
        /// and cast are shown separately so you can see which path does not arrive.
        /// </summary>
        [Header("Read only")]
        [SerializeField]
        private int _debugCarriedLightId;

        [SerializeField]
        private int _debugCarriedBrightness;

        [SerializeField]
        private int _debugMagicBrightness;

        [SerializeField]
        private int _debugAppliedBrightness;

        [SerializeField]
        private bool _debugHasPlayerLight;

        [SerializeField]
        private float _debugLightIntensity;

        [SerializeField]
        private float _debugLightRange;

        [SerializeField]
        private Color _debugLightColour;

        /// <summary>How many UWLighting exist at runtime. More than one would be the bug:
        /// they drive the same lamp via GameObject.Find and overwrite each other.</summary>
        [SerializeField]
        private int _debugInstanceCount;

        /// <summary>How often this instance has already updated the lamp.</summary>
        [SerializeField]
        private int _debugApplyCount;

        /// <summary>
        /// Turns off the player's point light.
        ///
        /// The palette renderer has no local light sources: brightness depends
        /// solely on the light level and the distance, computed via SHADES.DAT and LIGHT.DAT.
        /// An additional URP light would double the effect. The light level itself
        /// is still maintained - the palette renderer reads it via LightLevel.
        /// </summary>
        public bool SuppressPlayerLight { get; set; }

        private void ApplyPlayerLight()
        {
            if (_playerLight == null)
                _playerLight = FindPlayerLight();

            if (_playerLight == null)
                return;

            if (SuppressPlayerLight)
            {
                _playerLight.enabled = false;
                return;
            }

            // The LARGER of carried and cast brightness, not the sum (see
            // MagicBrightness).
            _debugApplyCount++;
            _debugInstanceCount = FindObjectsByType<UWLighting>().Length;
            _debugCarriedLightId = PlayerLight.CarriedLightObjectId;
            _debugCarriedBrightness = CarriedBrightness;
            _debugMagicBrightness = PlayerLight.MagicBrightness;
            _debugHasPlayerLight = _playerLight != null;

            int brightness = Brightness();

            _debugAppliedBrightness = brightness;

            if (brightness <= 0 && !ShowsDarkLevel)
            {
                _playerLight.enabled = false;
                return;
            }

            _playerLight.enabled = true;
            _playerLight.type = LightType.Point;
            _playerLight.color = _lightColor;
            // The view distance is a table in SHADES.DAT, one tile per light level - the
            // original does not compute it. In Lor
            // is level 3 and shows four tiles, the lantern is level 4 and shows five.
            // The factor per level remains as a fallback in case the
            // file is missing.
            UWDataImport.UWData.UWShades.Entry shade;

            _playerLight.range = (_data != null && _data.GameData.Shades != null
                && _data.GameData.Shades.TryGet(brightness, out shade) && shade.ViewingDistance > 0
                ? shade.ViewingDistance * UWWorldScale.TileSize
                : Mathf.Max(brightness, 1) * _rangePerBrightness) * _softFalloffRangeFactor;
            // Shadows only in the Remastered render mode. The original has none, and with the effect switched off nothing changes.
            UWSettings renderSettings = Scene.Tuning;

            _playerLight.shadows = renderSettings != null
                && Scene.Graphics.DrawnPath == UWSettings.RenderModeEnum.Remastered
                && renderSettings.RemasterTorchShadows
                    ? LightShadows.Soft : LightShadows.None;

            // THE SHADOW'S BRIGHTNESS: it need not be black.
            if (renderSettings != null)
                _playerLight.shadowStrength = 1f - Mathf.Clamp01(renderSettings.RemasterShadowBrightness);

            // URP uses the physical one-over-distance-squared falloff. One tile is 64
            // units wide, so the intensity has to scale with the square of that size
            // - otherwise practically nothing is left at a tile's distance.
            // The strength grows with the range, otherwise the light levels do not differ
            // visibly: with one over distance squared almost nothing is left at four tiles
            // distance already, and whether the lamp ends there or only at five cannot be
            // seen (ranges 320 versus 256 are correct, but in the world no difference).
            //
            // With the exponent TWO the illumination at the respective edge is equal - the
            // lantern with five tiles then shines about one and a half times as strong as In Lor with
            // four. Zero gives a fixed strength.
            float rangeInTiles = _playerLight.range / UWWorldScale.TileSize;

            _baseIntensity = _brightnessAtOneTile
                * UWWorldScale.TileSize * UWWorldScale.TileSize
                * Mathf.Pow(Mathf.Max(rangeInTiles, 0.001f), _intensityRangeExponent);

            // The strength stays a lamp's of this reach, the light itself ends sooner: a sprite is lit by so little
            // that it would stay in sight far past the walls.
            if (brightness <= 0)
            {
                // The unlit level is Palette colours' ambient light, so the viewer's factor scales it too.
                _baseIntensity *= DarkLevelShare * Mathf.Max(0f, Settings.AmbientLight);
                _playerLight.range *= DarkLevelReach;
            }

            ApplyRemasterCarriedLight();

            _playerLight.intensity = _baseIntensity;

            _debugLightIntensity = _playerLight.intensity;
            _debugLightRange = _playerLight.range;
            _debugLightColour = _playerLight.color;
        }

        /// <summary>The strength of the unlit level against a lamp of its reach.</summary>
        private const float DarkLevelShare = 0.5f;

        /// <summary>The unlit level's reach against that of a lamp of its level, fitted by eye.</summary>
        private const float DarkLevelReach = 0.45f;

        /// <summary>
        /// PALETTE COLOURS WITHOUT A LIGHT: this mode takes its brightness from
        /// the world's light alone and the ambient light is under the table's last level, so without a light the view
        /// would be black and Gamma would change nothing. The original sees SHADES.DAT's level 0 without a light, three tiles; the
        /// player's light stays on here at that level. The Remastered mode keeps its ambient light, the Palette mode
        /// shades by the table itself.
        /// </summary>
        private bool ShowsDarkLevel
        {
            get
            {
                UWSettings settings = Scene.Tuning;

                return settings != null && settings.RemasterDemaster
                    && Scene.Graphics.DrawnPath == UWSettings.RenderModeEnum.Remastered;
            }
        }

        private Light FindPlayerLight()
        {
            GameObject existing = GameObject.Find(PlayerLightName);

            if (existing != null)
            {
                Light light = existing.GetComponent<Light>();

                if (light != null)
                    return light;
            }

            // No existing light in the scene: create one at the player.
            GameObject player = Scene.Player;

            if (player == null)
                return null;

            GameObject lightObject = new GameObject(PlayerLightName);
            lightObject.transform.SetParent(player.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 16f, 0f);

            return lightObject.AddComponent<Light>();
        }

        /// <summary>The ambient light factor the environment was last set up with.</summary>
        private float _appliedAmbient = 1f;

        /// <summary>The light colour preset the player light was last set up with.</summary>
        private int _appliedTone;

        private void Update()
        {
            // Anyone who changes position or strength of the carried light in the Inspector in
            // Remastered mode should see it immediately - otherwise UWLighting only sets up the light
            // anew for a new light source.
            RefreshOnRemasterChange();

            // The second game's minimum light, which the session's step sets as the player enters a tile.
            FollowMinimum();

            // THE VIEWER'S AMBIENT LIGHT AND LIGHT COLOUR (effects window) take effect while it is moved.
            // An unlit level (the Void) comes and goes with the level and the render mode.
            if (!PlayerLight.FullBrightness && (!Mathf.Approximately(_appliedAmbient, Settings.AmbientLight)
                || _appliedUnlit != UnlitAsAmbient))
            {
                ApplyEnvironment();

                Scene.Materials.RefreshAmbientFloor();

                if (_playerLight != null)
                    ApplyPlayerLight();
            }

            if (_appliedTone != Settings.LightTone)
            {
                _appliedTone = Settings.LightTone;

                if (_playerLight != null)
                    ApplyPlayerLight();
            }

            if (_playerLight == null || !_playerLight.enabled || _flickerAmount <= 0f)
                return;

            // The unlit level burns nothing, so nothing flickers (ShowsDarkLevel).
            if (Brightness() <= 0)
            {
                _playerLight.intensity = _baseIntensity;

                return;
            }

            // Two superimposed noise values so that the flicker does not look periodic (UWFlicker).
            float noise = UWFlicker.CarriedNoise(UWLightFlicker.Perlin, Time.time, _flickerSpeed);

            float amount = _flickerAmount;
            UWSettings fireSettings = _carriedOpenFire ? Scene.Tuning : null;

            // Open fire in the hand flickers in Remastered mode like the placed fires,
            // and its light jitters so that the shadows dance (UWFlicker.Jitter, seed 0).
            if (fireSettings != null)
            {
                amount = fireSettings.RemasterFireFlicker;

                UWFlicker.Jitter(UWLightFlicker.Perlin, 0f, Time.time, fireSettings.RemasterFireJitter,
                    out float x, out float y, out float z);

                _playerLight.transform.localPosition = _carriedBasePosition + new Vector3(x, y, z);
            }

            _playerLight.intensity = _baseIntensity * UWFlicker.CarriedFactor(amount, noise);
        }
    }
}
