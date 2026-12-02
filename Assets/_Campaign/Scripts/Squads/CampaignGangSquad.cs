using System;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Core identity, faction ownership, and movement budget for a campaign gang squad on the map.
    /// </summary>
    public class CampaignGangSquad : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private string squadName = "Mirzapur Crew";
        [SerializeField] private CampaignFactionData ownerFaction;

        [Header("Movement")]
        [SerializeField] private float maxMovementRange = 24f;
        [SerializeField] private float remainingMovementRange = 24f;
        [SerializeField] private float squadRadius = 1.4f;

        public string SquadName => squadName;
        public CampaignFactionData OwnerFaction => ownerFaction;
        public float MaxMovementRange => maxMovementRange;
        public float RemainingMovementRange => remainingMovementRange;
        public float SquadRadius => squadRadius;
        public bool CanPlayerControl => ownerFaction != null && ownerFaction.IsPlayerControlled;
        public Vector3 GroundPosition => new Vector3(transform.position.x, 0f, transform.position.z);

        public event Action OnSquadChanged;

        public void SetOwnerFaction(CampaignFactionData newOwner)
        {
            if (ownerFaction == newOwner)
            {
                return;
            }

            ownerFaction = newOwner;
            OnSquadChanged?.Invoke();
        }

        public void ConsumeMovement(float distance)
        {
            if (distance <= 0f)
            {
                return;
            }

            remainingMovementRange = Mathf.Max(0f, remainingMovementRange - distance);
            OnSquadChanged?.Invoke();
        }

        public void ResetMovement()
        {
            remainingMovementRange = maxMovementRange;
            OnSquadChanged?.Invoke();
        }

        private void OnValidate()
        {
            maxMovementRange = Mathf.Max(1f, maxMovementRange);
            remainingMovementRange = Mathf.Clamp(remainingMovementRange, 0f, maxMovementRange);
            squadRadius = Mathf.Max(0.3f, squadRadius);
            OnSquadChanged?.Invoke();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.25f, 0.9f, 0.65f, 0.75f);
            Gizmos.DrawWireSphere(GroundPosition, remainingMovementRange);
        }
    }
}

