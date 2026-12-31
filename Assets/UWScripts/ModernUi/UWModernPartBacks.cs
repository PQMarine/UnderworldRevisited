using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE BACKS BEHIND THE PARTS: for the parts with art of
    /// their own - the heading's strip, the vitals' shelf, the messages and the active spells - a generated back
    /// (UWModernBacks) lies under the art, the part's rect and a few of its
    /// pixels more all round. For the messages it stands in the dark box's place. The compass draws
    /// its own (UWModernCompass); the leather parts take theirs in the leather's place. The power
    /// gem's stand and the flasks apart have one too; the stone shelf, a deco
    /// panel itself, offers none (UWModernLayoutEditor).
    /// </summary>
    public class UWModernPartBacks : UWModernPart
    {
        private static readonly UWModernLayout.ElementEnum[] s_partsWithBackBehind =
        {
            UWModernLayout.ElementEnum.Heading, UWModernLayout.ElementEnum.Vitals, UWModernLayout.ElementEnum.Messages,
            UWModernLayout.ElementEnum.Spells, UWModernLayout.ElementEnum.PowerGem,
            UWModernLayout.ElementEnum.HealthFlask, UWModernLayout.ElementEnum.ManaFlask, UWModernLayout.ElementEnum.RuneHollow
        };

        /// <summary>The room around a part's rect, in its own pixels.</summary>
        private const int PartBackPad = 3;

        private readonly RawImage[] _partBacks = new RawImage[8];

        /// <summary>Each back built for its kind, size and the backs' and colours' version.</summary>
        private readonly UWVersionedTexture[] _partBackTextures =
        {
            new UWVersionedTexture(), new UWVersionedTexture(), new UWVersionedTexture(), new UWVersionedTexture(),
            new UWVersionedTexture(), new UWVersionedTexture(), new UWVersionedTexture(), new UWVersionedTexture()
        };

        /// <summary>The messages, whose dark box the back takes the place of.</summary>
        private readonly UWModernMessageBox _messages;

        public UWModernPartBacks(UWModernHud hud, UWModernMessageBox messages) : base(hud)
        {
            _messages = messages;
        }

        /// <summary>The backs behind the parts drawn on the HUD's canvas, before their art so they lie
        /// under it.</summary>
        public override void Build(Transform root)
        {
            for (int at = 0; at < s_partsWithBackBehind.Length; at++)
            {
                _partBacks[at] = UWUiKit.CreateRawImage(root, "Back " + s_partsWithBackBehind[at], Vector2.zero, Vector2.zero);
                UWPixelArtUI.Apply(_partBacks[at]);
            }
        }

        /// <summary>The backs behind the heading, the vitals, the messages and the spells (see
        /// s_partsWithBackBehind): placed on the parts' rects of this frame, rebuilt when the size, the
        /// back or the colours change.</summary>
        protected override void UpdateFrame()
        {
            // Classic Wide: the frame is the back of everything.
            bool none = Modern.Layout.IsClassic;

            for (int at = 0; at < s_partsWithBackBehind.Length; at++)
            {
                if (none)
                {
                    _partBacks[at].enabled = false;
                    continue;
                }

                UWModernLayout.ElementEnum element = s_partsWithBackBehind[at];
                RawImage image = _partBacks[at];
                UWModernBacks.Back back = Modern.BackOf(element);
                Rect rect = Rect.zero;
                bool shown = back.Shape != UWDataImport.Presentation.UWBackdropArt.ShapeEnum.None
                    && Modern.Layout.TryGetRect(element, out rect);

                if (element == UWModernLayout.ElementEnum.Messages && shown)
                {
                    // In the dark box's place: shown when the box would be, or under the scroll.
                    shown = _messages.IsBoxShown || Modern.Layout.IsScrollShown;
                    _messages.HideBox();
                }

                if (!shown)
                {
                    image.enabled = false;
                    continue;
                }

                float scale = Mathf.Max(1f, ScaleOf(element));
                int width = Mathf.CeilToInt(rect.width / scale) + (2 * PartBackPad);
                int height = Mathf.CeilToInt(rect.height / scale) + (2 * PartBackPad);
                UWArtStamp backStamp = UWVersionedTexture.Backs(back.Key, width, height);

                if (!_partBackTextures[at].IsCurrent(backStamp))
                {
                    image.texture = _partBackTextures[at].Set(backStamp, UWModernHudArt.BuildBackdrop(Modern.Data.GameData.Textures, width, height,
                        back, Modern.Filter, at + 1));
                }

                RectTransform transform = (RectTransform)image.transform;

                transform.anchoredPosition = new Vector2(rect.center.x - (width * scale * 0.5f), rect.center.y - (height * scale * 0.5f));
                transform.sizeDelta = new Vector2(width * scale, height * scale);
                image.enabled = true;
            }
        }
    }
}
