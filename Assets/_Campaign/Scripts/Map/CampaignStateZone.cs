using System.Collections.Generic;
using UnityEngine;

namespace Apradh.Campaign
{
    public enum CampaignCountryRegion
    {
        India,
        Pakistan
    }

    /// <summary>
    /// Represents one State/Province region on the campaign map and tracks the District Bases inside it.
    /// </summary>
    public class CampaignStateZone : MonoBehaviour
    {
        [SerializeField] private string stateId = "state";
        [SerializeField] private string stateName = "State";
        [SerializeField] private CampaignCountryRegion country = CampaignCountryRegion.India;
        [SerializeField] private Color regionTint = new Color(0.76f, 0.56f, 0.38f, 1f);
        [SerializeField] private Rect worldBoundsXZ = new Rect(-20f, -20f, 40f, 40f);
        [SerializeField] private List<CampaignBaseNode> districts = new List<CampaignBaseNode>();

        public string StateId => stateId;
        public string StateName => stateName;
        public CampaignCountryRegion Country => country;
        public Color RegionTint => regionTint;
        public Rect WorldBoundsXZ => worldBoundsXZ;
        public IReadOnlyList<CampaignBaseNode> Districts => districts;

        public void Configure(
            string id,
            string displayName,
            CampaignCountryRegion countryRegion,
            Color tint,
            Rect boundsXZ)
        {
            stateId = id;
            stateName = displayName;
            country = countryRegion;
            regionTint = tint;
            worldBoundsXZ = boundsXZ;
        }

        public void SetDistricts(List<CampaignBaseNode> newDistricts)
        {
            districts.Clear();
            if (newDistricts != null)
            {
                districts.AddRange(newDistricts);
            }
        }
    }
}

