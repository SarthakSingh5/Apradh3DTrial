using UnityEngine;

public class Shooter : ScriptableObject
{
    [Header("Animation Setup")]
    [Tooltip("1 = Rifle, 2 = Pistol")]
    public int weaponType = 1;

    [Header("Firing")]
    [SerializeField]
    protected float MaxRange = 30f;

    [Header("Physics")]
    [SerializeField]
    protected float HitImpulse = 200f;

    [Header("Damage")]
    [SerializeField]
    public float Damage = 10.0f;

    [SerializeField]
    public float DamageRandom = 5f;

    [Header("Accuracy")]
    protected float MaxSpreadAngle = 5f;


    [Header("Components")]
    [SerializeField]
    public Transform muzzle;

    [SerializeField]
    protected GameObject bullet;

    [SerializeField]
    protected float bulletVelocity;

    [SerializeField]
    protected int bulletsPerShot;

    [SerializeField]
    protected LayerMask HitMask = Physics.DefaultRaycastLayers;


    #region Tracer

    [SerializeField]
    protected LineRenderer tracerPrefab;

    [SerializeField]
    protected float tracerSpeed = 100f;

    [SerializeField]
    protected float tracerLifetime = 0.1f;

    #endregion

    [Header("Audio")]
    [SerializeField] public AudioClip shotSound;
    [SerializeField] public AudioClip magOutSound;
    [SerializeField] public AudioClip magInSound;
    [SerializeField] public AudioClip releaseSlideSound;
    [SerializeField, Range(0, 1)] public float volume = 1f;
    [SerializeField, Range(0, 1)] public float pitchRandomness = 0.05f;


    // High multiplier (e.g., 20) means 2.0 bloom = 40 degrees of error
    [SerializeField] protected float spreadMultiplier = 2f;

    [Header("Recoil Bloom Stats")]
    public float bloomPerShot = 0.5f;
    public float bloomRecoveryRate = 8f;

    public float reloadDuration = 2f;
    public int magSize = 30;



    [Header("AI Fire Pattern")]
    public float aiCloseRange = 10f;
    public float aiLongRange = 30f;

    public int aiCloseMinShots = 4;
    public int aiCloseMaxShots = 8;
    public int aiFarMinShots = 2;
    public int aiFarMaxShots = 4;

    [Tooltip("0 for full-auto (AR/SMG). Set 0.15 - 0.38 for human semi-auto taps (Pistol/Shotgun).")]
    public float aiExtraShotDelayMin = 0f;
    public float aiExtraShotDelayMax = 0f;

    [Tooltip("Split-second aim settle after popping out of cover before shot 1.")]
    public float aiAimSettleMin = 0.18f;
    public float aiAimSettleMax = 0.35f;
    public float aiBurstPauseMin = 1.8f;
    public float aiBurstPauseMax = 3.8f;

    [Header("AI Accuracy Bloom Curve")]
    public float aiOpeningBloom = 1.4f;
    public float aiAccurateBloom = 0.25f;
    public int aiShotsToDialIn = 3;
    public float aiRecoilClimbPerShot = 0.12f;
    public float aiMaxRecoilBloom = 2.2f;

    [Header("AI Tactical Reload & Panic")]
    [Range(0f, 0.8f)]
    [Tooltip("Reload behind cover when remaining ammo drops to this % of magSize.")]
    public float aiTacticalReloadThreshold = 0.35f;
    public int aiPanicMaxShots = 18;
    public float aiPanicPause = 0.9f;

    
    public virtual void Shoot(Transform muzzle, float bloom, Transform ownerTransform)
    {
        

    }
}
