using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apradh.Campaign
{
    /// <summary>
    /// Bridges the Campaign Map with modular Battle scenes (NgoScene for ClosedRaid, OpenBattleScene for OpenStreet).
    /// Snapshots campaign state before loading the battle scene, restores it on return, and applies exact casualties.
    /// </summary>
    public static class CampaignBattleBridge
    {
        public const string ClosedRaidSceneName = "NgoScene";
        public const string OpenBattleSceneName = "OpenBattleScene";

        private class BaseSnapshot
        {
            public string BaseName;
            public string DistrictName;
            public CampaignFactionData OwnerFaction;
            public List<CampaignRosterUnit> Units;
        }

        private class SquadSnapshot
        {
            public string SquadName;
            public CampaignFactionData OwnerFaction;
            public Vector3 Position;
            public float RemainingMovement;
            public List<CampaignRosterUnit> Units;
        }

        private class CampaignSnapshot
        {
            public int SavedTurn;
            public bool WasAIDefense;
            public List<CampaignFactionRoster.FactionState> FactionStates;
            public int HiredCounter;
            public CampaignDiplomacyManager.DiplomacySnapshot Diplomacy;
            public List<BaseSnapshot> Bases = new List<BaseSnapshot>();
            public List<SquadSnapshot> Squads = new List<SquadSnapshot>();

            public int AttackerSquadIndex = -1;
            public int DefenderBaseIndex = -1;
            public int DefenderSquadIndex = -1;
            public string AttackerLabel;
            public string DefenderLabel;
            public int AttackerInitialCount;
            public int DefenderInitialCount;
        }

        private static CampaignSnapshot _pendingSnapshot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetBridge()
        {
            _pendingSnapshot = null;
        }

        public static bool HasPendingReturn => _pendingSnapshot != null && BattleSession.LastResult != null;

        public static bool LaunchBattle(
            CampaignGangSquad attacker,
            CampaignBaseNode targetBase,
            CampaignGangSquad targetSquad,
            bool isAIDefenseMode,
            CampaignTurnManager turnManager,
            CampaignFactionRoster factionRoster,
            CampaignDiplomacyManager diplomacyManager,
            AiConfig closedAttackerAi = null,
            AiConfig closedDefenderAi = null,
            AiConfig openStreetAi = null)
        {
            if (attacker == null || (targetBase == null && targetSquad == null))
            {
                return false;
            }

            CampaignUnitRoster defenderRoster = targetBase != null ? targetBase.Garrison : targetSquad.UnitRoster;
            if (attacker.UnitRoster.TotalUnitCount <= 0 || defenderRoster == null || defenderRoster.TotalUnitCount <= 0)
            {
                return false;
            }

            bool isClosedRaid = targetBase != null;
            string targetScene = isClosedRaid ? ClosedRaidSceneName : OpenBattleSceneName;

#if UNITY_EDITOR
            if (closedAttackerAi == null)
                closedAttackerAi = UnityEditor.AssetDatabase.LoadAssetAtPath<AiConfig>("Assets/Fight/BattleProfilesSO/Profile_ClosedAttacker.asset");
            if (closedDefenderAi == null)
                closedDefenderAi = UnityEditor.AssetDatabase.LoadAssetAtPath<AiConfig>("Assets/Fight/BattleProfilesSO/Profile_ClosedDefender.asset");
            if (openStreetAi == null)
                openStreetAi = UnityEditor.AssetDatabase.LoadAssetAtPath<AiConfig>("Assets/Fight/BattleProfilesSO/Profile_OpenStreet.asset");
#endif

            // 1. Build BattleLaunchData for ModularSpawner
            BattleLaunchData launch = new BattleLaunchData
            {
                battleType = isClosedRaid ? BattleType.ClosedRaid : BattleType.OpenStreet,
                playerTeam = isAIDefenseMode ? Team.TeamBeta : Team.TeamAlpha,
                teamAlpha = new TeamBattleSpec
                {
                    team = Team.TeamAlpha,
                    aiProfile = isClosedRaid ? closedAttackerAi : openStreetAi,
                    generalCard = null,
                    cards = BuildBattleCards(attacker.UnitRoster)
                },
                teamBeta = new TeamBattleSpec
                {
                    team = Team.TeamBeta,
                    aiProfile = isClosedRaid ? closedDefenderAi : openStreetAi,
                    generalCard = null,
                    cards = BuildBattleCards(defenderRoster)
                }
            };

            if (launch.teamAlpha.cards.Count == 0 || launch.teamBeta.cards.Count == 0)
            {
                Debug.LogError("[CampaignBattleBridge] Cannot launch battle: one side has no mapped GangsterCard units.");
                return false;
            }

            // 2. Snapshot full campaign state
            CampaignSnapshot snap = new CampaignSnapshot
            {
                SavedTurn = turnManager != null ? turnManager.CurrentTurn : 1,
                WasAIDefense = isAIDefenseMode,
                AttackerLabel = attacker.SquadName,
                DefenderLabel = targetBase != null ? targetBase.BaseName : targetSquad.SquadName,
                AttackerInitialCount = attacker.UnitRoster.TotalUnitCount,
                DefenderInitialCount = defenderRoster.TotalUnitCount
            };

            if (factionRoster != null)
            {
                factionRoster.ExportSnapshot(out snap.FactionStates, out snap.HiredCounter);
            }

            if (diplomacyManager != null)
            {
                snap.Diplomacy = diplomacyManager.ExportSnapshot();
            }

            CampaignBaseNode[] allBases = UnityEngine.Object.FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            for (int i = 0; i < allBases.Length; i++)
            {
                CampaignBaseNode b = allBases[i];
                if (b == null) continue;
                if (b == targetBase) snap.DefenderBaseIndex = snap.Bases.Count;
                snap.Bases.Add(new BaseSnapshot
                {
                    BaseName = b.BaseName,
                    DistrictName = b.DistrictName,
                    OwnerFaction = b.OwnerFaction,
                    Units = b.Garrison.CloneUnits()
                });
            }

            CampaignGangSquad[] allSquads = UnityEngine.Object.FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            for (int i = 0; i < allSquads.Length; i++)
            {
                CampaignGangSquad sq = allSquads[i];
                if (sq == null) continue;
                if (sq == attacker) snap.AttackerSquadIndex = snap.Squads.Count;
                if (sq == targetSquad) snap.DefenderSquadIndex = snap.Squads.Count;
                snap.Squads.Add(new SquadSnapshot
                {
                    SquadName = sq.SquadName,
                    OwnerFaction = sq.OwnerFaction,
                    Position = sq.transform.position,
                    RemainingMovement = sq.RemainingMovementRange,
                    Units = sq.UnitRoster.CloneUnits()
                });
            }

            _pendingSnapshot = snap;
            BattleSession.LastResult = null;
            BattleSession.PendingBattle = launch;

            SceneManager.LoadScene(targetScene);
            return true;
        }

        public static bool TryRestoreAndResolve(
            CampaignBaseRaidController raidController,
            CampaignTurnManager turnManager,
            CampaignFactionRoster factionRoster,
            CampaignDiplomacyManager diplomacyManager,
            CampaignBaseRecruitmentController recruitmentController)
        {
            if (_pendingSnapshot == null || BattleSession.LastResult == null)
            {
                return false;
            }

            CampaignSnapshot snap = _pendingSnapshot;
            BattleResultData battleRes = BattleSession.LastResult;
            _pendingSnapshot = null;
            BattleSession.LastResult = null;

            // 1. Restore Factions & Diplomacy
            if (factionRoster != null)
            {
                factionRoster.RestoreSnapshot(snap.FactionStates, snap.HiredCounter);
            }
            if (diplomacyManager != null && snap.Diplomacy != null)
            {
                diplomacyManager.RestoreSnapshot(snap.Diplomacy);
            }

            // 2. Restore Bases
            CampaignBaseNode[] sceneBases = UnityEngine.Object.FindObjectsByType<CampaignBaseNode>(FindObjectsSortMode.None);
            CampaignBaseNode resolvedTargetBase = null;
            for (int i = 0; i < snap.Bases.Count; i++)
            {
                BaseSnapshot bs = snap.Bases[i];
                CampaignBaseNode match = FindBaseByName(sceneBases, bs.BaseName, bs.DistrictName);
                if (match == null) continue;

                match.SetOwnerFaction(bs.OwnerFaction);
                match.Garrison.RestoreUnits(bs.Units);
                match.NotifyGarrisonChanged();
                if (i == snap.DefenderBaseIndex) resolvedTargetBase = match;
            }

            // 3. Restore Squads
            CampaignGangSquad[] existingSquads = UnityEngine.Object.FindObjectsByType<CampaignGangSquad>(FindObjectsSortMode.None);
            List<CampaignGangSquad> restoredSquads = new List<CampaignGangSquad>(snap.Squads.Count);
            CampaignGangSquad prefab = recruitmentController != null ? recruitmentController.SquadPrefab : null;
            Transform parent = recruitmentController != null ? recruitmentController.SquadsContainer : null;
            if (prefab == null && existingSquads.Length > 0) prefab = existingSquads[0];

            for (int i = 0; i < snap.Squads.Count; i++)
            {
                SquadSnapshot ss = snap.Squads[i];
                CampaignGangSquad sq = i < existingSquads.Length ? existingSquads[i] : null;
                if (sq == null && prefab != null)
                {
                    sq = UnityEngine.Object.Instantiate(prefab, ss.Position, Quaternion.identity, parent);
                }
                if (sq == null) continue;

                sq.transform.position = ss.Position;
                sq.SetSquadName(ss.SquadName);
                sq.SetOwnerFaction(ss.OwnerFaction);
                sq.UnitRoster.RestoreUnits(ss.Units);
                sq.RecalculateMovementBudget(false);
                sq.SetRemainingMovementRange(ss.RemainingMovement);
                restoredSquads.Add(sq);
            }

            // Destroy any extra initial scene squads beyond snapshot count
            for (int i = snap.Squads.Count; i < existingSquads.Length; i++)
            {
                if (existingSquads[i] != null)
                {
                    UnityEngine.Object.Destroy(existingSquads[i].gameObject);
                }
            }

            CampaignGangSquad attackerSquad = snap.AttackerSquadIndex >= 0 && snap.AttackerSquadIndex < restoredSquads.Count
                ? restoredSquads[snap.AttackerSquadIndex]
                : null;
            CampaignGangSquad defenderSquad = snap.DefenderSquadIndex >= 0 && snap.DefenderSquadIndex < restoredSquads.Count
                ? restoredSquads[snap.DefenderSquadIndex]
                : null;

            // 4. Apply Casualties & Victory/Defeat
            bool attackerWon = battleRes.winningTeam == Team.TeamAlpha;
            if (attackerSquad != null)
            {
                ApplyCasualtiesToRoster(attackerSquad.UnitRoster, battleRes.alphaCasualties, !attackerWon);
            }

            if (resolvedTargetBase != null)
            {
                ApplyCasualtiesToRoster(resolvedTargetBase.Garrison, battleRes.betaCasualties, attackerWon);
                if (attackerWon)
                {
                    resolvedTargetBase.Garrison.Clear();
                    if (attackerSquad != null)
                    {
                        resolvedTargetBase.SetOwnerFaction(attackerSquad.OwnerFaction);
                    }
                }
                resolvedTargetBase.NotifyGarrisonChanged();
            }
            else if (defenderSquad != null)
            {
                ApplyCasualtiesToRoster(defenderSquad.UnitRoster, battleRes.betaCasualties, attackerWon);
            }

            if (attackerSquad != null)
            {
                if (!attackerWon || attackerSquad.UnitRoster.TotalUnitCount <= 0)
                {
                    UnityEngine.Object.Destroy(attackerSquad.gameObject);
                }
                else
                {
                    attackerSquad.RecalculateMovementBudget(true);
                }
            }

            if (defenderSquad != null)
            {
                if (attackerWon || defenderSquad.UnitRoster.TotalUnitCount <= 0)
                {
                    UnityEngine.Object.Destroy(defenderSquad.gameObject);
                }
                else
                {
                    defenderSquad.RecalculateMovementBudget(true);
                }
            }

            // 5. Restore Turn (or finish AI Turn if this was an AI defense battle)
            if (turnManager != null)
            {
                if (snap.WasAIDefense)
                {
                    turnManager.AdvanceTurnAfterRestoredBattle();
                }
                else
                {
                    turnManager.RestoreTurnNumber(snap.SavedTurn);
                }
            }

            int attackerSurvivors = attackerWon ? Mathf.Max(0, battleRes.alphaSurvivors.Count) : 0;
            int defenderSurvivors = !attackerWon ? Mathf.Max(0, battleRes.betaSurvivors.Count) : 0;
            CampaignBattleResult summary = new CampaignBattleResult
            {
                AttackerWon = attackerWon,
                IsWalkInCapture = false,
                AttackerInitialUnits = snap.AttackerInitialCount,
                AttackerLosses = Mathf.Max(0, snap.AttackerInitialCount - attackerSurvivors),
                AttackerSurvivors = attackerSurvivors,
                DefenderInitialUnits = snap.DefenderInitialCount,
                DefenderLosses = Mathf.Max(0, snap.DefenderInitialCount - defenderSurvivors),
                DefenderSurvivors = defenderSurvivors
            };

            if (raidController != null)
            {
                raidController.NotifyExternalBattleResolved(summary, battleRes.playerWon, snap.AttackerLabel, snap.DefenderLabel);
            }

            return true;
        }

        private static List<GangsterCard> BuildBattleCards(CampaignUnitRoster roster)
        {
            List<GangsterCard> cards = new List<GangsterCard>();
            if (roster == null) return cards;

            GangsterCard fallbackCard = null;
            IReadOnlyList<CampaignRosterUnit> units = roster.Units;
            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit u = units[i];
                if (u == null || !u.IsValid || u.isGeneral) continue;
                GangsterCard card = ResolveCardForUnit(u.unitType);
                if (card != null)
                {
                    cards.Add(card);
                    if (fallbackCard == null) fallbackCard = card;
                }
            }

            // Add a fighter card for any General in the squad/garrison
            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit u = units[i];
                if (u == null || !u.IsValid || !u.isGeneral) continue;
                GangsterCard genCard = fallbackCard != null ? fallbackCard : LoadFallbackCard("ak47");
                if (genCard != null) cards.Add(genCard);
            }

            return cards;
        }

        private static void ApplyCasualtiesToRoster(CampaignUnitRoster roster, List<GangsterCard> casualties, bool wipedOut)
        {
            if (roster == null) return;
            if (wipedOut)
            {
                roster.Clear();
                return;
            }

            if (casualties == null || casualties.Count == 0) return;

            for (int c = 0; c < casualties.Count; c++)
            {
                GangsterCard deadCard = casualties[c];
                string victimId = FindMatchingUnitInstanceId(roster, deadCard);
                if (!string.IsNullOrEmpty(victimId))
                {
                    roster.RemoveUnitByInstanceId(victimId);
                }
            }
        }

        private static string FindMatchingUnitInstanceId(CampaignUnitRoster roster, GangsterCard card)
        {
            IReadOnlyList<CampaignRosterUnit> units = roster.Units;
            string fallbackNonGeneral = null;
            string fallbackAny = null;

            for (int i = 0; i < units.Count; i++)
            {
                CampaignRosterUnit u = units[i];
                if (u == null || !u.IsValid) continue;
                if (fallbackAny == null) fallbackAny = u.instanceId;

                if (!u.isGeneral)
                {
                    if (fallbackNonGeneral == null) fallbackNonGeneral = u.instanceId;
                    if (card != null && ResolveCardForUnit(u.unitType) == card)
                    {
                        return u.instanceId;
                    }
                }
            }

            return fallbackNonGeneral ?? fallbackAny;
        }

        private static GangsterCard ResolveCardForUnit(CampaignUnitTypeData unitType)
        {
            if (unitType != null && unitType.BattleCard != null)
            {
                return unitType.BattleCard;
            }

            string id = unitType != null ? unitType.UnitId : string.Empty;
            return LoadFallbackCard(id);
        }

        private static GangsterCard LoadFallbackCard(string unitId)
        {
#if UNITY_EDITOR
            string idLower = (unitId ?? string.Empty).ToLowerInvariant();
            if (idLower.Contains("pistol") || idLower.Contains("handgun"))
                return UnityEditor.AssetDatabase.LoadAssetAtPath<GangsterCard>("Assets/Fight/CardSO/pistolcard.asset");
            if (idLower.Contains("skorpion") || idLower.Contains("smg"))
                return UnityEditor.AssetDatabase.LoadAssetAtPath<GangsterCard>("Assets/Fight/CardSO/skorpioncard.asset");
            if (idLower.Contains("m4") || idLower.Contains("shotgun"))
                return UnityEditor.AssetDatabase.LoadAssetAtPath<GangsterCard>("Assets/Fight/CardSO/m4card.asset");
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GangsterCard>("Assets/Fight/CardSO/ak47card.asset");
#else
            return null;
#endif
        }

        private static CampaignBaseNode FindBaseByName(CampaignBaseNode[] bases, string baseName, string districtName)
        {
            for (int i = 0; i < bases.Length; i++)
            {
                CampaignBaseNode b = bases[i];
                if (b == null) continue;
                if (b.BaseName == baseName && b.DistrictName == districtName) return b;
            }
            for (int i = 0; i < bases.Length; i++)
            {
                if (bases[i] != null && bases[i].BaseName == baseName) return bases[i];
            }
            return null;
        }
    }
}

