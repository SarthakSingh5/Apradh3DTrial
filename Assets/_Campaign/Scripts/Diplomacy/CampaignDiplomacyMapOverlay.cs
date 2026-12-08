using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Apradh.Campaign
{
    /// <summary>
    /// Renders a Total War: Rome II style flat translucent Voronoi territory color overlay
    /// directly onto the open campaign map plane based on relations relative to the
    /// currently viewed/selected clan (White for viewed/selected clan, Green -> Yellow -> Red gradient for others).
    /// Also temporarily hides 3D base/squad geometry while in flat Diplomacy Strategic Mode and supports
    /// instant O(1) world-point-to-controlling-faction hit lookups.
    /// </summary>
    public class CampaignDiplomacyMapOverlay : MonoBehaviour
    {
        private const int TextureWidth = 512;
        private const int TextureHeight = 448;
        private const byte OverlayAlpha = 162;
        private const byte SelectedAlpha = 186;
        private const byte BorderAlpha = 215;

        private static readonly Color32 SelectedTerritoryFill = new Color32(250, 250, 246, SelectedAlpha);
        private static readonly Color SelectedRingColor = new Color(0.98f, 0.98f, 0.95f, 1f);
        private static readonly Color32 UnclaimedFill = new Color32(140, 140, 148, 88);
        private static readonly Color32 TransparentClear = new Color32(0, 0, 0, 0);
        private static readonly Color32 SeamInkColor = new Color32(22, 16, 12, BorderAlpha);

        [Header("Scene References")]
        [SerializeField] private CampaignMapBounds mapBounds;
        [SerializeField] private CampaignDiplomacyManager diplomacyManager;

        private GameObject _quadGo;
        private MeshRenderer _quadRenderer;
        private Material _overlayMaterial;
        private Texture2D _overlayTexture;

        private CampaignBaseNode[] _bases;
        private CampaignBaseOwnershipVisual[] _baseVisuals;
        private CampaignStateZone[] _zonesSorted;
        private List<int>[] _baseIndicesByZone;

        private int[] _pixelBaseIndex;
        private Color32[] _pixelBuffer;
        private Color32[] _baseFillColors;

        private readonly List<GameObject> _hidden3DObjects = new List<GameObject>();
        private bool _3DVisualsHidden;

        private Vector2 _cachedMapSize;
        private Vector3 _cachedMapCenter;
        private bool _geometryCached;
        private bool _isVisible;
        private CampaignFactionData _currentViewer;

        public bool IsVisible => _isVisible;
        public CampaignFactionData CurrentViewer => _currentViewer;

        public static CampaignDiplomacyMapOverlay EnsureInstance()
        {
            CampaignDiplomacyMapOverlay existing = FindFirstObjectByType<CampaignDiplomacyMapOverlay>();
            if (existing != null)
            {
                return existing;
            }

            GameObject go = new GameObject("CampaignDiplomacyMapOverlay");
            return go.AddComponent<CampaignDiplomacyMapOverlay>();
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (diplomacyManager != null)
            {
                diplomacyManager.OnDiplomacyChanged += HandleDiplomacyChanged;
            }
        }

        private void OnDisable()
        {
            if (diplomacyManager != null)
            {
                diplomacyManager.OnDiplomacyChanged -= HandleDiplomacyChanged;
            }

            Restore3DWorldVisuals();
            ClearVisualOverrides();
        }

        private void OnDestroy()
        {
            Restore3DWorldVisuals();
            ClearVisualOverrides();

            if (_overlayTexture != null)
            {
                Destroy(_overlayTexture);
                _overlayTexture = null;
            }

            if (_overlayMaterial != null)
            {
                Destroy(_overlayMaterial);
                _overlayMaterial = null;
            }
        }

        public void Show(CampaignFactionData perspectiveFaction, bool hide3DWorldObjects = true)
        {
            if (perspectiveFaction == null)
            {
                Hide();
                return;
            }

            ResolveReferences();
            EnsureOverlayQuadAndCache();
            if (!_geometryCached || _quadGo == null)
            {
                return;
            }

            _currentViewer = perspectiveFaction;
            _isVisible = true;
            _quadGo.SetActive(true);

            if (hide3DWorldObjects)
            {
                Hide3DWorldVisuals();
            }
            else
            {
                Restore3DWorldVisuals();
            }

            RefreshColors();
        }

        public void Hide()
        {
            _isVisible = false;
            _currentViewer = null;
            if (_quadGo != null)
            {
                _quadGo.SetActive(false);
            }

            Restore3DWorldVisuals();
            ClearVisualOverrides();
        }

        /// <summary>
        /// Resolves which faction owns the map territory at the given world XZ position.
        /// Works across the entire Voronoi territory region, not just base colliders.
        /// </summary>
        public bool TryGetFactionAtWorldPoint(Vector3 worldPos, out CampaignFactionData owner)
        {
            owner = null;
            EnsureOverlayQuadAndCache();
            if (!_geometryCached || _pixelBaseIndex == null || _bases == null)
            {
                return false;
            }

            float minX = _cachedMapCenter.x - _cachedMapSize.x * 0.5f;
            float maxX = _cachedMapCenter.x + _cachedMapSize.x * 0.5f;
            float minZ = _cachedMapCenter.z - _cachedMapSize.y * 0.5f;
            float maxZ = _cachedMapCenter.z + _cachedMapSize.y * 0.5f;

            float u = Mathf.InverseLerp(minX, maxX, worldPos.x);
            float v = Mathf.InverseLerp(minZ, maxZ, worldPos.z);
            if (worldPos.x < minX || worldPos.x > maxX || worldPos.z < minZ || worldPos.z > maxZ)
            {
                return false;
            }

            int px = Mathf.Clamp(Mathf.FloorToInt(u * TextureWidth), 0, TextureWidth - 1);
            int py = Mathf.Clamp(Mathf.FloorToInt(v * TextureHeight), 0, TextureHeight - 1);
            int baseIdx = _pixelBaseIndex[(py * TextureWidth) + px];
            if (baseIdx < 0 || baseIdx >= _bases.Length || _bases[baseIdx] == null)
            {
                return false;
            }

            owner = _bases[baseIdx].OwnerFaction;
            return owner != null;
        }

        public bool TryGetFactionCentroid(CampaignFactionData faction, out Vector3 worldCentroid)
        {
            worldCentroid = Vector3.zero;
            if (faction == null) return false;

            EnsureOverlayQuadAndCache();
            if (_bases == null) return false;

            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int i = 0; i < _bases.Length; i++)
            {
                if (_bases[i] != null && _bases[i].OwnerFaction == faction)
                {
                    sum += _bases[i].GroundPosition;
                    count++;
                }
            }

            if (count == 0) return false;
            worldCentroid = sum / count;
            return true;
        }

        public void RefreshColors()
        {
            if (!_isVisible || !_geometryCached || _currentViewer == null || _bases == null)
            {
                return;
            }

            if (diplomacyManager == null)
            {
                diplomacyManager = CampaignDiplomacyManager.EnsureInstance();
            }

            int baseCount = _bases.Length;
            if (_baseFillColors == null || _baseFillColors.Length != baseCount)
            {
                _baseFillColors = new Color32[baseCount];
            }

            for (int i = 0; i < baseCount; i++)
            {
                CampaignBaseNode node = _bases[i];
                CampaignFactionData owner = node != null ? node.OwnerFaction : null;
                if (owner == null)
                {
                    _baseFillColors[i] = UnclaimedFill;
                    if (_baseVisuals[i] != null)
                    {
                        _baseVisuals[i].SetDiplomaticOverride(true, new Color(0.55f, 0.55f, 0.58f, 1f), false);
                    }
                    continue;
                }

                if (owner == _currentViewer)
                {
                    _baseFillColors[i] = SelectedTerritoryFill;
                    if (_baseVisuals[i] != null)
                    {
                        _baseVisuals[i].SetDiplomaticOverride(true, SelectedRingColor, false);
                    }
                    continue;
                }

                int rel = diplomacyManager.GetRelationScore(_currentViewer, owner);
                bool atWar = diplomacyManager.AreAtWar(_currentViewer, owner);
                Color relColor = CampaignDiplomacyManager.GetRelationMapColor(rel);
                _baseFillColors[i] = new Color32(
                    (byte)Mathf.RoundToInt(relColor.r * 255f),
                    (byte)Mathf.RoundToInt(relColor.g * 255f),
                    (byte)Mathf.RoundToInt(relColor.b * 255f),
                    OverlayAlpha);

                if (_baseVisuals[i] != null)
                {
                    _baseVisuals[i].SetDiplomaticOverride(true, relColor, atWar);
                }
            }

            for (int py = 0; py < TextureHeight; py++)
            {
                int rowOffset = py * TextureWidth;
                bool hasNextRow = py + 1 < TextureHeight;

                for (int px = 0; px < TextureWidth; px++)
                {
                    int idx = rowOffset + px;
                    int baseIdx = _pixelBaseIndex[idx];
                    if (baseIdx < 0)
                    {
                        _pixelBuffer[idx] = TransparentClear;
                        continue;
                    }

                    CampaignFactionData ownerHere = _bases[baseIdx] != null ? _bases[baseIdx].OwnerFaction : null;
                    bool isFrontier = false;

                    if (px + 1 < TextureWidth)
                    {
                        int rightBase = _pixelBaseIndex[idx + 1];
                        if (rightBase < 0 || (_bases[rightBase] != null ? _bases[rightBase].OwnerFaction : null) != ownerHere)
                        {
                            isFrontier = true;
                        }
                    }

                    if (!isFrontier && hasNextRow)
                    {
                        int upBase = _pixelBaseIndex[idx + TextureWidth];
                        if (upBase < 0 || (_bases[upBase] != null ? _bases[upBase].OwnerFaction : null) != ownerHere)
                        {
                            isFrontier = true;
                        }
                    }

                    Color32 fill = _baseFillColors[baseIdx];
                    _pixelBuffer[idx] = isFrontier
                        ? Color32.Lerp(fill, SeamInkColor, 0.48f)
                        : fill;
                }
            }

            if (_overlayTexture != null)
            {
                _overlayTexture.SetPixels32(_pixelBuffer);
                _overlayTexture.Apply(false, false);
            }
        }

        private void Hide3DWorldVisuals()
        {
            if (_3DVisualsHidden) return;
            _3DVisualsHidden = true;
            _hidden3DObjects.Clear();

            if (_bases != null)
            {
                for (int i = 0; i < _bases.Length; i++)
                {
                    CampaignBaseNode node = _bases[i];
                    if (node == null) continue;

                    HideChildIfActive(node.transform, "Model");
                    HideChildIfActive(node.transform, "FlagRig");
                    HideChildIfActive(node.transform, "GroundRing");
                    HideChildIfActive(node.transform, "DistrictLabel");
                }
            }

            CampaignGangSquad[] squads = FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            for (int i = 0; i < squads.Length; i++)
            {
                if (squads[i] != null && squads[i].gameObject.activeSelf)
                {
                    squads[i].gameObject.SetActive(false);
                    _hidden3DObjects.Add(squads[i].gameObject);
                }
            }
        }

        private void HideChildIfActive(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            if (child != null && child.gameObject.activeSelf)
            {
                child.gameObject.SetActive(false);
                _hidden3DObjects.Add(child.gameObject);
            }
        }

        private void Restore3DWorldVisuals()
        {
            if (!_3DVisualsHidden) return;
            _3DVisualsHidden = false;

            for (int i = 0; i < _hidden3DObjects.Count; i++)
            {
                if (_hidden3DObjects[i] != null)
                {
                    _hidden3DObjects[i].SetActive(true);
                }
            }
            _hidden3DObjects.Clear();
        }

        private void HandleDiplomacyChanged()
        {
            if (_isVisible)
            {
                RefreshColors();
            }
        }

        private void ClearVisualOverrides()
        {
            if (_baseVisuals == null) return;
            for (int i = 0; i < _baseVisuals.Length; i++)
            {
                if (_baseVisuals[i] != null)
                {
                    _baseVisuals[i].SetDiplomaticOverride(false, Color.white, false);
                }
            }
        }

        private void ResolveReferences()
        {
            if (mapBounds == null) mapBounds = FindFirstObjectByType<CampaignMapBounds>();
            if (diplomacyManager == null) diplomacyManager = CampaignDiplomacyManager.EnsureInstance();
        }

        private void EnsureOverlayQuadAndCache()
        {
            if (mapBounds == null)
            {
                mapBounds = FindFirstObjectByType<CampaignMapBounds>();
                if (mapBounds == null) return;
            }

            Vector2 mapSize = mapBounds.MapSize;
            Vector3 center = mapBounds.transform.position;

            if (_quadGo == null)
            {
                _quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _quadGo.name = "DiplomacyMapOverlayQuad";
                _quadGo.transform.SetParent(transform, false);
                Collider col = _quadGo.GetComponent<Collider>();
                if (col != null) Destroy(col);

                _overlayTexture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };

                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                _overlayMaterial = new Material(shader);
                _overlayMaterial.color = Color.white;
                _overlayMaterial.mainTexture = _overlayTexture;

                _quadRenderer = _quadGo.GetComponent<MeshRenderer>();
                _quadRenderer.sharedMaterial = _overlayMaterial;
                _quadRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _quadRenderer.receiveShadows = false;
                _quadGo.SetActive(false);
            }

            _quadGo.transform.position = new Vector3(center.x, 0.018f, center.z);
            _quadGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _quadGo.transform.localScale = new Vector3(mapSize.x, mapSize.y, 1f);

            if (!_geometryCached || _cachedMapSize != mapSize || _cachedMapCenter != center)
            {
                BuildGeometryCache(mapSize, center);
            }
        }

        private void BuildGeometryCache(Vector2 mapSize, Vector3 center)
        {
            _cachedMapSize = mapSize;
            _cachedMapCenter = center;

            _bases = FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            _baseVisuals = new CampaignBaseOwnershipVisual[_bases.Length];
            for (int i = 0; i < _bases.Length; i++)
            {
                if (_bases[i] != null)
                {
                    _baseVisuals[i] = _bases[i].GetComponent<CampaignBaseOwnershipVisual>();
                }
            }

            CampaignStateZone[] rawZones = FindObjectsByType<CampaignStateZone>(FindObjectsSortMode.None);
            List<CampaignStateZone> sorted = new List<CampaignStateZone>(rawZones);
            sorted.Sort((a, b) =>
            {
                float areaA = a.WorldBoundsXZ.width * a.WorldBoundsXZ.height;
                float areaB = b.WorldBoundsXZ.width * b.WorldBoundsXZ.height;
                return areaA.CompareTo(areaB);
            });
            _zonesSorted = sorted.ToArray();

            _baseIndicesByZone = new List<int>[_zonesSorted.Length];
            for (int z = 0; z < _zonesSorted.Length; z++)
            {
                _baseIndicesByZone[z] = new List<int>();
                CampaignStateZone zone = _zonesSorted[z];
                for (int b = 0; b < _bases.Length; b++)
                {
                    if (_bases[b] != null && _bases[b].StateZone == zone)
                    {
                        _baseIndicesByZone[z].Add(b);
                    }
                }
            }

            int totalPixels = TextureWidth * TextureHeight;
            _pixelBaseIndex = new int[totalPixels];
            _pixelBuffer = new Color32[totalPixels];

            float minX = center.x - mapSize.x * 0.5f;
            float maxX = center.x + mapSize.x * 0.5f;
            float minZ = center.z - mapSize.y * 0.5f;
            float maxZ = center.z + mapSize.y * 0.5f;
            float fallbackRadius = Mathf.Min(mapSize.x, mapSize.y) * 0.14f;
            float fallbackRadiusSq = fallbackRadius * fallbackRadius;

            for (int py = 0; py < TextureHeight; py++)
            {
                float v = (py + 0.5f) / TextureHeight;
                float worldZ = Mathf.Lerp(minZ, maxZ, v);
                int rowOffset = py * TextureWidth;

                for (int px = 0; px < TextureWidth; px++)
                {
                    float u = (px + 0.5f) / TextureWidth;
                    float worldX = Mathf.Lerp(minX, maxX, u);
                    Vector2 p2 = new Vector2(worldX, worldZ);

                    int matchedZone = -1;
                    for (int z = 0; z < _zonesSorted.Length; z++)
                    {
                        if (_zonesSorted[z] != null && _zonesSorted[z].ContainsPointXZ(p2))
                        {
                            matchedZone = z;
                            break;
                        }
                    }

                    if (matchedZone < 0)
                    {
                        _pixelBaseIndex[rowOffset + px] = _zonesSorted.Length == 0
                            ? FindNearestBase(p2, null, fallbackRadiusSq)
                            : -1;
                        continue;
                    }

                    bool hasPolygon = _zonesSorted[matchedZone].HasPolygon;
                    List<int> zoneBases = _baseIndicesByZone[matchedZone];
                    float maxDistSq = hasPolygon ? float.MaxValue : fallbackRadiusSq;
                    _pixelBaseIndex[rowOffset + px] = zoneBases.Count > 0
                        ? FindNearestBase(p2, zoneBases, maxDistSq)
                        : FindNearestBase(p2, null, fallbackRadiusSq);
                }
            }

            _geometryCached = true;
        }

        private int FindNearestBase(Vector2 pointXZ, List<int> candidateIndices, float maxDistSq)
        {
            int bestIdx = -1;
            float bestDistSq = maxDistSq;

            if (candidateIndices != null)
            {
                for (int i = 0; i < candidateIndices.Count; i++)
                {
                    int bIdx = candidateIndices[i];
                    CampaignBaseNode node = _bases[bIdx];
                    if (node == null) continue;

                    Vector3 gp = node.GroundPosition;
                    float dx = gp.x - pointXZ.x;
                    float dz = gp.z - pointXZ.y;
                    float dSq = dx * dx + dz * dz;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestIdx = bIdx;
                    }
                }
            }
            else
            {
                for (int bIdx = 0; bIdx < _bases.Length; bIdx++)
                {
                    CampaignBaseNode node = _bases[bIdx];
                    if (node == null) continue;

                    Vector3 gp = node.GroundPosition;
                    float dx = gp.x - pointXZ.x;
                    float dz = gp.z - pointXZ.y;
                    float dSq = dx * dx + dz * dz;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestIdx = bIdx;
                    }
                }
            }

            return bestIdx;
        }
    }
}
