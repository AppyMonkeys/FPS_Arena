using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Makes a tilted copy of an animation clip: the root bone's rotation is turned by <see cref="_tiltDegrees"/> around
/// the model's X axis (the same rotation as setting the Armature transform's X rotation that much further), on every
/// key. The root bone's position curves are copied untouched, so the body pivots around the root bone (hips) and
/// nothing is displaced. The source clip (e.g. inside the FBX) is not changed; the copy is saved as a .anim and can
/// replace the source in an Animator Controller.
/// Run it again with another angle to overwrite the copy in place (its references stay valid).
/// </summary>
public class TiltAnimationWizard : ScriptableWizard
{
    private const string DefaultModelPath = "Assets/MechRefactor/Art/Robot_Mixamo_Animations_JumpSplit.fbx";
    private const string DefaultControllerPath = "Assets/MechRefactor/AnimationControllers/MechAnimationController.controller";

    [Tooltip("Clip to copy (e.g. Robot_Flying inside the model FBX).")]
    [SerializeField] private AnimationClip _sourceClip;
    [Tooltip("Model the clip plays on; used to read the root bone's parent orientation.")]
    [SerializeField] private GameObject _model;
    [Tooltip("Path of the bone to tilt, relative to the model root.")]
    [SerializeField] private string _rootBonePath = "Armature/mixamorig:Hips";
    [Tooltip("Tilt around the model's X axis, in degrees (negative leans forward, like the Armature at -30).")]
    [SerializeField] private float _tiltDegrees = -30f;
    [Tooltip("Where to save the tilted clip.")]
    [SerializeField] private string _outputPath = "Assets/MechRefactor/Art/Animations/Robot_Flying_Tilted.anim";
    [Tooltip("Replace the source clip with the tilted one wherever this controller uses it (states and blend trees).")]
    [SerializeField] private AnimatorController _controllerToUpdate;

    [MenuItem("Tools/Mech Refactor/Create Tilted Animation Clip")]
    private static void Open()
    {
        TiltAnimationWizard __wizard = DisplayWizard<TiltAnimationWizard>("Tilt Animation Clip", "Create");
        __wizard._model = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultModelPath);
        foreach (Object __asset in AssetDatabase.LoadAllAssetsAtPath(DefaultModelPath))
        {
            if (__asset is AnimationClip __clip && __clip.name == "Robot_Flying")
            {
                __wizard._sourceClip = __clip;
            }
        }
        __wizard._controllerToUpdate = AssetDatabase.LoadAssetAtPath<AnimatorController>(DefaultControllerPath);
        __wizard.OnWizardUpdate();
    }

    private void OnWizardUpdate()
    {
        isValid = _sourceClip != null && _model != null && !string.IsNullOrEmpty(_outputPath) &&
                  _outputPath.EndsWith(".anim");
        errorString = isValid ? "" : "Pick a source clip and model, and an output path ending in .anim.";
        helpString = "Copies the clip with the root bone tilted around the model's X axis. The root bone stays " +
                     "where it is; only its rotation changes.";
    }

    private void OnWizardCreate()
    {
        Transform __bone = _model.transform.Find(_rootBonePath);
        if (__bone == null)
        {
            Debug.LogError($"Tilt: bone '{_rootBonePath}' not found under {_model.name}.");
            return;
        }

        // The tilt is around the model's X axis, but the bone's curves are in its parent's (the Armature's) space:
        // convert with the parent's rotation in the model, P. Bone rotation q becomes P^-1 * tilt * P * q, which is
        // exactly what rotating the Armature by the tilt would do to the bone, without moving the Armature.
        Quaternion __parent = RotationInModel(__bone.parent, _model.transform);
        Quaternion __tilt = Quaternion.AngleAxis(_tiltDegrees, Vector3.right);
        Quaternion __delta = Quaternion.Inverse(__parent) * __tilt * __parent;

        AnimationClip __clip = LoadOrCreateClip(_outputPath);
        __clip.frameRate = _sourceClip.frameRate;

        EditorCurveBinding[] __rotationBindings = new EditorCurveBinding[4];
        AnimationCurve[] __rotationCurves = new AnimationCurve[4];
        int __copied = 0;
        foreach (EditorCurveBinding __binding in AnimationUtility.GetCurveBindings(_sourceClip))
        {
            // Root motion curves are generated from the import settings; the copied settings regenerate them.
            if (__binding.type == typeof(Animator) &&
                (__binding.propertyName.StartsWith("Motion") || __binding.propertyName.StartsWith("Root")))
            {
                continue;
            }

            AnimationCurve __curve = AnimationUtility.GetEditorCurve(_sourceClip, __binding);
            int __component = __binding.path == _rootBonePath && __binding.type == typeof(Transform)
                ? RotationComponent(__binding.propertyName)
                : -1;
            if (__component >= 0)
            {
                __rotationBindings[__component] = __binding;
                __rotationCurves[__component] = __curve;
                continue;
            }

            AnimationUtility.SetEditorCurve(__clip, __binding, __curve);
            __copied++;
        }

        if (System.Array.Exists(__rotationCurves, __c => __c == null))
        {
            Debug.LogError($"Tilt: '{_sourceClip.name}' has no complete quaternion rotation curves for " +
                           $"'{_rootBonePath}'. Nothing was tilted.");
            return;
        }

        WriteTiltedRotation(__clip, __rotationBindings, __rotationCurves, __delta);

        // Same loop, bake-into-pose and root settings as the source, so it plays exactly like it did.
        AnimationUtility.SetAnimationClipSettings(__clip, AnimationUtility.GetAnimationClipSettings(_sourceClip));
        AnimationUtility.SetAnimationEvents(__clip, AnimationUtility.GetAnimationEvents(_sourceClip));
        EditorUtility.SetDirty(__clip);

        int __replaced = _controllerToUpdate != null ? ReplaceInController(_controllerToUpdate, _sourceClip, __clip) : 0;
        AssetDatabase.SaveAssets();

        Debug.Log($"Tilt: saved {_outputPath} ({__copied + 4} curves, '{_rootBonePath}' tilted {_tiltDegrees}° " +
                  $"around the model's X axis). Replaced in {__replaced} place(s) in " +
                  $"{(_controllerToUpdate != null ? _controllerToUpdate.name : "no controller")}.", __clip);
        EditorGUIUtility.PingObject(__clip);
    }

    /// <summary>Rotates every key of the bone's quaternion curves by the delta (applied before the bone's own rotation).</summary>
    private static void WriteTiltedRotation(AnimationClip __clip, EditorCurveBinding[] __bindings, AnimationCurve[] __curves,
        Quaternion __delta)
    {
        // Every time any of the four curves has a key (imported clips usually have one per frame).
        SortedSet<float> __times = new SortedSet<float>();
        foreach (AnimationCurve __curve in __curves)
        {
            foreach (Keyframe __key in __curve.keys)
            {
                __times.Add(__key.time);
            }
        }

        List<Keyframe>[] __keys = { new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>() };
        Quaternion __previous = Quaternion.identity;
        bool __first = true;
        foreach (float __time in __times)
        {
            Quaternion __rotation = new Quaternion(__curves[0].Evaluate(__time), __curves[1].Evaluate(__time),
                __curves[2].Evaluate(__time), __curves[3].Evaluate(__time));
            __rotation = Normalize(__rotation);
            Quaternion __tilted = __delta * __rotation;

            // q and -q are the same rotation; keep neighbours on the same side so curves don't flip between keys.
            if (!__first && Quaternion.Dot(__previous, __tilted) < 0f)
            {
                __tilted = new Quaternion(-__tilted.x, -__tilted.y, -__tilted.z, -__tilted.w);
            }
            __previous = __tilted;
            __first = false;

            __keys[0].Add(new Keyframe(__time, __tilted.x));
            __keys[1].Add(new Keyframe(__time, __tilted.y));
            __keys[2].Add(new Keyframe(__time, __tilted.z));
            __keys[3].Add(new Keyframe(__time, __tilted.w));
        }

        for (int i = 0; i < 4; i++)
        {
            AnimationCurve __curve = new AnimationCurve(__keys[i].ToArray());
            for (int k = 0; k < __curve.length; k++)
            {
                AnimationUtility.SetKeyLeftTangentMode(__curve, k, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(__curve, k, AnimationUtility.TangentMode.ClampedAuto);
            }
            __curve.preWrapMode = __curves[i].preWrapMode;
            __curve.postWrapMode = __curves[i].postWrapMode;
            AnimationUtility.SetEditorCurve(__clip, __bindings[i], __curve);
        }
    }

    internal static int ReplaceInController(AnimatorController __controller, AnimationClip __from, AnimationClip __to)
    {
        int __count = 0;
        foreach (AnimatorControllerLayer __layer in __controller.layers)
        {
            __count += ReplaceInStateMachine(__layer.stateMachine, __from, __to);
        }
        if (__count > 0)
        {
            EditorUtility.SetDirty(__controller);
        }
        return __count;
    }

    private static int ReplaceInStateMachine(AnimatorStateMachine __machine, AnimationClip __from, AnimationClip __to)
    {
        int __count = 0;
        foreach (ChildAnimatorState __child in __machine.states)
        {
            if (__child.state.motion == __from)
            {
                __child.state.motion = __to;
                EditorUtility.SetDirty(__child.state);
                __count++;
            }
            else if (__child.state.motion is BlendTree __tree)
            {
                __count += ReplaceInBlendTree(__tree, __from, __to);
            }
        }
        foreach (ChildAnimatorStateMachine __sub in __machine.stateMachines)
        {
            __count += ReplaceInStateMachine(__sub.stateMachine, __from, __to);
        }
        return __count;
    }

    private static int ReplaceInBlendTree(BlendTree __tree, AnimationClip __from, AnimationClip __to)
    {
        int __count = 0;
        ChildMotion[] __children = __tree.children;
        for (int i = 0; i < __children.Length; i++)
        {
            if (__children[i].motion == __from)
            {
                __children[i].motion = __to;
                __count++;
            }
            else if (__children[i].motion is BlendTree __subTree)
            {
                __count += ReplaceInBlendTree(__subTree, __from, __to);
            }
        }
        if (__count > 0)
        {
            __tree.children = __children;
            EditorUtility.SetDirty(__tree);
        }
        return __count;
    }

    internal static AnimationClip LoadOrCreateClip(string __path)
    {
        AnimationClip __clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(__path);
        if (__clip != null)
        {
            __clip.ClearCurves(); // keep the asset (and everything referencing it), replace its contents
            return __clip;
        }

        string __folder = System.IO.Path.GetDirectoryName(__path).Replace('\\', '/');
        EnsureFolder(__folder);
        __clip = new AnimationClip();
        AssetDatabase.CreateAsset(__clip, __path);
        return __clip;
    }

    /// <summary>Rotation of <paramref name="__transform"/> relative to <paramref name="__root"/>.</summary>
    private static Quaternion RotationInModel(Transform __transform, Transform __root)
    {
        Quaternion __rotation = Quaternion.identity;
        for (Transform __t = __transform; __t != null && __t != __root; __t = __t.parent)
        {
            __rotation = __t.localRotation * __rotation;
        }
        return __rotation;
    }

    private static int RotationComponent(string __propertyName)
    {
        switch (__propertyName)
        {
            case "m_LocalRotation.x": return 0;
            case "m_LocalRotation.y": return 1;
            case "m_LocalRotation.z": return 2;
            case "m_LocalRotation.w": return 3;
            default: return -1;
        }
    }

    private static Quaternion Normalize(Quaternion __q)
    {
        float __length = Mathf.Sqrt(__q.x * __q.x + __q.y * __q.y + __q.z * __q.z + __q.w * __q.w);
        return __length > 0.000001f
            ? new Quaternion(__q.x / __length, __q.y / __length, __q.z / __length, __q.w / __length)
            : Quaternion.identity;
    }

    private static void EnsureFolder(string __path)
    {
        if (AssetDatabase.IsValidFolder(__path))
        {
            return;
        }
        string __parent = System.IO.Path.GetDirectoryName(__path).Replace('\\', '/');
        EnsureFolder(__parent);
        AssetDatabase.CreateFolder(__parent, System.IO.Path.GetFileName(__path));
    }
}
