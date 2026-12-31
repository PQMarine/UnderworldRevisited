using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>The first game's pictures for the modern windows (IUWModernArt): the flasks, the figure and the weapon of
    /// UWCharacter's views, the compass, the pointers and the frame's pieces of the classic HUD.</summary>
    public sealed class UWModernArtUw1 : IUWModernArt
    {
        private readonly UWGameUI _ui;

        private readonly UWCharacter _character;

        public UWModernArtUw1(UWGameUI ui, UWCharacter character)
        {
            _ui = ui;
            _character = character;
        }

        public UWTextureLook.FilterEnum Filter => UWTextureFilter.FromUnity(_ui.TextureFilterMode);

        /// <summary>The spells' hollow is one of the second game's frame.</summary>
        public bool HasSpellHollow => false;

        /// <summary>The shelf, the gem's stand and the masks, cut from the game's frame (UWModernHudArt).</summary>
        public UWModernVitalsArt BuildVitalsArt(bool gemApart)
        {
            DataImport data = _ui._uwData;
            UWModernVitalsArt art = new UWModernVitalsArt();

            art.Shelf = UWModernHudArt.BuildShelf(data.GameData.Textures, _ui.TextureFilterMode, out art.Layout, gemApart);
            art.GemStand = UWModernHudArt.BuildGemStand(data.GameData.Textures, _ui.TextureFilterMode, out art.GemOnStand);
            art.FlaskMask = UWModernHudArt.BuildFlaskMask(data.GameData.Flasks);
            art.FreeFlaskMask = UWModernHudArt.BuildFreeFlaskMask(data.GameData.Flasks);
            art.GemMask = UWModernHudArt.BuildGemMask(data.GameData.PowerGem);

            return art;
        }

        public Texture2D Crosshair(bool locked)
        {
            return _ui.PointerCursor.CrosshairPicture(locked);
        }

        public Texture2D Compass(int step, bool freed)
        {
            return _ui.Compass.BuildComposite(step, _ui.TextureFilterMode, freed);
        }

        public Sprite ViewPicture => _ui.Pictures.CurrentWindowPicture;

        public Sprite DragonSprite(int index)
        {
            return _ui.Classic.GetDragonSprite(index);
        }

        public int FigureBody => _character.CharIndex;

        public int FigureVersion => _character.Paperdoll.LookVersion;

        public int FigureLegsDrop => _character.Paperdoll.LegsDrop;

        public UWTexture FigureSource(UWModernFigurePiece piece)
        {
            UWPaperdollView figure = _character.Paperdoll;

            switch (piece)
            {
                case UWModernFigurePiece.Helmet: return figure.HelmetSource;
                case UWModernFigurePiece.Gloves: return figure.GlovesSource;
                case UWModernFigurePiece.Legs: return figure.LegsSource;
                case UWModernFigurePiece.Chest: return figure.ChestSource;
                case UWModernFigurePiece.Boots: return figure.BootsSource;
                default: return null;
            }
        }

        public Texture2D FigureTexture(UWModernFigurePiece piece)
        {
            UWPaperdollView figure = _character.Paperdoll;

            switch (piece)
            {
                case UWModernFigurePiece.Body: return figure.CharTexture;
                case UWModernFigurePiece.Helmet: return figure.HelmetTexture;
                case UWModernFigurePiece.Gloves: return figure.GlovesTexture;
                case UWModernFigurePiece.Legs: return figure.LegsArmorTexture;
                case UWModernFigurePiece.Chest: return figure.ChestArmorTexture;
                case UWModernFigurePiece.Boots: return figure.BootsTexture;
                default: return null;
            }
        }

        public Texture2D HealthFlask => _character.Flasks.HealthFlaskTeture;

        public Texture2D ManaFlask => _character.Flasks.ManaFlaskTeture;

        public Texture2D PowerGem => _character.Weapon.PowerGemTeture;

        public bool TryGetWeapon(out UWModernWeaponFrame frame)
        {
            frame = default;

            UWWeaponView weapon = _character.Weapon;
            Texture2D texture = weapon.CurrentWeaponTexture;

            if (!weapon.DrawWWeapon || texture == null)
                return false;

            WeaponCoordinate offset = weapon.GetWeaponOffset();

            frame.Texture = texture;
            // The first game's view as the weapon's frames are measured in it: 172 columns, 112 rows.
            frame.ViewWidth = 172f;
            frame.ViewHeight = 112f;
            frame.Size = weapon.CurrentWeaponSize;
            frame.OffsetX = offset.X;
            frame.OffsetY = offset.Y;
            frame.Sway = _ui.WeaponSway.Offset();
            frame.Ready = weapon.CurrentReadyWeaponTime;
            frame.Extended = weapon.CurrentWeaponExtended;
            frame.ExtendedLeft = weapon.CurrentWeaponExtendedLeft;
            frame.ExtendedTop = weapon.CurrentWeaponExtendedTop;
            frame.ExtendedSize = weapon.CurrentWeaponExtendedSize;

            return true;
        }
    }
}
