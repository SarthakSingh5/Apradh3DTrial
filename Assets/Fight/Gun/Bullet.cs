using System.Collections.Generic;
using UnityEngine;

public class Bullet : MonoBehaviour
{
    [SerializeField] private float timeToDestroy = 2.0f;
    [HideInInspector] public ProjectileShooter shooter;
    [HideInInspector] public Vector3 dir;
    [HideInInspector] public Transform ownerTransform;

    [Header("Realistic Tracer Visuals")]
    [SerializeField] private TrailRenderer trail;
    [SerializeField] private Material brightTracerMat;
    [SerializeField] private Material airStreakMat;
    [Range(0f, 1f)]
    [SerializeField] private float brightTracerChance = 0.25f;
    [SerializeField] private float brightWidth = 0.05f;
    [SerializeField] private float brightTime = 0.055f;
    [SerializeField] private float airWidth = 0.04f;
    [SerializeField] private float airTime = 0.09f;

    [Header("Bullet Impact VFX")]
    [SerializeField] private GameObject concreteImpactPrefab;
    [SerializeField] private GameObject bloodImpactPrefab;
    [SerializeField] private GameObject metalImpactPrefab;
    [SerializeField] private float impactLifetime = 1.5f;

    [Header("Tactical Pressure Settings")]
    [SerializeField] private float suppressionRadius = 3.5f;
    [SerializeField] private LayerMask npcLayerMask;

    private static Gradient airGradient;
    private static readonly Collider[] overlapBuffer = new Collider[16];

    private Transform ownerRoot;
    private Vector3 lastPosition;
    private readonly List<Npc> suppressedNpcs = new List<Npc>(4);
    private Rigidbody rb;
    private Collider col;
    private bool hasHit = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        if (trail == null) trail = GetComponentInChildren<TrailRenderer>();
    }

    public void SetOwner(Transform owner)
    {
        ownerTransform = owner;
        if (owner == null) return;

        GameObject resolvedRoot = TeamBlackboard.ResolveCharacterRoot(owner);
        ownerRoot = resolvedRoot != null ? resolvedRoot.transform : owner.root;

        if (col == null) col = GetComponent<Collider>();
        if (col == null || ownerRoot == null) return;

        foreach (Collider ownerCol in ownerRoot.GetComponentsInChildren<Collider>(true))
        {
            if (ownerCol != null)
            {
                Physics.IgnoreCollision(col, ownerCol, true);
            }
        }
    }

    void Start()
    {
        lastPosition = transform.position;

        if (airGradient == null)
        {
            airGradient = new Gradient();
            airGradient.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 0f),
                    new GradientColorKey(new Color(0.6f, 0.6f, 0.6f), 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0.25f, 0f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
        }

        if (trail != null)
        {
            trail.Clear();
            bool isBrightTracer = Random.value <= brightTracerChance;

            if (isBrightTracer)
            {
                if (brightTracerMat != null) trail.sharedMaterial = brightTracerMat;
                trail.widthMultiplier = brightWidth;
                trail.time = brightTime;
            }
            else
            {
                if (airStreakMat != null) trail.sharedMaterial = airStreakMat;
                trail.widthMultiplier = airWidth;
                trail.time = airTime;
                trail.colorGradient = airGradient;
            }
        }

        Destroy(gameObject, timeToDestroy);
    }

    void Update()
    {
        if (hasHit) return;

        int hitCount = Physics.OverlapCapsuleNonAlloc(
            lastPosition,
            transform.position,
            suppressionRadius,
            overlapBuffer,
            npcLayerMask
        );

        GameObject attackerRootObj = ownerRoot != null ? ownerRoot.gameObject : null;

        for (int i = 0; i < hitCount; i++)
        {
            Collider c = overlapBuffer[i];
            if (c == null) continue;

            Npc npc = c.GetComponentInParent<Npc>();
            if (npc == null || !npc.Alive || IsSameOwner(npc.transform)) continue;

            if (!suppressedNpcs.Contains(npc))
            {
                npc.AddPressure(0.15f);
                suppressedNpcs.Add(npc);

                if (attackerRootObj != null)
                {
                    TeamBlackboard.NotifyDamage(npc.gameObject, attackerRootObj, transform.position);
                }
            }
        }

        lastPosition = transform.position;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (hasHit) return;
        if (IsSameOwner(collision.transform)) return;

        hasHit = true;

        Vector3 hitPoint = transform.position;
        Vector3 hitNormal = -dir.normalized;

        if (collision.contactCount > 0)
        {
            ContactPoint contact = collision.GetContact(0);
            hitPoint = contact.point;
            hitNormal = contact.normal;
        }

        GameObject attackerRootObj = ownerRoot != null ? ownerRoot.gameObject : null;

        IDamageable damageable = collision.collider.GetComponentInParent<IDamageable>();
        if (damageable != null)
        {
            if (shooter != null)
            {
                float damage = shooter.Damage + Random.Range(0f, shooter.DamageRandom);
                damageable.Damage(damage);
            }

            // Shot-from-behind alert + flinch pressure
            Npc hitNpc = collision.collider.GetComponentInParent<Npc>();
            if (hitNpc != null && hitNpc.Alive)
            {
                hitNpc.AddPressure(0.35f);
                if (attackerRootObj != null)
                {
                    TeamBlackboard.NotifyDamage(hitNpc.gameObject, attackerRootObj, hitPoint);
                }
            }

            SpawnImpact(bloodImpactPrefab, hitPoint, hitNormal);
        }
        else
        {
            GameObject surfaceVfx = (metalImpactPrefab != null && collision.collider.CompareTag("Metal"))
                ? metalImpactPrefab
                : concreteImpactPrefab;

            SpawnImpact(surfaceVfx, hitPoint, hitNormal);

            int impactCount = Physics.OverlapSphereNonAlloc(
                hitPoint,
                suppressionRadius,
                overlapBuffer,
                npcLayerMask
            );

            for (int i = 0; i < impactCount; i++)
            {
                Collider c = overlapBuffer[i];
                if (c == null) continue;

                Npc npc = c.GetComponentInParent<Npc>();
                if (npc == null || !npc.Alive || IsSameOwner(npc.transform)) continue;

                float distance = Vector3.Distance(hitPoint, npc.transform.position);
                float intensity = Mathf.Clamp01(1f - (distance / suppressionRadius));
                npc.AddPressure(intensity * 0.4f);

                if (attackerRootObj != null)
                {
                    TeamBlackboard.NotifyDamage(npc.gameObject, attackerRootObj, hitPoint);
                }
            }
        }

        transform.position = hitPoint;
        if (col != null) col.enabled = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        float cleanupDelay = (trail != null) ? trail.time : 0f;
        Destroy(gameObject, cleanupDelay);
    }

    private bool IsSameOwner(Transform target)
    {
        if (target == null) return false;
        if (ownerRoot != null && target.IsChildOf(ownerRoot)) return true;
        if (ownerTransform != null && ownerTransform.IsChildOf(target)) return true;
        return false;
    }

    private void SpawnImpact(GameObject prefab, Vector3 point, Vector3 normal)
    {
        if (prefab == null) return;

        Quaternion rot = normal.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(normal)
            : Quaternion.identity;

        GameObject vfx = Instantiate(prefab, point + normal * 0.02f, rot);
        Destroy(vfx, impactLifetime);
    }
}