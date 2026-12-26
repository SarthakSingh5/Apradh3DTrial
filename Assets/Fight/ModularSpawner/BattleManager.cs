using System;
using System.Collections;
using UnityEngine;

public enum BattleState
{
    Active,
    AwaitingTakeover,
    Victory,
    Defeat
}

public class BattleManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BattleMapSpawner spawner;

    [Header("Rewarded Ad Takeover Rules")]
    [Tooltip("Set to -1 for unlimited takeovers while AI teammates remain alive.")]
    public int maxAdTakeoversPerBattle = 1;
    [Tooltip("Short delay after death so the player sees the ragdoll fall before the battle pauses.")]
    public float takeoverPromptDelay = 1.2f;
    [Tooltip("Freezes battle time while the player decides to Take Over (or watches a Rewarded Ad).")]
    public bool pauseBattleOnTakeoverPrompt = true;

    public BattleState State { get; private set; } = BattleState.Active;
    public int AdTakeoversUsed { get; private set; }
    public bool IsBattlePaused { get; private set; }

    public event Action<int> OnTakeoverPromptAvailable;
    public event Action OnSpectateAutoStarted;
    public event Action<BattleResultData> OnBattleEnded;

    private Coroutine takeoverDelayCoroutine;

    private void Awake()
    {
        if (spawner == null)
        {
            spawner = FindFirstObjectByType<BattleMapSpawner>();
        }
    }

    private void OnEnable()
    {
        if (spawner == null) return;
        spawner.OnBattleSpawned += HandleBattleSpawned;
        spawner.OnPlayerDied += HandlePlayerDied;
        spawner.OnTeamEliminated += HandleTeamEliminated;
    }

    private void OnDisable()
    {
        SetBattlePaused(false);
        StopTakeoverDelayCoroutine();

        if (spawner == null) return;
        spawner.OnBattleSpawned -= HandleBattleSpawned;
        spawner.OnPlayerDied -= HandlePlayerDied;
        spawner.OnTeamEliminated -= HandleTeamEliminated;
    }

    private void OnDestroy()
    {
        SetBattlePaused(false);
    }

    private void HandleBattleSpawned(BattleLaunchData data)
    {
        StopTakeoverDelayCoroutine();
        SetBattlePaused(false);
        State = BattleState.Active;
        AdTakeoversUsed = 0;
    }

    private void HandlePlayerDied(GangsterCard deadCard, int aliveAiTeammates)
    {
        if (State == BattleState.Victory || State == BattleState.Defeat) return;

        bool canTakeOver = aliveAiTeammates > 0
            && (maxAdTakeoversPerBattle < 0 || AdTakeoversUsed < maxAdTakeoversPerBattle);

        if (canTakeOver)
        {
            State = BattleState.AwaitingTakeover;
            StopTakeoverDelayCoroutine();
            takeoverDelayCoroutine = StartCoroutine(ShowTakeoverPromptAfterRagdollDelay());
        }
        else if (aliveAiTeammates > 0)
        {
            Debug.Log("[BattleManager] Player died and takeover cap reached. Switching to Spectate Mode.");
            OnSpectateAutoStarted?.Invoke();
        }
    }

    private IEnumerator ShowTakeoverPromptAfterRagdollDelay()
    {
        if (takeoverPromptDelay > 0f)
        {
            yield return new WaitForSeconds(takeoverPromptDelay);
        }

        takeoverDelayCoroutine = null;

        // Abort if the battle already ended during the death delay
        if (State != BattleState.AwaitingTakeover || spawner == null) yield break;

        int aliveNow = spawner.GetAliveAiTeammateCount();
        if (aliveNow <= 0)
        {
            State = BattleState.Active;
            yield break;
        }

        if (pauseBattleOnTakeoverPrompt)
        {
            SetBattlePaused(true);
        }

        Debug.Log($"[BattleManager] Battle paused. {aliveNow} AI teammate(s) alive for Rewarded Ad Takeover.");
        OnTakeoverPromptAvailable?.Invoke(aliveNow);
    }

    // Call this from your Rewarded Ad 'OnRewardGranted' callback later
    [ContextMenu("Test Ad Takeover")]
    public bool ConfirmAdTakeover()
    {
        if (spawner == null) return false;
        if (State == BattleState.Victory || State == BattleState.Defeat) return false;
        if (maxAdTakeoversPerBattle >= 0 && AdTakeoversUsed >= maxAdTakeoversPerBattle) return false;

        StopTakeoverDelayCoroutine();
        SetBattlePaused(false);

        if (spawner.TryTakeOverRandomTeammate())
        {
            AdTakeoversUsed++;
            State = BattleState.Active;
            Debug.Log($"[BattleManager] Ad Takeover succeeded! ({AdTakeoversUsed}/{(maxAdTakeoversPerBattle < 0 ? "∞" : maxAdTakeoversPerBattle.ToString())})");
            return true;
        }

        return false;
    }

    public void DeclineAdTakeover()
    {
        StopTakeoverDelayCoroutine();
        SetBattlePaused(false);

        if (State == BattleState.AwaitingTakeover)
        {
            State = BattleState.Active;
        }
    }

    private void HandleTeamEliminated(Team eliminatedTeam)
    {
        if (State == BattleState.Victory || State == BattleState.Defeat) return;

        StopTakeoverDelayCoroutine();
        SetBattlePaused(false);

        Team winningTeam = eliminatedTeam == Team.TeamAlpha ? Team.TeamBeta : Team.TeamAlpha;
        bool playerWon = winningTeam == spawner.PlayerTeam;
        State = playerWon ? BattleState.Victory : BattleState.Defeat;

        BattleResultData result = new BattleResultData
        {
            battleType = spawner.CurrentLaunchData != null ? spawner.CurrentLaunchData.battleType : spawner.defaultBattleType,
            playerTeam = spawner.PlayerTeam,
            winningTeam = winningTeam,
            playerWon = playerWon,
            playerSurvived = spawner.ActivePlayerNpc != null && spawner.ActivePlayerNpc.Alive,
            adTakeoversUsed = AdTakeoversUsed,
            alphaSurvivors = spawner.GetSurvivingCards(Team.TeamAlpha),
            alphaCasualties = spawner.GetCasualtyCards(Team.TeamAlpha),
            betaSurvivors = spawner.GetSurvivingCards(Team.TeamBeta),
            betaCasualties = spawner.GetCasualtyCards(Team.TeamBeta)
        };

        BattleSession.LastResult = result;

        Debug.Log($"[BattleManager] {(playerWon ? "VICTORY" : "DEFEAT")}! Winner: {winningTeam} | Alpha Survivors: {result.alphaSurvivors.Count} (Dead: {result.alphaCasualties.Count}) | Beta Survivors: {result.betaSurvivors.Count} (Dead: {result.betaCasualties.Count})");
        OnBattleEnded?.Invoke(result);
    }

    private void SetBattlePaused(bool paused)
    {
        if (IsBattlePaused == paused) return;
        IsBattlePaused = paused;
        Time.timeScale = paused ? 0f : 1f;
    }

    private void StopTakeoverDelayCoroutine()
    {
        if (takeoverDelayCoroutine != null)
        {
            StopCoroutine(takeoverDelayCoroutine);
            takeoverDelayCoroutine = null;
        }
    }
}