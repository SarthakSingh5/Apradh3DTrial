using System;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Coordinates marching a player squad to:
    /// - a non-friendly base/squad (pre-battle raid/clash prompt)
    /// - a friendly base/squad (automatic merge into its 20-card tray on arrival)
    /// - AI defense prompts during Rival turns.
    /// </summary>
    public class CampaignBaseRaidController : MonoBehaviour
    {
        private enum PendingOrderKind
        {
            None,
            HostileBaseRaid,
            HostileSquadClash,
            FriendlyBaseMerge,
            FriendlySquadMerge
        }

        [SerializeField] private CampaignBaseSelector selector;
        [SerializeField] private CampaignBaseRecruitmentController recruitmentController;
        [SerializeField] private CampaignFactionRoster factionRoster;
        [SerializeField] private CampaignDiplomacyManager diplomacyManager;
        [SerializeField] private CampaignTurnManager turnManager;

        [Header("Battle Scene AI Profiles (Optional Auto-Loaded in Editor)")]
        [SerializeField] private AiConfig closedAttackerAi;
        [SerializeField] private AiConfig closedDefenderAi;
        [SerializeField] private AiConfig openStreetAi;

        private CampaignGangSquad _pendingAttacker;
        private CampaignSquadMovement _pendingMovement;
        private CampaignBaseNode _pendingTargetBase;
        private CampaignGangSquad _pendingTargetSquad;
        private PendingOrderKind _pendingOrderKind;
        private bool _isPromptOpen;

        public CampaignGangSquad ActiveAttacker { get; private set; }
        public CampaignBaseNode ActiveTargetBase { get; private set; }
        public CampaignGangSquad ActiveTargetSquad { get; private set; }
        public bool IsAIDefenseMode { get; private set; }
        public bool IsShowingResult { get; private set; }
        public bool IsRaidPromptOpen => _isPromptOpen;

        public event Action<CampaignGangSquad, CampaignBaseNode> OnRaidPromptOpened;
        public event Action<CampaignGangSquad, CampaignGangSquad> OnSquadClashPromptOpened;
        public event Action<CampaignGangSquad, CampaignBaseNode, CampaignGangSquad> OnAIDefensePromptOpened;
        public event Action<CampaignBattleResult, bool, string, string> OnBattleResolved;
        public event Action OnRaidPromptClosed;

        private void Awake()
        {
            if (selector == null)
            {
                selector = FindFirstObjectByType<CampaignBaseSelector>();
            }

            if (recruitmentController == null)
            {
                recruitmentController = FindFirstObjectByType<CampaignBaseRecruitmentController>();
            }

            if (factionRoster == null)
            {
                factionRoster = FindFirstObjectByType<CampaignFactionRoster>();
            }

            if (turnManager == null)
            {
                turnManager = FindFirstObjectByType<CampaignTurnManager>();
            }

            if (diplomacyManager == null)
            {
                diplomacyManager = CampaignDiplomacyManager.EnsureInstance();
            }
        }

        private System.Collections.IEnumerator Start()
        {
            if (!CampaignBattleBridge.HasPendingReturn)
            {
                yield break;
            }

            yield return null;
            CampaignBattleBridge.TryRestoreAndResolve(
                this,
                turnManager,
                factionRoster,
                diplomacyManager,
                recruitmentController);
        }

        private void OnDisable()
        {
            ClearPendingOrder();
        }

        public bool CanInitiateOrMarchToRaid(CampaignGangSquad attacker, CampaignBaseNode targetBase)
        {
            if (attacker == null || targetBase == null || !attacker.CanPlayerControl)
            {
                return false;
            }

            if (targetBase.OwnerFaction == attacker.OwnerFaction)
            {
                return false;
            }

            CampaignSquadMovement movement = attacker.GetComponent<CampaignSquadMovement>();
            return movement != null && (movement.IsWithinAttackRange(targetBase) || attacker.RemainingMovementRange > 0.05f);
        }

        public bool CanInitiateOrMarchToSquadClash(CampaignGangSquad attacker, CampaignGangSquad targetSquad)
        {
            if (attacker == null || targetSquad == null || attacker == targetSquad || !attacker.CanPlayerControl)
            {
                return false;
            }

            if (targetSquad.OwnerFaction == attacker.OwnerFaction)
            {
                return false;
            }

            CampaignSquadMovement movement = attacker.GetComponent<CampaignSquadMovement>();
            return movement != null && (movement.IsWithinClashRange(targetSquad) || attacker.RemainingMovementRange > 0.05f);
        }

        public bool CanInitiateOrMarchToMergeBase(CampaignGangSquad movingSquad, CampaignBaseNode targetBase)
        {
            if (movingSquad == null || targetBase == null || !movingSquad.CanPlayerControl || targetBase.OwnerFaction != movingSquad.OwnerFaction)
            {
                return false;
            }

            if (targetBase.Garrison.RemainingCapacity <= 0)
            {
                return false;
            }

            CampaignSquadMovement movement = movingSquad.GetComponent<CampaignSquadMovement>();
            return movement != null && (movement.IsWithinAttackRange(targetBase) || movingSquad.RemainingMovementRange > 0.05f);
        }

        public bool CanInitiateOrMarchToMergeSquad(CampaignGangSquad movingSquad, CampaignGangSquad targetSquad)
        {
            if (movingSquad == null || targetSquad == null || movingSquad == targetSquad || !movingSquad.CanPlayerControl || !targetSquad.CanPlayerControl)
            {
                return false;
            }

            if (targetSquad.UnitRoster.RemainingCapacity <= 0)
            {
                return false;
            }

            CampaignSquadMovement movement = movingSquad.GetComponent<CampaignSquadMovement>();
            return movement != null && (movement.IsWithinClashRange(targetSquad) || movingSquad.RemainingMovementRange > 0.05f);
        }

        public bool RequestBaseRaid(CampaignGangSquad attacker, CampaignBaseNode targetBase)
        {
            if (IsRaidPromptOpen || !CanInitiateOrMarchToRaid(attacker, targetBase))
            {
                return false;
            }

            CampaignSquadMovement movement = attacker.GetComponent<CampaignSquadMovement>();
            return TryBeginEngagement(
                attacker,
                movement,
                targetBase,
                null,
                PendingOrderKind.HostileBaseRaid,
                movement.IsWithinAttackRange(targetBase),
                movement.GetBaseApproachPoint(targetBase));
        }

        public bool RequestSquadClash(CampaignGangSquad attacker, CampaignGangSquad targetSquad)
        {
            if (IsRaidPromptOpen || !CanInitiateOrMarchToSquadClash(attacker, targetSquad))
            {
                return false;
            }

            CampaignSquadMovement movement = attacker.GetComponent<CampaignSquadMovement>();
            return TryBeginEngagement(
                attacker,
                movement,
                null,
                targetSquad,
                PendingOrderKind.HostileSquadClash,
                movement.IsWithinClashRange(targetSquad),
                movement.GetSquadApproachPoint(targetSquad));
        }

        public bool RequestMergeIntoBase(CampaignGangSquad movingSquad, CampaignBaseNode targetBase)
        {
            if (IsRaidPromptOpen || !CanInitiateOrMarchToMergeBase(movingSquad, targetBase))
            {
                return false;
            }

            CampaignSquadMovement movement = movingSquad.GetComponent<CampaignSquadMovement>();
            return TryBeginEngagement(
                movingSquad,
                movement,
                targetBase,
                null,
                PendingOrderKind.FriendlyBaseMerge,
                movement.IsWithinAttackRange(targetBase),
                movement.GetBaseApproachPoint(targetBase));
        }

        public bool RequestMergeIntoSquad(CampaignGangSquad movingSquad, CampaignGangSquad targetSquad)
        {
            if (IsRaidPromptOpen || !CanInitiateOrMarchToMergeSquad(movingSquad, targetSquad))
            {
                return false;
            }

            CampaignSquadMovement movement = movingSquad.GetComponent<CampaignSquadMovement>();
            return TryBeginEngagement(
                movingSquad,
                movement,
                null,
                targetSquad,
                PendingOrderKind.FriendlySquadMerge,
                movement.IsWithinClashRange(targetSquad),
                movement.GetSquadApproachPoint(targetSquad));
        }

        public void TriggerAIDefensePrompt(CampaignGangSquad aiAttacker, CampaignBaseNode playerBase, CampaignGangSquad playerSquad)
        {
            if (IsRaidPromptOpen || aiAttacker == null || (playerBase == null && playerSquad == null))
            {
                return;
            }

            ClearPendingOrder();
            _isPromptOpen = true;
            IsShowingResult = false;
            IsAIDefenseMode = true;
            ActiveAttacker = aiAttacker;
            ActiveTargetBase = playerBase;
            ActiveTargetSquad = playerSquad;
            OnAIDefensePromptOpened?.Invoke(aiAttacker, playerBase, playerSquad);
        }

        public void ConfirmCapture()
        {
            if (IsShowingResult)
            {
                DismissBattleResult();
                return;
            }

            if (NeedsWarDeclaration)
            {
                ConfirmDeclareWarAndRefresh();
                return;
            }

            AutoResolve();
        }

        public bool NeedsWarDeclaration
        {
            get
            {
                if (!_isPromptOpen || IsShowingResult || IsAIDefenseMode || ActiveAttacker == null)
                {
                    return false;
                }

                CampaignFactionData attackerFaction = ActiveAttacker.OwnerFaction;
                CampaignFactionData defenderFaction = ActiveTargetBase != null
                    ? ActiveTargetBase.OwnerFaction
                    : (ActiveTargetSquad != null ? ActiveTargetSquad.OwnerFaction : null);

                if (attackerFaction == null || defenderFaction == null || attackerFaction == defenderFaction)
                {
                    return false;
                }

                if (diplomacyManager == null) diplomacyManager = CampaignDiplomacyManager.EnsureInstance();
                return diplomacyManager != null && !diplomacyManager.AreAtWar(attackerFaction, defenderFaction);
            }
        }

        public void ConfirmDeclareWarAndRefresh()
        {
            if (!NeedsWarDeclaration)
            {
                return;
            }

            CampaignFactionData attackerFaction = ActiveAttacker.OwnerFaction;
            CampaignFactionData defenderFaction = ActiveTargetBase != null
                ? ActiveTargetBase.OwnerFaction
                : (ActiveTargetSquad != null ? ActiveTargetSquad.OwnerFaction : null);

            if (diplomacyManager == null) diplomacyManager = CampaignDiplomacyManager.EnsureInstance();
            if (diplomacyManager != null && attackerFaction != null && defenderFaction != null)
            {
                int currentTurn = turnManager != null ? turnManager.CurrentTurn : 1;
                diplomacyManager.DeclareWar(attackerFaction, defenderFaction, currentTurn);
            }

            if (ActiveTargetBase != null)
            {
                OnRaidPromptOpened?.Invoke(ActiveAttacker, ActiveTargetBase);
            }
            else if (ActiveTargetSquad != null)
            {
                OnSquadClashPromptOpened?.Invoke(ActiveAttacker, ActiveTargetSquad);
            }
        }

        public bool CanFightInBattleScene
        {
            get
            {
                if (!_isPromptOpen || IsShowingResult || ActiveAttacker == null)
                {
                    return false;
                }

                CampaignUnitRoster defenderRoster = ActiveTargetBase != null
                    ? ActiveTargetBase.Garrison
                    : (ActiveTargetSquad != null ? ActiveTargetSquad.UnitRoster : null);

                return ActiveAttacker.UnitRoster.TotalUnitCount > 0 &&
                       defenderRoster != null &&
                       defenderRoster.TotalUnitCount > 0;
            }
        }

        public void FightBattle()
        {
            if (!CanFightInBattleScene)
            {
                AutoResolve();
                return;
            }

            CampaignFactionData attackerFaction = ActiveAttacker.OwnerFaction;
            CampaignFactionData defenderFaction = ActiveTargetBase != null
                ? ActiveTargetBase.OwnerFaction
                : (ActiveTargetSquad != null ? ActiveTargetSquad.OwnerFaction : null);

            if (!IsAIDefenseMode && attackerFaction != null && defenderFaction != null && attackerFaction != defenderFaction)
            {
                if (diplomacyManager == null) diplomacyManager = CampaignDiplomacyManager.EnsureInstance();
                if (diplomacyManager != null && !diplomacyManager.AreAtWar(attackerFaction, defenderFaction))
                {
                    int currentTurn = turnManager != null ? turnManager.CurrentTurn : 1;
                    diplomacyManager.DeclareWar(attackerFaction, defenderFaction, currentTurn);
                }
            }

            if (!CampaignBattleBridge.LaunchBattle(
                ActiveAttacker,
                ActiveTargetBase,
                ActiveTargetSquad,
                IsAIDefenseMode,
                turnManager,
                factionRoster,
                diplomacyManager,
                closedAttackerAi,
                closedDefenderAi,
                openStreetAi))
            {
                AutoResolve();
            }
        }

        public void NotifyExternalBattleResolved(CampaignBattleResult result, bool playerWon, string attackerLabel, string defenderLabel)
        {
            _isPromptOpen = true;
            IsShowingResult = true;
            ActiveAttacker = null;
            ActiveTargetBase = null;
            ActiveTargetSquad = null;
            OnBattleResolved?.Invoke(result, playerWon, attackerLabel, defenderLabel);
        }

        public void AutoResolve()
        {
            if (!_isPromptOpen || IsShowingResult || ActiveAttacker == null)
            {
                CloseRaidPrompt();
                return;
            }

            CampaignUnitRoster defenderRoster = ActiveTargetBase != null
                ? ActiveTargetBase.Garrison
                : (ActiveTargetSquad != null ? ActiveTargetSquad.UnitRoster : null);

            CampaignFactionData attackerFaction = ActiveAttacker.OwnerFaction;
            CampaignFactionData defenderFaction = ActiveTargetBase != null
                ? ActiveTargetBase.OwnerFaction
                : (ActiveTargetSquad != null ? ActiveTargetSquad.OwnerFaction : null);

            if (!IsAIDefenseMode && attackerFaction != null && defenderFaction != null && attackerFaction != defenderFaction)
            {
                if (diplomacyManager == null) diplomacyManager = CampaignDiplomacyManager.EnsureInstance();
                if (diplomacyManager != null && !diplomacyManager.AreAtWar(attackerFaction, defenderFaction))
                {
                    int currentTurn = turnManager != null ? turnManager.CurrentTurn : 1;
                    diplomacyManager.DeclareWar(attackerFaction, defenderFaction, currentTurn);
                }
            }

            string attackerLabel = ActiveAttacker.SquadName;
            string defenderLabel = ActiveTargetBase != null
                ? ActiveTargetBase.BaseName
                : (ActiveTargetSquad != null ? ActiveTargetSquad.SquadName : "Defender");

            bool playerIsAttacker = !IsAIDefenseMode;
            CampaignBattleResult result = CampaignCombatResolver.ResolveAutoCombat(ActiveAttacker.UnitRoster, defenderRoster);
            bool playerWon = playerIsAttacker ? result.AttackerWon : !result.AttackerWon;

            if (ActiveTargetBase != null)
            {
                if (result.AttackerWon)
                {
                    ActiveTargetBase.Garrison.Clear();
                    ActiveTargetBase.SetOwnerFaction(ActiveAttacker.OwnerFaction);
                    ActiveTargetBase.NotifyGarrisonChanged();
                    RefreshOrRemoveSquad(ActiveAttacker);
                }
                else
                {
                    RemoveSquad(ActiveAttacker);
                    ActiveTargetBase.NotifyGarrisonChanged();
                }
            }
            else if (ActiveTargetSquad != null)
            {
                if (result.AttackerWon)
                {
                    RemoveSquad(ActiveTargetSquad);
                    RefreshOrRemoveSquad(ActiveAttacker);
                }
                else
                {
                    RemoveSquad(ActiveAttacker);
                    RefreshOrRemoveSquad(ActiveTargetSquad);
                }
            }

            IsShowingResult = true;
            OnBattleResolved?.Invoke(result, playerWon, attackerLabel, defenderLabel);
        }

        public void DismissBattleResult()
        {
            CloseRaidPrompt();
        }

        public void CancelRaid()
        {
            if (IsShowingResult)
            {
                CloseRaidPrompt();
                return;
            }

            if (IsAIDefenseMode)
            {
                if (ActiveTargetBase != null && ActiveAttacker != null)
                {
                    ActiveTargetBase.Garrison.Clear();
                    ActiveTargetBase.SetOwnerFaction(ActiveAttacker.OwnerFaction);
                    ActiveTargetBase.NotifyGarrisonChanged();
                }
                else if (ActiveTargetSquad != null)
                {
                    RemoveSquad(ActiveTargetSquad);
                }
            }

            CloseRaidPrompt();
        }

        private void RefreshOrRemoveSquad(CampaignGangSquad squad)
        {
            if (squad == null)
            {
                return;
            }

            if (squad.UnitRoster.TotalUnitCount <= 0)
            {
                RemoveSquad(squad);
                return;
            }

            squad.NotifyRosterChanged();
        }

        private void RemoveSquad(CampaignGangSquad squad)
        {
            if (squad == null)
            {
                return;
            }

            if (selector != null && selector.SelectedSquad == squad)
            {
                selector.SelectSquad(null);
            }

            Destroy(squad.gameObject);
        }

        private bool TryBeginEngagement(
            CampaignGangSquad attacker,
            CampaignSquadMovement movement,
            CampaignBaseNode targetBase,
            CampaignGangSquad targetSquad,
            PendingOrderKind orderKind,
            bool isAlreadyInRange,
            Vector3 approachPoint)
        {
            if (movement == null)
            {
                return false;
            }

            ClearPendingOrder();

            if (isAlreadyInRange)
            {
                movement.StopMovement();
                ExecuteArrival(attacker, movement, targetBase, targetSquad, orderKind);
                return true;
            }

            movement.MoveTo(approachPoint);
            if (!movement.IsMoving)
            {
                return false;
            }

            _pendingAttacker = attacker;
            _pendingMovement = movement;
            _pendingTargetBase = targetBase;
            _pendingTargetSquad = targetSquad;
            _pendingOrderKind = orderKind;

            _pendingMovement.OnArrivedAtDestination += HandlePendingSquadArrived;
            _pendingMovement.OnMoveStarted += HandlePendingOrderInterrupted;
            _pendingMovement.OnMovementCancelled += HandlePendingOrderInterrupted;
            return true;
        }

        private void HandlePendingSquadArrived()
        {
            CampaignGangSquad attacker = _pendingAttacker;
            CampaignSquadMovement movement = _pendingMovement;
            CampaignBaseNode targetBase = _pendingTargetBase;
            CampaignGangSquad targetSquad = _pendingTargetSquad;
            PendingOrderKind kind = _pendingOrderKind;

            ClearPendingOrder();
            ExecuteArrival(attacker, movement, targetBase, targetSquad, kind);
        }

        private void ExecuteArrival(
            CampaignGangSquad attacker,
            CampaignSquadMovement movement,
            CampaignBaseNode targetBase,
            CampaignGangSquad targetSquad,
            PendingOrderKind kind)
        {
            if (attacker == null || movement == null)
            {
                return;
            }

            switch (kind)
            {
                case PendingOrderKind.HostileBaseRaid:
                    if (targetBase != null && targetBase.OwnerFaction != attacker.OwnerFaction && movement.IsWithinAttackRange(targetBase))
                    {
                        OpenPrompt(attacker, targetBase, null);
                    }
                    break;

                case PendingOrderKind.HostileSquadClash:
                    if (targetSquad != null && targetSquad.OwnerFaction != attacker.OwnerFaction && movement.IsWithinClashRange(targetSquad))
                    {
                        OpenPrompt(attacker, null, targetSquad);
                    }
                    break;

                case PendingOrderKind.FriendlyBaseMerge:
                    if (targetBase != null && targetBase.OwnerFaction == attacker.OwnerFaction && movement.IsWithinAttackRange(targetBase) && recruitmentController != null)
                    {
                        recruitmentController.MergeSquadIntoBase(attacker, targetBase, selector);
                    }
                    break;

                case PendingOrderKind.FriendlySquadMerge:
                    if (targetSquad != null && targetSquad.OwnerFaction == attacker.OwnerFaction && movement.IsWithinClashRange(targetSquad) && recruitmentController != null)
                    {
                        recruitmentController.MergeSquadIntoSquad(attacker, targetSquad, selector);
                    }
                    break;
            }
        }

        private void HandlePendingOrderInterrupted()
        {
            ClearPendingOrder();
        }

        private void OpenPrompt(CampaignGangSquad attacker, CampaignBaseNode targetBase, CampaignGangSquad targetSquad)
        {
            _isPromptOpen = true;
            IsShowingResult = false;
            IsAIDefenseMode = false;
            ActiveAttacker = attacker;
            ActiveTargetBase = targetBase;
            ActiveTargetSquad = targetSquad;

            if (targetBase != null)
            {
                OnRaidPromptOpened?.Invoke(attacker, targetBase);
            }
            else if (targetSquad != null)
            {
                OnSquadClashPromptOpened?.Invoke(attacker, targetSquad);
            }
        }

        private void CloseRaidPrompt()
        {
            _isPromptOpen = false;
            IsShowingResult = false;
            IsAIDefenseMode = false;
            ActiveAttacker = null;
            ActiveTargetBase = null;
            ActiveTargetSquad = null;
            OnRaidPromptClosed?.Invoke();
        }

        private void ClearPendingOrder()
        {
            if (_pendingMovement != null)
            {
                _pendingMovement.OnArrivedAtDestination -= HandlePendingSquadArrived;
                _pendingMovement.OnMoveStarted -= HandlePendingOrderInterrupted;
                _pendingMovement.OnMovementCancelled -= HandlePendingOrderInterrupted;
            }

            _pendingAttacker = null;
            _pendingMovement = null;
            _pendingTargetBase = null;
            _pendingTargetSquad = null;
            _pendingOrderKind = PendingOrderKind.None;
        }
    }
}
