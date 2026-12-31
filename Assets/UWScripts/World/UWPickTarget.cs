using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// ONE BODY OF THE POINTER'S PICK, as the engine side shows it to the core. The core's picker (UWPicker) runs its ray
    /// against bodies of its own (UWPickBody: a box or triangles,
    /// a pose, what the body stands for); this component sits beside everything that can be met - the level's chunks, a
    /// sprite, a model, a wall thing, a door's leaf and frame - and keeps that body current: where it stands, its shape,
    /// and what its UWEntityInfo says. It also answers what the core asks only after the ray has met the body: a model's
    /// drawn faces and a sprite's picture, pixel by pixel as the billboard shader draws it.
    ///
    /// THE SHAPE IS SET BY WHOEVER MAKES THE THING: a box (SetBox) or a mesh's triangles (SetMesh),
    /// whether one walks through it (WalkedThrough) and whether it is met at all (Met; a thing in flight is not). No
    /// engine collider is read; where the thing stands is the transform's word.
    /// </summary>
    public sealed class UWPickTarget : MonoBehaviour, IUWPickDrawn
    {
        private static readonly List<UWPickTarget> s_live = new List<UWPickTarget>();

        private static int s_nextSequence;

        /// <summary>Counts every coming and going, so the picker knows when its list is stale.</summary>
        public static int Revision { get; private set; }

        public static IReadOnlyList<UWPickTarget> Live => s_live;

        public readonly UWPickBody Body = new UWPickBody();

        private bool _resolved;

        // ------------------------------------------------- the shape, set by the thing's maker

        private bool _box;

        private Vector3 _boxCentre;

        private Vector3 _boxSize;

        private Mesh _shapeMesh;

        /// <summary>The mesh the body's triangles were last read from.</summary>
        private Mesh _bodyMesh;

        /// <summary>The pointer's ray meets the body. Off for a thing in flight and for an effect, which are looked
        /// through.</summary>
        public bool Met = true;

        /// <summary>One walks through it (a thing lying on the floor, a writing on the wall): the ray still meets it.</summary>
        public bool WalkedThrough;

        public bool IsBox => _box;

        public bool HasShape => _box || _shapeMesh != null;

        /// <summary>The box in the object's own space; meaningful while IsBox.</summary>
        public Vector3 BoxCentre => _boxCentre;

        public Vector3 BoxSize => _boxSize;

        public Mesh ShapeMesh => _shapeMesh;

        public void SetBox(Vector3 centre, Vector3 size)
        {
            _box = true;
            _boxCentre = centre;
            _boxSize = size;
            _shapeMesh = null;
        }

        /// <summary>The triangles of mesh, met from their front.</summary>
        public void SetMesh(Mesh mesh)
        {
            _box = false;
            _shapeMesh = mesh;
        }

        /// <summary>
        /// The box round the shape along the world's axes, as it stands now - where a blow's flash is put and what a
        /// creature's eye height is read from. A zero box at the object's place for a target without a shape.
        /// </summary>
        public Bounds WorldBounds
        {
            get
            {
                // Not through Resolve: this may be asked before the thing's entity is in place.
                Transform at = transform;
                Vector3 centre;
                Vector3 half;

                if (_box)
                {
                    centre = _boxCentre;
                    half = _boxSize * 0.5f;
                }
                else if (_shapeMesh != null)
                {
                    Bounds own = _shapeMesh.bounds;

                    centre = own.center;
                    half = own.extents;
                }
                else
                    return new Bounds(at.position, Vector3.zero);

                Matrix4x4 matrix = at.localToWorldMatrix;
                float x = Mathf.Abs(half.x);
                float y = Mathf.Abs(half.y);
                float z = Mathf.Abs(half.z);

                return new Bounds(matrix.MultiplyPoint3x4(centre), 2f * new Vector3(
                    (Mathf.Abs(matrix.m00) * x) + (Mathf.Abs(matrix.m01) * y) + (Mathf.Abs(matrix.m02) * z),
                    (Mathf.Abs(matrix.m10) * x) + (Mathf.Abs(matrix.m11) * y) + (Mathf.Abs(matrix.m12) * z),
                    (Mathf.Abs(matrix.m20) * x) + (Mathf.Abs(matrix.m21) * y) + (Mathf.Abs(matrix.m22) * z)));
            }
        }

        /// <summary>
        /// The shaped pick target of a thing: on its object or the first below it (a force field's box is a child of
        /// its panel). Null when it has none.
        /// </summary>
        public static UWPickTarget ShapeOf(Component thing)
        {
            if (thing == null)
                return null;

            UWPickTarget first = thing.GetComponentInChildren<UWPickTarget>();

            if (first == null || first.HasShape)
                return first;

            foreach (UWPickTarget target in thing.GetComponentsInChildren<UWPickTarget>())
            {
                if (target.HasShape)
                    return target;
            }

            return null;
        }

        private UWEntityInfo _entity;

        private UWEntityInfo _own;

        private MeshFilter _filter;

        private MeshRenderer _renderer;

        private UWCritterAnimator _picture;

        private Mesh _modelMesh;

        private UWPickMesh _model;

        private Transform _transform;

        /// <summary>The pose and the shape the body was last set for: pose, box and ball are set anew only when one of them
        /// changed, in any digit.</summary>
        private Matrix4x4 _settledMatrix;

        private Vector3 _settledCentre;

        private Vector3 _settledSize;

        private UWPickMesh _settledMesh;

        private bool _settled;

        /// <summary>The thing the body stands for: the UWEntityInfo on it or above it; null for the level's faces.</summary>
        public UWEntityInfo Entity
        {
            get
            {
                Resolve();

                return _entity;
            }
        }

        /// <summary>The level chunk on the same object, for the tile of a met triangle; null else.</summary>
        public UWLevelChunk Chunk { get; private set; }

        /// <summary>The pick target on host, made when it has none; its shape is the caller's to set.</summary>
        public static UWPickTarget Attach(GameObject host)
        {
            UWPickTarget target = host.GetComponent<UWPickTarget>();

            return target != null ? target : host.AddComponent<UWPickTarget>();
        }

        public static UWPickTarget AttachBox(GameObject host, Vector3 centre, Vector3 size)
        {
            UWPickTarget target = Attach(host);

            target.SetBox(centre, size);

            return target;
        }

        public static UWPickTarget AttachMesh(GameObject host, Mesh mesh)
        {
            UWPickTarget target = Attach(host);

            target.SetMesh(mesh);

            return target;
        }

        private void Awake()
        {
            Body.Owner = this;
            Body.Drawn = this;
            Body.Sequence = s_nextSequence++;
        }

        private void OnEnable()
        {
            s_live.Add(this);
            Revision++;
        }

        private void OnDisable()
        {
            s_live.Remove(this);
            Revision++;
        }

        /// <summary>The components round the body, looked up once: they are all in place when the first ray is cast.</summary>
        private void Resolve()
        {
            if (_resolved)
                return;

            _resolved = true;
            _transform = transform;
            _entity = GetComponentInParent<UWEntityInfo>();
            _own = GetComponent<UWEntityInfo>();
            _filter = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();
            _picture = GetComponent<UWCritterAnimator>();
            Chunk = GetComponent<UWLevelChunk>();
        }

        /// <summary>
        /// Brings the core's body up to date, once a frame for every body: the shape and the switches are this component's
        /// own, the thing's facts its entity's, and of the engine only the transform is asked - the pose, the box and the
        /// ball round the shape are set anew only when the object or its shape changed.
        /// </summary>
        public void Refresh()
        {
            Resolve();

            bool box = _box;
            bool trigger = WalkedThrough;

            Body.Enabled = Met;
            Body.WalkedThrough = trigger;

            if (box)
                Body.Mesh = null;
            else if ((object)_shapeMesh != null)
            {
                if (_shapeMesh != _bodyMesh || Body.Mesh == null)
                {
                    _bodyMesh = _shapeMesh;
                    Body.Mesh = ToPickMesh(_shapeMesh);
                }

                if (Body.Mesh == null)
                    Body.Enabled = false;
            }
            else
                Body.Enabled = false;

            bool entity = _entity != null;
            bool own = _own != null;
            UWObject obj = entity ? _entity.ObjectData : null;

            Body.HasEntity = entity;
            Body.HasObject = obj != null;
            Body.ObjectId = obj != null ? obj.ID : 0;
            Body.IsDoor = entity && _entity.IsDoor;
            Body.CanBePickedUp = entity && _entity.CanBePickedUp;
            Body.EntityIsModel = entity && _entity.IsModel;

            // A model is aimed at by its drawn faces; the arrows and bolts on the floor, which are taken, keep their
            // widened box to be taken by.
            Body.ByModelShape = box && own && _own.IsModel && !(trigger && _own.CanBePickedUp);

            Body.ByPictureAlone = (object)_picture != null && _picture != null && _picture.isActiveAndEnabled && _picture.IsShown && own
                && _own.ObjectData != null && UWObjectIds.IsCreature(_own.ObjectData.ID);

            // A body that is not met needs no pose; when it is switched on again the pose is compared as ever.
            if (!Body.Enabled)
                return;

            Matrix4x4 matrix = _transform.localToWorldMatrix;
            Vector3 centre = box ? _boxCentre : default(Vector3);
            Vector3 size = box ? _boxSize : default(Vector3);

            if (_settled && SamePose(ref matrix, ref _settledMatrix) && Same(centre, _settledCentre) && Same(size, _settledSize)
                && ReferenceEquals(Body.Mesh, _settledMesh))
                return;

            _settled = true;
            _settledMatrix = matrix;
            _settledCentre = centre;
            _settledSize = size;
            _settledMesh = Body.Mesh;

            Body.Pose = ToPose(ref matrix);
            Body.BoxCentre = new UWVector3(centre.x, centre.y, centre.z);
            Body.BoxSize = new UWVector3(size.x, size.y, size.z);

            // The ball round the shape as it stands now, for the picker's first look.
            Body.SettleBound();
        }

        private static UWPickPose ToPose(ref Matrix4x4 matrix)
        {
            return new UWPickPose
            {
                Origin = new UWVector3(matrix.m03, matrix.m13, matrix.m23),
                Right = new UWVector3(matrix.m00, matrix.m10, matrix.m20),
                Up = new UWVector3(matrix.m01, matrix.m11, matrix.m21),
                Forward = new UWVector3(matrix.m02, matrix.m12, matrix.m22)
            };
        }

        /// <summary>The twelve numbers a pose is made of, digit for digit (the engine's own == on a matrix or a vector
        /// allows a small difference, which would leave a body a hair beside where it stands).</summary>
        private static bool SamePose(ref Matrix4x4 one, ref Matrix4x4 other)
        {
            return one.m03 == other.m03 && one.m13 == other.m13 && one.m23 == other.m23
                && one.m00 == other.m00 && one.m10 == other.m10 && one.m20 == other.m20
                && one.m01 == other.m01 && one.m11 == other.m11 && one.m21 == other.m21
                && one.m02 == other.m02 && one.m12 == other.m12 && one.m22 == other.m22;
        }

        private static bool Same(Vector3 one, Vector3 other)
        {
            return one.x == other.x && one.y == other.y && one.z == other.z;
        }

        private static bool Same(UWVector3 one, UWVector3 other)
        {
            return one.X == other.X && one.Y == other.Y && one.Z == other.Z;
        }

        /// <summary>
        /// FOR THE SMOKE RUN: the body's pose, box and ball are what a full reading gives at this moment - what Refresh
        /// keeps from an earlier frame is not stale. To be asked right after a reading.
        /// </summary>
        internal bool IsCurrent()
        {
            Resolve();

            if (!Body.Enabled)
                return true;

            Matrix4x4 matrix = _transform.localToWorldMatrix;
            UWPickPose pose = ToPose(ref matrix);

            if (!Same(pose.Origin, Body.Pose.Origin) || !Same(pose.Right, Body.Pose.Right) || !Same(pose.Up, Body.Pose.Up)
                || !Same(pose.Forward, Body.Pose.Forward))
                return false;

            if (_box)
            {
                Vector3 centre = _boxCentre;
                Vector3 size = _boxSize;

                if (!Same(new UWVector3(centre.x, centre.y, centre.z), Body.BoxCentre) || !Same(new UWVector3(size.x, size.y, size.z), Body.BoxSize))
                    return false;
            }

            UWVector3 ballAt = Body.BoundCentre;
            float ball = Body.BoundRadius;

            Body.SettleBound();

            return Same(ballAt, Body.BoundCentre) && ball == Body.BoundRadius;
        }

        private static UWPickMesh ToPickMesh(Mesh mesh)
        {
            if (mesh == null || !mesh.isReadable)
                return null;

            Vector3[] vertices = mesh.vertices;
            List<UWVector3> corners = new List<UWVector3>(vertices.Length);

            foreach (Vector3 vertex in vertices)
                corners.Add(new UWVector3(vertex.x, vertex.y, vertex.z));

            List<int> triangles = new List<int>();

            for (int sub = 0; sub < mesh.subMeshCount; sub++)
                triangles.AddRange(mesh.GetTriangles(sub));

            return new UWPickMesh(corners, triangles);
        }

        // ------------------------------------------------- IUWPickDrawn: asked after the ray has met the body

        /// <summary>The faces a model is drawn with: its mesh filter's mesh, every submesh.</summary>
        public UWPickMesh PickModel
        {
            get
            {
                Mesh mesh = _filter != null ? _filter.sharedMesh : null;

                if (mesh == null)
                    return null;

                if (mesh != _modelMesh || _model == null)
                {
                    _modelMesh = mesh;
                    _model = ToPickMesh(mesh);
                }

                return _model;
            }
        }

        private Material _askedMaterial;

        private Texture2D _askedTexture;

        private Mesh _askedMesh;

        private Vector2 _uvLow;

        private float _uvRight;

        private float _uvTop;

        public bool TryGetPictureBounds(out float minX, out float maxX, out float minY, out float maxY)
        {
            minX = 0f;
            maxX = 0f;
            minY = 0f;
            maxY = 0f;
            _askedMaterial = null;
            _askedTexture = null;
            _askedMesh = null;

            if (_own == null || _own.IsModel || _filter == null || _filter.sharedMesh == null || _renderer == null
                || _renderer.sharedMaterial == null)
                return false;

            Material material = _renderer.sharedMaterial;
            string shader = material.shader != null ? material.shader.name : string.Empty;

            if (shader != "UW/Billboard" && shader != "UW/BillboardPalette")
                return false;

            Texture2D texture = material.HasProperty(UWShaderIds.MainTex) ? material.mainTexture as Texture2D : null;

            if (texture == null && material.HasProperty(UWShaderIds.IndexTex))
                texture = material.GetTexture(UWShaderIds.IndexTex) as Texture2D;

            Mesh mesh = _filter.sharedMesh;

            if (texture == null || !texture.isReadable || !mesh.isReadable || mesh.vertexCount < 4)
                return false;

            Bounds bounds = mesh.bounds;

            minX = bounds.min.x;
            maxX = bounds.max.x;
            minY = bounds.min.y;
            maxY = bounds.max.y;
            _askedMaterial = material;
            _askedTexture = texture;
            _askedMesh = mesh;

            return true;
        }

        public bool TryGetPictureQuad(out float left, out float bottom, out float width, out float height)
        {
            left = 0f;
            bottom = 0f;
            width = 0f;
            height = 0f;

            if (_askedMesh == null)
                return false;

            // The quad of UWObjectSpawner.GetQuad and UWCritterAnimator.BuildMesh: 0 bottom left, 1 bottom right, 3 top left.
            Vector3[] vertices = _askedMesh.vertices;
            Vector2[] uvs = _askedMesh.uv;

            if (uvs == null || uvs.Length < 4)
                return false;

            left = vertices[0].x;
            bottom = vertices[0].y;
            width = vertices[1].x - vertices[0].x;
            height = vertices[3].y - vertices[0].y;
            _uvLow = uvs[0];
            _uvRight = uvs[1].x;
            _uvTop = uvs[3].y;

            return true;
        }

        public bool IsPictureOpaque(float across, float up)
        {
            if (_askedTexture == null || _askedMaterial == null)
                return false;

            float u = Mathf.Lerp(_uvLow.x, _uvRight, across);
            float v = Mathf.Lerp(_uvLow.y, _uvTop, up);
            int pixelX = Mathf.Clamp(Mathf.FloorToInt(u * _askedTexture.width), 0, _askedTexture.width - 1);
            int pixelY = Mathf.Clamp(Mathf.FloorToInt(v * _askedTexture.height), 0, _askedTexture.height - 1);
            float cutoff = _askedMaterial.HasProperty(UWShaderIds.Cutoff) ? _askedMaterial.GetFloat(UWShaderIds.Cutoff) : 0.5f;

            return _askedTexture.GetPixel(pixelX, pixelY).a >= cutoff;
        }
    }
}
