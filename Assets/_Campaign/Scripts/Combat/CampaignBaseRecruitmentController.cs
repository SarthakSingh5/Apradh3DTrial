using System;
using System.Collections.Generic;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Handles recruiting Gun Units and Normal Generals directly into a friendly Base's 20-card tray,
    /// splitting Long-Press selected cards onto the map, and merging arriving squads into Bases or Squads.
    /// </summary>
    public class CampaignBaseRecruitmentController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CampaignFactionRoster factionRoster;
        [SerializeField] private CampaignMapBounds mapBounds;
        [SerializeField] private CampaignGangSquad squadPrefab;
        [SerializeField] private Transform squadsContainer;

        private readonly List<CampaignRosterUnit> _extractedBuffer = new List<CampaignRosterUnit>();
        private int _spawnCounter;

        public CampaignGangSquad SquadPrefab => squadPrefab;
        public Transform SquadsContainer => squadsContainer;

        public event Action OnRecruitmentChanged;

        private void Awake()
        {
            if (factionRoster == null)
            {
                factionRoster = FindFirstObjectByType<CampaignFactionRoster>();
            }

            if (mapBounds == null)
            {
                mapBounds = FindFirstObjectByType<CampaignMapBounds>();
            }
        }

        public bool CanRecruitIntoGarrison(CampaignBaseNode baseNode, CampaignUnitTypeData unitType)
        {
            return CanRecruitInternal(baseNode, unitType, true);
        }

        public bool CanRecruitForFaction(CampaignBaseNode baseNode, CampaignUnitTypeData unitType)
        {
            return CanRecruitInternal(baseNode, unitType, false);
        }

        public bool RecruitIntoGarrison(CampaignBaseNode baseNode, CampaignUnitTypeData unitType)
        {
            return RecruitInternal(baseNode, unitType, true);
        }

        public bool RecruitForFaction(CampaignBaseNode baseNode, CampaignUnitTypeData unitType)
        {
            return RecruitInternal(baseNode, unitType, false);
        }

        public bool HireNormalGeneralIntoBase(CampaignBaseNode baseNode)
        {
            if (factionRoster == null || !factionRoster.HireNormalGeneralIntoBase(baseNode, out _))
            {
                return false;
            }

            OnRecruitmentChanged?.Invoke();
            return true;
        }

        public bool HireNormalGeneralForFaction(CampaignBaseNode baseNode)
        {
            if (factionRoster == null || !factionRoster.HireNormalGeneralForFaction(baseNode, out _))
            {
                return false;
            }

            OnRecruitmentChanged?.Invoke();
            return true;
        }

        public bool SplitCardsFromBase(
            CampaignBaseNode sourceBase,
            IReadOnlyCollection<string> selectedIds,
            out CampaignGangSquad spawnedSquad)
        {
            return SplitCardsFromBaseInternal(sourceBase, selectedIds, true, out spawnedSquad);
        }

        public bool SplitCardsFromBaseForFaction(
            CampaignBaseNode sourceBase,
            IReadOnlyCollection<string> selectedIds,
            out CampaignGangSquad spawnedSquad)
        {
            return SplitCardsFromBaseInternal(sourceBase, selectedIds, false, out spawnedSquad);
        }

        private bool CanRecruitInternal(CampaignBaseNode baseNode, CampaignUnitTypeData unitType, bool requirePlayerOwned)
        {
            if (baseNode == null || baseNode.OwnerFaction == null || unitType == null || factionRoster == null)
            {
                return false;
            }

            if (requirePlayerOwned && !baseNode.IsPlayerOwned)
            {
                return false;
            }

            if (!IsUnitAvailableAtBase(baseNode, unitType) || !baseNode.Garrison.HasCapacity(1))
            {
                return false;
            }

            return factionRoster.CanAfford(baseNode.OwnerFaction, unitType.RecruitCost);
        }

        private bool RecruitInternal(CampaignBaseNode baseNode, CampaignUnitTypeData unitType, bool requirePlayerOwned)
        {
            if (!CanRecruitInternal(baseNode, unitType, requirePlayerOwned))
            {
                return false;
            }

            if (!factionRoster.TrySpendCash(baseNode.OwnerFaction, unitType.RecruitCost))
            {
                return false;
            }

            baseNode.Garrison.TryAddUnit(unitType, 1);
            baseNode.NotifyGarrisonChanged();
            OnRecruitmentChanged?.Invoke();
            return true;
        }

        private bool SplitCardsFromBaseInternal(
            CampaignBaseNode sourceBase,
            IReadOnlyCollection<string> selectedIds,
            bool requirePlayerOwned,
            out CampaignGangSquad spawnedSquad)
        {
            spawnedSquad = null;
            if (sourceBase == null || sourceBase.OwnerFaction == null || squadPrefab == null || selectedIds == null || selectedIds.Count == 0)
            {
                return false;
            }

            if (requirePlayerOwned && !sourceBase.IsPlayerOwned)
            {
                return false;
            }

            if (sourceBase.Garrison.GetMinRemainingMovementForSelection(selectedIds) <= 0.05f)
            {
                return false;
            }

            _extractedBuffer.Clear();
            sourceBase.Garrison.ExtractUnitsByIds(selectedIds, _extractedBuffer);
            if (_extractedBuffer.Count == 0)
            {
                return false;
            }

            Vector3 spawnPos = FindSpawnPositionAroundPoint(
                sourceBase.GroundPosition,
                (Mathf.Max(sourceBase.FootprintSize.x, sourceBase.FootprintSize.y) * 0.5f) + 2.4f);

            spawnedSquad = SpawnCleanSquad(sourceBase.OwnerFaction, $"Field Crew {++_spawnCounter}", spawnPos);
            for (int i = 0; i < _extractedBuffer.Count; i++)
            {
                spawnedSquad.UnitRoster.TryAddExistingUnit(_extractedBuffer[i]);
            }

            sourceBase.NotifyGarrisonChanged();
            spawnedSquad.NotifyRosterChanged();
            OnRecruitmentChanged?.Invoke();
            return true;
        }

        public bool SplitCardsFromSquad(
            CampaignGangSquad sourceSquad,
            IReadOnlyCollection<string> selectedIds,
            out CampaignGangSquad resultingSquad)
        {
            resultingSquad = null;
            if (sourceSquad == null || !sourceSquad.CanPlayerControl || squadPrefab == null || selectedIds == null || selectedIds.Count == 0)
            {
                return false;
            }

            if (sourceSquad.UnitRoster.GetMinRemainingMovementForSelection(selectedIds) <= 0.05f)
            {
                return false;
            }

            // If all cards in sourceSquad are selected, move sourceSquad itself without cloning
            if (selectedIds.Count >= sourceSquad.UnitRoster.TotalUnitCount)
            {
                resultingSquad = sourceSquad;
                return true;
            }

            _extractedBuffer.Clear();
            sourceSquad.UnitRoster.ExtractUnitsByIds(selectedIds, _extractedBuffer);
            if (_extractedBuffer.Count == 0)
            {
                return false;
            }

            Vector3 spawnPos = FindSpawnPositionAroundPoint(sourceSquad.GroundPosition, sourceSquad.SquadRadius * 2.4f);
            resultingSquad = SpawnCleanSquad(sourceSquad.OwnerFaction, $"Detachment {++_spawnCounter}", spawnPos);
            for (int i = 0; i < _extractedBuffer.Count; i++)
            {
                resultingSquad.UnitRoster.TryAddExistingUnit(_extractedBuffer[i]);
            }

            sourceSquad.NotifyRosterChanged();
            resultingSquad.NotifyRosterChanged();
            OnRecruitmentChanged?.Invoke();
            return true;
        }

        public bool MergeSquadIntoBase(CampaignGangSquad movingSquad, CampaignBaseNode targetBase, CampaignBaseSelector selector = null)
        {
            if (movingSquad == null || targetBase == null || movingSquad.OwnerFaction != targetBase.OwnerFaction)
            {
                return false;
            }

            int moved = movingSquad.UnitRoster.TransferUpToCapacity(targetBase.Garrison);
            if (moved <= 0)
            {
                return false;
            }

            if (movingSquad.UnitRoster.TotalUnitCount <= 0)
            {
                if (selector != null && selector.SelectedSquad == movingSquad)
                {
                    selector.SelectSquad(null);
                }
                Destroy(movingSquad.gameObject);
            }
            else
            {
                movingSquad.NotifyRosterChanged();
            }

            OnRecruitmentChanged?.Invoke();
            return true;
        }

        public bool MergeSquadIntoSquad(CampaignGangSquad movingSquad, CampaignGangSquad targetSquad, CampaignBaseSelector selector = null)
        {
            if (movingSquad == null || targetSquad == null || movingSquad == targetSquad || movingSquad.OwnerFaction != targetSquad.OwnerFaction)
            {
                return false;
            }

            int moved = movingSquad.UnitRoster.TransferUpToCapacity(targetSquad.UnitRoster);
            if (moved <= 0)
            {
                return false;
            }

            targetSquad.NotifyRosterChanged();

            if (movingSquad.UnitRoster.TotalUnitCount <= 0)
            {
                if (selector != null && selector.SelectedSquad == movingSquad)
                {
                    selector.SelectSquad(null);
                }
                Destroy(movingSquad.gameObject);
            }
            else
            {
                movingSquad.NotifyRosterChanged();
            }

            OnRecruitmentChanged?.Invoke();
            return true;
        }

        private CampaignGangSquad SpawnCleanSquad(CampaignFactionData faction, string displayName, Vector3 spawnPos)
        {
            Transform parent = squadsContainer;
            if (parent == null)
            {
                GameObject found = GameObject.Find("Squads");
                parent = found != null ? found.transform : null;
            }

            CampaignGangSquad spawned = Instantiate(squadPrefab, spawnPos, Quaternion.identity, parent);
            spawned.name = $"Squad_{displayName.Replace(" ", string.Empty)}_{_spawnCounter}";
            spawned.SetOwnerFaction(faction);
            spawned.SetSquadName(displayName);
            spawned.UnitRoster.Clear();

            CampaignSquadVisual visual = spawned.GetComponent<CampaignSquadVisual>();
            if (visual != null)
            {
                visual.RefreshVisual();
            }

            return spawned;
        }

        private static bool IsUnitAvailableAtBase(CampaignBaseNode baseNode, CampaignUnitTypeData unitType)
        {
            IReadOnlyList<CampaignUnitTypeData> types = baseNode.RecruitableUnitTypes;
            for (int i = 0; i < types.Count; i++)
            {
                if (types[i] == unitType)
                {
                    return true;
                }
            }
            return false;
        }

        private Vector3 FindSpawnPositionAroundPoint(Vector3 center, float spawnRadius)
        {
            CampaignGangSquad[] squads = FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);

            for (int i = 0; i < 8; i++)
            {
                float angle = (i * Mathf.PI * 2f) / 8f;
                Vector3 candidate = center + new Vector3(Mathf.Cos(angle) * spawnRadius, 0f, Mathf.Sin(angle) * spawnRadius);
                if (mapBounds != null)
                {
                    candidate = mapBounds.ClampPosition(candidate);
                }

                bool occupied = false;
                for (int s = 0; s < squads.Length; s++)
                {
                    if (squads[s] != null && Vector3.Distance(candidate, squads[s].GroundPosition) < 2.6f)
                    {
                        occupied = true;
                        break;
                    }
                }

                if (!occupied)
                {
                    return candidate;
                }
            }

            Vector3 fallback = center + new Vector3(spawnRadius, 0f, 0f);
            return mapBounds != null ? mapBounds.ClampPosition(fallback) : fallback;
        }
    }
}
