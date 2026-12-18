using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Makes an in-place copy of a looping clip that travels (e.g. Robot_Pistol_Walk, whose hips move forward the whole
/// clip). On each axis of the root bone's position, the steady drift from the first key to the last is removed, so
/// the clip ends where it starts. The step-to-step sway and bob are kept; an axis that already ends where it starts is
/// left unchanged. The source clip (inside the FBX) is not changed; the copy is saved as a .anim and can replace the
/// source in an Animator Controller. Run it again to overwrite the copy in place (its references stay valid).
/// </summary>
public class InPlaceAnimationWizard : ScriptableWizard
{
    private const string DefaultModelPath = "Assets/MechRefactor/Art/Robot_Mixamo_Animations_JumpSplit.fbx";
    private const string DefaultControllerPath = "Assets/MechRefactor/AnimationControllers/MechAnimationController.controller";

    [Tooltip("Clip to copy (e.g. Robot_Pistol_Walk inside the model FBX).")]
    [SerializeField] private AnimationClip _sourceClip;
    [Tooltip("Path of the bone that carries the travel, relative to the model root.")]
    [SerializeField] private string _rootBonePath = "Armature/mixamorig:Hips";
    [Tooltip("Where to save the in-place clip.")]
    [SerializeField] private string _outputPath = "Assets/MechRefactor/Art/Animations/Robot_Pistol_Walk_InPlace.anim";
    [Tooltip("Replace the source clip with the in-place one wherever this controller uses it (states and blend trees).")]
    [SerializeField] private AnimatorController _controllerToUpdate;

    [MenuItem("Tools/Mech Refactor/Create In-Place Animation Clip")]
    private static void Open()
    {
        InPlaceAnimationWizard __wizard = DisplayWizard<InPlaceAnimationWizard>("In-Place Animation Clip", "Create");
        foreach (Object __asset in AssetDatabase.LoadAllAssetsAtPath(DefaultModelPath))
        {
            if (__asset is AnimationClip __clip && __clip.name == "Robot_Pistol_Walk")
            {
                __wizard._sourceClip = __clip;
            }
        }
        __wizard._controllerToUpdate = AssetDatabase.LoadAssetAtPath<AnimatorController>(DefaultControllerPath);
        __wizard.OnWizardUpdate();
    }

    private void OnWizardUpdate()
    {
        isValid = _sourceClip != null && !string.IsNullOrEmpty(_outputPath) && _outputPath.EndsWith(".anim");
        errorString = isValid ? "" : "Pick a source clip and an output path ending in .anim.";
        helpString = "Copies the clip with the root bone's forward travel removed, so it walks on the spot.";
    }

    private void OnWizardCreate()
    {
        AnimationClip __clip = TiltAnimationWizard.LoadOrCreateClip(_outputPath);
        __clip.frameRate = _sourceClip.frameRate;

        int __copied = 0;
        List<string> __flattened = new List<string>();
        foreach (EditorCurveBinding __binding in AnimationUtility.GetCurveBindings(_sourceClip))
        {
            // Root motion curves are generated from the import settings; leave them out.
            if (__binding.type == typeof(Animator) &&
                (__binding.propertyName.StartsWith("Motion") || __binding.propertyName.StartsWith("Root")))
            {
                continue;
            }

            AnimationCurve __curve = AnimationUtility.GetEditorCurve(_sourceClip, __binding);
            if (__binding.type == typeof(Transform) && __binding.path == _rootBonePath &&
                __binding.propertyName.StartsWith("m_LocalPosition.") && RemoveDrift(ref __curve, out float __drift))
            {
                __flattened.Add($"{__binding.propertyName} ({__drift:0.##})");
            }
            AnimationUtility.SetEditorCurve(__clip, __binding, __curve);
            __copied++;
        }

        // Same loop settings as the source; any leftover horizontal root motion is baked into the pose.
        AnimationClipSettings __settings = AnimationUtility.GetAnimationClipSettings(_sourceClip);
        __settings.loopBlendPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(__clip, __settings);
        AnimationUtility.SetAnimationEvents(__clip, AnimationUtility.GetAnimationEvents(_sourceClip));
        EditorUtility.SetDirty(__clip);

        int __replaced = _controllerToUpdate != null
            ? TiltAnimationWizard.ReplaceInController(_controllerToUpdate, _sourceClip, __clip)
            : 0;
        AssetDatabase.SaveAssets();

        string __what = __flattened.Count > 0
            ? "removed travel on " + string.Join(", ", __flattened)
            : $"no travel found on '{_rootBonePath}'";
        Debug.Log($"In-place: saved {_outputPath} ({__copied} curves, {__what}). Replaced in {__replaced} place(s) " +
                  $"in {(_controllerToUpdate != null ? _controllerToUpdate.name : "no controller")}.", __clip);
        EditorGUIUtility.PingObject(__clip);
    }

    /// <summary>
    /// Subtracts the straight-line drift from the first key's value to the last key's, over the clip, so the curve
    /// ends where it starts. Returns false (and leaves the curve alone) if it already does.
    /// </summary>
    private static bool RemoveDrift(ref AnimationCurve __curve, out float __drift)
    {
        __drift = 0f;
        if (__curve.length < 2)
        {
            return false;
        }
        Keyframe[] __keys = __curve.keys;
        float __start = __keys[0].time;
        float __duration = __keys[__keys.Length - 1].time - __start;
        __drift = __keys[__keys.Length - 1].value - __keys[0].value;

        float __range = 0f;
        float __min = float.MaxValue;
        float __max = float.MinValue;
        foreach (Keyframe __key in __keys)
        {
            __min = Mathf.Min(__min, __key.value);
            __max = Mathf.Max(__max, __key.value);
        }
        __range = __max - __min;
        if (__duration <= 0f || Mathf.Abs(__drift) <= Mathf.Max(0.0001f, __range * 0.01f))
        {
            return false;
        }

        float __slope = __drift / __duration;
        for (int i = 0; i < __keys.Length; i++)
        {
            __keys[i].value -= __slope * (__keys[i].time - __start);
            // A straight-line change has a constant slope: take it off the tangents too.
            __keys[i].inTangent -= __slope;
            __keys[i].outTangent -= __slope;
        }
        __curve.keys = __keys;
        return true;
    }
}
