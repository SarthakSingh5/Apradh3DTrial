using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Represents one individual card in a 20-card Base or Squad roster (either a Gun Unit or a General).
    /// </summary>
    [Serializable]
    public class CampaignRosterUnit
    {
        public string instanceId;
        public CampaignUnitTypeData unitType;

        [Header("General Data (when isGeneral = true)")]
        public bool isGeneral;
        public string generalId;
        public string generalName;
        public bool isFamilyMember;
        public int generalPowerBonus;
        public float generalMaxMovement = 24f;

        [Header("Turn Movement")]
        public float remainingMovement = 24f;

        public bool IsValid => isGeneral ? !string.IsNullOrEmpty(generalId) : unitType != null;

        public string DisplayName => isGeneral
            ? (string.IsNullOrEmpty(generalName) ? "General" : generalName)
            : (unitType != null ? unitType.UnitName : "Unit");

        public string ShortTag => isGeneral
            ? "GEN"
            : (unitType != null && !string.IsNullOrEmpty(unitType.ShortTag) ? unitType.ShortTag : "UN");

        public int Power => isGeneral
            ? Mathf.Max(0, generalPowerBonus)
            : (unitType != null ? unitType.CombatPower : 0);

        public float MaxMovementPoints => isGeneral
            ? Mathf.Max(1f, generalMaxMovement)
            : (unitType != null ? unitType.MovementPointsPerTurn : 24f);

        public Color CardColor => isGeneral
            ? new Color(0.88f, 0.66f, 0.16f, 1f)
            : (unitType != null ? unitType.CardColor : new Color(0.35f, 0.40f, 0.48f, 1f));
    }

    /// <summary>
    /// Individual 20-card Total War-style roster shared by Bases (Garrisons) and Squads.
    /// Similar units remain separate individual cards, and Generals sit inside the same 20-card tray.
    /// </summary>
    [Serializable]
    public class CampaignUnitRoster
    {
        public const int DefaultMaxCapacity = 20;

        [SerializeField] private int maxTotalUnits = DefaultMaxCapacity;
        [SerializeField] private List<CampaignRosterUnit> units = new List<CampaignRosterUnit>();

        public int MaxTotalUnits => maxTotalUnits;
        public IReadOnlyList<CampaignRosterUnit> Units => units;

        public CampaignUnitRoster(int maxUnits = DefaultMaxCapacity)
        {
            maxTotalUnits = maxUnits;
        }

        public int TotalUnitCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i] != null && units[i].IsValid)
                    {
                        total++;
                    }
                }
                return total;
            }
        }

        public int TotalCombatPower
        {
            get
            {
                int power = 0;
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i] != null && units[i].IsValid)
                    {
                        power += units[i].Power;
                    }
                }
                return power;
            }
        }

        public bool HasCapacity(int amount = 1)
        {
            if (amount <= 0)
            {
                return true;
            }

            return maxTotalUnits <= 0 || (TotalUnitCount + amount) <= maxTotalUnits;
        }

        public int RemainingCapacity => maxTotalUnits <= 0 ? int.MaxValue : Mathf.Max(0, maxTotalUnits - TotalUnitCount);

        public CampaignRosterUnit GetPrimaryGeneral()
        {
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] != null && units[i].IsValid && units[i].isGeneral)
                {
                    return units[i];
                }
            }
            return null;
        }

        public float GetMinMaxMovementPoints()
        {
            float minMove = float.MaxValue;
            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit unit = units[i];
                if (unit != null && unit.IsValid)
                {
                    minMove = Mathf.Min(minMove, unit.MaxMovementPoints);
                }
            }
            return minMove;
        }

        public float GetMinRemainingMovement()
        {
            float minMove = float.MaxValue;
            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit unit = units[i];
                if (unit != null && unit.IsValid)
                {
                    minMove = Mathf.Min(minMove, Mathf.Max(0f, unit.remainingMovement));
                }
            }
            return minMove;
        }

        public float GetMinRemainingMovementForSelection(IReadOnlyCollection<string> selectedIds)
        {
            if (selectedIds == null || selectedIds.Count == 0)
            {
                return 0f;
            }

            float minMove = float.MaxValue;
            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit unit = units[i];
                if (unit != null && unit.IsValid && ContainsId(selectedIds, unit.instanceId))
                {
                    minMove = Mathf.Min(minMove, Mathf.Max(0f, unit.remainingMovement));
                }
            }

            return minMove >= float.MaxValue * 0.5f ? 0f : minMove;
        }

        public void ConsumeMovement(float distance)
        {
            if (distance <= 0f)
            {
                return;
            }

            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit unit = units[i];
                if (unit != null && unit.IsValid)
                {
                    unit.remainingMovement = Mathf.Max(0f, unit.remainingMovement - distance);
                }
            }
        }

        public void ResetAllMovement()
        {
            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit unit = units[i];
                if (unit != null && unit.IsValid)
                {
                    unit.remainingMovement = unit.MaxMovementPoints;
                }
            }
        }

        public bool TryAddUnit(CampaignUnitTypeData unitType, int amount = 1, float? overrideMovement = null)
        {
            if (unitType == null || amount <= 0 || !HasCapacity(amount))
            {
                return false;
            }

            float move = overrideMovement.HasValue
                ? Mathf.Clamp(overrideMovement.Value, 0f, unitType.MovementPointsPerTurn)
                : unitType.MovementPointsPerTurn;

            for (int i = 0; i < amount; i++)
            {
                units.Add(new CampaignRosterUnit
                {
                    instanceId = Guid.NewGuid().ToString("N"),
                    unitType = unitType,
                    isGeneral = false,
                    remainingMovement = move
                });
            }

            return true;
        }

        public bool TryAddGeneralUnit(CampaignGeneral general)
        {
            if (general == null || !HasCapacity(1))
            {
                return false;
            }

            units.Add(new CampaignRosterUnit
            {
                instanceId = Guid.NewGuid().ToString("N"),
                isGeneral = true,
                generalId = general.GeneralId,
                generalName = general.GeneralName,
                isFamilyMember = general.IsFamilyMember,
                generalPowerBonus = general.PowerBonus,
                generalMaxMovement = general.MovementPointsPerTurn,
                remainingMovement = general.RemainingMovement
            });
            return true;
        }

        public bool TryAddExistingUnit(CampaignRosterUnit unit)
        {
            if (unit == null || !unit.IsValid || !HasCapacity(1))
            {
                return false;
            }

            if (string.IsNullOrEmpty(unit.instanceId))
            {
                unit.instanceId = Guid.NewGuid().ToString("N");
            }

            units.Add(unit);
            return true;
        }

        public void ExtractUnitsByIds(IReadOnlyCollection<string> selectedIds, List<CampaignRosterUnit> extractedOut)
        {
            if (selectedIds == null || selectedIds.Count == 0 || extractedOut == null)
            {
                return;
            }

            for (int i = units.Count - 1; i >= 0; i--)
            {
                CampaignRosterUnit unit = units[i];
                if (unit != null && ContainsId(selectedIds, unit.instanceId))
                {
                    extractedOut.Add(unit);
                    units.RemoveAt(i);
                }
            }

            extractedOut.Reverse();
        }

        public int TransferUpToCapacity(CampaignUnitRoster destination, IReadOnlyCollection<string> selectedIds = null)
        {
            if (destination == null || destination == this)
            {
                return 0;
            }

            int moved = 0;
            for (int i = 0; i < units.Count; i++)
            {
                if (!destination.HasCapacity(1))
                {
                    break;
                }

                CampaignRosterUnit unit = units[i];
                if (unit == null || !unit.IsValid)
                {
                    continue;
                }

                if (selectedIds != null && !ContainsId(selectedIds, unit.instanceId))
                {
                    continue;
                }

                if (destination.TryAddExistingUnit(unit))
                {
                    units.RemoveAt(i);
                    i--;
                    moved++;
                }
            }

            return moved;
        }

        public void EnsureInstanceIds()
        {
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] != null && string.IsNullOrEmpty(units[i].instanceId))
                {
                    units[i].instanceId = Guid.NewGuid().ToString("N");
                }
            }
        }

        /// <summary>
        /// Removes up to 'count' unit cards as battle casualties, sacrificing regular units
        /// before General cards unless all regular units have already fallen.
        /// </summary>
        public int ApplyCasualties(int count)
        {
            if (count <= 0 || units.Count == 0)
            {
                return 0;
            }

            int removed = 0;
            List<int> candidateIndices = new List<int>(units.Count);

            while (removed < count)
            {
                candidateIndices.Clear();
                for (int i = 0; i < units.Count; i++)
                {
                    CampaignRosterUnit u = units[i];
                    if (u != null && u.IsValid && !u.isGeneral)
                    {
                        candidateIndices.Add(i);
                    }
                }

                if (candidateIndices.Count == 0)
                {
                    for (int i = 0; i < units.Count; i++)
                    {
                        CampaignRosterUnit u = units[i];
                        if (u != null && u.IsValid)
                        {
                            candidateIndices.Add(i);
                        }
                    }
                }

                if (candidateIndices.Count == 0)
                {
                    break;
                }

                int pick = candidateIndices[UnityEngine.Random.Range(0, candidateIndices.Count)];
                units.RemoveAt(pick);
                removed++;
            }

            return removed;
        }

        public void Clear()
        {
            units.Clear();
        }

        public void SetMaxTotalUnits(int maxUnits)
        {
            maxTotalUnits = Mathf.Max(0, maxUnits);
        }

        public string FormatSummary()
        {
            if (units.Count == 0)
            {
                return "No Units";
            }

            int genCount = 0;
            Dictionary<string, int> countsByName = new Dictionary<string, int>();
            List<string> order = new List<string>();

            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit unit = units[i];
                if (unit == null || !unit.IsValid) continue;

                if (unit.isGeneral)
                {
                    genCount++;
                    continue;
                }

                string name = unit.DisplayName;
                if (!countsByName.ContainsKey(name))
                {
                    countsByName[name] = 0;
                    order.Add(name);
                }
                countsByName[name]++;
            }

            StringBuilder sb = new StringBuilder();
            if (genCount > 0)
            {
                sb.Append(genCount).Append(genCount == 1 ? " General" : " Generals");
            }

            for (int i = 0; i < order.Count; i++)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(countsByName[order[i]]).Append("x ").Append(order[i]);
            }

            return sb.Length > 0 ? sb.ToString() : "No Units";
        }

        public List<CampaignRosterUnit> CloneUnits()
        {
            List<CampaignRosterUnit> copy = new List<CampaignRosterUnit>(units.Count);
            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit u = units[i];
                if (u == null) continue;
                copy.Add(new CampaignRosterUnit
                {
                    instanceId = u.instanceId,
                    unitType = u.unitType,
                    isGeneral = u.isGeneral,
                    generalId = u.generalId,
                    generalName = u.generalName,
                    isFamilyMember = u.isFamilyMember,
                    generalPowerBonus = u.generalPowerBonus,
                    generalMaxMovement = u.generalMaxMovement,
                    remainingMovement = u.remainingMovement
                });
            }
            return copy;
        }

        public void RestoreUnits(List<CampaignRosterUnit> source)
        {
            units.Clear();
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                CampaignRosterUnit u = source[i];
                if (u == null) continue;
                units.Add(new CampaignRosterUnit
                {
                    instanceId = u.instanceId,
                    unitType = u.unitType,
                    isGeneral = u.isGeneral,
                    generalId = u.generalId,
                    generalName = u.generalName,
                    isFamilyMember = u.isFamilyMember,
                    generalPowerBonus = u.generalPowerBonus,
                    generalMaxMovement = u.generalMaxMovement,
                    remainingMovement = u.remainingMovement
                });
            }
            EnsureInstanceIds();
        }

        public void RemoveUnitByInstanceId(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            for (int i = units.Count - 1; i >= 0; i--)
            {
                if (units[i] != null && units[i].instanceId == id)
                {
                    units.RemoveAt(i);
                }
            }
        }

        private static bool ContainsId(IReadOnlyCollection<string> ids, string targetId)
        {
            if (string.IsNullOrEmpty(targetId))
            {
                return false;
            }

            foreach (string id in ids)
            {
                if (id == targetId)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
