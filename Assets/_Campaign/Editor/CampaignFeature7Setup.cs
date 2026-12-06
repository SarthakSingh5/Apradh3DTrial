using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Adds Feature 7 (Rival Syndicate Gang Squads on the map and wires modal button text)
    /// into CampaignMap.unity inside Assets/_Campaign/.
    /// </summary>
    public static class CampaignFeature7Setup
    {
        private const string ScenePath = "Assets/_Campaign/Scenes/CampaignMap.unity";
        private const string MaterialsFolder = "Assets/_Campaign/Materials";
        private const string RivalFactionPath = "Assets/_Campaign/Data/Factions/Faction_Rival.asset";

        [MenuItem("Apradh/Campaign/Setup Feature 7 (Rival Squads & Squad Clash)")]
        public static void SetupFeature7InScene()
        {
            if (!EnsureCampaignSceneOpen())
            {
                return;
            }

            CampaignFactionData rivalFaction = AssetDatabase.LoadAssetAtPath<CampaignFactionData>(RivalFactionPath);
            if (rivalFaction == null)
            {
                EditorUtility.DisplayDialog(
                    "Rival Faction Not Found",
                    "Please run 'Apradh > Campaign > Setup Feature 3 (Factions & Base Ownership)' first.",
                    "OK");
                return;
            }

            Material bodyMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_Squad_Body.mat");
            Material poleMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_FlagPole.mat");
            Material bannerMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_FlagBanner.mat");
            Material lineMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_Squad_Line.mat");

            CampaignMapBounds mapBounds = Object.FindFirstObjectByType<CampaignMapBounds>();
            GameObject squadsRoot = GameObject.Find("Squads");
            if (squadsRoot == null)
            {
                squadsRoot = new GameObject("Squads");
            }

            Vector3 varanasiPos = FindBasePositionOrDefault("Varanasi", new Vector3(0f, 0f, 2f));
            Vector3 balliaPos = FindBasePositionOrDefault("Ballia", new Vector3(32f, 0f, 24f));

            CreateOrUpdateRivalSquad(
                squadsRoot.transform,
                "Squad_Rival_01_VaranasiEnforcers",
                "Varanasi Enforcers",
                varanasiPos + new Vector3(-6.2f, 0f, -2.5f),
                rivalFaction,
                mapBounds,
                bodyMat,
                poleMat,
                bannerMat,
                lineMat);

            CreateOrUpdateRivalSquad(
                squadsRoot.transform,
                "Squad_Rival_02_BalliaRaiders",
                "Ballia Raiders",
                balliaPos + new Vector3(-6.2f, 0f, -2.0f),
                rivalFaction,
                mapBounds,
                bodyMat,
                poleMat,
                bannerMat,
                lineMat);

            WireRaidModalConfirmLabel();

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Campaign] Feature 7 (Rival Squads & Squad Clash) ready! Press Play to inspect Rival squads or march Mirzapur Crew into them to clash.");
        }

        private static bool EnsureCampaignSceneOpen()
        {
            if (Object.FindFirstObjectByType<CampaignMapBounds>() != null &&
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
                if (Object.FindFirstObjectByType<CampaignMapBounds>() != null &&
                    Object.FindFirstObjectByType<CampaignBaseRaidController>() != null)
                {
                    return true;
                }
            }

            EditorUtility.DisplayDialog(
                "Campaign Scene Not Ready",
                "Please run Feature 1–6 setup tools first.",
                "OK");
            return false;
        }

        private static Vector3 FindBasePositionOrDefault(string namePart, Vector3 fallback)
        {
            CampaignBaseNode[] bases = Object.FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            for (int i = 0; i < bases.Length; i++)
            {
                if (bases[i] != null && bases[i].BaseName.Contains(namePart))
                {
                    return bases[i].GroundPosition;
                }
            }

            return fallback;
        }

        private static void CreateOrUpdateRivalSquad(
            Transform squadsRoot,
            string goName,
            string displayName,
            Vector3 spawnPos,
            CampaignFactionData rivalFaction,
            CampaignMapBounds mapBounds,
            Material bodyMat,
            Material poleMat,
            Material bannerMat,
            Material lineMat)
        {
            GameObject existing = GameObject.Find(goName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            GameObject squadGo = new GameObject(goName);
            squadGo.transform.SetParent(squadsRoot, false);
            squadGo.transform.position = new Vector3(spawnPos.x, 0f, spawnPos.z);
            squadGo.transform.localScale = Vector3.one;

            BoxCollider tapCollider = squadGo.AddComponent<BoxCollider>();
            tapCollider.center = new Vector3(0f, 1.1f, 0f);
            tapCollider.size = new Vector3(2.8f, 2.2f, 2.8f);

            GameObject visualPivot = new GameObject("VisualPivot");
            visualPivot.transform.SetParent(squadGo.transform, false);
            visualPivot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            CreateCrewMember(visualPivot.transform, "Leader", new Vector3(0f, 0.85f, 0.55f), new Vector3(0.75f, 0.85f, 0.75f), bodyMat);
            CreateCrewMember(visualPivot.transform, "Member_Left", new Vector3(-0.65f, 0.72f, -0.45f), new Vector3(0.62f, 0.72f, 0.62f), bodyMat);
            CreateCrewMember(visualPivot.transform, "Member_Right", new Vector3(0.65f, 0.72f, -0.45f), new Vector3(0.62f, 0.72f, 0.62f), bodyMat);

            Renderer flagRenderer = CreateSquadFlag(visualPivot.transform, poleMat, bannerMat);
            LineRenderer selectionRing = CreateGroundCircleLine(squadGo.transform, "SelectionRing", 0.03f, lineMat);
            LineRenderer rangeRing = CreateGroundCircleLine(squadGo.transform, "MovementRangeRing", 0.025f, lineMat);
            LineRenderer pathLine = CreatePathLine(squadGo.transform, "PathLine", lineMat);

            CampaignGangSquad squad = squadGo.AddComponent<CampaignGangSquad>();
            SerializedObject squadSo = new SerializedObject(squad);
            squadSo.FindProperty("squadName").stringValue = displayName;
            squadSo.FindProperty("ownerFaction").objectReferenceValue = rivalFaction;
            squadSo.FindProperty("maxMovementRange").floatValue = 22f;
            squadSo.FindProperty("remainingMovementRange").floatValue = 22f;
            squadSo.FindProperty("squadRadius").floatValue = 1.4f;
            squadSo.ApplyModifiedPropertiesWithoutUndo();

            CampaignSquadVisual visual = squadGo.AddComponent<CampaignSquadVisual>();
            SerializedObject visualSo = new SerializedObject(visual);
            visualSo.FindProperty("squad").objectReferenceValue = squad;
            visualSo.FindProperty("flagRenderer").objectReferenceValue = flagRenderer;
            visualSo.FindProperty("selectionRingRenderer").objectReferenceValue = selectionRing;
            visualSo.FindProperty("rangeRingRenderer").objectReferenceValue = rangeRing;
            visualSo.ApplyModifiedPropertiesWithoutUndo();

            CampaignSquadMovement movement = squadGo.AddComponent<CampaignSquadMovement>();
            SerializedObject moveSo = new SerializedObject(movement);
            moveSo.FindProperty("squad").objectReferenceValue = squad;
            moveSo.FindProperty("visualPivot").objectReferenceValue = visualPivot.transform;
            moveSo.FindProperty("pathLineRenderer").objectReferenceValue = pathLine;
            moveSo.FindProperty("mapBounds").objectReferenceValue = mapBounds;
            moveSo.ApplyModifiedPropertiesWithoutUndo();

            visual.RefreshVisual();
        }

        private static void WireRaidModalConfirmLabel()
        {
            CampaignBaseRaidPanelUI raidPanelUI = Object.FindFirstObjectByType<CampaignBaseRaidPanelUI>();
            if (raidPanelUI == null)
            {
                return;
            }

            GameObject canvasGo = GameObject.Find("CampaignUICanvas");
            if (canvasGo == null)
            {
                return;
            }

            Transform captureLabel = canvasGo.transform.Find("BaseRaidModal/RaidCard/ButtonsRow/CaptureButton/Label");
            if (captureLabel == null)
            {
                return;
            }

            TMP_Text labelTmp = captureLabel.GetComponent<TMP_Text>();
            if (labelTmp == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(raidPanelUI);
            so.FindProperty("captureButtonText").objectReferenceValue = labelTmp;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateCrewMember(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material bodyMat)
        {
            GameObject figure = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            figure.name = name;
            figure.transform.SetParent(parent, false);
            figure.transform.localPosition = localPos;
            figure.transform.localScale = localScale;
            RemoveCollider(figure);
            if (bodyMat != null)
            {
                figure.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;
            }
        }

        private static Renderer CreateSquadFlag(Transform parent, Material poleMat, Material bannerMat)
        {
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "SquadFlagPole";
            pole.transform.SetParent(parent, false);
            pole.transform.localPosition = new Vector3(0.95f, 1.35f, 0f);
            pole.transform.localScale = new Vector3(0.1f, 1.35f, 0.1f);
            RemoveCollider(pole);
            if (poleMat != null)
            {
                pole.GetComponent<MeshRenderer>().sharedMaterial = poleMat;
            }

            GameObject banner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            banner.name = "SquadFlagBanner";
            banner.transform.SetParent(parent, false);
            banner.transform.localPosition = new Vector3(1.5f, 2.25f, 0f);
            banner.transform.localScale = new Vector3(1.0f, 0.65f, 0.08f);
            RemoveCollider(banner);

            MeshRenderer bannerRenderer = banner.GetComponent<MeshRenderer>();
            if (bannerMat != null)
            {
                bannerRenderer.sharedMaterial = bannerMat;
            }
            return bannerRenderer;
        }

        private static LineRenderer CreateGroundCircleLine(Transform parent, string name, float height, Material lineMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            LineRenderer lr = go.AddComponent<LineRenderer>();
            if (lineMat != null)
            {
                lr.sharedMaterial = lineMat;
            }
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        private static LineRenderer CreatePathLine(Transform parent, string name, Material lineMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            LineRenderer lr = go.AddComponent<LineRenderer>();
            if (lineMat != null)
            {
                lr.sharedMaterial = lineMat;
            }
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }
        }
    }
}

