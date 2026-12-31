using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>THE FIRST GAME'S PICTURES AND NAMES FOR THE MODERN CONVERSATION (IUWModernConversationArt), read from its files through
    /// the icon cache.</summary>
    public sealed class UWConversationArtUw1 : IUWModernConversationArt
    {
        private readonly UWSceneObjects _scene;

        public UWConversationArtUw1(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private UWTextures Textures => _scene.Session.World.Data.GameData.Textures;

        private FilterMode Filter => UWTextureFilter.ToUnity(_scene.Modern.Session.Filter);

        private UWPlayerFile Player => _scene.Session.PlayerState.Record.FileUw1;

        public int TradeSlots => UWConversationTrade.SlotCount;

        public bool UsesIconPalette => true;

        /// <summary>The first game's conversations do not change a portrait.</summary>
        public int PortraitVersion => 0;

        public string PreviewPlayerName => Player != null && !string.IsNullOrEmpty(Player.Name) ? Player.Name : "Avatar";

        public int PreviewPlayerPortrait => Player != null ? UWConversationLayout.PlayerPortrait(Player.Body, Player.IsFemale) : 0;

        /// <summary>Shak at his forge (CHARHEAD 1).</summary>
        public string PreviewPartnerName => "Shak";

        public int PreviewPartnerPortrait => 1;

        public string PartnerName(UWConversationView view)
        {
            return view.PartnerName;
        }

        public string PlayerName(UWConversationView view)
        {
            return view.PlayerName;
        }

        public Texture2D Portrait(UWConversationView view, bool player)
        {
            return UWIconCache.Texture(view.PortraitTexture(Textures, player), Filter);
        }

        /// <summary>The first game's conversations do not change the speaker.</summary>
        public Texture2D SpeakerPortrait(int picture)
        {
            return null;
        }

        public Texture2D ItemPicture(UWObject item)
        {
            UWTexture source = item != null ? item.Icon ?? item.Texture : null;

            return source != null ? UWIconCache.Texture(source, Filter) : null;
        }

        public Texture2D Leather(int width, int height, int variant)
        {
            return UWModernHudArt.BuildPartLeather(_scene.Modern.BackOf(UWModernLayout.ElementEnum.Conversation), Textures, width, height, Filter, variant);
        }

        public Texture2D SlotPicture()
        {
            return UWModernHudArt.BuildPartSlot(_scene.Modern.BackOf(UWModernLayout.ElementEnum.Conversation), Textures, Filter);
        }
    }
}
