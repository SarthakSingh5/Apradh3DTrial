using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Turn-based Utility AI controller for non-player factions.
    /// Recruits units/generals in AI-owned bases, dispatches surplus field armies,
    /// scores targets using real auto-resolve combat odds, and regroups outmatched squads.
    /// </summary>
    public class CampaignAIController : MonoBehaviour
    {
        private enum DecisionTargetType
        {
            None,
            Base,
            Squad,
            ReinforceSquad
        }

        private struct AIDecision
        {
            public DecisionTargetType TargetType;
            public CampaignBaseNode TargetBase;
            public CampaignGangSquad TargetSquad;
            public float Score;
        }

        [Header("References")]
        [SerializeField] private CampaignBaseRaidController raidController;
        [SerializeField] private CampaignFactionRoster factionRoster;
        [SerializeField] private CampaignBaseRecruitmentController recruitmentController;

        [Header("Recruitment & Spawning")]
        [SerializeField] private int maxRecruitsPerBasePerTurn = 2;
        [SerializeField] private int minBaseReserveUnits = 2;
        [SerializeField] private int minThreatenedBaseReserveUnits = 3;
        [SerializeField] private int minSpawnArmyUnits = 3;
        [SerializeField] private int minSpawnArmyPower = 30;
        [SerializeField] private int maxSpawnArmyUnits = 10;

        [Header("Power-Aware Utility Weights")]
        [SerializeField] private float threatDetectionRadius = 24f;
        [SerializeField] private float defendThreatScore = 120f;
        [SerializeField] private float captureNeutralScore = 95f;
        [SerializeField] private float attackPlayerBaseScore = 82f;
        [SerializeField] private float interceptPlayerSquadScore = 74f;
        [SerializeField] private float reinforceSquadBaseScore = 62f;
        [SerializeField] private float powerAdvantageWeight = 70f;
        [SerializeField] private float minDefendWinChance = 0.28f;
        [SerializeField] private float minAttackWinChance = 0.38f;
        [SerializeField] private float minInterceptWinChance = 0.42f;
        [SerializeField] private float duplicateTargetPenalty = 45f;

        [Header("Turn Playback")]
        [SerializeField] private float maxMoveWaitSeconds = 4f;
        [SerializeField] private float postActionDelaySeconds = 0.2f;

        private readonly List<CampaignGangSquad> _aiSquads = new List<CampaignGangSquad>();
        private readonly List<CampaignGangSquad> _playerSquads = new List<CampaignGangSquad>();
        private readonly List<CampaignBaseNode> _bases = new List<CampaignBaseNode>();
        private readonly HashSet<CampaignBaseNode> _claimedBaseTargets = new HashSet<CampaignBaseNode>();
        private readonly List<CampaignUnitTypeData> _affordableBuffer = new List<CampaignUnitTypeData>();
        private readonly List<string> _splitSelectionBuffer = new List<string>();
        private readonly List<CampaignRosterUnit> _surplusSortBuffer = new List<CampaignRosterUnit>();

        private void Awake()
        {
            if (raidController == null) raidController = FindFirstObjectByType<CampaignBaseRaidController>();
            if (factionRoster == null) factionRoster = FindFirstObjectByType<CampaignFactionRoster>();
            if (recruitmentController == null) recruitmentController = FindFirstObjectByType<CampaignBaseRecruitmentController>();
        }

        public IEnumerator ExecuteAITurnsCoroutine()
        {
            CollectMapEntities();
            ProcessAIRecruitmentAndSpawning();

            if (_aiSquads.Count == 0)
            {
                yield break;
            }

            // Ensure AI squads begin their turn with full movement budget
            for (int i = 0; i < _aiSquads.Count; i++)
            {
                if (_aiSquads[i] != null)
                {
                    _aiSquads[i].ResetMovement();
                }
            }

            _claimedBaseTargets.Clear();

            for (int i = 0; i < _aiSquads.Count; i++)
            {
                CampaignGangSquad aiSquad = _aiSquads[i];
                if (aiSquad == null || aiSquad.OwnerFaction == null || aiSquad.UnitRoster.TotalUnitCount <= 0)
                {
                    continue;
                }

                AIDecision decision = EvaluateBestDecision(aiSquad);
                if (decision.TargetType == DecisionTargetType.None)
                {
                    continue;
                }

                if (decision.TargetType == DecisionTargetType.Base && decision.TargetBase != null)
                {
                    _claimedBaseTargets.Add(decision.TargetBase);
                    yield return ExecuteBaseAction(aiSquad, decision.TargetBase);
                }
                else if (decision.TargetType == DecisionTargetType.Squad && decision.TargetSquad != null)
                {
                    yield return ExecuteSquadIntercept(aiSquad, decision.TargetSquad);
                }
                else if (decision.TargetType == DecisionTargetType.ReinforceSquad && decision.TargetSquad != null)
                {
                    yield return ExecuteSquadReinforce(aiSquad, decision.TargetSquad);
                }

                if (postActionDelaySeconds > 0f)
                {
                    yield return new WaitForSeconds(postActionDelaySeconds);
                }
            }
        }

        private void CollectMapEntities()
        {
            _aiSquads.Clear();
            _playerSquads.Clear();
            _bases.Clear();

            CampaignGangSquad[] squads = FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            for (int i = 0; i < squads.Length; i++)
            {
                CampaignGangSquad squad = squads[i];
                if (squad == null || squad.OwnerFaction == null)
                {
                    continue;
                }

                if (squad.CanPlayerControl)
                {
                    _playerSquads.Add(squad);
                }
                else
                {
                    _aiSquads.Add(squad);
                }
            }

            CampaignBaseNode[] bases = FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            for (int i = 0; i < bases.Length; i++)
            {
                if (bases[i] != null)
                {
                    _bases.Add(bases[i]);
                }
            }
        }

        private void ProcessAIRecruitmentAndSpawning()
        {
            if (factionRoster == null || recruitmentController == null)
            {
                return;
            }

            for (int b = 0; b < _bases.Count; b++)
            {
                CampaignBaseNode baseNode = _bases[b];
                if (baseNode == null || baseNode.IsPlayerOwned || baseNode.OwnerFaction == null)
                {
                    continue;
                }

                if (!factionRoster.HasFactionState(baseNode.OwnerFaction))
                {
                    continue;
                }

                baseNode.Garrison.ResetAllMovement();
                RecruitUnitsForBase(baseNode);
                TrySpawnSurplusFieldArmy(baseNode);
            }
        }

        private void RecruitUnitsForBase(CampaignBaseNode baseNode)
        {
            // Hire a Normal General if base has enough troops without a commander and spare treasury
            if (baseNode.Garrison.TotalUnitCount >= 4 &&
                baseNode.Garrison.GetPrimaryGeneral() == null &&
                factionRoster.GetCash(baseNode.OwnerFaction) >= factionRoster.HireNormalGeneralCost + 150)
            {
                recruitmentController.HireNormalGeneralForFaction(baseNode);
            }

            for (int step = 0; step < maxRecruitsPerBasePerTurn; step++)
            {
                if (!baseNode.Garrison.HasCapacity(1))
                {
                    break;
                }

                CampaignUnitTypeData pick = ChooseAffordableUnit(baseNode);
                if (pick == null)
                {
                    break;
                }

                if (!recruitmentController.RecruitForFaction(baseNode, pick))
                {
                    break;
                }
            }
        }

        private CampaignUnitTypeData ChooseAffordableUnit(CampaignBaseNode baseNode)
        {
            _affordableBuffer.Clear();
            IReadOnlyList<CampaignUnitTypeData> types = baseNode.RecruitableUnitTypes;
            for (int i = 0; i < types.Count; i++)
            {
                CampaignUnitTypeData candidate = types[i];
                if (candidate != null && recruitmentController.CanRecruitForFaction(baseNode, candidate))
                {
                    _affordableBuffer.Add(candidate);
                }
            }

            if (_affordableBuffer.Count == 0)
            {
                return null;
            }

            // Sort descending by CombatPower so AI favors stronger units when affordable
            _affordableBuffer.Sort((a, b) => b.CombatPower.CompareTo(a.CombatPower));

            if (_affordableBuffer.Count > 1 && Random.value < 0.25f)
            {
                return _affordableBuffer[1];
            }

            return _affordableBuffer[0];
        }

        private void TrySpawnSurplusFieldArmy(CampaignBaseNode baseNode)
        {
            int reserveTarget = IsBaseThreatenedByPlayer(baseNode)
                ? minThreatenedBaseReserveUnits
                : minBaseReserveUnits;

            int totalUnits = baseNode.Garrison.TotalUnitCount;
            if (totalUnits - reserveTarget < minSpawnArmyUnits)
            {
                return;
            }

            _surplusSortBuffer.Clear();
            IReadOnlyList<CampaignRosterUnit> garrisonUnits = baseNode.Garrison.Units;
            for (int i = 0; i < garrisonUnits.Count; i++)
            {
                CampaignRosterUnit unit = garrisonUnits[i];
                if (unit != null && unit.IsValid && unit.remainingMovement > 0.05f)
                {
                    _surplusSortBuffer.Add(unit);
                }
            }

            int maxExtractable = totalUnits - reserveTarget;
            if (_surplusSortBuffer.Count < minSpawnArmyUnits || maxExtractable < minSpawnArmyUnits)
            {
                return;
            }

            // Put Generals first (max 1 General per split if available), then highest-power units
            _surplusSortBuffer.Sort((a, b) =>
            {
                if (a.isGeneral != b.isGeneral)
                {
                    return b.isGeneral.CompareTo(a.isGeneral);
                }
                return b.Power.CompareTo(a.Power);
            });

            int takeCount = Mathf.Min(maxExtractable, Mathf.Min(maxSpawnArmyUnits, _surplusSortBuffer.Count));
            _splitSelectionBuffer.Clear();
            int splitPower = 0;

            for (int i = 0; i < takeCount; i++)
            {
                CampaignRosterUnit chosen = _surplusSortBuffer[i];
                _splitSelectionBuffer.Add(chosen.instanceId);
                splitPower += chosen.Power;
            }

            if (_splitSelectionBuffer.Count < minSpawnArmyUnits || splitPower < minSpawnArmyPower)
            {
                return;
            }

            if (recruitmentController.SplitCardsFromBaseForFaction(baseNode, _splitSelectionBuffer, out CampaignGangSquad spawnedSquad) &&
                spawnedSquad != null)
            {
                _aiSquads.Add(spawnedSquad);
            }
        }

        private bool IsBaseThreatenedByPlayer(CampaignBaseNode baseNode)
        {
            Vector3 basePos = baseNode.GroundPosition;
            for (int p = 0; p < _playerSquads.Count; p++)
            {
                if (_playerSquads[p] != null &&
                    Vector3.Distance(_playerSquads[p].GroundPosition, basePos) <= threatDetectionRadius)
                {
                    return true;
                }
            }
            return false;
        }

        private AIDecision EvaluateBestDecision(CampaignGangSquad aiSquad)
        {
            AIDecision best = new AIDecision { TargetType = DecisionTargetType.None, Score = float.NegativeInfinity };
            Vector3 aiPos = aiSquad.GroundPosition;
            CampaignFactionData aiFaction = aiSquad.OwnerFaction;

            // 1. Defend friendly bases threatened by nearby player squads (if fight isn't hopeless)
            for (int b = 0; b < _bases.Count; b++)
            {
                CampaignBaseNode friendlyBase = _bases[b];
                if (friendlyBase == null || friendlyBase.OwnerFaction != aiFaction)
                {
                    continue;
                }

                for (int p = 0; p < _playerSquads.Count; p++)
                {
                    CampaignGangSquad playerSquad = _playerSquads[p];
                    if (playerSquad == null)
                    {
                        continue;
                    }

                    float distPlayerToBase = Vector3.Distance(playerSquad.GroundPosition, friendlyBase.GroundPosition);
                    if (distPlayerToBase > threatDetectionRadius)
                    {
                        continue;
                    }

                    float winChance = CampaignCombatResolver.CalculateOdds(aiSquad.UnitRoster, playerSquad.UnitRoster).AttackerWinChance;
                    if (winChance < minDefendWinChance)
                    {
                        continue;
                    }

                    float distAIToPlayer = Vector3.Distance(aiPos, playerSquad.GroundPosition);
                    float score = defendThreatScore
                        + ((winChance - 0.5f) * powerAdvantageWeight)
                        - (distAIToPlayer * 1.15f)
                        - (distPlayerToBase * 0.8f);

                    if (score > best.Score)
                    {
                        best = new AIDecision
                        {
                            TargetType = DecisionTargetType.Squad,
                            TargetSquad = playerSquad,
                            Score = score
                        };
                    }
                }
            }

            // 2. Capture Independent bases or Attack Player bases when odds are viable
            for (int b = 0; b < _bases.Count; b++)
            {
                CampaignBaseNode candidateBase = _bases[b];
                if (candidateBase == null || candidateBase.OwnerFaction == aiFaction)
                {
                    continue;
                }

                CampaignCombatOdds odds = CampaignCombatResolver.CalculateOdds(aiSquad.UnitRoster, candidateBase.Garrison);
                if (!odds.IsWalkIn && odds.AttackerWinChance < minAttackWinChance)
                {
                    continue;
                }

                bool isPlayerBase = candidateBase.OwnerFaction != null && candidateBase.OwnerFaction.IsPlayerControlled;
                float dist = Vector3.Distance(aiPos, candidateBase.GroundPosition);
                float baseWeight = isPlayerBase ? attackPlayerBaseScore : captureNeutralScore;
                float powerBonus = odds.IsWalkIn ? powerAdvantageWeight * 0.35f : (odds.AttackerWinChance - 0.5f) * powerAdvantageWeight;
                float score = baseWeight + powerBonus - (dist * 1.05f);

                if (_claimedBaseTargets.Contains(candidateBase))
                {
                    score -= duplicateTargetPenalty;
                }

                if (score > best.Score)
                {
                    best = new AIDecision
                    {
                        TargetType = DecisionTargetType.Base,
                        TargetBase = candidateBase,
                        Score = score
                    };
                }
            }

            // 3. Intercept roaming player squads when odds favor it
            for (int p = 0; p < _playerSquads.Count; p++)
            {
                CampaignGangSquad playerSquad = _playerSquads[p];
                if (playerSquad == null)
                {
                    continue;
                }

                float winChance = CampaignCombatResolver.CalculateOdds(aiSquad.UnitRoster, playerSquad.UnitRoster).AttackerWinChance;
                if (winChance < minInterceptWinChance)
                {
                    continue;
                }

                float dist = Vector3.Distance(aiPos, playerSquad.GroundPosition);
                float score = interceptPlayerSquadScore + ((winChance - 0.5f) * powerAdvantageWeight) - dist;
                if (score > best.Score)
                {
                    best = new AIDecision
                    {
                        TargetType = DecisionTargetType.Squad,
                        TargetSquad = playerSquad,
                        Score = score
                    };
                }
            }

            // 4. Regroup / merge small or outmatched squads with a stronger friendly squad
            int ownUnits = aiSquad.UnitRoster.TotalUnitCount;
            if (ownUnits > 0 && (ownUnits <= 4 || best.Score < reinforceSquadBaseScore))
            {
                for (int s = 0; s < _aiSquads.Count; s++)
                {
                    CampaignGangSquad ally = _aiSquads[s];
                    if (ally == null || ally == aiSquad || ally.OwnerFaction != aiFaction)
                    {
                        continue;
                    }

                    if (ally.UnitRoster.RemainingCapacity < ownUnits || ally.TotalCombatPower < aiSquad.TotalCombatPower)
                    {
                        continue;
                    }

                    float dist = Vector3.Distance(aiPos, ally.GroundPosition);
                    float score = reinforceSquadBaseScore + (ally.TotalCombatPower * 0.15f) - (dist * 0.9f);
                    if (score > best.Score)
                    {
                        best = new AIDecision
                        {
                            TargetType = DecisionTargetType.ReinforceSquad,
                            TargetSquad = ally,
                            Score = score
                        };
                    }
                }
            }

            return best;
        }

        private IEnumerator ExecuteBaseAction(CampaignGangSquad aiSquad, CampaignBaseNode targetBase)
        {
            CampaignSquadMovement movement = aiSquad.GetComponent<CampaignSquadMovement>();
            if (movement == null)
            {
                yield break;
            }

            if (!movement.IsWithinAttackRange(targetBase))
            {
                Vector3 approach = movement.GetBaseApproachPoint(targetBase);
                movement.MoveTo(approach);
                yield return WaitForSquadMovement(movement);
            }

            if (aiSquad == null || targetBase == null || !movement.IsWithinAttackRange(targetBase))
            {
                yield break;
            }

            bool isPlayerOwned = targetBase.OwnerFaction != null && targetBase.OwnerFaction.IsPlayerControlled;
            if (!isPlayerOwned)
            {
                if (targetBase.Garrison.TotalUnitCount > 0)
                {
                    CampaignBattleResult result = CampaignCombatResolver.ResolveAutoCombat(aiSquad.UnitRoster, targetBase.Garrison);
                    if (result.AttackerWon)
                    {
                        targetBase.Garrison.Clear();
                        targetBase.SetOwnerFaction(aiSquad.OwnerFaction);
                        targetBase.NotifyGarrisonChanged();
                        if (aiSquad.UnitRoster.TotalUnitCount <= 0)
                        {
                            Destroy(aiSquad.gameObject);
                        }
                        else
                        {
                            aiSquad.NotifyRosterChanged();
                        }
                    }
                    else
                    {
                        targetBase.NotifyGarrisonChanged();
                        Destroy(aiSquad.gameObject);
                    }
                }
                else
                {
                    targetBase.SetOwnerFaction(aiSquad.OwnerFaction);
                }
                yield break;
            }

            if (raidController != null)
            {
                raidController.TriggerAIDefensePrompt(aiSquad, targetBase, null);
                yield return new WaitWhile(() => raidController.IsRaidPromptOpen);
            }
        }

        private IEnumerator ExecuteSquadIntercept(CampaignGangSquad aiSquad, CampaignGangSquad playerSquad)
        {
            CampaignSquadMovement movement = aiSquad.GetComponent<CampaignSquadMovement>();
            if (movement == null)
            {
                yield break;
            }

            if (!movement.IsWithinClashRange(playerSquad))
            {
                Vector3 approach = movement.GetSquadApproachPoint(playerSquad);
                movement.MoveTo(approach);
                yield return WaitForSquadMovement(movement);
            }

            if (aiSquad == null || playerSquad == null || !movement.IsWithinClashRange(playerSquad))
            {
                yield break;
            }

            if (raidController != null)
            {
                raidController.TriggerAIDefensePrompt(aiSquad, null, playerSquad);
                yield return new WaitWhile(() => raidController.IsRaidPromptOpen);
            }
        }

        private IEnumerator ExecuteSquadReinforce(CampaignGangSquad aiSquad, CampaignGangSquad allySquad)
        {
            if (recruitmentController == null || allySquad == null || allySquad == aiSquad)
            {
                yield break;
            }

            CampaignSquadMovement movement = aiSquad.GetComponent<CampaignSquadMovement>();
            if (movement == null)
            {
                yield break;
            }

            if (!movement.IsWithinClashRange(allySquad))
            {
                Vector3 approach = movement.GetSquadApproachPoint(allySquad);
                movement.MoveTo(approach);
                yield return WaitForSquadMovement(movement);
            }

            if (aiSquad == null || allySquad == null || !movement.IsWithinClashRange(allySquad))
            {
                yield break;
            }

            recruitmentController.MergeSquadIntoSquad(aiSquad, allySquad, null);
        }

        private IEnumerator WaitForSquadMovement(CampaignSquadMovement movement)
        {
            float elapsed = 0f;
            while (movement != null && movement.IsMoving && elapsed < maxMoveWaitSeconds)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (movement != null && movement.IsMoving)
            {
                movement.StopMovement();
            }
        }
    }
}
