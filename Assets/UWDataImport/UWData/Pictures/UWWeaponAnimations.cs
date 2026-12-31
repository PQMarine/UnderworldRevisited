#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UWDataImport.UWData
{
    public class UWWeaponAnimations
    {
        private readonly List<UWTexture> _weaponImages;

        private readonly List<UWWeaponAnimation> _weapons = new List<UWWeaponAnimation>();

        private List<WeaponCoordinate> _frameCoordinates = new List<WeaponCoordinate>();

        public UWTexture Black => _weaponImages[3];

        /// <summary>
        /// One record of the second game's WEAP.DAT (0x61 bytes): a picture count, the frame totals of
        /// the three swings, then 31 steps, 31 x and 31 y (Underworld Exhumed uw2 ui/PANELS.C:564,
        /// do_weapload; docs/FORMATS.md "Smaller files"). Its pictures are WEAP.GR's from record x 0x1F
        /// on. What the step bytes mean (a picture in the low five bits, the top three set too) is read
        /// when the swing is built (phase 4); here they are held as stored.
        /// </summary>
        public sealed class Uw2Record
        {
            public int PictureCount;

            public byte[] FrameTotals = new byte[Uw2SwingCount];

            public byte[] Steps = new byte[Uw2StepCount];

            public byte[] X = new byte[Uw2StepCount];

            public byte[] Y = new byte[Uw2StepCount];

            public List<UWTexture> Pictures = new List<UWTexture>();
        }

        public const int Uw2RecordSize = 0x61;

        public const int Uw2StepCount = 0x1F;

        public const int Uw2SwingCount = 3;

        /// <summary>Records by (1 - lefty) x 4 + weapon kind (0 to 3), as the first game's.</summary>
        public const int RecordCount = 8;

        public const string Uw2DataFile = "WEAP.DAT";

        /// <summary>The second game's eight records (null for the first game's data).</summary>
        public IReadOnlyList<Uw2Record>? Uw2Records { get; }

        /// <summary>The weapon pictures of either game: the first
        /// game's WEAPONS.DAT and its 28 pictures per record, the second game's WEAP.DAT in
        /// Uw2Records - its records do not fit the first game's swing layout, so GetWeaponAnimation has
        /// none for it (null).</summary>
        public UWWeaponAnimations(string dataPath, List<UWTexture> weaponImages, UWGame game)
        {
            _weaponImages = weaponImages;

            if (game != UWGame.Uw2)
            {
                LoadUw1(dataPath);

                return;
            }
            byte[] data = File.ReadAllBytes(Path.Combine(dataPath, Uw2DataFile));
            List<Uw2Record> records = new List<Uw2Record>();

            for (int recordIndex = 0; recordIndex < RecordCount; recordIndex++)
            {
                int recordStart = recordIndex * Uw2RecordSize;
                Uw2Record record = new Uw2Record { PictureCount = data[recordStart] };

                System.Array.Copy(data, recordStart + 1, record.FrameTotals, 0, Uw2SwingCount);
                System.Array.Copy(data, recordStart + 1 + Uw2SwingCount, record.Steps, 0, Uw2StepCount);
                System.Array.Copy(data, recordStart + 1 + Uw2SwingCount + Uw2StepCount, record.X, 0, Uw2StepCount);
                System.Array.Copy(data, recordStart + 1 + Uw2SwingCount + (2 * Uw2StepCount), record.Y, 0, Uw2StepCount);

                int start = recordIndex * Uw2StepCount;

                for (int picture = 0; picture < record.PictureCount && start + picture < _weaponImages.Count; picture++)
                    record.Pictures.Add(_weaponImages[start + picture]);

                records.Add(record);
            }

            Uw2Records = records;
        }

        public UWWeaponAnimations(string dataPath, List<UWTexture> weaponImages)
        {
            _weaponImages = weaponImages;
            LoadUw1(dataPath);
        }

        private void LoadUw1(string dataPath)
        {
            LoadWeaponCoordinates(dataPath);
            int i;
            for (i = 0; i < 8; i++)
            {
                _weapons.Add(new UWWeaponAnimation((WeaponTypes)i, _weaponImages.Where((UWTexture w) => w.Index >= i * 28 && w.Index < i * 28 + 28).ToList(), _frameCoordinates.Where((WeaponCoordinate w) => w.Index >= i * 28 && w.Index < i * 28 + 28).ToList()));
            }
        }

        private void LoadWeaponCoordinates(string dataPath)
        {
            _frameCoordinates = ReadUw1Coordinates(dataPath);
        }

        /// <summary>The first game's WEAPONS.DAT: per picture of WEAPONS.GR its place in the view - X from the view's
        /// left edge, Y the picture's top above the view's bottom (UWModernWeaponView, uwdump weapon-guide). Eight
        /// records of 28 X then 28 Y bytes.</summary>
        public static List<WeaponCoordinate> ReadUw1Coordinates(string dataPath)
        {
            List<WeaponCoordinate> coordinates = new List<WeaponCoordinate>();
            byte[] data = File.ReadAllBytes(Path.Combine(dataPath, "WEAPONS.DAT"));
            int index = 0;

            for (int record = 0; record < RecordCount; record++)
            {
                for (int at = 0; at < 28; at++)
                {
                    coordinates.Add(new WeaponCoordinate
                    {
                        Index = index,
                        X = data[(record * 56) + at],
                        Y = data[(record * 56) + at + 28]
                    });
                    index++;
                }
            }

            return coordinates;
        }

        public UWWeaponAnimation? GetWeaponAnimation(WeaponTypes weapon)
        {
            return Uw2Records != null ? null : _weapons.First((UWWeaponAnimation w) => w.WeaponType == weapon);
        }
    }
}
