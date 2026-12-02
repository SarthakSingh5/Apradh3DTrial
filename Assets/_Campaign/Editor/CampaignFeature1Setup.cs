using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Creates the Feature 1 greybox campaign scene (flat map plane, box bases, and camera rig)
    /// strictly inside Assets/_Campaign/.
    /// </summary>
    public static class CampaignFeature1Setup
    {
        private const string CampaignRoot = "Assets/_Campaign";
        private const string ScenesFolder = "Assets/_Campaign/Scenes";
        private const string MaterialsFolder = "Assets/_Campaign/Materials";
        private const string ScenePath = "Assets/_Campaign/Scenes/CampaignMap.unity";

        private struct BasePreset
        {
            public string Name;
            public Vector2 MapXZ;
            public Vector3 Scale;
            public Color Color;
        }

        private static readonly BasePreset[] DefaultBases =
        {
            new BasePreset { Name = "Base_01_Mirzapur",  MapXZ = new Vector2(-22f, -14f), Scale = new Vector3(4.5f, 2.8f, 4.5f), Color = new Color(0.22f, 0.56f, 0.36f) },
            new BasePreset { Name = "Base_02_Varanasi",  MapXZ = new Vector2(0f, 2f),     Scale = new Vector3(5.0f, 3.2f, 5.0f), Color = new Color(0.76f, 0.28f, 0.24f) },
            new BasePreset { Name = "Base_03_Jaunpur",   MapXZ = new Vector2(-26f, 18f),  Scale = new Vector3(4.0f, 2.5f, 4.0f), Color = new Color(0.78f, 0.58f, 0.22f) },
            new BasePreset { Name = "Base_04_Ghazipur",  MapXZ = new Vector2(20f, -10f),  Scale = new Vector3(4.0f, 2.5f, 4.0f), Color = new Color(0.55f, 0.55f, 0.58f) },
            new BasePreset { Name = "Base_05_Ballia",    MapXZ = new Vector2(32f, 24f),   Scale = new Vector3(4.2f, 2.6f, 4.2f), Color = new Color(0.76f, 0.28f, 0.24f) },
            new BasePreset { Name = "Base_06_Azamgarh",  MapXZ = new Vector2(6f, 26f),    Scale = new Vector3(4.0f, 2.5f, 4.0f), Color = new Color(0.55f, 0.55f, 0.58f) },
        };

        [MenuItem("Apradh/Campaign/Create Feature 1 Greybox Scene")]
        public static void CreateFeature1GreyboxScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EnsureFolder(CampaignRoot);
            EnsureFolder(ScenesFolder);
            EnsureFolder(MaterialsFolder);

            Material mapMaterial = CreateOrUpdateMaterial(
                $"{MaterialsFolder}/M_CampaignMap_Plane.mat",
                new Color(0.76f, 0.67f, 0.54f),
                0.1f);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateLighting();
            CampaignMapBounds mapBounds = CreateMapPlane(mapMaterial);
            CreatePlaceholderBases();
            CampaignCameraController cameraController = CreateCameraRig(mapBounds);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = cameraController.gameObject;
            Debug.Log($"[Campaign] Feature 1 greybox scene created at '{ScenePath}'. Press Play to test camera panning (Left/Middle drag or WASD/Arrows) and Scroll zoom.");
        }

        private static void CreateLighting()
        {
            GameObject lightGo = new GameObject("Directional Light");
            lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;

            lightGo.AddComponent<UniversalAdditionalLightData>();
        }

        private static CampaignMapBounds CreateMapPlane(Material mapMaterial)
        {
            GameObject planeGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            planeGo.name = "CampaignMapPlane";
            planeGo.transform.position = Vector3.zero;
            planeGo.transform.localScale = new Vector3(10f, 1f, 10f); // 100 x 100 world units

            MeshRenderer renderer = planeGo.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mapMaterial;

            CampaignMapBounds bounds = planeGo.AddComponent<CampaignMapBounds>();
            bounds.SyncFromUnityPlaneTransform();
            return bounds;
        }

        private static void CreatePlaceholderBases()
        {
            GameObject basesRoot = new GameObject("Bases");

            for (int i = 0; i < DefaultBases.Length; i++)
            {
                BasePreset preset = DefaultBases[i];
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = preset.Name;
                box.transform.SetParent(basesRoot.transform, false);
                box.transform.localScale = preset.Scale;
                box.transform.position = new Vector3(preset.MapXZ.x, preset.Scale.y * 0.5f, preset.MapXZ.y);

                Material baseMat = CreateOrUpdateMaterial(
                    $"{MaterialsFolder}/M_{preset.Name}.mat",
                    preset.Color,
                    0.2f);
                box.GetComponent<MeshRenderer>().sharedMaterial = baseMat;

                CampaignBaseNode node = box.AddComponent<CampaignBaseNode>();
                SerializedObject so = new SerializedObject(node);
                so.FindProperty("baseName").stringValue = preset.Name;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static CampaignCameraController CreateCameraRig(CampaignMapBounds mapBounds)
        {
            GameObject rigGo = new GameObject("CampaignCameraRig");
            rigGo.transform.position = Vector3.zero;

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rigGo.transform, false);

            Quaternion initialPitch = Quaternion.Euler(55f, 0f, 0f);
            camGo.transform.localRotation = initialPitch;
            camGo.transform.localPosition = initialPitch * new Vector3(0f, 0f, -32f);

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 500f;

            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            CampaignCameraController controller = rigGo.AddComponent<CampaignCameraController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("targetCamera").objectReferenceValue = cam;
            so.FindProperty("mapBounds").objectReferenceValue = mapBounds;
            so.ApplyModifiedPropertiesWithoutUndo();

            return controller;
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

