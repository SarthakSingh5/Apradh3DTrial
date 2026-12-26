using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations.Rigging;

public class NpcRagdoll : NpcComponent
{
    [SerializeField]
    [Tooltip("The Root of the ragdoll skeleton (pelvis), used when scanning.")]
    private GameObject RagdollRoot;

    [Header("Collision Safety")]
    [Tooltip("Keep true when shooting hits the root capsule/CharacterController. Prevents camera & movement jitter while alive.")]
    [SerializeField] private bool disableCollidersWhenAlive = true;

    [Header("Physics & Mobile Performance")]
    [Tooltip("Caps depenetration speed so overlapping bones/floor never launch the body into the air.")]
    [SerializeField] private float maxDepenetrationVelocity = 2.0f;
    [SerializeField] private float maxDeathImpulse = 95.0f;
    [Tooltip("Minimum seconds before checking if the corpse has come to rest.")]
    [SerializeField] private float minFreezeDelay = 2.5f;
    [Tooltip("Hard timeout so a jittering corpse still freezes eventually.")]
    [SerializeField] private float maxFreezeDelay = 8.0f;

    [Header("Components (auto-scanned if empty or missing)")]
    [SerializeField] private List<Collider> RagdollColliders = new List<Collider>();
    [SerializeField] private List<Rigidbody> RagdollBodies = new List<Rigidbody>();

    private RigBuilder rigBuilder;
    private Coroutine freezeCoroutine;

    public override void SetNpc(Npc npc)
    {
        base.SetNpc(npc);

        if (npc != null)
        {
            rigBuilder = npc.GetComponent<RigBuilder>();
            npc.Revived -= OnRevived;
            npc.Died -= OnDied;
            npc.Revived += OnRevived;
            npc.Died += OnDied;
        }
    }

    private void OnDestroy()
    {
        if (npc != null)
        {
            npc.Revived -= OnRevived;
            npc.Died -= OnDied;
        }
    }

    private void Start()
    {
        if (NeedsRescan())
        {
            ScanRagdollComponents();
        }

        ClampOversizedBlenderColliders(recordEditorUndo: false);

        ConfigureRigidbodiesAndIgnoreSelf();
        SetRagdollActive(false);
    }

    private bool NeedsRescan()
    {
        if (RagdollBodies == null || RagdollBodies.Count == 0) return true;
        if (RagdollColliders == null || RagdollColliders.Count == 0) return true;

        for (int i = 0; i < RagdollBodies.Count; i++)
        {
            if (RagdollBodies[i] == null) return true;
        }

        for (int i = 0; i < RagdollColliders.Count; i++)
        {
            if (RagdollColliders[i] == null) return true;
        }

        return false;
    }

    private void ConfigureRigidbodiesAndIgnoreSelf()
    {
        for (int i = 0; i < RagdollBodies.Count; i++)
        {
            if (RagdollBodies[i] != null)
            {
                RagdollBodies[i].maxDepenetrationVelocity = maxDepenetrationVelocity;
            }
        }

        if (npc == null) return;

        Collider[] allNpcColliders = npc.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < RagdollColliders.Count; i++)
        {
            Collider ragCol = RagdollColliders[i];
            if (ragCol == null) continue;

            for (int j = 0; j < allNpcColliders.Length; j++)
            {
                Collider other = allNpcColliders[j];
                if (other == null || other == ragCol) continue;

                bool isRootOrWeapon = (other is CharacterController)
                    || other.gameObject == npc.gameObject
                    || other.GetComponentInParent<Weapon>() != null;

                if (isRootOrWeapon)
                {
                    Physics.IgnoreCollision(ragCol, other, true);
                }
            }
        }
    }

    private void OnDied()
    {
        if (freezeCoroutine != null)
        {
            StopCoroutine(freezeCoroutine);
            freezeCoroutine = null;
        }

        SetRagdollActive(true);

        Vector3 flatVel = new Vector3(npc.velocity.x, Mathf.Min(0f, npc.velocity.y), npc.velocity.z);
        Vector3 clampedVel = Vector3.ClampMagnitude(flatVel, 5f);

        for (int i = 0; i < RagdollBodies.Count; i++)
        {
            Rigidbody rb = RagdollBodies[i];
            if (rb == null) continue;
            rb.maxDepenetrationVelocity = maxDepenetrationVelocity;
            rb.linearVelocity = clampedVel;
            rb.angularVelocity = Vector3.zero;
        }

        if (npc.health is NpcHealth npcHealth && npcHealth.LastDamageInfo.HitForce.sqrMagnitude > 0.01f)
        {
            Vector3 impulse = Vector3.ClampMagnitude(npcHealth.LastDamageInfo.HitForce, maxDeathImpulse);
            Rigidbody hitBody = npcHealth.LastDamageInfo.HitCollider != null
                ? npcHealth.LastDamageInfo.HitCollider.attachedRigidbody
                : null;

            if (hitBody != null && !hitBody.isKinematic)
            {
                hitBody.AddForceAtPosition(impulse, npcHealth.LastDamageInfo.HitPoint, ForceMode.Impulse);
            }
            else if (RagdollBodies.Count > 0 && RagdollBodies[0] != null)
            {
                RagdollBodies[0].AddForce(impulse, ForceMode.Impulse);
            }
        }

        if (minFreezeDelay > 0f)
        {
            freezeCoroutine = StartCoroutine(FreezeRagdollWhenSettled());
        }
    }

    private void OnRevived()
    {
        if (freezeCoroutine != null)
        {
            StopCoroutine(freezeCoroutine);
            freezeCoroutine = null;
        }

        SetRagdollActive(false);
    }

    [ContextMenu("Scan Ragdoll Components")]
    public void ScanRagdollComponents()
    {
        GameObject root = RagdollRoot != null ? RagdollRoot : (npc != null ? npc.gameObject : gameObject);

        RagdollColliders = new List<Collider>();
        RagdollBodies = new List<Rigidbody>();

        foreach (Rigidbody rb in root.GetComponentsInChildren<Rigidbody>(true))
        {
            if (npc != null && rb.gameObject == npc.gameObject) continue;
            if (rb.GetComponentInParent<Weapon>() != null) continue;
            RagdollBodies.Add(rb);
        }

        foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
        {
            if (npc != null && col.gameObject == npc.gameObject) continue;
            if (col is CharacterController) continue;
            if (col.GetComponentInParent<Weapon>() != null) continue;
            if (col.attachedRigidbody == null && col.GetComponent<Rigidbody>() == null) continue;
            RagdollColliders.Add(col);
        }
    }

    [ContextMenu("Fix 100x Blender Ragdoll")]
    public void FixBlenderScaledRagdoll()
    {
        ScanRagdollComponents();
        int fixedCount = ClampOversizedBlenderColliders(recordEditorUndo: true);

        foreach (Rigidbody rb in RagdollBodies)
        {
            if (rb == null) continue;
            rb.angularDamping = Mathf.Max(rb.angularDamping, 2.0f);

            if (rb.TryGetComponent(out CharacterJoint joint))
            {
                joint.enableCollision = false;
                joint.enableProjection = true;
                joint.projectionDistance = 0.05f;
                joint.projectionAngle = 180f;
#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(joint);
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(joint);
#endif
            }
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(rb);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(rb);
#endif
        }

        Debug.Log($"[NpcRagdoll] Blender scale fix complete. Resized {fixedCount} oversized collider(s) across {RagdollColliders.Count} ragdoll colliders.");
    }

    private int ClampOversizedBlenderColliders(bool recordEditorUndo)
    {
        int fixedCount = 0;

        foreach (Collider col in RagdollColliders)
        {
            if (col == null) continue;

            Vector3 ls = col.transform.lossyScale;
            float scale = Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
            if (scale < 10f) continue;

            bool changed = false;

            if (col is SphereCollider sphere && sphere.radius * scale > 0.45f)
            {
                sphere.radius /= scale;
                sphere.center /= scale;
                changed = true;
            }
            else if (col is BoxCollider box)
            {
                float maxWorldSize = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z)) * scale;
                if (maxWorldSize > 0.85f)
                {
                    box.size /= scale;
                    box.center /= scale;
                    changed = true;
                }
            }
            else if (col is CapsuleCollider cap && (cap.radius * scale > 0.45f || cap.height * scale > 1.2f))
            {
                cap.radius /= scale;
                cap.height /= scale;
                cap.center /= scale;
                changed = true;
            }

            if (changed)
            {
                fixedCount++;
#if UNITY_EDITOR
                if (recordEditorUndo)
                {
                    UnityEditor.EditorUtility.SetDirty(col);
                    UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(col);
                }
#endif
            }
        }

        return fixedCount;
    }

    public void SetRagdollActive(bool active)
    {
        if (npc == null) return;

        CharacterController cc = npc.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = !active;

        if (rigBuilder != null) rigBuilder.enabled = !active;
        if (npc.anim != null) npc.anim.enabled = !active;

        bool enableColliders = active || !disableCollidersWhenAlive;
        for (int i = 0; i < RagdollColliders.Count; i++)
        {
            if (RagdollColliders[i] != null)
            {
                RagdollColliders[i].enabled = enableColliders;
            }
        }

        for (int i = 0; i < RagdollBodies.Count; i++)
        {
            Rigidbody rb = RagdollBodies[i];
            if (rb == null) continue;

            rb.isKinematic = !active;
            rb.detectCollisions = enableColliders;
            if (active)
            {
                rb.WakeUp();
            }
        }
    }

    private IEnumerator FreezeRagdollWhenSettled()
    {
        yield return new WaitForSeconds(minFreezeDelay);

        float elapsed = minFreezeDelay;
        float stillTime = 0f;

        while (elapsed < maxFreezeDelay)
        {
            float maxSpeedSqr = 0f;
            for (int i = 0; i < RagdollBodies.Count; i++)
            {
                Rigidbody rb = RagdollBodies[i];
                if (rb == null) continue;
                float sqr = rb.linearVelocity.sqrMagnitude;
                if (sqr > maxSpeedSqr) maxSpeedSqr = sqr;
            }

            if (maxSpeedSqr < 0.04f)
            {
                stillTime += 0.2f;
                if (stillTime >= 0.6f) break;
            }
            else
            {
                stillTime = 0f;
            }

            yield return new WaitForSeconds(0.2f);
            elapsed += 0.2f;
        }

        for (int i = 0; i < RagdollBodies.Count; i++)
        {
            Rigidbody rb = RagdollBodies[i];
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        for (int i = 0; i < RagdollColliders.Count; i++)
        {
            if (RagdollColliders[i] != null)
            {
                RagdollColliders[i].enabled = false;
            }
        }

        freezeCoroutine = null;
    }
}