using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Arena.Refactor.Enemies.Editor
{
    /// <summary>
    /// Builds the refactored enemy's Animator Controller from the SWAT model's own clips (SWAT_Rifle.FBX, Bip02 rig).
    /// The old Enemy_controller's clips were made for the Lev01 robot's skeleton and don't play on this model.
    ///
    /// The clips are copied into new .anim files (the FBX and its import settings are not touched) so that:
    /// - idle, walk and run loop;
    /// - those loops stay in place: the model's forward travel, recorded on the Bip02 root bone, is removed,
    ///   because A* moves the enemy (otherwise the body would walk ahead and snap back each loop).
    ///
    /// The controller matches what the enemy scripts drive:
    /// - "Speed" float (EnemyBrain: 0 = still, ~0.5 = patrol walk, 1 = chase run) blends idle / walk / run;
    /// - "ShootAnim" state (EnemyShooter plays it on every shot), returning to locomotion when done;
    /// - "DieAnim" state (EnemyBrain plays it on death), which it stays in.
    /// Running it again rebuilds the clips and the controller in place.
    /// </summary>
    public static class EnemyAnimatorBuilder
    {
        private const string ModelPath = "Assets/Animation/SWAT_Rifle.FBX";
        private const string Folder = "Assets/MechRefactor/Enemies/Animations";
        public const string ControllerPath = Folder + "/Enemy_Refactored.controller";

        private const string RootBonePath = "Bip02"; // the bone that carries the clips' travel

        private const string IdleClip = "Rifle_Aiming_Idle_1";
        private const string WalkClip = "Walk_With_Rifle_1";
        private const string RunClip = "Rifle_Run_2";
        private const string ShootClip = "Fire_Rifle_1";
        private const string DeathClip = "Death_1";

        [MenuItem("Tools/Mech Refactor/Build Refactored Enemy Animator")]
        private static void BuildFromMenu()
        {
            AnimatorController __controller = Build();
            if (__controller != null)
            {
                Debug.Log($"Enemy animator: saved {ControllerPath}.", __controller);
                EditorGUIUtility.PingObject(__controller);
            }
        }

        /// <summary>Builds (or rebuilds) the clips and the controller. Returns null if the model's clips are missing.</summary>
        public static AnimatorController Build()
        {
            AnimationClip[] __source = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip Find(string __name)
            {
                AnimationClip __clip = __source.FirstOrDefault(c => c.name == __name);
                if (__clip == null)
                {
                    Debug.LogError($"Enemy animator: clip '{__name}' not found in {ModelPath}.");
                }
                return __clip;
            }

            AnimationClip __idleSrc = Find(IdleClip), __walkSrc = Find(WalkClip), __runSrc = Find(RunClip);
            AnimationClip __shootSrc = Find(ShootClip), __deathSrc = Find(DeathClip);
            if (__idleSrc == null || __walkSrc == null || __runSrc == null || __shootSrc == null || __deathSrc == null)
            {
                return null;
            }

            EnsureFolder(Folder);
            AnimationClip __idle = CopyClip(__idleSrc, "Enemy_Idle", true, true);
            AnimationClip __walk = CopyClip(__walkSrc, "Enemy_Walk", true, true);
            AnimationClip __run = CopyClip(__runSrc, "Enemy_Run", true, true);
            AnimationClip __shoot = CopyClip(__shootSrc, "Enemy_Shoot", false, true);
            AnimationClip __death = CopyClip(__deathSrc, "Enemy_Death", false, false);

            // Reuse the controller asset if it exists (keeps prefab references), emptied and rebuilt.
            AnimatorController __controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (__controller == null)
            {
                __controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }
            Clear(__controller);
            __controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            AnimatorStateMachine __machine = __controller.layers[0].stateMachine;

            AnimatorState __locomotion = __controller.CreateBlendTreeInController("Locomotion", out BlendTree __tree, 0);
            __tree.blendType = BlendTreeType.Simple1D;
            __tree.blendParameter = "Speed";
            __tree.useAutomaticThresholds = false;
            __tree.AddChild(__idle, 0f);
            __tree.AddChild(__walk, 0.5f);
            __tree.AddChild(__run, 1f);
            __machine.defaultState = __locomotion;

            AnimatorState __shootState = __machine.AddState("ShootAnim");
            __shootState.motion = __shoot;
            AnimatorStateTransition __back = __shootState.AddTransition(__locomotion);
            __back.hasExitTime = true;
            __back.exitTime = 0.85f;
            __back.duration = 0.15f;

            AnimatorState __deathState = __machine.AddState("DieAnim");
            __deathState.motion = __death;

            EditorUtility.SetDirty(__controller);
            AssetDatabase.SaveAssets();
            return __controller;
        }

        private static void Clear(AnimatorController __controller)
        {
            while (__controller.parameters.Length > 0)
            {
                __controller.RemoveParameter(0);
            }
            while (__controller.layers.Length > 1)
            {
                __controller.RemoveLayer(1);
            }
            AnimatorStateMachine __machine = __controller.layers[0].stateMachine;
            foreach (ChildAnimatorState __child in __machine.states)
            {
                __machine.RemoveState(__child.state); // also removes its blend tree sub-asset
            }
            foreach (AnimatorStateTransition __transition in __machine.anyStateTransitions)
            {
                __machine.RemoveAnyStateTransition(__transition);
            }
            // Leftover blend trees from an earlier build (RemoveState doesn't always delete them).
            foreach (Object __sub in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                if (__sub is BlendTree)
                {
                    Object.DestroyImmediate(__sub, true);
                }
            }
        }

        /// <summary>Copies a clip into Folder/name.anim (overwriting), optionally looping and without root travel.</summary>
        private static AnimationClip CopyClip(AnimationClip __source, string __name, bool __loop, bool __inPlace)
        {
            string __path = $"{Folder}/{__name}.anim";
            AnimationClip __clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(__path);
            if (__clip == null)
            {
                __clip = new AnimationClip();
                AssetDatabase.CreateAsset(__clip, __path);
            }
            __clip.ClearCurves();
            __clip.frameRate = __source.frameRate;

            foreach (EditorCurveBinding __binding in AnimationUtility.GetCurveBindings(__source))
            {
                AnimationCurve __curve = AnimationUtility.GetEditorCurve(__source, __binding);
                if (__inPlace && __binding.path == RootBonePath && __binding.propertyName.StartsWith("m_LocalPosition"))
                {
                    RemoveDrift(__curve);
                }
                AnimationUtility.SetEditorCurve(__clip, __binding, __curve);
            }
            foreach (EditorCurveBinding __binding in AnimationUtility.GetObjectReferenceCurveBindings(__source))
            {
                AnimationUtility.SetObjectReferenceCurve(__clip, __binding,
                    AnimationUtility.GetObjectReferenceCurve(__source, __binding));
            }

            AnimationClipSettings __settings = AnimationUtility.GetAnimationClipSettings(__clip);
            __settings.loopTime = __loop;
            AnimationUtility.SetAnimationClipSettings(__clip, __settings);
            EditorUtility.SetDirty(__clip);
            return __clip;
        }

        /// <summary>
        /// Removes the straight-line drift from the first key to the last (the distance travelled), so the curve
        /// ends where it starts. Leaves curves that already return (e.g. the up-and-down bob) alone.
        /// </summary>
        private static void RemoveDrift(AnimationCurve __curve)
        {
            if (__curve == null || __curve.length < 2)
            {
                return;
            }
            Keyframe[] __keys = __curve.keys;
            float __start = __keys[0].time;
            float __duration = __keys[__keys.Length - 1].time - __start;
            float __drift = __keys[__keys.Length - 1].value - __keys[0].value;
            float __range = __keys.Max(k => k.value) - __keys.Min(k => k.value);
            if (__duration <= 0f || Mathf.Abs(__drift) <= Mathf.Max(0.0001f, __range * 0.01f))
            {
                return;
            }
            float __slope = __drift / __duration;
            for (int i = 0; i < __keys.Length; i++)
            {
                __keys[i].value -= __slope * (__keys[i].time - __start);
                __keys[i].inTangent -= __slope;
                __keys[i].outTangent -= __slope;
            }
            __curve.keys = __keys;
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
}
