using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Adds Feature 4 (Player Gang Squad, Movement Range Circle, Path Line, and Squad Panel UI)
    /// into CampaignMap.unity inside Assets/_Campaign/.
    /// </summary>
    public static class CampaignFeature4Setup
    {
        private const string ScenePath = "Assets/_Campaign/Scenes/CampaignMap.unity";
        private const string MaterialsFolder = "Assets/_Campaign/Materials";
        private const string PlayerFactionPath = "Assets/_Campaign/Data/Factions/Faction_Player.asset";

        [MenuItem("Apradh/Campaign/Setup Feature 4 (Gang Squad & Open Movement)")]
        public static void SetupFeature4InScene()
        {
            if (!EnsureCampaignSceneOpen())
            {
                return;
            }

            EnsureFolder("Assets/_Campaign");
            EnsureFolder(MaterialsFolder);

            CampaignFactionData playerFaction = FindPlayerFaction();
            if (playerFaction == null)
            {
                EditorUtility.DisplayDialog(
                    "Player Faction Not Found",
                    "Please run 'Apradh > Campaign > Setup Feature 3 (Factions & Base Ownership)' first.",
                    "OK");
                return;
            }

            Material bodyMat = CreateOrUpdateLitMaterial($"{MaterialsFolder}/M_Squad_Body.mat", new Color(0.20f, 0.23f, 0.28f), 0.2f);
            Material poleMat = CreateOrUpdateLitMaterial($"{MaterialsFolder}/M_FlagPole.mat", new Color(0.20f, 0.18f, 0.17f), 0.2f);
            Material bannerMat = CreateOrUpdateLitMaterial($"{MaterialsFolder}/M_FlagBanner.mat", Color.white, 0.15f);
            Material lineMat = CreateOrUpdateLineMaterial($"{MaterialsFolder}/M_Squad_Line.mat");

            CampaignMapBounds mapBounds = Object.FindFirstObjectByType<CampaignMapBounds>();
            CreateOrUpdateStarterSquad(playerFaction, mapBounds, bodyMat, poleMat, bannerMat, lineMat);
            EnsureSquadPanelUI();

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Campaign] Feature 4 (Gang Squad & Open Movement) ready! Press Play, click Mirzapur Crew, then click inside the green range circle to march.");
        }

        private static bool EnsureCampaignSceneOpen()
        {
            if (Object.FindFirstObjectByType<CampaignMapBounds>() != null &&
                Object.FindFirstObjectByType<CampaignBaseSelector>() != null)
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
                    Object.FindFirstObjectByType<CampaignBaseSelector>() != null)
                {
                    return true;
                }
            }

            EditorUtility.DisplayDialog(
                "Campaign Scene Not Ready",
                "Please run Feature 1, 2, and 3 setup tools first.",
                "OK");
            return false;
        }

        private static CampaignFactionData FindPlayerFaction()
        {
            CampaignFactionData player = AssetDatabase.LoadAssetAtPath<CampaignFactionData>(PlayerFactionPath);
            if (player != null)
            {
                return player;
            }

            string[] guids = AssetDatabase.FindAssets("t:CampaignFactionData", new[] { "Assets/_Campaign" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                CampaignFactionData candidate = AssetDatabase.LoadAssetAtPath<CampaignFactionData>(path);
                if (candidate != null && candidate.IsPlayerControlled)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static void CreateOrUpdateStarterSquad(
            CampaignFactionData playerFaction,
            CampaignMapBounds mapBounds,
            Material bodyMat,
            Material poleMat,
            Material bannerMat,
            Material lineMat)
        {
            GameObject squadGo = GameObject.Find("Squad_01_MirzapurCrew");
            if (squadGo != null)
            {
                Object.DestroyImmediate(squadGo);
            }

            GameObject squadsRoot = GameObject.Find("Squads");
            if (squadsRoot == null)
            {
                squadsRoot = new GameObject("Squads");
            }

            Vector3 spawnPos = new Vector3(-15f, 0f, -14f);
            CampaignBaseNode[] bases = Object.FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            for (int i = 0; i < bases.Length; i++)
            {
                if (bases[i].OwnerFaction == playerFaction)
                {
                    spawnPos = bases[i].GroundPosition + new Vector3(6.5f, 0f, 0f);
                    break;
                }
            }

            squadGo = new GameObject("Squad_01_MirzapurCrew");
            squadGo.transform.SetParent(squadsRoot.transform, false);
            squadGo.transform.position = spawnPos;
            squadGo.transform.localScale = Vector3.one;

            BoxCollider tapCollider = squadGo.AddComponent<BoxCollider>();
            tapCollider.center = new Vector3(0f, 1.1f, 0f);
            tapCollider.size = new Vector3(2.8f, 2.2f, 2.8f);

            // Visual pivot (rotates toward movement direction)
            GameObject visualPivot = new GameObject("VisualPivot");
            visualPivot.transform.SetParent(squadGo.transform, false);

            CreateCrewMember(visualPivot.transform, "Leader", new Vector3(0f, 0.85f, 0.55f), new Vector3(0.75f, 0.85f, 0.75f), bodyMat);
            CreateCrewMember(visualPivot.transform, "Member_Left", new Vector3(-0.65f, 0.72f, -0.45f), new Vector3(0.62f, 0.72f, 0.62f), bodyMat);
            CreateCrewMember(visualPivot.transform, "Member_Right", new Vector3(0.65f, 0.72f, -0.45f), new Vector3(0.62f, 0.72f, 0.62f), bodyMat);

            Renderer flagRenderer = CreateSquadFlag(visualPivot.transform, poleMat, bannerMat);

            // Ground rings & path line
            LineRenderer selectionRing = CreateGroundCircleLine(squadGo.transform, "SelectionRing", 0.03f, lineMat);
            LineRenderer rangeRing = CreateGroundCircleLine(squadGo.transform, "MovementRangeRing", 0.025f, lineMat);
            LineRenderer pathLine = CreatePathLine(squadGo.transform, "PathLine", lineMat);

            CampaignGangSquad squad = squadGo.AddComponent<CampaignGangSquad>();
            SerializedObject squadSo = new SerializedObject(squad);
            squadSo.FindProperty("squadName").stringValue = "Mirzapur Crew";
            squadSo.FindProperty("ownerFaction").objectReferenceValue = playerFaction;
            squadSo.FindProperty("maxMovementRange").floatValue = 24f;
            squadSo.FindProperty("remainingMovementRange").floatValue = 24f;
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
            Selection.activeGameObject = squadGo;
        }

        private static void CreateCrewMember(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material bodyMat)
        {
            GameObject figure = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            figure.name = name;
            figure.transform.SetParent(parent, false);
            figure.transform.localPosition = localPos;
            figure.transform.localScale = localScale;
            RemoveCollider(figure);
            figure.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;
        }

        private static Renderer CreateSquadFlag(Transform parent, Material poleMat, Material bannerMat)
        {
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "SquadFlagPole";
            pole.transform.SetParent(parent, false);
            pole.transform.localPosition = new Vector3(0.95f, 1.35f, 0f);
            pole.transform.localScale = new Vector3(0.1f, 1.35f, 0.1f);
            RemoveCollider(pole);
            pole.GetComponent<MeshRenderer>().sharedMaterial = poleMat;

            GameObject banner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            banner.name = "SquadFlagBanner";
            banner.transform.SetParent(parent, false);
            banner.transform.localPosition = new Vector3(1.5f, 2.25f, 0f);
            banner.transform.localScale = new Vector3(1.0f, 0.65f, 0.08f);
            RemoveCollider(banner);

            MeshRenderer bannerRenderer = banner.GetComponent<MeshRenderer>();
            bannerRenderer.sharedMaterial = bannerMat;
            return bannerRenderer;
        }

        private static LineRenderer CreateGroundCircleLine(Transform parent, string name, float height, Material lineMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = lineMat;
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
            lr.sharedMaterial = lineMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        private static void EnsureSquadPanelUI()
        {
            GameObject canvasGo = GameObject.Find("CampaignUICanvas");
            if (canvasGo == null)
            {
                Debug.LogWarning("[Campaign] CampaignUICanvas not found; please run Feature 3 setup first.");
                return;
            }

            Transform existingPanel = canvasGo.transform.Find("SquadPanel");
            if (existingPanel != null)
            {
                Object.DestroyImmediate(existingPanel.gameObject);
            }

            CampaignSquadPanelUI existingController = canvasGo.GetComponent<CampaignSquadPanelUI>();
            if (existingController != null)
            {
                Object.DestroyImmediate(existingController);
            }

            CampaignBaseSelector selector = Object.FindFirstObjectByType<CampaignBaseSelector>();

            GameObject panelGo = CreateUIObject("SquadPanel", canvasGo.transform);
            Image panelBg = panelGo.AddComponent<Image>();
            panelBg.color = new Color(0.10f, 0.13f, 0.16f, 0.94f);

            RectTransform panelRect = panelGo.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 24f);
            panelRect.sizeDelta = new Vector2(880f, 214f);

            GameObject badgeGo = CreateUIObject("FactionBadge", panelGo.transform);
            Image badgeImage = badgeGo.AddComponent<Image>();
            badgeImage.color = Color.white;
            RectTransform badgeRect = badgeGo.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0f, 1f);
            badgeRect.anchorMax = new Vector2(0f, 1f);
            badgeRect.pivot = new Vector2(0f, 1f);
            badgeRect.anchoredPosition = new Vector2(28f, -20f);
            badgeRect.sizeDelta = new Vector2(14f, 68f);

            TMP_Text titleText = CreateTMPText(
                "SquadTitleText",
                panelGo.transform,
                "Mirzapur Crew",
                32f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.MidlineLeft);
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.offsetMin = new Vector2(54f, -60f);
            titleRect.offsetMax = new Vector2(-88f, -16f);

            TMP_Text ownerText = CreateTMPText(
                "FactionOwnerText",
                panelGo.transform,
                "Faction: Your Gang",
                21f,
                FontStyles.Bold,
                new Color(0.88f, 0.90f, 0.94f, 1f),
                TextAlignmentOptions.MidlineLeft);
            RectTransform ownerRect = ownerText.rectTransform;
            ownerRect.anchorMin = new Vector2(0f, 1f);
            ownerRect.anchorMax = new Vector2(1f, 1f);
            ownerRect.pivot = new Vector2(0.5f, 1f);
            ownerRect.offsetMin = new Vector2(54f, -92f);
            ownerRect.offsetMax = new Vector2(-88f, -62f);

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

            TMP_Text movementText = CreateTMPText(
                "MovementRangeText",
                panelGo.transform,
                "Movement: 24.0 / 24.0",
                20f,
                FontStyles.Normal,
                new Color(0.35f, 0.92f, 0.68f, 1f),
                TextAlignmentOptions.MidlineLeft);
            RectTransform moveRect = movementText.rectTransform;
            moveRect.anchorMin = new Vector2(0f, 1f);
            moveRect.anchorMax = new Vector2(1f, 1f);
            moveRect.pivot = new Vector2(0.5f, 1f);
            moveRect.offsetMin = new Vector2(28f, -134f);
            moveRect.offsetMax = new Vector2(-28f, -102f);

            Button resetMoveBtn = CreateUIButton(
                "ResetMoveButton",
                panelGo.transform,
                "Reset Move (Test)",
                new Color(0.22f, 0.44f, 0.36f, 1f),
                21f);
            RectTransform resetRect = resetMoveBtn.GetComponent<RectTransform>();
            resetRect.anchorMin = new Vector2(0f, 0f);
            resetRect.anchorMax = new Vector2(0f, 0f);
            resetRect.pivot = new Vector2(0f, 0f);
            resetRect.anchoredPosition = new Vector2(28f, 18f);
            resetRect.sizeDelta = new Vector2(250f, 52f);

            CampaignSquadPanelUI squadPanelUI = canvasGo.AddComponent<CampaignSquadPanelUI>();
            SerializedObject so = new SerializedObject(squadPanelUI);
            so.FindProperty("selector").objectReferenceValue = selector;
            so.FindProperty("panelRoot").objectReferenceValue = panelGo;
            so.FindProperty("squadTitleText").objectReferenceValue = titleText;
            so.FindProperty("factionOwnerText").objectReferenceValue = ownerText;
            so.FindProperty("factionBadgeImage").objectReferenceValue = badgeImage;
            so.FindProperty("movementRangeText").objectReferenceValue = movementText;
            so.FindProperty("resetMoveButton").objectReferenceValue = resetMoveBtn;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            panelGo.SetActive(false);
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }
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

        private static Material CreateOrUpdateLitMaterial(string assetPath, Color color, float smoothness)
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

        private static Material CreateOrUpdateLineMaterial(string assetPath)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null)
                {
                    shader = Shader.Find("Universal Render Pipeline/Unlit");
                }

                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", Color.white);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", Color.white);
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

