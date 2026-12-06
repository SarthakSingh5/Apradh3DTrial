using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Sets up the unified 20-card Total War Army & General-as-Unit system
    /// (4 Gun Types, Generals inside 20-card trays, Long-Press split/march/merge,
    /// and clean 10x2 card grid UIs) in CampaignMap.unity inside Assets/_Campaign/.
    /// </summary>
    public static class CampaignFeature12Setup
    {
        private const string ScenePath = "Assets/_Campaign/Scenes/CampaignMap.unity";
        private const string UnitsFolder = "Assets/_Campaign/Data/Units";
        private const string PrefabsFolder = "Assets/_Campaign/Prefabs";
        private const string SquadPrefabPath = "Assets/_Campaign/Prefabs/PlayerGangSquad.prefab";
        private const string PlayerFactionPath = "Assets/_Campaign/Data/Factions/Faction_Player.asset";
        private const string RivalFactionPath = "Assets/_Campaign/Data/Factions/Faction_Rival.asset";

        [MenuItem("Apradh/Campaign/Setup Feature 12 (20-Card Total War Army System)")]
        public static void SetupFeature12InScene()
        {
            if (!EnsureCampaignSceneOpen())
            {
                return;
            }

            EnsureFolder("Assets/_Campaign");
            EnsureFolder("Assets/_Campaign/Data");
            EnsureFolder(UnitsFolder);
            EnsureFolder(PrefabsFolder);

            CampaignFactionData playerFaction = AssetDatabase.LoadAssetAtPath<CampaignFactionData>(PlayerFactionPath);
            CampaignFactionData rivalFaction = AssetDatabase.LoadAssetAtPath<CampaignFactionData>(RivalFactionPath);
            if (playerFaction == null || rivalFaction == null)
            {
                EditorUtility.DisplayDialog("Factions Missing", "Please run Feature 3 setup first.", "OK");
                return;
            }

            CampaignUnitTypeData handgun = CreateOrUpdateUnitType(
                $"{UnitsFolder}/Unit_Handgun.asset", "handgun", "Handgun", "HG", 120, 10, 26f, new Color(0.28f, 0.48f, 0.36f, 1f));
            CampaignUnitTypeData shotgun = CreateOrUpdateUnitType(
                $"{UnitsFolder}/Unit_Shotgun.asset", "shotgun", "Shotgun", "SG", 200, 18, 24f, new Color(0.72f, 0.44f, 0.22f, 1f));
            CampaignUnitTypeData smg = CreateOrUpdateUnitType(
                $"{UnitsFolder}/Unit_SMG.asset", "smg", "SMG", "SMG", 260, 24, 25f, new Color(0.26f, 0.44f, 0.66f, 1f));
            CampaignUnitTypeData assaultRifle = CreateOrUpdateUnitType(
                $"{UnitsFolder}/Unit_AssaultRifle.asset", "assault_rifle", "Assault Rifle", "AR", 360, 34, 22f, new Color(0.70f, 0.24f, 0.28f, 1f));

            CampaignGeneral guddu = new CampaignGeneral("player_fam_guddu", "Guddu Bhaiya", true, 12, 25f, playerFaction);
            CampaignGeneral golu = new CampaignGeneral("player_fam_golu", "Golu Gupta", true, 15, 27f, playerFaction);
            CampaignGeneral munna = new CampaignGeneral("rival_fam_munna", "Munna Bhaiya", true, 16, 24f, rivalFaction);
            CampaignGeneral sharad = new CampaignGeneral("rival_fam_sharad", "Sharad Shukla", true, 12, 26f, rivalFaction);

            CampaignFactionRoster factionRoster = CreateOrUpdateFactionRoster(playerFaction, rivalFaction, guddu, golu, munna, sharad);
            ReseedBases(handgun, shotgun, smg, assaultRifle, golu);
            ReseedSquads(handgun, shotgun, smg, guddu, munna, sharad);

            CampaignGangSquad squadPrefab = CreateOrUpdateSquadPrefab();
            CampaignBaseRecruitmentController recruitController = EnsureRecruitmentController(factionRoster, squadPrefab);
            CampaignBaseRaidController raidController = EnsureRaidController(recruitController);

            CleanObsoleteModalsFromCanvas();
            RebuildBasePanel(factionRoster, recruitController);
            RebuildSquadPanel();
            WireSelectorAndTurnManager(factionRoster, recruitController, raidController);

            Scene activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Campaign] Feature 12 (20-Card Total War Army & General-as-Unit System) ready! Long-press (or Shift+Click) cards, then tap anywhere on the map to split & march/merge.");
        }

        private static bool EnsureCampaignSceneOpen()
        {
            if (Object.FindFirstObjectByType<CampaignTurnManager>() != null &&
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
                if (Object.FindFirstObjectByType<CampaignTurnManager>() != null &&
                    GameObject.Find("CampaignUICanvas") != null)
                {
                    return true;
                }
            }

            EditorUtility.DisplayDialog("Campaign Scene Not Ready", "Please run Feature 1–8 setup tools first.", "OK");
            return false;
        }

        private static CampaignUnitTypeData CreateOrUpdateUnitType(
            string assetPath,
            string id,
            string displayName,
            string shortTag,
            int cost,
            int power,
            float movementPointsPerTurn,
            Color cardColor)
        {
            CampaignUnitTypeData data = AssetDatabase.LoadAssetAtPath<CampaignUnitTypeData>(assetPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<CampaignUnitTypeData>();
                AssetDatabase.CreateAsset(data, assetPath);
            }

            SerializedObject so = new SerializedObject(data);
            so.FindProperty("unitId").stringValue = id;
            so.FindProperty("unitName").stringValue = displayName;
            so.FindProperty("shortTag").stringValue = shortTag;
            so.FindProperty("recruitCost").intValue = cost;
            so.FindProperty("combatPower").intValue = power;
            so.FindProperty("movementPointsPerTurn").floatValue = movementPointsPerTurn;
            so.FindProperty("cardColor").colorValue = cardColor;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(data);
            return data;
        }

        private static CampaignFactionRoster CreateOrUpdateFactionRoster(
            CampaignFactionData playerFaction,
            CampaignFactionData rivalFaction,
            CampaignGeneral guddu,
            CampaignGeneral golu,
            CampaignGeneral munna,
            CampaignGeneral sharad)
        {
            CampaignFactionRoster roster = Object.FindFirstObjectByType<CampaignFactionRoster>();
            if (roster == null)
            {
                GameObject go = new GameObject("CampaignFactionRoster");
                roster = go.AddComponent<CampaignFactionRoster>();
            }

            SerializedObject so = new SerializedObject(roster);
            so.FindProperty("incomePerOwnedBase").intValue = 300;
            so.FindProperty("hireNormalGeneralCost").intValue = 300;

            SerializedProperty statesProp = so.FindProperty("factionStates");
            statesProp.arraySize = 2;

            SerializedProperty pState = statesProp.GetArrayElementAtIndex(0);
            pState.FindPropertyRelative("faction").objectReferenceValue = playerFaction;
            pState.FindPropertyRelative("cash").intValue = 1000;
            SerializedProperty pGens = pState.FindPropertyRelative("generals");
            pGens.arraySize = 2;
            WriteGeneralProp(pGens.GetArrayElementAtIndex(0), guddu);
            WriteGeneralProp(pGens.GetArrayElementAtIndex(1), golu);

            SerializedProperty rState = statesProp.GetArrayElementAtIndex(1);
            rState.FindPropertyRelative("faction").objectReferenceValue = rivalFaction;
            rState.FindPropertyRelative("cash").intValue = 1000;
            SerializedProperty rGens = rState.FindPropertyRelative("generals");
            rGens.arraySize = 2;
            WriteGeneralProp(rGens.GetArrayElementAtIndex(0), munna);
            WriteGeneralProp(rGens.GetArrayElementAtIndex(1), sharad);

            so.ApplyModifiedPropertiesWithoutUndo();
            return roster;
        }

        private static void WriteGeneralProp(SerializedProperty prop, CampaignGeneral gen)
        {
            prop.FindPropertyRelative("generalId").stringValue = gen.GeneralId;
            prop.FindPropertyRelative("generalName").stringValue = gen.GeneralName;
            prop.FindPropertyRelative("isFamilyMember").boolValue = gen.IsFamilyMember;
            prop.FindPropertyRelative("powerBonus").intValue = gen.PowerBonus;
            prop.FindPropertyRelative("movementPointsPerTurn").floatValue = gen.MovementPointsPerTurn;
            prop.FindPropertyRelative("remainingMovement").floatValue = gen.RemainingMovement;
            prop.FindPropertyRelative("ownerFaction").objectReferenceValue = gen.OwnerFaction;
        }

        private static void ReseedBases(
            CampaignUnitTypeData handgun,
            CampaignUnitTypeData shotgun,
            CampaignUnitTypeData smg,
            CampaignUnitTypeData assaultRifle,
            CampaignGeneral playerBaseGeneral)
        {
            CampaignBaseNode[] bases = Object.FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            for (int i = 0; i < bases.Length; i++)
            {
                CampaignBaseNode baseNode = bases[i];
                if (baseNode == null) continue;

                SerializedObject so = new SerializedObject(baseNode);
                SerializedProperty poolProp = so.FindProperty("recruitableUnitTypes");
                poolProp.arraySize = 4;
                poolProp.GetArrayElementAtIndex(0).objectReferenceValue = handgun;
                poolProp.GetArrayElementAtIndex(1).objectReferenceValue = shotgun;
                poolProp.GetArrayElementAtIndex(2).objectReferenceValue = smg;
                poolProp.GetArrayElementAtIndex(3).objectReferenceValue = assaultRifle;
                so.ApplyModifiedPropertiesWithoutUndo();

                baseNode.Garrison.SetMaxTotalUnits(CampaignUnitRoster.DefaultMaxCapacity);
                baseNode.Garrison.Clear();

                if (baseNode.IsPlayerOwned)
                {
                    baseNode.Garrison.TryAddGeneralUnit(playerBaseGeneral);
                    baseNode.Garrison.TryAddUnit(handgun, 2);
                    baseNode.Garrison.TryAddUnit(shotgun, 1);
                }
                else if (baseNode.OwnerFaction != null && baseNode.OwnerFaction.FactionId == "rival")
                {
                    baseNode.Garrison.TryAddUnit(handgun, 2);
                    baseNode.Garrison.TryAddUnit(smg, 1);
                }
                else
                {
                    baseNode.Garrison.TryAddUnit(handgun, 2);
                }

                EditorUtility.SetDirty(baseNode);
            }
        }

        private static void ReseedSquads(
            CampaignUnitTypeData handgun,
            CampaignUnitTypeData shotgun,
            CampaignUnitTypeData smg,
            CampaignGeneral guddu,
            CampaignGeneral munna,
            CampaignGeneral sharad)
        {
            CampaignGangSquad[] squads = Object.FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            System.Array.Sort(squads, (a, b) => string.CompareOrdinal(a.name, b.name));

            int rivalIdx = 0;
            for (int i = 0; i < squads.Length; i++)
            {
                CampaignGangSquad squad = squads[i];
                if (squad == null) continue;

                squad.UnitRoster.SetMaxTotalUnits(CampaignUnitRoster.DefaultMaxCapacity);
                squad.UnitRoster.Clear();

                if (squad.CanPlayerControl)
                {
                    squad.UnitRoster.TryAddGeneralUnit(guddu);
                    squad.UnitRoster.TryAddUnit(handgun, 2);
                    squad.UnitRoster.TryAddUnit(shotgun, 1);
                }
                else
                {
                    CampaignGeneral rivalGen = rivalIdx == 0 ? munna : sharad;
                    rivalIdx++;
                    squad.UnitRoster.TryAddGeneralUnit(rivalGen);
                    squad.UnitRoster.TryAddUnit(handgun, 2);
                    squad.UnitRoster.TryAddUnit(smg, 1);
                }

                squad.RecalculateMovementBudget(false);
                EditorUtility.SetDirty(squad);
            }
        }

        private static CampaignGangSquad CreateOrUpdateSquadPrefab()
        {
            CampaignGangSquad sourceSquad = null;
            CampaignGangSquad[] squads = Object.FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            for (int i = 0; i < squads.Length; i++)
            {
                if (squads[i] != null && squads[i].CanPlayerControl)
                {
                    sourceSquad = squads[i];
                    break;
                }
            }

            if (sourceSquad == null)
            {
                return AssetDatabase.LoadAssetAtPath<CampaignGangSquad>(SquadPrefabPath);
            }

            GameObject tempClone = Object.Instantiate(sourceSquad.gameObject);
            tempClone.name = "PlayerGangSquad";

            CampaignGangSquad cloneSquad = tempClone.GetComponent<CampaignGangSquad>();
            cloneSquad.UnitRoster.Clear();
            cloneSquad.UnitRoster.SetMaxTotalUnits(CampaignUnitRoster.DefaultMaxCapacity);

            CampaignSquadMovement cloneMove = tempClone.GetComponent<CampaignSquadMovement>();
            if (cloneMove != null)
            {
                SerializedObject moveSo = new SerializedObject(cloneMove);
                moveSo.FindProperty("mapBounds").objectReferenceValue = null;
                moveSo.ApplyModifiedPropertiesWithoutUndo();
            }

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempClone, SquadPrefabPath);
            Object.DestroyImmediate(tempClone);
            return savedPrefab.GetComponent<CampaignGangSquad>();
        }

        private static CampaignBaseRecruitmentController EnsureRecruitmentController(
            CampaignFactionRoster roster,
            CampaignGangSquad squadPrefab)
        {
            CampaignBaseRecruitmentController controller = Object.FindFirstObjectByType<CampaignBaseRecruitmentController>();
            if (controller == null)
            {
                GameObject go = new GameObject("CampaignBaseRecruitmentController");
                controller = go.AddComponent<CampaignBaseRecruitmentController>();
            }

            CampaignMapBounds mapBounds = Object.FindFirstObjectByType<CampaignMapBounds>();
            GameObject squadsRoot = GameObject.Find("Squads");

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("factionRoster").objectReferenceValue = roster;
            so.FindProperty("mapBounds").objectReferenceValue = mapBounds;
            so.FindProperty("squadPrefab").objectReferenceValue = squadPrefab;
            so.FindProperty("squadsContainer").objectReferenceValue = squadsRoot != null ? squadsRoot.transform : null;
            so.ApplyModifiedPropertiesWithoutUndo();

            return controller;
        }

        private static CampaignBaseRaidController EnsureRaidController(CampaignBaseRecruitmentController recruitController)
        {
            CampaignBaseRaidController raidController = Object.FindFirstObjectByType<CampaignBaseRaidController>();
            CampaignBaseSelector selector = Object.FindFirstObjectByType<CampaignBaseSelector>();

            if (raidController != null)
            {
                SerializedObject so = new SerializedObject(raidController);
                so.FindProperty("selector").objectReferenceValue = selector;
                so.FindProperty("recruitmentController").objectReferenceValue = recruitController;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return raidController;
        }

        private static void CleanObsoleteModalsFromCanvas()
        {
            GameObject canvasGo = GameObject.Find("CampaignUICanvas");
            if (canvasGo == null) return;

            string[] obsoleteChildren = { "GeneralPickerModal", "BaseRecruitModal", "SquadTransferModal" };
            for (int i = 0; i < obsoleteChildren.Length; i++)
            {
                Transform child = canvasGo.transform.Find(obsoleteChildren[i]);
                if (child != null)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        internal static void RebuildBasePanel(
            CampaignFactionRoster roster,
            CampaignBaseRecruitmentController recruitController)
        {
            GameObject canvasGo = GameObject.Find("CampaignUICanvas");
            if (canvasGo == null) return;

            Transform existingPanel = canvasGo.transform.Find("BasePanel");
            if (existingPanel != null) Object.DestroyImmediate(existingPanel.gameObject);

            CampaignBasePanelUI existingPanelUI = canvasGo.GetComponent<CampaignBasePanelUI>();
            if (existingPanelUI != null) Object.DestroyImmediate(existingPanelUI);

            CampaignBaseSelector selector = Object.FindFirstObjectByType<CampaignBaseSelector>();

            // Bottom-center BasePanel (960 x 380)
            GameObject panelGo = CreateUIObject("BasePanel", canvasGo.transform);
            Image panelBg = panelGo.AddComponent<Image>();
            panelBg.color = new Color(0.11f, 0.12f, 0.15f, 0.95f);

            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0f);
            panelRt.anchorMax = new Vector2(0.5f, 0f);
            panelRt.pivot = new Vector2(0.5f, 0f);
            panelRt.anchoredPosition = new Vector2(0f, 18f);
            panelRt.sizeDelta = new Vector2(960f, 380f);

            // Header
            GameObject badgeGo = CreateUIObject("FactionBadge", panelGo.transform);
            Image badgeImage = badgeGo.AddComponent<Image>();
            badgeImage.color = Color.white;
            RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(0f, 1f);
            badgeRt.pivot = new Vector2(0f, 1f);
            badgeRt.anchoredPosition = new Vector2(22f, -14f);
            badgeRt.sizeDelta = new Vector2(12f, 52f);

            TMP_Text titleText = CreateTMPText("BaseTitleText", panelGo.transform, "Base Name", 26f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
            RectTransform titleRt = titleText.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.offsetMin = new Vector2(46f, -44f);
            titleRt.offsetMax = new Vector2(-410f, -10f);

            TMP_Text ownerText = CreateTMPText("FactionOwnerText", panelGo.transform, "Owner: Unclaimed", 18f, FontStyles.Bold, new Color(0.84f, 0.87f, 0.92f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform ownerRt = ownerText.rectTransform;
            ownerRt.anchorMin = new Vector2(0f, 1f);
            ownerRt.anchorMax = new Vector2(1f, 1f);
            ownerRt.pivot = new Vector2(0.5f, 1f);
            ownerRt.offsetMin = new Vector2(46f, -68f);
            ownerRt.offsetMax = new Vector2(-410f, -44f);

            Button buildingTabBtn = CreateUIButton("BuildingTabButton", panelGo.transform, "Building", new Color(0.24f, 0.45f, 0.64f, 1f), 19f);
            RectTransform bTabRt = buildingTabBtn.GetComponent<RectTransform>();
            bTabRt.anchorMin = new Vector2(1f, 1f);
            bTabRt.anchorMax = new Vector2(1f, 1f);
            bTabRt.pivot = new Vector2(1f, 1f);
            bTabRt.anchoredPosition = new Vector2(-228f, -16f);
            bTabRt.sizeDelta = new Vector2(140f, 44f);

            Button armyTabBtn = CreateUIButton("ArmyTabButton", panelGo.transform, "Army", new Color(0.17f, 0.19f, 0.24f, 1f), 19f);
            RectTransform aTabRt = armyTabBtn.GetComponent<RectTransform>();
            aTabRt.anchorMin = new Vector2(1f, 1f);
            aTabRt.anchorMax = new Vector2(1f, 1f);
            aTabRt.pivot = new Vector2(1f, 1f);
            aTabRt.anchoredPosition = new Vector2(-78f, -16f);
            aTabRt.sizeDelta = new Vector2(140f, 44f);

            Button closeBtn = CreateUIButton("CloseButton", panelGo.transform, "X", new Color(0.72f, 0.24f, 0.24f, 1f), 22f);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-18f, -16f);
            closeRt.sizeDelta = new Vector2(44f, 44f);

            GameObject divider = CreateUIObject("HeaderDivider", panelGo.transform);
            Image divImg = divider.AddComponent<Image>();
            divImg.color = new Color(1f, 1f, 1f, 0.12f);
            RectTransform divRt = divider.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0f, 1f);
            divRt.anchorMax = new Vector2(1f, 1f);
            divRt.pivot = new Vector2(0.5f, 1f);
            divRt.offsetMin = new Vector2(22f, -74f);
            divRt.offsetMax = new Vector2(-22f, -72f);

            // --- TAB 1: BUILDING ---
            GameObject buildingRoot = CreateUIObject("BuildingTabRoot", panelGo.transform);
            RectTransform bRootRt = buildingRoot.GetComponent<RectTransform>();
            bRootRt.anchorMin = Vector2.zero;
            bRootRt.anchorMax = Vector2.one;
            bRootRt.offsetMin = new Vector2(22f, 14f);
            bRootRt.offsetMax = new Vector2(-22f, -82f);

            TMP_Text buildingSummary = CreateTMPText("BuildingSummaryText", buildingRoot.transform, "Base Garrison & Construction Slots:", 19f, FontStyles.Bold, new Color(0.88f, 0.90f, 0.94f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform bSumRt = buildingSummary.rectTransform;
            bSumRt.anchorMin = new Vector2(0f, 1f);
            bSumRt.anchorMax = new Vector2(1f, 1f);
            bSumRt.pivot = new Vector2(0.5f, 1f);
            bSumRt.offsetMin = new Vector2(0f, -34f);
            bSumRt.offsetMax = Vector2.zero;

            GameObject slotsRow = CreateUIObject("BuildingSlotsRow", buildingRoot.transform);
            RectTransform slotsRt = slotsRow.GetComponent<RectTransform>();
            slotsRt.anchorMin = new Vector2(0f, 0f);
            slotsRt.anchorMax = new Vector2(1f, 1f);
            slotsRt.offsetMin = new Vector2(0f, 42f);
            slotsRt.offsetMax = new Vector2(0f, -44f);

            HorizontalLayoutGroup slotsLayout = slotsRow.AddComponent<HorizontalLayoutGroup>();
            slotsLayout.spacing = 16f;
            slotsLayout.childControlWidth = true;
            slotsLayout.childControlHeight = true;
            slotsLayout.childForceExpandWidth = true;
            slotsLayout.childForceExpandHeight = true;

            Button[] slotButtons = new Button[3];
            slotButtons[0] = CreateUIButton("BuildingSlot_1", slotsRow.transform, "Main Adda\n(Lv. 1 — Placeholder)", new Color(0.22f, 0.30f, 0.40f, 1f), 19f);
            slotButtons[1] = CreateUIButton("BuildingSlot_2", slotsRow.transform, "Arms Workshop\n(Construct — Soon)", new Color(0.20f, 0.24f, 0.30f, 1f), 19f);
            slotButtons[2] = CreateUIButton("BuildingSlot_3", slotsRow.transform, "Extortion Hub\n(Construct — Soon)", new Color(0.20f, 0.24f, 0.30f, 1f), 19f);

            TMP_Text statusText = CreateTMPText("StatusFeedbackText", buildingRoot.transform, "Select a building slot or switch to Army tab.", 17f, FontStyles.Italic, new Color(1f, 0.82f, 0.35f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform statusRt = statusText.rectTransform;
            statusRt.anchorMin = new Vector2(0f, 0f);
            statusRt.anchorMax = new Vector2(1f, 0f);
            statusRt.pivot = new Vector2(0.5f, 0f);
            statusRt.offsetMin = Vector2.zero;
            statusRt.offsetMax = new Vector2(0f, 34f);

            // --- TAB 2: ARMY (20-CARD 10x2 TRAY) ---
            GameObject armyRoot = CreateUIObject("ArmyTabRoot", panelGo.transform);
            RectTransform aRootRt = armyRoot.GetComponent<RectTransform>();
            aRootRt.anchorMin = Vector2.zero;
            aRootRt.anchorMax = Vector2.one;
            aRootRt.offsetMin = new Vector2(22f, 12f);
            aRootRt.offsetMax = new Vector2(-22f, -80f);

            TMP_Text armyHeader = CreateTMPText("ArmyHeaderText", armyRoot.transform, "Base Army: 0/20", 18f, FontStyles.Bold, new Color(0.45f, 0.95f, 0.62f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform ahRt = armyHeader.rectTransform;
            ahRt.anchorMin = new Vector2(0f, 1f);
            ahRt.anchorMax = new Vector2(1f, 1f);
            ahRt.pivot = new Vector2(0.5f, 1f);
            ahRt.offsetMin = new Vector2(0f, -32f);
            ahRt.offsetMax = new Vector2(-120f, 0f);

            Button clearSelBtn = CreateUIButton("ClearSelectionButton", armyRoot.transform, "Clear", new Color(0.60f, 0.24f, 0.24f, 1f), 16f);
            RectTransform csRt = clearSelBtn.GetComponent<RectTransform>();
            csRt.anchorMin = new Vector2(1f, 1f);
            csRt.anchorMax = new Vector2(1f, 1f);
            csRt.pivot = new Vector2(1f, 1f);
            csRt.anchoredPosition = Vector2.zero;
            csRt.sizeDelta = new Vector2(104f, 30f);
            clearSelBtn.gameObject.SetActive(false);

            // 10 x 2 Grid for 20 individual cards
            GameObject rosterGrid = Create20CardGrid("RosterCardsGrid", armyRoot.transform, new Vector2(0f, -192f), new Vector2(0f, -36f));

            TMP_Text emptyRosterText = CreateTMPText("EmptyRosterText", armyRoot.transform, "Base Garrison empty — recruit Gun or General cards below.", 17f, FontStyles.Italic, new Color(0.75f, 0.78f, 0.84f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform emptyRt = emptyRosterText.rectTransform;
            emptyRt.anchorMin = new Vector2(0f, 1f);
            emptyRt.anchorMax = new Vector2(1f, 1f);
            emptyRt.pivot = new Vector2(0.5f, 1f);
            emptyRt.offsetMin = new Vector2(4f, -120f);
            emptyRt.offsetMax = new Vector2(-4f, -40f);

            // Bottom Recruit Strip (4 Guns + Hire General)
            GameObject recruitSection = CreateUIObject("RecruitSectionRoot", armyRoot.transform);
            RectTransform recSecRt = recruitSection.GetComponent<RectTransform>();
            recSecRt.anchorMin = new Vector2(0f, 0f);
            recSecRt.anchorMax = new Vector2(1f, 0f);
            recSecRt.pivot = new Vector2(0.5f, 0f);
            recSecRt.offsetMin = Vector2.zero;
            recSecRt.offsetMax = new Vector2(0f, 94f);

            TMP_Text recruitHeader = CreateTMPText("RecruitHeader", recruitSection.transform, "Recruit (1 Tap into Base):", 15f, FontStyles.Bold, new Color(1f, 0.84f, 0.38f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform recHdrRt = recruitHeader.rectTransform;
            recHdrRt.anchorMin = new Vector2(0f, 1f);
            recHdrRt.anchorMax = new Vector2(1f, 1f);
            recHdrRt.pivot = new Vector2(0.5f, 1f);
            recHdrRt.offsetMin = new Vector2(0f, -20f);
            recHdrRt.offsetMax = Vector2.zero;

            GameObject recruitRow = CreateUIObject("RecruitCardsRow", recruitSection.transform);
            RectTransform recRowRt = recruitRow.GetComponent<RectTransform>();
            recRowRt.anchorMin = new Vector2(0f, 0f);
            recRowRt.anchorMax = new Vector2(1f, 0f);
            recRowRt.pivot = new Vector2(0.5f, 0f);
            recRowRt.offsetMin = Vector2.zero;
            recRowRt.offsetMax = new Vector2(0f, 72f);

            HorizontalLayoutGroup recruitLayout = recruitRow.AddComponent<HorizontalLayoutGroup>();
            recruitLayout.spacing = 10f;
            recruitLayout.childControlWidth = false;
            recruitLayout.childControlHeight = false;
            recruitLayout.childForceExpandWidth = false;
            recruitLayout.childForceExpandHeight = false;

            CampaignUnitCardUI rosterTemplate = CreateCardTemplate("RosterCardTemplate", panelGo.transform, new Vector2(84f, 74f));
            CampaignUnitCardUI recruitTemplate = CreateCardTemplate("RecruitCardTemplate", panelGo.transform, new Vector2(174f, 70f));

            CampaignBasePanelUI panelUI = canvasGo.AddComponent<CampaignBasePanelUI>();
            SerializedObject so = new SerializedObject(panelUI);
            so.FindProperty("baseSelector").objectReferenceValue = selector;
            so.FindProperty("recruitmentController").objectReferenceValue = recruitController;
            so.FindProperty("factionRoster").objectReferenceValue = roster;
            so.FindProperty("panelRoot").objectReferenceValue = panelGo;

            so.FindProperty("baseTitleText").objectReferenceValue = titleText;
            so.FindProperty("factionOwnerText").objectReferenceValue = ownerText;
            so.FindProperty("factionBadgeImage").objectReferenceValue = badgeImage;
            so.FindProperty("buildingTabButton").objectReferenceValue = buildingTabBtn;
            so.FindProperty("buildingTabImage").objectReferenceValue = buildingTabBtn.GetComponent<Image>();
            so.FindProperty("armyTabButton").objectReferenceValue = armyTabBtn;
            so.FindProperty("armyTabImage").objectReferenceValue = armyTabBtn.GetComponent<Image>();
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;

            so.FindProperty("buildingTabRoot").objectReferenceValue = buildingRoot;
            so.FindProperty("buildingSummaryText").objectReferenceValue = buildingSummary;
            so.FindProperty("buildingSlotsRow").objectReferenceValue = slotsRow;
            SerializedProperty slotProp = so.FindProperty("buildingSlotButtons");
            slotProp.arraySize = slotButtons.Length;
            for (int i = 0; i < slotButtons.Length; i++)
            {
                slotProp.GetArrayElementAtIndex(i).objectReferenceValue = slotButtons[i];
            }
            so.FindProperty("statusFeedbackText").objectReferenceValue = statusText;

            so.FindProperty("armyTabRoot").objectReferenceValue = armyRoot;
            so.FindProperty("armyHeaderText").objectReferenceValue = armyHeader;
            so.FindProperty("clearSelectionButton").objectReferenceValue = clearSelBtn;
            so.FindProperty("rosterCardsContainer").objectReferenceValue = rosterGrid.transform;
            so.FindProperty("emptyRosterText").objectReferenceValue = emptyRosterText;
            so.FindProperty("recruitSectionRoot").objectReferenceValue = recruitSection;
            so.FindProperty("recruitCardsContainer").objectReferenceValue = recruitRow.transform;
            so.FindProperty("rosterCardTemplate").objectReferenceValue = rosterTemplate;
            so.FindProperty("recruitCardTemplate").objectReferenceValue = recruitTemplate;
            so.ApplyModifiedPropertiesWithoutUndo();

            armyRoot.SetActive(false);
            panelGo.SetActive(false);
        }

        internal static void RebuildSquadPanel()
        {
            GameObject canvasGo = GameObject.Find("CampaignUICanvas");
            if (canvasGo == null) return;

            Transform existingPanel = canvasGo.transform.Find("SquadPanel");
            if (existingPanel != null) Object.DestroyImmediate(existingPanel.gameObject);

            CampaignSquadPanelUI existingController = canvasGo.GetComponent<CampaignSquadPanelUI>();
            if (existingController != null) Object.DestroyImmediate(existingController);

            CampaignBaseSelector selector = Object.FindFirstObjectByType<CampaignBaseSelector>();

            GameObject panelGo = CreateUIObject("SquadPanel", canvasGo.transform);
            Image panelBg = panelGo.AddComponent<Image>();
            panelBg.color = new Color(0.10f, 0.13f, 0.16f, 0.95f);

            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0f);
            panelRt.anchorMax = new Vector2(0.5f, 0f);
            panelRt.pivot = new Vector2(0.5f, 0f);
            panelRt.anchoredPosition = new Vector2(0f, 18f);
            panelRt.sizeDelta = new Vector2(960f, 300f);

            GameObject badgeGo = CreateUIObject("FactionBadge", panelGo.transform);
            Image badgeImage = badgeGo.AddComponent<Image>();
            badgeImage.color = Color.white;
            RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(0f, 1f);
            badgeRt.pivot = new Vector2(0f, 1f);
            badgeRt.anchoredPosition = new Vector2(22f, -14f);
            badgeRt.sizeDelta = new Vector2(12f, 52f);

            TMP_Text titleText = CreateTMPText("SquadTitleText", panelGo.transform, "Mirzapur Crew", 26f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
            RectTransform titleRt = titleText.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.offsetMin = new Vector2(46f, -44f);
            titleRt.offsetMax = new Vector2(-430f, -10f);

            TMP_Text ownerText = CreateTMPText("FactionOwnerText", panelGo.transform, "Faction: Your Gang", 18f, FontStyles.Bold, new Color(0.84f, 0.87f, 0.92f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform ownerRt = ownerText.rectTransform;
            ownerRt.anchorMin = new Vector2(0f, 1f);
            ownerRt.anchorMax = new Vector2(1f, 1f);
            ownerRt.pivot = new Vector2(0.5f, 1f);
            ownerRt.offsetMin = new Vector2(46f, -68f);
            ownerRt.offsetMax = new Vector2(-430f, -44f);

            TMP_Text statsText = CreateTMPText("StatsSummaryText", panelGo.transform, "Power: 50  |  Cards: 4/20  |  Move: 24.0/24.0", 17f, FontStyles.Bold, new Color(0.45f, 0.95f, 0.62f, 1f), TextAlignmentOptions.MidlineRight);
            RectTransform statsRt = statsText.rectTransform;
            statsRt.anchorMin = new Vector2(0f, 1f);
            statsRt.anchorMax = new Vector2(1f, 1f);
            statsRt.pivot = new Vector2(0.5f, 1f);
            statsRt.offsetMin = new Vector2(380f, -62f);
            statsRt.offsetMax = new Vector2(-180f, -20f);

            Button clearSelBtn = CreateUIButton("ClearSelectionButton", panelGo.transform, "Clear", new Color(0.60f, 0.24f, 0.24f, 1f), 16f);
            RectTransform csRt = clearSelBtn.GetComponent<RectTransform>();
            csRt.anchorMin = new Vector2(1f, 1f);
            csRt.anchorMax = new Vector2(1f, 1f);
            csRt.pivot = new Vector2(1f, 1f);
            csRt.anchoredPosition = new Vector2(-72f, -18f);
            csRt.sizeDelta = new Vector2(96f, 42f);
            clearSelBtn.gameObject.SetActive(false);

            Button closeBtn = CreateUIButton("CloseButton", panelGo.transform, "X", new Color(0.72f, 0.24f, 0.24f, 1f), 22f);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-18f, -16f);
            closeRt.sizeDelta = new Vector2(44f, 44f);

            TMP_Text hintText = CreateTMPText("SelectionHintText", panelGo.transform, "Tap map to move whole army, or long-press cards to split & move only those cards.", 16f, FontStyles.Italic, new Color(1f, 0.85f, 0.35f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform hintRt = hintText.rectTransform;
            hintRt.anchorMin = new Vector2(0f, 1f);
            hintRt.anchorMax = new Vector2(1f, 1f);
            hintRt.pivot = new Vector2(0.5f, 1f);
            hintRt.offsetMin = new Vector2(22f, -104f);
            hintRt.offsetMax = new Vector2(-22f, -74f);

            GameObject cardsGrid = Create20CardGrid("RosterCardsGrid", panelGo.transform, new Vector2(22f, -274f), new Vector2(-22f, -110f));
            CampaignUnitCardUI rosterTemplate = CreateCardTemplate("RosterCardTemplate", panelGo.transform, new Vector2(84f, 74f));

            CampaignSquadPanelUI squadUI = canvasGo.AddComponent<CampaignSquadPanelUI>();
            SerializedObject so = new SerializedObject(squadUI);
            so.FindProperty("selector").objectReferenceValue = selector;
            so.FindProperty("panelRoot").objectReferenceValue = panelGo;
            so.FindProperty("squadTitleText").objectReferenceValue = titleText;
            so.FindProperty("factionOwnerText").objectReferenceValue = ownerText;
            so.FindProperty("factionBadgeImage").objectReferenceValue = badgeImage;
            so.FindProperty("statsSummaryText").objectReferenceValue = statsText;
            so.FindProperty("selectionHintText").objectReferenceValue = hintText;
            so.FindProperty("clearSelectionButton").objectReferenceValue = clearSelBtn;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("rosterCardsContainer").objectReferenceValue = cardsGrid.transform;
            so.FindProperty("rosterCardTemplate").objectReferenceValue = rosterTemplate;
            so.ApplyModifiedPropertiesWithoutUndo();

            panelGo.SetActive(false);
        }

        internal static void WireSelectorAndTurnManager(
            CampaignFactionRoster factionRoster,
            CampaignBaseRecruitmentController recruitController,
            CampaignBaseRaidController raidController)
        {
            CampaignBaseSelector selector = Object.FindFirstObjectByType<CampaignBaseSelector>();
            CampaignTurnManager turnManager = Object.FindFirstObjectByType<CampaignTurnManager>();
            GameObject canvasGo = GameObject.Find("CampaignUICanvas");

            if (selector != null && canvasGo != null)
            {
                SerializedObject so = new SerializedObject(selector);
                so.FindProperty("raidController").objectReferenceValue = raidController;
                so.FindProperty("recruitmentController").objectReferenceValue = recruitController;
                so.FindProperty("turnManager").objectReferenceValue = turnManager;
                so.FindProperty("basePanelUI").objectReferenceValue = canvasGo.GetComponent<CampaignBasePanelUI>();
                so.FindProperty("squadPanelUI").objectReferenceValue = canvasGo.GetComponent<CampaignSquadPanelUI>();
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (turnManager != null)
            {
                SerializedObject tSo = new SerializedObject(turnManager);
                tSo.FindProperty("factionRoster").objectReferenceValue = factionRoster;
                tSo.ApplyModifiedPropertiesWithoutUndo();
            }

            if (canvasGo != null)
            {
                CampaignTurnHUD hud = canvasGo.GetComponent<CampaignTurnHUD>();
                if (hud != null)
                {
                    SerializedObject hSo = new SerializedObject(hud);
                    hSo.FindProperty("factionRoster").objectReferenceValue = factionRoster;
                    hSo.FindProperty("raidController").objectReferenceValue = raidController;
                    hSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        private static GameObject Create20CardGrid(string name, Transform parent, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject gridGo = CreateUIObject(name, parent);
            RectTransform rt = gridGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(84f, 74f);
            grid.spacing = new Vector2(8f, 6f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 10;
            grid.childAlignment = TextAnchor.UpperLeft;

            return gridGo;
        }

        private static CampaignUnitCardUI CreateCardTemplate(string name, Transform parent, Vector2 size)
        {
            GameObject cardGo = CreateUIObject(name, parent);
            Image bg = cardGo.AddComponent<Image>();
            bg.color = new Color(0.16f, 0.19f, 0.24f, 1f);

            Button btn = cardGo.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.65f, 0.65f, 0.65f, 0.7f);
            btn.colors = colors;

            RectTransform cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.sizeDelta = size;

            GameObject borderGo = CreateUIObject("SelectionBorder", cardGo.transform);
            Image borderImg = borderGo.AddComponent<Image>();
            borderImg.color = new Color(0.25f, 0.92f, 0.65f, 0.40f);
            borderImg.raycastTarget = false;
            RectTransform borderRt = borderGo.GetComponent<RectTransform>();
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.offsetMin = Vector2.zero;
            borderRt.offsetMax = Vector2.zero;
            borderGo.SetActive(false);

            GameObject accentGo = CreateUIObject("CardAccent", cardGo.transform);
            Image accentImg = accentGo.AddComponent<Image>();
            accentImg.color = new Color(0.3f, 0.5f, 0.7f, 1f);
            accentImg.raycastTarget = false;
            RectTransform accentRt = accentGo.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0f, 1f);
            accentRt.anchorMax = new Vector2(1f, 1f);
            accentRt.pivot = new Vector2(0.5f, 1f);
            accentRt.offsetMin = new Vector2(0f, -6f);
            accentRt.offsetMax = Vector2.zero;

            TMP_Text tagText = CreateTMPText("ShortTagText", cardGo.transform, "HG", 12f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
            RectTransform tagRt = tagText.rectTransform;
            tagRt.anchorMin = new Vector2(0f, 1f);
            tagRt.anchorMax = new Vector2(0.5f, 1f);
            tagRt.pivot = new Vector2(0f, 1f);
            tagRt.offsetMin = new Vector2(5f, -24f);
            tagRt.offsetMax = new Vector2(0f, -7f);

            TMP_Text moveText = CreateTMPText("MoveBadgeText", cardGo.transform, "M26", 11f, FontStyles.Bold, new Color(0.45f, 0.95f, 0.62f, 1f), TextAlignmentOptions.MidlineRight);
            RectTransform mvRt = moveText.rectTransform;
            mvRt.anchorMin = new Vector2(0.5f, 1f);
            mvRt.anchorMax = new Vector2(1f, 1f);
            mvRt.pivot = new Vector2(1f, 1f);
            mvRt.offsetMin = new Vector2(0f, -24f);
            mvRt.offsetMax = new Vector2(-5f, -7f);

            TMP_Text nameText = CreateTMPText("UnitNameText", cardGo.transform, "Handgun", 12f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
            RectTransform nameRt = nameText.rectTransform;
            nameRt.anchorMin = new Vector2(0f, 0f);
            nameRt.anchorMax = new Vector2(1f, 1f);
            nameRt.offsetMin = new Vector2(5f, 20f);
            nameRt.offsetMax = new Vector2(-5f, -23f);

            TMP_Text footerText = CreateTMPText("FooterText", cardGo.transform, "P10", 12f, FontStyles.Bold, new Color(1f, 0.85f, 0.35f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform footRt = footerText.rectTransform;
            footRt.anchorMin = new Vector2(0f, 0f);
            footRt.anchorMax = new Vector2(1f, 0f);
            footRt.pivot = new Vector2(0.5f, 0f);
            footRt.offsetMin = new Vector2(5f, 4f);
            footRt.offsetMax = new Vector2(-5f, 20f);

            CampaignUnitCardUI cardUI = cardGo.AddComponent<CampaignUnitCardUI>();
            SerializedObject so = new SerializedObject(cardUI);
            so.FindProperty("cardBackgroundImage").objectReferenceValue = bg;
            so.FindProperty("cardAccentImage").objectReferenceValue = accentImg;
            so.FindProperty("shortTagText").objectReferenceValue = tagText;
            so.FindProperty("unitNameText").objectReferenceValue = nameText;
            so.FindProperty("moveBadgeText").objectReferenceValue = moveText;
            so.FindProperty("footerText").objectReferenceValue = footerText;
            so.FindProperty("cardButton").objectReferenceValue = btn;
            so.FindProperty("selectionBorderObject").objectReferenceValue = borderGo;
            so.ApplyModifiedPropertiesWithoutUndo();

            cardGo.SetActive(false);
            return cardUI;
        }

        internal static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        internal static TMP_Text CreateTMPText(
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

        internal static Button CreateUIButton(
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
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
            button.colors = colors;

            TMP_Text labelText = CreateTMPText("Label", btnGo.transform, label, fontSize, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            RectTransform labelRect = labelText.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            return button;
        }

        internal static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            int slashIndex = folderPath.LastIndexOf('/');
            string parent = folderPath.Substring(0, slashIndex);
            string child = folderPath.Substring(slashIndex + 1);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}

