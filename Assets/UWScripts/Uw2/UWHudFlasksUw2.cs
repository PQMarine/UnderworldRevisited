using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S FLASKS on the classic screen (UW1's flasks are drawn by UWClassicHud itself): the two
    /// flasks, each one picture composed in the core (UWFlasksUw2.Compose with the backdrop kept) and cached by its key,
    /// following the session's shared gauge (UWFlaskGauge). A click on a flask says its value (SayValue).
    /// </summary>
    internal sealed class UWHudFlasksUw2
    {
        internal UWHudFlasksUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private UWPlayerRecordUw2 Record => _screen.Record;

        /// <summary>The flasks' shown levels and bubbles, both schemes: the session's, anew with each session, so a loaded
        /// character starts at its real level.</summary>
        private UWFlaskGauge Gauge => _screen.Scene.Session.PlayerState.Flasks;

        /// <summary>The two flasks, each one picture (UWFlasksUw2.Compose with the backdrop kept).</summary>
        private Image[] _flasks;

        /// <summary>The flasks' places, empty (and hidden) until a character shows.</summary>
        internal void Build()
        {
            _flasks = new Image[2];

            for (int flask = 0; flask < 2; flask++)
            {
                int left = flask == 0 ? UWClassicLayoutUw2.Flasks.HealthLeft : UWClassicLayoutUw2.Flasks.ManaLeft;
                Sprite empty = UWHudKitUw2.WholeSprite(_screen.Pictures.Picture(UWTexture.TextureTypes.FLASKS, UWClassicLayoutUw2.Flasks.Empty, false));

                _flasks[flask] = UWHudKitUw2.ImageIn(_screen.ClassicScreen.Frame, "Flask" + flask, left, UWClassicLayoutUw2.Flasks.Top, UWHudKitUw2.SpriteWidth(empty),
                    UWHudKitUw2.SpriteHeight(empty), null);
                _flasks[flask].enabled = false;
            }
        }

        /// <summary>What the flasks show, to see when it moved.</summary>
        private long _flasksShown = -1;

        /// <summary>The flasks follow the record, every frame as the modern HUD reads them. THE SHARED GAUGE (UWFlaskGauge,
        /// one path for both games): the shown levels step and the bubbles run on the original's slow update, as in the first
        /// game; the modern scheme reads the same gauge.</summary>
        internal void Follow()
        {
            // The session's tick steps the gauge (StepFlasks).
            UWPlayerRecordUw2 player = Record;
            bool moved = player != null && _screen.Scene.Session.PlayerState.FlasksMoved;

            if (moved || FlaskState() != _flasksShown)
                Show();
        }

        private long FlaskState()
        {
            UWPlayerRecordUw2 player = Record;

            if (player == null)
                return 0;

            return player.Vitality | ((long)player.MaxVitality << 8) | ((long)player.Mana << 16)
                | ((long)player.MaxMana << 24) | ((player.IsPoisoned ? 1L : 0L) << 32)
                | ((_screen.Scene.Settings.MarkPoison ? 1L : 0L) << 33);
        }

        internal void Show()
        {
            UWPlayerRecordUw2 player = Record;

            _flasksShown = FlaskState();

            if (player != null && Gauge.ShownHealthLevel < 0)
                Gauge.Advance(_screen.Scene.Session.Random, 0f, player.Vitality, player.MaxVitality,
                    player.Mana, player.MaxMana, false);

            ShowFlask(0, player != null ? Gauge.ShownHealthLevel : 0, player != null ? Gauge.HealthBubbleFrame : -1,
                player != null && player.IsPoisoned ? UWClassicLayoutUw2.Flasks.PoisonFirst : UWClassicLayoutUw2.Flasks.HealthFirst);
            ShowFlask(1, player != null ? Gauge.ShownManaLevel : 0, player != null ? Gauge.ManaBubbleFrame : -1,
                UWClassicLayoutUw2.Flasks.ManaFirst);
        }

        /// <summary>A flask at its twelfths (set_flask): the empty flask, then a slice for each twelfth filled; over the
        /// topmost the bubble picture bubble (adjust_flasks, -1 none) with the glass's rows over it - one picture, composed
        /// in the core (UWFlasksUw2.Compose with the backdrop kept, D72; a picture per layer here, which
        /// FlaskComposePin compares with it). The hatch while poisoned is the colour help's switch (UWUserSettings.MarkPoison).</summary>
        private void ShowFlask(int flask, int level, int bubble, int first)
        {
            int left = flask == 0 ? UWClassicLayoutUw2.Flasks.HealthLeft : UWClassicLayoutUw2.Flasks.ManaLeft;
            bool hatch = first == UWClassicLayoutUw2.Flasks.PoisonFirst && _screen.Scene.Settings.MarkPoison;
            Sprite flaskSprite = Record != null ? ComposedFlask(first, Mathf.Clamp(level, 0, UWClassicLayoutUw2.Flasks.Levels), hatch, bubble) : null;

            UWHudKitUw2.Place(_flasks[flask], flaskSprite, left, UWClassicLayoutUw2.Flasks.Top);
        }

        /// <summary>Each composed flask once, by its key: the first slice, the level, the hatch and the bubble frame.</summary>
        private readonly Dictionary<int, Sprite> _flaskPictures = new Dictionary<int, Sprite>();

        private Sprite ComposedFlask(int first, int level, bool hatch, int bubble)
        {
            int shownBubble = bubble > 0 && level > 0 ? bubble : 0;
            int key = (first << 16) | (level << 8) | (shownBubble << 1) | (hatch ? 1 : 0);

            if (!_flaskPictures.TryGetValue(key, out Sprite sprite))
            {
                UWTexture picture = _screen.Data.GameData.Textures != null ? UWFlasksUw2.Compose(_screen.Data.GameData.Textures, first, level, hatch, shownBubble > 0 ? shownBubble : -1, true) : null;

                sprite = picture != null ? UWHudKitUw2.WholeSprite(_screen.Pictures.PictureOf(picture, false, "UW2 flask " + key.ToString("X"))) : null;
                _flaskPictures[key] = sprite;
            }

            return sprite;
        }

        /// <summary>A flask's lines into the scroll (flask_info, UWStatusReport.FlaskLines).</summary>
        internal void SayValue(UWClickRules.FlaskPart flask)
        {
            foreach (string line in _screen.Scene.Session.StatusReport.FlaskLines(flask))
                _screen.Scene.Scroll.AddMessage(line);
        }
    }
}
