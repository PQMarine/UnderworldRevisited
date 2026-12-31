using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// WHAT BOTH RENDER PATHS ALWAYS NEED OF THE PALETTE: the lookup
    /// tables and the hallucination feed. The interface icons (UWIconPalette), the hallucination,
    /// the ghosts and Night Vision read these tables in Remastered too, so they live apart from the
    /// palette path's material swap. UWRenderPathHost ticks it
    /// every frame in both paths.
    ///
    /// TWO TABLE SETS (TableSet): SHOWN, in the colours on screen with the colour help baked in - the
    /// palette path and the interface; RAW, without it - Remastered draws the world in raw colours
    /// and puts the colour help on in its post-processing (UWRemasterRenderPath). Each set is the same
    /// four tables with its own four global names.
    ///
    /// LIFETIMES: the shown set, the shade, rotation, hallucination and Night Vision
    /// tables belong to one toggle (one scene), the shown colour tables are built again when the
    /// colour help changes; the raw set depends on the game data only and is kept across scenes (the
    /// toggle is rebuilt with every loaded save; the cube alone takes a moment to build). The textures
    /// are made by UWTextureFactory; whatever is destroyed here is dropped from UWShaderGlobals first.
    /// </summary>
    public sealed class UWPaletteCommon
    {
        /// <summary>
        /// One set of the palette's colour lookups: the colours per palette index (Shown: the colour
        /// table of palette 0, LIGHT.DAT's sixteen rows; Raw: the eight palettes as they are), the
        /// hallucination's light table effect, and the two XFER.DAT lookups (the inverse cube and
        /// what every table makes of every index), with the shader globals each one goes to.
        /// </summary>
        public sealed class TableSet
        {
            public readonly bool ColourHelp;

            public readonly int ColoursId;

            public readonly int LightEffectId;

            public readonly int InverseLookupId;

            public readonly int XferColoursId;

            public Texture2D Colours { get; private set; }

            public Texture2D LightEffect { get; private set; }

            /// <summary>XFER.DAT as the original applies it: the picture back to its indices, and what
            /// every table makes of them (UWTextureFactory.InverseLookup, XferColours).</summary>
            public Texture3D InverseLookup { get; private set; }

            public Texture2D XferColours { get; private set; }

            public TableSet(bool colourHelp, int coloursId, int lightEffectId, int inverseLookupId, int xferColoursId)
            {
                ColourHelp = colourHelp;
                ColoursId = coloursId;
                LightEffectId = lightEffectId;
                InverseLookupId = inverseLookupId;
                XferColoursId = xferColoursId;
            }

            public void EnsureColours(DataImport data)
            {
                if (Colours == null)
                    Colours = ColourHelp ? UWTextureFactory.ColourTable(data) : UWTextureFactory.RawPalettes(data);
            }

            public void EnsureLightEffect(DataImport data)
            {
                if (LightEffect == null)
                    LightEffect = UWTextureFactory.LightTableEffect(data, ColourHelp);
            }

            public void EnsureXfer(DataImport data)
            {
                if (InverseLookup == null)
                    InverseLookup = UWTextureFactory.InverseLookup(data, ColourHelp);

                if (XferColours == null)
                    XferColours = UWTextureFactory.XferColours(data, ColourHelp);
            }

            /// <summary>The XFER lookups are there.</summary>
            public bool HasXfer => InverseLookup != null && XferColours != null;

            /// <summary>The tables the colour help is baked into, dropped to be built again - the
            /// colour table and the XFER lookups. The light table effect follows through
            /// DropLightEffect, from the hallucination feed that sets its global again.</summary>
            public void DropColourHelpTables()
            {
                Colours = Destroy(Colours);
                InverseLookup = Destroy(InverseLookup);
                XferColours = Destroy(XferColours);
            }

            /// <summary>The light table effect dropped to be built again (UWPaletteCommon.FollowHallucination).</summary>
            public void DropLightEffect()
            {
                LightEffect = Destroy(LightEffect);
            }

            public void DestroyAll()
            {
                DropColourHelpTables();
                LightEffect = Destroy(LightEffect);
            }

            private static T Destroy<T>(T texture) where T : Texture
            {
                if (texture != null)
                {
                    UWShaderGlobals.Invalidate(texture);
                    Object.Destroy(texture);
                }

                return null;
            }
        }

        /// <summary>The colours on screen, with the colour help: the palette path's world, the
        /// interface's icons, the palette path's ghosts.</summary>
        public readonly TableSet Shown = new TableSet(true, UWShaderIds.ColourTable, UWShaderIds.LightEffectTable,
            UWShaderIds.InverseLookup, UWShaderIds.XferColours);

        /// <summary>
        /// REMASTERED'S TABLES for the hallucination and the ghosts (UWHallucination.hlsl): the eight
        /// palettes, the light table effect, the inverse cube and the XFER colours, all in RAW colours -
        /// Remastered draws the world without the colour help and puts it on in its post-processing
        /// (UWRemasterRenderPath). They depend on the game data only, so they are kept across scenes
        /// (the toggle is rebuilt with every loaded save; the cube alone takes a moment to build).
        /// </summary>
        public static TableSet Raw { get; } = new TableSet(false, UWShaderIds.RemasterPalettes, UWShaderIds.RemasterLightEffect,
            UWShaderIds.RemasterInverseLookup, UWShaderIds.RemasterXferColours);

        private static DataImport s_rawData;

        public Texture2D ShadeTable { get; private set; }

        public Texture2D RotationTable { get; private set; }

        /// <summary>Which state of the colour help the shown tables were built from.</summary>
        private int _colourVisionVersion = -1;

        /// <summary>
        /// The shown tables and the shade and rotation tables, built when missing; the shown colour
        /// tables again when the colour help changed (it is baked into them, see UWColourVision).
        /// True when the colour, shade and rotation tables are there (the XFER lookups may be
        /// missing - the ghosts then keep the fixed blend).
        /// </summary>
        public bool EnsureTables(DataImport data, bool diagonalStretch)
        {
            if (Shown.Colours != null && _colourVisionVersion != UWColourVision.Version)
                Shown.DropColourHelpTables();

            if (Shown.Colours == null)
            {
                Shown.EnsureColours(data);
                _colourVisionVersion = UWColourVision.Version;
            }

            Shown.EnsureXfer(data);

            if (ShadeTable == null)
                ShadeTable = UWTextureFactory.ShadeTable(data, diagonalStretch);

            if (RotationTable == null)
                RotationTable = UWTextureFactory.RotationTable(data.GameData.Profile.Game);

            return Shown.Colours != null && ShadeTable != null && RotationTable != null;
        }

        /// <summary>
        /// The raw set, built when missing (for another data set anew), and handed to the shaders.
        /// True when the XFER lookups are there.
        /// </summary>
        public static bool EnsureRaw(DataImport data)
        {
            if (data == null)
                return false;

            if (s_rawData != data)
            {
                Raw.DestroyAll();
                s_rawData = data;
            }

            Raw.EnsureColours(data);
            Raw.EnsureLightEffect(data);
            Raw.EnsureXfer(data);

            if (Raw.Colours != null)
                UWShaderGlobals.SetTexture(Raw.ColoursId, Raw.Colours);

            if (Raw.LightEffect != null)
                UWShaderGlobals.SetTexture(Raw.LightEffectId, Raw.LightEffect);

            if (Raw.InverseLookup != null)
                UWShaderGlobals.SetTexture(Raw.InverseLookupId, Raw.InverseLookup);

            if (Raw.XferColours != null)
                UWShaderGlobals.SetTexture(Raw.XferColoursId, Raw.XferColours);

            return Raw.HasXfer;
        }

        // ------------------------------------------------- Hallucination feed

        private readonly UWHallucinationState _hallucination = new UWHallucinationState();

        /// <summary>The hallucination's colour table while its palette effect shows another palette,
        /// else null.</summary>
        public Texture2D HallucinationTable { get; private set; }

        private bool _hallucinationGlobalsSet;

        /// <summary>Which state of the colour help the hallucination's tables were built from.</summary>
        private int _hallucinationVision = -1;

        /// <summary>The colour table on screen now: the hallucination's, or the shown one.</summary>
        public Texture2D ShownColours => HallucinationTable != null ? HallucinationTable : Shown.Colours;

        /// <summary>The hallucination effect on screen now (UWHallucinationState), for the help
        /// window's hidden values - NoEffect while none runs.</summary>
        public int HallucinationEffect => _hallucination.Effect;

        /// <summary>The palette of the palette effect.</summary>
        public int HallucinationPalette => _hallucination.Palette;

        /// <summary>
        /// The hallucination's picture (UWHallucinationState): while its palette effect is on, the
        /// colours come from a table built from that palette instead of palette 0. Its globals are
        /// set only when its effect changes - once at the start as well, or a scene loaded after one
        /// with an effect would keep showing it.
        /// </summary>
        public void FollowHallucination(IUWRandom random, int hallucination, DataImport data, UWProgramRun scramblesFirstOf = null)
        {
            // THE COLOUR HELP IS BAKED INTO BOTH OF THE HALLUCINATION'S TABLES - the other palette's
            // colour table and the light table effect. Changed during a hallucination, they would keep
            // the old help until the scene was rebuilt, so both are built again at once, as the shown colour table is.
            bool visionChanged = _hallucinationVision != UWColourVision.Version;

            if (visionChanged)
            {
                _hallucinationVision = UWColourVision.Version;
                Shown.DropLightEffect();
            }

            if (_hallucination.Update(random, hallucination, scramblesFirstOf) || visionChanged)
            {
                if (HallucinationTable != null)
                {
                    UWShaderGlobals.Invalidate(HallucinationTable);
                    Object.Destroy(HallucinationTable);
                    HallucinationTable = null;
                }

                if (_hallucination.Effect == UWHallucinationState.PaletteEffect && _hallucination.Palette != 0 && data != null)
                    HallucinationTable = UWTextureFactory.ColourTable(data, _hallucination.Palette);

                ApplyHallucinationGlobals(data);
            }

            if (!_hallucinationGlobalsSet)
            {
                _hallucinationGlobalsSet = true;
                ApplyHallucinationGlobals(data);
            }
        }

        /// <summary>
        /// The two effects that act in the 3D view only (UWHallucinationState): the scrambled
        /// texture mapper - the masks for the 64 pixel walls and the 32 pixel floors and ceilings -
        /// and the light table that blackens nearly every index. Both are read by the palette
        /// shaders (UWDungeonPalette, UWPaletteLookup.hlsl) and by Remastered's (UWHallucination.hlsl,
        /// with the palette effect's row as well); the interface keeps its colours,
        /// as the original's does (it draws without the light table and the mapper).
        /// </summary>
        private void ApplyHallucinationGlobals(DataImport data)
        {
            int[] masks = _hallucination.ScrambleMasks;
            bool scramble = _hallucination.Effect == UWHallucinationState.ScrambleEffect;

            UWShaderGlobals.SetVector(UWShaderIds.Scramble, new Vector4(masks[4], masks[3], scramble ? 1f : 0f, 0f));

            if (data != null && data.GameData.Textures != null)
            {
                UWShaderGlobals.SetFloat(UWShaderIds.WallSlices,
                    data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL).Count);
                UWShaderGlobals.SetFloat(UWShaderIds.FloorSlices,
                    data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.FLOOR).Count);
            }

            if (data != null)
                Shown.EnsureLightEffect(data);

            if (Shown.LightEffect != null)
                UWShaderGlobals.SetTexture(Shown.LightEffectId, Shown.LightEffect);
            UWShaderGlobals.SetFloat(UWShaderIds.LightEffect,
                _hallucination.Effect == UWHallucinationState.LightTableEffect ? 1f : 0f);

            // Remastered's other palette: the row of the raw palettes its surfaces take their colours
            // from (UWHallucination.hlsl), 0 while the effect is off.
            UWShaderGlobals.SetFloat(UWShaderIds.HallucinationPalette,
                _hallucination.Effect == UWHallucinationState.PaletteEffect ? _hallucination.Palette : 0f);
        }

        // ------------------------------------------------- Night Vision

        private Texture2D _monochromeTable;

        private int _monochromePalette = -1;

        private int _monochromeVision = -1;

        /// <summary>The world's colour table from MONO.DAT, in the palette on screen (the
        /// hallucination may swap it) and with the colour help; built when first needed and again
        /// when either changes.</summary>
        public Texture2D GetMonochromeTable(DataImport data)
        {
            int palette = _hallucination.Effect == UWHallucinationState.PaletteEffect ? _hallucination.Palette : 0;

            if (_monochromeTable != null && _monochromePalette == palette && _monochromeVision == UWColourVision.Version)
                return _monochromeTable;

            if (_monochromeTable != null)
            {
                UWShaderGlobals.Invalidate(_monochromeTable);
                Object.Destroy(_monochromeTable);
            }

            _monochromeTable = data != null ? UWTextureFactory.ColourTable(data, palette, true) : null;
            _monochromePalette = palette;
            _monochromeVision = UWColourVision.Version;

            return _monochromeTable;
        }
    }
}
