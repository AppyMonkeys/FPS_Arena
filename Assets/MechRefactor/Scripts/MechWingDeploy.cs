using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pops the mech's wings out (scaling up from their base) when the jetpack starts, and folds them back in when it stops.
///
/// The wings have no bone of their own: they are skinned to the head, neck, spine, hips and legs, so neither scaling a
/// bone nor scaling their transform can grow them on their own. At startup this component therefore turns each wing
/// into a rigid copy: it bakes the skinned wing's current shape, attaches it to the nearest spine bone under a pivot
/// placed on the wing's base (its edge nearest that bone), and hides the skinned original. Scaling the pivot then
/// grows the wing out of its base. The copy follows the body rigidly instead of bending with the head and legs.
/// </summary>
public class MechWingDeploy : MonoBehaviour
{
    [Header("Wings")]
    [Tooltip("Names of the wing mesh objects inside the model.")]
    [SerializeField] private string[] _wingObjectNames =
        { "polySurface50", "polySurface84", "polySurface85", "Wing01_Final:polySurface1" };
    [Tooltip("Bones a wing may attach to; each wing uses the one closest to its base.")]
    [SerializeField] private string[] _attachBoneNames =
        { "mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2" };
    [Tooltip("The base is the average of the wing's points within this fraction of the wing's size from its point " +
             "nearest the attach bone (its inner edge, rather than a single corner).")]
    [Range(0.01f, 0.5f)]
    [SerializeField] private float _baseEdgeTolerance = 0.12f;

    [Header("Trigger")]
    [Tooltip("Deploys while this says the mech is flying. Leave empty to drive it only through SetDeployed.")]
    [SerializeField] private MechPositionAndVelocity _mechPositionAndVelocity;

    [Header("Animation")]
    [Tooltip("Wing scale when folded in. 0 hides them completely.")]
    [Range(0f, 1f)]
    [SerializeField] private float _foldedScale = 0f;
    [SerializeField] private float _deployDuration = 0.35f;
    [SerializeField] private PrimeTween.Ease _deployEase = PrimeTween.Ease.OutBack;
    [SerializeField] private float _foldDuration = 0.25f;
    [SerializeField] private PrimeTween.Ease _foldEase = PrimeTween.Ease.InBack;

    private class Wing
    {
        public SkinnedMeshRenderer Source;
        public Transform Pivot;
        public MeshRenderer Renderer;
        public Mesh Mesh;
        public Vector3 DeployedScale;
    }

    private readonly List<Wing> _wings = new List<Wing>();
    private bool _isDeployed;

    public bool IsDeployed => _isDeployed;

    private void Awake()
    {
        BuildRigidWings();
        _isDeployed = false;
        foreach (Wing __wing in _wings)
        {
            __wing.Pivot.localScale = __wing.DeployedScale * _foldedScale;
            __wing.Renderer.enabled = _foldedScale > 0f;
        }
    }

    private void Update()
    {
        if (_mechPositionAndVelocity != null)
        {
            SetDeployed(_mechPositionAndVelocity.isFlying);
        }
    }

    private void OnDestroy()
    {
        foreach (Wing __wing in _wings)
        {
            PrimeTween.Tween.StopAll(onTarget: __wing.Pivot);
            if (__wing.Mesh != null)
            {
                Destroy(__wing.Mesh);
            }
        }
    }

    /// <summary>Pops the wings out (true) or folds them in (false).</summary>
    public void SetDeployed(bool __deployed)
    {
        if (__deployed == _isDeployed)
        {
            return;
        }
        _isDeployed = __deployed;

        foreach (Wing __wing in _wings)
        {
            PrimeTween.Tween.StopAll(onTarget: __wing.Pivot);
            Vector3 __target = __wing.DeployedScale * (__deployed ? 1f : _foldedScale);
            if (__deployed)
            {
                __wing.Renderer.enabled = true;
                PrimeTween.Tween.Scale(__wing.Pivot, __target, _deployDuration, _deployEase);
            }
            else
            {
                Wing __folding = __wing;
                PrimeTween.Tween.Scale(__wing.Pivot, __target, _foldDuration, _foldEase)
                    .OnComplete(() => __folding.Renderer.enabled = _foldedScale > 0f);
            }
        }
    }

    #region Building the rigid wings

    private void BuildRigidWings()
    {
        Dictionary<string, Transform> __byName = new Dictionary<string, Transform>();
        foreach (Transform __t in GetComponentsInChildren<Transform>(true))
        {
            __byName.TryAdd(__t.name, __t);
        }

        List<Transform> __attachBones = new List<Transform>();
        foreach (string __boneName in _attachBoneNames)
        {
            if (__byName.TryGetValue(__boneName, out Transform __bone))
            {
                __attachBones.Add(__bone);
            }
        }
        if (__attachBones.Count == 0)
        {
            Debug.LogWarning($"{name}: none of the wing attach bones were found; wings left as they are.", this);
            return;
        }

        foreach (string __wingName in _wingObjectNames)
        {
            if (!__byName.TryGetValue(__wingName, out Transform __wingTransform) ||
                !__wingTransform.TryGetComponent(out SkinnedMeshRenderer __source))
            {
                Debug.LogWarning($"{name}: wing '{__wingName}' not found or not a skinned mesh; skipped.", this);
                continue;
            }
            _wings.Add(MakeRigidWing(__source, __attachBones));
        }
    }

    private Wing MakeRigidWing(SkinnedMeshRenderer __source, List<Transform> __attachBones)
    {
        // The wing's shape right now, in world space. With useScale, BakeMesh compensates for the renderer's scale:
        // the result is meant to sit on a MeshFilter with the renderer's own transform, so its full localToWorld
        // (scale included) turns it into world space. The model carries a large import scale, so leaving the scale
        // out puts the wing far away and far too big.
        Mesh __baked = new Mesh();
        __source.BakeMesh(__baked, true);
        Matrix4x4 __rendererToWorld = __source.transform.localToWorldMatrix;
        Matrix4x4 __rendererNormalsToWorld = __rendererToWorld.inverse.transpose;
        Vector3[] __vertices = __baked.vertices;
        Vector3[] __normals = __baked.normals;
        for (int i = 0; i < __vertices.Length; i++)
        {
            __vertices[i] = __rendererToWorld.MultiplyPoint3x4(__vertices[i]);
        }
        for (int i = 0; i < __normals.Length; i++)
        {
            __normals[i] = __rendererNormalsToWorld.MultiplyVector(__normals[i]).normalized;
        }
        WarnIfOutsideRenderer(__source, __vertices);

        Transform __bone = ClosestBone(__vertices, __attachBones, out int __nearestVertex);
        Vector3 __base = FindBase(__vertices, __bone.position, __nearestVertex);

        // Pivot on the base, child of the bone, with no scale of its own in world space (bones may carry the FBX's
        // unit scale), so the wing scales evenly around the base.
        Transform __pivot = new GameObject($"{__source.name}_WingPivot").transform;
        __pivot.SetParent(__bone, false);
        __pivot.SetPositionAndRotation(__base, __bone.rotation);
        Vector3 __boneScale = __bone.lossyScale;
        __pivot.localScale = new Vector3(1f / __boneScale.x, 1f / __boneScale.y, 1f / __boneScale.z);

        // Wing geometry in the pivot's space.
        Matrix4x4 __worldToPivot = __pivot.worldToLocalMatrix;
        for (int i = 0; i < __vertices.Length; i++)
        {
            __vertices[i] = __worldToPivot.MultiplyPoint3x4(__vertices[i]);
        }
        for (int i = 0; i < __normals.Length; i++)
        {
            __normals[i] = __worldToPivot.MultiplyVector(__normals[i]).normalized;
        }
        __baked.vertices = __vertices;
        __baked.normals = __normals;
        __baked.RecalculateBounds();
        __baked.RecalculateTangents();
        __baked.name = $"{__source.name}_Rigid";

        GameObject __visual = new GameObject($"{__source.name}_Rigid");
        __visual.layer = __source.gameObject.layer;
        __visual.transform.SetParent(__pivot, false);
        __visual.AddComponent<MeshFilter>().sharedMesh = __baked;
        MeshRenderer __renderer = __visual.AddComponent<MeshRenderer>();
        __renderer.sharedMaterials = __source.sharedMaterials;
        __renderer.shadowCastingMode = __source.shadowCastingMode;
        __renderer.receiveShadows = __source.receiveShadows;

        __source.enabled = false;
        return new Wing
        {
            Source = __source,
            Pivot = __pivot,
            Renderer = __renderer,
            Mesh = __baked,
            DeployedScale = __pivot.localScale,
        };
    }

    /// <summary>
    /// Sanity check: the baked wing should sit where the skinned wing is drawn. Logs a warning if its centre lands
    /// outside the renderer's own world bounds (padded), which would mean the conversion to world space is off.
    /// </summary>
    private void WarnIfOutsideRenderer(SkinnedMeshRenderer __source, Vector3[] __vertices)
    {
        if (__vertices.Length == 0)
        {
            return;
        }
        Bounds __baked = new Bounds(__vertices[0], Vector3.zero);
        foreach (Vector3 __v in __vertices)
        {
            __baked.Encapsulate(__v);
        }
        Bounds __drawn = __source.bounds;
        __drawn.Expand(__drawn.size.magnitude);
        if (!__drawn.Contains(__baked.center))
        {
            Debug.LogWarning($"{name}: wing '{__source.name}' baked at {__baked.center} (size {__baked.size}), but it " +
                             $"is drawn around {__source.bounds.center} (size {__source.bounds.size}).", this);
        }
    }

    /// <summary>The attach bone nearest to the wing, and the wing vertex nearest to it.</summary>
    private static Transform ClosestBone(Vector3[] __vertices, List<Transform> __bones, out int __nearestVertex)
    {
        Transform __best = __bones[0];
        float __bestDistance = float.MaxValue;
        __nearestVertex = 0;
        foreach (Transform __bone in __bones)
        {
            for (int i = 0; i < __vertices.Length; i++)
            {
                float __distance = (__vertices[i] - __bone.position).sqrMagnitude;
                if (__distance < __bestDistance)
                {
                    __bestDistance = __distance;
                    __best = __bone;
                    __nearestVertex = i;
                }
            }
        }
        return __best;
    }

    /// <summary>Average of the vertices about as close to the bone as the nearest one: the wing's inner edge.</summary>
    private Vector3 FindBase(Vector3[] __vertices, Vector3 __bonePosition, int __nearestVertex)
    {
        Bounds __bounds = new Bounds(__vertices[0], Vector3.zero);
        foreach (Vector3 __v in __vertices)
        {
            __bounds.Encapsulate(__v);
        }
        float __tolerance = __bounds.size.magnitude * _baseEdgeTolerance;
        float __nearest = Vector3.Distance(__vertices[__nearestVertex], __bonePosition);

        Vector3 __sum = Vector3.zero;
        int __count = 0;
        foreach (Vector3 __v in __vertices)
        {
            if (Vector3.Distance(__v, __bonePosition) <= __nearest + __tolerance)
            {
                __sum += __v;
                __count++;
            }
        }
        return __count > 0 ? __sum / __count : __vertices[__nearestVertex];
    }

    #endregion

    private void OnValidate()
    {
        _deployDuration = Mathf.Max(0f, _deployDuration);
        _foldDuration = Mathf.Max(0f, _foldDuration);
    }
}
