using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE MATERIALS THE WORLD IS DRAWN WITH: the dungeon's (floor, ceiling and walls, with water and lava turning), the sprites',
    /// the decals' and the 3D models'. Made over the kept atlas and texture array (UWLevelArt) when a scene builds a world, the
    /// same for all its levels; the main menu has none. The viewer's ambient light and the textures' look reach them here at
    /// once. The scene's (UWSceneObjects.Materials).
    /// </summary>
    public sealed class UWLevelMaterials
    {
        /// <summary>The light mode of a shader's shadow pass (Material.SetShaderPassEnabled).</summary>
        public const string ShadowCasterPass = "ShadowCaster";

        private readonly UWSceneObjects _scene;

        public UWLevelMaterials(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>The object atlas they show, so that the palette renderer can get at its index
        /// version (see UWPaletteRenderPath). Null without a world.</summary>
        public UWObjectAtlas Atlas { get; private set; }

        /// <summary>The material of floor, ceiling and walls - for UWRemasterRenderPath as well, which
        /// uses it to switch the relief on and off.</summary>
        public Material Dungeon { get; private set; }

        /// <summary>The sprites'.</summary>
        public Material Billboard { get; private set; }

        /// <summary>Like Billboard, but with alpha blending - for sprites with
        /// translucent pixels (see UWTransparencyTables).</summary>
        public Material TranslucentBillboard { get; private set; }

        /// <summary>The pictures on walls.</summary>
        public Material Decal { get; private set; }

        /// <summary>The material of the solid-colour model faces. The palette renderer recognises
        /// them by it - they carry their index at the vertex and need their own shader
        /// (see UWPaletteRenderPath).</summary>
        public Material ModelSolid { get; private set; }

        /// <summary>The same for the solid-colour faces the original draws from one side only (UW3DModelLayering.FaceFronts):
        /// back faces culled. The palette renderer recognises it as well.</summary>
        public Material ModelSolidFront { get; private set; }

        /// <summary>The material of the portcullis - like that of the model faces, only with
        /// its back faces culled (see BuildObjectMaterials).</summary>
        public Material Portcullis { get; private set; }

        /// <summary>For a scene that builds a world, once its art is there (UWLevelArt.Build).</summary>
        public void Build()
        {
            Atlas = _scene.LevelArt.Atlas;
            Dungeon = UWLevelAssembler.CreateMaterial(_scene.LevelArt.TextureArray, "UW Dungeon");

            if (Dungeon != null)
            {
                UWTextureArrayBuilder.AttachSwatches(Dungeon, _scene.Data);
                Dungeon.SetFloat(UWShaderIds.AmbientFloor, AmbientFloor);
                Dungeon.SetFloat(UWShaderIds.PointLightCap, _scene.Tuning != null ? _scene.Tuning.PointLightCap : 1f);
            }

            StartTextureAnimation();

            if (Atlas != null)
                BuildObjectMaterials();
        }

        private void BuildObjectMaterials()
        {
            float ambient = AmbientFloor;
            float pointLightCap = _scene.Tuning != null ? _scene.Tuning.ObjectPointLightCap : 0.6f;

            Shader billboardShader = Shader.Find("UW/Billboard");
            Shader decalShader = Shader.Find("UW/Decal");

            if (billboardShader == null || decalShader == null)
            {
                Debug.LogError("UW object shaders not found.");
                return;
            }

            Billboard = new Material(billboardShader);

            // Item sprites are not covered by their own tile either - a thrown item does not vanish
            // into the wall in the original (see UWOwnTile).
            UWOwnTile.Enable(Billboard);
            UWOwnTile.SetGlobals();
            Billboard.name = "UW Objects";
            Billboard.mainTexture = Atlas.Atlas;
            Billboard.SetFloat(UWShaderIds.AmbientFloor, ambient);
            Billboard.SetFloat(UWShaderIds.PointLightCap, pointLightCap);

            // Translucent sprites (mist, ghosts - see UWTransparencyTables) use
            // the same shader, only with a different blend state: alpha blending instead of a hard
            // cutoff, no depth writing, and drawn in the transparent queue, so that the
            // wall behind is already there. The cutoff stays just above zero, so that fully
            // transparent pixels are still discarded.
            TranslucentBillboard = new Material(billboardShader);
            TranslucentBillboard.name = "UW Objects (translucent)";
            TranslucentBillboard.mainTexture = Atlas.Atlas;
            TranslucentBillboard.SetFloat(UWShaderIds.AmbientFloor, ambient);
            TranslucentBillboard.SetFloat(UWShaderIds.PointLightCap, pointLightCap);
            TranslucentBillboard.SetFloat(UWShaderIds.Cutoff, 0.01f);
            TranslucentBillboard.SetFloat(UWShaderIds.SrcBlend, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            TranslucentBillboard.SetFloat(UWShaderIds.DstBlend, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            TranslucentBillboard.SetFloat(UWShaderIds.ZWrite, 0f);
            TranslucentBillboard.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            // THE OWN TILE DOES NOT COVER THEM EITHER: the solid sprites and every
            // creature, ghosts included, have the rule - so do the translucent ITEMS (the
            // mist, the smoke), otherwise a cloud beside a wall would lose the part that reaches into it.
            // Without depth writing the depth the rule gives still decides the depth test.
            UWOwnTile.Enable(TranslucentBillboard);

            // The solid-colour faces of the 3D models. In the colour path a copy of the
            // decal material, only under its own name - the separation is only needed
            // in the palette renderer, where these faces have their own shader
            // (UW/ModelPalette).
            //
            // UW/DECAL AND NOT UW/BILLBOARD. The billboard shader turns towards the camera in the vertex stage
            // and reads no vertex colour; set on it the models would rotate
            // like sprites and turn white, because the solid-colour faces carry their colour exactly there.
            // These faces always go through the
            // decal material - see UWObjectSpawner.Resolve, where billboard is false for
            // 3D models.
            ModelSolid = new Material(decalShader);
            ModelSolid.name = "UW Model Faces";
            ModelSolid.mainTexture = Atlas.Atlas;
            ModelSolid.SetFloat(UWShaderIds.AmbientFloor, ambient);
            ModelSolid.SetFloat(UWShaderIds.PointLightCap, pointLightCap);

            // A model's own tile does not hide it (UWOwnTile, e.g. the shrine) - only
            // on this material, not on the portcullis or any decal.
            UWOwnTile.Enable(ModelSolid);

            // The portcullis. So far like the model faces; it only has its own
            // material because a question is still open there.
            //
            // BACK FACES ARE CULLED, unlike everything else on this shader.
            // A bar consists of two opposing faces; drawn double-sided one always sees
            // both, and the one facing away lies next to it as a second edge.
            // With culling exactly one remains per view direction.
            //
            // STILL OPEN is a finer observation: in the original, for ONE of the
            // bar colours one sees the face turned away instead of the one facing the viewer, so its winding there
            // is reversed. That cannot be handled in the material, because it affects all faces
            // equally - for that the triangles of exactly this colour would have to be flipped.
            // CullMode.Front would reproduce the coarse version, in case the whole grid
            // is affected after all.
            Portcullis = new Material(decalShader);
            Portcullis.name = "UW Portcullis";
            Portcullis.mainTexture = Atlas.Atlas;
            Portcullis.SetFloat(UWShaderIds.AmbientFloor, ambient);
            Portcullis.SetFloat(UWShaderIds.PointLightCap, pointLightCap);
            Portcullis.SetFloat(UWShaderIds.Cull, (float)UnityEngine.Rendering.CullMode.Back);

            Decal = new Material(decalShader);
            Decal.name = "UW Decal";

            // A picture on a wall casts no shadow; the model faces, the door leaves and the portcullis do (UW/Decal's
            // ShadowCaster pass; the copies of this material for model faces and doors switch it on again, UWObjectSpawner).
            Decal.SetShaderPassEnabled(ShadowCasterPass, false);
            Decal.mainTexture = Atlas.Atlas;
            Decal.SetFloat(UWShaderIds.AmbientFloor, ambient);
            Decal.SetFloat(UWShaderIds.PointLightCap, pointLightCap);

            // THE PALETTE INDEX FOR REMASTERED (UWHallucination.hlsl): the hallucination's pictures and
            // the ghosts' tables need it there too - from the index atlas for sprites and decals, from
            // the vertex for the model faces and the portcullis. The palette path swaps these
            // materials and sets its own.
            foreach (Material material in new[] { Billboard, TranslucentBillboard, Decal })
                material.SetTexture(UWShaderIds.IndexTex, Atlas.IndexAtlas != null ? Atlas.IndexAtlas : Texture2D.blackTexture);

            ModelSolid.SetFloat(UWShaderIds.VertexIndex, 1f);
            Portcullis.SetFloat(UWShaderIds.VertexIndex, 1f);

            // THE FACES SEEN FROM ONE SIDE (the bridges of the second game's Void): a model face lying in
            // the plane of its back-face test is drawn by the original only from the side the test shows (UW3DModelLayering.
            // FaceFronts); the spawner winds it towards that side and puts it on this copy, which culls its back.
            ModelSolidFront = new Material(ModelSolid);
            ModelSolidFront.name = "UW Model Faces (front only)";
            ModelSolidFront.SetFloat(UWShaderIds.Cull, (float)UnityEngine.Rendering.CullMode.Back);
        }

        // ------------------------------------------------- The player's settings at once

        /// <summary>The sprites' filter (UWShaderIds.SpriteFilter) while Remastered draws: at once, with no rebuild - the shaders
        /// blend the atlases' texels themselves.</summary>
        public float SpriteFilter => _scene.Graphics.Mode == UWGraphicsDetail.ModeEnum.Remastered
            ? (float)UWTextureLook.Filter(_scene.Settings.TextureLook) : 0f;

        /// <summary>The textures' look at once: with another xBR the shared colour array built anew at the
        /// chosen size, handed to the dungeon material, and water and lava's rotation set up again for it, the old array freed;
        /// with the same, only its filter. The sprites' filter follows in the render path's tick, their xBR at the next load.</summary>
        public void ApplyTextureLook()
        {
            if (_scene.Data == null || Dungeon == null)
                return;

            Texture2DArray old = _scene.LevelArt.TextureArray;

            if (!_scene.LevelArt.RenewLook())
                return;

            Dungeon.SetTexture(UWShaderIds.TexArray, _scene.LevelArt.TextureArray);
            StartTextureAnimation();

            if (old != null && old != _scene.LevelArt.TextureArray)
                Object.Destroy(old);
        }

        /// <summary>The materials' base brightness anew, after the viewer's ambient light changed
        /// (UWLighting).</summary>
        public void RefreshAmbientFloor()
        {
            foreach (Material material in new[] { Dungeon, Billboard, TranslucentBillboard, ModelSolid, ModelSolidFront, Portcullis, Decal })
            {
                if (material != null)
                    material.SetFloat(UWShaderIds.AmbientFloor, AmbientFloor);
            }
        }

        private float AmbientFloor =>
            (_scene.Tuning != null ? _scene.Tuning.AmbientFloor : 0.08f) * Mathf.Max(0f, _scene.Settings.AmbientLight);

        /// <summary>
        /// Starts the palette rotation for lava and water (see UWAnimatedTextures). Runs
        /// once, as soon as the texture array exists - the texture set applies to all levels.
        /// </summary>
        private void StartTextureAnimation()
        {
            Texture2DArray textures = _scene.LevelArt.TextureArray;

            if (textures == null)
                return;

            List<UWTextureArrayBuilder.AnimatedSlice> slices = _scene.LevelArt.AnimatedSlices();

            if (slices.Count == 0)
                return;

            GameObject host = _scene.LevelObject;
            UWAnimatedTextures animator = host.GetComponent<UWAnimatedTextures>();

            if (animator == null)
                animator = _scene.Add<UWAnimatedTextures>(host);

            animator.Initialise(textures, slices, _scene.Tuning != null ? _scene.Tuning.PaletteRotationStepsPerSecond : 4f);
        }
    }
}
