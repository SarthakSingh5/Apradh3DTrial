using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Adds Feature 8 (Utility AI CampaignAIController and wires turn/defense references)
    /// into CampaignMap.unity inside Assets/_Campaign/.
    /// </summary>
    public static class CampaignFeature8Setup
    {
        private const string ScenePath = "Assets/_Campaign/Scenes/CampaignMap.unity";

        [MenuItem("Apradh/Campaign/Setup Feature 8 (Strategic Rival AI)")]
        public static void SetupFeature8InScene()
        {
            if (!EnsureCampaignSceneOpen())
            {
                return;
            }

            CampaignBaseRaidController raidController = Object.FindFirstObjectByType<CampaignBaseRaidController>();
            CampaignTurnManager turnManager = Object.FindFirstObjectByType<CampaignTurnManager>();
            CampaignBaseSelector selector = Object.FindFirstObjectByType<CampaignBaseSelector>();

            CampaignAIController aiController = Object.FindFirstObjectByType<CampaignAIController>();
            if (aiController == null)
            {
                GameObject aiGo = new GameObject("CampaignAIController");
                aiController = aiGo.AddComponent<CampaignAIController>();
            }

            SerializedObject aiSo = new SerializedObject(aiController);
            aiSo.FindProperty("raidController").objectReferenceValue = raidController;
            aiSo.ApplyModifiedPropertiesWithoutUndo();

            if (turnManager != null)
            {
                SerializedObject turnSo = new SerializedObject(turnManager);
                turnSo.FindProperty("aiController").objectReferenceValue = aiController;
                turnSo.ApplyModifiedPropertiesWithoutUndo();
            }

            if (selector != null && turnManager != null)
            {
                SerializedObject selSo = new SerializedObject(selector);
                selSo.FindProperty("turnManager").objectReferenceValue = turnManager;
                selSo.ApplyModifiedPropertiesWithoutUndo();
            }

            if (raidController != null && selector != null)
            {
                SerializedObject raidSo = new SerializedObject(raidController);
                raidSo.FindProperty("selector").objectReferenceValue = selector;
                raidSo.ApplyModifiedPropertiesWithoutUndo();
            }

            WireCancelButtonLabel();

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = aiController.gameObject;
            Debug.Log("[Campaign] Feature 8 (Strategic Rival AI) ready! Press Play and click 'End Turn' to watch Rival Syndicate take strategic turns.");
        }

        private static bool EnsureCampaignSceneOpen()
        {
            if (Object.FindFirstObjectByType<CampaignTurnManager>() != null &&
                Object.FindFirstObjectByType<CampaignBaseRaidController>() != null)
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
                if (Object.FindFirstObjectByType<CampaignTurnManager>() != null &&
                    Object.FindFirstObjectByType<CampaignBaseRaidController>() != null)
                {
                    return true;
                }
            }

            EditorUtility.DisplayDialog(
                "Campaign Scene Not Ready",
                "Please run Feature 1–7 setup tools first.",
                "OK");
            return false;
        }

        private static void WireCancelButtonLabel()
        {
            CampaignBaseRaidPanelUI raidPanelUI = Object.FindFirstObjectByType<CampaignBaseRaidPanelUI>();
            GameObject canvasGo = GameObject.Find("CampaignUICanvas");
            if (raidPanelUI == null || canvasGo == null)
            {
                return;
            }

            Transform cancelLabel = canvasGo.transform.Find("BaseRaidModal/RaidCard/ButtonsRow/CancelButton/Label");
            if (cancelLabel == null)
            {
                return;
            }

            TMP_Text cancelTmp = cancelLabel.GetComponent<TMP_Text>();
            if (cancelTmp == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(raidPanelUI);
            so.FindProperty("cancelButtonText").objectReferenceValue = cancelTmp;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

