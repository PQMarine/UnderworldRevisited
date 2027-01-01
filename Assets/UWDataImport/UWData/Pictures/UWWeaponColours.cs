#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S WEAPON HAND IN THE CHARACTER'S SKIN COLOUR (load_weapcm, uw1 ui/PANELS.C): the original writes one of
    /// WEAPONS.CM's two sets over auxiliary palette 30, the one every WEAPONS.GR picture names. The first set is what
    /// ALLPALS.DAT holds there anyway, so only the second body's pictures are other ones, each made once and kept.
    /// </summary>
    public sealed class UWWeaponColours
    {
        private readonly UWAuxPalette? _second;

        private readonly Dictionary<UWTexture, UWTexture> _made = new Dictionary<UWTexture, UWTexture>();

        public UWWeaponColours(UWGameData data)
        {
            byte[]? set = data.MiscDataFiles.WeaponAttackPalettes.Get(1);

            _second = set != null ? new UWAuxPalette(set, data.Palettes.GetPalette(0)) : null;
        }

        /// <summary>A weapon picture as the body's hand holds it; the picture itself for every body but the second.</summary>
        public UWTexture Of(UWTexture picture, int body)
        {
            if (_second == null || UWMiscDataFiles.WeaponPalettes.SetOf(body) == 0)
                return picture;

            if (!_made.TryGetValue(picture, out UWTexture made))
                _made[picture] = made = picture.WithAuxPalette(_second);

            return made;
        }
    }
}
