#nullable enable

using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The small leftover files from the DATA folder that nobody had touched so far.
    /// Three of them are documented, two are not - and those two are deliberately provided
    /// here only as raw bytes, instead of forcing an invented structure onto them.
    /// </summary>
    public class UWMiscDataFiles
    {
        /// <summary>
        /// MONO.DAT: the same shape as LIGHT.DAT - 16 blocks of 256 bytes that map one
        /// palette index onto another, here onto greyscale. The original uses this for
        /// the black-and-white mode.
        /// </summary>
        public class MonochromeMapping
        {
            public const int LevelCount = 16;

            private const int BlockSize = 256;

            private readonly byte[][] _levels = new byte[LevelCount][];

            public bool IsLoaded { get; private set; }

            public MonochromeMapping(string dataPath)
            {
                string file = Path.Combine(dataPath, "MONO.DAT");

                if (!File.Exists(file))
                    return;

                byte[] data = File.ReadAllBytes(file);

                for (int level = 0; level < LevelCount; level++)
                {
                    _levels[level] = new byte[BlockSize];

                    if ((level * BlockSize) + BlockSize <= data.Length)
                        System.Array.Copy(data, level * BlockSize, _levels[level], 0, BlockSize);
                }

                IsLoaded = true;
            }

            public byte Remap(int level, int paletteIndex)
            {
                if (!IsLoaded)
                    return (byte)paletteIndex;

                int clampedLevel = level < 0 ? 0 : (level >= LevelCount ? LevelCount - 1 : level);
                int index = paletteIndex < 0 ? 0 : (paletteIndex >= BlockSize ? BlockSize - 1 : paletteIndex);

                return _levels[clampedLevel][index];
            }
        }

        /// <summary>
        /// WEAPONS.CM: two 16-colour auxiliary palettes for the attack animations
        /// (uw-formats.txt 3.8). They tint the weapon images to the skin colour of the
        /// chosen character (SetOf): the second game's through UWHudWeaponUw2, the first's through UWWeaponColours.
        /// </summary>
        public class WeaponPalettes
        {
            public const int PaletteCount = 2;

            public const int PaletteSize = 16;

            /// <summary>The body (the second portrait of either sex) whose hand has the second set.</summary>
            public const int SecondSetBody = 1;

            /// <summary>The set of a body: load_weapcm (ui/PANELS.C of both games), off = player->body == 1 ? 0x10 : 0.</summary>
            public static int SetOf(int body) => body == SecondSetBody ? 1 : 0;

            private readonly byte[][] _palettes = new byte[PaletteCount][];

            public bool IsLoaded { get; private set; }

            /// <summary>The second game's file is WEAP.CM, 64 bytes of which the game reads the first 32
            /// (Underworld Exhumed, docs/FORMATS.md "Smaller files"; UW2 plan phase 2 step 1).</summary>
            public WeaponPalettes(string dataPath, UWGame game)
            {
                string file = Path.Combine(dataPath, game == UWGame.Uw2 ? "WEAP.CM" : "WEAPONS.CM");

                if (!File.Exists(file))
                    return;

                byte[] data = File.ReadAllBytes(file);

                if (data.Length < PaletteCount * PaletteSize)
                    return;

                for (int index = 0; index < PaletteCount; index++)
                {
                    _palettes[index] = new byte[PaletteSize];
                    System.Array.Copy(data, index * PaletteSize, _palettes[index], 0, PaletteSize);
                }

                IsLoaded = true;
            }

            /// <summary>The 16 main palette indices of one of the two auxiliary palettes.</summary>
            public byte[]? Get(int palette)
            {
                return IsLoaded && palette >= 0 && palette < PaletteCount ? _palettes[palette] : null;
            }
        }

        /// <summary>
        /// SKILLS.DAT: which skills are offered per class during character creation
        /// (uw-formats.txt 9.3). The first 0x20 bytes hold the base attributes per class
        /// (uw-formats.txt calls them unknown, see _attributes), then follow five
        /// groups per class for eight classes. Each group starts with its length, followed
        /// by that many skill numbers. Length 1 means: no choice, the skill is
        /// fixed.
        /// </summary>
        public class CharacterSkills
        {
            public const int ClassCount = 8;

            public const int GroupsPerClass = 5;

            private const int HeaderSize = 0x20;

            private readonly List<byte[]>[] _groups = new List<byte[]>[ClassCount];

            /// <summary>
            /// The first 0x20 bytes are NOT unknown: four bytes per class - strength,
            /// dexterity, intelligence as base values, followed by the total of points that
            /// character creation distributes randomly over the three (reference:
            /// chargen.InitClassAttributes). Fighter 20/16/12 plus 12, shepherd
            /// 12/12/12 plus 20.
            /// </summary>
            private readonly byte[] _attributes = new byte[HeaderSize];

            public bool IsLoaded { get; private set; }

            public CharacterSkills(string dataPath)
            {
                string file = Path.Combine(dataPath, "SKILLS.DAT");

                if (!File.Exists(file))
                    return;

                byte[] data = File.ReadAllBytes(file);

                if (data.Length <= HeaderSize)
                    return;

                System.Array.Copy(data, 0, _attributes, 0, HeaderSize);

                int cursor = HeaderSize;

                for (int playerClass = 0; playerClass < ClassCount; playerClass++)
                {
                    _groups[playerClass] = new List<byte[]>();

                    for (int group = 0; group < GroupsPerClass; group++)
                    {
                        if (cursor >= data.Length)
                            break;

                        int length = data[cursor++];
                        byte[] skills = new byte[length];

                        for (int index = 0; index < length && cursor < data.Length; index++)
                            skills[index] = data[cursor++];

                        _groups[playerClass].Add(skills);
                    }
                }

                IsLoaded = true;
            }

            /// <summary>The choice groups of a class. A group with exactly one entry
            /// is a fixed assignment without a choice.</summary>
            public IReadOnlyList<byte[]>? GetGroups(int playerClass)
            {
                return IsLoaded && playerClass >= 0 && playerClass < ClassCount ? _groups[playerClass] : null;
            }

            /// <summary>Base values of a class: strength, dexterity, intelligence and the bonus
            /// points to distribute. Without the file false (all values 0).</summary>
            public bool TryGetBaseAttributes(int playerClass, out int strength, out int dexterity,
                out int intelligence, out int bonus)
            {
                strength = 0;
                dexterity = 0;
                intelligence = 0;
                bonus = 0;

                if (!IsLoaded || playerClass < 0 || playerClass >= ClassCount)
                    return false;

                strength = _attributes[playerClass * 4];
                dexterity = _attributes[(playerClass * 4) + 1];
                intelligence = _attributes[(playerClass * 4) + 2];
                bonus = _attributes[(playerClass * 4) + 3];

                return true;
            }
        }

        public MonochromeMapping Monochrome { get; private set; }

        public WeaponPalettes WeaponAttackPalettes { get; private set; }

        public CharacterSkills SkillChoices { get; private set; }

        /// <summary>
        /// LIGHTS.DAT, eight bytes, and CHRGEN.DAT, 238 bytes. For neither is there ANY
        /// format description in uw-formats.txt. CHRGEN.DAT is nevertheless decoded
        /// - see UWCharacterGeneration, which gets the raw bytes from here.
        /// </summary>
        public byte[] RawLights { get; private set; }

        public byte[] RawCharacterGeneration { get; private set; }

        public UWMiscDataFiles(string dataPath, UWGame game)
        {
            Monochrome = new MonochromeMapping(dataPath);
            WeaponAttackPalettes = new WeaponPalettes(dataPath, game);
            SkillChoices = new CharacterSkills(dataPath);

            RawLights = ReadRaw(Path.Combine(dataPath, "LIGHTS.DAT"));
            RawCharacterGeneration = ReadRaw(Path.Combine(dataPath, "CHRGEN.DAT"));
        }

        private static byte[] ReadRaw(string file)
        {
            return File.Exists(file) ? File.ReadAllBytes(file) : new byte[0];
        }
    }
}
