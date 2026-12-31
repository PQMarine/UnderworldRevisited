using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The health and mana flasks as textures: redrawn when the vitals change, stepped and bubbling every frame (the
    /// levels and the bubbles are the engine-free UWFlaskGauge's), and the resurrection's slow fill. The classic HUD
    /// and the modern scheme read them through UWCharacter.Flasks. THE GAUGE IS THE SESSION'S (UWSessionPlayer.Flasks,
    /// stepped by the tick's UWGameSession.StepFlasks, the fill too): its rolls are the game's, a run without pictures
    /// draws them as well; this view only draws what it shows.
    /// </summary>
    public sealed class UWFlaskView
    {
        /// <summary>The character whose picture this is.</summary>
        private readonly UWSceneBehaviour _owner;

        public UWFlaskView(UWSceneBehaviour owner)
        {
            _owner = owner;
        }

        private UWFlasks _flasks;

        private UWPlayerVitals _vitals;

        private FilterMode _filterMode = FilterMode.Point;

        /// <summary>The session's gauge.</summary>
        private UWFlaskGauge Gauge => _owner.Scene.Session.PlayerState.Flasks;

        public Texture2D HealthFlaskTeture { get; private set; }

        public Texture2D ManaFlaskTeture { get; private set; }

        /// <summary>The health and mana levels the flasks show now (UWFlaskGauge), for the smoke's flask step.</summary>
        public int ShownHealthLevel => Gauge.ShownHealthLevel;

        public int ShownManaLevel => Gauge.ShownManaLevel;

        /// <summary>Levels of a flask picture (UWFlasks.FillLevels, twelve).</summary>
        private const float FlaskLevels = UWFlasks.FillLevels;

        /// <summary>The flask pictures from the data and the vitals they show; drawn at once.</summary>
        public void Init(UWFlasks flasks, FilterMode filterMode, UWPlayerVitals vitals)
        {
            _flasks = flasks;
            _filterMode = filterMode;
            _vitals = vitals;

            UpdateFlasks();
        }

        /// <summary>The vitals changed: health, mana or poison - the flasks show it. Before Init has
        /// handed over the flask pictures there is nothing to draw yet.</summary>
        public void Refresh()
        {
            if (_flasks != null)
                UpdateFlasks();
        }

        /// <summary>One frame after the session's flask step: the redraw while the fill runs or when a level or a bubble
        /// moved.</summary>
        public void Tick()
        {
            // The flask fill animation needs a redraw every frame while it runs.
            if (Gauge.IsFilling)
                UpdateFlasks();

            // THE COLOUR HELP AND THE POISON MARK changed in the Colours window: the cache
            // makes the pictures anew by its stamp, but only a redraw asks it again.
            if (_flasks != null && (_shownColours != UWColourVision.Version || _shownMarkPoison != _owner.Scene.Settings.MarkPoison))
                UpdateFlasks();

            if (_owner.Scene.Session.PlayerState.FlasksMoved)
                UpdateFlasks();
        }

        private void UpdateFlasks()
        {
            float currentHP = _vitals.CurrentHP;
            float maxHP = _vitals.MaxHP;
            float currentMana = _vitals.CurrentMana;
            float maxMana = _vitals.MaxMana;

            // The level that is currently shown, not the real one - it walks there step by step
            // (see UWFlaskGauge).
            int shownHealth = Gauge.ShownHealthLevel;
            int shownMana = Gauge.ShownManaLevel;
            float health = shownHealth >= 0 ? UWFlaskGauge.GetShownFill(shownHealth) : (maxHP <= 0f ? 0f : currentHP / maxHP);
            float mana = shownMana >= 0 ? UWFlaskGauge.GetShownFill(shownMana) : (maxMana <= 0f ? 0f : currentMana / maxMana);

            // While the resurrection's fill runs the flasks show at most the animated level (UWFlaskGauge.StartFill); the real
            // values are set already.
            if (Gauge.IsFilling)
            {
                float shown = Gauge.FillShown;

                health = Mathf.Min(health, shown);
                mana = Mathf.Min(mana, shown);
            }

            // From the cache: every change would otherwise create a new texture that is
            // never released (see UWWeaponView.GetCurrentWeaponTexture).
            // A POISONED CHARACTER HAS A GREEN FLASK. FLASKS.GR carries the green set, so a poisoning can be seen
            // (the poison needles of level 3 show it).
            //
            // WITH THE POISON MARK ON (colour help, see UWColourVision) the green flask is hatched as
            // well - red and green is exactly what a red-green deficiency cannot tell apart.
            bool poisoned = _vitals.Poison > 0;

            _shownColours = UWColourVision.Version;
            _shownMarkPoison = _owner.Scene.Settings.MarkPoison;

            HealthFlaskTeture = GetFlaskTexture(
                poisoned ? UWFlasks.FlaskTypeEnum.Green : UWFlasks.FlaskTypeEnum.Red, health,
                poisoned && _owner.Scene.Settings.MarkPoison, Gauge.HealthBubbleFrame);

            ManaFlaskTeture = GetFlaskTexture(UWFlasks.FlaskTypeEnum.Blue, mana, false, Gauge.ManaBubbleFrame);
        }

        /// <summary>
        /// A flask picture, by colour, fill level and hatching.
        ///
        /// ITS OWN CACHE, because UWFlasks builds a NEW UWTexture on every call: a cache over the
        /// texture object would never find it again and would keep a fresh Texture2D per change. The key is
        /// what the picture is made of, and a picture made before the colour help changed is made
        /// anew (see UWColourVision; the stamp, UWArtCache).
        /// </summary>
        private Texture2D GetFlaskTexture(UWFlasks.FlaskTypeEnum type, float fill, bool hatch, int bubbleFrame)
        {
            int level = Mathf.Clamp((int)(fill * FlaskLevels), 0, (int)FlaskLevels);
            int key = ((int)type * 1000) + (level * 2) + (hatch ? 1 : 0)
                + ((bubbleFrame + 1) * 10000);

            UWArtStamp stamp = UWVersionedTexture.Colours();

            if (_flaskCache.TryGet(key, stamp, out Texture2D texture))
                return texture;

            UWTexture flask = _flasks.GetFlask(type, fill, hatch, bubbleFrame);

            return _flaskCache.Set(key, stamp, UWTextureFactory.FromTexture(flask, _filterMode, "UWFlaskView flask"));
        }

        private readonly UWArtCache<int> _flaskCache = new UWArtCache<int>();

        /// <summary>The colour help (UWColourVision.Version) and the poison mark the shown pictures were
        /// drawn with.</summary>
        private int _shownColours = -1;

        private bool _shownMarkPoison;
    }
}
