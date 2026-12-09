using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Turn-based Utility AI controller for non-player factions.
    /// Enforces diplomacy treaties (Neutral buildup vs active Wars), caps squad spam,
    /// recruits in bases, handles AI-vs-AI and AI-vs-Player combat, and patrols borders in peacetime.
    /// </summary>
    public class CampaignAIController : MonoBehaviour
    {
        private enum DecisionTargetType
        {
            None,
            Base,
            Squad,
            ReinforceSquad,
            PatrolBase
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
        [SerializeField] private CampaignDiplomacyManager diplomacyManager;
        [SerializeField] private CampaignTurnManager turnManager;

        [Header("Recruitment & Spawning")]
        [SerializeField] private int maxRecruitsPerBasePerTurn = 2;
        [SerializeField] private int minBaseReserveUnits = 2;
        [SerializeField] private int minThreatenedBaseReserveUnits = 3;
        [SerializeField] private int minSpawnArmyUnits = 3;
        [SerializeField] private int minSpawnArmyPower = 30;
        [SerializeField] private int maxSpawnArmyUnits = 10;

        [Header("Diplomacy & Pacing")]
        [SerializeField] private int minTurnBeforeAIWar = 3;
        [SerializeField] private int minPowerToDeclareWar = 75;
        [SerializeField, Range(0f, 1f)] private float aiWarChancePerTurn = 0.22f;
        [SerializeField] private int maxNewWarsAgainstPlayerPerTurn = 1;

        [Header("Power-Aware Utility Weights")]
        [SerializeField] private float threatDetectionRadius = 24f;
        [SerializeField] private float defendThreatScore = 120f;
        [SerializeField] private float captureNeutralScore = 95f;
        [SerializeField] private float attackEnemyBaseScore = 82f;
        [SerializeField] private float interceptEnemySquadScore = 74f;
        [SerializeField] private float reinforceSquadBaseScore = 62f;
        [SerializeField] private float patrolHomeBaseScore = 18f;
        [SerializeField] private float powerAdvantageWeight = 70f;
        [SerializeField] private float minDefendWinChance = 0.28f;
        [SerializeField] private float minAttackWinChance = 0.38f;
        [SerializeField] private float minInterceptWinChance = 0.42f;
        [SerializeField] private float duplicateTargetPenalty = 45f;

        [Header("Turn Playback")]
        [SerializeField] private float maxMoveWaitSeconds = 4f;
        [SerializeField] private float postActionDelaySeconds = 0.2f;

        private readonly List<CampaignGangSquad> _aiSquads = new List<CampaignGangSquad>();
        private readonly List<CampaignGangSquad> _allSquads = new List<CampaignGangSquad>();
        private readonly List<CampaignBaseNode> _bases = new List<CampaignBaseNode>();
        private readonly List<CampaignFactionData> _aiFactions = new List<CampaignFactionData>();
        private readonly HashSet<CampaignBaseNode> _claimedBaseTargets = new HashSet<CampaignBaseNode>();
        private readonly List<CampaignUnitTypeData> _affordableBuffer = new List<CampaignUnitTypeData>();
        private readonly List<string> _splitSelectionBuffer = new List<string>();
        private readonly List<CampaignRosterUnit> _surplusSortBuffer = new List<CampaignRosterUnit>();

        private void Awake()
        {
            ResolveReferences();
        }

        public IEnumerator ExecuteAITurnsCoroutine()
        {
            ResolveReferences();
            diplomacyManager.RefreshKnownFactions();

            CollectMapEntities();
            ProcessAIRecruitmentAndSpawning();
            CollectMapEntities();

            for (int i = 0; i < _aiSquads.Count; i++)
            {
                if (_aiSquads[i] != null)
                {
                    _aiSquads[i].ResetMovement();
                }
            }

            _claimedBaseTargets.Clear();

            int currentTurn = turnManager != null ? turnManager.CurrentTurn : 1;
            int newWarsVsPlayer = 0;
            int offersToPlayerThisTurn = 0;
            CampaignFactionData player = factionRoster != null ? factionRoster.GetPlayerFaction() : null;
            CampaignTurnHUD turnHUD = FindFirstObjectByType<CampaignTurnHUD>();

            for (int f = 0; f < _aiFactions.Count; f++)
            {
                CampaignFactionData clan = _aiFactions[f];
                if (clan == null || clan.IsPlayerControlled) continue;

                if (turnHUD != null)
                {
                    turnHUD.SetActiveAITurnFaction(clan.FactionName);
                }

                // 1. Diplomacy for THIS faction only
                EvaluateClanDiplomacy(clan, player, currentTurn, ref newWarsVsPlayer, ref offersToPlayerThisTurn);
                if (diplomacyManager != null && diplomacyManager.HasPendingEnvoys)
                {
                    yield return ProcessPendingPlayerEnvoysCoroutine(player, currentTurn);
                }

                // 2. Squad actions for THIS faction only
                for (int i = 0; i < _aiSquads.Count; i++)
                {
                    CampaignGangSquad aiSquad = _aiSquads[i];
                    if (aiSquad == null || aiSquad.OwnerFaction != clan || aiSquad.UnitRoster.TotalUnitCount <= 0)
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
                    else if (decision.TargetType == DecisionTargetType.PatrolBase && decision.TargetBase != null)
                    {
                        yield return ExecutePatrolNearBase(aiSquad, decision.TargetBase);
                    }

                    if (postActionDelaySeconds > 0f)
                    {
                        yield return new WaitForSeconds(postActionDelaySeconds);
                    }
                }
            }
        }

        private void ResolveReferences()
        {
            if (raidController == null) raidController = FindFirstObjectByType<CampaignBaseRaidController>();
            if (factionRoster == null) factionRoster = FindFirstObjectByType<CampaignFactionRoster>();
            if (recruitmentController == null) recruitmentController = FindFirstObjectByType<CampaignBaseRecruitmentController>();
            if (turnManager == null) turnManager = FindFirstObjectByType<CampaignTurnManager>();
            if (diplomacyManager == null) diplomacyManager = CampaignDiplomacyManager.EnsureInstance();
        }

        private void CollectMapEntities()
        {
            _aiSquads.Clear();
            _allSquads.Clear();
            _bases.Clear();
            _aiFactions.Clear();

            HashSet<CampaignFactionData> seenFactions = new HashSet<CampaignFactionData>();

            CampaignGangSquad[] squads = FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            for (int i = 0; i < squads.Length; i++)
            {
                CampaignGangSquad squad = squads[i];
                if (squad == null || squad.OwnerFaction == null) continue;

                _allSquads.Add(squad);
                if (!squad.CanPlayerControl)
                {
                    _aiSquads.Add(squad);
                    if (seenFactions.Add(squad.OwnerFaction))
                    {
                        _aiFactions.Add(squad.OwnerFaction);
                    }
                }
            }

            CampaignBaseNode[] bases = FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            for (int i = 0; i < bases.Length; i++)
            {
                CampaignBaseNode b = bases[i];
                if (b == null) continue;

                _bases.Add(b);
                if (b.OwnerFaction != null && !b.IsPlayerOwned && seenFactions.Add(b.OwnerFaction))
                {
                    _aiFactions.Add(b.OwnerFaction);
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

        private void EvaluateClanDiplomacy(
            CampaignFactionData clan,
            CampaignFactionData player,
            int currentTurn,
            ref int newWarsVsPlayer,
            ref int offersToPlayerThisTurn)
        {
            if (diplomacyManager == null || clan == null || clan.IsPlayerControlled)
            {
                return;
            }

            IReadOnlyList<CampaignFactionData> known = diplomacyManager.KnownFactions;
            int ownPower = diplomacyManager.GetFactionPower(clan);
            int activeWars = diplomacyManager.CountActiveWars(clan);
            int aggro = diplomacyManager.GetAggressiveness(clan);
            float aggro01 = Mathf.InverseLerp(-100f, 100f, aggro);

            // 1. Seek Peace with AI or Player enemies if losing after at least 3 turns of war
            if (activeWars > 0)
            {
                float surrenderThreshold = Mathf.Lerp(0.62f, 0.30f, aggro01);
                for (int j = 0; j < known.Count; j++)
                {
                    CampaignFactionData enemy = known[j];
                    if (enemy == null || enemy == clan || diplomacyManager.IsFactionEliminated(enemy)) continue;
                    if (!diplomacyManager.AreAtWar(clan, enemy)) continue;

                    int turnsAtWar = currentTurn - diplomacyManager.GetStandingTurn(clan, enemy);
                    int enemyPower = diplomacyManager.GetFactionPower(enemy);
                    if (turnsAtWar >= 3 && ownPower < enemyPower * surrenderThreshold)
                    {
                        if (enemy.IsPlayerControlled)
                        {
                            if (offersToPlayerThisTurn < 2)
                            {
                                int sweetener = factionRoster != null && factionRoster.CanAfford(clan, 400) ? 200 : 0;
                                diplomacyManager.EnqueuePlayerEnvoy(new CampaignIncomingOffer
                                {
                                    Sender = clan,
                                    ProposedStanding = CampaignDiplomacyStanding.Neutral,
                                    OfferCash = sweetener,
                                    Headline = $"Peace Proposal: {clan.FactionName}",
                                    SpeechLine = sweetener > 0
                                        ? $"\"Enough blood has spilled. We offer Rs. {sweetener} for peace between our clans.\""
                                        : "\"Let us end this war and return to peace.\""
                                });
                                offersToPlayerThisTurn++;
                            }
                        }
                        else
                        {
                            diplomacyManager.MakePeace(clan, enemy, currentTurn);
                        }
                    }
                }
                return;
            }

            // 2. AI <-> AI Treaties & Friendly AI -> Player Treaty Proposals
            TryFormAITreaties(clan, player, aggro01, currentTurn, ref offersToPlayerThisTurn);

            // 3. Keep opening turns peaceful so factions build up rather than dogpiling Turn 1
            if (currentTurn < minTurnBeforeAIWar || ownPower < minPowerToDeclareWar)
            {
                return;
            }

            float effectiveWarChance = aiWarChancePerTurn * Mathf.Lerp(0.35f, 1.85f, aggro01);
            if (Random.value > effectiveWarChance)
            {
                return;
            }

            // Pick the best Neutral bordering rival weighted by clan Aggressiveness
            float requiredPowerEdge = Mathf.Lerp(1.38f, 0.92f, aggro01);
            int maxRelationForWar = Mathf.RoundToInt(Mathf.Lerp(-5f, 22f, aggro01));
            CampaignFactionData bestTarget = null;
            float bestTargetScore = float.NegativeInfinity;

            for (int j = 0; j < known.Count; j++)
            {
                CampaignFactionData candidate = known[j];
                if (candidate == null || candidate == clan || diplomacyManager.IsFactionEliminated(candidate)) continue;
                if (diplomacyManager.GetStanding(clan, candidate) != CampaignDiplomacyStanding.Neutral) continue;
                if (candidate.IsPlayerControlled && newWarsVsPlayer >= maxNewWarsAgainstPlayerPerTurn) continue;
                if (!diplomacyManager.DoFactionsShareBorder(clan, candidate)) continue;

                int candidatePower = diplomacyManager.GetFactionPower(candidate);
                if (ownPower < candidatePower * requiredPowerEdge)
                {
                    continue;
                }

                int relation = diplomacyManager.GetRelationScore(clan, candidate);
                if (relation > maxRelationForWar)
                {
                    continue;
                }

                float powerRatio = ownPower / Mathf.Max(1f, candidatePower);
                float score = (powerRatio * 20f) - relation + (aggro * 0.15f);
                if (score > bestTargetScore)
                {
                    bestTargetScore = score;
                    bestTarget = candidate;
                }
            }

            if (bestTarget != null)
            {
                diplomacyManager.DeclareWar(clan, bestTarget, currentTurn, true);
                if (bestTarget.IsPlayerControlled)
                {
                    newWarsVsPlayer++;
                    diplomacyManager.EnqueuePlayerEnvoy(new CampaignIncomingOffer
                    {
                        Sender = clan,
                        IsWarDeclarationNotice = true,
                        Headline = $"WAR DECLARED: {clan.FactionName}!",
                        SpeechLine = $"\"{clan.FactionName} has declared war on you and marches on your borders!\""
                    });
                }
            }
        }

        private void TryFormAITreaties(
            CampaignFactionData clan,
            CampaignFactionData player,
            float aggro01,
            int currentTurn,
            ref int offersToPlayerThisTurn)
        {
            float treatyRollChance = Mathf.Lerp(0.32f, 0.12f, aggro01);
            if (Random.value > treatyRollChance) return;

            IReadOnlyList<CampaignFactionData> known = diplomacyManager.KnownFactions;
            for (int j = 0; j < known.Count; j++)
            {
                CampaignFactionData partner = known[j];
                if (partner == null || partner == clan || diplomacyManager.IsFactionEliminated(partner)) continue;

                CampaignDiplomacyStanding st = diplomacyManager.GetStanding(clan, partner);
                if (st == CampaignDiplomacyStanding.War || st == CampaignDiplomacyStanding.MilitaryAlliance) continue;

                int rel = diplomacyManager.GetRelationScore(clan, partner);
                if (partner == player)
                {
                    if (currentTurn < 2 || offersToPlayerThisTurn >= 1) continue;

                    if (st == CampaignDiplomacyStanding.Neutral && rel >= 12)
                    {
                        diplomacyManager.EnqueuePlayerEnvoy(new CampaignIncomingOffer
                        {
                            Sender = clan,
                            ProposedStanding = CampaignDiplomacyStanding.NonAggression,
                            Headline = $"Treaty Offer: {clan.FactionName}",
                            SpeechLine = "\"Our borders need peace, not bloodshed. Shall we sign a Non-Aggression Pact?\""
                        });
                        offersToPlayerThisTurn++;
                        return;
                    }

                    if (st == CampaignDiplomacyStanding.NonAggression && rel >= 30)
                    {
                        diplomacyManager.EnqueuePlayerEnvoy(new CampaignIncomingOffer
                        {
                            Sender = clan,
                            ProposedStanding = CampaignDiplomacyStanding.DefensiveAlliance,
                            Headline = $"Alliance Offer: {clan.FactionName}",
                            SpeechLine = "\"We trust your word. Join us in a Defensive Alliance to protect each other!\""
                        });
                        offersToPlayerThisTurn++;
                        return;
                    }
                    continue;
                }

                // AI <-> AI pact or alliance upgrade
                if (st == CampaignDiplomacyStanding.Neutral && rel >= 10)
                {
                    CampaignTreatyProposalResult res = diplomacyManager.ProposeTreaty(clan, partner, CampaignDiplomacyStanding.NonAggression, currentTurn);
                    if (res.Accepted) return;
                }
                else if (st == CampaignDiplomacyStanding.NonAggression && rel >= 28)
                {
                    CampaignTreatyProposalResult res = diplomacyManager.ProposeTreaty(clan, partner, CampaignDiplomacyStanding.DefensiveAlliance, currentTurn);
                    if (res.Accepted) return;
                }
            }
        }

        private IEnumerator ProcessPendingPlayerEnvoysCoroutine(CampaignFactionData player, int currentTurn)
        {
            if (player == null || !diplomacyManager.HasPendingEnvoys)
            {
                yield break;
            }

            CampaignDiplomacyPanelUI diplomacyUI = FindFirstObjectByType<CampaignDiplomacyPanelUI>();
            while (diplomacyManager.HasPendingEnvoys)
            {
                CampaignIncomingOffer envoy = diplomacyManager.DequeuePlayerEnvoy();
                if (envoy == null || envoy.Sender == null) continue;

                if (diplomacyUI == null)
                {
                    // Headless fallback if no UI is present
                    diplomacyManager.ResolveIncomingOffer(player, envoy, factionRoster, false, currentTurn);
                    continue;
                }

                bool resolved = false;
                bool playerAccepted = false;
                diplomacyUI.ShowIncomingEnvoyModal(envoy, accepted =>
                {
                    playerAccepted = accepted;
                    resolved = true;
                });

                while (!resolved)
                {
                    yield return null;
                }

                diplomacyManager.ResolveIncomingOffer(player, envoy, factionRoster, playerAccepted, currentTurn);
            }
        }

        private void RecruitUnitsForBase(CampaignBaseNode baseNode)
        {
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
                if (pick == null || !recruitmentController.RecruitForFaction(baseNode, pick))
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

            _affordableBuffer.Sort((a, b) => b.CombatPower.CompareTo(a.CombatPower));

            if (_affordableBuffer.Count > 1 && Random.value < 0.25f)
            {
                return _affordableBuffer[1];
            }

            return _affordableBuffer[0];
        }

        private void TrySpawnSurplusFieldArmy(CampaignBaseNode baseNode)
        {
            int ownedBases = CountOwnedBases(baseNode.OwnerFaction);
            int maxRoaming = ownedBases <= 2 ? 1 : 2;
            if (CountActiveSquads(baseNode.OwnerFaction) >= maxRoaming)
            {
                return;
            }

            int reserveTarget = IsBaseThreatenedByEnemy(baseNode)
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
                _allSquads.Add(spawnedSquad);
            }
        }

        private int CountOwnedBases(CampaignFactionData faction)
        {
            int count = 0;
            for (int i = 0; i < _bases.Count; i++)
            {
                if (_bases[i] != null && _bases[i].OwnerFaction == faction) count++;
            }
            return count;
        }

        private int CountActiveSquads(CampaignFactionData faction)
        {
            int count = 0;
            for (int i = 0; i < _aiSquads.Count; i++)
            {
                if (_aiSquads[i] != null && _aiSquads[i].OwnerFaction == faction) count++;
            }
            return count;
        }

        private bool IsBaseThreatenedByEnemy(CampaignBaseNode baseNode)
        {
            Vector3 basePos = baseNode.GroundPosition;
            for (int s = 0; s < _allSquads.Count; s++)
            {
                CampaignGangSquad other = _allSquads[s];
                if (other != null &&
                    IsHostileTarget(baseNode.OwnerFaction, other.OwnerFaction) &&
                    Vector3.Distance(other.GroundPosition, basePos) <= threatDetectionRadius)
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsHostileTarget(CampaignFactionData attackerFaction, CampaignFactionData targetFaction)
        {
            if (attackerFaction == null || attackerFaction == targetFaction)
            {
                return false;
            }

            if (targetFaction == null)
            {
                return true; // Unclaimed bases are always open
            }

            return diplomacyManager == null || diplomacyManager.AreAtWar(attackerFaction, targetFaction);
        }

        private AIDecision EvaluateBestDecision(CampaignGangSquad aiSquad)
        {
            AIDecision best = new AIDecision { TargetType = DecisionTargetType.None, Score = float.NegativeInfinity };
            Vector3 aiPos = aiSquad.GroundPosition;
            CampaignFactionData aiFaction = aiSquad.OwnerFaction;

            // 1. Defend friendly bases threatened by hostile squads (strictly At War)
            for (int b = 0; b < _bases.Count; b++)
            {
                CampaignBaseNode friendlyBase = _bases[b];
                if (friendlyBase == null || friendlyBase.OwnerFaction != aiFaction)
                {
                    continue;
                }

                for (int s = 0; s < _allSquads.Count; s++)
                {
                    CampaignGangSquad enemySquad = _allSquads[s];
                    if (enemySquad == null || !IsHostileTarget(aiFaction, enemySquad.OwnerFaction))
                    {
                        continue;
                    }

                    float distEnemyToBase = Vector3.Distance(enemySquad.GroundPosition, friendlyBase.GroundPosition);
                    if (distEnemyToBase > threatDetectionRadius)
                    {
                        continue;
                    }

                    float winChance = CampaignCombatResolver.CalculateOdds(aiSquad.UnitRoster, enemySquad.UnitRoster).AttackerWinChance;
                    if (winChance < minDefendWinChance)
                    {
                        continue;
                    }

                    float distAIToEnemy = Vector3.Distance(aiPos, enemySquad.GroundPosition);
                    float score = defendThreatScore
                        + ((winChance - 0.5f) * powerAdvantageWeight)
                        - (distAIToEnemy * 1.15f)
                        - (distEnemyToBase * 0.8f);

                    if (score > best.Score)
                    {
                        best = new AIDecision
                        {
                            TargetType = DecisionTargetType.Squad,
                            TargetSquad = enemySquad,
                            Score = score
                        };
                    }
                }
            }

            // 2. Attack hostile or unclaimed bases when odds are viable
            for (int b = 0; b < _bases.Count; b++)
            {
                CampaignBaseNode candidateBase = _bases[b];
                if (candidateBase == null || !IsHostileTarget(aiFaction, candidateBase.OwnerFaction))
                {
                    continue;
                }

                CampaignCombatOdds odds = CampaignCombatResolver.CalculateOdds(aiSquad.UnitRoster, candidateBase.Garrison);
                if (!odds.IsWalkIn && odds.AttackerWinChance < minAttackWinChance)
                {
                    continue;
                }

                bool isOwnedEnemy = candidateBase.OwnerFaction != null;
                float dist = Vector3.Distance(aiPos, candidateBase.GroundPosition);
                float baseWeight = isOwnedEnemy ? attackEnemyBaseScore : captureNeutralScore;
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

            // 3. Intercept roaming enemy squads (strictly At War)
            for (int s = 0; s < _allSquads.Count; s++)
            {
                CampaignGangSquad enemySquad = _allSquads[s];
                if (enemySquad == null || !IsHostileTarget(aiFaction, enemySquad.OwnerFaction))
                {
                    continue;
                }

                float winChance = CampaignCombatResolver.CalculateOdds(aiSquad.UnitRoster, enemySquad.UnitRoster).AttackerWinChance;
                if (winChance < minInterceptWinChance)
                {
                    continue;
                }

                float dist = Vector3.Distance(aiPos, enemySquad.GroundPosition);
                float score = interceptEnemySquadScore + ((winChance - 0.5f) * powerAdvantageWeight) - dist;
                if (score > best.Score)
                {
                    best = new AIDecision
                    {
                        TargetType = DecisionTargetType.Squad,
                        TargetSquad = enemySquad,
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

            // 5. Peacetime hold / return near nearest friendly base if wandering far
            if (best.TargetType == DecisionTargetType.None)
            {
                CampaignBaseNode nearestHome = null;
                float nearestDist = float.MaxValue;
                for (int b = 0; b < _bases.Count; b++)
                {
                    CampaignBaseNode home = _bases[b];
                    if (home == null || home.OwnerFaction != aiFaction) continue;
                    float dist = Vector3.Distance(aiPos, home.GroundPosition);
                    if (dist < nearestDist)
                    {
                        nearestDist = dist;
                        nearestHome = home;
                    }
                }

                if (nearestHome != null && nearestDist > 16f)
                {
                    best = new AIDecision
                    {
                        TargetType = DecisionTargetType.PatrolBase,
                        TargetBase = nearestHome,
                        Score = patrolHomeBaseScore
                    };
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
                        RefreshOrDestroyAISquad(aiSquad);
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

        private IEnumerator ExecuteSquadIntercept(CampaignGangSquad aiSquad, CampaignGangSquad targetSquad)
        {
            CampaignSquadMovement movement = aiSquad.GetComponent<CampaignSquadMovement>();
            if (movement == null)
            {
                yield break;
            }

            if (!movement.IsWithinClashRange(targetSquad))
            {
                Vector3 approach = movement.GetSquadApproachPoint(targetSquad);
                movement.MoveTo(approach);
                yield return WaitForSquadMovement(movement);
            }

            if (aiSquad == null || targetSquad == null || !movement.IsWithinClashRange(targetSquad))
            {
                yield break;
            }

            // AI-vs-AI clash resolves automatically without interrupting the player with a modal
            if (!targetSquad.CanPlayerControl)
            {
                CampaignBattleResult result = CampaignCombatResolver.ResolveAutoCombat(aiSquad.UnitRoster, targetSquad.UnitRoster);
                if (result.AttackerWon)
                {
                    Destroy(targetSquad.gameObject);
                    RefreshOrDestroyAISquad(aiSquad);
                }
                else
                {
                    Destroy(aiSquad.gameObject);
                    RefreshOrDestroyAISquad(targetSquad);
                }
                yield break;
            }

            if (raidController != null)
            {
                raidController.TriggerAIDefensePrompt(aiSquad, null, targetSquad);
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

        private IEnumerator ExecutePatrolNearBase(CampaignGangSquad aiSquad, CampaignBaseNode homeBase)
        {
            CampaignSquadMovement movement = aiSquad.GetComponent<CampaignSquadMovement>();
            if (movement == null || homeBase == null)
            {
                yield break;
            }

            Vector3 guardPoint = movement.GetBaseApproachPoint(homeBase);
            movement.MoveTo(guardPoint);
            yield return WaitForSquadMovement(movement);
        }

        private static void RefreshOrDestroyAISquad(CampaignGangSquad squad)
        {
            if (squad == null)
            {
                return;
            }

            if (squad.UnitRoster.TotalUnitCount <= 0)
            {
                Destroy(squad.gameObject);
                return;
            }

            squad.NotifyRosterChanged();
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
