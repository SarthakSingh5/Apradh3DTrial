using System;
using System.Collections.Generic;
using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Holds each faction's treasury cash, per-turn base income, and roster of created Generals.
    /// Hiring a Normal General places a General Unit Card directly into the target Base's 20-card tray.
    /// </summary>
    public class CampaignFactionRoster : MonoBehaviour
    {
        [Serializable]
        public class FactionState
        {
            public CampaignFactionData faction;
            public int cash = 1000;
            public List<CampaignGeneral> generals = new List<CampaignGeneral>();
        }

        private static readonly string[] NormalGeneralNames =
        {
            "Vikram Singh",
            "Raju Tiwari",
            "Salim Khan",
            "Bablu Yadav",
            "Imran Qureshi",
            "Rakesh Dubey",
            "Tariq Mirza",
            "Sonu Verma"
        };

        private static readonly int[] NormalGeneralPowers = { 10, 16, 12, 20, 14, 18, 9, 15 };
        private static readonly float[] NormalGeneralMoves = { 24f, 22f, 27f, 24f, 26f, 23f, 28f, 25f };

        [Header("Economy Settings")]
        [SerializeField] private int incomePerOwnedBase = 300;
        [SerializeField] private int hireNormalGeneralCost = 300;

        [Header("Faction States")]
        [SerializeField] private List<FactionState> factionStates = new List<FactionState>();

        private int _hiredCounter;

        public int IncomePerOwnedBase => incomePerOwnedBase;
        public int HireNormalGeneralCost => hireNormalGeneralCost;

        public event Action OnRosterChanged;

        public CampaignFactionData GetPlayerFaction()
        {
            for (int i = 0; i < factionStates.Count; i++)
            {
                FactionState state = factionStates[i];
                if (state != null && state.faction != null && state.faction.IsPlayerControlled)
                {
                    return state.faction;
                }
            }

            return null;
        }

        public bool HasFactionState(CampaignFactionData faction)
        {
            return FindState(faction) != null;
        }

        public int GetCash(CampaignFactionData faction)
        {
            FactionState state = FindState(faction);
            return state != null ? state.cash : 0;
        }

        public int GetIncomePerTurn(CampaignFactionData faction)
        {
            if (faction == null)
            {
                return 0;
            }

            int ownedCount = 0;
            CampaignBaseNode[] bases = FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            for (int i = 0; i < bases.Length; i++)
            {
                if (bases[i] != null && bases[i].OwnerFaction == faction)
                {
                    ownedCount++;
                }
            }

            return ownedCount * incomePerOwnedBase;
        }

        public bool CanAfford(CampaignFactionData faction, int amount)
        {
            return GetCash(faction) >= amount;
        }

        public bool TrySpendCash(CampaignFactionData faction, int amount)
        {
            FactionState state = FindState(faction);
            if (state == null || amount < 0 || state.cash < amount)
            {
                return false;
            }

            state.cash -= amount;
            OnRosterChanged?.Invoke();
            return true;
        }

        public void AddCash(CampaignFactionData faction, int amount)
        {
            FactionState state = FindState(faction);
            if (state == null || amount <= 0)
            {
                return;
            }

            state.cash += amount;
            OnRosterChanged?.Invoke();
        }

        public void CollectTurnIncome()
        {
            CampaignBaseNode[] bases = FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);

            for (int i = 0; i < factionStates.Count; i++)
            {
                FactionState state = factionStates[i];
                if (state == null || state.faction == null)
                {
                    continue;
                }

                int ownedCount = 0;
                for (int b = 0; b < bases.Length; b++)
                {
                    if (bases[b] != null && bases[b].OwnerFaction == state.faction)
                    {
                        ownedCount++;
                    }
                }

                state.cash += ownedCount * incomePerOwnedBase;
            }

            OnRosterChanged?.Invoke();
        }

        public bool CanHireNormalGeneralAtBase(CampaignBaseNode targetBase)
        {
            return CanHireNormalGeneralInternal(targetBase, true);
        }

        public bool CanHireNormalGeneralForFaction(CampaignBaseNode targetBase)
        {
            return CanHireNormalGeneralInternal(targetBase, false);
        }

        public bool HireNormalGeneralIntoBase(CampaignBaseNode targetBase, out CampaignGeneral hiredGeneral)
        {
            return HireNormalGeneralInternal(targetBase, true, out hiredGeneral);
        }

        public bool HireNormalGeneralForFaction(CampaignBaseNode targetBase, out CampaignGeneral hiredGeneral)
        {
            return HireNormalGeneralInternal(targetBase, false, out hiredGeneral);
        }

        private bool CanHireNormalGeneralInternal(CampaignBaseNode targetBase, bool requirePlayerOwned)
        {
            if (targetBase == null || targetBase.OwnerFaction == null)
            {
                return false;
            }

            if (requirePlayerOwned && !targetBase.IsPlayerOwned)
            {
                return false;
            }

            return targetBase.Garrison.HasCapacity(1) && CanAfford(targetBase.OwnerFaction, hireNormalGeneralCost);
        }

        private bool HireNormalGeneralInternal(CampaignBaseNode targetBase, bool requirePlayerOwned, out CampaignGeneral hiredGeneral)
        {
            hiredGeneral = null;
            if (!CanHireNormalGeneralInternal(targetBase, requirePlayerOwned))
            {
                return false;
            }

            FactionState state = FindState(targetBase.OwnerFaction);
            if (state == null || !TrySpendCash(targetBase.OwnerFaction, hireNormalGeneralCost))
            {
                return false;
            }

            int nameIdx = _hiredCounter % NormalGeneralNames.Length;
            int suffix = (_hiredCounter / NormalGeneralNames.Length) + 1;
            string finalName = suffix > 1 ? $"{NormalGeneralNames[nameIdx]} {suffix}" : NormalGeneralNames[nameIdx];
            int power = NormalGeneralPowers[nameIdx];
            float movePts = NormalGeneralMoves[nameIdx];
            _hiredCounter++;

            string id = $"{targetBase.OwnerFaction.FactionId}_gen_{state.generals.Count + 1}_{_hiredCounter}";
            hiredGeneral = new CampaignGeneral(id, finalName, false, power, movePts, targetBase.OwnerFaction);
            state.generals.Add(hiredGeneral);

            targetBase.Garrison.TryAddGeneralUnit(hiredGeneral);
            targetBase.NotifyGarrisonChanged();
            OnRosterChanged?.Invoke();
            return true;
        }

        public void ExportSnapshot(out List<FactionState> outStates, out int outHiredCounter)
        {
            outHiredCounter = _hiredCounter;
            outStates = new List<FactionState>(factionStates.Count);
            for (int i = 0; i < factionStates.Count; i++)
            {
                FactionState src = factionStates[i];
                if (src == null) continue;
                FactionState dst = new FactionState
                {
                    faction = src.faction,
                    cash = src.cash,
                    generals = new List<CampaignGeneral>(src.generals)
                };
                outStates.Add(dst);
            }
        }

        public void RestoreSnapshot(List<FactionState> savedStates, int savedHiredCounter)
        {
            _hiredCounter = savedHiredCounter;
            if (savedStates != null)
            {
                factionStates.Clear();
                for (int i = 0; i < savedStates.Count; i++)
                {
                    FactionState src = savedStates[i];
                    if (src == null) continue;
                    factionStates.Add(new FactionState
                    {
                        faction = src.faction,
                        cash = src.cash,
                        generals = new List<CampaignGeneral>(src.generals)
                    });
                }
            }
            OnRosterChanged?.Invoke();
        }

        private FactionState FindState(CampaignFactionData faction)
        {
            if (faction == null)
            {
                return null;
            }

            for (int i = 0; i < factionStates.Count; i++)
            {
                if (factionStates[i] != null && factionStates[i].faction == faction)
                {
                    return factionStates[i];
                }
            }

            return null;
        }
    }
}
