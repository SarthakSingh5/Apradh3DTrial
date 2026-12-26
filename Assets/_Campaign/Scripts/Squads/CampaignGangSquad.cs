using System;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Represents a moving army/squad on the campaign map holding up to 20 individual unit cards
    /// (Gun units and optional General cards). Movement is governed by the slowest card in the squad.
    /// </summary>
    public class CampaignGangSquad : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private string squadName = "Mirzapur Crew";
        [SerializeField] private CampaignFactionData ownerFaction;

        [Header("Movement")]
        [SerializeField] private float defaultFallbackMovement = 24f;
        [SerializeField] private float maxMovementRange = 24f;
        [SerializeField] private float remainingMovementRange = 24f;
        [SerializeField] private float squadRadius = 1.4f;

        [Header("Units (20-Card Capacity)")]
        [SerializeField] private CampaignUnitRoster unitRoster = new CampaignUnitRoster(CampaignUnitRoster.DefaultMaxCapacity);

        private CampaignMapBounds _cachedMapBounds;

        public string SquadName
        {
            get
            {
                CampaignRosterUnit gen = unitRoster.GetPrimaryGeneral();
                return gen != null ? $"{gen.DisplayName}'s Crew" : squadName;
            }
        }

        public CampaignFactionData OwnerFaction => ownerFaction;
        public CampaignUnitRoster UnitRoster => unitRoster;
        public CampaignRosterUnit PrimaryGeneral => unitRoster.GetPrimaryGeneral();
        public int TotalCombatPower => unitRoster.TotalCombatPower;
        public float MaxMovementRange => maxMovementRange;
        public float RemainingMovementRange => remainingMovementRange;
        public float SquadRadius => squadRadius;
        public bool CanPlayerControl => ownerFaction != null && ownerFaction.IsPlayerControlled;
        public Vector3 GroundPosition => new Vector3(transform.position.x, 0f, transform.position.z);

        public event Action OnSquadChanged;

        private void Awake()
        {
            unitRoster.SetMaxTotalUnits(CampaignUnitRoster.DefaultMaxCapacity);
            unitRoster.EnsureInstanceIds();
            RecalculateMovementBudget(false);
        }

        public void SetOwnerFaction(CampaignFactionData newOwner)
        {
            if (ownerFaction == newOwner)
            {
                return;
            }

            ownerFaction = newOwner;
            OnSquadChanged?.Invoke();
        }

        public void SetSquadName(string newName)
        {
            if (!string.IsNullOrWhiteSpace(newName))
            {
                squadName = newName;
                OnSquadChanged?.Invoke();
            }
        }

        public bool TryAddUnit(CampaignUnitTypeData unitType, int amount = 1)
        {
            if (!unitRoster.TryAddUnit(unitType, amount))
            {
                return false;
            }

            RecalculateMovementBudget(true);
            return true;
        }

        public float GetMovementMultiplier()
        {
            if (!Application.isPlaying)
            {
                CampaignMapBounds bounds = FindFirstObjectByType<CampaignMapBounds>();
                return bounds != null ? bounds.MovementRangeMultiplier : 1f;
            }

            if (_cachedMapBounds == null)
            {
                _cachedMapBounds = FindFirstObjectByType<CampaignMapBounds>();
            }
            return _cachedMapBounds != null ? _cachedMapBounds.MovementRangeMultiplier : 1f;
        }

        public void ConsumeMovement(float distance)
        {
            if (distance <= 0f)
            {
                return;
            }

            float mult = GetMovementMultiplier();
            unitRoster.ConsumeMovement(distance / mult);
            RecalculateMovementBudget(true);
        }

        public void ResetMovement()
        {
            unitRoster.ResetAllMovement();
            RecalculateMovementBudget(true);
        }

        public void NotifyRosterChanged()
        {
            RecalculateMovementBudget(true);
        }

        public void RecalculateMovementBudget(bool notify)
        {
            float mult = GetMovementMultiplier();
            float minMax = unitRoster.GetMinMaxMovementPoints();
            float minRem = unitRoster.GetMinRemainingMovement();

            if (minMax >= float.MaxValue * 0.5f)
            {
                maxMovementRange = defaultFallbackMovement * mult;
                remainingMovementRange = 0f;
            }
            else
            {
                maxMovementRange = Mathf.Max(1f, minMax) * mult;
                remainingMovementRange = Mathf.Clamp(minRem * mult, 0f, maxMovementRange);
            }

            if (notify)
            {
                OnSquadChanged?.Invoke();
            }
        }

        public void SetRemainingMovementRange(float range)
        {
            remainingMovementRange = Mathf.Clamp(range, 0f, maxMovementRange);
            OnSquadChanged?.Invoke();
        }

        private void OnValidate()
        {
            defaultFallbackMovement = Mathf.Max(1f, defaultFallbackMovement);
            squadRadius = Mathf.Max(0.3f, squadRadius);
            unitRoster.SetMaxTotalUnits(CampaignUnitRoster.DefaultMaxCapacity);
            RecalculateMovementBudget(false);
            OnSquadChanged?.Invoke();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.25f, 0.9f, 0.65f, 0.75f);
            Gizmos.DrawWireSphere(GroundPosition, remainingMovementRange);
        }
    }
}
