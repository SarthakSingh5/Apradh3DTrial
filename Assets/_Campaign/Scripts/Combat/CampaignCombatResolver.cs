using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Power-weighted odds estimation and auto-resolve casualty logic for campaign battles.
    /// </summary>
    public struct CampaignCombatOdds
    {
        public int AttackerPower;
        public int DefenderPower;
        public int AttackerUnits;
        public int DefenderUnits;
        public float AttackerWinChance;
        public bool IsWalkIn;

        public float GetPerspectiveWinChance(bool isPlayerAttacker)
        {
            return isPlayerAttacker ? AttackerWinChance : 1f - AttackerWinChance;
        }

        public string GetVerdictLabel(bool isPlayerAttacker)
        {
            if (IsWalkIn && isPlayerAttacker)
            {
                return "Uncontested Capture";
            }

            float chance = GetPerspectiveWinChance(isPlayerAttacker);
            if (chance >= 0.80f) return "Decisive Victory";
            if (chance >= 0.62f) return "Favorable";
            if (chance >= 0.42f) return "Close Fight";
            if (chance >= 0.22f) return "Risky";
            return "Likely Defeat";
        }

        public string GetEstimatedCasualtiesLabel(bool isPlayerAttacker)
        {
            if (IsWalkIn)
            {
                return isPlayerAttacker ? "None" : "Base Lost";
            }

            float perspectiveChance = GetPerspectiveWinChance(isPlayerAttacker);
            if (perspectiveChance < 0.22f)
            {
                return "Severe / Wipeout";
            }

            int ownUnits = isPlayerAttacker ? AttackerUnits : DefenderUnits;
            int ownPower = isPlayerAttacker ? AttackerPower : DefenderPower;
            int enemyPower = isPlayerAttacker ? DefenderPower : AttackerPower;

            if (ownUnits <= 1)
            {
                return perspectiveChance >= 0.65f ? "Minimal" : "High Risk";
            }

            float lossRatio = Mathf.Clamp((enemyPower / Mathf.Max(1f, ownPower)) * 0.48f, 0f, 0.65f);
            int estLosses = Mathf.Clamp(Mathf.RoundToInt(ownUnits * lossRatio), 0, Mathf.Max(0, ownUnits - 1));

            if (estLosses == 0) return "Minimal (0-1)";
            if (estLosses <= 2) return $"Light (~{estLosses})";
            if (estLosses <= 5) return $"Moderate (~{estLosses})";
            return $"Heavy (~{estLosses})";
        }
    }

    public struct CampaignBattleResult
    {
        public bool AttackerWon;
        public bool IsWalkInCapture;
        public int AttackerInitialUnits;
        public int DefenderInitialUnits;
        public int AttackerInitialPower;
        public int DefenderInitialPower;
        public int AttackerLosses;
        public int DefenderLosses;
        public int AttackerSurvivors;
        public int DefenderSurvivors;
    }

    public static class CampaignCombatResolver
    {
        private const float PowerExponent = 1.6f;

        public static CampaignCombatOdds CalculateOdds(CampaignUnitRoster attackerRoster, CampaignUnitRoster defenderRoster)
        {
            int attackerUnits = attackerRoster != null ? attackerRoster.TotalUnitCount : 0;
            int defenderUnits = defenderRoster != null ? defenderRoster.TotalUnitCount : 0;
            int attackerPower = attackerRoster != null ? attackerRoster.TotalCombatPower : 0;
            int defenderPower = defenderRoster != null ? defenderRoster.TotalCombatPower : 0;

            bool isWalkIn = defenderUnits <= 0 && attackerUnits > 0;
            float winChance;

            if (attackerUnits <= 0)
            {
                winChance = 0f;
            }
            else if (isWalkIn)
            {
                winChance = 1f;
            }
            else
            {
                float aWeight = Mathf.Pow(Mathf.Max(1f, attackerPower), PowerExponent);
                float dWeight = Mathf.Pow(Mathf.Max(1f, defenderPower), PowerExponent);
                winChance = Mathf.Clamp(aWeight / (aWeight + dWeight), 0.02f, 0.98f);
            }

            return new CampaignCombatOdds
            {
                AttackerPower = attackerPower,
                DefenderPower = defenderPower,
                AttackerUnits = attackerUnits,
                DefenderUnits = defenderUnits,
                AttackerWinChance = winChance,
                IsWalkIn = isWalkIn
            };
        }

        public static CampaignBattleResult ResolveAutoCombat(CampaignUnitRoster attackerRoster, CampaignUnitRoster defenderRoster)
        {
            CampaignCombatOdds odds = CalculateOdds(attackerRoster, defenderRoster);
            CampaignBattleResult result = new CampaignBattleResult
            {
                AttackerInitialUnits = odds.AttackerUnits,
                DefenderInitialUnits = odds.DefenderUnits,
                AttackerInitialPower = odds.AttackerPower,
                DefenderInitialPower = odds.DefenderPower,
                IsWalkInCapture = odds.IsWalkIn
            };

            if (odds.IsWalkIn)
            {
                result.AttackerWon = true;
                result.AttackerLosses = 0;
                result.DefenderLosses = 0;
                result.AttackerSurvivors = odds.AttackerUnits;
                result.DefenderSurvivors = 0;
                return result;
            }

            if (odds.AttackerUnits <= 0)
            {
                result.AttackerWon = false;
                result.AttackerLosses = 0;
                result.DefenderLosses = 0;
                result.AttackerSurvivors = 0;
                result.DefenderSurvivors = odds.DefenderUnits;
                return result;
            }

            bool attackerWon = Random.value <= odds.AttackerWinChance;
            result.AttackerWon = attackerWon;

            if (attackerWon)
            {
                result.DefenderLosses = defenderRoster != null
                    ? defenderRoster.ApplyCasualties(odds.DefenderUnits)
                    : odds.DefenderUnits;
                int winnerLossTarget = ComputeWinnerCasualtyCount(
                    odds.AttackerUnits,
                    odds.AttackerPower,
                    odds.DefenderPower);
                result.AttackerLosses = attackerRoster != null
                    ? attackerRoster.ApplyCasualties(winnerLossTarget)
                    : winnerLossTarget;
            }
            else
            {
                result.AttackerLosses = attackerRoster != null
                    ? attackerRoster.ApplyCasualties(odds.AttackerUnits)
                    : odds.AttackerUnits;
                int winnerLossTarget = ComputeWinnerCasualtyCount(
                    odds.DefenderUnits,
                    odds.DefenderPower,
                    odds.AttackerPower);
                result.DefenderLosses = defenderRoster != null
                    ? defenderRoster.ApplyCasualties(winnerLossTarget)
                    : winnerLossTarget;
            }

            result.AttackerSurvivors = attackerRoster != null ? attackerRoster.TotalUnitCount : 0;
            result.DefenderSurvivors = defenderRoster != null ? defenderRoster.TotalUnitCount : 0;
            return result;
        }

        private static int ComputeWinnerCasualtyCount(int winnerUnits, int winnerPower, int loserPower)
        {
            if (winnerUnits <= 1 || loserPower <= 0)
            {
                return 0;
            }

            float baseRatio = Mathf.Clamp((loserPower / Mathf.Max(1f, winnerPower)) * 0.48f, 0.04f, 0.65f);
            float variance = Random.Range(0.85f, 1.15f);
            float finalRatio = Mathf.Clamp(baseRatio * variance, 0f, 0.70f);

            int rawLosses = Mathf.RoundToInt(winnerUnits * finalRatio);
            return Mathf.Clamp(rawLosses, 0, winnerUnits - 1);
        }
    }
}

