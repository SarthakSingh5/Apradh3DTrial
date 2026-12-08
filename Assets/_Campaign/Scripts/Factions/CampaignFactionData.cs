using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Defines a campaign gang/faction's identity and visual color.
    /// </summary>
    [CreateAssetMenu(fileName = "NewFactionData", menuName = "Apradh/Campaign/Faction Data")]
    public class CampaignFactionData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string factionId = "faction";
        [SerializeField] private string factionName = "New Gang";
        [SerializeField] private string factionGroup = "";
        [SerializeField] private bool isPlayerControlled;

        [Header("Visuals")]
        [SerializeField] private Color factionColor = Color.white;

        [Header("Diplomatic Personality (-100 to 100)")]
        [SerializeField, Range(-100, 100)] private int defaultAggressiveness = 0;
        [SerializeField, Range(-100, 100)] private int defaultReliability = 70;

        public string FactionId => factionId;
        public string FactionName => factionName;
        public string FactionGroup => string.IsNullOrEmpty(factionGroup) ? factionName : factionGroup;
        public bool IsPlayerControlled => isPlayerControlled;
        public Color FactionColor => factionColor;
        public int DefaultAggressiveness => defaultAggressiveness;
        public int DefaultReliability => defaultReliability;
    }
}

