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
        [SerializeField] private Vector2[] polygonXZ;
        [SerializeField] private List<CampaignBaseNode> districts = new List<CampaignBaseNode>();

        public string StateId => stateId;
        public string StateName => stateName;
        public CampaignCountryRegion Country => country;
        public Color RegionTint => regionTint;
        public Rect WorldBoundsXZ => worldBoundsXZ;
        public bool HasPolygon => polygonXZ != null && polygonXZ.Length >= 3;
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

        public void SetPolygonXZ(Vector2[] vertices)
        {
            polygonXZ = vertices;
        }

        public bool ContainsPointXZ(Vector2 pointXZ)
        {
            if (!worldBoundsXZ.Contains(pointXZ))
            {
                return false;
            }

            if (polygonXZ == null || polygonXZ.Length < 3)
            {
                return true;
            }

            bool inside = false;
            int n = polygonXZ.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 pi = polygonXZ[i];
                Vector2 pj = polygonXZ[j];
                bool intersect = ((pi.y > pointXZ.y) != (pj.y > pointXZ.y)) &&
                                 (pointXZ.x < ((pj.x - pi.x) * (pointXZ.y - pi.y) / ((pj.y - pi.y) + 1e-6f)) + pi.x);
                if (intersect)
                {
                    inside = !inside;
                }
            }

            return inside;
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

