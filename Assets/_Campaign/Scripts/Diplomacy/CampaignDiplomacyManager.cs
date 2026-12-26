using System;
using System.Collections.Generic;
using UnityEngine;

namespace Apradh.Campaign
{
    public enum CampaignDiplomacyStanding
    {
        War = 0,
        Neutral = 1,
        NonAggression = 2,
        DefensiveAlliance = 3,
        MilitaryAlliance = 4
    }

    public enum CampaignRelationTier
    {
        Hostile = 0,
        Unfriendly = 1,
        Indifferent = 2,
        Friendly = 3,
        VeryFriendly = 4
    }

    public struct CampaignRelationFactor
    {
        public string Reason;
        public int Delta;
    }

    public struct CampaignTreatyProposalResult
    {
        public bool Accepted;
        public int Score;
        public string LikelihoodLabel;
        public string Message;
    }

    public class CampaignDiplomacyOffer
    {
        public bool HasTreatyProposal;
        public CampaignDiplomacyStanding RequestedStanding;
        public bool BreakActiveTreaty;
        public bool DeclareWar;
        public bool CallMilitaryAllies;
        public readonly List<CampaignFactionData> SelectedAlliesToCall = new List<CampaignFactionData>();
        public int OfferCash;
        public int DemandCash;
        public CampaignFactionData JoinWarTarget;

        public bool HasAnyTerm =>
            HasTreatyProposal || BreakActiveTreaty || DeclareWar || OfferCash > 0 || DemandCash > 0 || JoinWarTarget != null;

        public bool IsAllySelected(CampaignFactionData ally)
        {
            return ally != null && SelectedAlliesToCall.Contains(ally);
        }

        public void ToggleAlly(CampaignFactionData ally)
        {
            if (ally == null) return;
            if (!SelectedAlliesToCall.Remove(ally))
            {
                SelectedAlliesToCall.Add(ally);
            }
        }

        public void Clear()
        {
            HasTreatyProposal = false;
            RequestedStanding = CampaignDiplomacyStanding.Neutral;
            BreakActiveTreaty = false;
            DeclareWar = false;
            CallMilitaryAllies = false;
            SelectedAlliesToCall.Clear();
            OfferCash = 0;
            DemandCash = 0;
            JoinWarTarget = null;
        }
    }

    public class CampaignIncomingOffer
    {
        public CampaignFactionData Sender;
        public CampaignFactionData WarEnemy;
        public bool IsCallToArms;
        public bool IsDefensiveCall;
        public bool IsWarDeclarationNotice;
        public CampaignDiplomacyStanding ProposedStanding = CampaignDiplomacyStanding.Neutral;
        public int OfferCash;
        public string Headline;
        public string SpeechLine;
    }

    public enum CampaignDiplomacyEventPriority
    {
        Peace = 1,
        NonAggression = 2,
        Alliance = 3,
        TreatyBroken = 4,
        War = 5
    }

    public struct CampaignDiplomacyEventEntry
    {
        public int Turn;
        public CampaignDiplomacyEventPriority Priority;
        public bool InvolvesPlayer;
        public string CategoryLabel;
        public string Summary;
        public Color AccentColor;
    }

    /// <summary>
    /// Tracks pairwise Diplomatic Standing (War / Neutral / NonAggression / Alliance) separately
    /// from numerical Relation Scores (-100..+100) and itemized attitude factors.
    /// </summary>
    public class CampaignDiplomacyManager : MonoBehaviour
    {
        private class PairRecord
        {
            public CampaignFactionData FactionA;
            public CampaignFactionData FactionB;
            public CampaignDiplomacyStanding Standing = CampaignDiplomacyStanding.Neutral;
            public int StandingChangedTurn = 1;
            public int ActionModifier;
            public bool HadPreviousWar;
            public int BetrayalCount;
        }

        private class FactionMetrics
        {
            public int Aggressiveness;
            public int Reliability;
        }

        [Header("Starting Attitude Weights")]
        [SerializeField] private int sameGroupBonus = 25;
        [SerializeField] private int borderFrictionPenalty = -10;
        [SerializeField] private float borderContactDistance = 42f;
        [SerializeField] private int warStandingPenalty = -35;
        [SerializeField] private int nonAggressionBonus = 18;
        [SerializeField] private int allianceBonus = 35;

        private readonly Dictionary<string, PairRecord> _pairs = new Dictionary<string, PairRecord>();
        private readonly Dictionary<CampaignFactionData, FactionMetrics> _factionMetrics = new Dictionary<CampaignFactionData, FactionMetrics>();
        private readonly List<CampaignFactionData> _knownFactions = new List<CampaignFactionData>();
        private readonly List<CampaignBaseNode> _cachedBases = new List<CampaignBaseNode>();
        private readonly List<CampaignGangSquad> _cachedSquads = new List<CampaignGangSquad>();
        private readonly Queue<CampaignIncomingOffer> _pendingPlayerEnvoys = new Queue<CampaignIncomingOffer>();
        private readonly List<CampaignDiplomacyEventEntry> _eventLog = new List<CampaignDiplomacyEventEntry>();
        private CampaignTurnManager _turnManager;
        private bool _initialized;
        private bool _isProcessingWarCalls;

        public IReadOnlyList<CampaignFactionData> KnownFactions => _knownFactions;
        public bool HasPendingEnvoys => _pendingPlayerEnvoys.Count > 0;

        public event Action OnDiplomacyChanged;

        /// <summary>
        /// Hook for future Honor, Heat, or Economy systems to append extra attitude factors cleanly.
        /// </summary>
        public event Action<CampaignFactionData, CampaignFactionData, List<CampaignRelationFactor>> OnCollectExtraRelationFactors;

        public static CampaignDiplomacyManager EnsureInstance()
        {
            CampaignDiplomacyManager existing = FindFirstObjectByType<CampaignDiplomacyManager>();
            if (existing != null)
            {
                existing.EnsureInitialized();
                return existing;
            }

            GameObject go = new GameObject("CampaignDiplomacyManager");
            CampaignDiplomacyManager created = go.AddComponent<CampaignDiplomacyManager>();
            created.EnsureInitialized();
            return created;
        }

        private void Awake()
        {
            _turnManager = FindFirstObjectByType<CampaignTurnManager>();
            EnsureInitialized();
        }

        private void OnEnable()
        {
            if (_turnManager == null)
            {
                _turnManager = FindFirstObjectByType<CampaignTurnManager>();
            }

            if (_turnManager != null)
            {
                _turnManager.OnTurnStarted += HandleTurnStarted;
            }
        }

        private void OnDisable()
        {
            if (_turnManager != null)
            {
                _turnManager.OnTurnStarted -= HandleTurnStarted;
            }
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            RefreshKnownFactions();
        }

        public void RefreshKnownFactions()
        {
            _knownFactions.Clear();
            HashSet<CampaignFactionData> seen = new HashSet<CampaignFactionData>();

            CampaignBaseNode[] bases = FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            for (int i = 0; i < bases.Length; i++)
            {
                if (bases[i] != null && bases[i].OwnerFaction != null && seen.Add(bases[i].OwnerFaction))
                {
                    _knownFactions.Add(bases[i].OwnerFaction);
                }
            }

            CampaignGangSquad[] squads = FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            for (int i = 0; i < squads.Length; i++)
            {
                if (squads[i] != null && squads[i].OwnerFaction != null && seen.Add(squads[i].OwnerFaction))
                {
                    _knownFactions.Add(squads[i].OwnerFaction);
                }
            }

            for (int i = 0; i < _knownFactions.Count; i++)
            {
                for (int j = i + 1; j < _knownFactions.Count; j++)
                {
                    GetOrCreatePair(_knownFactions[i], _knownFactions[j]);
                }
            }
        }

        public CampaignDiplomacyStanding GetStanding(CampaignFactionData a, CampaignFactionData b)
        {
            if (a == null || b == null || a == b)
            {
                return CampaignDiplomacyStanding.Neutral;
            }

            return GetOrCreatePair(a, b).Standing;
        }

        public bool AreAtWar(CampaignFactionData a, CampaignFactionData b)
        {
            if (a == null || b == null || a == b)
            {
                return false;
            }

            return GetStanding(a, b) == CampaignDiplomacyStanding.War;
        }

        public bool IsAlliedOrPact(CampaignFactionData a, CampaignFactionData b)
        {
            if (a == null || b == null || a == b)
            {
                return false;
            }

            CampaignDiplomacyStanding s = GetStanding(a, b);
            return s >= CampaignDiplomacyStanding.NonAggression;
        }

        public int GetStandingTurn(CampaignFactionData a, CampaignFactionData b)
        {
            if (a == null || b == null || a == b)
            {
                return 1;
            }

            return GetOrCreatePair(a, b).StandingChangedTurn;
        }

        public int CountActiveWars(CampaignFactionData faction)
        {
            if (faction == null)
            {
                return 0;
            }

            int wars = 0;
            foreach (PairRecord rec in _pairs.Values)
            {
                if ((rec.FactionA == faction || rec.FactionB == faction) &&
                    rec.Standing == CampaignDiplomacyStanding.War)
                {
                    wars++;
                }
            }
            return wars;
        }

        public void DeclareWar(CampaignFactionData aggressor, CampaignFactionData target, int currentTurn = 1)
        {
            DeclareWar(aggressor, target, currentTurn, false);
        }

        public void DeclareWar(
            CampaignFactionData aggressor,
            CampaignFactionData target,
            int currentTurn,
            bool callOffensiveAllies)
        {
            DeclareWar(aggressor, target, currentTurn, callOffensiveAllies, null);
        }

        public void DeclareWar(
            CampaignFactionData aggressor,
            CampaignFactionData target,
            int currentTurn,
            bool callOffensiveAllies,
            IReadOnlyList<CampaignFactionData> selectedOffensiveAllies)
        {
            if (aggressor == null || target == null || aggressor == target)
            {
                return;
            }

            PairRecord rec = GetOrCreatePair(aggressor, target);
            if (rec.Standing == CampaignDiplomacyStanding.War)
            {
                return;
            }

            bool brokeTreaty = rec.Standing >= CampaignDiplomacyStanding.NonAggression;
            bool brokeRecentTruce = !brokeTreaty && rec.HadPreviousWar && (currentTurn - rec.StandingChangedTurn) <= 3;

            rec.Standing = CampaignDiplomacyStanding.War;
            rec.StandingChangedTurn = currentTurn;
            rec.HadPreviousWar = true;
            rec.ActionModifier = Mathf.Clamp(rec.ActionModifier - (brokeTreaty ? 45 : 20), -100, 100);

            AdjustAggressiveness(aggressor, 8);
            if (brokeTreaty)
            {
                rec.BetrayalCount++;
                AdjustReliability(aggressor, -55);
                ApplyThirdPartyBetrayalPenalty(aggressor, target, -15);
            }
            else if (brokeRecentTruce)
            {
                rec.BetrayalCount++;
                AdjustReliability(aggressor, -25);
                ApplyThirdPartyBetrayalPenalty(aggressor, target, -8);
            }

            OnDiplomacyChanged?.Invoke();

            string warMsg = brokeTreaty
                ? $"{aggressor.FactionName} broke treaty & declared WAR on {target.FactionName}!"
                : $"{aggressor.FactionName} declared WAR on {target.FactionName}.";
            RecordEvent(currentTurn, CampaignDiplomacyEventPriority.War, aggressor, target, "WAR", warMsg, new Color(0.96f, 0.28f, 0.24f, 1f));

            if (!_isProcessingWarCalls)
            {
                _isProcessingWarCalls = true;
                try
                {
                    // Victim's Defensive & Military Allies automatically respond to defensive Call to Arms
                    ProcessCallToArms(target, aggressor, true, currentTurn, null);
                    // Aggressor's Military Allies respond if caller opted to call them
                    if (callOffensiveAllies)
                    {
                        ProcessCallToArms(aggressor, target, false, currentTurn, selectedOffensiveAllies);
                    }
                }
                finally
                {
                    _isProcessingWarCalls = false;
                }
            }
        }

        public void MakePeace(CampaignFactionData a, CampaignFactionData b, int currentTurn = 1)
        {
            if (a == null || b == null || a == b)
            {
                return;
            }

            bool wasAtWar = GetStanding(a, b) == CampaignDiplomacyStanding.War;
            int warStartedTurn = GetStandingTurn(a, b);
            bool earlyBackOut = wasAtWar && (currentTurn - warStartedTurn) <= 3;

            AdjustAggressiveness(a, -4);
            AdjustAggressiveness(b, -4);
            SetStanding(a, b, CampaignDiplomacyStanding.Neutral, currentTurn, 10);

            if (wasAtWar)
            {
                RecordEvent(currentTurn, CampaignDiplomacyEventPriority.Peace, a, b, "PEACE", $"{a.FactionName} & {b.FactionName} agreed to Peace.", new Color(0.45f, 0.90f, 0.56f, 1f));
                ApplySeparatePeacePenalties(a, b, earlyBackOut);
                ApplySeparatePeacePenalties(b, a, earlyBackOut);
                OnDiplomacyChanged?.Invoke();
            }
        }

        private void ApplySeparatePeacePenalties(
            CampaignFactionData peacemaker,
            CampaignFactionData formerEnemy,
            bool earlyBackOut)
        {
            bool abandonedAnyAlly = false;
            for (int i = 0; i < _knownFactions.Count; i++)
            {
                CampaignFactionData ally = _knownFactions[i];
                if (ally == null || ally == peacemaker || ally == formerEnemy || IsFactionEliminated(ally))
                {
                    continue;
                }

                if (GetStanding(peacemaker, ally) >= CampaignDiplomacyStanding.DefensiveAlliance &&
                    AreAtWar(ally, formerEnemy))
                {
                    PairRecord allyRec = GetOrCreatePair(peacemaker, ally);
                    allyRec.ActionModifier = Mathf.Clamp(allyRec.ActionModifier - 20, -100, 100);
                    abandonedAnyAlly = true;
                }
            }

            if (abandonedAnyAlly && earlyBackOut)
            {
                AdjustReliability(peacemaker, -15);
            }
        }

        public void BreakTreaty(CampaignFactionData initiator, CampaignFactionData target, int currentTurn = 1)
        {
            if (initiator == null || target == null || initiator == target)
            {
                return;
            }

            PairRecord rec = GetOrCreatePair(initiator, target);
            if (rec.Standing < CampaignDiplomacyStanding.NonAggression)
            {
                return;
            }

            CampaignDiplomacyStanding oldStanding = rec.Standing;
            rec.Standing = CampaignDiplomacyStanding.Neutral;
            rec.StandingChangedTurn = currentTurn;
            rec.ActionModifier = Mathf.Clamp(rec.ActionModifier - 18, -100, 100);
            rec.BetrayalCount++;
            AdjustReliability(initiator, -25);
            ApplyThirdPartyBetrayalPenalty(initiator, target, -6);
            RecordEvent(currentTurn, CampaignDiplomacyEventPriority.TreatyBroken, initiator, target, "BROKEN", $"{initiator.FactionName} ended {GetStandingLabel(oldStanding)} with {target.FactionName}.", new Color(0.95f, 0.58f, 0.24f, 1f));
            OnDiplomacyChanged?.Invoke();
        }

        public void SetStanding(
            CampaignFactionData a,
            CampaignFactionData b,
            CampaignDiplomacyStanding newStanding,
            int currentTurn = 1,
            int relationDelta = 0)
        {
            if (a == null || b == null || a == b)
            {
                return;
            }

            PairRecord rec = GetOrCreatePair(a, b);
            CampaignDiplomacyStanding previous = rec.Standing;
            rec.Standing = newStanding;
            rec.StandingChangedTurn = currentTurn;
            if (relationDelta != 0)
            {
                rec.ActionModifier = Mathf.Clamp(rec.ActionModifier + relationDelta, -100, 100);
            }

            if (previous != newStanding && newStanding >= CampaignDiplomacyStanding.NonAggression)
            {
                bool isAlliance = newStanding >= CampaignDiplomacyStanding.DefensiveAlliance;
                CampaignDiplomacyEventPriority prio = isAlliance
                    ? CampaignDiplomacyEventPriority.Alliance
                    : CampaignDiplomacyEventPriority.NonAggression;
                string tag = isAlliance ? "ALLIANCE" : "PACT";
                Color col = isAlliance ? new Color(0.28f, 0.86f, 0.68f, 1f) : new Color(0.42f, 0.72f, 0.96f, 1f);
                RecordEvent(currentTurn, prio, a, b, tag, $"{a.FactionName} & {b.FactionName} signed {GetStandingLabel(newStanding)}.", col);
            }

            OnDiplomacyChanged?.Invoke();
        }

        public void AddRelationModifier(CampaignFactionData a, CampaignFactionData b, int delta)
        {
            if (a == null || b == null || a == b || delta == 0)
            {
                return;
            }

            PairRecord rec = GetOrCreatePair(a, b);
            rec.ActionModifier = Mathf.Clamp(rec.ActionModifier + delta, -100, 100);
            OnDiplomacyChanged?.Invoke();
        }

        /// <summary>
        /// Evaluates the pure Relation Score (-100..+100) separately from Treaty Standing,
        /// filling an optional itemized breakdown of reasons.
        /// </summary>
        public int GetRelationScore(
            CampaignFactionData viewer,
            CampaignFactionData target,
            List<CampaignRelationFactor> factorsOut = null)
        {
            if (factorsOut != null)
            {
                factorsOut.Clear();
            }

            if (viewer == null || target == null || viewer == target)
            {
                return 0;
            }

            PairRecord rec = GetOrCreatePair(viewer, target);
            int total = 0;

            if (!string.IsNullOrEmpty(viewer.FactionGroup) && viewer.FactionGroup == target.FactionGroup)
            {
                AddFactor(factorsOut, ref total, $"Same Brotherhood ({viewer.FactionGroup})", sameGroupBonus);
            }

            if (rec.Standing == CampaignDiplomacyStanding.MilitaryAlliance)
            {
                AddFactor(factorsOut, ref total, "Military Alliance", allianceBonus);
            }
            else if (rec.Standing == CampaignDiplomacyStanding.DefensiveAlliance)
            {
                AddFactor(factorsOut, ref total, "Defensive Alliance", Mathf.RoundToInt(allianceBonus * 0.7f));
            }
            else if (rec.Standing == CampaignDiplomacyStanding.NonAggression)
            {
                AddFactor(factorsOut, ref total, "Non-Aggression Pact", nonAggressionBonus);
            }
            else if (rec.Standing == CampaignDiplomacyStanding.War)
            {
                AddFactor(factorsOut, ref total, "Currently At War", warStandingPenalty);
            }
            else if (rec.HadPreviousWar)
            {
                AddFactor(factorsOut, ref total, "Past Conflict", -10);
            }

            if (DoFactionsShareBorder(viewer, target))
            {
                int friction = borderFrictionPenalty;
                if (!string.IsNullOrEmpty(viewer.FactionGroup) && viewer.FactionGroup == target.FactionGroup)
                {
                    friction /= 2;
                }
                AddFactor(factorsOut, ref total, "Border Friction", friction);
            }

            if (TryGetCrossBorderTension(viewer, target, out int crossBorderDelta))
            {
                AddFactor(factorsOut, ref total, "Cross-Border Rivalry", crossBorderDelta);
            }

            if (DoFactionsShareState(viewer, target) &&
                (string.IsNullOrEmpty(viewer.FactionGroup) || viewer.FactionGroup != target.FactionGroup))
            {
                AddFactor(factorsOut, ref total, "Shared State Turf Rivalry", -6);
            }

            int historyDelta = GetHistoricalTemperament(viewer, target);
            if (historyDelta != 0)
            {
                string historyLabel = historyDelta > 0 ? "Old Clan Ties" : "Past Clan Grievance";
                AddFactor(factorsOut, ref total, historyLabel, historyDelta);
            }

            int targetReliability = GetReliability(target);
            if (targetReliability <= -60)
            {
                AddFactor(factorsOut, ref total, "Treacherous Reputation", -22);
            }
            else if (targetReliability <= -20)
            {
                AddFactor(factorsOut, ref total, "Unreliable Reputation", -14);
            }
            else if (targetReliability < 20)
            {
                AddFactor(factorsOut, ref total, "Untrustworthy Reputation", -6);
            }
            else if (targetReliability >= 60)
            {
                AddFactor(factorsOut, ref total, "Honorable Reputation", 6);
            }

            int sharedEnemies = CountSharedWarEnemies(viewer, target);
            if (sharedEnemies > 0)
            {
                AddFactor(factorsOut, ref total, "Common Enemies", sharedEnemies * 15);
            }

            if (rec.ActionModifier != 0)
            {
                string label = rec.ActionModifier > 0 ? "Diplomatic Goodwill / Gifts" : "Aggression & Broken Deals";
                AddFactor(factorsOut, ref total, label, rec.ActionModifier);
            }

            if (OnCollectExtraRelationFactors != null)
            {
                List<CampaignRelationFactor> extra = factorsOut ?? new List<CampaignRelationFactor>();
                int preCount = extra.Count;
                OnCollectExtraRelationFactors.Invoke(viewer, target, extra);
                for (int i = preCount; i < extra.Count; i++)
                {
                    total += extra[i].Delta;
                }
            }

            return Mathf.Clamp(total, -100, 100);
        }

        public bool DoFactionsShareBorder(CampaignFactionData a, CampaignFactionData b)
        {
            if (a == null || b == null || a == b)
            {
                return false;
            }

            RefreshBaseCache();
            float clampedBaseThreshold = Mathf.Clamp(borderContactDistance, 18f, 60f);
            float maxDist = clampedBaseThreshold;
            CampaignMapBounds bounds = FindFirstObjectByType<CampaignMapBounds>();
            if (bounds != null)
            {
                maxDist *= Mathf.Max(1f, bounds.MapSize.x / 260f);
            }

            float maxDistSq = maxDist * maxDist;

            // Gabriel-graph direct neighbor test: bases A and B touch across a border only if
            // no third base C sits inside the circle centered on their midpoint (0.90x radius).
            for (int i = 0; i < _cachedBases.Count; i++)
            {
                CampaignBaseNode baseA = _cachedBases[i];
                if (baseA == null || baseA.OwnerFaction != a) continue;

                Vector3 posA = baseA.GroundPosition;
                for (int j = 0; j < _cachedBases.Count; j++)
                {
                    CampaignBaseNode baseB = _cachedBases[j];
                    if (baseB == null || baseB.OwnerFaction != b) continue;

                    Vector3 posB = baseB.GroundPosition;
                    float distSq = (posA - posB).sqrMagnitude;
                    if (distSq > maxDistSq || distSq < 0.001f)
                    {
                        continue;
                    }

                    Vector3 midpoint = (posA + posB) * 0.5f;
                    float blockerRadiusSq = distSq * 0.25f * 0.82f;
                    bool blockedByMiddleBase = false;

                    for (int k = 0; k < _cachedBases.Count; k++)
                    {
                        if (k == i || k == j) continue;
                        CampaignBaseNode baseC = _cachedBases[k];
                        if (baseC == null) continue;

                        if ((baseC.GroundPosition - midpoint).sqrMagnitude < blockerRadiusSq)
                        {
                            blockedByMiddleBase = true;
                            break;
                        }
                    }

                    if (!blockedByMiddleBase)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryGetCrossBorderTension(CampaignFactionData a, CampaignFactionData b, out int delta)
        {
            delta = 0;
            if (!TryGetPrimaryCountry(a, out CampaignCountryRegion countryA) ||
                !TryGetPrimaryCountry(b, out CampaignCountryRegion countryB))
            {
                return false;
            }

            if (countryA != countryB)
            {
                delta = -15;
                return true;
            }

            return false;
        }

        private bool TryGetPrimaryCountry(CampaignFactionData faction, out CampaignCountryRegion country)
        {
            country = CampaignCountryRegion.India;
            if (faction == null) return false;

            RefreshBaseCache();
            int indiaCount = 0;
            int pakCount = 0;
            for (int i = 0; i < _cachedBases.Count; i++)
            {
                CampaignBaseNode b = _cachedBases[i];
                if (b == null || b.OwnerFaction != faction || b.StateZone == null) continue;

                if (b.StateZone.Country == CampaignCountryRegion.Pakistan) pakCount++;
                else indiaCount++;
            }

            if (indiaCount == 0 && pakCount == 0)
            {
                return false;
            }

            country = pakCount > indiaCount ? CampaignCountryRegion.Pakistan : CampaignCountryRegion.India;
            return true;
        }

        private bool DoFactionsShareState(CampaignFactionData a, CampaignFactionData b)
        {
            if (a == null || b == null || a == b) return false;

            RefreshBaseCache();
            for (int i = 0; i < _cachedBases.Count; i++)
            {
                CampaignBaseNode baseA = _cachedBases[i];
                if (baseA == null || baseA.OwnerFaction != a || baseA.StateZone == null) continue;

                for (int j = 0; j < _cachedBases.Count; j++)
                {
                    CampaignBaseNode baseB = _cachedBases[j];
                    if (baseB == null || baseB.OwnerFaction != b || baseB.StateZone == null) continue;

                    if (baseA.StateZone == baseB.StateZone)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static int GetHistoricalTemperament(CampaignFactionData a, CampaignFactionData b)
        {
            if (a == null || b == null || a == b) return 0;

            string idA = !string.IsNullOrEmpty(a.FactionId) ? a.FactionId : a.name;
            string idB = !string.IsNullOrEmpty(b.FactionId) ? b.FactionId : b.name;
            string ordered = string.CompareOrdinal(idA, idB) <= 0 ? $"{idA}|{idB}" : $"{idB}|{idA}";

            unchecked
            {
                int hash = 23;
                for (int i = 0; i < ordered.Length; i++)
                {
                    hash = hash * 31 + ordered[i];
                }

                int bucket = Mathf.Abs(hash) % 4;
                switch (bucket)
                {
                    case 0: return -5;
                    case 1: return 0;
                    case 2: return 5;
                    default: return 10;
                }
            }
        }

        public CampaignTreatyProposalResult EvaluateProposal(
            CampaignFactionData proposer,
            CampaignFactionData target,
            CampaignDiplomacyStanding requestedStanding,
            int currentTurn)
        {
            if (proposer == null || target == null || proposer == target)
            {
                return new CampaignTreatyProposalResult
                {
                    Accepted = false,
                    Score = -100,
                    LikelihoodLabel = "Impossible",
                    Message = "Invalid faction selected."
                };
            }

            if (IsFactionEliminated(target))
            {
                return new CampaignTreatyProposalResult
                {
                    Accepted = false,
                    Score = -100,
                    LikelihoodLabel = "Eliminated",
                    Message = $"{target.FactionName} has been wiped out."
                };
            }

            CampaignDiplomacyStanding current = GetStanding(proposer, target);
            int relation = GetRelationScore(proposer, target);
            int proposerPower = GetFactionPower(proposer);
            int targetPower = Mathf.Max(10, GetFactionPower(target));
            float powerRatio = (float)proposerPower / targetPower;
            bool sameGroup = !string.IsNullOrEmpty(proposer.FactionGroup) && proposer.FactionGroup == target.FactionGroup;
            bool borders = DoFactionsShareBorder(proposer, target);
            int sharedEnemies = CountSharedWarEnemies(proposer, target);
            int proposerReliability = GetReliability(proposer);
            int targetAggressiveness = GetAggressiveness(target);
            int reliabilityBonus = Mathf.RoundToInt(proposerReliability * 0.20f);

            if (requestedStanding == CampaignDiplomacyStanding.Neutral)
            {
                if (current != CampaignDiplomacyStanding.War)
                {
                    return new CampaignTreatyProposalResult
                    {
                        Accepted = false,
                        Score = 0,
                        LikelihoodLabel = "N/A",
                        Message = $"You are not at war with {target.FactionName}."
                    };
                }

                int warDuration = Mathf.Max(0, currentTurn - GetStandingTurn(proposer, target));
                int aggroMod = Mathf.RoundToInt(-targetAggressiveness * 0.16f);
                int score = Mathf.RoundToInt(relation * 0.45f)
                    + Mathf.Clamp(Mathf.RoundToInt((powerRatio - 1f) * 40f), -25, 45)
                    + Mathf.Min(25, warDuration * 5)
                    + (sameGroup ? 8 : 0)
                    + Mathf.RoundToInt(proposerReliability * 0.12f)
                    + aggroMod;

                if (warDuration < 2 && powerRatio < 1.5f)
                {
                    score -= 25;
                }

                bool accepted = score >= 10;
                return new CampaignTreatyProposalResult
                {
                    Accepted = accepted,
                    Score = score,
                    LikelihoodLabel = GetLikelihoodLabel(score, 10),
                    Message = accepted
                        ? $"{target.FactionName} agrees to end hostilities."
                        : (warDuration < 2 && powerRatio < 1.5f
                            ? $"{target.FactionName} refuses immediate peace so soon after war began."
                            : $"{target.FactionName} refuses peace right now.")
                };
            }

            if (requestedStanding == CampaignDiplomacyStanding.NonAggression)
            {
                if (current == CampaignDiplomacyStanding.War)
                {
                    return new CampaignTreatyProposalResult
                    {
                        Accepted = false,
                        Score = -50,
                        LikelihoodLabel = "At War",
                        Message = $"Make peace with {target.FactionName} before proposing a pact."
                    };
                }

                if (current >= CampaignDiplomacyStanding.NonAggression)
                {
                    return new CampaignTreatyProposalResult
                    {
                        Accepted = false,
                        Score = 0,
                        LikelihoodLabel = "Active",
                        Message = $"Already bound by {GetStandingLabel(current)}."
                    };
                }

                int aggroMod = Mathf.RoundToInt(-targetAggressiveness * 0.15f);
                int score = relation
                    + (sameGroup ? 10 : 0)
                    + (sharedEnemies * 10)
                    + (borders ? -5 : 8)
                    + (powerRatio >= 1.15f ? 8 : 0)
                    + reliabilityBonus
                    + aggroMod;

                bool accepted = score >= 5;
                return new CampaignTreatyProposalResult
                {
                    Accepted = accepted,
                    Score = score,
                    LikelihoodLabel = GetLikelihoodLabel(score, 5),
                    Message = accepted
                        ? $"{target.FactionName} signed a Non-Aggression Pact!"
                        : (proposerReliability < -29
                            ? $"{target.FactionName} doubts your reliability for a Non-Aggression Pact."
                            : $"{target.FactionName} declined a Non-Aggression Pact (improve relations first).")
                };
            }

            if (requestedStanding == CampaignDiplomacyStanding.DefensiveAlliance)
            {
                if (current == CampaignDiplomacyStanding.War)
                {
                    return new CampaignTreatyProposalResult
                    {
                        Accepted = false,
                        Score = -50,
                        LikelihoodLabel = "At War",
                        Message = $"Make peace with {target.FactionName} first."
                    };
                }

                if (current >= CampaignDiplomacyStanding.DefensiveAlliance)
                {
                    return new CampaignTreatyProposalResult
                    {
                        Accepted = false,
                        Score = 0,
                        LikelihoodLabel = "Active",
                        Message = $"Already bound by {GetStandingLabel(current)}."
                    };
                }

                int aggroMod = Mathf.RoundToInt(-targetAggressiveness * 0.10f);
                int score = relation
                    + (current == CampaignDiplomacyStanding.NonAggression ? 10 : -8)
                    + (sameGroup ? 10 : 0)
                    + (sharedEnemies * 12)
                    + (powerRatio >= 0.9f ? 6 : -4)
                    + reliabilityBonus
                    + aggroMod;

                bool accepted = score >= 18 && proposerReliability >= -45;
                return new CampaignTreatyProposalResult
                {
                    Accepted = accepted,
                    Score = score,
                    LikelihoodLabel = proposerReliability < -45 ? "Very Low" : GetLikelihoodLabel(score, 18),
                    Message = accepted
                        ? $"{target.FactionName} signed a Defensive Alliance with you!"
                        : (proposerReliability < -45
                            ? $"{target.FactionName} refuses an alliance with an unreliable clan."
                            : $"{target.FactionName} declined a Defensive Alliance (requires warmer ties).")
                };
            }

            if (requestedStanding == CampaignDiplomacyStanding.MilitaryAlliance)
            {
                if (current == CampaignDiplomacyStanding.War)
                {
                    return new CampaignTreatyProposalResult
                    {
                        Accepted = false,
                        Score = -50,
                        LikelihoodLabel = "At War",
                        Message = $"Make peace with {target.FactionName} first."
                    };
                }

                if (current == CampaignDiplomacyStanding.MilitaryAlliance)
                {
                    return new CampaignTreatyProposalResult
                    {
                        Accepted = false,
                        Score = 0,
                        LikelihoodLabel = "Active",
                        Message = $"Already Military Allies with {target.FactionName}."
                    };
                }

                int standingBonus = current == CampaignDiplomacyStanding.DefensiveAlliance
                    ? 14
                    : (current == CampaignDiplomacyStanding.NonAggression ? 6 : -15);
                int aggroMod = Mathf.RoundToInt(targetAggressiveness * 0.08f);
                int score = relation
                    + standingBonus
                    + (sameGroup ? 12 : 0)
                    + (sharedEnemies * 14)
                    + (powerRatio >= 1.0f ? 6 : -6)
                    + reliabilityBonus
                    + aggroMod;

                bool accepted = score >= 34 && proposerReliability >= -29;
                return new CampaignTreatyProposalResult
                {
                    Accepted = accepted,
                    Score = score,
                    LikelihoodLabel = proposerReliability < -29 ? "Very Low" : GetLikelihoodLabel(score, 34),
                    Message = accepted
                        ? $"{target.FactionName} joined a Military Alliance with you!"
                        : (proposerReliability < -29
                            ? $"{target.FactionName} will not join a Military Alliance while your reliability is Unreliable."
                            : (current < CampaignDiplomacyStanding.NonAggression && relation < 35
                                ? $"{target.FactionName} wants a Non-Aggression Pact or Defensive Alliance first."
                                : $"{target.FactionName} declined a Military Alliance (requires higher relations)."))
                };
            }

            return new CampaignTreatyProposalResult
            {
                Accepted = false,
                Score = 0,
                LikelihoodLabel = "N/A",
                Message = "Unsupported treaty proposal."
            };
        }

        public CampaignTreatyProposalResult ProposeTreaty(
            CampaignFactionData proposer,
            CampaignFactionData target,
            CampaignDiplomacyStanding requestedStanding,
            int currentTurn)
        {
            CampaignTreatyProposalResult eval = EvaluateProposal(proposer, target, requestedStanding, currentTurn);
            if (!eval.Accepted)
            {
                return eval;
            }

            if (requestedStanding == CampaignDiplomacyStanding.Neutral)
            {
                MakePeace(proposer, target, currentTurn);
            }
            else if (requestedStanding == CampaignDiplomacyStanding.NonAggression)
            {
                SetStanding(proposer, target, CampaignDiplomacyStanding.NonAggression, currentTurn, 10);
            }
            else if (requestedStanding == CampaignDiplomacyStanding.DefensiveAlliance)
            {
                SetStanding(proposer, target, CampaignDiplomacyStanding.DefensiveAlliance, currentTurn, 12);
            }
            else if (requestedStanding == CampaignDiplomacyStanding.MilitaryAlliance)
            {
                SetStanding(proposer, target, CampaignDiplomacyStanding.MilitaryAlliance, currentTurn, 16);
            }

            return eval;
        }

        public CampaignTreatyProposalResult EvaluateDeal(
            CampaignFactionData proposer,
            CampaignFactionData target,
            CampaignDiplomacyOffer offer,
            CampaignFactionRoster roster,
            int currentTurn)
        {
            if (proposer == null || target == null || proposer == target || offer == null || !offer.HasAnyTerm)
            {
                return new CampaignTreatyProposalResult
                {
                    Accepted = false,
                    Score = -100,
                    LikelihoodLabel = "None",
                    Message = "Add an offer or demand first."
                };
            }

            if (offer.DeclareWar)
            {
                return new CampaignTreatyProposalResult
                {
                    Accepted = true,
                    Score = 100,
                    LikelihoodLabel = "Unilateral",
                    Message = $"War will be declared on {target.FactionName}!"
                };
            }

            if (offer.BreakActiveTreaty)
            {
                return new CampaignTreatyProposalResult
                {
                    Accepted = true,
                    Score = 100,
                    LikelihoodLabel = "Unilateral",
                    Message = $"Active treaty with {target.FactionName} will be cancelled."
                };
            }

            if (offer.OfferCash > 0 && roster != null && !roster.CanAfford(proposer, offer.OfferCash))
            {
                return new CampaignTreatyProposalResult
                {
                    Accepted = false,
                    Score = -100,
                    LikelihoodLabel = "Impossible",
                    Message = $"Not enough cash (need Rs. {offer.OfferCash:N0})."
                };
            }

            if (offer.DemandCash > 0 && roster != null && !roster.CanAfford(target, offer.DemandCash))
            {
                return new CampaignTreatyProposalResult
                {
                    Accepted = false,
                    Score = -100,
                    LikelihoodLabel = "Impossible",
                    Message = $"{target.FactionName} cannot afford Rs. {offer.DemandCash:N0}."
                };
            }

            bool onlyGift = !offer.HasTreatyProposal && offer.DemandCash <= 0 && offer.JoinWarTarget == null && offer.OfferCash > 0;
            if (onlyGift)
            {
                if (AreAtWar(proposer, target))
                {
                    return new CampaignTreatyProposalResult
                    {
                        Accepted = false,
                        Score = -50,
                        LikelihoodLabel = "Impossible",
                        Message = $"Cannot send a unilateral gift while at war—add Make Peace first."
                    };
                }

                return new CampaignTreatyProposalResult
                {
                    Accepted = true,
                    Score = 50,
                    LikelihoodLabel = "High",
                    Message = $"{target.FactionName} welcomes your gift of Rs. {offer.OfferCash:N0}."
                };
            }

            int netScore = 0;
            string declineReason = $"{target.FactionName} declined your proposal.";

            if (offer.HasTreatyProposal)
            {
                CampaignTreatyProposalResult treatyEval = EvaluateProposal(proposer, target, offer.RequestedStanding, currentTurn);
                int threshold = GetAcceptThresholdForStanding(offer.RequestedStanding);
                int margin = treatyEval.Score - threshold;

                // Hard reliability block on alliances
                if (offer.RequestedStanding >= CampaignDiplomacyStanding.DefensiveAlliance && !treatyEval.Accepted && margin >= 0)
                {
                    return treatyEval;
                }

                netScore += margin;
                if (!treatyEval.Accepted)
                {
                    declineReason = treatyEval.Message;
                }
            }
            else if (offer.DemandCash > 0)
            {
                // Pure tribute demand requires strong intimidation / power superiority
                int myPower = GetStrategicPower(proposer, roster);
                int theirPower = Mathf.Max(10, GetStrategicPower(target, roster));
                float ratio = (float)myPower / theirPower;
                int rel = GetRelationScore(proposer, target);
                netScore += Mathf.RoundToInt((ratio - 1.25f) * 35f) + Mathf.RoundToInt(rel * 0.2f);
            }

            if (offer.OfferCash > 0)
            {
                netScore += Mathf.RoundToInt(offer.OfferCash / 28f);
            }

            if (offer.DemandCash > 0)
            {
                netScore -= Mathf.RoundToInt(offer.DemandCash / 24f);
            }

            if (offer.JoinWarTarget != null)
            {
                if (AreAtWar(target, offer.JoinWarTarget))
                {
                    return new CampaignTreatyProposalResult
                    {
                        Accepted = false,
                        Score = -50,
                        LikelihoodLabel = "Impossible",
                        Message = $"{target.FactionName} is already at war with {offer.JoinWarTarget.FactionName}."
                    };
                }

                int relWithEnemy = GetRelationScore(target, offer.JoinWarTarget);
                int enemyPower = Mathf.Max(10, GetStrategicPower(offer.JoinWarTarget, roster));
                int targetPower = Mathf.Max(10, GetStrategicPower(target, roster));
                int joinWarCost = -16 - Mathf.Max(0, Mathf.RoundToInt(relWithEnemy * 0.35f));
                if (enemyPower > targetPower * 1.4f) joinWarCost -= 10;
                netScore += joinWarCost;
            }

            bool accepted = netScore >= 0;
            return new CampaignTreatyProposalResult
            {
                Accepted = accepted,
                Score = netScore,
                LikelihoodLabel = GetLikelihoodLabel(netScore, 0),
                Message = accepted ? $"{target.FactionName} accepted your proposal!" : declineReason
            };
        }

        public CampaignTreatyProposalResult ExecuteDeal(
            CampaignFactionData proposer,
            CampaignFactionData target,
            CampaignDiplomacyOffer offer,
            CampaignFactionRoster roster,
            int currentTurn)
        {
            CampaignTreatyProposalResult eval = EvaluateDeal(proposer, target, offer, roster, currentTurn);
            if (!eval.Accepted)
            {
                return eval;
            }

            if (offer.DeclareWar)
            {
                bool callSelected = offer.CallMilitaryAllies && offer.SelectedAlliesToCall.Count > 0;
                DeclareWar(proposer, target, currentTurn, callSelected, callSelected ? offer.SelectedAlliesToCall : null);
                return eval;
            }

            if (offer.BreakActiveTreaty)
            {
                BreakTreaty(proposer, target, currentTurn);
                return eval;
            }

            if (offer.OfferCash > 0 && roster != null && roster.TrySpendCash(proposer, offer.OfferCash))
            {
                roster.AddCash(target, offer.OfferCash);
                int goodwill = Mathf.Clamp(Mathf.RoundToInt(offer.OfferCash / 28f), 2, 30);
                AddRelationModifier(proposer, target, goodwill);
            }

            if (offer.DemandCash > 0 && roster != null && roster.TrySpendCash(target, offer.DemandCash))
            {
                roster.AddCash(proposer, offer.DemandCash);
                int resentment = -Mathf.Clamp(Mathf.RoundToInt(offer.DemandCash / 35f), 2, 20);
                AddRelationModifier(proposer, target, resentment);
            }

            if (offer.HasTreatyProposal)
            {
                if (offer.RequestedStanding == CampaignDiplomacyStanding.Neutral)
                {
                    MakePeace(proposer, target, currentTurn);
                }
                else if (offer.RequestedStanding == CampaignDiplomacyStanding.NonAggression)
                {
                    SetStanding(proposer, target, CampaignDiplomacyStanding.NonAggression, currentTurn, 10);
                }
                else if (offer.RequestedStanding == CampaignDiplomacyStanding.DefensiveAlliance)
                {
                    SetStanding(proposer, target, CampaignDiplomacyStanding.DefensiveAlliance, currentTurn, 12);
                }
                else if (offer.RequestedStanding == CampaignDiplomacyStanding.MilitaryAlliance)
                {
                    SetStanding(proposer, target, CampaignDiplomacyStanding.MilitaryAlliance, currentTurn, 16);
                }
            }

            if (offer.JoinWarTarget != null)
            {
                DeclareWar(target, offer.JoinWarTarget, currentTurn);
            }

            OnDiplomacyChanged?.Invoke();
            return eval;
        }

        public void GetEventsForTurn(int turn, List<CampaignDiplomacyEventEntry> outEvents)
        {
            if (outEvents == null) return;
            outEvents.Clear();

            for (int i = 0; i < _eventLog.Count; i++)
            {
                if (_eventLog[i].Turn == turn)
                {
                    outEvents.Add(_eventLog[i]);
                }
            }

            outEvents.Sort((a, b) =>
            {
                int prioCmp = ((int)b.Priority).CompareTo((int)a.Priority);
                if (prioCmp != 0) return prioCmp;
                return b.InvolvesPlayer.CompareTo(a.InvolvesPlayer);
            });
        }

        private void RecordEvent(
            int turn,
            CampaignDiplomacyEventPriority priority,
            CampaignFactionData a,
            CampaignFactionData b,
            string categoryLabel,
            string summary,
            Color accentColor)
        {
            bool involvesPlayer = (a != null && a.IsPlayerControlled) || (b != null && b.IsPlayerControlled);
            _eventLog.Add(new CampaignDiplomacyEventEntry
            {
                Turn = turn,
                Priority = priority,
                InvolvesPlayer = involvesPlayer,
                CategoryLabel = categoryLabel,
                Summary = summary,
                AccentColor = accentColor
            });

            // Keep memory bounded across long campaigns
            if (_eventLog.Count > 240)
            {
                _eventLog.RemoveRange(0, 60);
            }
        }

        public void EnqueuePlayerEnvoy(CampaignIncomingOffer envoy)
        {
            if (envoy != null && envoy.Sender != null)
            {
                _pendingPlayerEnvoys.Enqueue(envoy);
            }
        }

        public CampaignIncomingOffer DequeuePlayerEnvoy()
        {
            return _pendingPlayerEnvoys.Count > 0 ? _pendingPlayerEnvoys.Dequeue() : null;
        }

        public void GetAlliesForWarCall(
            CampaignFactionData caller,
            CampaignFactionData enemy,
            bool includeDefensiveAllies,
            List<CampaignFactionData> outAllies)
        {
            if (outAllies == null) return;
            outAllies.Clear();
            if (caller == null || enemy == null) return;

            for (int i = 0; i < _knownFactions.Count; i++)
            {
                CampaignFactionData ally = _knownFactions[i];
                if (ally == null || ally == caller || ally == enemy || IsFactionEliminated(ally)) continue;

                CampaignDiplomacyStanding st = GetStanding(caller, ally);
                bool eligible = st == CampaignDiplomacyStanding.MilitaryAlliance ||
                                (includeDefensiveAllies && st == CampaignDiplomacyStanding.DefensiveAlliance);
                if (eligible && !AreAtWar(ally, enemy))
                {
                    outAllies.Add(ally);
                }
            }
        }

        public bool WillAllyLikelyJoinCall(CampaignFactionData ally, CampaignFactionData caller, bool isDefensive)
        {
            if (ally == null || caller == null) return false;
            int rel = GetRelationScore(ally, caller);
            int reliability = GetReliability(ally);
            return rel >= -10 && (isDefensive ? reliability >= -20 : reliability >= 10);
        }

        public void ProcessCallToArms(CampaignFactionData caller, CampaignFactionData enemy, bool isDefensive, int currentTurn)
        {
            ProcessCallToArms(caller, enemy, isDefensive, currentTurn, null);
        }

        public void ProcessCallToArms(
            CampaignFactionData caller,
            CampaignFactionData enemy,
            bool isDefensive,
            int currentTurn,
            IReadOnlyList<CampaignFactionData> selectedAlliesFilter)
        {
            List<CampaignFactionData> allies = new List<CampaignFactionData>();
            GetAlliesForWarCall(caller, enemy, isDefensive, allies);

            for (int i = 0; i < allies.Count; i++)
            {
                CampaignFactionData ally = allies[i];
                if (selectedAlliesFilter != null && !ContainsFaction(selectedAlliesFilter, ally))
                {
                    continue;
                }

                if (ally.IsPlayerControlled)
                {
                    string callType = isDefensive ? "Defensive Call to Arms" : "Military Call to Arms";
                    EnqueuePlayerEnvoy(new CampaignIncomingOffer
                    {
                        Sender = caller,
                        WarEnemy = enemy,
                        IsCallToArms = true,
                        IsDefensiveCall = isDefensive,
                        Headline = $"{callType}: {caller.FactionName}",
                        SpeechLine = isDefensive
                            ? $"\"{enemy.FactionName} has attacked us! Honor our alliance and join the war, or our pact is broken.\""
                            : $"\"We march against {enemy.FactionName}! Will you stand with us as our Military Ally?\""
                    });
                    continue;
                }

                if (WillAllyLikelyJoinCall(ally, caller, isDefensive))
                {
                    DeclareWar(ally, enemy, currentTurn, false);
                }
                else
                {
                    BreakTreaty(ally, caller, currentTurn);
                }
            }
        }

        private static bool ContainsFaction(IReadOnlyList<CampaignFactionData> list, CampaignFactionData item)
        {
            if (list == null || item == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == item) return true;
            }
            return false;
        }

        public void ResolveIncomingOffer(
            CampaignFactionData player,
            CampaignIncomingOffer offer,
            CampaignFactionRoster roster,
            bool accepted,
            int currentTurn)
        {
            if (player == null || offer == null || offer.Sender == null)
            {
                return;
            }

            if (offer.IsWarDeclarationNotice)
            {
                return;
            }

            if (offer.IsCallToArms && offer.WarEnemy != null)
            {
                if (accepted)
                {
                    DeclareWar(player, offer.WarEnemy, currentTurn, false);
                }
                else
                {
                    BreakTreaty(player, offer.Sender, currentTurn);
                }
                return;
            }

            if (!accepted)
            {
                return;
            }

            if (offer.OfferCash > 0 && roster != null && roster.TrySpendCash(offer.Sender, offer.OfferCash))
            {
                roster.AddCash(player, offer.OfferCash);
            }

            if (offer.ProposedStanding == CampaignDiplomacyStanding.Neutral)
            {
                MakePeace(offer.Sender, player, currentTurn);
            }
            else if (offer.ProposedStanding == CampaignDiplomacyStanding.NonAggression)
            {
                SetStanding(offer.Sender, player, CampaignDiplomacyStanding.NonAggression, currentTurn, 10);
            }
            else if (offer.ProposedStanding == CampaignDiplomacyStanding.DefensiveAlliance)
            {
                SetStanding(offer.Sender, player, CampaignDiplomacyStanding.DefensiveAlliance, currentTurn, 12);
            }
            else if (offer.ProposedStanding == CampaignDiplomacyStanding.MilitaryAlliance)
            {
                SetStanding(offer.Sender, player, CampaignDiplomacyStanding.MilitaryAlliance, currentTurn, 16);
            }
        }

        private static int GetAcceptThresholdForStanding(CampaignDiplomacyStanding standing)
        {
            switch (standing)
            {
                case CampaignDiplomacyStanding.Neutral: return 10;
                case CampaignDiplomacyStanding.NonAggression: return 5;
                case CampaignDiplomacyStanding.DefensiveAlliance: return 18;
                case CampaignDiplomacyStanding.MilitaryAlliance: return 34;
                default: return 0;
            }
        }

        public bool SendGift(
            CampaignFactionData sender,
            CampaignFactionData recipient,
            CampaignFactionRoster roster,
            int amount,
            out string statusMessage)
        {
            statusMessage = string.Empty;
            if (sender == null || recipient == null || sender == recipient || roster == null)
            {
                statusMessage = "Cannot send gift right now.";
                return false;
            }

            if (IsFactionEliminated(recipient))
            {
                statusMessage = $"{recipient.FactionName} has been eliminated.";
                return false;
            }

            if (AreAtWar(sender, recipient))
            {
                statusMessage = $"Cannot send a gift to {recipient.FactionName} while at war.";
                return false;
            }

            if (!roster.TrySpendCash(sender, amount))
            {
                statusMessage = $"Not enough cash (need Rs. {amount:N0}).";
                return false;
            }

            roster.AddCash(recipient, amount);
            AddRelationModifier(sender, recipient, 15);
            statusMessage = $"Sent Rs. {amount:N0} gift to {recipient.FactionName} (+15 Relations).";
            return true;
        }

        public int GetFactionBaseCount(CampaignFactionData faction)
        {
            if (faction == null)
            {
                return 0;
            }

            RefreshBaseCache();
            int count = 0;
            for (int i = 0; i < _cachedBases.Count; i++)
            {
                if (_cachedBases[i] != null && _cachedBases[i].OwnerFaction == faction)
                {
                    count++;
                }
            }

            return count;
        }

        public int GetFactionSquadCount(CampaignFactionData faction)
        {
            if (faction == null)
            {
                return 0;
            }

            RefreshSquadCache();
            int count = 0;
            for (int i = 0; i < _cachedSquads.Count; i++)
            {
                if (_cachedSquads[i] != null && _cachedSquads[i].OwnerFaction == faction)
                {
                    count++;
                }
            }

            return count;
        }

        public bool IsFactionEliminated(CampaignFactionData faction)
        {
            return GetFactionBaseCount(faction) == 0 && GetFactionSquadCount(faction) == 0;
        }

        public int GetFactionPower(CampaignFactionData faction)
        {
            if (faction == null)
            {
                return 0;
            }

            RefreshBaseCache();
            RefreshSquadCache();

            int power = 0;
            for (int i = 0; i < _cachedBases.Count; i++)
            {
                if (_cachedBases[i] != null && _cachedBases[i].OwnerFaction == faction)
                {
                    power += _cachedBases[i].Garrison.TotalCombatPower;
                }
            }

            for (int i = 0; i < _cachedSquads.Count; i++)
            {
                if (_cachedSquads[i] != null && _cachedSquads[i].OwnerFaction == faction)
                {
                    power += _cachedSquads[i].TotalCombatPower;
                }
            }

            return power;
        }

        /// <summary>
        /// Weighted Total War-style Balance of Power score:
        /// 70% Military (squads + garrisons), 20% Territory (owned bases), 10% Economy (treasury).
        /// </summary>
        public int GetStrategicPower(CampaignFactionData faction, CampaignFactionRoster roster)
        {
            if (faction == null)
            {
                return 0;
            }

            float military = GetFactionPower(faction);
            float territory = GetFactionBaseCount(faction) * 60f;
            float economy = roster != null ? roster.GetCash(faction) * 0.04f : 0f;
            return Mathf.Max(0, Mathf.RoundToInt((military * 0.70f) + (territory * 0.20f) + (economy * 0.10f)));
        }

        public int GetAggressiveness(CampaignFactionData faction)
        {
            return faction != null ? GetOrCreateMetrics(faction).Aggressiveness : 0;
        }

        public int GetReliability(CampaignFactionData faction)
        {
            return faction != null ? GetOrCreateMetrics(faction).Reliability : 70;
        }

        public void AdjustAggressiveness(CampaignFactionData faction, int delta)
        {
            if (faction == null || delta == 0) return;
            FactionMetrics m = GetOrCreateMetrics(faction);
            m.Aggressiveness = Mathf.Clamp(m.Aggressiveness + delta, -100, 100);
        }

        public void AdjustReliability(CampaignFactionData faction, int delta)
        {
            if (faction == null || delta == 0) return;
            FactionMetrics m = GetOrCreateMetrics(faction);
            m.Reliability = Mathf.Clamp(m.Reliability + delta, -100, 100);
        }

        public static string GetAggressivenessLabel(int score)
        {
            if (score >= 60) return "Expansionist";
            if (score >= 20) return "Aggressive";
            if (score >= -19) return "Cautious";
            if (score >= -59) return "Defensive";
            return "Passive";
        }

        public static string GetReliabilityLabel(int score, bool isPlayer)
        {
            if (score >= 60) return isPlayer ? "Steadfast" : "Loyal";
            if (score >= 20) return "Dependable";
            if (score >= -19) return "Untrustworthy";
            if (score >= -59) return "Unreliable";
            return "Treacherous";
        }

        public static Color GetReliabilityColor(int score)
        {
            if (score >= 60) return new Color(0.24f, 0.78f, 0.42f, 1f);
            if (score >= 20) return new Color(0.60f, 0.86f, 0.44f, 1f);
            if (score >= -19) return new Color(0.92f, 0.78f, 0.34f, 1f);
            if (score >= -59) return new Color(0.92f, 0.50f, 0.22f, 1f);
            return new Color(0.90f, 0.24f, 0.20f, 1f);
        }

        public static CampaignRelationTier GetRelationTier(int score)
        {
            if (score >= 60) return CampaignRelationTier.VeryFriendly;
            if (score >= 20) return CampaignRelationTier.Friendly;
            if (score >= -19) return CampaignRelationTier.Indifferent;
            if (score >= -59) return CampaignRelationTier.Unfriendly;
            return CampaignRelationTier.Hostile;
        }

        public static string GetRelationTierLabel(int score)
        {
            switch (GetRelationTier(score))
            {
                case CampaignRelationTier.VeryFriendly: return "Very Friendly";
                case CampaignRelationTier.Friendly: return "Friendly";
                case CampaignRelationTier.Indifferent: return "Indifferent";
                case CampaignRelationTier.Unfriendly: return "Unfriendly";
                default: return "Hostile";
            }
        }

        public static Color GetRelationTierColor(int score)
        {
            switch (GetRelationTier(score))
            {
                case CampaignRelationTier.VeryFriendly: return new Color(0.18f, 0.66f, 0.34f, 1f);
                case CampaignRelationTier.Friendly: return new Color(0.48f, 0.78f, 0.36f, 1f);
                case CampaignRelationTier.Indifferent: return new Color(0.88f, 0.78f, 0.34f, 1f);
                case CampaignRelationTier.Unfriendly: return new Color(0.88f, 0.50f, 0.22f, 1f);
                default: return new Color(0.84f, 0.22f, 0.18f, 1f);
            }
        }

        private FactionMetrics GetOrCreateMetrics(CampaignFactionData faction)
        {
            if (!_factionMetrics.TryGetValue(faction, out FactionMetrics metrics))
            {
                metrics = new FactionMetrics
                {
                    Aggressiveness = Mathf.Clamp(faction.DefaultAggressiveness, -100, 100),
                    Reliability = Mathf.Clamp(faction.DefaultReliability, -100, 100)
                };
                _factionMetrics[faction] = metrics;
            }
            return metrics;
        }

        public static string GetLikelihoodLabel(int score, int acceptThreshold)
        {
            int margin = score - acceptThreshold;
            if (margin >= 12) return "High";
            if (margin >= 0) return "Moderate";
            if (margin >= -15) return "Low";
            return "Very Low";
        }

        public static string GetStandingLabel(CampaignDiplomacyStanding standing)
        {
            switch (standing)
            {
                case CampaignDiplomacyStanding.War: return "At War";
                case CampaignDiplomacyStanding.NonAggression: return "Non-Aggression Pact";
                case CampaignDiplomacyStanding.DefensiveAlliance: return "Defensive Alliance";
                case CampaignDiplomacyStanding.MilitaryAlliance: return "Military Alliance";
                default: return "Neutral";
            }
        }

        /// <summary>
        /// Total War: Rome II style continuous relation gradient:
        /// Deep Red (-100) -> Orange (-35) -> Warm Yellow (0) -> Green (+60..+100).
        /// </summary>
        public static Color GetRelationMapColor(int relationScore)
        {
            float t = Mathf.Clamp(relationScore, -100, 100);
            Color deepRed = new Color(0.84f, 0.20f, 0.16f, 1f);
            Color orange = new Color(0.88f, 0.50f, 0.22f, 1f);
            Color yellow = new Color(0.88f, 0.78f, 0.36f, 1f);
            Color green = new Color(0.24f, 0.68f, 0.34f, 1f);

            if (t <= -40f)
            {
                return Color.Lerp(deepRed, orange, Mathf.InverseLerp(-100f, -40f, t));
            }
            if (t < 0f)
            {
                return Color.Lerp(orange, yellow, Mathf.InverseLerp(-40f, 0f, t));
            }
            return Color.Lerp(yellow, green, Mathf.InverseLerp(0f, 65f, t));
        }

        private void HandleTurnStarted(int _)
        {
            foreach (PairRecord rec in _pairs.Values)
            {
                if (rec.ActionModifier > 0)
                {
                    rec.ActionModifier = Mathf.Max(0, rec.ActionModifier - 1);
                }
                else if (rec.ActionModifier < 0)
                {
                    rec.ActionModifier = Mathf.Min(0, rec.ActionModifier + 1);
                }
            }

            for (int i = 0; i < _knownFactions.Count; i++)
            {
                CampaignFactionData f = _knownFactions[i];
                if (f == null) continue;

                FactionMetrics m = GetOrCreateMetrics(f);
                if (m.Reliability < 75)
                {
                    m.Reliability = Mathf.Min(75, m.Reliability + 2);
                }

                int baseline = Mathf.Clamp(f.DefaultAggressiveness, -100, 100);
                if (m.Aggressiveness > baseline) m.Aggressiveness--;
                else if (m.Aggressiveness < baseline) m.Aggressiveness++;
            }
        }

        private void ApplyThirdPartyBetrayalPenalty(CampaignFactionData betrayer, CampaignFactionData victim, int penalty)
        {
            for (int i = 0; i < _knownFactions.Count; i++)
            {
                CampaignFactionData other = _knownFactions[i];
                if (other == null || other == betrayer || other == victim) continue;

                PairRecord rec = GetOrCreatePair(betrayer, other);
                rec.ActionModifier = Mathf.Clamp(rec.ActionModifier + penalty, -100, 100);
            }
        }

        private int CountSharedWarEnemies(CampaignFactionData a, CampaignFactionData b)
        {
            int shared = 0;
            for (int i = 0; i < _knownFactions.Count; i++)
            {
                CampaignFactionData third = _knownFactions[i];
                if (third == null || third == a || third == b) continue;

                if (AreAtWar(a, third) && AreAtWar(b, third))
                {
                    shared++;
                }
            }
            return shared;
        }

        private PairRecord GetOrCreatePair(CampaignFactionData a, CampaignFactionData b)
        {
            string idA = !string.IsNullOrEmpty(a.FactionId) ? a.FactionId : a.name;
            string idB = !string.IsNullOrEmpty(b.FactionId) ? b.FactionId : b.name;
            bool aFirst = string.CompareOrdinal(idA, idB) <= 0;

            CampaignFactionData first = aFirst ? a : b;
            CampaignFactionData second = aFirst ? b : a;
            string key = aFirst ? $"{idA}::{idB}" : $"{idB}::{idA}";

            if (!_pairs.TryGetValue(key, out PairRecord rec))
            {
                rec = new PairRecord
                {
                    FactionA = first,
                    FactionB = second,
                    Standing = CampaignDiplomacyStanding.Neutral,
                    StandingChangedTurn = 1
                };
                _pairs[key] = rec;
            }

            return rec;
        }

        private void RefreshBaseCache()
        {
            _cachedBases.Clear();
            CampaignBaseNode[] all = FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null) _cachedBases.Add(all[i]);
            }
        }

        private void RefreshSquadCache()
        {
            _cachedSquads.Clear();
            CampaignGangSquad[] all = FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null) _cachedSquads.Add(all[i]);
            }
        }

        private static void AddFactor(List<CampaignRelationFactor> list, ref int total, string reason, int delta)
        {
            if (delta == 0) return;
            total += delta;
            if (list != null)
            {
                list.Add(new CampaignRelationFactor { Reason = reason, Delta = delta });
            }
        }

        public class DiplomacySnapshot
        {
            public readonly Dictionary<string, PairSnapshot> Pairs = new Dictionary<string, PairSnapshot>();
            public readonly Dictionary<CampaignFactionData, (int aggro, int rel)> Metrics = new Dictionary<CampaignFactionData, (int, int)>();
            public readonly List<CampaignDiplomacyEventEntry> EventLog = new List<CampaignDiplomacyEventEntry>();
        }

        public struct PairSnapshot
        {
            public CampaignFactionData FactionA;
            public CampaignFactionData FactionB;
            public CampaignDiplomacyStanding Standing;
            public int StandingChangedTurn;
            public int ActionModifier;
            public bool HadPreviousWar;
            public int BetrayalCount;
        }

        public DiplomacySnapshot ExportSnapshot()
        {
            EnsureInitialized();
            DiplomacySnapshot snap = new DiplomacySnapshot();
            foreach (KeyValuePair<string, PairRecord> kv in _pairs)
            {
                if (kv.Value == null) continue;
                snap.Pairs[kv.Key] = new PairSnapshot
                {
                    FactionA = kv.Value.FactionA,
                    FactionB = kv.Value.FactionB,
                    Standing = kv.Value.Standing,
                    StandingChangedTurn = kv.Value.StandingChangedTurn,
                    ActionModifier = kv.Value.ActionModifier,
                    HadPreviousWar = kv.Value.HadPreviousWar,
                    BetrayalCount = kv.Value.BetrayalCount
                };
            }

            foreach (KeyValuePair<CampaignFactionData, FactionMetrics> kv in _factionMetrics)
            {
                if (kv.Key == null || kv.Value == null) continue;
                snap.Metrics[kv.Key] = (kv.Value.Aggressiveness, kv.Value.Reliability);
            }

            snap.EventLog.AddRange(_eventLog);
            return snap;
        }

        public void RestoreSnapshot(DiplomacySnapshot snap)
        {
            if (snap == null) return;
            EnsureInitialized();
            _pairs.Clear();
            foreach (KeyValuePair<string, PairSnapshot> kv in snap.Pairs)
            {
                _pairs[kv.Key] = new PairRecord
                {
                    FactionA = kv.Value.FactionA,
                    FactionB = kv.Value.FactionB,
                    Standing = kv.Value.Standing,
                    StandingChangedTurn = kv.Value.StandingChangedTurn,
                    ActionModifier = kv.Value.ActionModifier,
                    HadPreviousWar = kv.Value.HadPreviousWar,
                    BetrayalCount = kv.Value.BetrayalCount
                };
            }

            _factionMetrics.Clear();
            foreach (KeyValuePair<CampaignFactionData, (int aggro, int rel)> kv in snap.Metrics)
            {
                if (kv.Key == null) continue;
                _factionMetrics[kv.Key] = new FactionMetrics
                {
                    Aggressiveness = kv.Value.aggro,
                    Reliability = kv.Value.rel
                };
            }

            _eventLog.Clear();
            _eventLog.AddRange(snap.EventLog);
            _initialized = true;
            OnDiplomacyChanged?.Invoke();
        }
    }
}

