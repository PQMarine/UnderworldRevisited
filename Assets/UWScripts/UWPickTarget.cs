using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// ONE BODY OF THE POINTER'S PICK, as the engine side shows it to the core (cleanup plan 2, phase D2 step W10e,
/// 2026-12-03). The core's picker (UWPicker) runs its ray against bodies of its own (UWPickBody: a box or triangles,
/// a pose, what the body stands for); this component sits beside everything that can be met - the level's chunks, a
/// sprite, a model, a wall thing, a door's leaf and frame - and keeps that body current: where it stands, its shape,
/// and what its UWEntityInfo says. It also answers what the core asks only after the ray has met the body: a model's
/// drawn faces and a sprite's picture, pixel by pixel as the billboard shader draws it.
///
/// THE SHAPE IS SET BY WHOEVER MAKES THE THING (W10f, 2026-12-03): a box (SetBox) or a mesh's triangles (SetMesh),
/// whether one walks through it (WalkedThrough) and whether it is met at all (Met; a thing in flight is not). Until
/// then the shape was read from an engine collider beside this component, once a frame; the colliders are gone, and
/// with them the last use of the engine's physics. Where the thing stands is still the transform's word.
/// </summary>
public sealed class UWPickTarget : MonoBehaviour, IUWPickDrawn
{
    private static readonly List<UWPickTarget> msLive = new List<UWPickTarget>();

    private static int msNextSequence;

    /// <summary>Counts every coming and going, so the picker knows when its list is stale.</summary>
    public static int Revision { get; private set; }

    public static IReadOnlyList<UWPickTarget> Live => msLive;

    public readonly UWPickBody Body = new UWPickBody();

    private bool mbResolved;

    // ------------------------------------------------- the shape, set by the thing's maker

    private bool mbBox;

    private Vector3 mOBoxCentre;

    private Vector3 mOBoxSize;

    private Mesh mOShapeMesh;

    /// <summary>The mesh the body's triangles were last read from.</summary>
    private Mesh mOBodyMesh;

    /// <summary>The pointer's ray meets the body. Off for a thing in flight and for an effect, which are looked
    /// through.</summary>
    public bool Met = true;

    /// <summary>One walks through it (a thing lying on the floor, a writing on the wall): the ray still meets it.</summary>
    public bool WalkedThrough;

    public bool IsBox => mbBox;

    public bool HasShape => mbBox || mOShapeMesh != null;

    /// <summary>The box in the object's own space; meaningful while IsBox.</summary>
    public Vector3 BoxCentre => mOBoxCentre;

    public Vector3 BoxSize => mOBoxSize;

    public Mesh ShapeMesh => mOShapeMesh;

    public void SetBox(Vector3 pOCentre, Vector3 pOSize)
    {
        mbBox = true;
        mOBoxCentre = pOCentre;
        mOBoxSize = pOSize;
        mOShapeMesh = null;
    }

    /// <summary>The triangles of pOMesh, met from their front.</summary>
    public void SetMesh(Mesh pOMesh)
    {
        mbBox = false;
        mOShapeMesh = pOMesh;
    }

    /// <summary>
    /// The box round the shape along the world's axes, as it stands now - where a blow's flash is put and what a
    /// creature's eye height is read from. A zero box at the object's place for a target without a shape.
    /// </summary>
    public Bounds WorldBounds
    {
        get
        {
            // Not through fResolve: this may be asked before the thing's entity is in place.
            Transform lOAt = transform;
            Vector3 lOCentre;
            Vector3 lOHalf;

            if (mbBox)
            {
                lOCentre = mOBoxCentre;
                lOHalf = mOBoxSize * 0.5f;
            }
            else if (mOShapeMesh != null)
            {
                Bounds lOOwn = mOShapeMesh.bounds;

                lOCentre = lOOwn.center;
                lOHalf = lOOwn.extents;
            }
            else
                return new Bounds(lOAt.position, Vector3.zero);

            Matrix4x4 lOMatrix = lOAt.localToWorldMatrix;
            float lfX = Mathf.Abs(lOHalf.x);
            float lfY = Mathf.Abs(lOHalf.y);
            float lfZ = Mathf.Abs(lOHalf.z);

            return new Bounds(lOMatrix.MultiplyPoint3x4(lOCentre), 2f * new Vector3(
                (Mathf.Abs(lOMatrix.m00) * lfX) + (Mathf.Abs(lOMatrix.m01) * lfY) + (Mathf.Abs(lOMatrix.m02) * lfZ),
                (Mathf.Abs(lOMatrix.m10) * lfX) + (Mathf.Abs(lOMatrix.m11) * lfY) + (Mathf.Abs(lOMatrix.m12) * lfZ),
                (Mathf.Abs(lOMatrix.m20) * lfX) + (Mathf.Abs(lOMatrix.m21) * lfY) + (Mathf.Abs(lOMatrix.m22) * lfZ)));
        }
    }

    /// <summary>
    /// The shaped pick target of a thing: on its object or the first below it (a force field's box is a child of
    /// its panel). Null when it has none.
    /// </summary>
    public static UWPickTarget ShapeOf(Component pOThing)
    {
        if (pOThing == null)
            return null;

        UWPickTarget lOFirst = pOThing.GetComponentInChildren<UWPickTarget>();

        if (lOFirst == null || lOFirst.HasShape)
            return lOFirst;

        foreach (UWPickTarget lOTarget in pOThing.GetComponentsInChildren<UWPickTarget>())
        {
            if (lOTarget.HasShape)
                return lOTarget;
        }

        return null;
    }

    private UWEntityInfo mOEntity;

    private UWEntityInfo mOOwn;

    private MeshFilter mOFilter;

    private MeshRenderer mORenderer;

    private UWCritterAnimator mOPicture;

    private Mesh mOModelMesh;

    private UWPickMesh mOModel;

    private Transform mOTransform;

    /// <summary>The pose and the shape the body was last set for: pose, box and ball are set anew only when one of them
    /// changed, in any digit.</summary>
    private Matrix4x4 mOSettledMatrix;

    private Vector3 mOSettledCentre;

    private Vector3 mOSettledSize;

    private UWPickMesh mOSettledMesh;

    private bool mbSettled;

    /// <summary>The thing the body stands for: the UWEntityInfo on it or above it; null for the level's faces.</summary>
    public UWEntityInfo Entity
    {
        get
        {
            fResolve();

            return mOEntity;
        }
    }

    /// <summary>The level chunk on the same object, for the tile of a met triangle; null else.</summary>
    public UnderworldRevisited.Build.UWLevelChunk Chunk { get; private set; }

    /// <summary>The pick target on pOObject, made when it has none; its shape is the caller's to set.</summary>
    public static UWPickTarget Attach(GameObject pOObject)
    {
        UWPickTarget lOTarget = pOObject.GetComponent<UWPickTarget>();

        return lOTarget != null ? lOTarget : pOObject.AddComponent<UWPickTarget>();
    }

    public static UWPickTarget AttachBox(GameObject pOObject, Vector3 pOCentre, Vector3 pOSize)
    {
        UWPickTarget lOTarget = Attach(pOObject);

        lOTarget.SetBox(pOCentre, pOSize);

        return lOTarget;
    }

    public static UWPickTarget AttachMesh(GameObject pOObject, Mesh pOMesh)
    {
        UWPickTarget lOTarget = Attach(pOObject);

        lOTarget.SetMesh(pOMesh);

        return lOTarget;
    }

    private void Awake()
    {
        Body.Owner = this;
        Body.Drawn = this;
        Body.Sequence = msNextSequence++;
    }

    private void OnEnable()
    {
        msLive.Add(this);
        Revision++;
    }

    private void OnDisable()
    {
        msLive.Remove(this);
        Revision++;
    }

    /// <summary>The components round the body, looked up once: they are all in place when the first ray is cast.</summary>
    private void fResolve()
    {
        if (mbResolved)
            return;

        mbResolved = true;
        mOTransform = transform;
        mOEntity = GetComponentInParent<UWEntityInfo>();
        mOOwn = GetComponent<UWEntityInfo>();
        mOFilter = GetComponent<MeshFilter>();
        mORenderer = GetComponent<MeshRenderer>();
        mOPicture = GetComponent<UWCritterAnimator>();
        Chunk = GetComponent<UnderworldRevisited.Build.UWLevelChunk>();
    }

    /// <summary>
    /// Brings the core's body up to date, once a frame for every body: the shape and the switches are this component's
    /// own, the thing's facts its entity's, and of the engine only the transform is asked - the pose, the box and the
    /// ball round the shape are set anew only when the object or its shape changed.
    /// </summary>
    public void Refresh()
    {
        fResolve();

        bool lbBox = mbBox;
        bool lbTrigger = WalkedThrough;

        Body.Enabled = Met;
        Body.WalkedThrough = lbTrigger;

        if (lbBox)
            Body.Mesh = null;
        else if ((object)mOShapeMesh != null)
        {
            if (mOShapeMesh != mOBodyMesh || Body.Mesh == null)
            {
                mOBodyMesh = mOShapeMesh;
                Body.Mesh = fToPickMesh(mOShapeMesh);
            }

            if (Body.Mesh == null)
                Body.Enabled = false;
        }
        else
            Body.Enabled = false;

        bool lbEntity = mOEntity != null;
        bool lbOwn = mOOwn != null;
        UWObject lOObject = lbEntity ? mOEntity.ObjectData : null;

        Body.HasEntity = lbEntity;
        Body.HasObject = lOObject != null;
        Body.ObjectId = lOObject != null ? lOObject.ID : 0;
        Body.IsDoor = lbEntity && mOEntity.IsDoor;
        Body.CanBePickedUp = lbEntity && mOEntity.CanBePickedUp;
        Body.EntityIsModel = lbEntity && mOEntity.IsModel;

        // A model is aimed at by its drawn faces; the arrows and bolts on the floor, which are taken, keep their
        // widened box to be taken by.
        Body.ByModelShape = lbBox && lbOwn && mOOwn.IsModel && !(lbTrigger && mOOwn.CanBePickedUp);

        Body.ByPictureAlone = (object)mOPicture != null && mOPicture != null && mOPicture.isActiveAndEnabled && mOPicture.IsShown && lbOwn
            && mOOwn.ObjectData != null && UWObjectIds.IsCreature(mOOwn.ObjectData.ID);

        // A body that is not met needs no pose; when it is switched on again the pose is compared as ever.
        if (!Body.Enabled)
            return;

        Matrix4x4 lOMatrix = mOTransform.localToWorldMatrix;
        Vector3 lOCentre = lbBox ? mOBoxCentre : default(Vector3);
        Vector3 lOSize = lbBox ? mOBoxSize : default(Vector3);

        if (mbSettled && fSamePose(ref lOMatrix, ref mOSettledMatrix) && fSame(lOCentre, mOSettledCentre) && fSame(lOSize, mOSettledSize)
            && ReferenceEquals(Body.Mesh, mOSettledMesh))
            return;

        mbSettled = true;
        mOSettledMatrix = lOMatrix;
        mOSettledCentre = lOCentre;
        mOSettledSize = lOSize;
        mOSettledMesh = Body.Mesh;

        Body.Pose = fToPose(ref lOMatrix);
        Body.BoxCentre = new UWVector3(lOCentre.x, lOCentre.y, lOCentre.z);
        Body.BoxSize = new UWVector3(lOSize.x, lOSize.y, lOSize.z);

        // The ball round the shape as it stands now, for the picker's first look.
        Body.SettleBound();
    }

    private static UWPickPose fToPose(ref Matrix4x4 pOMatrix)
    {
        return new UWPickPose
        {
            Origin = new UWVector3(pOMatrix.m03, pOMatrix.m13, pOMatrix.m23),
            Right = new UWVector3(pOMatrix.m00, pOMatrix.m10, pOMatrix.m20),
            Up = new UWVector3(pOMatrix.m01, pOMatrix.m11, pOMatrix.m21),
            Forward = new UWVector3(pOMatrix.m02, pOMatrix.m12, pOMatrix.m22)
        };
    }

    /// <summary>The twelve numbers a pose is made of, digit for digit (the engine's own == on a matrix or a vector
    /// allows a small difference, which would leave a body a hair beside where it stands).</summary>
    private static bool fSamePose(ref Matrix4x4 pOOne, ref Matrix4x4 pOOther)
    {
        return pOOne.m03 == pOOther.m03 && pOOne.m13 == pOOther.m13 && pOOne.m23 == pOOther.m23
            && pOOne.m00 == pOOther.m00 && pOOne.m10 == pOOther.m10 && pOOne.m20 == pOOther.m20
            && pOOne.m01 == pOOther.m01 && pOOne.m11 == pOOther.m11 && pOOne.m21 == pOOther.m21
            && pOOne.m02 == pOOther.m02 && pOOne.m12 == pOOther.m12 && pOOne.m22 == pOOther.m22;
    }

    private static bool fSame(Vector3 pOOne, Vector3 pOOther)
    {
        return pOOne.x == pOOther.x && pOOne.y == pOOther.y && pOOne.z == pOOther.z;
    }

    private static bool fSame(UWVector3 pOOne, UWVector3 pOOther)
    {
        return pOOne.X == pOOther.X && pOOne.Y == pOOther.Y && pOOne.Z == pOOther.Z;
    }

    /// <summary>
    /// FOR THE SMOKE RUN: the body's pose, box and ball are what a full reading gives at this moment - what Refresh
    /// keeps from an earlier frame is not stale. To be asked right after a reading.
    /// </summary>
    internal bool IsCurrent()
    {
        fResolve();

        if (!Body.Enabled)
            return true;

        Matrix4x4 lOMatrix = mOTransform.localToWorldMatrix;
        UWPickPose lOPose = fToPose(ref lOMatrix);

        if (!fSame(lOPose.Origin, Body.Pose.Origin) || !fSame(lOPose.Right, Body.Pose.Right) || !fSame(lOPose.Up, Body.Pose.Up)
            || !fSame(lOPose.Forward, Body.Pose.Forward))
            return false;

        if (mbBox)
        {
            Vector3 lOCentre = mOBoxCentre;
            Vector3 lOSize = mOBoxSize;

            if (!fSame(new UWVector3(lOCentre.x, lOCentre.y, lOCentre.z), Body.BoxCentre) || !fSame(new UWVector3(lOSize.x, lOSize.y, lOSize.z), Body.BoxSize))
                return false;
        }

        UWVector3 lOBallAt = Body.BoundCentre;
        float lfBall = Body.BoundRadius;

        Body.SettleBound();

        return fSame(lOBallAt, Body.BoundCentre) && lfBall == Body.BoundRadius;
    }

    private static UWPickMesh fToPickMesh(Mesh pOMesh)
    {
        if (pOMesh == null || !pOMesh.isReadable)
            return null;

        Vector3[] laVertices = pOMesh.vertices;
        List<UWVector3> lOCorners = new List<UWVector3>(laVertices.Length);

        foreach (Vector3 lOVertex in laVertices)
            lOCorners.Add(new UWVector3(lOVertex.x, lOVertex.y, lOVertex.z));

        List<int> liTriangles = new List<int>();

        for (int liSub = 0; liSub < pOMesh.subMeshCount; liSub++)
            liTriangles.AddRange(pOMesh.GetTriangles(liSub));

        return new UWPickMesh(lOCorners, liTriangles);
    }

    // ------------------------------------------------- IUWPickDrawn: asked after the ray has met the body

    /// <summary>The faces a model is drawn with: its mesh filter's mesh, every submesh.</summary>
    public UWPickMesh PickModel
    {
        get
        {
            Mesh lOMesh = mOFilter != null ? mOFilter.sharedMesh : null;

            if (lOMesh == null)
                return null;

            if (lOMesh != mOModelMesh || mOModel == null)
            {
                mOModelMesh = lOMesh;
                mOModel = fToPickMesh(lOMesh);
            }

            return mOModel;
        }
    }

    private Material mOAskedMaterial;

    private Texture2D mOAskedTexture;

    private Mesh mOAskedMesh;

    private Vector2 mOUvLow;

    private float mfUvRight;

    private float mfUvTop;

    public bool TryGetPictureBounds(out float pfMinX, out float pfMaxX, out float pfMinY, out float pfMaxY)
    {
        pfMinX = 0f;
        pfMaxX = 0f;
        pfMinY = 0f;
        pfMaxY = 0f;
        mOAskedMaterial = null;
        mOAskedTexture = null;
        mOAskedMesh = null;

        if (mOOwn == null || mOOwn.IsModel || mOFilter == null || mOFilter.sharedMesh == null || mORenderer == null
            || mORenderer.sharedMaterial == null)
            return false;

        Material lOMaterial = mORenderer.sharedMaterial;
        string lsShader = lOMaterial.shader != null ? lOMaterial.shader.name : string.Empty;

        if (lsShader != "UW/Billboard" && lsShader != "UW/BillboardPalette")
            return false;

        Texture2D lOTexture = lOMaterial.HasProperty(UWShaderIds.MainTex) ? lOMaterial.mainTexture as Texture2D : null;

        if (lOTexture == null && lOMaterial.HasProperty(UWShaderIds.IndexTex))
            lOTexture = lOMaterial.GetTexture(UWShaderIds.IndexTex) as Texture2D;

        Mesh lOMesh = mOFilter.sharedMesh;

        if (lOTexture == null || !lOTexture.isReadable || !lOMesh.isReadable || lOMesh.vertexCount < 4)
            return false;

        Bounds lOBounds = lOMesh.bounds;

        pfMinX = lOBounds.min.x;
        pfMaxX = lOBounds.max.x;
        pfMinY = lOBounds.min.y;
        pfMaxY = lOBounds.max.y;
        mOAskedMaterial = lOMaterial;
        mOAskedTexture = lOTexture;
        mOAskedMesh = lOMesh;

        return true;
    }

    public bool TryGetPictureQuad(out float pfLeft, out float pfBottom, out float pfWidth, out float pfHeight)
    {
        pfLeft = 0f;
        pfBottom = 0f;
        pfWidth = 0f;
        pfHeight = 0f;

        if (mOAskedMesh == null)
            return false;

        // The quad of UWObjectSpawner.fGetQuad and UWCritterAnimator.fBuildMesh: 0 bottom left, 1 bottom right, 3 top left.
        Vector3[] laVertices = mOAskedMesh.vertices;
        Vector2[] laUvs = mOAskedMesh.uv;

        if (laUvs == null || laUvs.Length < 4)
            return false;

        pfLeft = laVertices[0].x;
        pfBottom = laVertices[0].y;
        pfWidth = laVertices[1].x - laVertices[0].x;
        pfHeight = laVertices[3].y - laVertices[0].y;
        mOUvLow = laUvs[0];
        mfUvRight = laUvs[1].x;
        mfUvTop = laUvs[3].y;

        return true;
    }

    public bool IsPictureOpaque(float pfAcross, float pfUp)
    {
        if (mOAskedTexture == null || mOAskedMaterial == null)
            return false;

        float lfU = Mathf.Lerp(mOUvLow.x, mfUvRight, pfAcross);
        float lfV = Mathf.Lerp(mOUvLow.y, mfUvTop, pfUp);
        int liPixelX = Mathf.Clamp(Mathf.FloorToInt(lfU * mOAskedTexture.width), 0, mOAskedTexture.width - 1);
        int liPixelY = Mathf.Clamp(Mathf.FloorToInt(lfV * mOAskedTexture.height), 0, mOAskedTexture.height - 1);
        float lfCutoff = mOAskedMaterial.HasProperty(UWShaderIds.Cutoff) ? mOAskedMaterial.GetFloat(UWShaderIds.Cutoff) : 0.5f;

        return mOAskedTexture.GetPixel(liPixelX, liPixelY).a >= lfCutoff;
    }
}
