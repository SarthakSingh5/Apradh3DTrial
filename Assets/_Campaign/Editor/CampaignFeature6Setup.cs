using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Adds Feature 6 (CampaignBaseRaidController and BaseRaidModal pre-battle placeholder UI)
    /// into CampaignMap.unity inside Assets/_Campaign/.
    /// </summary>
    public static class CampaignFeature6Setup
    {
        private const string ScenePath = "Assets/_Campaign/Scenes/CampaignMap.unity";

        [MenuItem("Apradh/Campaign/Setup Feature 6 (Attack & Capture Bases)")]
        public static void SetupFeature6InScene()
        {
            if (!EnsureCampaignSceneOpen())
            {
                return;
            }

            CampaignBaseRaidController raidController = EnsureRaidController();
            WireSelectorToRaidController(raidController);
            EnsureRaidModalUI(raidController);

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Campaign] Feature 6 (Attack & Capture Bases) ready! Press Play, select Mirzapur Crew, and click a Rival/Independent base to march and raid.");
        }

        private static bool EnsureCampaignSceneOpen()
        {
            if (Object.FindFirstObjectByType<CampaignMapBounds>() != null &&
                GameObject.Find("CampaignUICanvas") != null)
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
                if (Object.FindFirstObjectByType<CampaignMapBounds>() != null &&
                    GameObject.Find("CampaignUICanvas") != null)
                {
                    return true;
                }
            }

            EditorUtility.DisplayDialog(
                "Campaign Scene Not Ready",
                "Please run Feature 1–5 setup tools first.",
                "OK");
            return false;
        }

        private static CampaignBaseRaidController EnsureRaidController()
        {
            CampaignBaseRaidController controller = Object.FindFirstObjectByType<CampaignBaseRaidController>();
            if (controller == null)
            {
                GameObject go = new GameObject("CampaignBaseRaidController");
                controller = go.AddComponent<CampaignBaseRaidController>();
            }

            return controller;
        }

        private static void WireSelectorToRaidController(CampaignBaseRaidController raidController)
        {
            CampaignBaseSelector selector = Object.FindFirstObjectByType<CampaignBaseSelector>();
            if (selector == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(selector);
            so.FindProperty("raidController").objectReferenceValue = raidController;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureRaidModalUI(CampaignBaseRaidController raidController)
        {
            GameObject canvasGo = GameObject.Find("CampaignUICanvas");
            if (canvasGo == null)
            {
                return;
            }

            Transform existingModal = canvasGo.transform.Find("BaseRaidModal");
            if (existingModal != null)
            {
                Object.DestroyImmediate(existingModal.gameObject);
            }

            CampaignBaseRaidPanelUI existingPanelUI = canvasGo.GetComponent<CampaignBaseRaidPanelUI>();
            if (existingPanelUI != null)
            {
                Object.DestroyImmediate(existingPanelUI);
            }

            // Full-screen translucent scrim blocking background taps
            GameObject modalGo = CreateUIObject("BaseRaidModal", canvasGo.transform);
            Image scrim = modalGo.AddComponent<Image>();
            scrim.color = new Color(0f, 0f, 0f, 0.58f);
            scrim.raycastTarget = true;

            RectTransform modalRect = modalGo.GetComponent<RectTransform>();
            modalRect.anchorMin = Vector2.zero;
            modalRect.anchorMax = Vector2.one;
            modalRect.offsetMin = Vector2.zero;
            modalRect.offsetMax = Vector2.zero;

            // Centered modal card
            GameObject cardGo = CreateUIObject("RaidCard", modalGo.transform);
            Image cardBg = cardGo.AddComponent<Image>();
            cardBg.color = new Color(0.11f, 0.12f, 0.15f, 0.98f);

            RectTransform cardRect = cardGo.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(680f, 340f);

            TMP_Text titleText = CreateTMPText(
                "TitleText",
                cardGo.transform,
                "Raid Base?",
                32f,
                FontStyles.Bold,
                new Color(1f, 0.85f, 0.35f, 1f),
                TextAlignmentOptions.Center);
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.offsetMin = new Vector2(28f, -78f);
            titleRect.offsetMax = new Vector2(-28f, -24f);

            TMP_Text detailsText = CreateTMPText(
                "DetailsText",
                cardGo.transform,
                "Attacker vs Defender",
                21f,
                FontStyles.Normal,
                new Color(0.90f, 0.92f, 0.95f, 1f),
                TextAlignmentOptions.Center);
            RectTransform detailsRect = detailsText.rectTransform;
            detailsRect.anchorMin = new Vector2(0f, 0f);
            detailsRect.anchorMax = new Vector2(1f, 1f);
            detailsRect.offsetMin = new Vector2(32f, 108f);
            detailsRect.offsetMax = new Vector2(-32f, -88f);

            GameObject rowGo = CreateUIObject("ButtonsRow", cardGo.transform);
            RectTransform rowRect = rowGo.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 0f);
            rowRect.anchorMax = new Vector2(1f, 0f);
            rowRect.pivot = new Vector2(0.5f, 0f);
            rowRect.offsetMin = new Vector2(28f, 24f);
            rowRect.offsetMax = new Vector2(-28f, 92f);

            HorizontalLayoutGroup layout = rowGo.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 18f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            Button captureBtn = CreateUIButton(
                "CaptureButton",
                rowGo.transform,
                "Capture (Placeholder Win)",
                new Color(0.16f, 0.58f, 0.36f, 1f),
                22f);

            Button cancelBtn = CreateUIButton(
                "CancelButton",
                rowGo.transform,
                "Retreat / Cancel",
                new Color(0.62f, 0.22f, 0.22f, 1f),
                22f);

            CampaignBaseRaidPanelUI panelUI = canvasGo.AddComponent<CampaignBaseRaidPanelUI>();
            SerializedObject so = new SerializedObject(panelUI);
            so.FindProperty("raidController").objectReferenceValue = raidController;
            so.FindProperty("panelRoot").objectReferenceValue = modalGo;
            so.FindProperty("titleText").objectReferenceValue = titleText;
            so.FindProperty("detailsText").objectReferenceValue = detailsText;
            so.FindProperty("captureButton").objectReferenceValue = captureBtn;
            so.FindProperty("cancelButton").objectReferenceValue = cancelBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modalGo.SetActive(false);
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
    }
}

