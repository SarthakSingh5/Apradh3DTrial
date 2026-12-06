using System;
using System.Collections.Generic;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Greybox marker and ownership container for a campaign base placed on the flat map plane.
    /// </summary>
    public class CampaignBaseNode : MonoBehaviour
    {
        [SerializeField] private string baseName = "Base";
        [SerializeField] private string districtName = "";
        [SerializeField] private CampaignStateZone stateZone;
        [SerializeField] private CampaignFactionData ownerFaction;
        [SerializeField] private Vector2 overrideFootprintSize = Vector2.zero;

        [Header("Units & Recruitment (20-Card Capacity)")]
        [SerializeField] private CampaignUnitRoster garrison = new CampaignUnitRoster(CampaignUnitRoster.DefaultMaxCapacity);
        [SerializeField] private List<CampaignUnitTypeData> recruitableUnitTypes = new List<CampaignUnitTypeData>();

        private void Awake()
        {
            garrison.SetMaxTotalUnits(CampaignUnitRoster.DefaultMaxCapacity);
            garrison.EnsureInstanceIds();
        }

        public string BaseName => baseName;
        public string DistrictName => string.IsNullOrEmpty(districtName) ? baseName : districtName;
        public CampaignStateZone StateZone => stateZone;
        public CampaignFactionData OwnerFaction => ownerFaction;
        public bool IsPlayerOwned => ownerFaction != null && ownerFaction.IsPlayerControlled;
        public CampaignUnitRoster Garrison => garrison;
        public IReadOnlyList<CampaignUnitTypeData> RecruitableUnitTypes => recruitableUnitTypes;
        public Vector3 GroundPosition => new Vector3(transform.position.x, 0f, transform.position.z);

        public event Action<CampaignFactionData> OnOwnerChanged;
        public event Action OnGarrisonChanged;

        /// <summary>
        /// Ground XZ dimensions used for sizing selection highlights and ownership rings.
        /// </summary>
        public Vector2 FootprintSize
        {
            get
            {
                if (overrideFootprintSize.x > 0f && overrideFootprintSize.y > 0f)
                {
                    return overrideFootprintSize;
                }

                Vector3 scale = transform.lossyScale;
                return new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            }
        }

        public void SetOwnerFaction(CampaignFactionData newOwner)
        {
            if (ownerFaction == newOwner)
            {
                return;
            }

            ownerFaction = newOwner;
            RefreshOwnershipVisual();
            OnOwnerChanged?.Invoke(ownerFaction);
        }

        public void SetRegionMetadata(CampaignStateZone zone, string district)
        {
            stateZone = zone;
            districtName = district;
        }

        public void NotifyGarrisonChanged()
        {
            OnGarrisonChanged?.Invoke();
        }

        private void RefreshOwnershipVisual()
        {
            CampaignBaseOwnershipVisual visual = GetComponent<CampaignBaseOwnershipVisual>();
            if (visual != null)
            {
                visual.RefreshVisual();
            }
        }

        private void OnValidate()
        {
            RefreshOwnershipVisual();
        }

        private void OnDrawGizmos()
        {
            Color gizmoColor = ownerFaction != null ? ownerFaction.FactionColor : new Color(1f, 0.85f, 0.2f);
            gizmoColor.a = 0.45f;
            Gizmos.color = gizmoColor;

            Vector2 size = FootprintSize;
            Gizmos.DrawWireCube(GroundPosition + Vector3.up * 0.05f, new Vector3(size.x, 0.1f, size.y));
        }
    }
}

