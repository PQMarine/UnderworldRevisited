using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The HUD section "the conversation frame and the parchment edge".
    /// The owner hands in the game data, the frame, the character, the interaction and the inventory
    /// through _ui. UWGameUI keeps the public entry points as forwards.
    /// </summary>
    public sealed class UWHudConversation
    {
        private readonly UWGameUI _ui;

        internal UWHudConversation(UWGameUI ui)
        {
            _ui = ui;
            Picture = new UWClassicConversationRenderer(ui.transform, ui);
        }

        /// <summary>What lies over the frame: portraits, names, texts and trade slots.</summary>
        internal UWClassicConversationRenderer Picture { get; }

        /// <summary>Each frame, with or without a conversation: the picture follows the scheme and the help's shift.</summary>
        internal void Follow()
        {
            Picture.Tick(_ui.Scene.UiScheme.Policy.ConversationOnFrame);
        }

        // ------------------------------------------------------------------
        // Conversation screen
        // ------------------------------------------------------------------

        /// <summary>While true, the frame shows CONV.BYT instead of MAIN.BYT and the scroll
        /// stays free for the answers.</summary>
        internal bool _conversationFrame;

        private Texture2D _conversationTexture;

        /// <summary>Where the name frames from CONVERSE.GR (picture 0, 94x9) sit in CONV.BYT - left
        /// the conversation partner, right the player character. Measured on CONV.BYT: there 798
        /// of 846 pixels match the frame, the rest is the sample name.
        /// </summary>
        private const int ConvNameFrameNpcLeft = UWClassicLayout.Conversation.NpcNameFrameLeft;

        private const int ConvNameFramePlayerLeft = UWClassicLayout.Conversation.PlayerNameFrameLeft;

        /// <summary>The empty container background (CONVERSE.GR 5) - the same position as the
        /// panel (see the constants of the rotatable panel further up, PanelLeft/PanelTop).</summary>
        private const int ConvPanelLeft = UWClassicLayout.Panel.Left;

        private const int ConvPanelTop = UWClassicLayout.Panel.Top;

        /// <summary>The colour in which CONV.BYT carries its sample text - in the parchment as in
        /// the scroll. It occurs nowhere else in either area.</summary>
        private const byte ConvSampleTextIndex = UWClassicLayout.Conversation.SampleTextIndex;

        /// <summary>
        /// Switches the frame to the conversation screen or back.
        ///
        /// In conversation the original shows CONV.BYT as the whole screen: at the top names and
        /// portraits, in the middle the parchment, at the bottom the scroll for the answers;
        /// paper doll, compass and flasks stay where they are. In our version only the
        /// frame is swapped for this, everything else lies above it anyway.
        /// </summary>
        public void SetConversationFrame(bool on)
        {
            if (_conversationFrame == on || _ui._mainFrameImage == null || _ui._uwData == null)
                return;

            if (on && _conversationTexture == null)
                _conversationTexture = BuildConversationTexture();

            if (on && _conversationTexture == null)
                return;

            _conversationFrame = on;
            _ui._mainFrameImage.sprite = UWGameUI.ToSprite(on ? _conversationTexture : _ui._mainTexture);

            ShowParchmentEdge(on);
        }

        /// <summary>The strip of the conversation frame that lies over the compass - see
        /// ShowParchmentEdge.</summary>
        private RawImage _parchmentEdgeImage;

        private const int ParchmentEdgeLeft = UWClassicLayout.Conversation.ParchmentEdgeLeft;

        private const int ParchmentEdgeTop = UWClassicLayout.Conversation.ParchmentEdgeTop;

        private const int ParchmentEdgeRight = UWClassicLayout.Conversation.ParchmentEdgeRight;

        private const int ParchmentEdgeBottom = UWClassicLayout.Conversation.ParchmentEdgeBottom;

        /// <summary>
        /// In conversation the parchment's lower edge (rows 131-135 of CONV.BYT) covers the top of
        /// the compass, as in the original. The compass pictures are separate images above the frame,
        /// so without the strip they would lie on top of the parchment. The strip is cut
        /// from the conversation frame texture and placed right above the compass images.
        /// </summary>
        private void ShowParchmentEdge(bool on)
        {
            if (!on)
            {
                if (_parchmentEdgeImage != null)
                    _parchmentEdgeImage.enabled = false;

                return;
            }

            if (_conversationTexture == null || _ui._gameFrame == null)
                return;

            if (_parchmentEdgeImage == null)
            {
                GameObject edgeObject = new GameObject("ParchmentEdge", typeof(RectTransform), typeof(RawImage));
                edgeObject.transform.SetParent(_ui._gameFrame, false);

                RectTransform rect = (RectTransform)edgeObject.transform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(ParchmentEdgeLeft, -ParchmentEdgeTop);
                rect.sizeDelta = new Vector2(ParchmentEdgeRight - ParchmentEdgeLeft + 1,
                    ParchmentEdgeBottom - ParchmentEdgeTop + 1);

                _parchmentEdgeImage = edgeObject.GetComponent<RawImage>();
                _parchmentEdgeImage.raycastTarget = false;
            }

            // The frame texture is stored bottom-up (UWTextureFactory).
            float width = _conversationTexture.width;
            float height = _conversationTexture.height;

            _parchmentEdgeImage.texture = _conversationTexture;
            _parchmentEdgeImage.uvRect = new Rect(ParchmentEdgeLeft / width,
                (height - ParchmentEdgeBottom - 1) / height,
                (ParchmentEdgeRight - ParchmentEdgeLeft + 1) / width,
                (ParchmentEdgeBottom - ParchmentEdgeTop + 1) / height);

            // Directly above the compass pictures, below everything created later (labels, map, ...).
            int above = -1;

            if (_ui.Compass._compassNeedles != null)
                foreach (Image needle in _ui.Compass._compassNeedles)
                    if (needle != null)
                        above = Mathf.Max(above, needle.transform.GetSiblingIndex());

            if (_ui.Compass._compassBackgrounds != null)
                foreach (Image background in _ui.Compass._compassBackgrounds)
                    if (background != null)
                        above = Mathf.Max(above, background.transform.GetSiblingIndex());

            if (above >= 0)
                _parchmentEdgeImage.transform.SetSiblingIndex(above + 1);
            else
                _parchmentEdgeImage.transform.SetAsLastSibling();

            _parchmentEdgeImage.enabled = true;
        }

        /// <summary>
        /// CONV.BYT, freed of the sample content. The file is a screen template including
        /// a sample: "Derek" talks to "Tyrone Pop", the parchment holds a greeting, the
        /// scroll two answers. The name frames are covered with the empty frame from
        /// CONVERSE.GR, the portraits later by the real picture. The sample text is
        /// replaced pixel by pixel: every pixel in text colour gets the pixel from a
        /// text-free row of the same area, so the grain of the parchment is preserved.
        /// </summary>
        private Texture2D BuildConversationTexture()
        {
            UWTexture conv;
            UWTexture nameFrame;

            try
            {
                conv = _ui._uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.CONV, 0);
                nameFrame = _ui._uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.CONVERSE, 0);
            }
            catch
            {
                return null;
            }

            if (conv == null || !conv.HasPixels || conv.Width != 320 || conv.Height != 200)
                return null;

            byte[] indices = (byte[])conv.PaletteIndices.Clone();

            // Parchment: the sample text is in rows 52 to 81, replacement comes from the
            // rows 42 below (93 to 130), which are free.
            CleanSampleText(indices, 57, 51, 220, 88, 42);

            // Scroll: two answers in rows 169 to 180, replacement 14 below.
            CleanSampleText(indices, 15, 169, 305, 181, 14);

            if (nameFrame != null && nameFrame.HasPixels)
            {
                PasteIndices(indices, nameFrame, ConvNameFrameNpcLeft, 0);
                PasteIndices(indices, nameFrame, ConvNameFramePlayerLeft, 0);
            }

            // On the right the template also has the sample inventory baked in - lantern, scroll,
            // sword, shield, sacks. Over empty slots of the own character they would shine
            // through. The empty container background from CONVERSE.GR
            // (picture 5, 84x114) sits in MAIN.BYT pixel-exactly at 236/7 - it goes there
            // here too.
            UWTexture panel = null;

            try
            {
                panel = _ui._uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.CONVERSE, 5);
            }
            catch
            {
            }

            if (panel != null && panel.HasPixels)
                PasteIndices(indices, panel, ConvPanelLeft, ConvPanelTop);

            // Two sample runes (In Mani) are also baked into the shelf, at 176-204 / 138-151
            // (compared against MAIN.BYT). The three shelf slots come from MAIN.BYT, where they are empty.
            CopyIndicesFromMain(indices, 176, 138, 220, 152);

            // Two more samples of the template: the carried weight "10.2" in
            // red below the command icons (text and its black box at 13-35 / 126-134) and the yellow
            // crosshair pointer right of the mana flask (rows 121-127; its upper part lies under the
            // container background pasted above). MAIN.BYT is plain black at both places.
            CopyIndicesFromMain(indices, 13, 126, 35, 134);
            CopyIndicesFromMain(indices, 305, 121, 319, 127);

            UWTexture cleaned = new UWTexture("CONV.BYT", indices, UWTexture.TextureTypes.CONV,
                conv.Palettes, conv.MainPaletteIndex);

            return UWTextureFactory.FromTexture(cleaned, _ui.TextureFilterMode, "UWHudConversation picture");
        }

        private static void CleanSampleText(byte[] indices, int left, int top, int right, int bottom, int sourceRowOffset)
        {
            for (int y = top; y <= bottom; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    int at = (y * 320) + x;

                    if (indices[at] != ConvSampleTextIndex)
                        continue;

                    int source = ((y + sourceRowOffset) * 320) + x;

                    if (source >= 0 && source < indices.Length)
                        indices[at] = indices[source];
                }
            }
        }

        /// <summary>Takes over a rectangle (including the bounds) from MAIN.BYT.</summary>
        private void CopyIndicesFromMain(byte[] target, int left, int top, int right, int bottom)
        {
            UWTexture main;

            try
            {
                main = _ui._uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.MAIN, 0);
            }
            catch
            {
                return;
            }

            if (main == null || !main.HasPixels || main.Width != 320 || main.Height != 200)
                return;

            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                    target[(y * 320) + x] = main.PaletteIndices[(y * 320) + x];
        }

        private static void PasteIndices(byte[] target, UWTexture source, int left, int top)
        {
            for (int y = 0; y < source.Height; y++)
            {
                for (int x = 0; x < source.Width; x++)
                {
                    int targetX = left + x;
                    int targetY = top + y;

                    if (targetX < 0 || targetX >= 320 || targetY < 0 || targetY >= 200)
                        continue;

                    target[(targetY * 320) + targetX] = source.PaletteIndices[(y * source.Width) + x];
                }
            }
        }

    }
}
