using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Adds Feature 5 (CampaignTurnManager, Turn Counter badge, and End Turn HUD button)
    /// into CampaignMap.unity inside Assets/_Campaign/.
    /// </summary>
    public static class CampaignFeature5Setup
    {
        private const string ScenePath = "Assets/_Campaign/Scenes/CampaignMap.unity";

        [MenuItem("Apradh/Campaign/Setup Feature 5 (Turn System & End Turn HUD)")]
        public static void SetupFeature5InScene()
        {
            if (!EnsureCampaignSceneOpen())
            {
                return;
            }

            CampaignTurnManager turnManager = EnsureTurnManager();
            CleanUpTestResetButton();
            EnsureTurnHUD(turnManager);

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Campaign] Feature 5 (Turn System & End Turn HUD) ready! Press Play, move your squad, and click 'End Turn' to advance turns and refill movement.");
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
                "Please run Feature 1–4 setup tools first.",
                "OK");
            return false;
        }

        private static CampaignTurnManager EnsureTurnManager()
        {
            CampaignTurnManager manager = Object.FindFirstObjectByType<CampaignTurnManager>();
            if (manager == null)
            {
                GameObject go = new GameObject("CampaignTurnManager");
                manager = go.AddComponent<CampaignTurnManager>();
            }

            return manager;
        }

        private static void CleanUpTestResetButton()
        {
            GameObject canvasGo = GameObject.Find("CampaignUICanvas");
            if (canvasGo == null)
            {
                return;
            }

            Transform squadPanel = canvasGo.transform.Find("SquadPanel");
            if (squadPanel != null)
            {
                Transform resetBtn = squadPanel.Find("ResetMoveButton");
                if (resetBtn != null)
                {
                    Object.DestroyImmediate(resetBtn.gameObject);
                }

                RectTransform squadRect = squadPanel.GetComponent<RectTransform>();
                if (squadRect != null)
                {
                    squadRect.sizeDelta = new Vector2(squadRect.sizeDelta.x, 156f);
                }
            }

            CampaignSquadPanelUI squadPanelUI = canvasGo.GetComponent<CampaignSquadPanelUI>();
            if (squadPanelUI != null)
            {
                SerializedObject so = new SerializedObject(squadPanelUI);
                so.FindProperty("resetMoveButton").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void EnsureTurnHUD(CampaignTurnManager turnManager)
        {
            GameObject canvasGo = GameObject.Find("CampaignUICanvas");
            if (canvasGo == null)
            {
                return;
            }

            Transform existingBadge = canvasGo.transform.Find("TurnBadge");
            if (existingBadge != null)
            {
                Object.DestroyImmediate(existingBadge.gameObject);
            }

            Transform existingEndTurn = canvasGo.transform.Find("EndTurnButton");
            if (existingEndTurn != null)
            {
                Object.DestroyImmediate(existingEndTurn.gameObject);
            }

            CampaignTurnHUD existingHud = canvasGo.GetComponent<CampaignTurnHUD>();
            if (existingHud != null)
            {
                Object.DestroyImmediate(existingHud);
            }

            // Top-left Turn Counter Badge
            GameObject badgeGo = CreateUIObject("TurnBadge", canvasGo.transform);
            Image badgeBg = badgeGo.AddComponent<Image>();
            badgeBg.color = new Color(0.11f, 0.12f, 0.15f, 0.92f);

            RectTransform badgeRect = badgeGo.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0f, 1f);
            badgeRect.anchorMax = new Vector2(0f, 1f);
            badgeRect.pivot = new Vector2(0f, 1f);
            badgeRect.anchoredPosition = new Vector2(28f, -24f);
            badgeRect.sizeDelta = new Vector2(190f, 58f);

            TMP_Text turnText = CreateTMPText(
                "TurnText",
                badgeGo.transform,
                "Turn 1",
                26f,
                FontStyles.Bold,
                new Color(1f, 0.85f, 0.35f, 1f),
                TextAlignmentOptions.Center);
            RectTransform turnTextRect = turnText.rectTransform;
            turnTextRect.anchorMin = Vector2.zero;
            turnTextRect.anchorMax = Vector2.one;
            turnTextRect.offsetMin = Vector2.zero;
            turnTextRect.offsetMax = Vector2.zero;

            // Bottom-right End Turn Button
            Button endTurnBtn = CreateUIButton(
                "EndTurnButton",
                canvasGo.transform,
                "End Turn",
                new Color(0.80f, 0.44f, 0.14f, 1f),
                26f);
            RectTransform endRect = endTurnBtn.GetComponent<RectTransform>();
            endRect.anchorMin = new Vector2(1f, 0f);
            endRect.anchorMax = new Vector2(1f, 0f);
            endRect.pivot = new Vector2(1f, 0f);
            endRect.anchoredPosition = new Vector2(-28f, 24f);
            endRect.sizeDelta = new Vector2(220f, 76f);

            CampaignTurnHUD hud = canvasGo.AddComponent<CampaignTurnHUD>();
            SerializedObject so = new SerializedObject(hud);
            so.FindProperty("turnManager").objectReferenceValue = turnManager;
            so.FindProperty("turnText").objectReferenceValue = turnText;
            so.FindProperty("endTurnButton").objectReferenceValue = endTurnBtn;
            so.ApplyModifiedPropertiesWithoutUndo();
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

