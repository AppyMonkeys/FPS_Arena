using UnityEditor;
using UnityEngine;

namespace Arena.Refactor.UI.EditorTools
{
    /// <summary>GameObject → UI menu entries that spawn a ready-to-use <see cref="SegmentedFillBar"/>.</summary>
    internal static class SegmentedFillBarMenu
    {
        [MenuItem("GameObject/UI/Segmented Fill Bar", false, 2100)]
        private static void CreateLinear(MenuCommand command)
        {
            Create(command, "SegmentedFillBar", SegmentedFillBar.BarLayout.Horizontal, new Vector2(400f, 80f));
        }

        [MenuItem("GameObject/UI/Segmented Fill Bar (Radial)", false, 2101)]
        private static void CreateRadial(MenuCommand command)
        {
            Create(command, "SegmentedFillBarRadial", SegmentedFillBar.BarLayout.Radial, new Vector2(160f, 160f));
        }

        private static void Create(MenuCommand command, string name, SegmentedFillBar.BarLayout layout, Vector2 size)
        {
            Transform parent = FindOrCreateCanvasParent(command.context as GameObject);

            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(SegmentedFillBar));
            GameObjectUtility.SetParentAndAlign(go, parent.gameObject);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;

            var bar = go.GetComponent<SegmentedFillBar>();
            bar.Layout = layout;
            bar.raycastTarget = false;

            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            Selection.activeGameObject = go;
        }

        /// <summary>The selected object if it's under a Canvas, else any Canvas in the scene, else a new one.</summary>
        private static Transform FindOrCreateCanvasParent(GameObject selected)
        {
            if (selected != null && selected.GetComponentInParent<Canvas>() != null)
            {
                return selected.transform;
            }

            Canvas existing = Object.FindFirstObjectByType<Canvas>();
            if (existing != null)
            {
                return existing.transform;
            }

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvasGo.layer = LayerMask.NameToLayer("UI");
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Undo.RegisterCreatedObjectUndo(canvasGo, "Create Canvas");
            return canvasGo.transform;
        }
    }
}
