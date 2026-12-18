using System.Linq;
using System.Reflection;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;

namespace Arena.Refactor.EditorTools
{
    /// <summary>
    /// Adds a PlayerGrapplingHook to a player built by PlayerPrefabBuilder and wires it up. Safe to run repeatedly.
    ///
    /// Player
    /// ├─ GrapplingHook        PlayerGrapplingHook + LineRenderer (the rope)
    /// └─ MainCamera
    ///    └─ GrappleRopeOrigin where the rope leaves the view (lower left)
    /// </summary>
    public static class PlayerGrapplingHookSetup
    {
        private const string PlayerPrefabPath = "Assets/MechRefactor/Player/Prefabs/Player.prefab";

        /// <summary>Patches the existing Player.prefab in place; other changes made to the prefab are kept.</summary>
        [MenuItem("Tools/Mech Refactor/Add Grappling Hook To Player Prefab")]
        public static void AddToPlayerPrefab()
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                AddTo(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
                Debug.Log("Grappling hook added to " + PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        public static PlayerGrapplingHook AddTo(GameObject root)
        {
            var controller = root.GetComponentInChildren<PlayerController>(true);
            var character = root.GetComponentInChildren<PlayerCharacterController>(true);
            var inputHandler = root.GetComponentInChildren<PlayerInputHandler>(true);
            Camera viewCamera = root.GetComponentsInChildren<CinemachineBrain>(true).Select(b => b.GetComponent<Camera>()).FirstOrDefault(c => c != null)
                                ?? root.GetComponentInChildren<Camera>(true);
            if (controller == null || character == null || inputHandler == null || viewCamera == null)
            {
                throw new System.Exception("PlayerController, PlayerCharacterController, PlayerInputHandler and a camera are required.");
            }

            // Hook object + rope
            PlayerGrapplingHook hook = root.GetComponentInChildren<PlayerGrapplingHook>(true);
            if (hook == null)
            {
                var hookObject = new GameObject("GrapplingHook");
                hookObject.transform.SetParent(root.transform, false);
                hook = hookObject.AddComponent<PlayerGrapplingHook>();
            }

            LineRenderer line = hook.GetComponent<LineRenderer>();
            if (line == null)
            {
                line = hook.gameObject.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.widthMultiplier = 0.05f;
                line.numCapVertices = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Line.mat");
                line.startColor = new Color(0.15f, 0.15f, 0.15f);
                line.endColor = new Color(0.35f, 0.35f, 0.35f);
                line.enabled = false;
            }

            Transform ropeOrigin = viewCamera.transform.Find("GrappleRopeOrigin");
            if (ropeOrigin == null)
            {
                ropeOrigin = new GameObject("GrappleRopeOrigin").transform;
                ropeOrigin.SetParent(viewCamera.transform, false);
                ropeOrigin.localPosition = new Vector3(-0.3f, -0.35f, 0.6f);
            }

            var so = new SerializedObject(hook);
            so.FindProperty("_character").objectReferenceValue = character;
            so.FindProperty("_aimOrigin").objectReferenceValue = viewCamera.transform;
            so.FindProperty("_ropeOrigin").objectReferenceValue = ropeOrigin;
            so.FindProperty("_line").objectReferenceValue = line;
            so.FindProperty("_hookableLayers").intValue = HookableLayers();
            so.ApplyModifiedPropertiesWithoutUndo();

            var controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("_grapplingHook").objectReferenceValue = hook;
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            // Input: Hook action → PlayerController.SetGrappleInput (replacing any earlier copy of the listener).
            FieldInfo field = typeof(PlayerInputHandler).GetField("_onHookInput", BindingFlags.Instance | BindingFlags.NonPublic);
            var hookEvent = (UnityEvent<bool>)field.GetValue(inputHandler);
            if (hookEvent == null)
            {
                hookEvent = new UnityEvent<bool>();
                field.SetValue(inputHandler, hookEvent);
            }
            for (int i = hookEvent.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                if (hookEvent.GetPersistentMethodName(i) == nameof(PlayerController.SetGrappleInput))
                {
                    UnityEventTools.RemovePersistentListener(hookEvent, i);
                }
            }
            UnityEventTools.AddPersistentListener(hookEvent, controller.SetGrappleInput);
            EditorUtility.SetDirty(inputHandler);

            return hook;
        }

        /// <summary>Everything except the player itself, triggers-only and UI-style layers.</summary>
        private static int HookableLayers()
        {
            int mask = ~0;
            foreach (string layerName in new[] { "Player", "Ignore Raycast", "UI", "MountArea", "PostProcessing", "MniMapIcon", "Water" })
            {
                int layer = LayerMask.NameToLayer(layerName);
                if (layer >= 0)
                {
                    mask &= ~(1 << layer);
                }
            }
            return mask;
        }
    }
}
