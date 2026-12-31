using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>The second game's pictures for the modern windows (IUWModernArt), from its record, its screen's weapon and its
    /// data: the flasks, the gem, the compass, the pointers and the figure.</summary>
    public sealed class UWModernArtUw2 : IUWModernArt
    {
        private UWInput Input => _screen.Scene.Input;

        private readonly UWGameScreenUw2 _screen;

        public UWModernArtUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private UWSceneObjects Scene => _screen.Scene;

        private DataImport Data => _screen.Data;

        /// <summary>The character's record of the running session, null without one.</summary>
        private UWPlayerRecordUw2 File => Scene.Session.PlayerState.Record.FileUw2;

        /// <summary>As the screen draws: hard pixels.</summary>
        public UWTextureLook.FilterEnum Filter => UWTextureLook.FilterEnum.None;

        /// <summary>The marble ledge's left hollow (UWClassicLayoutUw2.SpellHollow).</summary>
        public bool HasSpellHollow => true;

        // ------------------------------------------------- The flasks, the gem and the weapon

        /// <summary>The flasks as full as the record says, the vitality flask green while poisoned, one picture per
        /// state and kept, so the vitals get the same object for the same state.</summary>
        private readonly Dictionary<int, Texture2D> _flasks = new Dictionary<int, Texture2D>();

        private readonly Dictionary<int, Texture2D> _gems = new Dictionary<int, Texture2D>();

        private int _artColours = -1;

        private DataImport _artData;

        /// <summary>The kept pictures go when the colour help or the data changes.</summary>
        private void CheckArt()
        {
            DataImport data = Data;

            if (_artColours == UWColourVision.Version && _artData == data)
                return;

            _artColours = UWColourVision.Version;
            _artData = data;

            foreach (Texture2D old in _flasks.Values)
                Object.Destroy(old);

            foreach (Texture2D old in _gems.Values)
                Object.Destroy(old);

            _flasks.Clear();
            _gems.Clear();
        }

        public Texture2D HealthFlask => Flask(true);

        public Texture2D ManaFlask => Flask(false);

        /// <summary>
        /// A flask as one picture (UWFlasksUw2: the empty flask and the slices up to value * 12 / most, the black round
        /// it clear, the hatch on the liquid while poisoned where the player switched it on), kept per state.
        /// </summary>
        private Texture2D Flask(bool vitality)
        {
            DataImport data = Data;
            UWPlayerRecordUw2 file = File;

            if (data == null || data.GameData.Textures == null)
                return null;

            CheckArt();

            int value = file == null ? 0 : vitality ? file.Vitality : file.Mana;
            int most = file == null ? 0 : vitality ? file.MaxVitality : file.MaxMana;
            bool poisoned = vitality && file != null && file.IsPoisoned;
            bool hatch = poisoned && Scene.Settings.MarkPoison;
            int first = !vitality ? UWClassicLayoutUw2.Flasks.ManaFirst
                : poisoned ? UWClassicLayoutUw2.Flasks.PoisonFirst : UWClassicLayoutUw2.Flasks.HealthFirst;
            int level = most > 0 ? Mathf.Clamp(value * UWClassicLayoutUw2.Flasks.Levels / most, 0, UWClassicLayoutUw2.Flasks.Levels) : 0;
            int bubble = -1;

            // THE SHARED GAUGE (UWFlaskGauge, the classic screen's): the shown level steps and
            // the bubbles run as on the classic screen and in the first game.
            UWFlaskGauge gauge = file != null ? Scene.Session.PlayerState.Flasks : null;

            if (gauge != null && (vitality ? gauge.ShownHealthLevel : gauge.ShownManaLevel) >= 0)
            {
                level = vitality ? gauge.ShownHealthLevel : gauge.ShownManaLevel;
                bubble = vitality ? gauge.HealthBubbleFrame : gauge.ManaBubbleFrame;
            }

            int key = (first << 16) | ((bubble + 1) << 8) | (hatch ? 0x80 : 0) | level;

            if (_flasks.TryGetValue(key, out Texture2D kept) && kept != null)
                return kept;

            UWTexture composed = UWFlasksUw2.Compose(data.GameData.Textures, first, level, hatch, bubble);

            if (composed == null)
                return null;

            Texture2D flask = UWTextureFactory.Upload(UWFlasksUw2.ToRgba(composed, UWColourVision.Filter), composed.Width, composed.Height,
                FilterMode.Point, TextureWrapMode.Clamp, "UW2 modern flask " + key);

            _flasks[key] = flask;

            return flask;
        }

        private static UWTexture Picture(DataImport data, UWTexture.TextureTypes type, int id)
        {
            UWTexture source = data != null && data.GameData.Textures != null ? data.GameData.Textures.Find(type, id) : null;

            return UWTexture.IsUsable(source) ? source : null;
        }

        /// <summary>The power gem's picture for the screen's frame (POWER.GR), kept per frame.</summary>
        public Texture2D PowerGem
        {
            get
            {
                DataImport data = Data;

                if (data == null || data.GameData.Textures == null)
                    return null;

                CheckArt();

                int frame = _screen.Hud.Weapon.PowerFrame;

                if (!_gems.TryGetValue(frame, out Texture2D gem) || gem == null)
                {
                    gem = UWScreenUi.BuildPicture(data.GameData.Textures, UWTexture.TextureTypes.POWER, frame);
                    _gems[frame] = gem;
                }

                return gem;
            }
        }

        /// <summary>The gap between the flasks and the gem, in the original's pixels.</summary>
        private const int VitalsGap = 4;

        /// <summary>
        /// NO SHELF: the second game's frame has no stone shelf to cut as the first game's has. The flasks and the gem stand free in a row - flask, gem, flask - their bottoms
        /// on one line, on a clear picture as wide and high as the row; the pictures come cut free, so no masks.
        /// gemApart (the gem in the compass): the flasks alone, side by side.
        /// </summary>
        public UWModernVitalsArt BuildVitalsArt(bool gemApart)
        {
            DataImport data = Data;
            UWTexture flask = data != null && data.GameData.Textures != null ? Picture(data, UWTexture.TextureTypes.FLASKS, UWClassicLayoutUw2.Flasks.Empty) : null;
            UWTexture gem = data != null && data.GameData.Textures != null ? Picture(data, UWTexture.TextureTypes.POWER, 0) : null;
            int flaskWidth = flask != null ? flask.Width : 0;
            int flaskHeight = flask != null ? flask.Height : 0;
            int gemWidth = gem != null ? gem.Width : 0;
            int gemHeight = gem != null ? gem.Height : 0;
            int height = Mathf.Max(1, Mathf.Max(flaskHeight, gemHeight));
            UWModernVitalsArt art = new UWModernVitalsArt();

            // Without the gem in the row its room goes: the flasks a gap apart.
            int gemRoom = gemApart ? 0 : gemWidth + VitalsGap;

            art.Layout = new UWModernHudArt.ShelfLayout
            {
                HealthFlask = new Vector2Int(0, height - flaskHeight),
                Gem = new Vector2Int(flaskWidth + VitalsGap, height - gemHeight),
                ManaFlask = new Vector2Int(flaskWidth + VitalsGap + gemRoom, height - flaskHeight),
                Width = Mathf.Max(1, (2 * flaskWidth) + VitalsGap + gemRoom),
                Height = height
            };

            // A clear picture: the vitals keep and release it as the first game's shelf.
            art.Shelf = UWTextureFactory.Upload(new byte[UWUploadPixels.BytesPerPixel], 1, 1, FilterMode.Point, TextureWrapMode.Clamp, "UW2 modern shelf (clear)");

            return art;
        }

        /// <summary>The weapon as the screen draws it this frame (ShowWeapon): its picture, weap_x with the sway in it
        /// and weap_y, in the second game's 208 x 128 view, cut at the view's edges as the view cuts it.</summary>
        public bool TryGetWeapon(out UWModernWeaponFrame frame)
        {
            frame = default;

            if (!_screen.Hud.Weapon.TryGetPicture(out Sprite picture, out float x, out int y) || picture.texture == null)
                return false;

            frame.Texture = picture.texture;
            frame.ViewWidth = UWClassicLayoutUw2.Frame.ViewWindowWidth;
            frame.ViewHeight = UWClassicLayoutUw2.Frame.ViewWindowHeight;
            frame.ClipToView = true;
            // The original's size: a scaled picture (the sprites' xBR) has as many pixels per unit as its scale.
            frame.Size = new Vector2(picture.rect.width / picture.pixelsPerUnit, picture.rect.height / picture.pixelsPerUnit);
            frame.OffsetX = Mathf.FloorToInt(x);
            frame.Sway = x - Mathf.FloorToInt(x);
            frame.OffsetY = y;
            frame.Ready = 1f;

            return true;
        }

        private Texture2D _pointerPlain;

        private Texture2D _pointerAim;

        private Texture2D _pointerTarget;

        private DataImport _pointerData;

        /// <summary>
        /// The game's pointer for the view's middle: only in the locked look with no bags or
        /// runes open; the aim's picture while a drawn bow or a missile spell waits for its aim, the enchanter's for a
        /// target spell, else the plain centre pointer.
        /// </summary>
        public Texture2D Crosshair(bool locked)
        {
            DataImport data = Data;

            if (!locked || data == null || data.GameData.Textures == null || !Input.Pointer.IsLookLocked)
                return null;

            if (_pointerData != data)
            {
                _pointerData = data;
                _pointerPlain = null;
                _pointerAim = null;
                _pointerTarget = null;
            }

            UWGameSession session = Scene.Session;

            if (Scene.Uw2.WorldView != null && (session.Attack.IsAiming || UWPendingSpell.Of(session).IsProjectileWaiting))
                return _pointerAim ?? (_pointerAim = Pointer(data, UWCursors.CursorEnum.Aim));

            if (UWPendingSpell.Of(session).IsTargetSpellPending)
                return _pointerTarget ?? (_pointerTarget = Pointer(data, UWCursors.CursorEnum.Enchant));

            return _pointerPlain ?? (_pointerPlain = Pointer(data, UWCursors.CursorEnum.Center));
        }

        private static Texture2D Pointer(DataImport data, UWCursors.CursorEnum pointer)
        {
            return UWScreenUi.BuildTexture(data.GameData.Textures, UWTexture.TextureTypes.CURSORS, (int)pointer, FilterMode.Point, true);
        }

        /// <summary>
        /// THE COMPASS OF A STEP: this game's face and needle over the box of all its pictures
        /// (UWCompassDiscBuilder.ComposeUw2Compass), whole as the classic screen draws them - laid on the recess, they cover
        /// the cross baked into it (UWCompassGeometry) - or freed the cross and the needle's tip alone. A new texture,
        /// through the colour help; the power gem in its middle is the compass element's own (UWModernCompass).
        /// </summary>
        public Texture2D Compass(int step, bool freed)
        {
            DataImport data = Data;
            UWPicture picture = data != null && data.GameData.Textures != null
                ? UWCompassDiscBuilder.ComposeUw2Compass(data.GameData.Textures, step, freed)
                : null;

            return picture != null
                ? UWTextureFactory.Upload(UWUploadPixels.FromPicture(picture, UWColourVision.Filter), picture.Width, picture.Height,
                    UWTextureFilter.ToUnity(Filter), TextureWrapMode.Clamp, "UW2 modern compass " + step)
                : null;
        }

        /// <summary>None: this game shows no picture in the view's window.</summary>
        public Sprite ViewPicture => null;

        /// <summary>The first game's frame has dragons, this game's has none: Classic Wide builds none here
        /// (UWClassicWideGeometry.HasDragons).</summary>
        public Sprite DragonSprite(int index)
        {
            return null;
        }

        // The paperdoll's figure.

        /// <summary>BODIES.GR's picture: female * 5 + body (load_inventory_pix, as the classic page).</summary>
        public int FigureBody
        {
            get
            {
                UWPlayerRecordUw2 file = File;

                return file != null ? (file.IsFemale ? FemaleBodies : 0) + file.Body : 0;
            }
        }

        private const int FemaleBodies = 5;

        private static readonly UWArmorItemMap.BodySlot[] s_figureSlots =
        {
            UWArmorItemMap.BodySlot.Helmet, UWArmorItemMap.BodySlot.Gloves, UWArmorItemMap.BodySlot.Legs, UWArmorItemMap.BodySlot.Chest,
            UWArmorItemMap.BodySlot.Boots
        };

        /// <summary>The armour picture a worn piece shows (DisplayInvSpecial: the type and the condition, condition 3
        /// above type 14), -1 for an empty place.</summary>
        private int ArmourPicture(UWArmorItemMap.BodySlot slot)
        {
            UWInventoryModel inventory = _screen.Inventory;
            UWObject item = inventory != null ? inventory.GetEquipped(slot) : null;

            if (item == null)
                return -1;

            int type = item.ID & 0x1F;
            int condition = type > UWClassicLayoutUw2.Inventory.LastConditionedType ? 3 : item.Quality >> 4;

            return type + (condition * UWClassicLayoutUw2.Inventory.ArmourPicturesPerCondition);
        }

        /// <summary>The body and the five pictures folded into one number: it changes when the figure's look does.</summary>
        public int FigureVersion
        {
            get
            {
                int version = FigureBody;

                foreach (UWArmorItemMap.BodySlot slot in s_figureSlots)
                    version = (version * 131) + ArmourPicture(slot) + 1;

                return version;
            }
        }

        /// <summary>The second game draws every pair of leggings at one place.</summary>
        public int FigureLegsDrop => 0;

        public UWTexture FigureSource(UWModernFigurePiece piece)
        {
            DataImport data = Data;
            UWPlayerRecordUw2 file = File;
            int slotIndex = (int)piece - (int)UWModernFigurePiece.Helmet;

            if (data == null || data.GameData.Textures == null || file == null || slotIndex < 0 || slotIndex >= s_figureSlots.Length)
                return null;

            int picture = ArmourPicture(s_figureSlots[slotIndex]);

            return picture >= 0
                ? Picture(data, file.IsFemale ? UWTexture.TextureTypes.ARMOR_F : UWTexture.TextureTypes.ARMOR_M, picture)
                : null;
        }

        /// <summary>
        /// The body's and the armour's pictures as the classic page draws them (clear in their own colour
        /// 0), shared and following the colour help (UWGrTextures) - for the original character page. The modern panel builds its figure from
        /// FigureSource and FigureBody instead.
        /// </summary>
        public Texture2D FigureTexture(UWModernFigurePiece piece)
        {
            DataImport data = Data;
            UWPlayerRecordUw2 file = File;

            if (data == null || data.GameData.Textures == null || file == null)
                return null;

            if (piece == UWModernFigurePiece.Body)
                return UWGrTextures.Get(data.GameData.Textures, UWTexture.TextureTypes.BODIES, FigureBody, UWTextureFilter.ToUnity(Filter), UWGrTextures.ModeEnum.ZeroClear);

            int slotIndex = (int)piece - (int)UWModernFigurePiece.Helmet;

            if (slotIndex < 0 || slotIndex >= s_figureSlots.Length)
                return null;

            int picture = ArmourPicture(s_figureSlots[slotIndex]);

            return picture >= 0
                ? UWGrTextures.Get(data.GameData.Textures, file.IsFemale ? UWTexture.TextureTypes.ARMOR_F : UWTexture.TextureTypes.ARMOR_M,
                    picture, UWTextureFilter.ToUnity(Filter), UWGrTextures.ModeEnum.ZeroClear)
                : null;
        }
    }
}
