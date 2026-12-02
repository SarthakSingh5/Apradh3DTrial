using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Adds Feature 2 (Base Selection, Ground Highlight, EventSystem, and Placeholder Base Panel UI)
    /// into the CampaignMap scene inside Assets/_Campaign/.
    /// </summary>
    public static class CampaignFeature2Setup
    {
        private const string ScenePath = "Assets/_Campaign/Scenes/CampaignMap.unity";
        private const string MaterialsFolder = "Assets/_Campaign/Materials";
        private const string HighlightMatPath = "Assets/_Campaign/Materials/M_BaseSelectionHighlight.mat";

        [MenuItem("Apradh/Campaign/Setup Feature 2 (Selection & Base UI)")]
        public static void SetupFeature2InScene()
        {
            if (!EnsureCampaignSceneOpen())
            {
                return;
            }

            EnsureFolder("Assets/_Campaign");
            EnsureFolder(MaterialsFolder);

            EnsureInputSystemEventSystem();
            Transform indicator = CreateOrFindSelectionIndicator();
            CampaignBaseSelector selector = CreateOrFindBaseSelector(indicator);
            CreateOrRebuildBaseUI(selector);

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = selector.gameObject;
            Debug.Log("[Campaign] Feature 2 (Base Selection & Placeholder Base Panel UI) added! Press Play and click any base box.");
        }

        private static bool EnsureCampaignSceneOpen()
        {
            if (Object.FindFirstObjectByType<CampaignMapBounds>() != null)
            {
                return true;
            }

            if (System.IO.File.Exists(ScenePath))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return false;
                }

                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (Object.FindFirstObjectByType<CampaignMapBounds>() != null)
                {
                    return true;
                }
            }

            EditorUtility.DisplayDialog(
                "Campaign Scene Not Found",
                "Please run 'Apradh > Campaign > Create Feature 1 Greybox Scene' first.",
                "OK");
            return false;
        }

        private static void EnsureInputSystemEventSystem()
        {
            EventSystem eventSystem = Object.FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                eventSystem = esGo.AddComponent<EventSystem>();
            }

            StandaloneInputModule legacyModule = eventSystem.GetComponent<StandaloneInputModule>();
            if (legacyModule != null)
            {
                Object.DestroyImmediate(legacyModule);
            }

            if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            {
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private static Transform CreateOrFindSelectionIndicator()
        {
            GameObject indicatorGo = GameObject.Find("BaseSelectionIndicator");
            if (indicatorGo == null)
            {
                indicatorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                indicatorGo.name = "BaseSelectionIndicator";
            }

            Collider col = indicatorGo.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            Material mat = CreateOrUpdateMaterial(HighlightMatPath, new Color(1f, 0.78f, 0.18f), 0.1f);
            MeshRenderer renderer = indicatorGo.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            indicatorGo.transform.position = new Vector3(0f, 0.04f, 0f);
            indicatorGo.transform.localScale = new Vector3(6f, 0.06f, 6f);
            indicatorGo.SetActive(false);

            return indicatorGo.transform;
        }

        private static CampaignBaseSelector CreateOrFindBaseSelector(Transform selectionIndicator)
        {
            CampaignBaseSelector selector = Object.FindFirstObjectByType<CampaignBaseSelector>();
            if (selector == null)
            {
                GameObject selectorGo = new GameObject("CampaignBaseSelector");
                selector = selectorGo.AddComponent<CampaignBaseSelector>();
            }

            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                mainCam = Object.FindFirstObjectByType<Camera>();
            }

            SerializedObject so = new SerializedObject(selector);
            so.FindProperty("targetCamera").objectReferenceValue = mainCam;
            so.FindProperty("selectionIndicator").objectReferenceValue = selectionIndicator;
            so.ApplyModifiedPropertiesWithoutUndo();

            return selector;
        }

        private static void CreateOrRebuildBaseUI(CampaignBaseSelector selector)
        {
            GameObject existingCanvas = GameObject.Find("CampaignUICanvas");
            if (existingCanvas != null)
            {
                Object.DestroyImmediate(existingCanvas);
            }

            GameObject canvasGo = new GameObject("CampaignUICanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Compact bottom-docked panel
            GameObject panelGo = CreateUIObject("BasePanel", canvasGo.transform);
            Image panelBg = panelGo.AddComponent<Image>();
            panelBg.color = new Color(0.11f, 0.12f, 0.15f, 0.94f);

            RectTransform panelRect = panelGo.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 24f);
            panelRect.sizeDelta = new Vector2(880f, 240f);

            // Title text
            TMP_Text titleText = CreateTMPText(
                "BaseTitleText",
                panelGo.transform,
                "Base Name",
                32f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.MidlineLeft);
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.offsetMin = new Vector2(28f, -64f);
            titleRect.offsetMax = new Vector2(-88f, -16f);

            // Close button (top-right)
            Button closeBtn = CreateUIButton(
                "CloseButton",
                panelGo.transform,
                "X",
                new Color(0.72f, 0.24f, 0.24f, 1f),
                24f);
            RectTransform closeRect = closeBtn.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-18f, -16f);
            closeRect.sizeDelta = new Vector2(48f, 48f);

            // Subtitle placeholder
            TMP_Text subtitleText = CreateTMPText(
                "BaseSubtitleText",
                panelGo.transform,
                "Base Placeholder — Features will be added here step by step.",
                20f,
                FontStyles.Normal,
                new Color(0.82f, 0.84f, 0.88f, 1f),
                TextAlignmentOptions.MidlineLeft);
            RectTransform subtitleRect = subtitleText.rectTransform;
            subtitleRect.anchorMin = new Vector2(0f, 1f);
            subtitleRect.anchorMax = new Vector2(1f, 1f);
            subtitleRect.pivot = new Vector2(0.5f, 1f);
            subtitleRect.offsetMin = new Vector2(28f, -104f);
            subtitleRect.offsetMax = new Vector2(-28f, -68f);

            // Status feedback text
            TMP_Text statusText = CreateTMPText(
                "StatusFeedbackText",
                panelGo.transform,
                "Tap a placeholder action or click empty ground to close.",
                18f,
                FontStyles.Italic,
                new Color(1f, 0.82f, 0.35f, 1f),
                TextAlignmentOptions.MidlineLeft);
            RectTransform statusRect = statusText.rectTransform;
            statusRect.anchorMin = new Vector2(0f, 1f);
            statusRect.anchorMax = new Vector2(1f, 1f);
            statusRect.pivot = new Vector2(0.5f, 1f);
            statusRect.offsetMin = new Vector2(28f, -138f);
            statusRect.offsetMax = new Vector2(-28f, -108f);

            // Bottom row of placeholder action buttons
            GameObject rowGo = CreateUIObject("ActionButtonsRow", panelGo.transform);
            RectTransform rowRect = rowGo.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 0f);
            rowRect.anchorMax = new Vector2(1f, 0f);
            rowRect.pivot = new Vector2(0.5f, 0f);
            rowRect.offsetMin = new Vector2(28f, 20f);
            rowRect.offsetMax = new Vector2(-28f, 92f);

            HorizontalLayoutGroup layout = rowGo.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            Button[] actionButtons = new Button[3];
            for (int i = 0; i < actionButtons.Length; i++)
            {
                actionButtons[i] = CreateUIButton(
                    $"PlaceholderButton_{i + 1}",
                    rowGo.transform,
                    $"Placeholder {i + 1}",
                    new Color(0.24f, 0.32f, 0.42f, 1f),
                    22f);
            }

            // Attach controller on the active Canvas root so events stay subscribed while BasePanel toggles
            CampaignBasePanelUI panelUI = canvasGo.AddComponent<CampaignBasePanelUI>();
            SerializedObject so = new SerializedObject(panelUI);
            so.FindProperty("baseSelector").objectReferenceValue = selector;
            so.FindProperty("panelRoot").objectReferenceValue = panelGo;
            so.FindProperty("baseTitleText").objectReferenceValue = titleText;
            so.FindProperty("baseSubtitleText").objectReferenceValue = subtitleText;
            so.FindProperty("statusFeedbackText").objectReferenceValue = statusText;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;

            SerializedProperty buttonsProp = so.FindProperty("placeholderActionButtons");
            buttonsProp.arraySize = actionButtons.Length;
            for (int i = 0; i < actionButtons.Length; i++)
            {
                buttonsProp.GetArrayElementAtIndex(i).objectReferenceValue = actionButtons[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            panelGo.SetActive(false);
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TMP_Text CreateTMPText(
            string name,
            Transform parent,
            string text,
            float fontSize,
            FontStyles fontStyle,
            Color color,
            TextAlignmentOptions alignment)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = fontStyle;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateUIButton(
            string name,
            Transform parent,
            string label,
            Color backgroundColor,
            float fontSize)
        {
            GameObject btnGo = CreateUIObject(name, parent);
            Image image = btnGo.AddComponent<Image>();
            image.color = backgroundColor;

            Button button = btnGo.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colors;

            TMP_Text labelText = CreateTMPText(
                "Label",
                btnGo.transform,
                label,
                fontSize,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center);
            RectTransform labelRect = labelText.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            return button;
        }

        private static Material CreateOrUpdateMaterial(string assetPath, Color color, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    shader = Shader.Find("Standard");
                }

                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            int slashIndex = folderPath.LastIndexOf('/');
            string parent = folderPath.Substring(0, slashIndex);
            string child = folderPath.Substring(slashIndex + 1);

            if (!AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, child);
        }
    }
}

