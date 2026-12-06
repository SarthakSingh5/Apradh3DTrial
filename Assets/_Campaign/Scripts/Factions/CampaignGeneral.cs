using System;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Definition/record of a faction leader (Family Member or hired Normal General) with individual
    /// Combat Power and MovementPointsPerTurn (Family and Normal share equal potential).
    /// Generals are carried directly as unit cards inside Base or Squad 20-card rosters.
    /// </summary>
    [Serializable]
    public class CampaignGeneral
    {
        [SerializeField] private string generalId;
        [SerializeField] private string generalName;
        [SerializeField] private bool isFamilyMember;
        [SerializeField] private int powerBonus = 10;
        [SerializeField] private float movementPointsPerTurn = 24f;
        [SerializeField] private float remainingMovement = 24f;
        [SerializeField] private CampaignFactionData ownerFaction;

        public string GeneralId => generalId;
        public string GeneralName => generalName;
        public bool IsFamilyMember => isFamilyMember;
        public int PowerBonus => powerBonus;
        public float MovementPointsPerTurn => movementPointsPerTurn;
        public float RemainingMovement => remainingMovement;
        public CampaignFactionData OwnerFaction => ownerFaction;
        public string RoleLabel => isFamilyMember ? "Family" : "Normal";
        public string DisplayLabel => $"[{RoleLabel}] {generalName}";
        public string StatsLabel => $"+{powerBonus} PWR | {movementPointsPerTurn:0} MOV";

        public CampaignGeneral(
            string id,
            string displayName,
            bool familyMember,
            int power,
            float maxMovement,
            CampaignFactionData faction)
        {
            generalId = id;
            generalName = displayName;
            isFamilyMember = familyMember;
            powerBonus = Mathf.Max(0, power);
            movementPointsPerTurn = Mathf.Max(1f, maxMovement);
            remainingMovement = movementPointsPerTurn;
            ownerFaction = faction;
        }
    }
}
