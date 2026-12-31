using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A LANGUAGE'S OWN PICTURES, READ: the PNGs in
    /// Languages/&lt;code&gt;/pictures beside the game, named as uwdump picture-template exports them ("OPBTN_00.png",
    /// "WIN1.png" - UWPicturePack). Put in force with the language (UWLanguage.Apply): the names are listed once,
    /// a picture is decoded when the game first asks for it (UWPictureWords.Localize, which keeps it until the
    /// language changes). Unity's Texture2D.LoadImage decodes the file; its rows come bottom-up and are turned.
    /// </summary>
    public sealed class UWPictureFiles : IUWPictureFilesPort
    {
        private readonly string _folder;

        private readonly HashSet<string> _names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private UWPictureFiles(string folder)
        {
            _folder = folder;

            foreach (string file in Directory.GetFiles(folder, "*.png"))
                _names.Add(Path.GetFileName(file));
        }

        /// <summary>The folder of a language's pictures.</summary>
        public static string FolderOf(string code)
        {
            return Path.Combine(UWLanguage.GameFolder, UWLanguage.FolderName, code, UWPicturePack.FolderName);
        }

        /// <summary>A language's pictures in force (UWPictureWords.Files): none for English or a language without
        /// the folder.</summary>
        public static void Apply(string code)
        {
            UWPictureFiles files = null;

            try
            {
                string folder = string.IsNullOrEmpty(code) || !UWLanguage.IsCode(code) ? null : FolderOf(code);

                if (folder != null && Directory.Exists(folder))
                    files = new UWPictureFiles(folder);
            }
            catch (Exception error)
            {
                Debug.LogWarning("UWPictureFiles: the pictures of " + code + " could not be listed: " + error.Message);
            }

            if (files != null && files._names.Count == 0)
                files = null;

            UWPictureWords.Files = files;

            if (files != null)
                Debug.Log("UWPictureFiles: " + files._names.Count + " pictures of " + code + " from " + files._folder);
        }

        public bool Has(string fileName)
        {
            return _names.Contains(fileName);
        }

        public bool TryRead(string fileName, out int width, out int height, out UWColor32[] pixels)
        {
            width = 0;
            height = 0;
            pixels = null;

            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);

            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(Path.Combine(_folder, fileName)), false))
                    return false;

                width = texture.width;
                height = texture.height;

                Color32[] colours = texture.GetPixels32();

                pixels = new UWColor32[colours.Length];

                for (int y = 0; y < height; y++)
                {
                    int source = (height - 1 - y) * width;

                    for (int x = 0; x < width; x++)
                    {
                        Color32 colour = colours[source + x];

                        pixels[(y * width) + x] = new UWColor32(colour.r, colour.g, colour.b, colour.a);
                    }
                }

                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("UWPictureFiles: " + fileName + " could not be read: " + error.Message);

                return false;
            }
            finally
            {
                UnityEngine.Object.Destroy(texture);
            }
        }
    }
}
