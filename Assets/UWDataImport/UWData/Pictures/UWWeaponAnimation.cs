#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    public class UWWeaponAnimation
    {
        private Dictionary<AttackTypes, List<UWTexture>> _powerUpFrames;

        private Dictionary<AttackTypes, List<UWTexture>> _releaseFrames;

        private UWTexture _readyFrame;

        private Dictionary<AttackTypes, List<WeaponCoordinate>> _powerUpCoords;

        private Dictionary<AttackTypes, List<WeaponCoordinate>> _releaseCoords;

        private WeaponCoordinate _readyCoord;

        public WeaponTypes WeaponType { get; set; }

        public UWWeaponAnimation(WeaponTypes weaponType, List<UWTexture> weaponImages, List<WeaponCoordinate> coordinates)
        {
            WeaponType = weaponType;
            _powerUpFrames = new Dictionary<AttackTypes, List<UWTexture>>();
            _releaseFrames = new Dictionary<AttackTypes, List<UWTexture>>();
            _powerUpCoords = new Dictionary<AttackTypes, List<WeaponCoordinate>>();
            _releaseCoords = new Dictionary<AttackTypes, List<WeaponCoordinate>>();
            for (int i = 0; i < 3; i++)
            {
                int index = i * 9;
                _powerUpFrames.Add((AttackTypes)i, weaponImages.GetRange(index, 4));
                _powerUpCoords.Add((AttackTypes)i, coordinates.GetRange(index, 4));
                index = i * 9 + 4;
                _releaseFrames.Add((AttackTypes)i, weaponImages.GetRange(index, 5));
                _releaseCoords.Add((AttackTypes)i, coordinates.GetRange(index, 5));
            }
            _readyFrame = weaponImages[27];
            _readyCoord = coordinates[27];
        }

        public UWTexture GetReadyFrame()
        {
            return _readyFrame;
        }

        public UWTexture GetPowerupFrame(AttackTypes attackType, int frame)
        {
            if (frame > 3)
            {
                frame = 3;
            }
            return _powerUpFrames[attackType][frame];
        }

        public UWTexture GetReleaseFrame(AttackTypes attackType, int frame)
        {
            if (frame > 4)
            {
                frame = 4;
            }
            return _releaseFrames[attackType][frame];
        }

        public WeaponCoordinate GetReadyCoord()
        {
            return _readyCoord;
        }

        public WeaponCoordinate GetPowerupCoord(AttackTypes attackType, int frame)
        {
            if (frame > 3)
            {
                frame = 3;
            }
            return _powerUpCoords[attackType][frame];
        }

        public WeaponCoordinate GetReleaseCoord(AttackTypes attackType, int frame)
        {
            if (frame > 4)
            {
                frame = 4;
            }
            return _releaseCoords[attackType][frame];
        }

        public override string ToString()
        {
            return WeaponType.ToString();
        }
    }
}
