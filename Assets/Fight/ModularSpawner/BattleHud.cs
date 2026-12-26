using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class BattleHud : MonoBehaviour
{
    [Header("Core References (Auto-Found If Empty)")]
    [SerializeField] private BattleMapSpawner spawner;
    [SerializeField] private BattleManager battleManager;

    [Header("Existing Crosshair (Optional — Auto-Finds 'Image' On Canvas)")]
    [SerializeField] private GameObject crosshairObject;

    [Header("Campaign Return (Filled Once Campaign Scene Is In Build Profiles)")]
    [Tooltip("Exact scene name of your Campaign Map. Leave empty while testing standalone maps.")]
    public string campaignSceneName = "";

    [Header("Spectate Camera Settings")]
    [SerializeField] private Vector3 spectateTargetOffset = new Vector3(0f, 1.35f, 0f);
    [SerializeField] private float spectatePitchAngle = 12f;
    [SerializeField] private float spectateFollowSmooth = 10f;
    [SerializeField] private float spectateCameraDistance = 3.8f;

    [Header("Controls")]
    [SerializeField] private bool unlockCursorOnPopups = true;

    private Font uiFont;

    // Top Alive Counter
    private Text aliveCounterText;

    // Bottom-Left Active Unit / Spectated Ally HP
    private GameObject hpPanel;
    private Text playerNameText;
    private Image hpFillImage;
    private Text hpValueText;

    // Takeover Popup (Rewarded Ad Hook)
    private GameObject takeoverPanel;
    private Text takeoverSubText;

    // Spectate Bar (< PREV | Name | NEXT >)
    private GameObject spectateBar;
    private Text spectateNameText;

    // End Screen (Victory / Defeat)
    private GameObject endPanel;
    private Text endTitleText;
    private Text endStatsText;
    private Button returnCampaignButton;

    // Spectate State
    private bool isSpectating;
    private int spectateIndex;
    private Npc currentSpectateTarget;
    private readonly List<Npc> spectateCandidates = new List<Npc>(16);
    private Transform cameraTarget;
    private CinemachineCamera cmCamera;
    private CinemachineThirdPersonFollow cmFollow;
    private Coroutine autoSpectateCoroutine;

    private void Awake()
    {
        if (spawner == null) spawner = FindFirstObjectByType<BattleMapSpawner>();
        if (battleManager == null) battleManager = FindFirstObjectByType<BattleManager>();

        EnsureCanvasAndEventSystem();
        SetupCrosshair();
        BuildRuntimeHud();
    }

    private void OnEnable()
    {
        if (spawner != null)
        {
            spawner.OnBattleSpawned += HandleBattleSpawned;
            spawner.OnPlayerSpawned += HandlePlayerSpawned;
            spawner.OnTeamAliveCountChanged += HandleAliveCountChanged;
        }

        if (battleManager != null)
        {
            battleManager.OnTakeoverPromptAvailable += HandleTakeoverPrompt;
            battleManager.OnSpectateAutoStarted += HandleSpectateAutoStarted;
            battleManager.OnBattleEnded += HandleBattleEnded;
        }
    }

    private void OnDisable()
    {
        if (spawner != null)
        {
            spawner.OnBattleSpawned -= HandleBattleSpawned;
            spawner.OnPlayerSpawned -= HandlePlayerSpawned;
            spawner.OnTeamAliveCountChanged -= HandleAliveCountChanged;
        }

        if (battleManager != null)
        {
            battleManager.OnTakeoverPromptAvailable -= HandleTakeoverPrompt;
            battleManager.OnSpectateAutoStarted -= HandleSpectateAutoStarted;
            battleManager.OnBattleEnded -= HandleBattleEnded;
        }
    }

    private void Update()
    {
        UpdateActiveHealthBar();
    }

    private void LateUpdate()
    {
        if (!isSpectating) return;
        UpdateSpectateCamera();
    }

    #region Event Handlers

    private void HandleBattleSpawned(BattleLaunchData data)
    {
        StopSpectating();
        SetPopupState(showTakeover: false, showEnd: false);
        RefreshAliveCounts();
    }

    private void HandlePlayerSpawned(Npc playerNpc, GangsterCard card)
    {
        StopSpectating();
        SetPopupState(showTakeover: false, showEnd: false);

        if (playerNameText != null)
        {
            playerNameText.text = (card != null && !string.IsNullOrEmpty(card.gangsterName))
                ? card.gangsterName.ToUpperInvariant()
                : "PLAYER";
        }

        if (hpPanel != null) hpPanel.SetActive(true);
        UpdateActiveHealthBar();
    }

    private void HandleAliveCountChanged(Team team, int remaining)
    {
        RefreshAliveCounts();
    }

    private void HandleTakeoverPrompt(int aliveTeammates)
    {
        if (takeoverSubText != null)
        {
            takeoverSubText.text = $"Battle paused — {aliveTeammates} teammate{(aliveTeammates == 1 ? "" : "s")} still fighting.\nWatch ad to take over a random ally?";
        }

        SetPopupState(showTakeover: true, showEnd: false);
    }

    private void HandleSpectateAutoStarted()
    {
        if (autoSpectateCoroutine != null) StopCoroutine(autoSpectateCoroutine);
        autoSpectateCoroutine = StartCoroutine(BeginSpectateAfterDelay(1.5f));
    }

    private void HandleBattleEnded(BattleResultData result)
    {
        StopSpectating();

        bool playerIsAlpha = result.playerTeam == Team.TeamAlpha;
        int allySurvived = playerIsAlpha ? result.alphaSurvivors.Count : result.betaSurvivors.Count;
        int allyLost = playerIsAlpha ? result.alphaCasualties.Count : result.betaCasualties.Count;
        int enemySurvived = playerIsAlpha ? result.betaSurvivors.Count : result.alphaSurvivors.Count;
        int enemyLost = playerIsAlpha ? result.betaCasualties.Count : result.alphaCasualties.Count;

        if (endTitleText != null)
        {
            endTitleText.text = result.playerWon ? "VICTORY" : "DEFEAT";
            endTitleText.color = result.playerWon
                ? new Color(0.28f, 0.92f, 0.42f, 1f)
                : new Color(0.95f, 0.28f, 0.28f, 1f);
        }

        if (endStatsText != null)
        {
            endStatsText.text =
                $"Mode: {result.battleType}\n" +
                $"Allies: {allySurvived} Survived  |  {allyLost} Lost\n" +
                $"Enemies: {enemySurvived} Remaining  |  {enemyLost} Eliminated";
        }

        if (returnCampaignButton != null)
        {
            bool hasCampaignScene = !string.IsNullOrEmpty(campaignSceneName);
            returnCampaignButton.gameObject.SetActive(hasCampaignScene);
        }

        SetPopupState(showTakeover: false, showEnd: true);
    }

    #endregion

    #region Spectate System

    private IEnumerator BeginSpectateAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        autoSpectateCoroutine = null;

        if (battleManager != null && (battleManager.State == BattleState.Victory || battleManager.State == BattleState.Defeat))
            yield break;

        StartSpectating();
    }

    private void StartSpectating()
    {
        if (spawner == null) return;

        spawner.GetAliveTeammates(spectateCandidates);
        if (spectateCandidates.Count == 0) return;

        // Release dead PlayerController so it stops pinning ThirdPersonCameraTarget to the corpse
        spawner.ActivePlayerController?.ReleaseControlForTakeover();

        CacheCameraReferences();
        if (cmFollow != null)
        {
            cmFollow.ShoulderOffset = Vector3.zero;
            cmFollow.CameraDistance = spectateCameraDistance;
            cmFollow.VerticalArmLength = 0.5f;
        }

        isSpectating = true;
        spectateIndex = 0;

        if (spectateBar != null) spectateBar.SetActive(true);
        if (crosshairObject != null) crosshairObject.SetActive(false);

        if (unlockCursorOnPopups)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        SelectSpectateTarget(spectateCandidates[0], warpCamera: true);
    }

    private void StopSpectating()
    {
        if (autoSpectateCoroutine != null)
        {
            StopCoroutine(autoSpectateCoroutine);
            autoSpectateCoroutine = null;
        }

        isSpectating = false;
        currentSpectateTarget = null;
        if (spectateBar != null) spectateBar.SetActive(false);
    }

    private void CycleSpectateTarget(int step)
    {
        if (!isSpectating || spawner == null) return;

        spawner.GetAliveTeammates(spectateCandidates);
        if (spectateCandidates.Count == 0)
        {
            StopSpectating();
            return;
        }

        int currentIdx = spectateCandidates.IndexOf(currentSpectateTarget);
        if (currentIdx < 0)
        {
            spectateIndex = 0;
        }
        else
        {
            spectateIndex = (currentIdx + step + spectateCandidates.Count) % spectateCandidates.Count;
        }

        SelectSpectateTarget(spectateCandidates[spectateIndex], warpCamera: true);
    }

    private void SelectSpectateTarget(Npc target, bool warpCamera)
    {
        currentSpectateTarget = target;
        if (target == null) return;

        GangsterCard card = spawner != null ? spawner.GetCardForUnit(target) : null;
        string displayName = (card != null && !string.IsNullOrEmpty(card.gangsterName))
            ? card.gangsterName.ToUpperInvariant()
            : target.name.ToUpperInvariant();

        if (spectateNameText != null) spectateNameText.text = $"SPECTATING:  {displayName}";
        if (playerNameText != null) playerNameText.text = displayName;

        CacheCameraReferences();
        if (cameraTarget == null) return;

        Vector3 oldPos = cameraTarget.position;
        Vector3 newPos = target.transform.position + spectateTargetOffset;
        Quaternion rot = Quaternion.Euler(spectatePitchAngle, target.transform.eulerAngles.y, 0f);

        cameraTarget.position = newPos;
        cameraTarget.rotation = rot;

        if (warpCamera && cmCamera != null)
        {
            if (cmCamera.Follow == null) cmCamera.Follow = cameraTarget;
            cmCamera.OnTargetObjectWarped(cameraTarget, newPos - oldPos);
        }
    }

    private void UpdateSpectateCamera()
    {
        if (spawner == null) return;

        // If watched ally died or was destroyed, automatically hop to next surviving teammate
        if (currentSpectateTarget == null || !currentSpectateTarget.Alive)
        {
            spawner.GetAliveTeammates(spectateCandidates);
            if (spectateCandidates.Count == 0)
            {
                StopSpectating();
                return;
            }

            spectateIndex = Mathf.Clamp(spectateIndex, 0, spectateCandidates.Count - 1);
            SelectSpectateTarget(spectateCandidates[spectateIndex], warpCamera: true);
            return;
        }

        CacheCameraReferences();
        if (cameraTarget == null) return;

        Vector3 desiredPos = currentSpectateTarget.transform.position + spectateTargetOffset;
        Quaternion desiredRot = Quaternion.Euler(spectatePitchAngle, currentSpectateTarget.transform.eulerAngles.y, 0f);

        float t = spectateFollowSmooth * Time.deltaTime;
        cameraTarget.position = Vector3.Lerp(cameraTarget.position, desiredPos, t);
        cameraTarget.rotation = Quaternion.Slerp(cameraTarget.rotation, desiredRot, t * 0.5f);
    }

    private void CacheCameraReferences()
    {
        if (cameraTarget == null)
        {
            ThirdPersonCameraTarget t = FindFirstObjectByType<ThirdPersonCameraTarget>();
            if (t != null) cameraTarget = t.transform;
        }

        if (cmFollow == null) cmFollow = FindFirstObjectByType<CinemachineThirdPersonFollow>();
        if (cmCamera == null)
        {
            cmCamera = cmFollow != null
                ? cmFollow.GetComponent<CinemachineCamera>()
                : FindFirstObjectByType<CinemachineCamera>();
        }
    }

    #endregion

    #region Button Actions

    private void OnClickTakeOver()
    {
        if (battleManager != null && battleManager.ConfirmAdTakeover())
        {
            StopSpectating();
            SetPopupState(showTakeover: false, showEnd: false);
        }
    }

    private void OnClickSpectate()
    {
        battleManager?.DeclineAdTakeover();
        SetPopupState(showTakeover: false, showEnd: false);
        StartSpectating();
    }

    private void OnClickReplay()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void OnClickReturnToCampaign()
    {
        Time.timeScale = 1f;

        if (!string.IsNullOrEmpty(campaignSceneName))
        {
            SceneManager.LoadScene(campaignSceneName);
        }
        else
        {
            Debug.Log("[BattleHud] campaignSceneName is empty. Assign your Campaign scene name once added to Build Profiles.");
        }
    }

    #endregion

    #region HUD Updates & State

    private void RefreshAliveCounts()
    {
        if (spawner == null || aliveCounterText == null) return;

        Team allyTeam = spawner.PlayerTeam;
        Team enemyTeam = allyTeam == Team.TeamAlpha ? Team.TeamBeta : Team.TeamAlpha;

        int allies = spawner.GetAliveCount(allyTeam);
        int enemies = spawner.GetAliveCount(enemyTeam);

        aliveCounterText.text = $"ALLIES  {allies}    |    ENEMIES  {enemies}";
    }

    private void UpdateActiveHealthBar()
    {
        if (hpFillImage == null || hpValueText == null || spawner == null) return;

        Npc tracked = isSpectating ? currentSpectateTarget : spawner.ActivePlayerNpc;
        if (tracked == null || tracked.health == null)
        {
            hpFillImage.fillAmount = 0f;
            hpValueText.text = "DEAD";
            return;
        }

        float maxHp = Mathf.Max(1f, tracked.health.MaxPoints);
        float hp = Mathf.Clamp(tracked.health.Points, 0f, maxHp);

        hpFillImage.fillAmount = hp / maxHp;
        hpFillImage.color = (hp / maxHp) > 0.35f
            ? new Color(0.22f, 0.85f, 0.38f, 1f)
            : new Color(0.95f, 0.25f, 0.22f, 1f);

        hpValueText.text = tracked.Alive
            ? $"HP  {Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(maxHp)}"
            : "DEAD";
    }

    private void SetPopupState(bool showTakeover, bool showEnd)
    {
        if (takeoverPanel != null) takeoverPanel.SetActive(showTakeover);
        if (endPanel != null) endPanel.SetActive(showEnd);

        bool anyPopup = showTakeover || showEnd;

        if (crosshairObject != null)
        {
            crosshairObject.SetActive(!anyPopup && !isSpectating);
        }

        if (spawner != null && spawner.ActivePlayerController != null)
        {
            spawner.ActivePlayerController.SetInputEnabled(!anyPopup);
        }

        if (unlockCursorOnPopups && (anyPopup || isSpectating))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    #endregion

    #region Auto-Setup & Runtime UI Builder

    private void EnsureCanvasAndEventSystem()
    {
        if (GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private void SetupCrosshair()
    {
        if (crosshairObject == null)
        {
            Transform found = transform.Find("Image");
            if (found != null) crosshairObject = found.gameObject;
        }

        if (crosshairObject != null && crosshairObject.TryGetComponent(out Graphic g))
        {
            g.raycastTarget = false;
        }
    }

    private void BuildRuntimeHud()
    {
        // 1. Top-Center Alive Counter Bar
        RectTransform topBar = CreatePanel("TopAliveBar", transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -18f), new Vector2(400f, 44f), new Color(0f, 0f, 0f, 0.65f));
        aliveCounterText = CreateText("AliveText", topBar, "ALLIES  0    |    ENEMIES  0", 20, TextAnchor.MiddleCenter, Color.white);
        StretchFill(aliveCounterText.rectTransform);

        // 2. Bottom-Left Player / Spectated Ally HP Panel
        RectTransform hpRect = CreatePanel("PlayerHpPanel", transform,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(24f, 24f), new Vector2(260f, 62f), new Color(0f, 0f, 0f, 0.65f));
        hpPanel = hpRect.gameObject;

        playerNameText = CreateText("NameText", hpRect, "PLAYER", 15, TextAnchor.MiddleLeft, new Color(0.9f, 0.9f, 0.9f, 1f));
        PlaceRect(playerNameText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -4f), new Vector2(-20f, 22f));

        RectTransform barBg = CreatePanel("HpBarBg", hpRect,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 10f), new Vector2(-20f, 22f), new Color(0.2f, 0.2f, 0.2f, 0.9f));

        GameObject fillObj = new GameObject("HpFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(barBg, false);
        hpFillImage = fillObj.GetComponent<Image>();
        hpFillImage.color = new Color(0.22f, 0.85f, 0.38f, 1f);
        hpFillImage.type = Image.Type.Filled;
        hpFillImage.fillMethod = Image.FillMethod.Horizontal;
        hpFillImage.fillAmount = 1f;
        hpFillImage.raycastTarget = false;
        StretchFill(hpFillImage.rectTransform);

        hpValueText = CreateText("HpValue", barBg, "HP  100 / 100", 13, TextAnchor.MiddleCenter, Color.white);
        StretchFill(hpValueText.rectTransform);

        // 3. Bottom-Center Spectate Controls (< PREV | SPECTATING: NAME | NEXT >)
        RectTransform specRect = CreatePanel("SpectateBar", transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 24f), new Vector2(460f, 52f), new Color(0.06f, 0.06f, 0.08f, 0.85f));
        spectateBar = specRect.gameObject;

        CreateButton("PrevAllyBtn", specRect, "< PREV",
            new Vector2(-175f, 0f), new Vector2(90f, 36f), new Color(0.26f, 0.26f, 0.32f, 1f), () => CycleSpectateTarget(-1));

        spectateNameText = CreateText("SpectateName", specRect, "SPECTATING", 15, TextAnchor.MiddleCenter, Color.white);
        PlaceRect(spectateNameText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(240f, 40f));

        CreateButton("NextAllyBtn", specRect, "NEXT >",
            new Vector2(175f, 0f), new Vector2(90f, 36f), new Color(0.26f, 0.26f, 0.32f, 1f), () => CycleSpectateTarget(1));

        spectateBar.SetActive(false);

        // 4. Center Takeover Popup (Rewarded Ad Hook)
        RectTransform takeRect = CreatePanel("TakeoverPopup", transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(440f, 240f), new Color(0.06f, 0.06f, 0.08f, 0.92f));
        takeoverPanel = takeRect.gameObject;

        Text takeTitle = CreateText("TakeTitle", takeRect, "YOU ARE DOWN", 28, TextAnchor.MiddleCenter, new Color(0.95f, 0.3f, 0.25f, 1f));
        PlaceRect(takeTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -18f), new Vector2(-32f, 40f));

        takeoverSubText = CreateText("TakeSub", takeRect, "", 16, TextAnchor.MiddleCenter, Color.white);
        PlaceRect(takeoverSubText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 12f), new Vector2(-32f, 64f));

        CreateButton("TakeOverBtn", takeRect, "TAKE OVER TEAMMATE (AD)",
            new Vector2(0f, -44f), new Vector2(300f, 44f), new Color(0.18f, 0.65f, 0.32f, 1f), OnClickTakeOver);

        CreateButton("SpectateBtn", takeRect, "SPECTATE SQUAD",
            new Vector2(0f, -94f), new Vector2(220f, 34f), new Color(0.32f, 0.32f, 0.36f, 1f), OnClickSpectate);

        takeoverPanel.SetActive(false);

        // 5. Center Victory / Defeat Panel
        RectTransform endRect = CreatePanel("EndBattlePopup", transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(460f, 290f), new Color(0.06f, 0.06f, 0.08f, 0.94f));
        endPanel = endRect.gameObject;

        endTitleText = CreateText("EndTitle", endRect, "VICTORY", 36, TextAnchor.MiddleCenter, Color.white);
        PlaceRect(endTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -20f), new Vector2(-32f, 48f));

        endStatsText = CreateText("EndStats", endRect, "", 17, TextAnchor.MiddleCenter, new Color(0.92f, 0.92f, 0.92f, 1f));
        PlaceRect(endStatsText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 16f), new Vector2(-32f, 92f));

        CreateButton("ReplayBtn", endRect, "REPLAY BATTLE",
            new Vector2(0f, -58f), new Vector2(240f, 42f), new Color(0.22f, 0.50f, 0.85f, 1f), OnClickReplay);

        returnCampaignButton = CreateButton("CampaignBtn", endRect, "RETURN TO CAMPAIGN",
            new Vector2(0f, -110f), new Vector2(240f, 42f), new Color(0.18f, 0.65f, 0.32f, 1f), OnClickReturnToCampaign);

        endPanel.SetActive(false);
    }

    private RectTransform CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        Image img = obj.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;

        RectTransform rt = obj.GetComponent<RectTransform>();
        PlaceRect(rt, anchorMin, anchorMax, pivot, pos, size);
        return rt;
    }

    private Text CreateText(string name, Transform parent, string content, int fontSize, TextAnchor align, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        Text txt = obj.GetComponent<Text>();
        txt.font = uiFont;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.alignment = align;
        txt.color = color;
        txt.fontStyle = FontStyle.Bold;
        txt.raycastTarget = false;
        return txt;
    }

    private Button CreateButton(string name, Transform parent, string label, Vector2 centerOffset, Vector2 size, Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        obj.transform.SetParent(parent, false);

        Image img = obj.GetComponent<Image>();
        img.color = bgColor;

        RectTransform rt = obj.GetComponent<RectTransform>();
        PlaceRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centerOffset, size);

        Button btn = obj.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);

        Text txt = CreateText("Label", rt, label, 16, TextAnchor.MiddleCenter, Color.white);
        StretchFill(txt.rectTransform);
        return btn;
    }

    private static void PlaceRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void StretchFill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    #endregion
}