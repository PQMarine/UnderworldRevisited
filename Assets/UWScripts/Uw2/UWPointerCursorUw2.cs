using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S POINTER (UW1's are UWPointerZones and UWPointerCursor): our captured pointer (UWPointer) with CURSORS.GR's
    /// pictures at the frame's whole-number scale, picked by mous_player's eight regions around the view
    /// (UWClassicLayoutUw2.PointerZones), the aim, a target spell's pointer, the red X of a chosen command, or the thing on it.
    /// The left button's walk drives by the pointer's pixel in the view's 208 x 128 (CursorAreaX/Y, UWPlayerInput), the pointer
    /// held in the view meanwhile (UWPointer.ClampTo, mouse_constrain).
    /// </summary>
    internal sealed class UWPointerCursorUw2
    {
        private UWInput Input => _screen.Scene.Input;

        internal UWPointerCursorUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private UWSceneObjects Scene => _screen.Scene;

        private UWInventoryModel Inventory => _screen.Inventory;

        private Texture2D[] _cursors;

        private Texture2D[] _scaledCursors;

        private int _cursorScale;

        /// <summary>The column factor the kept pointers were made with.</summary>
        private float _cursorAspectX = 1f;

        private UWCursors.CursorEnum _cursor = UWCursors.CursorEnum.Center;

        /// <summary>The object on the pointer as a picture at the pointer's scale.</summary>
        private Texture2D _cursorObject;

        private long _cursorObjectKey = -1;

        /// <summary>The pointer in the view's window in the original's pixels, x from the left and y from
        /// the BOTTOM (0 to 207, 0 to 127), as parse_playin reads it; kept while it is outside.</summary>
        internal int CursorAreaX { get; private set; }

        internal int CursorAreaY { get; private set; }

        /// <summary>The window the left button drives in: place_3d_view's 208 x 128.</summary>
        internal const int CursorAreaWidth = UWClassicLayoutUw2.Frame.ViewWindowWidth;

        internal const int CursorAreaHeight = UWClassicLayoutUw2.Frame.ViewWindowHeight;

        private bool IsClassicScheme => !Scene.Uw2.IsModernScheme;

        /// <summary>CURSORS.GR, drawn transparent: 0 the pointer, 1 to 8 the arrows of the view's regions, 9 the aim (0x1075), 10 the
        /// target spell's pointer (0x1076), 11 the red X of Use, Look and Get (0x1077).</summary>
        internal void Load()
        {
            _cursors = new Texture2D[(int)UWCursors.CursorEnum.Use + 1];

            for (int at = 0; at < _cursors.Length; at++)
                _cursors[at] = _screen.Pictures.Picture(UWTexture.TextureTypes.CURSORS, at, true);
        }

        /// <summary>The pictures made here go with the screen.</summary>
        internal void Release()
        {
            ReleaseScaledCursors();

            if (_cursorObject != null)
                Object.Destroy(_cursorObject);
        }

        /// <summary>
        /// THE POINTER IN THE VIEW (mous_player, parse_playin): while the left button drives, the pointer is
        /// held in the window; inside it its pixel is kept for the walk and its picture is the region's -
        /// the bottom three fifteenths slide or back, up to six turn or stand, above that walk; the outer
        /// five fifteenths left and right, the rest the middle. Off the window the plain pointer, unless a
        /// walk holds the last arrow.
        /// </summary>
        internal void Update()
        {
            if (_cursors == null)
                return;

            Rect window = _screen.Viewport.Camera.pixelRect;
            UWPlayerMovement movement = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerMovement>() : null;
            bool driving = !_screen.Hud.Options.IsOpen && !Scene.Screens.IsConversationOpen && movement != null && movement.PlayerInput != null && movement.PlayerInput.IsCursorMovementInProgress;
            Vector2 at = driving ? Input.Pointer.ClampTo(window) : Input.Pointer.Position;
            UWCommandMode command = Scene.Controller.Command;
            UWCursors.CursorEnum cursor = driving ? _cursor : UWCursors.CursorEnum.Center;

            // The panel's pointer is the plain one everywhere (the view's regions are mous_player's, which the
            // options' loop does not call). The modern scheme has no regions: its free pointer keeps the crosshair.
            if (IsClassicScheme && !_screen.Hud.Options.IsOpen && !Scene.Screens.IsConversationOpen && window.width > 0f && window.height > 0f && at.x >= window.xMin && at.x <= window.xMax
                && at.y >= window.yMin && at.y <= window.yMax)
            {
                int x = Mathf.Clamp(Mathf.FloorToInt((at.x - window.xMin) / window.width * CursorAreaWidth), 0, CursorAreaWidth - 1);
                int y = Mathf.Clamp(Mathf.FloorToInt((at.y - window.yMin) / window.height * CursorAreaHeight), 0, CursorAreaHeight - 1);

                CursorAreaX = x;
                CursorAreaY = y;
                cursor = RegionCursor(x, y);
            }

            _cursor = cursor;

            // THE RED X OF USE, LOOK AND GET (deal_with_icons' force_mouse_cursor(0x1077), uw2 ui/INTERACT.C): with one of the
            // three lit on the command bar the pointer is the X everywhere, the view's arrows included (a forced pointer stands
            // over the regions, MOUSE.C), until the mode ends. Talk and Fight keep the arrows. What forces a pointer after it -
            // the aim, a target spell, a thing on the pointer - lies over it.
            if (IsClassicScheme && !_screen.Hud.Options.IsOpen
                && (command == UWCommandMode.Use || command == UWCommandMode.Look || command == UWCommandMode.Get))
                cursor = UWCursors.CursorEnum.Use;

            // A drawn bow aims (force_mouse_cursor(0x1075), the picture a waiting spell has), and so does a waiting
            // missile spell (do_spell's GameInputMode 3).
            if (Scene.Uw2.WorldView != null && (Scene.Session.Attack.IsAiming || UWPendingSpell.Of(Scene.Session).IsProjectileWaiting))
                cursor = UWCursors.CursorEnum.Aim;

            // A target spell's pointer (nail_1area's force_mouse_cursor(0x1076)).
            if (Scene.Uw2.Waiting.HasTarget)
                cursor = UWCursors.CursorEnum.Enchant;

            // An object on the pointer is the pointer (SetCursorObj), and so is a key or a lockpick waiting for its lock
            // (UseThing's force_mouse_cursor(item)).
            UWObject useOn = UWPlayerUseOn.Of(Scene.Session).PointerItem;
            // THE BAG WINDOWS DRAW THE THING THEMSELVES in the modern scheme (UWModernBagDrag.LayoutPointerItem): while they do,
            // this pointer shows nothing, or the thing would stand there twice.
            // So do they the thing of their use mode (a key waiting for its lock, UWPlayerUseOn.IsInBags).
            // ASKED NOW, NOT FROM THE FRAME BEFORE: the bags draw in LateUpdate, after this, and the pointer takes a picture at
            // once (Cursor.SetCursor), so the frame the thing was taken it stood on the pointer at the game's full size with the
            // modern interface scaled down; the first game never puts a thing on its pointer. The frame before still counts for
            // the frame the hand empties.
            bool bagsDrawThing = !IsClassicScheme && Inventory != null
                && (Time.frameCount - _thingIsPointerFrame <= 1 || (Scene.Modern.Bags != null && Scene.Modern.Bags.DrawsPointerThing(Inventory)));
            Texture2D picture = bagsDrawThing ? ClearPointer()
                : Inventory != null && Inventory.CursorItem != null
                    ? CursorObjectPicture(Inventory.CursorItem.ID)
                    : useOn != null ? CursorObjectPicture(useOn.ID) : ScaledCursor((int)cursor);

            // The layout editor's arrows over all of it, as on the first game (UWPointerCursor.TryShowEditorPointer).
            if (!IsClassicScheme && UWPointerCursor.TryShowEditorPointer(Scene.Modern, Input.Pointer))
                return;

            if (picture != null)
                Input.Pointer.SetPicture(picture, new Vector2(picture.width * 0.5f, picture.height * 0.5f));
        }

        /// <summary>The frame the bag windows last drew the pointer's thing themselves (IUWModernWorld.ShowPointerForBags):
        /// the screen's own pointer shows nothing then, the thing alone says where one points.</summary>
        private int _thingIsPointerFrame = -10;

        internal void SetThingAlone(bool thingAlone)
        {
            _thingIsPointerFrame = thingAlone ? Time.frameCount : -10;
        }

        private Texture2D _clearPointer;

        private const int ClearPointerSize = 16;

        /// <summary>A pointer picture with nothing on it.</summary>
        private Texture2D ClearPointer()
        {
            if (_clearPointer == null)
            {
                _clearPointer = new Texture2D(ClearPointerSize, ClearPointerSize, TextureFormat.RGBA32, false);
                _clearPointer.name = "UW2 clear pointer";
                _clearPointer.SetPixels32(new Color32[ClearPointerSize * ClearPointerSize]);
                _clearPointer.Apply(false, false);
            }

            return _clearPointer;
        }

        /// <summary>
        /// An object's picture on the pointer AS LARGE AS IN THE PACK: the frame's rows are UWUiFit.Scale screen pixels tall
        /// and its columns that times the pixel factor (5/6 with the 4:3 picture), while the pointer's own arrows keep their
        /// whole-number scale. Kept while the size stays the same.
        /// </summary>
        private Texture2D CursorObjectPicture(int id)
        {
            float row = UWUiFit.Scale;
            float column = UWUiFit.Scale * UWClassicScreen.HorizontalPixelFactor;
            Sprite sprite = _screen.Pictures.CachedPicture(UWTexture.TextureTypes.OBJECTS, id);

            if (sprite == null)
                return null;

            int width = Mathf.Max(1, Mathf.RoundToInt(sprite.texture.width * column));
            int height = Mathf.Max(1, Mathf.RoundToInt(sprite.texture.height * row));
            long key = ((long)width << 40) | ((long)height << 20) | (long)id;

            if (_cursorObjectKey == key && _cursorObject != null)
                return _cursorObject;

            if (_cursorObject != null)
                Object.Destroy(_cursorObject);

            _cursorObject = ScaledCopy(sprite.texture, width, height, "UW2 pointer object " + id);
            _cursorObjectKey = key;

            return _cursorObject;
        }

        /// <summary>A picture resized to width by height, nearest pixel.</summary>
        private static Texture2D ScaledCopy(Texture2D source, int width, int height, string name)
        {
            Color32[] from = source.GetPixels32();
            Color32[] to = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                int fromY = Mathf.Min(source.height - 1, y * source.height / height);

                for (int x = 0; x < width; x++)
                    to[(y * width) + x] = from[(fromY * source.width) + Mathf.Min(source.width - 1, x * source.width / width)];
            }

            return UWTextureFactory.FromColours(to, width, height, FilterMode.Point, TextureWrapMode.Clamp, name);
        }

        /// <summary>The picture of mous_player's region a pixel of the window lies in (y from the bottom).</summary>
        private static UWCursors.CursorEnum RegionCursor(int x, int y)
        {
            int side = CursorAreaWidth * UWClassicLayoutUw2.PointerZones.SideFifteenths / 15;
            bool left = x < side;
            bool right = x >= CursorAreaWidth - side;

            if (y < CursorAreaHeight * UWClassicLayoutUw2.PointerZones.BottomFifteenths / 15)
                return left ? UWCursors.CursorEnum.StrafeLeft : right ? UWCursors.CursorEnum.StrafeRight : UWCursors.CursorEnum.Backward;

            if (y < CursorAreaHeight * UWClassicLayoutUw2.PointerZones.MiddleFifteenths / 15)
                return left ? UWCursors.CursorEnum.TurnLeft : right ? UWCursors.CursorEnum.TurnRight : UWCursors.CursorEnum.Center;

            return left ? UWCursors.CursorEnum.SlightLeft : right ? UWCursors.CursorEnum.SlightRight : UWCursors.CursorEnum.Forward;
        }

        /// <summary>
        /// A pointer at UWPointerCursor's rule: the classic scheme the frame's whole-number scale, THE MODERN SCHEME THE MODERN
        /// INTERFACE'S (UWPointerCursor.ModernPointerScale, the columns 5/6 of the rows), as the first game's pointer grows and
        /// shrinks with the interface's scaling. Rebuilt when the scale changes.
        /// </summary>
        private Texture2D ScaledCursor(int index)
        {
            if (index < 0 || index >= _cursors.Length || _cursors[index] == null)
                return null;

            bool modern = !IsClassicScheme;
            int scale = modern ? UWPointerCursor.ModernPointerScale(Scene.Modern) : Mathf.Max(1, Mathf.FloorToInt(UWUiFit.Scale));
            float aspectX = modern ? UWModernHudArt.PixelAspectX : 1f;

            if (_scaledCursors == null || _cursorScale != scale || _cursorAspectX != aspectX)
            {
                ReleaseScaledCursors();
                _scaledCursors = new Texture2D[_cursors.Length];
                _cursorScale = scale;
                _cursorAspectX = aspectX;
            }

            if (_scaledCursors[index] == null)
                _scaledCursors[index] = UWPointerCursor.ScalePicture(_cursors[index], scale, aspectX, TextureWrapMode.Clamp, "UW2 pointer " + index);

            return _scaledCursors[index];
        }

        /// <summary>The enlarged pictures go: the scale or the colours changed.</summary>
        internal void ReleaseScaledCursors()
        {
            if (_scaledCursors == null)
                return;

            foreach (Texture2D scaled in _scaledCursors)
            {
                if (scaled != null)
                {
                    // Unity gives the picture back before it goes (UWPointer.ReleasePicture).
                    Input.Pointer.ReleasePicture(scaled);
                    Object.Destroy(scaled);
                }
            }

            _scaledCursors = null;
        }
    }
}
