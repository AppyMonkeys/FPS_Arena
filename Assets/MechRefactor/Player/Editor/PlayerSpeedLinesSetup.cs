using Arena.Refactor.UI;
using UnityEditor;
using UnityEngine;

namespace Arena.Refactor.EditorTools
{
    /// <summary>
    /// Adds full-screen grapple speed lines to the Player prefab: a "GrappleSpeedLines" object under the PlayerUI
    /// canvas (behind the crosshair) with a <see cref="SpeedLinesGraphic"/> and a <see cref="PlayerGrappleSpeedLines"/>
    /// that shows it while grappling. Safe to run again: it reuses the object and only fills in missing parts.
    /// </summary>
    public static class PlayerSpeedLinesSetup
    {
        private const string PlayerPrefabPath = "Assets/MechRefactor/Player/Prefabs/Player.prefab";
        private const string CanvasName = "PlayerUI";
        private const string ObjectName = "GrappleSpeedLines";

        [MenuItem("Tools/Mech Refactor/Add Grapple Speed Lines To Player Prefab")]
        public static void Run()
        {
            GameObject __player = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Canvas __canvas = null;
                foreach (Canvas __candidate in __player.GetComponentsInChildren<Canvas>(true))
                {
                    if (__candidate.name == CanvasName)
                    {
                        __canvas = __candidate;
                        break;
                    }
                }
                if (__canvas == null)
                {
                    Debug.LogError($"No canvas named {CanvasName} in {PlayerPrefabPath}; nothing changed.");
                    return;
                }

                Transform __existing = __canvas.transform.Find(ObjectName);
                GameObject __lines = __existing != null
                    ? __existing.gameObject
                    : new GameObject(ObjectName, typeof(RectTransform));
                __lines.transform.SetParent(__canvas.transform, false);
                __lines.layer = __canvas.gameObject.layer;
                // First child draws first, i.e. behind the crosshair and the rest of the HUD.
                __lines.transform.SetAsFirstSibling();

                RectTransform __rect = (RectTransform)__lines.transform;
                __rect.anchorMin = Vector2.zero;
                __rect.anchorMax = Vector2.one;
                __rect.pivot = new Vector2(0.5f, 0.5f);
                __rect.offsetMin = Vector2.zero;
                __rect.offsetMax = Vector2.zero;

                SpeedLinesGraphic __graphic = __lines.GetComponent<SpeedLinesGraphic>();
                if (__graphic == null)
                {
                    __graphic = __lines.AddComponent<SpeedLinesGraphic>();
                    __graphic.color = new Color(1f, 1f, 1f, 0.55f);
                    __graphic.raycastTarget = false;
                }

                PlayerGrappleSpeedLines __driver = __lines.GetComponent<PlayerGrappleSpeedLines>();
                if (__driver == null)
                {
                    __driver = __lines.AddComponent<PlayerGrappleSpeedLines>();
                }
                SerializedObject __serialized = new SerializedObject(__driver);
                __serialized.FindProperty("_character").objectReferenceValue =
                    __player.GetComponentInChildren<PlayerCharacterController>(true);
                __serialized.FindProperty("_speedLines").objectReferenceValue = __graphic;
                __serialized.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(__player, PlayerPrefabPath);
                Debug.Log($"Grapple speed lines added to {PlayerPrefabPath} under {CanvasName}/{ObjectName}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(__player);
            }
        }
    }
}
