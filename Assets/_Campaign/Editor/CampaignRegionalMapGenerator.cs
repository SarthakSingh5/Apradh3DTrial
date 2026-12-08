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

        private static readonly Vector2 MapSizeXZ = new Vector2(260f, 230f);

        private struct StateSpec
        {
            public string Id;
            public string Name;
            public CampaignCountryRegion Country;
            public Rect BoundsXZ;
            public Vector2 LabelPosXZ;
            public Color Tint;
            public Vector2[] PolygonXZ;
        }

        private struct ZonePlacementSpec
        {
            public string ClanId;
            public int StateIndex;
            public float MinX;
            public float MaxX;
            public float MinZ;
            public float MaxZ;
            public bool UseOrCondition; // When true: passes if (x >= MinX || z <= MaxZ) style complement
            public float InwardMargin;
            public float PreferredSpacing;
            public int MinDistricts;
            public int MaxDistricts;
            public string[] DistrictPool;

            public bool MatchesRegion(Vector2 p)
            {
                if (!UseOrCondition)
                {
                    return p.x >= MinX && p.x <= MaxX && p.y >= MinZ && p.y <= MaxZ;
                }

                // Used for asymmetric L-shaped remainder zones (e.g. Central/East UP or W/S Rajasthan)
                return p.x >= MinX || p.y <= MaxZ;
            }
        }

        private struct ClanSpec
        {
            public string Id;
            public string Name;
            public string Group;
            public Color Color;
            public string LeaderName;
            public int Aggressiveness;
            public int Reliability;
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
            // 0: Khyber Pakhtunkhwa (Real GeoJSON ADM1 boundary)
            new StateSpec
            {
                Id = "kpk",
                Name = "Khyber Pakhtunkhwa",
                Country = CampaignCountryRegion.Pakistan,
                BoundsXZ = new Rect(-80.92f, 15.61f, 61.97f, 84.91f),
                LabelPosXZ = new Vector2(-39.8f, 72.0f),
                Tint = new Color(0.62f, 0.52f, 0.36f, 1f),
                PolygonXZ = new[]
                {
                    new Vector2(-67.88f, 16.11f), new Vector2(-64.32f, 18.79f), new Vector2(-61.52f, 18.12f), new Vector2(-60.15f, 20.40f), new Vector2(-60.30f, 23.74f), new Vector2(-54.59f, 34.52f), new Vector2(-56.97f, 38.66f), new Vector2(-56.90f, 41.91f), new Vector2(-52.69f, 43.74f), new Vector2(-53.20f, 46.56f), new Vector2(-49.58f, 45.13f), new Vector2(-49.43f, 48.68f), new Vector2(-40.23f, 58.61f), new Vector2(-38.06f, 56.90f), new Vector2(-36.61f, 57.73f), new Vector2(-35.05f, 54.79f), new Vector2(-31.32f, 55.95f), new Vector2(-27.39f, 59.49f), new Vector2(-27.90f, 66.27f), new Vector2(-25.07f, 66.63f), new Vector2(-24.00f, 69.71f), new Vector2(-19.86f, 71.93f), new Vector2(-19.45f, 74.52f), new Vector2(-24.41f, 76.64f), new Vector2(-23.74f, 79.69f), new Vector2(-30.62f, 81.98f), new Vector2(-31.65f, 85.03f), new Vector2(-39.11f, 85.76f), new Vector2(-38.77f, 90.34f), new Vector2(-31.89f, 96.94f), new Vector2(-22.14f, 97.52f), new Vector2(-24.51f, 100.02f), new Vector2(-38.07f, 99.39f), new Vector2(-42.91f, 98.00f), new Vector2(-48.31f, 93.69f), new Vector2(-50.33f, 94.21f), new Vector2(-56.09f, 88.05f), new Vector2(-52.53f, 85.19f), new Vector2(-50.30f, 79.37f), new Vector2(-52.41f, 72.40f), new Vector2(-58.79f, 66.63f), new Vector2(-56.68f, 63.47f), new Vector2(-56.95f, 60.33f), new Vector2(-60.42f, 57.77f), new Vector2(-72.62f, 58.48f), new Vector2(-67.28f, 49.05f), new Vector2(-71.76f, 45.58f), new Vector2(-77.10f, 45.15f), new Vector2(-75.61f, 41.18f), new Vector2(-80.21f, 35.73f), new Vector2(-80.42f, 30.89f), new Vector2(-78.79f, 27.55f), new Vector2(-72.66f, 29.35f), new Vector2(-71.21f, 26.60f), new Vector2(-71.65f, 21.80f), new Vector2(-70.34f, 19.67f), new Vector2(-67.85f, 21.05f)
                }
            },
            // 1: Punjab (Pakistan) (Real GeoJSON ADM1 boundary)
            new StateSpec
            {
                Id = "punjab_pk",
                Name = "Punjab (PK)",
                Country = CampaignCountryRegion.Pakistan,
                BoundsXZ = new Rect(-79.80f, -33.13f, 77.07f, 92.89f),
                LabelPosXZ = new Vector2(-38.1f, 21.0f),
                Tint = new Color(0.74f, 0.58f, 0.38f, 1f),
                PolygonXZ = new[]
                {
                    new Vector2(-70.91f, -29.78f), new Vector2(-69.62f, -30.83f), new Vector2(-65.21f, -27.98f), new Vector2(-62.53f, -32.46f), new Vector2(-62.19f, -32.59f), new Vector2(-60.20f, -32.63f), new Vector2(-48.06f, -28.76f), new Vector2(-42.00f, -17.16f), new Vector2(-34.94f, -13.36f), new Vector2(-30.89f, -6.21f), new Vector2(-29.26f, -0.16f), new Vector2(-22.21f, 3.22f), new Vector2(-22.51f, 7.16f), new Vector2(-12.14f, 16.27f), new Vector2(-14.54f, 17.51f), new Vector2(-13.17f, 21.82f), new Vector2(-14.36f, 26.82f), new Vector2(-9.49f, 30.72f), new Vector2(-5.43f, 31.01f), new Vector2(-3.23f, 33.44f), new Vector2(-7.24f, 36.80f), new Vector2(-12.13f, 36.77f), new Vector2(-12.35f, 41.51f), new Vector2(-16.30f, 40.83f), new Vector2(-25.64f, 45.08f), new Vector2(-26.37f, 56.80f), new Vector2(-27.85f, 59.26f), new Vector2(-30.06f, 56.94f), new Vector2(-37.75f, 56.85f), new Vector2(-40.38f, 58.53f), new Vector2(-43.05f, 55.06f), new Vector2(-45.61f, 54.17f), new Vector2(-46.61f, 50.73f), new Vector2(-49.43f, 48.68f), new Vector2(-49.58f, 45.13f), new Vector2(-53.20f, 46.56f), new Vector2(-52.69f, 43.74f), new Vector2(-56.90f, 41.91f), new Vector2(-56.97f, 38.66f), new Vector2(-54.59f, 34.52f), new Vector2(-60.30f, 23.74f), new Vector2(-61.18f, 18.31f), new Vector2(-64.32f, 18.79f), new Vector2(-67.67f, 16.32f), new Vector2(-68.27f, 12.76f), new Vector2(-70.45f, 10.46f), new Vector2(-71.83f, 5.09f), new Vector2(-70.68f, 3.60f), new Vector2(-76.11f, -5.22f), new Vector2(-76.38f, -8.02f), new Vector2(-73.99f, -10.64f), new Vector2(-77.27f, -15.88f), new Vector2(-76.61f, -17.78f), new Vector2(-79.30f, -20.82f), new Vector2(-78.52f, -22.32f), new Vector2(-76.59f, -21.59f), new Vector2(-73.66f, -22.86f), new Vector2(-73.00f, -26.92f)
                }
            },
            // 2: Sindh (Real GeoJSON ADM1 boundary)
            new StateSpec
            {
                Id = "sindh",
                Name = "Sindh",
                Country = CampaignCountryRegion.Pakistan,
                BoundsXZ = new Rect(-113.33f, -90.81f, 56.71f, 69.03f),
                LabelPosXZ = new Vector2(-85.0f, -64.8f),
                Tint = new Color(0.78f, 0.48f, 0.33f, 1f),
                PolygonXZ = new[]
                {
                    new Vector2(-101.58f, -88.86f), new Vector2(-98.36f, -89.77f), new Vector2(-97.58f, -88.38f), new Vector2(-95.92f, -90.31f), new Vector2(-95.41f, -88.60f), new Vector2(-91.38f, -86.88f), new Vector2(-86.67f, -87.20f), new Vector2(-86.60f, -82.40f), new Vector2(-76.04f, -82.48f), new Vector2(-74.44f, -84.12f), new Vector2(-70.62f, -84.18f), new Vector2(-64.64f, -80.76f), new Vector2(-63.71f, -83.02f), new Vector2(-61.30f, -83.50f), new Vector2(-57.12f, -80.76f), new Vector2(-58.47f, -79.62f), new Vector2(-57.62f, -76.77f), new Vector2(-59.89f, -70.19f), new Vector2(-62.86f, -66.40f), new Vector2(-63.03f, -61.99f), new Vector2(-67.91f, -61.75f), new Vector2(-70.24f, -58.44f), new Vector2(-69.41f, -49.49f), new Vector2(-73.91f, -49.00f), new Vector2(-77.84f, -46.39f), new Vector2(-77.03f, -40.77f), new Vector2(-69.62f, -30.83f), new Vector2(-72.79f, -27.42f), new Vector2(-73.66f, -22.86f), new Vector2(-75.32f, -22.28f), new Vector2(-89.50f, -23.07f), new Vector2(-98.17f, -30.42f), new Vector2(-102.88f, -30.83f), new Vector2(-105.71f, -36.65f), new Vector2(-106.50f, -48.78f), new Vector2(-102.93f, -57.04f), new Vector2(-102.97f, -61.46f), new Vector2(-108.88f, -71.80f), new Vector2(-112.83f, -73.69f), new Vector2(-106.54f, -76.01f), new Vector2(-104.36f, -85.36f)
                }
            },
            // 3: Punjab (India) (Real GeoJSON ADM1 boundary)
            new StateSpec
            {
                Id = "punjab_in",
                Name = "Punjab",
                Country = CampaignCountryRegion.India,
                BoundsXZ = new Rect(-22.78f, -6.55f, 39.39f, 44.07f),
                LabelPosXZ = new Vector2(-1.5f, 11.9f),
                Tint = new Color(0.76f, 0.62f, 0.36f, 1f),
                PolygonXZ = new[]
                {
                    new Vector2(15.61f, 8.39f), new Vector2(15.37f, 10.46f), new Vector2(13.21f, 11.36f), new Vector2(15.12f, 12.11f), new Vector2(12.20f, 15.07f), new Vector2(12.42f, 18.32f), new Vector2(9.88f, 19.13f), new Vector2(9.05f, 21.43f), new Vector2(8.41f, 19.75f), new Vector2(6.61f, 19.53f), new Vector2(3.23f, 28.87f), new Vector2(-0.73f, 30.60f), new Vector2(0.25f, 31.89f), new Vector2(-0.45f, 33.02f), new Vector2(3.54f, 35.29f), new Vector2(2.33f, 37.02f), new Vector2(-1.51f, 33.61f), new Vector2(-2.06f, 34.60f), new Vector2(-3.92f, 34.61f), new Vector2(-3.53f, 32.87f), new Vector2(-4.93f, 31.06f), new Vector2(-9.72f, 30.37f), new Vector2(-10.48f, 28.99f), new Vector2(-13.13f, 27.99f), new Vector2(-14.66f, 25.46f), new Vector2(-12.55f, 21.26f), new Vector2(-13.84f, 20.37f), new Vector2(-14.36f, 17.00f), new Vector2(-13.59f, 16.27f), new Vector2(-12.11f, 16.94f), new Vector2(-12.03f, 16.16f), new Vector2(-15.54f, 14.22f), new Vector2(-19.86f, 8.17f), new Vector2(-21.59f, 7.69f), new Vector2(-21.76f, 6.35f), new Vector2(-22.28f, 5.80f), new Vector2(-21.08f, 2.33f), new Vector2(-22.09f, 0.21f), new Vector2(-12.64f, -0.80f), new Vector2(-10.56f, 0.48f), new Vector2(-8.32f, -1.33f), new Vector2(-7.09f, -0.61f), new Vector2(-6.94f, -2.21f), new Vector2(-5.80f, -1.71f), new Vector2(-5.17f, -2.97f), new Vector2(-6.10f, -4.19f), new Vector2(-5.25f, -6.05f), new Vector2(-2.43f, -2.20f), new Vector2(-0.92f, -3.19f), new Vector2(2.28f, -2.10f), new Vector2(4.16f, -3.37f), new Vector2(7.13f, -1.76f), new Vector2(6.96f, 2.86f), new Vector2(8.40f, 1.97f), new Vector2(9.67f, 3.38f), new Vector2(11.22f, 1.69f), new Vector2(12.60f, 3.27f), new Vector2(11.35f, 4.39f), new Vector2(13.73f, 5.66f), new Vector2(13.66f, 6.77f), new Vector2(16.11f, 6.17f)
                }
            },
            // 4: Haryana (Real GeoJSON ADM1 boundary)
            new StateSpec
            {
                Id = "haryana",
                Name = "Haryana",
                Country = CampaignCountryRegion.India,
                BoundsXZ = new Rect(-15.27f, -33.93f, 40.28f, 48.16f),
                LabelPosXZ = new Vector2(8.1f, -11.8f),
                Tint = new Color(0.80f, 0.56f, 0.38f, 1f),
                PolygonXZ = new[]
                {
                    new Vector2(-13.03f, -3.01f), new Vector2(-13.55f, -5.73f), new Vector2(-12.96f, -6.34f), new Vector2(-14.05f, -7.42f), new Vector2(-13.24f, -9.16f), new Vector2(-10.09f, -8.06f), new Vector2(-7.26f, -10.58f), new Vector2(-3.05f, -10.20f), new Vector2(-3.54f, -11.91f), new Vector2(-2.61f, -13.79f), new Vector2(-1.65f, -13.86f), new Vector2(-2.26f, -15.02f), new Vector2(-1.15f, -19.52f), new Vector2(1.70f, -21.84f), new Vector2(1.55f, -22.61f), new Vector2(3.33f, -23.02f), new Vector2(5.55f, -26.22f), new Vector2(3.58f, -27.14f), new Vector2(4.87f, -27.34f), new Vector2(3.51f, -29.43f), new Vector2(4.19f, -30.71f), new Vector2(7.09f, -31.07f), new Vector2(6.34f, -28.57f), new Vector2(6.62f, -27.62f), new Vector2(8.66f, -27.97f), new Vector2(8.14f, -26.99f), new Vector2(8.88f, -26.60f), new Vector2(8.03f, -25.81f), new Vector2(10.33f, -26.26f), new Vector2(9.98f, -27.12f), new Vector2(10.66f, -27.54f), new Vector2(10.07f, -27.80f), new Vector2(11.19f, -27.92f), new Vector2(11.24f, -28.94f), new Vector2(15.25f, -25.22f), new Vector2(16.55f, -26.40f), new Vector2(15.53f, -32.75f), new Vector2(16.66f, -33.43f), new Vector2(16.92f, -32.23f), new Vector2(17.99f, -32.21f), new Vector2(17.48f, -31.00f), new Vector2(19.97f, -31.53f), new Vector2(22.22f, -30.52f), new Vector2(23.66f, -29.37f), new Vector2(23.35f, -28.01f), new Vector2(22.88f, -27.14f), new Vector2(23.83f, -24.90f), new Vector2(23.11f, -24.76f), new Vector2(23.26f, -23.05f), new Vector2(22.36f, -21.82f), new Vector2(21.26f, -20.97f), new Vector2(19.11f, -22.54f), new Vector2(18.11f, -20.96f), new Vector2(15.46f, -21.15f), new Vector2(14.89f, -20.10f), new Vector2(16.21f, -19.30f), new Vector2(16.30f, -16.55f), new Vector2(19.78f, -15.63f), new Vector2(18.60f, -12.52f), new Vector2(18.42f, -2.89f), new Vector2(20.39f, 1.17f), new Vector2(22.23f, 2.09f), new Vector2(24.51f, 5.93f), new Vector2(23.49f, 7.02f), new Vector2(22.49f, 6.32f), new Vector2(22.65f, 7.19f), new Vector2(22.00f, 6.51f), new Vector2(19.56f, 7.33f), new Vector2(18.46f, 8.76f), new Vector2(19.02f, 10.51f), new Vector2(17.18f, 11.32f), new Vector2(15.87f, 13.65f), new Vector2(14.10f, 13.73f), new Vector2(15.12f, 12.11f), new Vector2(14.81f, 10.20f), new Vector2(15.99f, 9.43f), new Vector2(15.49f, 6.82f), new Vector2(16.11f, 6.17f), new Vector2(13.66f, 6.77f), new Vector2(13.73f, 5.66f), new Vector2(11.35f, 4.39f), new Vector2(12.60f, 3.27f), new Vector2(12.07f, 3.55f), new Vector2(12.42f, 2.76f), new Vector2(11.22f, 1.69f), new Vector2(9.67f, 3.38f), new Vector2(8.40f, 1.97f), new Vector2(6.96f, 2.86f), new Vector2(7.54f, 1.88f), new Vector2(6.52f, -0.48f), new Vector2(7.42f, -1.55f), new Vector2(4.90f, -3.14f), new Vector2(2.72f, -3.05f), new Vector2(1.58f, -1.99f), new Vector2(-0.92f, -3.19f), new Vector2(-2.43f, -2.20f), new Vector2(-4.49f, -4.85f), new Vector2(-4.32f, -5.78f), new Vector2(-5.25f, -6.05f), new Vector2(-6.10f, -4.19f), new Vector2(-5.22f, -3.18f), new Vector2(-5.56f, -1.84f), new Vector2(-6.31f, -2.67f), new Vector2(-6.97f, -0.68f), new Vector2(-8.32f, -1.33f), new Vector2(-10.56f, 0.48f), new Vector2(-12.64f, -0.80f), new Vector2(-14.09f, -0.15f), new Vector2(-13.72f, -1.30f), new Vector2(-14.77f, -3.11f)
                }
            },
            // 5: Delhi (Real GeoJSON ADM1 boundary)
            new StateSpec
            {
                Id = "delhi",
                Name = "Delhi",
                Country = CampaignCountryRegion.India,
                BoundsXZ = new Rect(14.40f, -23.04f, 7.38f, 7.94f),
                LabelPosXZ = new Vector2(18.6f, -19.1f),
                Tint = new Color(0.74f, 0.42f, 0.34f, 1f),
                PolygonXZ = new[]
                {
                    new Vector2(14.90f, -19.97f), new Vector2(15.46f, -21.15f), new Vector2(17.05f, -20.95f), new Vector2(17.00f, -20.56f), new Vector2(18.11f, -20.96f), new Vector2(18.43f, -21.22f), new Vector2(18.47f, -21.95f), new Vector2(19.11f, -22.54f), new Vector2(20.05f, -22.26f), new Vector2(19.97f, -21.47f), new Vector2(21.02f, -21.31f), new Vector2(21.28f, -20.86f), new Vector2(20.67f, -20.00f), new Vector2(21.22f, -19.58f), new Vector2(20.89f, -19.11f), new Vector2(21.08f, -18.07f), new Vector2(20.58f, -18.17f), new Vector2(19.42f, -16.84f), new Vector2(19.74f, -16.44f), new Vector2(19.61f, -16.00f), new Vector2(18.72f, -16.26f), new Vector2(18.68f, -15.91f), new Vector2(17.95f, -15.60f), new Vector2(17.42f, -16.35f), new Vector2(16.30f, -16.55f), new Vector2(16.27f, -18.08f), new Vector2(16.51f, -18.27f), new Vector2(15.98f, -18.99f), new Vector2(16.21f, -19.30f), new Vector2(15.51f, -19.25f), new Vector2(15.21f, -19.92f), new Vector2(14.97f, -19.94f)
                }
            },
            // 6: Rajasthan (Real GeoJSON ADM1 boundary)
            new StateSpec
            {
                Id = "rajasthan",
                Name = "Rajasthan",
                Country = CampaignCountryRegion.India,
                BoundsXZ = new Rect(-77.67f, -100.52f, 110.90f, 104.48f),
                LabelPosXZ = new Vector2(-22.2f, -44.0f),
                Tint = new Color(0.82f, 0.52f, 0.32f, 1f),
                PolygonXZ = new[]
                {
                    new Vector2(-73.75f, -37.95f), new Vector2(-76.21f, -40.25f), new Vector2(-77.17f, -46.63f), new Vector2(-68.83f, -49.42f), new Vector2(-69.77f, -58.31f), new Vector2(-67.65f, -61.56f), new Vector2(-62.73f, -61.73f), new Vector2(-62.67f, -66.15f), new Vector2(-57.64f, -76.01f), new Vector2(-54.84f, -77.48f), new Vector2(-51.81f, -76.48f), new Vector2(-47.75f, -77.58f), new Vector2(-45.12f, -76.09f), new Vector2(-41.53f, -77.30f), new Vector2(-42.80f, -77.92f), new Vector2(-40.15f, -80.40f), new Vector2(-39.12f, -78.88f), new Vector2(-34.45f, -81.52f), new Vector2(-32.24f, -79.19f), new Vector2(-32.37f, -80.66f), new Vector2(-30.58f, -81.14f), new Vector2(-32.48f, -83.59f), new Vector2(-30.28f, -86.38f), new Vector2(-28.78f, -84.90f), new Vector2(-28.91f, -89.44f), new Vector2(-26.76f, -92.11f), new Vector2(-25.10f, -91.90f), new Vector2(-25.45f, -94.41f), new Vector2(-21.24f, -95.39f), new Vector2(-16.69f, -100.02f), new Vector2(-11.45f, -97.89f), new Vector2(-14.31f, -96.15f), new Vector2(-9.00f, -91.80f), new Vector2(-8.43f, -86.04f), new Vector2(-9.50f, -83.12f), new Vector2(-11.38f, -82.74f), new Vector2(-10.04f, -79.97f), new Vector2(-11.87f, -79.36f), new Vector2(-10.72f, -75.11f), new Vector2(-9.60f, -77.22f), new Vector2(-8.00f, -75.80f), new Vector2(-10.10f, -75.16f), new Vector2(-10.18f, -72.36f), new Vector2(-7.78f, -74.17f), new Vector2(-6.12f, -71.22f), new Vector2(-4.01f, -71.32f), new Vector2(-4.90f, -73.73f), new Vector2(-2.86f, -73.82f), new Vector2(-5.39f, -74.17f), new Vector2(-5.45f, -76.23f), new Vector2(2.30f, -75.86f), new Vector2(3.21f, -79.81f), new Vector2(0.94f, -80.75f), new Vector2(2.31f, -85.59f), new Vector2(-2.25f, -86.67f), new Vector2(-0.88f, -89.39f), new Vector2(0.42f, -89.96f), new Vector2(0.66f, -87.87f), new Vector2(4.12f, -87.44f), new Vector2(6.68f, -81.64f), new Vector2(7.02f, -83.37f), new Vector2(10.98f, -84.14f), new Vector2(13.09f, -82.29f), new Vector2(13.13f, -83.97f), new Vector2(15.67f, -84.57f), new Vector2(14.61f, -78.67f), new Vector2(16.64f, -79.72f), new Vector2(17.81f, -78.11f), new Vector2(17.30f, -76.09f), new Vector2(14.44f, -74.68f), new Vector2(16.28f, -73.81f), new Vector2(15.12f, -71.88f), new Vector2(22.03f, -70.29f), new Vector2(21.58f, -65.99f), new Vector2(19.55f, -67.47f), new Vector2(13.52f, -67.15f), new Vector2(11.34f, -65.35f), new Vector2(10.30f, -61.63f), new Vector2(15.68f, -56.06f), new Vector2(30.61f, -47.63f), new Vector2(31.65f, -45.45f), new Vector2(32.73f, -43.87f), new Vector2(29.81f, -45.09f), new Vector2(26.47f, -43.89f), new Vector2(22.63f, -46.66f), new Vector2(22.29f, -44.88f), new Vector2(26.46f, -42.65f), new Vector2(23.44f, -41.95f), new Vector2(25.47f, -40.09f), new Vector2(21.19f, -35.28f), new Vector2(20.70f, -31.38f), new Vector2(17.48f, -31.00f), new Vector2(17.99f, -32.21f), new Vector2(15.79f, -33.42f), new Vector2(16.55f, -26.40f), new Vector2(15.35f, -25.25f), new Vector2(11.24f, -28.94f), new Vector2(10.33f, -26.26f), new Vector2(8.03f, -25.81f), new Vector2(8.66f, -27.97f), new Vector2(6.34f, -28.57f), new Vector2(7.09f, -31.07f), new Vector2(4.00f, -30.56f), new Vector2(4.87f, -27.34f), new Vector2(3.67f, -26.86f), new Vector2(5.55f, -26.22f), new Vector2(-1.15f, -19.52f), new Vector2(-3.05f, -10.20f), new Vector2(-7.26f, -10.58f), new Vector2(-10.09f, -8.06f), new Vector2(-13.24f, -9.16f), new Vector2(-14.05f, -7.42f), new Vector2(-13.03f, -3.01f), new Vector2(-14.82f, -2.77f), new Vector2(-14.15f, -0.24f), new Vector2(-22.09f, 0.21f), new Vector2(-21.11f, 3.46f), new Vector2(-28.35f, -0.20f), new Vector2(-34.02f, -13.51f), new Vector2(-40.97f, -17.22f), new Vector2(-47.17f, -28.97f), new Vector2(-60.07f, -32.68f), new Vector2(-61.73f, -32.15f), new Vector2(-63.62f, -28.26f), new Vector2(-66.35f, -28.24f)
                }
            },
            // 7: Uttar Pradesh (Real GeoJSON ADM1 boundary)
            new StateSpec
            {
                Id = "uttar_pradesh",
                Name = "Uttar Pradesh",
                Country = CampaignCountryRegion.India,
                BoundsXZ = new Rect(17.47f, -88.78f, 95.86f, 95.63f),
                LabelPosXZ = new Vector2(69.4f, -48.9f),
                Tint = new Color(0.76f, 0.48f, 0.34f, 1f),
                PolygonXZ = new[]
                {
                    new Vector2(24.15f, 6.35f), new Vector2(19.25f, -0.75f), new Vector2(17.97f, -5.40f), new Vector2(19.42f, -16.84f), new Vector2(23.83f, -24.90f), new Vector2(23.66f, -29.37f), new Vector2(20.47f, -31.32f), new Vector2(20.90f, -34.11f), new Vector2(25.47f, -40.09f), new Vector2(23.44f, -41.95f), new Vector2(26.50f, -42.81f), new Vector2(21.92f, -45.37f), new Vector2(22.71f, -46.65f), new Vector2(26.47f, -43.89f), new Vector2(29.81f, -45.09f), new Vector2(32.31f, -43.69f), new Vector2(32.78f, -45.62f), new Vector2(34.02f, -44.81f), new Vector2(42.02f, -47.60f), new Vector2(43.74f, -51.03f), new Vector2(38.94f, -61.02f), new Vector2(39.68f, -62.91f), new Vector2(35.05f, -63.75f), new Vector2(33.32f, -66.45f), new Vector2(35.11f, -70.09f), new Vector2(31.60f, -73.90f), new Vector2(33.85f, -82.07f), new Vector2(36.00f, -80.79f), new Vector2(39.61f, -83.83f), new Vector2(41.68f, -81.37f), new Vector2(40.58f, -77.11f), new Vector2(38.93f, -77.71f), new Vector2(39.40f, -74.65f), new Vector2(37.42f, -72.53f), new Vector2(36.74f, -68.24f), new Vector2(34.95f, -67.79f), new Vector2(37.75f, -65.52f), new Vector2(39.21f, -66.79f), new Vector2(38.75f, -64.74f), new Vector2(40.08f, -65.71f), new Vector2(41.28f, -63.83f), new Vector2(41.91f, -66.49f), new Vector2(39.38f, -67.62f), new Vector2(40.15f, -68.59f), new Vector2(41.55f, -66.91f), new Vector2(40.54f, -69.63f), new Vector2(42.21f, -67.94f), new Vector2(43.69f, -70.33f), new Vector2(45.98f, -69.94f), new Vector2(45.81f, -67.02f), new Vector2(48.26f, -68.04f), new Vector2(47.13f, -70.37f), new Vector2(52.87f, -70.52f), new Vector2(52.74f, -68.50f), new Vector2(57.92f, -65.76f), new Vector2(60.03f, -69.34f), new Vector2(58.04f, -71.54f), new Vector2(60.25f, -70.77f), new Vector2(60.62f, -72.29f), new Vector2(60.67f, -70.46f), new Vector2(64.36f, -71.12f), new Vector2(63.45f, -70.05f), new Vector2(65.72f, -69.19f), new Vector2(64.81f, -73.04f), new Vector2(68.92f, -73.54f), new Vector2(70.65f, -69.51f), new Vector2(73.34f, -70.86f), new Vector2(74.44f, -69.14f), new Vector2(74.85f, -71.10f), new Vector2(78.56f, -71.82f), new Vector2(79.29f, -74.42f), new Vector2(82.29f, -74.53f), new Vector2(83.48f, -77.64f), new Vector2(84.96f, -77.84f), new Vector2(85.13f, -76.22f), new Vector2(89.45f, -77.11f), new Vector2(88.09f, -84.61f), new Vector2(91.64f, -88.28f), new Vector2(94.68f, -87.61f), new Vector2(98.04f, -81.13f), new Vector2(97.27f, -79.22f), new Vector2(99.18f, -77.37f), new Vector2(96.79f, -73.79f), new Vector2(96.78f, -69.02f), new Vector2(102.93f, -65.61f), new Vector2(106.17f, -61.46f), new Vector2(112.83f, -61.36f), new Vector2(104.97f, -54.87f), new Vector2(106.94f, -53.92f), new Vector2(107.08f, -52.04f), new Vector2(103.70f, -49.89f), new Vector2(105.94f, -48.14f), new Vector2(110.13f, -48.32f), new Vector2(107.88f, -46.70f), new Vector2(108.05f, -44.99f), new Vector2(105.61f, -44.53f), new Vector2(103.91f, -38.24f), new Vector2(100.02f, -36.11f), new Vector2(97.17f, -35.96f), new Vector2(96.28f, -38.12f), new Vector2(94.66f, -36.33f), new Vector2(88.96f, -35.62f), new Vector2(88.63f, -32.43f), new Vector2(85.37f, -33.06f), new Vector2(80.61f, -29.52f), new Vector2(78.28f, -30.49f), new Vector2(72.51f, -25.93f), new Vector2(71.14f, -26.46f), new Vector2(69.81f, -23.18f), new Vector2(62.02f, -18.55f), new Vector2(61.08f, -20.40f), new Vector2(56.10f, -16.41f), new Vector2(54.03f, -17.93f), new Vector2(52.32f, -15.54f), new Vector2(47.39f, -15.85f), new Vector2(43.64f, -11.99f), new Vector2(40.87f, -12.10f), new Vector2(38.51f, -9.47f), new Vector2(41.32f, -7.55f), new Vector2(37.24f, -5.82f), new Vector2(35.77f, -3.28f), new Vector2(33.70f, -2.36f), new Vector2(29.75f, -5.49f), new Vector2(28.80f, -3.57f), new Vector2(26.96f, -3.96f), new Vector2(26.13f, -0.05f), new Vector2(29.00f, 4.10f)
                }
            }
        };

        private static readonly ClanSpec[] Clans =
        {
            new ClanSpec { Id = "ror",            Name = "Ror",              Group = "Ror",    Color = new Color(0.16f, 0.62f, 0.46f, 1f), LeaderName = "Rana Ror",         Aggressiveness = -5,  Reliability = 75 },
            new ClanSpec { Id = "jaat_haryana",   Name = "Jaat (Haryana)",   Group = "Jaat",   Color = new Color(0.84f, 0.41f, 0.16f, 1f), LeaderName = "Chaudhary Balram", Aggressiveness = 45,  Reliability = 55 },
            new ClanSpec { Id = "gurjar",         Name = "Gurjar",           Group = "Gurjar", Color = new Color(0.74f, 0.20f, 0.28f, 1f), LeaderName = "Bhati Bhai",       Aggressiveness = 60,  Reliability = 35 },
            new ClanSpec { Id = "baniya",         Name = "Baniya",           Group = "Baniya", Color = new Color(0.85f, 0.66f, 0.16f, 1f), LeaderName = "Seth Bansal",      Aggressiveness = -50, Reliability = 72 },
            new ClanSpec { Id = "jaat_west_up",   Name = "Jaat (West UP)",   Group = "Jaat",   Color = new Color(0.78f, 0.30f, 0.18f, 1f), LeaderName = "Tikait Malik",     Aggressiveness = 55,  Reliability = 45 },
            new ClanSpec { Id = "yadav",          Name = "Yadav",            Group = "Yadav",  Color = new Color(0.45f, 0.32f, 0.72f, 1f), LeaderName = "Netaji Yadav",     Aggressiveness = 25,  Reliability = 30 },
            new ClanSpec { Id = "jatt",           Name = "Jatt",             Group = "Jatt",   Color = new Color(0.22f, 0.58f, 0.28f, 1f), LeaderName = "Sardar Gill",      Aggressiveness = 30,  Reliability = 65 },
            new ClanSpec { Id = "khatri",         Name = "Khatri",           Group = "Khatri", Color = new Color(0.22f, 0.45f, 0.75f, 1f), LeaderName = "Kapoor Sahab",     Aggressiveness = -40, Reliability = 68 },
            new ClanSpec { Id = "jaat_rajasthan", Name = "Jaat (Rajasthan)", Group = "Jaat",   Color = new Color(0.72f, 0.48f, 0.20f, 1f), LeaderName = "Rao Shekhawat",    Aggressiveness = 10,  Reliability = 60 },
            new ClanSpec { Id = "rajput",         Name = "Rajput",           Group = "Rajput", Color = new Color(0.68f, 0.22f, 0.16f, 1f), LeaderName = "Thakur Singh",     Aggressiveness = -15, Reliability = 80 },
            new ClanSpec { Id = "jutt",           Name = "Jutt",             Group = "Jutt",   Color = new Color(0.18f, 0.52f, 0.62f, 1f), LeaderName = "Malik Jutt",       Aggressiveness = 35,  Reliability = 40 },
            new ClanSpec { Id = "mughal",         Name = "Mughal",           Group = "Mughal", Color = new Color(0.54f, 0.20f, 0.34f, 1f), LeaderName = "Mirza Beg",        Aggressiveness = 70,  Reliability = 10 },
            new ClanSpec { Id = "pathan",         Name = "Pathan",           Group = "Pathan", Color = new Color(0.36f, 0.46f, 0.24f, 1f), LeaderName = "Khan Afridi",      Aggressiveness = 85,  Reliability = -10 }
        };

        private static readonly ZonePlacementSpec[] Zones =
        {
            // Ror: Karnal & Kurukshetra in north-central Haryana
            new ZonePlacementSpec { ClanId = "ror", StateIndex = 4, MinX = 2f, MaxX = 24f, MinZ = -5.5f, MaxZ = 14f, InwardMargin = 1.6f, PreferredSpacing = 5.5f, MinDistricts = 2, MaxDistricts = 2, DistrictPool = new[] { "Karnal", "Kurukshetra" } },
            // Lower-West Haryana: Jaat (Haryana)
            new ZonePlacementSpec { ClanId = "jaat_haryana", StateIndex = 4, MinX = -15f, MaxX = 14.2f, MinZ = -32f, MaxZ = -8.5f, InwardMargin = 1.8f, PreferredSpacing = 7.5f, MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Rohtak", "Hisar", "Bhiwani", "Jhajjar" } },
            // Lower-East Haryana toward Delhi + South/East Delhi: Gurjar (continuous single clan)
            new ZonePlacementSpec { ClanId = "gurjar", StateIndex = 4, MinX = 14.2f, MaxX = 25f, MinZ = -34f, MaxZ = -19.5f, InwardMargin = 1.0f, PreferredSpacing = 4.5f, MinDistricts = 2, MaxDistricts = 2, DistrictPool = new[] { "Gurugram", "Faridabad", "Palwal" } },
            new ZonePlacementSpec { ClanId = "gurjar", StateIndex = 5, MinX = 14f, MaxX = 22f, MinZ = -23f, MaxZ = -19.0f, InwardMargin = 0.65f, PreferredSpacing = 3.0f, MinDistricts = 1, MaxDistricts = 1, DistrictPool = new[] { "South Delhi", "East Delhi" } },
            // Other half of Delhi: Baniya
            new ZonePlacementSpec { ClanId = "baniya", StateIndex = 5, MinX = 14f, MaxX = 22f, MinZ = -19.0f, MaxZ = -15f, InwardMargin = 0.65f, PreferredSpacing = 3.0f, MinDistricts = 1, MaxDistricts = 1, DistrictPool = new[] { "Central Delhi", "North Delhi" } },
            // West UP: Jaat (West UP)
            new ZonePlacementSpec { ClanId = "jaat_west_up", StateIndex = 7, MinX = 17f, MaxX = 39f, MinZ = -28f, MaxZ = 7f, InwardMargin = 1.8f, PreferredSpacing = 9.0f, MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Meerut", "Muzaffarnagar", "Baghpat", "Noida" } },
            // Rest of UP: Yadav
            new ZonePlacementSpec { ClanId = "yadav", StateIndex = 7, MinX = 39f, MaxX = 115f, MinZ = -90f, MaxZ = -28f, UseOrCondition = true, InwardMargin = 2.4f, PreferredSpacing = 14.0f, MinDistricts = 3, MaxDistricts = 4, DistrictPool = new[] { "Agra", "Kanpur", "Lucknow", "Mirzapur", "Varanasi" } },
            // Punjab (IN): Jatt (border side) & Khatri (eastern side)
            new ZonePlacementSpec { ClanId = "jatt", StateIndex = 3, MinX = -23f, MaxX = -2.5f, MinZ = -6f, MaxZ = 38f, InwardMargin = 1.8f, PreferredSpacing = 7.5f, MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Amritsar", "Tarn Taran", "Ferozepur", "Gurdaspur" } },
            new ZonePlacementSpec { ClanId = "khatri", StateIndex = 3, MinX = -2.5f, MaxX = 17f, MinZ = -6f, MaxZ = 38f, InwardMargin = 1.8f, PreferredSpacing = 7.5f, MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Ludhiana", "Jalandhar", "Patiala" } },
            // Rajasthan: Jaat (NE border) & Rajput (West, Central & South)
            new ZonePlacementSpec { ClanId = "jaat_rajasthan", StateIndex = 6, MinX = -16f, MaxX = 33f, MinZ = -39f, MaxZ = 4f, InwardMargin = 2.0f, PreferredSpacing = 9.0f, MinDistricts = 2, MaxDistricts = 2, DistrictPool = new[] { "Sikar", "Jhunjhunu", "Churu", "Alwar" } },
            new ZonePlacementSpec { ClanId = "rajput", StateIndex = 6, MinX = -78f, MaxX = -16f, MinZ = -102f, MaxZ = -39f, UseOrCondition = true, InwardMargin = 2.5f, PreferredSpacing = 14.0f, MinDistricts = 3, MaxDistricts = 4, DistrictPool = new[] { "Jaipur", "Jodhpur", "Bikaner", "Kota", "Udaipur" } },
            // Pakistan: Jutt (all of PK Punjab + Upper Sindh strip continuously)
            new ZonePlacementSpec { ClanId = "jutt", StateIndex = 1, MinX = -80f, MaxX = -2f, MinZ = -34f, MaxZ = 60f, InwardMargin = 2.4f, PreferredSpacing = 13.0f, MinDistricts = 3, MaxDistricts = 4, DistrictPool = new[] { "Lahore", "Rawalpindi", "Multan", "Faisalabad", "Sialkot" } },
            new ZonePlacementSpec { ClanId = "jutt", StateIndex = 2, MinX = -114f, MaxX = -56f, MinZ = -42f, MaxZ = -21f, InwardMargin = 2.0f, PreferredSpacing = 9.0f, MinDistricts = 1, MaxDistricts = 2, DistrictPool = new[] { "Sukkur", "Ghotki" } },
            // Pakistan: Mughal (Lower & Coastal Sindh)
            new ZonePlacementSpec { ClanId = "mughal", StateIndex = 2, MinX = -114f, MaxX = -56f, MinZ = -92f, MaxZ = -42f, InwardMargin = 2.2f, PreferredSpacing = 11.0f, MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Karachi", "Hyderabad", "Thatta" } },
            // Pakistan: Pathan (KPK)
            new ZonePlacementSpec { ClanId = "pathan", StateIndex = 0, MinX = -82f, MaxX = -18f, MinZ = 15f, MaxZ = 102f, InwardMargin = 2.2f, PreferredSpacing = 11.5f, MinDistricts = 2, MaxDistricts = 3, DistrictPool = new[] { "Peshawar", "Mardan", "Abbottabad", "Swat" } }
        };

        private int _seed = 1042;
        private int _playerClanIndex = 0; // Default: Ror
        private float _mapWorldScale = 4.0f;
        private bool _useMaxDistrictDensity = false;

        [MenuItem("Apradh/Campaign/Regional Map Generator")]
        public static void ShowWindow()
        {
            CampaignRegionalMapGenerator window = GetWindow<CampaignRegionalMapGenerator>("Regional Map Generator");
            window.minSize = new Vector2(410f, 290f);
        }

        private void OnGUI()
        {
            GUILayout.Space(8f);
            EditorGUILayout.LabelField("Apradh — 8-State & 13-Clan Map Generator", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Generates a playable Total War-scale regional scene with India & Pakistan states, " +
                "100% continuous clan territories, randomized district bases, dark outer shading, and a Mirzapur parchment texture.",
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
            _mapWorldScale = EditorGUILayout.Slider("Map World Scale", _mapWorldScale, 2.0f, 5.5f);
            float prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 210f;
            _useMaxDistrictDensity = EditorGUILayout.Toggle("Dense Districts (Max per zone)", _useMaxDistrictDensity);
            EditorGUIUtility.labelWidth = prevLabelWidth;

            GUILayout.Space(12f);

            if (GUILayout.Button("Generate Regional Map Scene", GUILayout.Height(36f)))
            {
                GenerateScene(_seed, _playerClanIndex, _useMaxDistrictDensity, _mapWorldScale);
            }
        }

        private static void GenerateScene(int seed, int playerClanIndex, bool denseDistricts, float worldScale)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            worldScale = Mathf.Clamp(worldScale, 1f, 6f);
            Vector2 scaledMapSize = MapSizeXZ * worldScale;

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

            Vector2[][] scaledPolys = new Vector2[States.Length][];
            Rect[] scaledBounds = new Rect[States.Length];
            for (int s = 0; s < States.Length; s++)
            {
                Vector2[] rawPoly = States[s].PolygonXZ;
                Vector2[] poly = new Vector2[rawPoly.Length];
                for (int v = 0; v < rawPoly.Length; v++)
                {
                    poly[v] = rawPoly[v] * worldScale;
                }
                scaledPolys[s] = poly;

                Rect rawB = States[s].BoundsXZ;
                scaledBounds[s] = new Rect(rawB.x * worldScale, rawB.y * worldScale, rawB.width * worldScale, rawB.height * worldScale);
            }

            System.Random rng = new System.Random(seed);
            List<PlacedDistrict> districts = GenerateContinuousDistricts(rng, denseDistricts, worldScale, scaledBounds, scaledPolys);

            // Bake high-res Mirzapur-style parchment map texture using scaled real State polygons
            List<CampaignMirzapurMapTextureBuilder.StatePolygonSpec> statePolys =
                new List<CampaignMirzapurMapTextureBuilder.StatePolygonSpec>(States.Length);
            for (int s = 0; s < States.Length; s++)
            {
                statePolys.Add(new CampaignMirzapurMapTextureBuilder.StatePolygonSpec
                {
                    StateIndex = s,
                    CountryIndex = States[s].Country == CampaignCountryRegion.India ? 0 : 1,
                    StateTint = States[s].Tint,
                    VerticesXZ = scaledPolys[s]
                });
            }

            List<CampaignMirzapurMapTextureBuilder.DistrictSeed> texSeeds =
                new List<CampaignMirzapurMapTextureBuilder.DistrictSeed>(districts.Count);
            for (int i = 0; i < districts.Count; i++)
            {
                texSeeds.Add(new CampaignMirzapurMapTextureBuilder.DistrictSeed
                {
                    WorldXZ = districts[i].PositionXZ,
                    StateIndex = districts[i].StateIndex
                });
            }

            CampaignMirzapurMapTextureBuilder.GenerateAndSaveTexture(
                MapTexturePath,
                scaledMapSize,
                statePolys,
                texSeeds,
                seed,
                worldScale);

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
            CampaignMapBounds mapBounds = CreateMapPlane(mapMaterial, scaledMapSize, worldScale);

            CampaignStateZone[] stateZones = CreateStatesAndDistrictBases(districts, clanAssets, unitTypes, scaledBounds, scaledPolys);
            CreateStateWatermarkLabels(stateZones, worldScale);

            Transform selectionIndicator = CreateSelectionIndicator();
            CampaignBaseSelector selector = CreateBaseSelector(selectionIndicator);

            Vector3 playerStartPos = GetClanFocusPosition(districts, playerClanIndex);
            CampaignCameraController cameraController = CreateCameraRig(mapBounds, playerStartPos, selector, worldScale);

            CampaignFactionRoster factionRoster = CreateRegionalFactionRoster(clanAssets, out Dictionary<int, CampaignGeneral> leadersByClan);
            SeedDistrictGarrisonsAndStartingSquads(districts, stateZones, clanAssets, unitTypes, squadPrefab, mapBounds, leadersByClan, worldScale);

            CampaignBaseRecruitmentController recruitController = CreateRecruitmentController(factionRoster, mapBounds, squadPrefab);
            CampaignDiplomacyManager diplomacyManager = CreateDiplomacyManager(worldScale);
            CreateDiplomacyMapOverlay(mapBounds, diplomacyManager);
            CampaignBaseRaidController raidController = CreateRaidController(selector, recruitController, diplomacyManager);
            CampaignAIController aiController = CreateAIController(raidController, factionRoster, recruitController, diplomacyManager, worldScale);
            CampaignTurnManager turnManager = CreateTurnManager(aiController, factionRoster);
            AssignTurnManager(raidController, aiController, turnManager);

            EnsureInputSystemEventSystem();
            CreateRegionalCanvasAndHUD(turnManager, factionRoster, raidController, diplomacyManager);

            CampaignFeature12Setup.RebuildBasePanel(factionRoster, recruitController);
            CampaignFeature12Setup.RebuildSquadPanel();
            CampaignFeature12Setup.WireSelectorAndTurnManager(factionRoster, recruitController, raidController);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, RegionalScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = cameraController.gameObject;
            Debug.Log($"[Campaign] Regional Map generated at '{RegionalScenePath}' (Scale: {worldScale:0.00}x = {scaledMapSize.x:0}x{scaledMapSize.y:0}, Seed: {seed}, Districts: {districts.Count}, Player: {Clans[playerClanIndex].Name}).");
        }

        private static List<PlacedDistrict> GenerateContinuousDistricts(
            System.Random rng,
            bool denseDistricts,
            float worldScale,
            Rect[] scaledBounds,
            Vector2[][] scaledPolys)
        {
            List<PlacedDistrict> placed = new List<PlacedDistrict>();

            for (int z = 0; z < Zones.Length; z++)
            {
                ZonePlacementSpec rawZone = Zones[z];
                int clanIndex = FindClanIndex(rawZone.ClanId);
                if (clanIndex < 0) continue;

                ZonePlacementSpec scaledZone = new ZonePlacementSpec
                {
                    ClanId = rawZone.ClanId,
                    StateIndex = rawZone.StateIndex,
                    MinX = rawZone.MinX * worldScale,
                    MaxX = rawZone.MaxX * worldScale,
                    MinZ = rawZone.MinZ * worldScale,
                    MaxZ = rawZone.MaxZ * worldScale,
                    UseOrCondition = rawZone.UseOrCondition,
                    InwardMargin = rawZone.InwardMargin * Mathf.Lerp(1f, worldScale, 0.55f),
                    PreferredSpacing = rawZone.PreferredSpacing * Mathf.Lerp(1f, worldScale, 0.90f),
                    MinDistricts = rawZone.MinDistricts,
                    MaxDistricts = rawZone.MaxDistricts,
                    DistrictPool = rawZone.DistrictPool
                };

                int targetCount = denseDistricts
                    ? scaledZone.MaxDistricts
                    : rng.Next(scaledZone.MinDistricts, scaledZone.MaxDistricts + 1);
                targetCount = Mathf.Min(targetCount, scaledZone.DistrictPool.Length);

                // Shuffle pool names deterministically per seed
                List<string> pool = new List<string>(scaledZone.DistrictPool);
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int swap = rng.Next(i + 1);
                    (pool[i], pool[swap]) = (pool[swap], pool[i]);
                }

                Vector2[] statePoly = scaledPolys[scaledZone.StateIndex];
                Rect stateBounds = scaledBounds[scaledZone.StateIndex];

                for (int d = 0; d < targetCount; d++)
                {
                    Vector2 chosenPos = FindSpacedPointInZone(rng, scaledZone, stateBounds, statePoly, placed);
                    placed.Add(new PlacedDistrict
                    {
                        DistrictName = pool[d],
                        PositionXZ = chosenPos,
                        StateIndex = scaledZone.StateIndex,
                        ClanIndex = clanIndex
                    });
                }
            }

            return placed;
        }

        private static Vector2 FindSpacedPointInZone(
            System.Random rng,
            ZonePlacementSpec zone,
            Rect stateBounds,
            Vector2[] statePoly,
            List<PlacedDistrict> existing)
        {
            Vector2 bestCandidate = stateBounds.center;
            float bestNearestDist = -1f;

            for (int attempt = 0; attempt < 220; attempt++)
            {
                float x = Mathf.Lerp(stateBounds.xMin, stateBounds.xMax, (float)rng.NextDouble());
                float z = Mathf.Lerp(stateBounds.yMin, stateBounds.yMax, (float)rng.NextDouble());
                Vector2 candidate = new Vector2(x, z);

                if (!zone.MatchesRegion(candidate) ||
                    !CampaignMirzapurMapTextureBuilder.IsPointInPolygon(candidate, statePoly))
                {
                    continue;
                }

                float edgeMargin = CampaignMirzapurMapTextureBuilder.MinDistanceToPolygonEdges(candidate, statePoly);
                if (edgeMargin < zone.InwardMargin)
                {
                    continue;
                }

                float nearest = GetNearestDistrictDistance(candidate, existing);
                if (nearest >= zone.PreferredSpacing)
                {
                    return candidate;
                }

                if (nearest > bestNearestDist)
                {
                    bestNearestDist = nearest;
                    bestCandidate = candidate;
                }
            }

            if (bestNearestDist >= 0f)
            {
                return bestCandidate;
            }

            // Deterministic grid fallback so even tight sub-zones always place cleanly inside the polygon
            for (int gx = 0; gx <= 16; gx++)
            {
                float x = Mathf.Lerp(stateBounds.xMin, stateBounds.xMax, gx / 16f);
                for (int gz = 0; gz <= 16; gz++)
                {
                    float z = Mathf.Lerp(stateBounds.yMin, stateBounds.yMax, gz / 16f);
                    Vector2 candidate = new Vector2(x, z);
                    if (!zone.MatchesRegion(candidate) ||
                        !CampaignMirzapurMapTextureBuilder.IsPointInPolygon(candidate, statePoly))
                    {
                        continue;
                    }

                    float nearest = GetNearestDistrictDistance(candidate, existing);
                    if (nearest > bestNearestDist)
                    {
                        bestNearestDist = nearest;
                        bestCandidate = candidate;
                    }
                }
            }

            return bestCandidate;
        }

        private static float GetNearestDistrictDistance(Vector2 candidate, List<PlacedDistrict> existing)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < existing.Count; i++)
            {
                float dist = Vector2.Distance(candidate, existing[i].PositionXZ);
                if (dist < nearest)
                {
                    nearest = dist;
                }
            }
            return nearest;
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
                so.FindProperty("defaultAggressiveness").intValue = spec.Aggressiveness;
                so.FindProperty("defaultReliability").intValue = spec.Reliability;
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
            CampaignUnitTypeData[] unitTypes,
            Rect[] scaledBounds,
            Vector2[][] scaledPolys)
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
                zone.Configure(spec.Id, spec.Name, spec.Country, spec.Tint, scaledBounds[s]);
                zone.SetPolygonXZ(scaledPolys[s]);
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

                bool isCompactDelhi = d.StateIndex == 5;
                float footprint = isCompactDelhi ? 2.65f : 3.2f;
                float baseHeight = isCompactDelhi ? 2.0f : 2.35f;

                SerializedObject nodeSo = new SerializedObject(node);
                nodeSo.FindProperty("baseName").stringValue = d.DistrictName;
                nodeSo.FindProperty("ownerFaction").objectReferenceValue = clanAssets[d.ClanIndex];
                nodeSo.FindProperty("overrideFootprintSize").vector2Value = new Vector2(footprint, footprint);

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
                modelGo.transform.localPosition = new Vector3(0f, baseHeight * 0.5f, 0f);
                modelGo.transform.localScale = new Vector3(footprint, baseHeight, footprint);
                Object.DestroyImmediate(modelGo.GetComponent<Collider>());
                modelGo.GetComponent<MeshRenderer>().sharedMaterial = baseMat;

                BoxCollider rootCol = baseGo.AddComponent<BoxCollider>();
                rootCol.center = new Vector3(0f, baseHeight * 0.5f, 0f);
                rootCol.size = new Vector3(footprint, baseHeight, footprint);

                // Flag rig
                GameObject rigGo = new GameObject("FlagRig");
                rigGo.transform.SetParent(baseGo.transform, false);
                rigGo.transform.localPosition = new Vector3(0f, baseHeight, 0f);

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
                    new Vector3(0f, 0.05f, isCompactDelhi ? -3.3f : -4.0f),
                    d.DistrictName,
                    isCompactDelhi ? 14.0f : 15.5f,
                    new Color(0.14f, 0.09f, 0.06f, 0.94f),
                    28f);

                basesPerState[d.StateIndex].Add(node);
            }

            for (int s = 0; s < States.Length; s++)
            {
                zoneComponents[s].SetDistricts(basesPerState[s]);
            }

            return zoneComponents;
        }

        private static void CreateStateWatermarkLabels(CampaignStateZone[] zones, float worldScale)
        {
            for (int i = 0; i < zones.Length; i++)
            {
                CampaignStateZone zone = zones[i];
                if (zone == null) continue;

                Vector2 c = States[i].LabelPosXZ * worldScale;
                float size = zone.StateId == "delhi"
                    ? 16f * Mathf.Lerp(1f, worldScale, 0.45f)
                    : 28f * worldScale;
                CreateGroundMapLabel(
                    "StateWatermark",
                    zone.transform,
                    new Vector3(c.x, 0.03f, c.y),
                    zone.StateName.ToUpperInvariant(),
                    size,
                    new Color(0.14f, 0.08f, 0.05f, 0.42f),
                    64f * worldScale);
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

        private static CampaignMapBounds CreateMapPlane(Material mapMaterial, Vector2 scaledMapSize, float worldScale)
        {
            GameObject quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadGo.name = "CampaignMapPlane";
            quadGo.transform.position = Vector3.zero;
            quadGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            quadGo.transform.localScale = new Vector3(scaledMapSize.x, scaledMapSize.y, 1f);

            MeshRenderer mr = quadGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mapMaterial;
            mr.receiveShadows = true;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            CampaignMapBounds bounds = quadGo.AddComponent<CampaignMapBounds>();
            SerializedObject so = new SerializedObject(bounds);
            so.FindProperty("mapSize").vector2Value = scaledMapSize;
            so.FindProperty("edgePadding").floatValue = 10f * worldScale;
            so.FindProperty("movementRangeMultiplier").floatValue = Mathf.Max(1f, worldScale * 0.46f);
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
            CampaignBaseSelector selector,
            float worldScale)
        {
            GameObject rigGo = new GameObject("CampaignCameraRig");
            rigGo.transform.position = new Vector3(initialPivot.x, 0f, initialPivot.z);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rigGo.transform, false);

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.04f, 0.03f, 1f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            CampaignCameraController ctrl = rigGo.AddComponent<CampaignCameraController>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("targetCamera").objectReferenceValue = cam;
            so.FindProperty("mapBounds").objectReferenceValue = mapBounds;
            so.FindProperty("defaultZoomDistance").floatValue = 58f * Mathf.Lerp(1f, worldScale, 0.35f);
            so.FindProperty("minZoomDistance").floatValue = 16f;
            so.FindProperty("maxZoomDistance").floatValue = 160f * worldScale;
            so.FindProperty("keyboardPanSpeed").floatValue = 30f * worldScale;
            so.FindProperty("zoomStep").floatValue = 7.0f * worldScale;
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
            Dictionary<int, CampaignGeneral> leadersByClan,
            float worldScale)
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
                    Vector3 spawnOffset = d.StateIndex == 5
                        ? new Vector3(3.6f, 0f, 1.4f)
                        : new Vector3(5.0f, 0f, 2.2f);
                    Vector3 spawnPos = mapBounds.ClampPosition(baseNode.GroundPosition + spawnOffset);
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
                        mSo.FindProperty("moveSpeed").floatValue = 12f * Mathf.Lerp(1f, worldScale, 0.65f);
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

        private static CampaignDiplomacyManager CreateDiplomacyManager(float worldScale)
        {
            GameObject go = new GameObject("CampaignDiplomacyManager");
            CampaignDiplomacyManager diplomacy = go.AddComponent<CampaignDiplomacyManager>();
            SerializedObject so = new SerializedObject(diplomacy);
            so.FindProperty("borderContactDistance").floatValue = 52f;
            so.ApplyModifiedPropertiesWithoutUndo();
            diplomacy.RefreshKnownFactions();
            return diplomacy;
        }

        private static CampaignDiplomacyMapOverlay CreateDiplomacyMapOverlay(
            CampaignMapBounds mapBounds,
            CampaignDiplomacyManager diplomacyManager)
        {
            GameObject go = new GameObject("CampaignDiplomacyMapOverlay");
            CampaignDiplomacyMapOverlay overlay = go.AddComponent<CampaignDiplomacyMapOverlay>();
            SerializedObject so = new SerializedObject(overlay);
            so.FindProperty("mapBounds").objectReferenceValue = mapBounds;
            so.FindProperty("diplomacyManager").objectReferenceValue = diplomacyManager;
            so.ApplyModifiedPropertiesWithoutUndo();
            return overlay;
        }

        private static CampaignBaseRaidController CreateRaidController(
            CampaignBaseSelector selector,
            CampaignBaseRecruitmentController recruitController,
            CampaignDiplomacyManager diplomacyManager)
        {
            GameObject go = new GameObject("CampaignBaseRaidController");
            CampaignBaseRaidController controller = go.AddComponent<CampaignBaseRaidController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("selector").objectReferenceValue = selector;
            so.FindProperty("recruitmentController").objectReferenceValue = recruitController;
            so.FindProperty("diplomacyManager").objectReferenceValue = diplomacyManager;
            so.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        private static CampaignAIController CreateAIController(
            CampaignBaseRaidController raidController,
            CampaignFactionRoster factionRoster,
            CampaignBaseRecruitmentController recruitController,
            CampaignDiplomacyManager diplomacyManager,
            float worldScale)
        {
            GameObject go = new GameObject("CampaignAIController");
            CampaignAIController ai = go.AddComponent<CampaignAIController>();
            SerializedObject so = new SerializedObject(ai);
            so.FindProperty("raidController").objectReferenceValue = raidController;
            so.FindProperty("factionRoster").objectReferenceValue = factionRoster;
            so.FindProperty("recruitmentController").objectReferenceValue = recruitController;
            so.FindProperty("diplomacyManager").objectReferenceValue = diplomacyManager;
            so.FindProperty("threatDetectionRadius").floatValue = 24f * worldScale;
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

        private static void AssignTurnManager(
            CampaignBaseRaidController raidController,
            CampaignAIController aiController,
            CampaignTurnManager turnManager)
        {
            if (raidController != null)
            {
                SerializedObject raidSo = new SerializedObject(raidController);
                raidSo.FindProperty("turnManager").objectReferenceValue = turnManager;
                raidSo.ApplyModifiedPropertiesWithoutUndo();
            }

            if (aiController != null)
            {
                SerializedObject aiSo = new SerializedObject(aiController);
                aiSo.FindProperty("turnManager").objectReferenceValue = turnManager;
                aiSo.ApplyModifiedPropertiesWithoutUndo();
            }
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
            CampaignBaseRaidController raidController,
            CampaignDiplomacyManager diplomacyManager)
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

            // Diplomacy HUD Button + Known Clans Window
            CampaignDiplomacyPanelUI diplomacyUI = CampaignDiplomacyPanelUI.EnsureAttached(
                canvasGo.transform,
                turnManager,
                factionRoster,
                diplomacyManager);
            if (diplomacyUI != null)
            {
                EditorUtility.SetDirty(diplomacyUI);
            }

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
