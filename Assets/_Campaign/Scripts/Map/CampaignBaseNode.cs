using System;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Greybox marker and ownership container for a campaign base placed on the flat map plane.
    /// </summary>
    public class CampaignBaseNode : MonoBehaviour
    {
        [SerializeField] private string baseName = "Base";
        [SerializeField] private CampaignFactionData ownerFaction;
        [SerializeField] private Vector2 overrideFootprintSize = Vector2.zero;

        public string BaseName => baseName;
        public CampaignFactionData OwnerFaction => ownerFaction;
        public Vector3 GroundPosition => new Vector3(transform.position.x, 0f, transform.position.z);

        public event Action<CampaignFactionData> OnOwnerChanged;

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

