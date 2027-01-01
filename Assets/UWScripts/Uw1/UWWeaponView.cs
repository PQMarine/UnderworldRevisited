using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The weapon hand and the power gem as textures. The swing itself is engine-free (UWWeaponSwing) and the session
    /// player's (UWSessionPlayer.Swing): the session steps it, this class converts the pictures it chooses (Sync).
    /// The classic HUD and the modern scheme
    /// read the textures through UWCharacter.Weapon.
    /// </summary>
    public sealed class UWWeaponView
    {
        /// <summary>The character whose picture this is.</summary>
        private readonly UWSceneBehaviour _owner;

        public UWWeaponView(UWSceneBehaviour owner)
        {
            _owner = owner;
        }

        /// <summary>The swing itself (engine-free): the current session player's.</summary>
        public UWWeaponSwing Swing => _owner.Scene.Session.PlayerState.Swing;

        private UWWeaponSwing WeaponSwing => Swing;

        private FilterMode _filterMode = FilterMode.Point;

        /// <summary>
        /// The session's hand taken up for showing: its pictures from the data. The hand itself begins with the session (UWSessionPlayer.UseGameData: sheathed, the axe, the gem inactive).
        /// </summary>
        public void Init(DataImport data, FilterMode filterMode)
        {
            _filterMode = filterMode;
            _textures = data.GameData.Textures;
            _colours = new UWWeaponColours(data.GameData);

            // Another session player's hand: its frames counted anew.
            _shownFrameVersion = -1;
            SyncPictures();
        }

        /// <summary>The hand's pictures after its step (UWCharacter's WeaponSteps picture; the session steps the hand,
        /// UWGameSession.StepWeaponSteps, and the attack reads it, UWSessionAttack).</summary>
        public void Sync()
        {
            SyncPictures();
        }

        /// <summary>See UWWeaponSwing.SetWeaponType.</summary>
        public void SetWeaponType(WeaponTypes weapon, bool nothingVisible = false)
        {
            WeaponSwing.SetWeaponType(weapon, nothingVisible);
            SyncPictures();
        }

        /// <summary>See UWWeaponSwing.HasRangedWeapon.</summary>
        public bool HasRangedWeapon
        {
            get { return WeaponSwing.HasRangedWeapon; }
            set { WeaponSwing.HasRangedWeapon = value; }
        }

        /// <summary>The swing of the blow, chosen at the press (UWWeaponSwing.BeginSwing).</summary>
        public AttackTypes AttackType => WeaponSwing.AttackType;

        public bool DrawWWeapon => WeaponSwing.DrawWWeapon;

        public bool CanAttack => WeaponSwing.CanAttack;

        public bool IsWindupComplete => WeaponSwing.IsWindupComplete;

        /// <summary>How far the weapon is drawn, 0 to 1.</summary>
        public float CurrentReadyWeaponTime => WeaponSwing.CurrentReadyWeaponTime;

        public WeaponCoordinate GetWeaponOffset()
        {
            return WeaponSwing.GetWeaponOffset();
        }

        public Texture2D CurrentWeaponTexture { get; private set; }

        /// <summary>The weapon picture's size in the original's pixels: what the HUDs lay out with. The texture is larger
        /// with the sprites' xBR (UWSpriteXbr.WeaponPasses).</summary>
        public Vector2 CurrentWeaponSize { get; private set; }

        /// <summary>
        /// THE FRAME AS A MOD EXTENDS IT, null where no mod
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
        private int _shownPasses = -1;

        private UWTextures _textures;

        /// <summary>The hand's skin colour, by the character's body.</summary>
        private UWWeaponColours _colours;

        private UWTexture Coloured(UWTexture picture)
        {
            UWPlayerFile player = _owner.Scene.Session.PlayerState.Record.FileUw1;

            return picture != null && _colours != null && player != null ? _colours.Of(picture, player.Body) : picture;
        }

        public Texture2D PowerGemTeture { get; private set; }

        private int _shownFrameVersion = -1;

        /// <summary>The colour help the shown pictures were taken with (UWColourVision.Version).</summary>
        private int _shownColours = -1;

        /// <summary>Converts what the swing chose since the last call: the weapon picture whenever it
        /// was chosen anew, the gem when its
        /// picture changed - and both when the colour help changed (the gem keeps the
        /// colours it was built with otherwise, and a weapon held still keeps its picture until the next
        /// frame).</summary>
        private void SyncPictures()
        {
            bool colours = UWColourVision.Version != _shownColours;
            int passes = UWSpriteXbr.WeaponPasses(_owner.Scene);

            if (WeaponSwing.FrameVersion != _shownFrameVersion || colours || passes != _shownPasses)
            {
                _shownFrameVersion = WeaponSwing.FrameVersion;
                _shownPasses = passes;
                GetCurrentWeaponTexture();
            }

            if (colours)
            {
                _shownColours = UWColourVision.Version;
                _currentPowerGemSource = null;
            }

            UpdatePowerGemTeture(WeaponSwing.GemPicture);
        }

        /// <summary>
        /// The weapon image as a texture - each frame converted once and kept. A new texture per frame change of the
        /// weapon would never be released (eight per second in combat), and Unity eventually runs out of IDs for
        /// graphics resources, so no texture could be created any more.
        /// </summary>
        private void GetCurrentWeaponTexture()
        {
            UWTexture frame = WeaponSwing.Frame;

            CurrentWeaponTexture = GetCachedTexture(Coloured(frame));
            CurrentWeaponSize = frame != null ? new Vector2(frame.Width, frame.Height) : Vector2.zero;

            UWExtendedPicture extended = frame != null && _textures != null
                ? _textures.GetExtendedByType(frame.TextureType, frame.Index) : null;

            CurrentWeaponExtended = extended != null ? GetCachedTexture(Coloured(extended.Picture)) : null;
            CurrentWeaponExtendedLeft = extended != null ? extended.Left : 0;
            CurrentWeaponExtendedTop = extended != null ? extended.Top : 0;
            CurrentWeaponExtendedSize = extended != null ? new Vector2(extended.Picture.Width, extended.Picture.Height) : Vector2.zero;
        }

        /// <summary>Convert a UI texture once and keep it, as with the power orb.
        /// </summary>
        private Texture2D GetCachedTexture(UWTexture texture)
        {
            if (texture == null)
                return null;

            // A change of the colour help makes every cached picture stale (the stamp, UWArtCache).
            UWArtStamp stamp = UWVersionedTexture.Colours();

            // The plain and the xBR pictures in caches of their own (UWSpriteXbr.WeaponPasses).
            int passes = System.Math.Max(0, _shownPasses);
            UWArtCache<UWTexture> cache = passes > 0 ? _scaledTextureCache : _uiTextureCache;

            if (!cache.TryGet(texture, stamp, out Texture2D cached))
                cached = cache.Set(texture, stamp, UWSpriteXbr.FromTexture(texture, _filterMode, "UWWeaponView weapon", passes));

            return cached;
        }

        private readonly UWArtCache<UWTexture> _uiTextureCache = new UWArtCache<UWTexture>();

        private readonly UWArtCache<UWTexture> _scaledTextureCache = new UWArtCache<UWTexture>();

        /// <summary>
        /// Sets the image of the power orb. Each of the fourteen orb images is converted once and kept, and a
        /// change only happens when the image really changes: the call is in Update, so converting the pixels and calling
        /// Apply() on every call would run every frame, and the orb fills over the whole charge time.
        ///
        /// The images carry the stamp of the colour help they were made with
        /// (UWArtCache, as the weapon's frames): after a change each is made anew once and the old
        /// one destroyed.
        /// </summary>
        private void UpdatePowerGemTeture(UWTexture texture)
        {
            if (texture == null || texture == _currentPowerGemSource)
                return;

            _currentPowerGemSource = texture;

            UWArtStamp stamp = UWVersionedTexture.Colours();

            if (!_powerGemTextures.TryGet(texture, stamp, out Texture2D cached))
                cached = _powerGemTextures.Set(texture, stamp, UWTextureFactory.FromTexture(texture, _filterMode, "UWWeaponView gem"));

            PowerGemTeture = cached;
        }

        private readonly UWArtCache<UWTexture> _powerGemTextures = new UWArtCache<UWTexture>();

        private UWTexture _currentPowerGemSource;
    }
}
