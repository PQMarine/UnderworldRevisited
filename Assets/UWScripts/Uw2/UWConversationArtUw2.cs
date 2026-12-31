using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S PICTURES AND NAMES FOR THE MODERN CONVERSATION (IUWModernConversationArt): those its classic picture has
    /// made (UWClassicConversationRendererUw2), six places a side, and the backs in the slate shades of the game's own frame
    /// (the first game's ramp comes out too dark here).
    /// </summary>
    public sealed class UWConversationArtUw2 : IUWModernConversationArt
    {
        /// <summary>The blue greys that make up BYT.ARK's game screen around the view, darkest first: its most
        /// frequent ones.</summary>
        private static readonly List<UWColor32> s_stoneShades = new List<UWColor32>
        {
            new UWColor32(48, 48, 64, 255),
            new UWColor32(64, 64, 88, 255),
            new UWColor32(76, 76, 100, 255),
            new UWColor32(88, 88, 108, 255),
            new UWColor32(100, 100, 124, 255),
            new UWColor32(108, 108, 136, 255)
        };

        private readonly UWSceneObjects _scene;

        private readonly UWClassicConversationRendererUw2 _picture;

        private readonly Dictionary<UWTexture, Texture2D> _previewHeads = new Dictionary<UWTexture, Texture2D>();

        public UWConversationArtUw2(UWSceneObjects scene, UWClassicConversationRendererUw2 picture)
        {
            _scene = scene;
            _picture = picture;
        }

        private UWTextures Textures => _scene.Session.World.Data.GameData.Textures;

        private FilterMode Filter => UWTextureFilter.ToUnity(_scene.Modern.Session.Filter);

        /// <summary>A conversation runs: the picture's names and heads are its. They stay after it, and the preview must not show
        /// the last partner.</summary>
        private bool IsRunning => _scene.Conversation.Session != null;

        public int TradeSlots => UWConversationTrade.SlotCountUw2;

        public bool UsesIconPalette => false;

        public int PortraitVersion => _picture.PortraitVersion;

        /// <summary>The player's name as the classic picture takes it (UWPlayerRecordUw2.Name).</summary>
        public string PreviewPlayerName
        {
            get
            {
                string name = _scene.Session.PlayerState.Record.FileUw2?.Name;

                return string.IsNullOrEmpty(name) ? "Avatar" : name;
            }
        }

        /// <summary>The player's head in HEADS.GR as the classic picture takes it (UWPlayerRecordUw2.BodyPortrait), the
        /// first head without a player file.</summary>
        public int PreviewPlayerPortrait => _scene.Session.PlayerState.Record.FileUw2?.BodyPortrait ?? 0;

        /// <summary>The preview's partner: Lord British (whoami 142, block 7's 159 by GetPartnerNameIndex), his name in the game's
        /// own text and his head CHARHEAD 141 (whoami less one, as strt_converse).</summary>
        public string PreviewPartnerName => _scene.Session.Texts.Block(UWConversations.PartnerNameStringBlock,
            UWConversations.GetPartnerNameIndex(PreviewPartnerWhoami), "Lord British");

        public int PreviewPartnerPortrait => PreviewPartnerWhoami - 1;

        private const int PreviewPartnerWhoami = 142;

        public string PartnerName(UWConversationView view)
        {
            return IsRunning ? _picture.ShownPartnerName : string.Empty;
        }

        public string PlayerName(UWConversationView view)
        {
            return IsRunning ? _picture.ShownPlayerName : string.Empty;
        }

        public Texture2D Portrait(UWConversationView view, bool player)
        {
            if (IsRunning)
                return _picture.PortraitPicture(player);

            // THE LAYOUT EDITOR'S PREVIEW (no conversation running): the view's own heads, opaque as the screen draws them.
            UWTexture head = view.PortraitTexture(Textures, player);

            if (head == null || head.Width <= 0 || head.Height <= 0)
                return null;

            if (!_previewHeads.TryGetValue(head, out Texture2D texture) || texture == null)
            {
                texture = UWTextureFactory.FromPicture(UWPicture.FromOpaque(head), Filter, "UW2 conversation preview head");
                _previewHeads[head] = texture;
            }

            return texture;
        }

        public Texture2D SpeakerPortrait(int picture)
        {
            return IsRunning ? _picture.SpeakerPortrait(picture) : null;
        }

        public Texture2D ItemPicture(UWObject item)
        {
            return item != null && IsRunning ? _picture.ItemPicture(item.ID) : null;
        }

        public Texture2D Leather(int width, int height, int variant)
        {
            return UWModernHudArt.BuildRampBack(Textures, width, height, s_stoneShades, _scene.Modern.BackOf(UWModernLayout.ElementEnum.Conversation), Filter, variant);
        }

        public Texture2D SlotPicture()
        {
            return CarvedSlot();
        }

        /// <summary>A round hollow in the stone, drawn pixel by pixel: the first game's slot is cut out of its own
        /// art (UWSlotBuilder), which comes out torn on the second game's files. Its rim is dark
        /// to the top left and light to the bottom right, the light falling in from there.</summary>
        private static Texture2D CarvedSlot()
        {
            int size = UWModernHudArt.SlotSize;
            float middle = (size - 1) * 0.5f;
            float radius = size * 0.5f;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32[] pixels = new Color32[size * size];

            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    float x = column - middle;
                    float y = row - middle;
                    float from = Mathf.Sqrt((x * x) + (y * y));
                    UWColor32 shade = from >= radius - 1.5f
                        ? s_stoneShades[x - y > 0f ? s_stoneShades.Count - 1 : 0]
                        : s_stoneShades[1];

                    pixels[(row * size) + column] = from > radius ? clear : UWColourVision.Apply(new Color32(shade.R, shade.G, shade.B, 255));
                }
            }

            return UWTextureFactory.FromColours(pixels, size, size, FilterMode.Point, TextureWrapMode.Clamp, "UW2 trade slot");
        }
    }
}
