using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Defines a recruitable gang unit archetype (cost and combat power).
    /// </summary>
    [CreateAssetMenu(fileName = "NewUnitType", menuName = "Apradh/Campaign/Unit Type Data")]
    public class CampaignUnitTypeData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string unitId = "unit";
        [SerializeField] private string unitName = "Goons";
        [SerializeField] private string shortTag = "GN";

        [Header("Stats")]
        [SerializeField] private int recruitCost = 150;
        [SerializeField] private int combatPower = 10;
        [SerializeField] private float movementPointsPerTurn = 24f;

        [Header("Card Visuals")]
        [SerializeField] private Color cardColor = new Color(0.28f, 0.36f, 0.46f, 1f);

        [Header("Battle Scene Link")]
        [SerializeField] private GangsterCard battleCard;

        public string UnitId => unitId;
        public string UnitName => unitName;
        public string ShortTag => shortTag;
        public int RecruitCost => recruitCost;
        public int CombatPower => combatPower;
        public float MovementPointsPerTurn => movementPointsPerTurn;
        public Color CardColor => cardColor;
        public GangsterCard BattleCard => battleCard;

        private void OnValidate()
        {
            recruitCost = Mathf.Max(0, recruitCost);
            combatPower = Mathf.Max(1, combatPower);
            movementPointsPerTurn = Mathf.Max(1f, movementPointsPerTurn);
        }
    }
}

