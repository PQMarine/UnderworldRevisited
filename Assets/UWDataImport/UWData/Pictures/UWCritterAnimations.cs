#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The creature animations from the "crit" folder (uw-formats.txt 3.6.1): the
    /// data foundation for letting monsters walk, attack and die.
    ///
    /// "assoc.anm" assigns each of the 64 NPC types one of 32 animations and an
    /// auxiliary palette. Several creatures share the same animation and differ
    /// only by palette - bat and vampire bat, for example.
    ///
    /// The images are in "crXXpage.nYY", XX animation number and YY page number, both
    /// OCTAL. An animation can have several pages.
    /// </summary>
    public class UWCritterAnimations
    {
        /// <summary>A single image of an animation, already decoded into palette
        /// indices.</summary>
        public class Frame
        {
            public int Width;

            public int Height;

            /// <summary>Anchor point: when drawing, this point of the image should always sit
            /// at the same spot, so the figure does not jump when the frames
            /// change.</summary>
            public int HotspotX;

            public int HotspotY;

            /// <summary>Width*Height palette indices, row by row from top to bottom.</summary>
            public byte[] Pixels = Array.Empty<byte>();
        }

        /// <summary>One page of an animation: segment lists, auxiliary palettes and images.</summary>
        public class Page
        {
            /// <summary>First slot covered by this page.</summary>
            public int SlotBase;

            /// <summary>Per slot the index into Segments; 0xFF means "not used".</summary>
            public byte[] SlotSegments = Array.Empty<byte>();

            /// <summary>Per segment up to eight frame indices, padded with 0xFF.</summary>
            public byte[][] Segments = Array.Empty<byte[]>();

            /// <summary>Per auxiliary palette 32 indices into the main palette.</summary>
            public byte[][] AuxPalettes = Array.Empty<byte[]>();

            public Frame?[] Frames = Array.Empty<Frame?>();
        }

        /// <summary>Slots whose meaning is documented. The values from 0x20 are
        /// facing directions while standing, those from 0x80 the same directions while walking.</summary>
        public const int SlotCombatIdle = 0x00;

        public const int SlotAttackBash = 0x01;

        public const int SlotAttackSlash = 0x02;

        public const int SlotAttackThrust = 0x03;

        /// <summary>The ranged attack - slinging, throwing, shooting. The reference calls
        /// exactly this five its ranged attack animation (npcai.ANIMATION_RANGEDATTACK, uw1).
        /// </summary>
        public const int SlotRangedAttack = 0x05;

        /// <summary>Spellcasting (npcai.ANIMATION_MAGICATTACK, uw1).</summary>
        public const int SlotMagicAttack = 0x0D;

        public const int SlotWalkTowardsPlayer = 0x07;

        public const int SlotDeath = 0x0C;

        /// <summary>Standing, facing away from the player. The eight directions run up to 0x27,
        /// 0x24 is "facing the player".</summary>
        public const int SlotIdleFirstDirection = 0x20;

        /// <summary>Like SlotIdleFirstDirection, but walking.</summary>
        public const int SlotWalkFirstDirection = 0x80;

        public const int DirectionCount = 8;

        /// <summary>The view seen from straight in front (slot 0x24).</summary>
        public const int FrontView = 4;

        /// <summary>
        /// AnimationHeadingTable_6C2: the picture direction for the creature's facing relative to
        /// the camera's yaw, in 32 steps of 11.25 degrees (0 = the creature looks the way the
        /// camera looks, i.e. the viewer sees its back). NOT EVEN: the four straight views (back,
        /// right, front, left) take five steps each, 56.25 degrees, the four diagonals three, 33.75.
        /// </summary>
        public static readonly int[] ViewByAngle =
        {
            0, 0, 0, 1, 1, 1, 2, 2, 2, 2, 2, 3, 3, 3, 4, 4,
            4, 4, 4, 5, 5, 5, 6, 6, 6, 6, 6, 7, 7, 7, 0, 0
        };

        /// <summary>
        /// THE PICTURE DIRECTION as the original's renderer picks it, NPC_seg032_2DCA_216 (line
        /// 110171, the NPC case of RenderingObjects): the facing eighth (word 2
        /// bits 7-9) times four, plus 0x20, minus the CAMERA'S YAW in 32nds (the 16-bit yaw
        /// &gt;&gt; 11, the camera's own angle plus its cardinal from the table at 45C), masked to
        /// 0x1F, looked up in ViewByAngle. It is the camera's direction of view that counts, not
        /// the line from the camera to the creature: every creature on the screen is judged
        /// against the same yaw.
        /// </summary>
        public static int GetViewDirection(int facingEighth, int cameraYaw)
        {
            return ViewByAngle[(((facingEighth & 7) * 4) + 0x20 - ((cameraYaw & 0xFFFF) >> 11)) & 0x1F];
        }

        /// <summary>Whether this view shows the target-relative pages (combat, ranged, spell,
        /// back-off): the front and the two front diagonals, views 3 to 5 - the renderer's
        /// ((view + 5) &amp; 7) &lt; 3. From the other five the standing picture of that view.</summary>
        public static bool ShowsTargetPage(int view)
        {
            return ((view + 5) & 7) < 3;
        }

        /// <summary>
        /// The slot the renderer draws for an animation (byte 0x15 bits 0-5) in a view: from 0x20
        /// on the direction sets, (animation - 0x20) * 8 + 0x20 + view - so 0x20 standing gives
        /// 0x20-0x27 and 0x2C walking 0x80-0x87; dying (0x0C) from every side; any other
        /// animation its own page where ShowsTargetPage, else the standing picture of the view.
        /// </summary>
        public static int GetSlot(int animation, int view)
        {
            if (animation >= SlotIdleFirstDirection)
                return ((animation - SlotIdleFirstDirection) * DirectionCount) + SlotIdleFirstDirection + view;

            if (animation == SlotDeath || ShowsTargetPage(view))
                return animation;

            return SlotIdleFirstDirection + view;
        }

        /// <summary>NPC object ids start at 0x40; the mapping table is
        /// zero-based.</summary>
        public const int NpcFirstObjectId = UWObjectIds.FirstCreature;

        private const int AnimationCount = 32;

        private const int NpcCount = 64;

        private const int NameLength = 8;

        /// <summary>Compression type 06 means 5 bits per word.</summary>
        private const int WordSizeType06 = 5;

        private const int WordSizeType08 = 4;

        private readonly string _critPath;

        private readonly string[] _animationNames = new string[AnimationCount];

        private readonly byte[] _npcAnimation = new byte[NpcCount];

        private readonly byte[] _npcAuxPalette = new byte[NpcCount];

        private readonly Dictionary<string, Page?> _pageCache = new Dictionary<string, Page?>();

        public bool IsLoaded { get; private set; }

        /// <summary>Name of the animation as stored in assoc.anm ("bat", "gngob32", ...).
        /// Empty means: this animation does not exist in this installation.</summary>
        public string GetAnimationName(int animation)
        {
            return animation >= 0 && animation < AnimationCount ? _animationNames[animation] : string.Empty;
        }

        /// <summary>Animation number of an NPC object. -1 if there is none (0xFF in the
        /// data).</summary>
        public int GetAnimationForObject(int objectId)
        {
            int index = objectId - NpcFirstObjectId;

            if (!IsLoaded || index < 0 || index >= NpcCount || _npcAnimation[index] == 0xFF)
                return -1;

            return _npcAnimation[index];
        }

        /// <summary>Auxiliary palette of an NPC object - distinguishes creatures that share
        /// the same images.</summary>
        public int GetAuxPaletteForObject(int objectId)
        {
            int index = objectId - NpcFirstObjectId;

            return !IsLoaded || index < 0 || index >= NpcCount ? 0 : _npcAuxPalette[index];
        }

        public UWCritterAnimations(string dataPath)
        {
            // The "crit" folder sits NEXT TO "data", not inside it - just like "cuts".
            string root = Path.GetDirectoryName(dataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            _critPath = Path.Combine(root, "CRIT");

            string assoc = Path.Combine(_critPath, "ASSOC.ANM");

            if (!File.Exists(assoc))
                return;

            byte[] data = File.ReadAllBytes(assoc);

            if (data.Length < (AnimationCount * NameLength) + (NpcCount * 2))
                return;

            for (int index = 0; index < AnimationCount; index++)
            {
                StringBuilder name = new StringBuilder();

                for (int charIndex = 0; charIndex < NameLength; charIndex++)
                {
                    byte nameByte = data[(index * NameLength) + charIndex];

                    if (nameByte == 0)
                        break;

                    name.Append((char)nameByte);
                }

                _animationNames[index] = name.ToString();
            }

            int tableOffset = AnimationCount * NameLength;

            for (int index = 0; index < NpcCount; index++)
            {
                _npcAnimation[index] = data[tableOffset + (index * 2)];
                _npcAuxPalette[index] = data[tableOffset + (index * 2) + 1];
            }

            IsLoaded = true;
        }

        /// <summary>Loads one page of an animation. animation and page are written into
        /// the file name as OCTAL NUMBERS - "cr20page.n01" is animation 16
        /// decimal. The result is cached.</summary>
        public Page? GetPage(int animation, int page)
        {
            string file = string.Format("CR{0}PAGE.N{1}", ToOctal(animation, 2), ToOctal(page, 2));

            if (_pageCache.TryGetValue(file, out Page? cached))
                return cached;

            Page? loadedPage = LoadPage(Path.Combine(_critPath, file));
            _pageCache[file] = loadedPage;

            return loadedPage;
        }

        private static string ToOctal(int value, int digits)
        {
            string result = System.Convert.ToString(value, 8);

            return result.PadLeft(digits, '0');
        }

        private Page? LoadPage(string file)
        {
            if (!File.Exists(file))
                return null;

            byte[] data = File.ReadAllBytes(file);
            int cursor = 0;

            Page page = new Page
            {
                SlotBase = data[cursor++]
            };

            int slotCount = data[cursor++];
            page.SlotSegments = new byte[slotCount];

            for (int index = 0; index < slotCount; index++)
                page.SlotSegments[index] = data[cursor++];

            int segmentCount = data[cursor++];
            page.Segments = new byte[segmentCount][];

            for (int index = 0; index < segmentCount; index++)
            {
                page.Segments[index] = new byte[8];

                for (int frame = 0; frame < 8; frame++)
                    page.Segments[index][frame] = data[cursor++];
            }

            int paletteCount = data[cursor++];
            page.AuxPalettes = new byte[paletteCount][];

            for (int index = 0; index < paletteCount; index++)
            {
                page.AuxPalettes[index] = new byte[32];

                for (int entry = 0; entry < 32; entry++)
                    page.AuxPalettes[index][entry] = data[cursor++];
            }

            int offsetCount = data[cursor++];
            cursor++; // Compression type of the whole file, always 06 according to the docs.

            int[] offsets = new int[offsetCount];

            for (int index = 0; index < offsetCount; index++)
            {
                offsets[index] = data[cursor] | (data[cursor + 1] << 8);
                cursor += 2;
            }

            page.Frames = new Frame?[offsetCount];

            for (int index = 0; index < offsetCount; index++)
                page.Frames[index] = LoadFrame(data, offsets[index]);

            return page;
        }

        private static Frame? LoadFrame(byte[] data, int offset)
        {
            if (offset < 0 || offset + 7 > data.Length)
                return null;

            int width = data[offset];
            int height = data[offset + 1];
            int compression = data[offset + 4];
            int wordSize = compression == 8 ? WordSizeType08 : WordSizeType06;

            // The data length in the header counts WORDS, not bytes - the decoder reads
            // until the image is full anyway, it only serves as an estimate.
            Frame frame = new Frame
            {
                Width = width,
                Height = height,
                HotspotX = data[offset + 2],
                HotspotY = data[offset + 3],
                Pixels = UWRleDecoder.Decode(data, offset + 7, wordSize, width * height)
            };

            return frame;
        }
    }
}
