#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MODS' EXTENDED PICTURES for one game.
    /// A pack lays its pictures out as
    ///
    ///   pictures/UW1/WEAPONS.GR/000.png ... 0DF.png      one per picture, named by its number in hex
    ///   pictures/UW1/WEAPONS.GR/extend.json              where the original lies in them (optional)
    ///
    /// A picture the mods do not have stays the original's. Two mods with the same picture: the later in the
    /// set's order wins, with its own shift. UW1's left hand (WEAPONS.GR 0x70 to 0xDF) a pack does not paint is
    /// the right hand's extension mirrored, as the original's left hand mirrors its right - the artist paints
    /// 112 pictures, not 224. Each picture is composed when first asked for and kept; the originals come from
    /// the player's files (original) and stay untouched.
    /// </summary>
    public sealed class UWPictureExtensions
    {
        /// <summary>The pack's folder of pictures.</summary>
        public const string PicturesFolder = "pictures";

        /// <summary>UW1's weapon pictures: the right hand 0x00 to 0x6F, the left hand mirrors it from 0x70.</summary>
        public const int Uw1LeftHand = 0x70;

        public const int Uw1WeaponPictures = 0xE0;

        private sealed class Source
        {
            public readonly UWModCatalog.Entry Mod;

            public readonly string Path;

            public readonly string Folder;

            public Source(UWModCatalog.Entry mod, string path)
            {
                Mod = mod;
                Path = path;
                Folder = path.Substring(0, path.LastIndexOf('/'));
            }
        }

        private readonly UWGame _game;

        private readonly Func<UWTexture.TextureTypes, int, UWTexture> _original;

        private readonly Dictionary<(UWTexture.TextureTypes, int), Source> _sources = new Dictionary<(UWTexture.TextureTypes, int), Source>();

        private readonly Dictionary<(UWTexture.TextureTypes, int), UWExtendedPicture?> _made = new Dictionary<(UWTexture.TextureTypes, int), UWExtendedPicture?>();

        private readonly Dictionary<(string, string), UWPictureExtension.Shifts?> _shifts = new Dictionary<(string, string), UWPictureExtension.Shifts?>();

        private readonly List<string> _problems = new List<string>();

        private readonly List<string> _credits = new List<string>();

        private readonly object _lock = new object();

        /// <summary>The set's key (UWModSet.Key): the same mods in the same order give the same pictures.</summary>
        public string Key { get; }

        /// <summary>How many pictures the mods bring (the mirrored left hand not counted).</summary>
        public int Count => _sources.Count;

        /// <summary>The credit of every mod that brings a picture, in order (mod.json's credit, else its name or id).</summary>
        public IReadOnlyList<string> Credits => _credits;

        /// <summary>What could not be used, each once: a file of no picture, an unreadable PNG, a broken extend.json.</summary>
        public List<string> Problems
        {
            get
            {
                lock (_lock)
                    return new List<string>(_problems);
            }
        }

        /// <summary>The pictures of the set's mods for one game; original gives the player's own picture.</summary>
        public UWPictureExtensions(UWModSet set, UWGame game, Func<UWTexture.TextureTypes, int, UWTexture> original)
        {
            _game = game;
            _original = original;
            Key = set.Key;

            string prefix = PicturesFolder + "/" + GameFolder(game) + "/";

            foreach (UWModCatalog.Entry mod in set.Mods)
            {
                bool any = false;

                foreach (string path in mod.Source.ListFiles())
                {
                    if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string[] parts = path.Substring(prefix.Length).Split('/');

                    if (parts.Length != 2 || string.Equals(parts[1], "extend.json", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!parts[1].EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string name = parts[1].Substring(0, parts[1].Length - 4);

                    if (!TryParseFile(parts[0], out UWTexture.TextureTypes type) || !UWPictureExtension.TryParseIndex(name, out int index))
                    {
                        Problem(mod.Id + ": " + path + " is no picture of the game's .GR files");
                        continue;
                    }

                    _sources[(type, index)] = new Source(mod, path);
                    any = true;
                }

                if (any)
                {
                    if (!mod.Source.IsZip)
                        FromFolder = true;

                    string credit = mod.Manifest.Credit ?? mod.Manifest.Name ?? mod.Id;

                    if (!_credits.Contains(credit))
                        _credits.Add(credit);
                }
            }
        }

        /// <summary>The game's folder in a pack: "UW1", "UW2" - its profile's ModPictureFolder.</summary>
        public static string GameFolder(UWGame game)
        {
            return UWGameProfiles.Of(game)?.ModPictureFolder ?? string.Empty;
        }

        /// <summary>A .GR file's folder name ("WEAPONS.GR", "3DWIN.GR") as its kind of picture.</summary>
        public static bool TryParseFile(string folder, out UWTexture.TextureTypes type)
        {
            type = default;

            if (string.IsNullOrEmpty(folder) || !folder.EndsWith(".GR", StringComparison.OrdinalIgnoreCase))
                return false;

            string stem = folder.Substring(0, folder.Length - 3).ToUpperInvariant();

            if (stem == "3DWIN")
                stem = UWTexture.TextureTypes.THRREDWIN.ToString();

            return Enum.TryParse(stem, false, out type) && stem == type.ToString() && !UWPicturePack.IsScreen(type);
        }

        /// <summary>Whether a mod bringing pictures lies in a folder - an artist's work in progress, read anew at every load.</summary>
        public bool FromFolder { get; private set; }

        /// <summary>
        /// Composes every picture at once (each is small, a few hundred in all), so what cannot be used is in
        /// Problems at the game's start and not only when a weapon first swings. Returns how many were made,
        /// the mirrored left hand included.
        /// </summary>
        public int ComposeAll()
        {
            List<(UWTexture.TextureTypes Type, int Index)> all = new List<(UWTexture.TextureTypes Type, int Index)>(_sources.Keys);

            if (_game == UWGame.Uw1)
            {
                for (int at = Uw1LeftHand; at < Uw1WeaponPictures; at++)
                {
                    if (Twin(UWTexture.TextureTypes.WEAPONS, at, out _))
                        all.Add((UWTexture.TextureTypes.WEAPONS, at));
                }
            }

            int made = 0;

            foreach ((UWTexture.TextureTypes Type, int Index) picture in all)
            {
                if (Get(picture.Type, picture.Index) != null)
                    made++;
            }

            return made;
        }

        /// <summary>Whether the mods bring this picture (or, for UW1's left hand, its right-hand twin).</summary>
        public bool Has(UWTexture.TextureTypes type, int index)
        {
            return _sources.ContainsKey((type, index)) || Twin(type, index, out _);
        }

        /// <summary>The extended picture, or null where the mods have none or it cannot be used (Problems says why).</summary>
        public UWExtendedPicture? Get(UWTexture.TextureTypes type, int index)
        {
            if (!Has(type, index))
                return null;

            lock (_lock)
            {
                if (_made.TryGetValue((type, index), out UWExtendedPicture? made))
                    return made;

                made = Make(type, index);
                _made[(type, index)] = made;

                return made;
            }
        }

        private UWExtendedPicture? Make(UWTexture.TextureTypes type, int index)
        {
            UWTexture? original = Original(type, index);

            if (original == null)
                return null;

            bool mirror = !_sources.TryGetValue((type, index), out Source source);
            int from = index;

            if (mirror)
            {
                Twin(type, index, out from);
                source = _sources[(type, from)];
            }

            string name = source.Mod.Id + ": " + source.Path;
            byte[] file = source.Mod.Source.ReadAllBytes(source.Path) ?? Array.Empty<byte>();
            UWPngReader.Image? image = UWPngReader.Read(file, out string? error);

            if (image == null)
            {
                Problem(name + " - " + (error ?? "cannot be read"));

                return null;
            }

            UWPictureExtension.Shifts? shifts = ShiftsOf(source);

            if (shifts == null)
                return null;

            (int Left, int Top) shift = shifts.For(from, image);
            UWColor32[] pixels = image.Pixels;
            int left = shift.Left;

            if (mirror)
            {
                // The shift belongs to the right hand's original; its width places the mirrored one.
                UWTexture? twin = Original(type, from);

                if (twin == null)
                    return null;

                pixels = UWPictureExtension.Mirror(pixels, image.Width, image.Height, shift.Left, twin.Width, out left);
            }

            UWExtendedPicture? made = UWPictureExtension.Compose(original, pixels, image.Width, image.Height, left, shift.Top, out string? problem);

            if (made == null)
            {
                Problem(name + " - " + problem);

                return null;
            }

            made.ModId = source.Mod.Id;
            made.Mirrored = mirror;

            return made;
        }

        /// <summary>UW1's left-hand weapon picture without its own: the right hand's number, where the mods have that.</summary>
        private bool Twin(UWTexture.TextureTypes type, int index, out int right)
        {
            right = index - Uw1LeftHand;

            return _game == UWGame.Uw1 && type == UWTexture.TextureTypes.WEAPONS && index >= Uw1LeftHand && index < Uw1WeaponPictures
                && !_sources.ContainsKey((type, index)) && _sources.ContainsKey((type, right));
        }

        private UWTexture? Original(UWTexture.TextureTypes type, int index)
        {
            try
            {
                return _original.Invoke(type, index);
            }
            catch (Exception error) when (error is ArgumentOutOfRangeException || error is KeyNotFoundException || error is IndexOutOfRangeException)
            {
                Problem(type + " " + index.ToString("X3") + ": the game has no such picture");

                return null;
            }
        }

        /// <summary>The extend.json of a source's folder, read once per mod and folder; null where it is broken.</summary>
        private UWPictureExtension.Shifts? ShiftsOf(Source source)
        {
            (string, string) key = (source.Mod.Id, source.Folder);

            if (_shifts.TryGetValue(key, out UWPictureExtension.Shifts? shifts))
                return shifts;

            string? json = source.Mod.Source.ReadAllText(source.Folder + "/extend.json");

            if (json == null)
                shifts = UWPictureExtension.NoShifts;
            else
            {
                shifts = UWPictureExtension.ParseShifts(json, out string? error);

                if (shifts == null)
                    Problem(source.Mod.Id + ": " + source.Folder + "/extend.json - " + error);
            }

            _shifts[key] = shifts;

            return shifts;
        }

        private void Problem(string problem)
        {
            lock (_lock)
            {
                if (!_problems.Contains(problem))
                    _problems.Add(problem);
            }
        }
    }
}
