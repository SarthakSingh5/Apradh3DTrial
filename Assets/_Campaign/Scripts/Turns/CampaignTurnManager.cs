using System;
using System.Collections;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Manages the campaign turn counter and turn-transition lifecycle (AI turns and squad movement refills).
    /// </summary>
    public class CampaignTurnManager : MonoBehaviour
    {
        [SerializeField] private int startingTurn = 1;
        [SerializeField] private CampaignAIController aiController;
        [SerializeField] private CampaignFactionRoster factionRoster;

        public int CurrentTurn { get; private set; }
        public bool IsProcessingTurn { get; private set; }

        public event Action<int> OnTurnEnded;
        public event Action OnAITurnStarted;
        public event Action<int> OnTurnStarted;

        private void Awake()
        {
            CurrentTurn = Mathf.Max(1, startingTurn);
            if (aiController == null)
            {
                aiController = FindFirstObjectByType<CampaignAIController>();
            }

            if (factionRoster == null)
            {
                factionRoster = FindFirstObjectByType<CampaignFactionRoster>();
            }
        }

        private void Start()
        {
            OnTurnStarted?.Invoke(CurrentTurn);
        }

        public void EndTurn()
        {
            if (IsProcessingTurn)
            {
                return;
            }

            StartCoroutine(ProcessEndTurnCoroutine());
        }

        private IEnumerator ProcessEndTurnCoroutine()
        {
            IsProcessingTurn = true;
            StopAllSquadMovements();

            int endedTurn = CurrentTurn;
            OnTurnEnded?.Invoke(endedTurn);

            if (aiController != null)
            {
                OnAITurnStarted?.Invoke();
                yield return StartCoroutine(aiController.ExecuteAITurnsCoroutine());
            }

            CurrentTurn++;
            if (factionRoster != null)
            {
                factionRoster.CollectTurnIncome();
            }
            RefreshAllUnitsAndSquadsForNewTurn();

            IsProcessingTurn = false;
            OnTurnStarted?.Invoke(CurrentTurn);
        }

        private static void StopAllSquadMovements()
        {
            CampaignGangSquad[] squads = FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            for (int i = 0; i < squads.Length; i++)
            {
                if (squads[i] == null) continue;
                CampaignSquadMovement movement = squads[i].GetComponent<CampaignSquadMovement>();
                if (movement != null)
                {
                    movement.StopMovement();
                }
            }
        }

        private static void RefreshAllUnitsAndSquadsForNewTurn()
        {
            CampaignBaseNode[] bases = FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            for (int i = 0; i < bases.Length; i++)
            {
                if (bases[i] != null)
                {
                    bases[i].Garrison.ResetAllMovement();
                }
            }

            CampaignGangSquad[] squads = FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            for (int i = 0; i < squads.Length; i++)
            {
                CampaignGangSquad squad = squads[i];
                if (squad == null)
                {
                    continue;
                }

                CampaignSquadMovement movement = squad.GetComponent<CampaignSquadMovement>();
                if (movement != null)
                {
                    movement.StopMovement();
                }

                squad.ResetMovement();
            }
        }

        public void RestoreTurnNumber(int turn)
        {
            CurrentTurn = Mathf.Max(1, turn);
            OnTurnStarted?.Invoke(CurrentTurn);
        }

        public void AdvanceTurnAfterRestoredBattle()
        {
            CurrentTurn++;
            if (factionRoster != null)
            {
                factionRoster.CollectTurnIncome();
            }
            RefreshAllUnitsAndSquadsForNewTurn();
            IsProcessingTurn = false;
            OnTurnStarted?.Invoke(CurrentTurn);
        }

        private void OnValidate()
        {
            startingTurn = Mathf.Max(1, startingTurn);
        }
    }
}

