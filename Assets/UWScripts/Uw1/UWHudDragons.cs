using System;
using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The two dragons on the HUD, after UW.EXE (UpdateUIAnim_seg036_3087_3DF mode 4 for the
    /// requests, Dragons_seg036_3087_A20 for the state machine, UI update seg036_3087_5A5 for the
    /// timing).
    ///
    /// MAIN.BYT only holds the green bodies. Neck pieces, resting heads and tails come from
    /// DRAGONS.GR and are drawn as separate pictures (UW.EXE seg036_3087_16E).
    ///
    /// THE FRAME LOGIC - the three head animations, the tail wag, the requests and the order of the
    /// random draws - is UWDragonAnimator's (engine-free); this class keeps
    /// the pictures, the clock-seeded generator and the step timing: one step every 64 ticks of the
    /// 256 Hz game timer, 0.25 s, at most one step per frame. The dragons only run on the main game
    /// screen; on the map and in conversations they stand still and continue afterwards.
    /// </summary>
    public class UWHudDragons : IUWDragonPort
    {
        public const int ScrollAnimation = UWDragonAnimator.ScrollAnimation;

        public const int NodAnimation = UWDragonAnimator.NodAnimation;

        public const int CoverAnimation = UWDragonAnimator.CoverAnimation;

        /// <summary>0.25 s: 64 ticks of the 256 Hz timer.</summary>
        private const float StepsPerSecond = 4f;

        /// <summary>Right dragon images are the left ones plus this.</summary>
        private const int RightImageOffset = UWDragonAnimator.RightImageOffset;

        private const int NeckImage = UWDragonAnimator.NeckImage;

        private const int HeadImage = UWDragonAnimator.HeadImage;

        private const int TailRestImage = UWDragonAnimator.TailRestImage;

        // Screen top-left corners in 320x200 reference pixels (UW.EXE EXE y converted: top = 199 - y),
        // UWClassicLayout.Dragons.
        private static readonly Vector2Int[] s_neckPosition = Points(UWClassicLayout.Dragons.Neck);

        private static readonly Vector2Int[] s_headPosition = Points(UWClassicLayout.Dragons.Head);

        private static readonly Vector2Int[] s_tailPosition = Points(UWClassicLayout.Dragons.Tail);

        private static Vector2Int[] Points((int X, int Y)[] points)
        {
            return Array.ConvertAll(points, point => new Vector2Int(point.X, point.Y));
        }

        /// <summary>Every pair built - the classic frame's and Classic Wide's (UWModernClassicFrame);
        /// a request reaches them all. A pair leaves it when its owner replaces it (Release) or when its
        /// pictures are gone with the scene (ForgetGone).</summary>
        private static readonly List<UWHudDragons> s_instances = new List<UWHudDragons>();

        private readonly Func<int, Sprite> _spriteFor;

        private readonly Image[] _neck = new Image[2];

        private readonly Image[] _head = new Image[2];

        private readonly Image[] _tail = new Image[2];

        private readonly Image[] _overlay = new Image[2];

        /// <summary>The frame logic, with this pair's generator.</summary>
        private readonly UWDragonAnimator _animator;

        private long _lastStep = -1;

        private readonly System.Random _random = new System.Random();

        public UWHudDragons(RectTransform parent, Func<int, Sprite> spriteFor, int rightShift = 0)
        {
            _spriteFor = spriteFor;
            _animator = new UWDragonAnimator(this, rightShift, _random.Next);
            ForgetGone();
            s_instances.Add(this);

            for (int side = 0; side < 2; side++)
            {
                int offset = side * RightImageOffset;
                Vector2Int shift = new Vector2Int(side * rightShift, 0);

                // Draw order as the UW.EXE sprite layers: tail, neck, head, animation overlay.
                _tail[side] = Create("DragonTail" + side, parent, s_tailPosition[side] + shift, TailRestImage + offset);
                _neck[side] = Create("DragonNeck" + side, parent, s_neckPosition[side] + shift, NeckImage + offset);
                _head[side] = Create("DragonHead" + side, parent, s_headPosition[side] + shift, HeadImage + offset);
                _overlay[side] = Create("DragonOverlay" + side, parent, s_headPosition[side] + shift, -1);
            }
        }

        /// <summary>
        /// A request from the game - UW.EXE UpdateUIAnim_seg036_3087_3DF case 4. Every pair picks its
        /// dragon (UWDragonAnimator.Request).
        /// </summary>
        public static void Request(int animation)
        {
            ForgetGone();

            foreach (UWHudDragons dragons in s_instances)
                dragons._animator.Request(animation);
        }

        /// <summary>The pair no longer takes requests - its owner builds a new one (Classic Wide on a
        /// resize; the old pictures are destroyed only at the end of the frame).</summary>
        public void Release()
        {
            s_instances.Remove(this);
        }

        /// <summary>Drops the pairs whose pictures were destroyed (Unity's null: the scene went).</summary>
        private static void ForgetGone()
        {
            s_instances.RemoveAll(dragons => dragons._neck[0] == null);
        }

        /// <summary>Sibling index of the lowest dragon picture - pictures that must lie below the
        /// dragons are inserted there.</summary>
        public int FirstSiblingIndex
        {
            get
            {
                int lowest = int.MaxValue;

                foreach (Image[] group in new[] { _tail, _neck, _head, _overlay })
                    foreach (Image image in group)
                        if (image != null)
                            lowest = Mathf.Min(lowest, image.transform.GetSiblingIndex());

                return lowest == int.MaxValue ? 0 : lowest;
            }
        }

        /// <summary>Hides or shows all dragon pictures - the conversation frame has them baked in.
        /// </summary>
        public void SetVisible(bool visible)
        {
            for (int side = 0; side < 2; side++)
            {
                SetEnabled(_tail[side], visible);
                SetEnabled(_neck[side], visible);
                SetEnabled(_head[side], visible && !_animator.IsCovering(side));
                SetEnabled(_overlay[side], visible && _overlay[side].sprite != null && _animator.IsOverlayActive(side));
            }
        }

        /// <summary>Called every frame while the main game screen is active.</summary>
        public void Tick()
        {
            long step = (long)(Time.unscaledTime * StepsPerSecond);

            if (step == _lastStep)
                return;

            _lastStep = step;

            _animator.Step();
        }

        // ------------------------------------------------- The pictures (IUWDragonPort)

        void IUWDragonPort.ShowTail(int side, int image)
        {
            Show(_tail[side], image);
        }

        void IUWDragonPort.ShowOverlay(int side, int image)
        {
            Show(_overlay[side], image);
        }

        void IUWDragonPort.HideOverlay(int side)
        {
            SetEnabled(_overlay[side], false);
        }

        void IUWDragonPort.PlaceOverlay(int side, int x, int y)
        {
            RectTransform rect = (RectTransform)_overlay[side].transform;

            rect.anchoredPosition = new Vector2(x, -y);
        }

        void IUWDragonPort.ShowHead(int side, int image)
        {
            Show(_head[side], image);
        }

        void IUWDragonPort.HideHead(int side)
        {
            SetEnabled(_head[side], false);
        }

        private Image Create(string name, RectTransform parent, Vector2Int corner, int image)
        {
            Image uiImage = UWUiKit.CreateImage(parent, name, UWUiKit.TopLeft, UWUiKit.TopLeft, Color.white);
            uiImage.rectTransform.anchoredPosition = new Vector2(corner.x, -corner.y);

            if (image >= 0)
                Show(uiImage, image);
            else
                uiImage.enabled = false;

            return uiImage;
        }

        private void Show(Image uiImage, int image)
        {
            Sprite sprite = _spriteFor(image);

            if (sprite == null)
            {
                uiImage.enabled = false;
                return;
            }

            uiImage.sprite = sprite;
            ((RectTransform)uiImage.transform).sizeDelta = new Vector2(sprite.rect.width, sprite.rect.height);
            uiImage.enabled = true;
        }

        private static void SetEnabled(Image image, bool enabled)
        {
            if (image != null)
                image.enabled = enabled;
        }
    }
}
