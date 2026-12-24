using UnityEngine;

public enum Team
{
    TeamAlpha, // Side A (Default Player side)
    TeamBeta,  // Side B (Default Enemy side)
}

public class TeamIdentifier : MonoBehaviour
{
    public Team team;

    [Header("Overhead Marker (Visible in Game View & Builds)")]
    public Team playerTeam = Team.TeamAlpha;
    public bool showRuntimeHeadIcon = true;
    public bool showAllyIcon = false;
    public float iconHeightOffset = 2.15f;
    public float iconSize = 0.32f;
    public Color enemyIconColor = new Color(0.95f, 0.14f, 0.14f, 0.95f);
    public Color allyIconColor = new Color(0.20f, 0.72f, 1.0f, 0.85f);

    [Tooltip("Optional custom prefab if you later replace the default red marker.")]
    public GameObject customIconPrefab;

    private static Sprite cachedMarkerSprite;

    private Transform iconTransform;
    private SpriteRenderer iconRenderer;
    private GameObject iconRoot;
    private Npc ownerNpc;
    private Transform characterRoot;
    private bool isPlayerObject;

    private void Awake()
    {
        ResolveOwner();
    }

    private void Start()
    {
        RefreshVisualIndicator();
    }

    private void OnEnable()
    {
        ResolveOwner();
        if (ownerNpc != null) ownerNpc.Died += OnOwnerDied;
    }

    private void OnDisable()
    {
        if (ownerNpc != null) ownerNpc.Died -= OnOwnerDied;
    }

    private void ResolveOwner()
    {
        if (characterRoot == null)
        {
            GameObject rootObj = TeamBlackboard.ResolveCharacterRoot(transform);
            characterRoot = rootObj != null ? rootObj.transform : transform;
        }

        if (ownerNpc == null)
        {
            ownerNpc = characterRoot.GetComponent<Npc>() ?? GetComponentInParent<Npc>();
        }

        isPlayerObject = (PlayerController.Instance != null && PlayerController.Instance.IsPlayer(characterRoot))
            || characterRoot.GetComponent<PlayerController>() != null;
    }

    public void SetTeam(Team newTeam, Team activePlayerTeam = Team.TeamAlpha)
    {
        team = newTeam;
        playerTeam = activePlayerTeam;
        RefreshVisualIndicator();
    }

    public void RefreshVisualIndicator()
    {
        if (!Application.isPlaying) return;

        ResolveOwner();

        bool isAlive = ownerNpc == null || ownerNpc.Alive;
        bool isEnemy = team != playerTeam;
        bool shouldShow = showRuntimeHeadIcon && isAlive && !isPlayerObject && (isEnemy || showAllyIcon);

        if (!shouldShow)
        {
            if (iconRoot != null) iconRoot.SetActive(false);
            return;
        }

        EnsureIconCreated();

        iconRoot.SetActive(true);
        iconTransform.localPosition = Vector3.up * iconHeightOffset;

        if (iconRenderer != null)
        {
            iconRenderer.color = isEnemy ? enemyIconColor : allyIconColor;
            iconTransform.localScale = Vector3.one * iconSize;
        }
    }

    private void EnsureIconCreated()
    {
        if (iconRoot != null) return;

        if (customIconPrefab != null)
        {
            iconRoot = Instantiate(customIconPrefab, characterRoot);
            iconRoot.name = "TeamHeadIcon";
            iconTransform = iconRoot.transform;
            iconRenderer = iconRoot.GetComponentInChildren<SpriteRenderer>();
            return;
        }

        iconRoot = new GameObject("TeamHeadIcon");
        iconTransform = iconRoot.transform;
        iconTransform.SetParent(characterRoot, false);
        iconTransform.localPosition = Vector3.up * iconHeightOffset;

        iconRenderer = iconRoot.AddComponent<SpriteRenderer>();
        iconRenderer.sprite = GetOrCreateMarkerSprite();
        iconRenderer.sortingOrder = 50;
    }

    private void LateUpdate()
    {
        if (iconRoot == null || !iconRoot.activeSelf) return;

        if (ownerNpc != null && !ownerNpc.Alive)
        {
            iconRoot.SetActive(false);
            return;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            // Keep icon facing camera cleanly from any angle
            iconTransform.rotation = cam.transform.rotation;
        }
    }

    private void OnOwnerDied()
    {
        if (iconRoot != null) iconRoot.SetActive(false);
    }

    private static Sprite GetOrCreateMarkerSprite()
    {
        if (cachedMarkerSprite != null) return cachedMarkerSprite;

        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color border = new Color(0.08f, 0.08f, 0.08f, 0.95f);
        Color fill = Color.white;

        // Crisp downward-pointing tactical triangle with dark outline (tinted red via SpriteRenderer.color)
        for (int y = 0; y < size; y++)
        {
            float ny = (float)y / (size - 1); // 0 = bottom tip, 1 = flat top
            float halfWidth = Mathf.Lerp(0.03f, 0.44f, ny);

            for (int x = 0; x < size; x++)
            {
                float nx = Mathf.Abs(((float)x / (size - 1)) - 0.5f);
                bool insideTop = ny <= 0.90f && ny >= 0.10f;
                bool insideFill = insideTop && nx <= (halfWidth - 0.06f) && ny <= 0.83f && ny >= 0.17f;
                bool insideBorder = insideTop && nx <= halfWidth;

                tex.SetPixel(x, y, insideFill ? fill : (insideBorder ? border : clear));
            }
        }

        tex.Apply();
        cachedMarkerSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedMarkerSprite;
    }

    private void OnDrawGizmos()
    {
        if (team == playerTeam && !showAllyIcon) return;

        Gizmos.color = team != playerTeam ? enemyIconColor : allyIconColor;
        Vector3 pos = transform.position + Vector3.up * (iconHeightOffset + 0.15f);
        Gizmos.DrawSphere(pos, 0.14f);
    }
}