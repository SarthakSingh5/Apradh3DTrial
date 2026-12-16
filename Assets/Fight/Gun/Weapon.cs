using UnityEngine;
using System.Collections;

public class Weapon : NpcComponent
{
    [SerializeField] public Shooter shooter;
    [SerializeField] public FireMode fireMode;
    [SerializeField] Transform muzzle;
    [SerializeField] private ParticleSystem muzzleFlashParticles;

    [Header("AI Sound Alert")]
    [SerializeField] private float shotHearRadius = 28f;

    public FireModeState state = new FireModeState();

    private AudioSource audioSource;
    private TeamIdentifier myTeam;

    protected override void Awake()
    {
        base.Awake();
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1.0f;
    }

    public override void SetNpc(Npc npc)
    {
        if (this.npc != null)
        {
            this.npc.TryShoot -= TryShoot;
            this.npc.NotShoot -= NotShoot;
            this.npc.LookAt -= OnLookAt;
            this.npc.TryReload -= OnReload;
        }

        base.SetNpc(npc);

        if (npc != null)
        {
            myTeam = npc.GetComponentInChildren<TeamIdentifier>() ?? npc.GetComponentInParent<TeamIdentifier>();

            npc.TryShoot += TryShoot;
            npc.NotShoot += NotShoot;
            npc.LookAt += OnLookAt;
            npc.TryReload += OnReload;
        }
        else
        {
            myTeam = null;
        }
    }

    void TryShoot() => PullTrigger();
    void NotShoot() => ReleaseTrigger();

    void OnLookAt(Vector3 target)
    {
        muzzle.forward = target - muzzle.position;
    }

    void OnReload()
    {
        if (state.isReloading || state.currAmmo == shooter.magSize) return;

        state.isReloading = true;
        npc.SetReload(true);
        npc.anim.SetTrigger("Reload");
    }

    public void PullTrigger() => fireMode.OnTriggerPulled(state);
    public void ReleaseTrigger() => fireMode.OnTriggerReleased(state);

    void Start()
    {
        if (shooter != null)
        {
            state.currAmmo = shooter.magSize;
        }
    }

    public void Update()
    {
        if (state.isReloading) return;

        if (state.currAmmo <= 0)
        {
            OnReload();
            return;
        }

        if (fireMode.CanFire(state))
        {
            npc.AddRecoilBloom();
            shooter.Shoot(muzzle, npc.currentBloom, this.transform);
            fireMode.OnFired(state);
            PlayWeaponSound(shooter.shotSound);

            // Wake up nearby enemies (Closed Battle rooms & flanks) with zero physics cost
            if (myTeam != null && npc != null)
            {
                TeamBlackboard.BroadcastSound(muzzle.position, shotHearRadius, myTeam.team, npc.gameObject);
            }

            if (muzzleFlashParticles != null)
            {
                muzzleFlashParticles.Play();
            }

            if (npc.controller is PlayerController playerController)
            {
                playerController.ApplyCameraKick(1.8f, 2f, 3.5f);
            }
        }
    }

    public void OnMagOut() => PlayWeaponSound(shooter.magOutSound);
    public void OnMagIn() => PlayWeaponSound(shooter.magInSound);
    public void OnReleaseSlide() => PlayWeaponSound(shooter.releaseSlideSound);

    public void OnWeaponReloaded()
    {
        state.currAmmo = shooter.magSize;
        state.isReloading = false;
        npc.SetReload(false);
    }

    private void PlayWeaponSound(AudioClip clip)
    {
        if (clip != null && audioSource != null)
        {
            audioSource.pitch = 1.0f + Random.Range(-shooter.pitchRandomness, shooter.pitchRandomness);
            audioSource.PlayOneShot(clip, shooter.volume);
        }
    }

    private void OnDrawGizmos()
    {
        if (muzzle == null || npc == null) return;

        float colorAlpha = Mathf.InverseLerp(0f, 2.0f, npc.currentBloom);
        Gizmos.color = Color.Lerp(Color.green, Color.red, colorAlpha);

        Vector3 centerPoint = muzzle.position + muzzle.forward * 5f;
        Gizmos.DrawLine(muzzle.position, centerPoint);

        float radius = npc.currentBloom * 1.2f;
        DrawGizmoCircle(centerPoint, muzzle.forward, radius);
    }

    private void DrawGizmoCircle(Vector3 center, Vector3 normal, float radius)
    {
        Vector3 up = Vector3.up;
        if (Mathf.Abs(Vector3.Dot(normal, up)) > 0.99f) up = Vector3.right;

        Vector3 right = Vector3.Cross(normal, up).normalized;
        Vector3 circleUp = Vector3.Cross(right, normal).normalized;

        Vector3 lastPoint = center + right * radius;
        for (int i = 1; i <= 32; i++)
        {
            float angle = i / 32f * Mathf.PI * 2f;
            Vector3 nextPoint = center + (right * Mathf.Cos(angle) + circleUp * Mathf.Sin(angle)) * radius;
            Gizmos.DrawLine(lastPoint, nextPoint);
            lastPoint = nextPoint;
        }
    }
}