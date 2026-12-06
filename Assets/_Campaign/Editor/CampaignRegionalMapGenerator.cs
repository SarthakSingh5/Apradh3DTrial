using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Editor window that generates the 8-state (India & Pakistan placeholder) regional campaign map
    /// with 13 continuous clan territories, randomized non-overlapping districts, and a Mirzapur-style
    /// parchment/ink-border map texture in Assets/_Campaign/Scenes/CampaignRegionalMap.unity.
    /// </summary>
    public class CampaignRegionalMapGenerator : EditorWindow
    {
        private const string RegionalScenePath = "Assets/_Campaign/Scenes/CampaignRegionalMap.unity";
        private const string ClansFolder = "Assets/_Campaign/Data/Factions/Clans";
        private const string UnitsFolder = "Assets/_Campaign/Data/Units";
        private const string TexturesFolder = "Assets/_Campaign/Textures";
        private const string MaterialsFolder = "Assets/_Campaign/Materials";
        private const string MapTexturePath = "Assets/_Campaign/Textures/T_CampaignRegionalMap.png";
        private const string MapMaterialPath = "Assets/_Campaign/Materials/M_CampaignRegionalMap.mat";
        private const string SquadPrefabPath = "Assets/_Campaign/Prefabs/PlayerGangSquad.prefab";

        private static readonly Vector2 MapSizeXZ = new Vector2(220f, 160f);

        private struct StateSpec
        {
            public string Id;
            public string Name;
            public CampaignCountryRegion Country;
            public Rect BoundsXZ;
            public Color Tint;
        }

        private struct ZonePlacementSpec
        {
            public string ClanId;
            public int StateIndex;
            public Rect SubBoundsXZ;
            public int MinDistricts;
            public int MaxDistricts;
            public string[] DistrictPool;
        }

        private struct ClanSpec
        {
            public string Id;
            public string Name;
            public string Group;
            public Color Color;
            public string LeaderName;
        }

        private struct PlacedDistrict
        {
            public string DistrictName;
            public Vector2 PositionXZ;
            public int StateIndex;
            public int ClanIndex;
        }

        private static readonly StateSpec[] States =
        {
            new StateSpec { Id = "kpk",           Name = "Khyber Pakhtunkhwa", Country = CampaignCountryRegion.Pakistan, BoundsXZ = new Rect(-102f, 16f, 46f, 56f),   Tint = new Color(0.62f, 0.52f, 0.36f, 1f) },
            new StateSpec { Id = "punjab_pk",     Name = "Punjab (PK)",        Country = CampaignCountryRegion.Pakistan, BoundsXZ = new Rect(-58f, -14f, 48f, 78f),   Tint = new Color(0.74f, 0.58f, 0.38f, 1f) },
            new StateSpec { Id = "sindh",         Name = "Sindh",              Country = CampaignCountryRegion.Pakistan, BoundsXZ = new Rect(-102f, -72f, 82f, 58f),  Tint = new Color(0.78f, 0.48f, 0.33f, 1f) },
            new StateSpec { Id = "punjab_in",     Name = "Punjab",             Country = CampaignCountryRegion.India,    BoundsXZ = new Rect(-8f, 28f, 42f, 44f),     Tint = new Color(0.76f, 0.62f, 0.36f, 1f) },
            new StateSpec { Id = "haryana",       Name = "Haryana",            Country = CampaignCountryRegion.India,    BoundsXZ = new Rect(-4f, -10f, 36f, 38f),    Tint = new Color(0.80f, 0.56f, 0.38f, 1f) },
            new StateSpec { Id = "delhi",         Name = "Delhi",              Country = CampaignCountryRegion.India,    BoundsXZ = new Rect(24f, -10f, 14f, 22f),    Tint = new Color(0.74f, 0.42f, 0.34f, 1f) },
            new StateSpec { Id = "rajasthan",     Name = "Rajasthan",          Country = CampaignCountryRegion.India,    BoundsXZ = new Rect(-22f, -72f, 50f, 62f),  Tint = new Color(0.82f, 0.52f, 0.32f, 1f) },
            new StateSpec { Id = "uttar_pradesh", Name = "Uttar Pradesh",      Country = CampaignCountryRegion.India,    BoundsXZ = new Rect(36f, -58f, 66f, 118f),  Tint = new Color(0.76f, 0.48f, 0.34f, 1f) }
        };

        private static readonly ClanSpec[] Clans =
        {
            new ClanSpec { Id = "ror",            Name = "Ror",              Group = "Ror",    Color = new Color(0.16f, 0.62f, 0.46f, 1f), LeaderName = "Rana Ror" },
            new ClanSpec { Id = "jaat_haryana",   Name = "Jaat (Haryana)",   Group = "Jaat",   Color = new Color(0.84f, 0.41f, 0.16f, 1f), LeaderName = "Chaudhary Balram" },
            new ClanSpec { Id = "gurjar",         Name = "Gurjar",           Group = "Gurjar", Color = new Color(0.74f, 0.20f, 0.28f, 1f), LeaderName = "Bhati Bhai" },
            new ClanSpec { Id = "baniya",         Name = "Baniya",           Group = "Baniya", Color = new Color(0.85f, 0.66f, 0.16f, 1f), LeaderName = "Seth Bansal" },
            new ClanSpec { Id = "jaat_west_up",   Name = "Jaat (West UP)",   Group = "Jaat",   Color = new Color(0.78f, 0.30f, 0.18f, 1f), LeaderName = "Tikait Malik" },
            new ClanSpec { Id = "yadav",          Name = "Yadav",            Group = "Yadav",  Color = new Color(0.45f, 0.32f, 0.72f, 1f), LeaderName = "Netaji Yadav" },
            new ClanSpec { Id = "jatt",           Name = "Jatt",             Group = "Jatt",   Color = new Color(0.22f, 0.58f, 0.28f, 1f), LeaderName = "Sardar Gill" },
            new ClanSpec { Id = "khatri",         Name = "Khatri",           Group = "Khatri", Color = new Color(0.22f, 0.45f, 0.75f, 1f), LeaderName = "Kapoor Sahab" },
            new ClanSpec { Id = "jaat_rajasthan", Name = "Jaat (Rajasthan)", Group = "Jaat",   Color = new Color(0.72f, 0.48f, 0.20f, 1f), LeaderName = "Rao Shekhawat" },
            new ClanSpec { Id = "rajput",         Name = "Rajput",           Group = "Rajput", Color = new Color(0.68f, 0.22f, 0.16f, 1f), LeaderName = "Thakur Singh" },
            new ClanSpec { Id = "jutt",           Name = "Jutt",             Group = "Jutt",   Color = new Color(0.18f, 0.52f, 0.62f, 1f), LeaderName = "Malik Jutt" },
            new ClanSpec { Id = "mughal",         Name = "Mughal",           Group = "Mughal", Color = new Color(0.54f, 0.20f, 0.34f, 1f), LeaderName = "Mirza Beg" },
            new ClanSpec { Id = "pathan",         Name = "Pathan",           Group = "Pathan", Color = new Color(0.36f, 0.46f, 0.24f, 1f), LeaderName = "Khan Afridi" }
        };

        private static readonly ZonePlacementSpec[] Zones =
        {
            // Ror: Karnal & Kurukshetra in upper Haryana
            new ZonePlacementSpec { ClanId = "ror", StateIndex = 4, SubBoundsXZ = new Rect(10f, 14f, 20f, 13f), MinDistricts = 2, MaxDistricts = 2, DistrictPool = new[] { "Karnal", "Kurukshetra" } },
            // Lower-West Haryana: Jaat (Haryana)
            new ZonePlacementSpec { ClanId = "jaat_haryana", StateIndex = 4, SubBoundsXZ = new Rect(-3f, -9f, 17f, 22f), MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Rohtak", "Hisar", "Bhiwani", "Jhajjar" } },
            // Lower-East Haryana toward Delhi + South/East half of Delhi: Gurjar (single continuous clan)
            new ZonePlacementSpec { ClanId = "gurjar", StateIndex = 4, SubBoundsXZ = new Rect(16f, -9f, 14f, 20f), MinDistricts = 2, MaxDistricts = 2, DistrictPool = new[] { "Gurugram", "Faridabad", "Palwal" } },
            new ZonePlacementSpec { ClanId = "gurjar", StateIndex = 5, SubBoundsXZ = new Rect(25f, -9f, 12f, 8f), MinDistricts = 1, MaxDistricts = 1, DistrictPool = new[] { "South Delhi", "East Delhi" } },
            // Other half of Delhi: Baniya
            new ZonePlacementSpec { ClanId = "baniya", StateIndex = 5, SubBoundsXZ = new Rect(25f, 1f, 12f, 10f), MinDistricts = 1, MaxDistricts = 1, DistrictPool = new[] { "Central Delhi", "North Delhi" } },
            // West UP: Jaat (West UP)
            new ZonePlacementSpec { ClanId = "jaat_west_up", StateIndex = 7, SubBoundsXZ = new Rect(38f, 6f, 20f, 46f), MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Meerut", "Muzaffarnagar", "Baghpat", "Noida" } },
            // Rest of UP: Yadav
            new ZonePlacementSpec { ClanId = "yadav", StateIndex = 7, SubBoundsXZ = new Rect(60f, -56f, 40f, 110f), MinDistricts = 3, MaxDistricts = 4, DistrictPool = new[] { "Agra", "Kanpur", "Lucknow", "Mirzapur", "Varanasi" } },
            // Punjab (IN): Jatt (border side) & Khatri (eastern half)
            new ZonePlacementSpec { ClanId = "jatt", StateIndex = 3, SubBoundsXZ = new Rect(-7f, 30f, 18f, 40f), MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Amritsar", "Tarn Taran", "Ferozepur", "Gurdaspur" } },
            new ZonePlacementSpec { ClanId = "khatri", StateIndex = 3, SubBoundsXZ = new Rect(13f, 30f, 19f, 40f), MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Ludhiana", "Jalandhar", "Patiala" } },
            // Rajasthan: Jaat (NE border) & Rajput (majority)
            new ZonePlacementSpec { ClanId = "jaat_rajasthan", StateIndex = 6, SubBoundsXZ = new Rect(0f, -26f, 25f, 15f), MinDistricts = 2, MaxDistricts = 2, DistrictPool = new[] { "Sikar", "Jhunjhunu", "Churu", "Alwar" } },
            new ZonePlacementSpec { ClanId = "rajput", StateIndex = 6, SubBoundsXZ = new Rect(-20f, -70f, 45f, 41f), MinDistricts = 3, MaxDistricts = 4, DistrictPool = new[] { "Jaipur", "Jodhpur", "Bikaner", "Kota", "Udaipur" } },
            // Pakistan: Jutt (whole PK Punjab + upper edge of Sindh continuously)
            new ZonePlacementSpec { ClanId = "jutt", StateIndex = 1, SubBoundsXZ = new Rect(-56f, -12f, 44f, 72f), MinDistricts = 3, MaxDistricts = 4, DistrictPool = new[] { "Lahore", "Rawalpindi", "Multan", "Faisalabad", "Sialkot" } },
            new ZonePlacementSpec { ClanId = "jutt", StateIndex = 2, SubBoundsXZ = new Rect(-56f, -33f, 34f, 18f), MinDistricts = 1, MaxDistricts = 2, DistrictPool = new[] { "Sukkur", "Ghotki" } },
            // Pakistan: Mughal (rest of Sindh)
            new ZonePlacementSpec { ClanId = "mughal", StateIndex = 2, SubBoundsXZ = new Rect(-100f, -70f, 74f, 34f), MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Karachi", "Hyderabad", "Thatta" } },
            // Pakistan: Pathan (whole Khyber Pakhtunkhwa)
            new ZonePlacementSpec { ClanId = "pathan", StateIndex = 0, SubBoundsXZ = new Rect(-100f, 18f, 42f, 52f), MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Peshawar", "Mardan", "Abbottabad", "Swat" } }
        };

        private int _seed = 1042;
        private int _playerClanIndex = 0; // Default: Ror
        private bool _useMaxDistrictDensity = false;

        [MenuItem("Apradh/Campaign/Regional Map Generator")]
        public static void ShowWindow()
        {
            CampaignRegionalMapGenerator window = GetWindow<CampaignRegionalMapGenerator>("Regional Map Generator");
            window.minSize = new Vector2(400f, 260f);
        }

        private void OnGUI()
        {
            GUILayout.Space(8f);
            EditorGUILayout.LabelField("Apradh — 8-State & 13-Clan Map Generator", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Generates a playable regional scene with India (Punjab, Haryana, Delhi, Rajasthan, UP) & Pakistan (KPK, Punjab, Sindh), " +
                "100% continuous clan territories, randomized non-overlapping district bases, and a Mirzapur-style parchment map texture.",
                MessageType.Info);

            GUILayout.Space(6f);

            EditorGUILayout.BeginHorizontal();
            _seed = EditorGUILayout.IntField("Map Seed", _seed);
            if (GUILayout.Button("Randomize", GUILayout.Width(100f)))
            {
                _seed = Random.Range(100, 99999);
            }
            EditorGUILayout.EndHorizontal();

            string[] clanNames = new string[Clans.Length];
            for (int i = 0; i < Clans.Length; i++)
            {
                clanNames[i] = Clans[i].Name;
            }
            _playerClanIndex = EditorGUILayout.Popup("Player Default Clan", _playerClanIndex, clanNames);
            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 210f;
            _useMaxDistrictDensity = EditorGUILayout.Toggle("Dense Districts (Max per zone)", _useMaxDistrictDensity);
            EditorGUIUtility.labelWidth = prevLabelWidth;

            GUILayout.Space(12f);

            if (GUILayout.Button("Generate Regional Map Scene", GUILayout.Height(36f)))
            {
                GenerateScene(_seed, _playerClanIndex, _useMaxDistrictDensity);
            }
        }

        private static void GenerateScene(int seed, int playerClanIndex, bool denseDistricts)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            CampaignFeature12Setup.EnsureFolder("Assets/_Campaign");
            CampaignFeature12Setup.EnsureFolder("Assets/_Campaign/Scenes");
            CampaignFeature12Setup.EnsureFolder("Assets/_Campaign/Data");
            CampaignFeature12Setup.EnsureFolder("Assets/_Campaign/Data/Factions");
            CampaignFeature12Setup.EnsureFolder(ClansFolder);
            CampaignFeature12Setup.EnsureFolder(TexturesFolder);
            CampaignFeature12Setup.EnsureFolder(MaterialsFolder);

            if (!File.Exists(SquadPrefabPath))
            {
                EditorUtility.DisplayDialog(
                    "Squad Prefab Missing",
                    $"Could not find '{SquadPrefabPath}'. Please run Feature 12 setup on CampaignMap.unity first.",
                    "OK");
                return;
            }

            System.Random rng = new System.Random(seed);
            List<PlacedDistrict> districts = GenerateContinuousDistricts(rng, denseDistricts);

            // Bake Mirzapur-style parchment map texture aligned 1:1 with the districts
            List<CampaignMirzapurMapTextureBuilder.DistrictSeed> texSeeds = new List<CampaignMirzapurMapTextureBuilder.DistrictSeed>(districts.Count);
            for (int i = 0; i < districts.Count; i++)
            {
                int st = districts[i].StateIndex;
                texSeeds.Add(new CampaignMirzapurMapTextureBuilder.DistrictSeed
                {
                    WorldXZ = districts[i].PositionXZ,
                    StateIndex = st,
                    CountryIndex = States[st].Country == CampaignCountryRegion.India ? 0 : 1,
                    StateTint = States[st].Tint
                });
            }

            CampaignMirzapurMapTextureBuilder.GenerateAndSaveTexture(
                MapTexturePath,
                MapSizeXZ,
                texSeeds,
                seed);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Load/create all ScriptableObjects, textures, materials, and prefabs AFTER SaveAndReimport + NewScene
            // so Unity does not unload component/asset handles across the scene/import boundary.
            Texture2D mapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(MapTexturePath);
            Material mapMaterial = CreateOrUpdateParchmentMaterial(MapMaterialPath, mapTexture);
            CampaignFactionData[] clanAssets = CreateOrUpdateAllClanAssets(playerClanIndex);
            CampaignUnitTypeData[] unitTypes = LoadOrCreateUnitTypes();
            GameObject squadPrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(SquadPrefabPath);
            CampaignGangSquad squadPrefab = squadPrefabGo != null ? squadPrefabGo.GetComponent<CampaignGangSquad>() : null;
            if (squadPrefab == null)
            {
                EditorUtility.DisplayDialog(
                    "Squad Prefab Invalid",
                    $"'{SquadPrefabPath}' is missing a CampaignGangSquad component.",
                    "OK");
                return;
            }
            CreateLighting();
            CampaignMapBounds mapBounds = CreateMapPlane(mapMaterial);

            CampaignStateZone[] stateZones = CreateStatesAndDistrictBases(districts, clanAssets, unitTypes);
            CreateStateWatermarkLabels(stateZones);

            Transform selectionIndicator = CreateSelectionIndicator();
            CampaignBaseSelector selector = CreateBaseSelector(selectionIndicator);

            Vector3 playerStartPos = GetClanFocusPosition(districts, playerClanIndex);
            CampaignCameraController cameraController = CreateCameraRig(mapBounds, playerStartPos, selector);

            CampaignFactionRoster factionRoster = CreateRegionalFactionRoster(clanAssets, out Dictionary<int, CampaignGeneral> leadersByClan);
            SeedDistrictGarrisonsAndStartingSquads(districts, stateZones, clanAssets, unitTypes, squadPrefab, mapBounds, leadersByClan);

            CampaignBaseRecruitmentController recruitController = CreateRecruitmentController(factionRoster, mapBounds, squadPrefab);
            CampaignBaseRaidController raidController = CreateRaidController(selector, recruitController);
            CampaignAIController aiController = CreateAIController(raidController, factionRoster, recruitController);
            CampaignTurnManager turnManager = CreateTurnManager(aiController, factionRoster);

            EnsureInputSystemEventSystem();
            GameObject canvasGo = CreateRegionalCanvasAndHUD(turnManager, factionRoster, raidController);

            CampaignFeature12Setup.RebuildBasePanel(factionRoster, recruitController);
            CampaignFeature12Setup.RebuildSquadPanel();
            CampaignFeature12Setup.WireSelectorAndTurnManager(factionRoster, recruitController, raidController);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, RegionalScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = cameraController.gameObject;
            Debug.Log($"[Campaign] Regional Map generated at '{RegionalScenePath}' (Seed: {seed}, Districts: {districts.Count}, Player: {Clans[playerClanIndex].Name}).");
        }

        private static List<PlacedDistrict> GenerateContinuousDistricts(System.Random rng, bool denseDistricts)
        {
            List<PlacedDistrict> placed = new List<PlacedDistrict>();

            for (int z = 0; z < Zones.Length; z++)
            {
                ZonePlacementSpec zone = Zones[z];
                int clanIndex = FindClanIndex(zone.ClanId);
                if (clanIndex < 0) continue;

                int targetCount = denseDistricts
                    ? zone.MaxDistricts
                    : rng.Next(zone.MinDistricts, zone.MaxDistricts + 1);
                targetCount = Mathf.Min(targetCount, zone.DistrictPool.Length);

                // Shuffle pool names deterministically per seed
                List<string> pool = new List<string>(zone.DistrictPool);
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int swap = rng.Next(i + 1);
                    (pool[i], pool[swap]) = (pool[swap], pool[i]);
                }

                float minSpacing = zone.SubBoundsXZ.width < 18f || zone.SubBoundsXZ.height < 18f ? 8.5f : 13.5f;

                for (int d = 0; d < targetCount; d++)
                {
                    Vector2 chosenPos = FindSpacedPointInRect(rng, zone.SubBoundsXZ, placed, minSpacing);
                    placed.Add(new PlacedDistrict
                    {
                        DistrictName = pool[d],
                        PositionXZ = chosenPos,
                        StateIndex = zone.StateIndex,
                        ClanIndex = clanIndex
                    });
                }
            }

            return placed;
        }

        private static Vector2 FindSpacedPointInRect(
            System.Random rng,
            Rect rect,
            List<PlacedDistrict> existing,
            float preferredSpacing)
        {
            float padX = Mathf.Min(3.0f, rect.width * 0.2f);
            float padY = Mathf.Min(3.0f, rect.height * 0.2f);

            float minX = rect.xMin + padX;
            float maxX = rect.xMax - padX;
            float minY = rect.yMin + padY;
            float maxY = rect.yMax - padY;

            Vector2 bestCandidate = rect.center;
            float bestNearestDist = -1f;

            for (int attempt = 0; attempt < 48; attempt++)
            {
                float x = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
                float y = Mathf.Lerp(minY, maxY, (float)rng.NextDouble());
                Vector2 candidate = new Vector2(x, y);

                float nearest = float.MaxValue;
                for (int i = 0; i < existing.Count; i++)
                {
                    float dist = Vector2.Distance(candidate, existing[i].PositionXZ);
                    if (dist < nearest)
                    {
                        nearest = dist;
                    }
                }

                if (nearest >= preferredSpacing)
                {
                    return candidate;
                }

                if (nearest > bestNearestDist)
                {
                    bestNearestDist = nearest;
                    bestCandidate = candidate;
                }
            }

            return bestCandidate;
        }

        private static CampaignFactionData[] CreateOrUpdateAllClanAssets(int playerClanIndex)
        {
            CampaignFactionData[] assets = new CampaignFactionData[Clans.Length];

            for (int i = 0; i < Clans.Length; i++)
            {
                ClanSpec spec = Clans[i];
                string path = $"{ClansFolder}/Clan_{spec.Id}.asset";
                CampaignFactionData asset = AssetDatabase.LoadAssetAtPath<CampaignFactionData>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<CampaignFactionData>();
                    AssetDatabase.CreateAsset(asset, path);
                }

                SerializedObject so = new SerializedObject(asset);
                so.FindProperty("factionId").stringValue = spec.Id;
                so.FindProperty("factionName").stringValue = spec.Name;
                so.FindProperty("factionGroup").stringValue = spec.Group;
                so.FindProperty("factionColor").colorValue = spec.Color;
                so.FindProperty("isPlayerControlled").boolValue = i == playerClanIndex;
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(asset);
                assets[i] = asset;
            }

            return assets;
        }

        private static CampaignUnitTypeData[] LoadOrCreateUnitTypes()
        {
            return new[]
            {
                LoadUnitAsset($"{UnitsFolder}/Unit_Handgun.asset", "handgun", "Handgun", "HG", 120, 10, 26f, new Color(0.28f, 0.48f, 0.36f, 1f)),
                LoadUnitAsset($"{UnitsFolder}/Unit_Shotgun.asset", "shotgun", "Shotgun", "SG", 200, 18, 24f, new Color(0.72f, 0.44f, 0.22f, 1f)),
                LoadUnitAsset($"{UnitsFolder}/Unit_SMG.asset", "smg", "SMG", "SMG", 260, 24, 25f, new Color(0.26f, 0.44f, 0.66f, 1f)),
                LoadUnitAsset($"{UnitsFolder}/Unit_AssaultRifle.asset", "assault_rifle", "Assault Rifle", "AR", 360, 34, 22f, new Color(0.70f, 0.24f, 0.28f, 1f))
            };
        }

        private static CampaignUnitTypeData LoadUnitAsset(
            string path,
            string id,
            string displayName,
            string tag,
            int cost,
            int power,
            float move,
            Color color)
        {
            CampaignUnitTypeData data = AssetDatabase.LoadAssetAtPath<CampaignUnitTypeData>(path);
            if (data != null)
            {
                return data;
            }

            CampaignFeature12Setup.EnsureFolder(UnitsFolder);
            data = ScriptableObject.CreateInstance<CampaignUnitTypeData>();
            AssetDatabase.CreateAsset(data, path);

            SerializedObject so = new SerializedObject(data);
            so.FindProperty("unitId").stringValue = id;
            so.FindProperty("unitName").stringValue = displayName;
            so.FindProperty("shortTag").stringValue = tag;
            so.FindProperty("recruitCost").intValue = cost;
            so.FindProperty("combatPower").intValue = power;
            so.FindProperty("movementPointsPerTurn").floatValue = move;
            so.FindProperty("cardColor").colorValue = color;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            return data;
        }

        private static CampaignStateZone[] CreateStatesAndDistrictBases(
            List<PlacedDistrict> districts,
            CampaignFactionData[] clanAssets,
            CampaignUnitTypeData[] unitTypes)
        {
            GameObject statesRoot = new GameObject("States");
            CampaignStateZone[] zoneComponents = new CampaignStateZone[States.Length];
            List<CampaignBaseNode>[] basesPerState = new List<CampaignBaseNode>[States.Length];

            for (int s = 0; s < States.Length; s++)
            {
                StateSpec spec = States[s];
                GameObject stateGo = new GameObject($"State_{spec.Name}");
                stateGo.transform.SetParent(statesRoot.transform, false);
                CampaignStateZone zone = stateGo.AddComponent<CampaignStateZone>();
                zone.Configure(spec.Id, spec.Name, spec.Country, spec.Tint, spec.BoundsXZ);
                zoneComponents[s] = zone;
                basesPerState[s] = new List<CampaignBaseNode>();
            }

            Material baseMat = CreateSolidMaterial($"{MaterialsFolder}/M_CampaignBase_Model.mat", new Color(0.84f, 0.80f, 0.74f, 1f));
            Material poleMat = CreateSolidMaterial($"{MaterialsFolder}/M_CampaignFlagPole.mat", new Color(0.22f, 0.22f, 0.24f, 1f));
            Material bannerMat = CreateSolidMaterial($"{MaterialsFolder}/M_CampaignFlagBanner.mat", Color.white);
            Material ringMat = CreateUnlitLineMaterial($"{MaterialsFolder}/M_CampaignBaseRing.mat", Color.white);

            for (int i = 0; i < districts.Count; i++)
            {
                PlacedDistrict d = districts[i];
                CampaignStateZone parentState = zoneComponents[d.StateIndex];

                GameObject baseGo = new GameObject($"Base_{d.DistrictName}");
                baseGo.transform.SetParent(parentState.transform, false);
                baseGo.transform.position = new Vector3(d.PositionXZ.x, 0f, d.PositionXZ.y);

                CampaignBaseNode node = baseGo.AddComponent<CampaignBaseNode>();
                node.SetRegionMetadata(parentState, d.DistrictName);

                SerializedObject nodeSo = new SerializedObject(node);
                nodeSo.FindProperty("baseName").stringValue = d.DistrictName;
                nodeSo.FindProperty("ownerFaction").objectReferenceValue = clanAssets[d.ClanIndex];
                nodeSo.FindProperty("overrideFootprintSize").vector2Value = new Vector2(3.4f, 3.4f);

                SerializedProperty poolProp = nodeSo.FindProperty("recruitableUnitTypes");
                poolProp.arraySize = unitTypes.Length;
                for (int u = 0; u < unitTypes.Length; u++)
                {
                    poolProp.GetArrayElementAtIndex(u).objectReferenceValue = unitTypes[u];
                }
                nodeSo.ApplyModifiedPropertiesWithoutUndo();

                // Base greybox visual model + collider
                GameObject modelGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                modelGo.name = "Model";
                modelGo.transform.SetParent(baseGo.transform, false);
                modelGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                modelGo.transform.localScale = new Vector3(3.4f, 2.3f, 3.4f);
                Object.DestroyImmediate(modelGo.GetComponent<Collider>());
                modelGo.GetComponent<MeshRenderer>().sharedMaterial = baseMat;

                BoxCollider rootCol = baseGo.AddComponent<BoxCollider>();
                rootCol.center = new Vector3(0f, 1.15f, 0f);
                rootCol.size = new Vector3(3.4f, 2.3f, 3.4f);

                // Flag rig
                GameObject rigGo = new GameObject("FlagRig");
                rigGo.transform.SetParent(baseGo.transform, false);
                rigGo.transform.localPosition = new Vector3(0f, 2.3f, 0f);

                GameObject poleGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                poleGo.name = "Pole";
                poleGo.transform.SetParent(rigGo.transform, false);
                poleGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                poleGo.transform.localScale = new Vector3(0.13f, 1.1f, 0.13f);
                Object.DestroyImmediate(poleGo.GetComponent<Collider>());
                poleGo.GetComponent<MeshRenderer>().sharedMaterial = poleMat;

                GameObject bannerGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bannerGo.name = "Banner";
                bannerGo.transform.SetParent(rigGo.transform, false);
                bannerGo.transform.localPosition = new Vector3(0.68f, 1.75f, 0f);
                bannerGo.transform.localScale = new Vector3(1.25f, 0.78f, 0.1f);
                Object.DestroyImmediate(bannerGo.GetComponent<Collider>());
                MeshRenderer bannerMr = bannerGo.GetComponent<MeshRenderer>();
                bannerMr.sharedMaterial = bannerMat;

                // Ground ring
                GameObject ringGo = new GameObject("GroundRing");
                ringGo.transform.SetParent(baseGo.transform, false);
                ringGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                LineRenderer ringLr = ringGo.AddComponent<LineRenderer>();
                ringLr.sharedMaterial = ringMat;
                ringLr.shadowCastingMode = ShadowCastingMode.Off;
                ringLr.receiveShadows = false;

                CampaignBaseOwnershipVisual visual = baseGo.AddComponent<CampaignBaseOwnershipVisual>();
                SerializedObject visSo = new SerializedObject(visual);
                visSo.FindProperty("baseNode").objectReferenceValue = node;
                visSo.FindProperty("flagRenderer").objectReferenceValue = bannerMr;
                visSo.FindProperty("groundRingRenderer").objectReferenceValue = ringLr;
                visSo.ApplyModifiedPropertiesWithoutUndo();
                visual.RefreshVisual();

                // Flat Mirzapur-style district name label printed on the map surface
                CreateGroundMapLabel(
                    "DistrictLabel",
                    baseGo.transform,
                    new Vector3(0f, 0.05f, -4.3f),
                    d.DistrictName,
                    15f,
                    new Color(0.14f, 0.09f, 0.06f, 0.94f),
                    24f);

                basesPerState[d.StateIndex].Add(node);
            }

            for (int s = 0; s < States.Length; s++)
            {
                zoneComponents[s].SetDistricts(basesPerState[s]);
            }

            return zoneComponents;
        }

        private static void CreateStateWatermarkLabels(CampaignStateZone[] zones)
        {
            for (int i = 0; i < zones.Length; i++)
            {
                CampaignStateZone zone = zones[i];
                if (zone == null) continue;

                Vector2 c = zone.WorldBoundsXZ.center;
                float size = zone.StateId == "delhi" ? 16f : 30f;
                CreateGroundMapLabel(
                    "StateWatermark",
                    zone.transform,
                    new Vector3(c.x, 0.03f, c.y),
                    zone.StateName.ToUpperInvariant(),
                    size,
                    new Color(0.16f, 0.10f, 0.07f, 0.34f),
                    56f);
            }
        }

        private static void CreateGroundMapLabel(
            string goName,
            Transform parent,
            Vector3 localPos,
            string text,
            float fontSize,
            Color color,
            float boxWidth)
        {
            GameObject labelGo = new GameObject(goName);
            labelGo.transform.SetParent(parent, false);
            labelGo.transform.localPosition = localPos;
            labelGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            TextMeshPro tmp = labelGo.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;

            RectTransform rt = tmp.rectTransform;
            rt.sizeDelta = new Vector2(boxWidth, 4f);

            MeshRenderer mr = labelGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static void CreateLighting()
        {
            GameObject lightGo = new GameObject("Directional Light");
            lightGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.94f, 0.84f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            lightGo.AddComponent<UniversalAdditionalLightData>();
        }

        private static CampaignMapBounds CreateMapPlane(Material mapMaterial)
        {
            GameObject quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadGo.name = "CampaignMapPlane";
            quadGo.transform.position = Vector3.zero;
            quadGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            quadGo.transform.localScale = new Vector3(MapSizeXZ.x, MapSizeXZ.y, 1f);

            MeshRenderer mr = quadGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mapMaterial;
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            CampaignMapBounds bounds = quadGo.AddComponent<CampaignMapBounds>();
            SerializedObject so = new SerializedObject(bounds);
            so.FindProperty("mapSize").vector2Value = MapSizeXZ;
            so.FindProperty("edgePadding").floatValue = 8f;
            so.ApplyModifiedPropertiesWithoutUndo();

            return bounds;
        }

        private static Transform CreateSelectionIndicator()
        {
            GameObject indicatorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            indicatorGo.name = "BaseSelectionIndicator";
            Object.DestroyImmediate(indicatorGo.GetComponent<Collider>());

            Material mat = CreateSolidMaterial($"{MaterialsFolder}/M_CampaignSelectionHighlight.mat", new Color(1f, 0.78f, 0.18f, 1f));
            MeshRenderer mr = indicatorGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            indicatorGo.SetActive(false);
            return indicatorGo.transform;
        }

        private static CampaignBaseSelector CreateBaseSelector(Transform selectionIndicator)
        {
            GameObject go = new GameObject("CampaignBaseSelector");
            CampaignBaseSelector selector = go.AddComponent<CampaignBaseSelector>();
            SerializedObject so = new SerializedObject(selector);
            so.FindProperty("selectionIndicator").objectReferenceValue = selectionIndicator;
            so.ApplyModifiedPropertiesWithoutUndo();
            return selector;
        }

        private static CampaignCameraController CreateCameraRig(
            CampaignMapBounds mapBounds,
            Vector3 initialPivot,
            CampaignBaseSelector selector)
        {
            GameObject rigGo = new GameObject("CampaignCameraRig");
            rigGo.transform.position = new Vector3(initialPivot.x, 0f, initialPivot.z);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rigGo.transform, false);

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.06f, 0.05f, 1f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            CampaignCameraController ctrl = rigGo.AddComponent<CampaignCameraController>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("targetCamera").objectReferenceValue = cam;
            so.FindProperty("mapBounds").objectReferenceValue = mapBounds;
            so.FindProperty("defaultZoomDistance").floatValue = 42f;
            so.FindProperty("minZoomDistance").floatValue = 14f;
            so.FindProperty("maxZoomDistance").floatValue = 120f;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (selector != null)
            {
                SerializedObject selSo = new SerializedObject(selector);
                selSo.FindProperty("targetCamera").objectReferenceValue = cam;
                selSo.ApplyModifiedPropertiesWithoutUndo();
            }

            return ctrl;
        }

        private static CampaignFactionRoster CreateRegionalFactionRoster(
            CampaignFactionData[] clanAssets,
            out Dictionary<int, CampaignGeneral> leadersByClan)
        {
            leadersByClan = new Dictionary<int, CampaignGeneral>();
            GameObject go = new GameObject("CampaignFactionRoster");
            CampaignFactionRoster roster = go.AddComponent<CampaignFactionRoster>();

            SerializedObject so = new SerializedObject(roster);
            so.FindProperty("incomePerOwnedBase").intValue = 300;
            so.FindProperty("hireNormalGeneralCost").intValue = 300;

            SerializedProperty statesProp = so.FindProperty("factionStates");
            statesProp.arraySize = clanAssets.Length;

            for (int i = 0; i < clanAssets.Length; i++)
            {
                ClanSpec spec = Clans[i];
                CampaignGeneral leader = new CampaignGeneral(
                    $"{spec.Id}_leader",
                    spec.LeaderName,
                    true,
                    14,
                    25f,
                    clanAssets[i]);
                leadersByClan[i] = leader;

                SerializedProperty stateElem = statesProp.GetArrayElementAtIndex(i);
                stateElem.FindPropertyRelative("faction").objectReferenceValue = clanAssets[i];
                stateElem.FindPropertyRelative("cash").intValue = 1000;

                SerializedProperty gensProp = stateElem.FindPropertyRelative("generals");
                gensProp.arraySize = 1;
                SerializedProperty genProp = gensProp.GetArrayElementAtIndex(0);
                genProp.FindPropertyRelative("generalId").stringValue = leader.GeneralId;
                genProp.FindPropertyRelative("generalName").stringValue = leader.GeneralName;
                genProp.FindPropertyRelative("isFamilyMember").boolValue = true;
                genProp.FindPropertyRelative("powerBonus").intValue = leader.PowerBonus;
                genProp.FindPropertyRelative("movementPointsPerTurn").floatValue = leader.MovementPointsPerTurn;
                genProp.FindPropertyRelative("remainingMovement").floatValue = leader.RemainingMovement;
                genProp.FindPropertyRelative("ownerFaction").objectReferenceValue = clanAssets[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return roster;
        }

        private static void SeedDistrictGarrisonsAndStartingSquads(
            List<PlacedDistrict> districts,
            CampaignStateZone[] stateZones,
            CampaignFactionData[] clanAssets,
            CampaignUnitTypeData[] unitTypes,
            CampaignGangSquad squadPrefab,
            CampaignMapBounds mapBounds,
            Dictionary<int, CampaignGeneral> leadersByClan)
        {
            CampaignUnitTypeData hg = unitTypes[0];
            CampaignUnitTypeData sg = unitTypes[1];
            CampaignUnitTypeData smg = unitTypes[2];

            GameObject squadsRoot = new GameObject("Squads");
            HashSet<int> spawnedLeaderForClan = new HashSet<int>();

            for (int i = 0; i < districts.Count; i++)
            {
                PlacedDistrict d = districts[i];
                CampaignStateZone zone = stateZones[d.StateIndex];
                CampaignBaseNode baseNode = FindDistrictBase(zone, d.DistrictName);
                if (baseNode == null) continue;

                baseNode.Garrison.Clear();
                baseNode.Garrison.TryAddUnit(hg, 2);

                if (!spawnedLeaderForClan.Contains(d.ClanIndex))
                {
                    spawnedLeaderForClan.Add(d.ClanIndex);
                    CampaignFactionData clan = clanAssets[d.ClanIndex];
                    Vector3 spawnPos = mapBounds.ClampPosition(baseNode.GroundPosition + new Vector3(4.8f, 0f, 2.2f));
                    CampaignGangSquad freshPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SquadPrefabPath)?.GetComponent<CampaignGangSquad>();
                    CampaignGangSquad activePrefab = freshPrefab != null ? freshPrefab : squadPrefab;
                    GameObject squadGo = activePrefab != null
                        ? PrefabUtility.InstantiatePrefab(activePrefab.gameObject, squadsRoot.transform) as GameObject
                        : null;
                    CampaignGangSquad squad = squadGo != null
                        ? squadGo.GetComponent<CampaignGangSquad>()
                        : (activePrefab != null ? Object.Instantiate(activePrefab, squadsRoot.transform) : null);
                    if (squad == null)
                    {
                        continue;
                    }
                    squad.transform.position = spawnPos;
                    squad.name = $"Squad_{Clans[d.ClanIndex].Name}";
                    squad.SetOwnerFaction(clan);
                    squad.SetSquadName($"{Clans[d.ClanIndex].LeaderName}'s Crew");

                    CampaignSquadMovement move = squad.GetComponent<CampaignSquadMovement>();
                    if (move != null)
                    {
                        SerializedObject mSo = new SerializedObject(move);
                        mSo.FindProperty("mapBounds").objectReferenceValue = mapBounds;
                        mSo.ApplyModifiedPropertiesWithoutUndo();
                    }

                    squad.UnitRoster.Clear();
                    if (leadersByClan.TryGetValue(d.ClanIndex, out CampaignGeneral leader))
                    {
                        squad.UnitRoster.TryAddGeneralUnit(leader);
                    }
                    squad.UnitRoster.TryAddUnit(hg, 2);
                    squad.UnitRoster.TryAddUnit(clan.IsPlayerControlled ? sg : smg, 1);
                    squad.RecalculateMovementBudget(false);

                    CampaignSquadVisual squadVisual = squad.GetComponent<CampaignSquadVisual>();
                    if (squadVisual != null)
                    {
                        squadVisual.RefreshVisual();
                    }
                }
            }
        }

        private static CampaignBaseNode FindDistrictBase(CampaignStateZone zone, string districtName)
        {
            for (int i = 0; i < zone.Districts.Count; i++)
            {
                if (zone.Districts[i] != null && zone.Districts[i].DistrictName == districtName)
                {
                    return zone.Districts[i];
                }
            }
            return null;
        }

        private static CampaignBaseRecruitmentController CreateRecruitmentController(
            CampaignFactionRoster roster,
            CampaignMapBounds mapBounds,
            CampaignGangSquad squadPrefab)
        {
            GameObject go = new GameObject("CampaignBaseRecruitmentController");
            CampaignBaseRecruitmentController controller = go.AddComponent<CampaignBaseRecruitmentController>();
            GameObject squadsRoot = GameObject.Find("Squads");

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("factionRoster").objectReferenceValue = roster;
            so.FindProperty("mapBounds").objectReferenceValue = mapBounds;
            so.FindProperty("squadPrefab").objectReferenceValue = squadPrefab;
            so.FindProperty("squadsContainer").objectReferenceValue = squadsRoot != null ? squadsRoot.transform : null;
            so.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        private static CampaignBaseRaidController CreateRaidController(
            CampaignBaseSelector selector,
            CampaignBaseRecruitmentController recruitController)
        {
            GameObject go = new GameObject("CampaignBaseRaidController");
            CampaignBaseRaidController controller = go.AddComponent<CampaignBaseRaidController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("selector").objectReferenceValue = selector;
            so.FindProperty("recruitmentController").objectReferenceValue = recruitController;
            so.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        private static CampaignAIController CreateAIController(
            CampaignBaseRaidController raidController,
            CampaignFactionRoster factionRoster,
            CampaignBaseRecruitmentController recruitController)
        {
            GameObject go = new GameObject("CampaignAIController");
            CampaignAIController ai = go.AddComponent<CampaignAIController>();
            SerializedObject so = new SerializedObject(ai);
            so.FindProperty("raidController").objectReferenceValue = raidController;
            so.FindProperty("factionRoster").objectReferenceValue = factionRoster;
            so.FindProperty("recruitmentController").objectReferenceValue = recruitController;
            so.FindProperty("postActionDelaySeconds").floatValue = 0.05f;
            so.FindProperty("maxMoveWaitSeconds").floatValue = 2.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return ai;
        }

        private static CampaignTurnManager CreateTurnManager(
            CampaignAIController aiController,
            CampaignFactionRoster factionRoster)
        {
            GameObject go = new GameObject("CampaignTurnManager");
            CampaignTurnManager manager = go.AddComponent<CampaignTurnManager>();
            SerializedObject so = new SerializedObject(manager);
            so.FindProperty("aiController").objectReferenceValue = aiController;
            so.FindProperty("factionRoster").objectReferenceValue = factionRoster;
            so.ApplyModifiedPropertiesWithoutUndo();
            return manager;
        }

        private static void EnsureInputSystemEventSystem()
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        private static GameObject CreateRegionalCanvasAndHUD(
            CampaignTurnManager turnManager,
            CampaignFactionRoster factionRoster,
            CampaignBaseRaidController raidController)
        {
            GameObject canvasGo = new GameObject("CampaignUICanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Top-left Turn + Cash Badges
            GameObject turnBadge = CampaignFeature12Setup.CreateUIObject("TurnBadge", canvasGo.transform);
            turnBadge.AddComponent<Image>().color = new Color(0.11f, 0.12f, 0.15f, 0.92f);
            RectTransform tRt = turnBadge.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(0f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.anchoredPosition = new Vector2(28f, -24f);
            tRt.sizeDelta = new Vector2(190f, 58f);

            TMP_Text turnText = CampaignFeature12Setup.CreateTMPText("TurnText", turnBadge.transform, "Turn 1", 26f, FontStyles.Bold, new Color(1f, 0.85f, 0.35f, 1f), TextAlignmentOptions.Center);
            turnText.rectTransform.anchorMin = Vector2.zero;
            turnText.rectTransform.anchorMax = Vector2.one;
            turnText.rectTransform.offsetMin = Vector2.zero;
            turnText.rectTransform.offsetMax = Vector2.zero;

            GameObject cashBadge = CampaignFeature12Setup.CreateUIObject("CashBadge", canvasGo.transform);
            cashBadge.AddComponent<Image>().color = new Color(0.11f, 0.12f, 0.15f, 0.92f);
            RectTransform cRt = cashBadge.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(0f, 1f);
            cRt.pivot = new Vector2(0f, 1f);
            cRt.anchoredPosition = new Vector2(230f, -24f);
            cRt.sizeDelta = new Vector2(360f, 58f);

            TMP_Text cashText = CampaignFeature12Setup.CreateTMPText("CashText", cashBadge.transform, "Cash: Rs. 1,000", 20f, FontStyles.Bold, new Color(0.45f, 0.95f, 0.62f, 1f), TextAlignmentOptions.Center);
            cashText.rectTransform.anchorMin = Vector2.zero;
            cashText.rectTransform.anchorMax = Vector2.one;
            cashText.rectTransform.offsetMin = Vector2.zero;
            cashText.rectTransform.offsetMax = Vector2.zero;

            // Bottom-right End Turn Button
            Button endTurnBtn = CampaignFeature12Setup.CreateUIButton("EndTurnButton", canvasGo.transform, "End Turn", new Color(0.80f, 0.44f, 0.14f, 1f), 26f);
            RectTransform endRt = endTurnBtn.GetComponent<RectTransform>();
            endRt.anchorMin = new Vector2(1f, 0f);
            endRt.anchorMax = new Vector2(1f, 0f);
            endRt.pivot = new Vector2(1f, 0f);
            endRt.anchoredPosition = new Vector2(-28f, 24f);
            endRt.sizeDelta = new Vector2(220f, 76f);

            CampaignTurnHUD hud = canvasGo.AddComponent<CampaignTurnHUD>();
            SerializedObject hudSo = new SerializedObject(hud);
            hudSo.FindProperty("turnManager").objectReferenceValue = turnManager;
            hudSo.FindProperty("factionRoster").objectReferenceValue = factionRoster;
            hudSo.FindProperty("raidController").objectReferenceValue = raidController;
            hudSo.FindProperty("turnText").objectReferenceValue = turnText;
            hudSo.FindProperty("cashText").objectReferenceValue = cashText;
            hudSo.FindProperty("endTurnButton").objectReferenceValue = endTurnBtn;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            // Pre-Battle Raid Modal
            CreateRaidModal(canvasGo, raidController);
            return canvasGo;
        }

        private static void CreateRaidModal(GameObject canvasGo, CampaignBaseRaidController raidController)
        {
            GameObject modalGo = CampaignFeature12Setup.CreateUIObject("BaseRaidModal", canvasGo.transform);
            modalGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.58f);
            RectTransform mRt = modalGo.GetComponent<RectTransform>();
            mRt.anchorMin = Vector2.zero;
            mRt.anchorMax = Vector2.one;

            GameObject cardGo = CampaignFeature12Setup.CreateUIObject("RaidCard", modalGo.transform);
            cardGo.AddComponent<Image>().color = new Color(0.11f, 0.12f, 0.15f, 0.98f);
            RectTransform cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(680f, 340f);

            TMP_Text titleText = CampaignFeature12Setup.CreateTMPText("TitleText", cardGo.transform, "Raid Base?", 30f, FontStyles.Bold, new Color(1f, 0.85f, 0.35f, 1f), TextAlignmentOptions.Center);
            RectTransform titleRt = titleText.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.offsetMin = new Vector2(28f, -78f);
            titleRt.offsetMax = new Vector2(-28f, -24f);

            TMP_Text detailsText = CampaignFeature12Setup.CreateTMPText("DetailsText", cardGo.transform, "Attacker vs Defender", 20f, FontStyles.Normal, new Color(0.90f, 0.92f, 0.95f, 1f), TextAlignmentOptions.Center);
            RectTransform dRt = detailsText.rectTransform;
            dRt.anchorMin = Vector2.zero;
            dRt.anchorMax = Vector2.one;
            dRt.offsetMin = new Vector2(32f, 108f);
            dRt.offsetMax = new Vector2(-32f, -88f);

            GameObject rowGo = CampaignFeature12Setup.CreateUIObject("ButtonsRow", cardGo.transform);
            RectTransform rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 0f);
            rowRt.anchorMax = new Vector2(1f, 0f);
            rowRt.pivot = new Vector2(0.5f, 0f);
            rowRt.offsetMin = new Vector2(28f, 24f);
            rowRt.offsetMax = new Vector2(-28f, 92f);

            HorizontalLayoutGroup layout = rowGo.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 18f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            Button captureBtn = CampaignFeature12Setup.CreateUIButton("CaptureButton", rowGo.transform, "Auto-Resolve", new Color(0.16f, 0.58f, 0.36f, 1f), 22f);
            Button cancelBtn = CampaignFeature12Setup.CreateUIButton("CancelButton", rowGo.transform, "Retreat", new Color(0.62f, 0.22f, 0.22f, 1f), 22f);

            CampaignBaseRaidPanelUI raidPanel = canvasGo.AddComponent<CampaignBaseRaidPanelUI>();
            SerializedObject so = new SerializedObject(raidPanel);
            so.FindProperty("raidController").objectReferenceValue = raidController;
            so.FindProperty("panelRoot").objectReferenceValue = modalGo;
            so.FindProperty("titleText").objectReferenceValue = titleText;
            so.FindProperty("detailsText").objectReferenceValue = detailsText;
            so.FindProperty("captureButton").objectReferenceValue = captureBtn;
            so.FindProperty("cancelButton").objectReferenceValue = cancelBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            modalGo.SetActive(false);
        }

        private static Vector3 GetClanFocusPosition(List<PlacedDistrict> districts, int clanIndex)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int i = 0; i < districts.Count; i++)
            {
                if (districts[i].ClanIndex == clanIndex)
                {
                    sum += new Vector3(districts[i].PositionXZ.x, 0f, districts[i].PositionXZ.y);
                    count++;
                }
            }

            return count > 0 ? sum / count : Vector3.zero;
        }

        private static int FindClanIndex(string clanId)
        {
            for (int i = 0; i < Clans.Length; i++)
            {
                if (Clans[i].Id == clanId) return i;
            }
            return -1;
        }

        private static Material CreateOrUpdateParchmentMaterial(string assetPath, Texture2D mapTexture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetTexture("_BaseMap", mapTexture);
            mat.SetTexture("_MainTex", mapTexture);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateSolidMaterial(string assetPath, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);
            mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateUnlitLineMaterial(string assetPath, Color color)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_Color", color);
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
