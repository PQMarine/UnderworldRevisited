using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.Rendering;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE MARKS OF THE LAID RUNES OF WARDING on the floor (UWWardMark says which and what they look like), a child of the
    /// level's picture. Shown in the modern scheme while the player's switch is on (UWUserSettings.ShowWardRunes), in both render
    /// paths alike. A mark is no object's picture: it is not registered, not picked and has no collider.
    ///
    /// A mark comes with the rune (UWWorldEdit.ObjectPlaced) or with the level's build, and goes when the rune is no longer in
    /// its square's list: the clean-up after a rune went off takes it out of the list without an event.
    /// </summary>
    public sealed class UWWardRuneMarks
    {
        private const string ShaderName = "UW/WardMark";

        /// <summary>Above the floor, so the mark does not fight with it over depth.</summary>
        private const float Lift = 0.3f;

        private const float FadeStartTiles = 5f;

        private const float FadeEndTiles = 9f;

        private static readonly Color s_colour = new Color(0.16f, 0.29f, 0.52f);

        private readonly UWSceneObjects _scene;

        private readonly List<Mark> _marks = new List<Mark>();

        private GameObject _root;

        private UWWorldEdit _edit;

        private Material _material;

        private Texture2D _picture;

        /// <summary>One rune's mark.</summary>
        private sealed class Mark
        {
            public UWObject Rune;

            public UWTile Tile;

            public GameObject Node;

            public Mesh Mesh;
        }

        public UWWardRuneMarks(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>How many runes are marked, and whether the marks are shown.</summary>
        public int Count => _marks.Count;

        public bool IsShown => _root != null && _root.activeInHierarchy;

        private bool IsWanted => _scene.UiScheme.Policy.WardRunesMarked && _scene.Settings.ShowWardRunes;

        /// <summary>A level is drawn: its runes, and those laid from now on. The marks of the level before went with its
        /// node.</summary>
        public void Follow(UWWorldEdit edit, Transform levelRoot)
        {
            Leave();

            _root = new GameObject("Ward runes");
            _root.transform.SetParent(levelRoot, false);
            _edit = edit;
            _edit.ObjectPlaced += OnPlaced;

            MarkAll();
            Tick();
        }

        /// <summary>The floor changed under them (a lever, a terrain trap): every mark anew.</summary>
        public void FloorChanged()
        {
            Clear();
            MarkAll();
        }

        /// <summary>Every frame: the marks of runes that are gone go, and the scheme and the switch count at once.</summary>
        public void Tick()
        {
            for (int at = _marks.Count - 1; at >= 0; at--)
            {
                if (_marks[at].Tile.ObjectsInTile.Contains(_marks[at].Rune))
                    continue;

                Destroy(_marks[at]);
                _marks.RemoveAt(at);
            }

            if (_root != null && _root.activeSelf != IsWanted)
                _root.SetActive(IsWanted);
        }

        /// <summary>The scene goes.</summary>
        public void Dispose()
        {
            Leave();

            if (_material != null)
                Object.Destroy(_material);

            if (_picture != null)
                Object.Destroy(_picture);
        }

        private void Leave()
        {
            if (_edit != null)
                _edit.ObjectPlaced -= OnPlaced;

            _edit = null;
            Clear();

            if (_root != null)
                Object.Destroy(_root);

            _root = null;
        }

        private void Clear()
        {
            foreach (Mark mark in _marks)
                Destroy(mark);

            _marks.Clear();
        }

        private static void Destroy(Mark mark)
        {
            if (mark.Node != null)
                Object.Destroy(mark.Node);

            Object.Destroy(mark.Mesh);
        }

        private void MarkAll()
        {
            if (_edit == null || _edit.Level == null)
                return;

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile tile = _edit.Level.GetTile(x, y);

                    if (tile == null || tile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (UWWardMark.IsLaidRune(obj))
                            Add(obj, tile, x, y);
                    }
                }
            }
        }

        private void OnPlaced(UWObject obj, int tileX, int tileY)
        {
            if (UWWardMark.IsLaidRune(obj))
                Add(obj, _edit.Level.GetTile(tileX, tileY), tileX, tileY);
        }

        private void Add(UWObject rune, UWTile tile, int tileX, int tileY)
        {
            // A rune cast into a wall lies in the wall's list, where nobody sees or meets it.
            if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid || !EnsureMaterial())
                return;

            Mark mark = new Mark { Rune = rune, Tile = tile, Mesh = MakeMesh(tile, tileX, tileY), Node = new GameObject("Ward rune") };

            mark.Node.transform.SetParent(_root.transform, false);
            mark.Node.AddComponent<MeshFilter>().sharedMesh = mark.Mesh;

            MeshRenderer renderer = mark.Node.AddComponent<MeshRenderer>();

            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _marks.Add(mark);
        }

        /// <summary>The quad on the square's floor, a slope's included: each corner on the floor beneath it.</summary>
        private static Mesh MakeMesh(UWTile tile, int tileX, int tileY)
        {
            float half = UWWorldScale.TileHalfSize * UWWardMark.PartOfTile;
            float middleX = UWUnits.TileCentreToWorldAxis(tileX);
            float middleZ = UWUnits.TileCentreToWorldAxis(tileY);
            Mesh mesh = new Mesh { name = "Ward rune" };

            Vector3 Corner(float x, float z)
            {
                return new Vector3(x, UWTileQueries.FloorHeightAt(tile, x, z, tileX, tileY) + Lift, z);
            }

            mesh.vertices = new[]
            {
                Corner(middleX - half, middleZ - half), Corner(middleX + half, middleZ - half),
                Corner(middleX + half, middleZ + half), Corner(middleX - half, middleZ + half)
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();

            return mesh;
        }

        private bool EnsureMaterial()
        {
            if (_material != null)
                return true;

            Shader shader = Shader.Find(ShaderName);

            if (shader == null)
            {
                Debug.LogError("Shader " + ShaderName + " not found - no marks for the laid runes.");

                return false;
            }

            _picture = new Texture2D(UWWardMark.Size, UWWardMark.Size, TextureFormat.R8, false, true)
            {
                name = "Ward rune", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            _picture.SetPixelData(UWWardMark.Picture(), 0);
            _picture.Apply(false, true);

            _material = new Material(shader) { name = "Ward rune", mainTexture = _picture };
            _material.SetColor(UWShaderIds.MarkColour, s_colour);
            _material.SetFloat(UWShaderIds.FadeStart, FadeStartTiles * UWWorldScale.TileSize);
            _material.SetFloat(UWShaderIds.FadeEnd, FadeEndTiles * UWWorldScale.TileSize);

            return true;
        }
    }
}
