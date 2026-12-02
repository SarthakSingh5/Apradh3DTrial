using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Adds Feature 3 (Faction ScriptableObjects, Faction Flag Poles, Ground Border Rings,
    /// and Base Panel Owner display) into CampaignMap.unity inside Assets/_Campaign/.
    /// </summary>
    public static class CampaignFeature3Setup
    {
        private const string ScenePath = "Assets/_Campaign/Scenes/CampaignMap.unity";
        private const string DataFolder = "Assets/_Campaign/Data";
        private const string FactionsFolder = "Assets/_Campaign/Data/Factions";
        private const string MaterialsFolder = "Assets/_Campaign/Materials";

        [MenuItem("Apradh/Campaign/Setup Feature 3 (Factions & Base Ownership)")]
        public static void SetupFeature3InScene()
        {
            if (!EnsureCampaignSceneOpen())
            {
                return;
            }

            EnsureFolder("Assets/_Campaign");
            EnsureFolder(DataFolder);
            EnsureFolder(FactionsFolder);
            EnsureFolder(MaterialsFolder);

            CampaignFactionData playerFaction = CreateOrLoadFaction(
                $"{FactionsFolder}/Faction_Player.asset",
                "player",
                "Your Gang",
                new Color(0.16f, 0.74f, 0.46f),
                true);

            CampaignFactionData rivalFaction = CreateOrLoadFaction(
                $"{FactionsFolder}/Faction_Rival.asset",
                "rival",
                "Rival Syndicate",
                new Color(0.85f, 0.24f, 0.22f),
                false);

            CampaignFactionData neutralFaction = CreateOrLoadFaction(
                $"{FactionsFolder}/Faction_Neutral.asset",
                "neutral",
                "Independent",
                new Color(0.62f, 0.64f, 0.68f),
                false);

            Material neutralBaseMat = CreateOrUpdateLitMaterial($"{MaterialsFolder}/M_Base_Greybox.mat", new Color(0.46f, 0.44f, 0.41f), 0.15f);
            Material poleMat = CreateOrUpdateLitMaterial($"{MaterialsFolder}/M_FlagPole.mat", new Color(0.20f, 0.18f, 0.17f), 0.2f);
            Material bannerMat = CreateOrUpdateLitMaterial($"{MaterialsFolder}/M_FlagBanner.mat", Color.white, 0.15f);
            Material ringMat = CreateOrUpdateRingMaterial($"{MaterialsFolder}/M_OwnershipRing.mat");

            SetupAllBases(playerFaction, rivalFaction, neutralFaction, neutralBaseMat, poleMat, bannerMat, ringMat);
            EnsureUISupportsFactionDisplay();

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Campaign] Feature 3 (Factions, Flag Poles & Ground Rings) applied! Press Play to inspect ownership and select bases.");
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
                "Please run Feature 1 & Feature 2 setup first.",
                "OK");
            return false;
        }

        private static CampaignFactionData CreateOrLoadFaction(
            string assetPath,
            string id,
            string displayName,
            Color color,
            bool isPlayer)
        {
            CampaignFactionData existing = AssetDatabase.LoadAssetAtPath<CampaignFactionData>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            CampaignFactionData faction = ScriptableObject.CreateInstance<CampaignFactionData>();
            AssetDatabase.CreateAsset(faction, assetPath);

            SerializedObject so = new SerializedObject(faction);
            so.FindProperty("factionId").stringValue = id;
            so.FindProperty("factionName").stringValue = displayName;
            so.FindProperty("factionColor").colorValue = color;
            so.FindProperty("isPlayerControlled").boolValue = isPlayer;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(faction);
            return faction;
        }

        private static void SetupAllBases(
            CampaignFactionData playerFaction,
            CampaignFactionData rivalFaction,
            CampaignFactionData neutralFaction,
            Material neutralBaseMat,
            Material poleMat,
            Material bannerMat,
            Material ringMat)
        {
            CampaignBaseNode[] bases = Object.FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            System.Array.Sort(bases, (a, b) => string.CompareOrdinal(a.name, b.name));

            for (int i = 0; i < bases.Length; i++)
            {
                CampaignBaseNode baseNode = bases[i];
                float baseHeight = NormalizeBaseHierarchy(baseNode, neutralBaseMat);

                Renderer flagRenderer = EnsureFlagRig(baseNode.transform, baseHeight, poleMat, bannerMat);
                LineRenderer ringRenderer = EnsureGroundRing(baseNode.transform, ringMat);

                CampaignBaseOwnershipVisual visual = baseNode.GetComponent<CampaignBaseOwnershipVisual>();
                if (visual == null)
                {
                    visual = baseNode.gameObject.AddComponent<CampaignBaseOwnershipVisual>();
                }

                SerializedObject visualSo = new SerializedObject(visual);
                visualSo.FindProperty("baseNode").objectReferenceValue = baseNode;
                visualSo.FindProperty("flagRenderer").objectReferenceValue = flagRenderer;
                visualSo.FindProperty("groundRingRenderer").objectReferenceValue = ringRenderer;
                visualSo.ApplyModifiedPropertiesWithoutUndo();

                if (baseNode.OwnerFaction == null)
                {
                    CampaignFactionData assigned = PickDefaultFaction(baseNode.BaseName, i, playerFaction, rivalFaction, neutralFaction);
                    SerializedObject nodeSo = new SerializedObject(baseNode);
                    nodeSo.FindProperty("ownerFaction").objectReferenceValue = assigned;
                    nodeSo.ApplyModifiedPropertiesWithoutUndo();
                }

                visual.RefreshVisual();
                EditorUtility.SetDirty(baseNode.gameObject);
            }
        }

        private static float NormalizeBaseHierarchy(CampaignBaseNode baseNode, Material neutralBaseMat)
        {
            MeshFilter rootMeshFilter = baseNode.GetComponent<MeshFilter>();
            MeshRenderer rootRenderer = baseNode.GetComponent<MeshRenderer>();

            if (rootMeshFilter != null && rootRenderer != null)
            {
                Vector3 oldScale = baseNode.transform.localScale;
                Mesh mesh = rootMeshFilter.sharedMesh;

                Transform modelTransform = baseNode.transform.Find("Model");
                GameObject modelGo = modelTransform != null ? modelTransform.gameObject : new GameObject("Model");
                modelGo.transform.SetParent(baseNode.transform, false);
                modelGo.transform.localPosition = new Vector3(0f, oldScale.y * 0.5f, 0f);
                modelGo.transform.localRotation = Quaternion.identity;
                modelGo.transform.localScale = oldScale;

                MeshFilter modelMf = modelGo.GetComponent<MeshFilter>();
                if (modelMf == null)
                {
                    modelMf = modelGo.AddComponent<MeshFilter>();
                }
                modelMf.sharedMesh = mesh;

                MeshRenderer modelMr = modelGo.GetComponent<MeshRenderer>();
                if (modelMr == null)
                {
                    modelMr = modelGo.AddComponent<MeshRenderer>();
                }
                modelMr.sharedMaterial = neutralBaseMat;

                Object.DestroyImmediate(rootRenderer);
                Object.DestroyImmediate(rootMeshFilter);

                Vector3 pos = baseNode.transform.position;
                baseNode.transform.position = new Vector3(pos.x, 0f, pos.z);
                baseNode.transform.localScale = Vector3.one;

                BoxCollider rootCollider = baseNode.GetComponent<BoxCollider>();
                if (rootCollider == null)
                {
                    rootCollider = baseNode.gameObject.AddComponent<BoxCollider>();
                }
                rootCollider.center = new Vector3(0f, oldScale.y * 0.5f, 0f);
                rootCollider.size = oldScale;

                SerializedObject nodeSo = new SerializedObject(baseNode);
                nodeSo.FindProperty("overrideFootprintSize").vector2Value = new Vector2(oldScale.x, oldScale.z);
                nodeSo.ApplyModifiedPropertiesWithoutUndo();

                return oldScale.y;
            }

            BoxCollider existingCollider = baseNode.GetComponent<BoxCollider>();
            return existingCollider != null ? existingCollider.size.y : 2.5f;
        }

        private static Renderer EnsureFlagRig(Transform baseRoot, float baseHeight, Material poleMat, Material bannerMat)
        {
            Transform rig = baseRoot.Find("FlagRig");
            if (rig == null)
            {
                GameObject rigGo = new GameObject("FlagRig");
                rig = rigGo.transform;
                rig.SetParent(baseRoot, false);
            }

            rig.localPosition = new Vector3(0f, baseHeight, 0f);
            rig.localRotation = Quaternion.identity;
            rig.localScale = Vector3.one;

            Transform pole = rig.Find("Pole");
            if (pole == null)
            {
                GameObject poleGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                poleGo.name = "Pole";
                pole = poleGo.transform;
                pole.SetParent(rig, false);
                RemoveCollider(poleGo);
            }
            pole.localPosition = new Vector3(0f, 1.3f, 0f);
            pole.localScale = new Vector3(0.14f, 1.3f, 0.14f);
            pole.GetComponent<MeshRenderer>().sharedMaterial = poleMat;

            Transform banner = rig.Find("Banner");
            if (banner == null)
            {
                GameObject bannerGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bannerGo.name = "Banner";
                banner = bannerGo.transform;
                banner.SetParent(rig, false);
                RemoveCollider(bannerGo);
            }
            banner.localPosition = new Vector3(0.75f, 2.05f, 0f);
            banner.localScale = new Vector3(1.4f, 0.85f, 0.1f);

            MeshRenderer bannerRenderer = banner.GetComponent<MeshRenderer>();
            bannerRenderer.sharedMaterial = bannerMat;
            return bannerRenderer;
        }

        private static LineRenderer EnsureGroundRing(Transform baseRoot, Material ringMat)
        {
            Transform ringTransform = baseRoot.Find("GroundRing");
            if (ringTransform == null)
            {
                GameObject ringGo = new GameObject("GroundRing");
                ringTransform = ringGo.transform;
                ringTransform.SetParent(baseRoot, false);
            }

            ringTransform.localPosition = new Vector3(0f, 0.02f, 0f);
            ringTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringTransform.localScale = Vector3.one;

            LineRenderer lr = ringTransform.GetComponent<LineRenderer>();
            if (lr == null)
            {
                lr = ringTransform.gameObject.AddComponent<LineRenderer>();
            }

            lr.sharedMaterial = ringMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private static CampaignFactionData PickDefaultFaction(
            string baseName,
            int index,
            CampaignFactionData player,
            CampaignFactionData rival,
            CampaignFactionData neutral)
        {
            if (baseName.Contains("Mirzapur") || index == 0)
            {
                return player;
            }

            if (baseName.Contains("Varanasi") || baseName.Contains("Ballia") || baseName.Contains("Ghazipur"))
            {
                return rival;
            }

            return neutral;
        }

        private static void EnsureUISupportsFactionDisplay()
        {
            EventSystem eventSystem = Object.FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                eventSystem = esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }

            CampaignBaseSelector selector = Object.FindFirstObjectByType<CampaignBaseSelector>();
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

            GameObject panelGo = CreateUIObject("BasePanel", canvasGo.transform);
            Image panelBg = panelGo.AddComponent<Image>();
            panelBg.color = new Color(0.11f, 0.12f, 0.15f, 0.94f);

            RectTransform panelRect = panelGo.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 24f);
            panelRect.sizeDelta = new Vector2(880f, 268f);

            // Faction color badge strip on left of header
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
            titleRect.offsetMin = new Vector2(54f, -60f);
            titleRect.offsetMax = new Vector2(-88f, -16f);

            TMP_Text ownerText = CreateTMPText(
                "FactionOwnerText",
                panelGo.transform,
                "Owner: Unclaimed",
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

            TMP_Text subtitleText = CreateTMPText(
                "BaseSubtitleText",
                panelGo.transform,
                "Base Placeholder — Features will be added here step by step.",
                19f,
                FontStyles.Normal,
                new Color(0.78f, 0.80f, 0.84f, 1f),
                TextAlignmentOptions.MidlineLeft);
            RectTransform subtitleRect = subtitleText.rectTransform;
            subtitleRect.anchorMin = new Vector2(0f, 1f);
            subtitleRect.anchorMax = new Vector2(1f, 1f);
            subtitleRect.pivot = new Vector2(0.5f, 1f);
            subtitleRect.offsetMin = new Vector2(28f, -130f);
            subtitleRect.offsetMax = new Vector2(-28f, -100f);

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
            statusRect.offsetMin = new Vector2(28f, -162f);
            statusRect.offsetMax = new Vector2(-28f, -134f);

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

            CampaignBasePanelUI panelUI = canvasGo.AddComponent<CampaignBasePanelUI>();
            SerializedObject so = new SerializedObject(panelUI);
            so.FindProperty("baseSelector").objectReferenceValue = selector;
            so.FindProperty("panelRoot").objectReferenceValue = panelGo;
            so.FindProperty("baseTitleText").objectReferenceValue = titleText;
            so.FindProperty("baseSubtitleText").objectReferenceValue = subtitleText;
            so.FindProperty("factionOwnerText").objectReferenceValue = ownerText;
            so.FindProperty("factionBadgeImage").objectReferenceValue = badgeImage;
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

        private static Material CreateOrUpdateRingMaterial(string assetPath)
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

