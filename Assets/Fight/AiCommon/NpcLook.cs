using UnityEngine;
using UnityEngine.Animations.Rigging;

public class NpcLook : NpcComponent
{
    [Header("Turn Settings")]
    [Tooltip("Used for Player / legacy LookAt. AI uses aiPivotTurnSpeed & moveAlignSpeed below.")]
    [SerializeField] public float turnSpeed = 180f;
    [SerializeField] private float aiPivotTurnSpeed = 200f;     // Stationary 90° foot-pivot speed (matches ~0.5s clip)
    [SerializeField] private float moveAlignSpeed = 360f;       // Fast rotation to face travel direction
    [SerializeField] private float maxStrafeSpeed = 2.5f;       // Above this (Walk 3.5 / Run 7), face movement
    [SerializeField] private float expireTime = 0.2f;

    [Header("GTA Decoupled Aim & Turn (AI)")]
    [SerializeField] private bool useDecoupledAiTurn = true;
    [SerializeField] private float maxLeftAimAngle = 55f;       // Right-handed shooter aims comfortably left
    [SerializeField] private float maxRightAimAngle = 25f;      // Tighter right limit (stacks with +45° blade)
    [SerializeField] private float rifleSpineBladeOffset = 45f; // Matches your SpineRig rifle stance
    [SerializeField] private float triggerVariance = 8f;        // Pure randomness on pivot threshold
    [SerializeField] private float stanceOffsetRange = 15f;     // Subtle sideways stance instead of robotic 0°
    [SerializeField] private float minTurnDelay = 0.08f;        // Gun tracks first, feet step a beat later
    [SerializeField] private float maxTurnDelay = 0.22f;
    [SerializeField] private float aimTrackSpeed = 18f;         // Smooth arm swing when switching targets

    [Header("Animator Settings")]
    [SerializeField] private float animatorTurnSmoothing = 8f;

    [Header("Rigs")]
    [SerializeField] private Rig SpineRig;
    [SerializeField] private Rig RArmRig;
    [SerializeField] private Rig LArmRig;
    [SerializeField] private Transform SpineAimTarget;
    [SerializeField] private Transform AimTarget;

    [Header("Gizmos")]
    [SerializeField] private bool drawGizmos = false;
    [SerializeField] private Color gizmosColor = Color.cyan;

    private float lookTimer = -1f;
    private Vector3 targetPosition = Vector3.zero;
    private float animatorTurnParameter = 0f;

    // Decoupled AI turn state
    private bool isTurning = false;
    private float turnDir = 0f;
    private float desiredStopOffset = 0f;
    private float turnDelayTimer = 0f;
    private float currentLeftLimit;
    private float currentRightLimit;
    private bool isPlayer;
    private bool isFacingAwayWhileMoving = false;

    public void Start()
    {
        isPlayer = npc.controller is PlayerController
            || (PlayerController.Instance != null && PlayerController.Instance.IsPlayer(npc.transform));

        // Only AI lets NpcLook drive the "Turn" Animator parameter; Player uses NpcAnimator DeltaAngle
        npc.isTurnDrivenByLook = !isPlayer && useDecoupledAiTurn;

        npc.LookAt += OnLookAt;
        npc.IsLookingAt += OnIsLookingAt;
        npc.LookForward += NPCLookForward;

        RollRandomTurnLimits();
    }

    private void OnDestroy()
    {
        if (npc == null) return;
        npc.LookAt -= OnLookAt;
        npc.IsLookingAt -= OnIsLookingAt;
        npc.LookForward -= NPCLookForward;
    }

    private void RollRandomTurnLimits()
    {
        currentLeftLimit = Mathf.Clamp(maxLeftAimAngle + Random.Range(-triggerVariance, triggerVariance), 35f, 65f);
        currentRightLimit = Mathf.Clamp(maxRightAimAngle + Random.Range(-triggerVariance, triggerVariance), 18f, 35f);
    }

    #region Rig Manipulation Methods
    private void UpdateArmRigs()
    {
        bool canRaiseWeapon = npc.Aiming && npc.carryingGun && !npc.Reloading && !isFacingAwayWhileMoving;
        float targetWeight = canRaiseWeapon ? 1f : 0f;

        if (RArmRig != null) RArmRig.weight = Mathf.Lerp(RArmRig.weight, targetWeight, 14f * Time.deltaTime);
        if (LArmRig != null) LArmRig.weight = Mathf.Lerp(LArmRig.weight, targetWeight, 14f * Time.deltaTime);
    }

    private void SetSpineRigWeight(float weight)
    {
        if (SpineRig == null) return;
        SpineRig.weight = Mathf.Lerp(SpineRig.weight, weight, 8f * Time.deltaTime);
    }

    private void SetSpineAimTargetPosition(Vector3 position)
    {
        if (SpineAimTarget == null) return;
        SpineAimTarget.position = Vector3.Lerp(SpineAimTarget.position, position, 10f * Time.deltaTime);
    }
    #endregion

    private void OnLookAt(Vector3 position)
    {
        lookTimer = expireTime;
        targetPosition = position;

        if (isFacingAwayWhileMoving)
        {
            SetSpineRigWeight(0f);
            return;
        }

        SetSpineRigWeight(1.0f);

        Vector3 clampedGoal = GetClampedAimPosition(position);
        if (AimTarget != null)
        {
            AimTarget.position = Vector3.Lerp(AimTarget.position, clampedGoal, aimTrackSpeed * Time.deltaTime);

            if (npc.Aiming && npc.carryingGun)
            {
                Vector3 toAim = AimTarget.position - npc.SensorPosition;
                Vector3 bladedDir = Quaternion.Euler(0f, rifleSpineBladeOffset, 0f) * toAim;
                SetSpineAimTargetPosition(npc.SensorPosition + bladedDir);
            }
            else
            {
                SetSpineAimTargetPosition(AimTarget.position);
            }
        }
    }

    private Vector3 GetClampedAimPosition(Vector3 rawWorldTarget)
    {
        Vector3 toTarget = rawWorldTarget - npc.SensorPosition;
        float dist = toTarget.magnitude;
        if (dist < 0.001f) return rawWorldTarget;

        Vector3 dir = toTarget / dist;
        Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
        if (flatDir.sqrMagnitude < 0.0001f) return rawWorldTarget;
        flatDir.Normalize();

        Vector3 flatForward = new Vector3(npc.transform.forward.x, 0f, npc.transform.forward.z).normalized;
        float signedAngle = Vector3.SignedAngle(flatForward, flatDir, Vector3.up);

        float maxLimit = (signedAngle < 0f) ? maxLeftAimAngle : maxRightAimAngle;
        if (Mathf.Abs(signedAngle) > maxLimit)
        {
            float clampedYaw = Mathf.Clamp(signedAngle, -maxLeftAimAngle, maxRightAimAngle);
            Vector3 clampedHorizontal = Quaternion.Euler(0f, clampedYaw, 0f) * flatForward;
            Vector3 clampedDir = new Vector3(clampedHorizontal.x, dir.y, clampedHorizontal.z).normalized;
            return npc.SensorPosition + clampedDir * dist;
        }

        return rawWorldTarget;
    }

    private bool OnIsLookingAt(Vector3 targetPos)
    {
        if (isFacingAwayWhileMoving) return false;

        Vector3 dir = targetPos - npc.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return true;
        dir.Normalize();

        Vector3 fwd = npc.transform.forward;
        fwd.y = 0f;
        fwd.Normalize();

        float signedAngle = Vector3.SignedAngle(fwd, dir, Vector3.up);

        if (!isPlayer && useDecoupledAiTurn)
        {
            return signedAngle >= -(maxLeftAimAngle + 5f) && signedAngle <= (maxRightAimAngle + 5f);
        }

        return Vector3.Dot(fwd, dir) > 0.95f;
    }

    private void LateUpdate()
    {
        lookTimer -= Time.deltaTime;

        if (lookTimer < 0f || npc.isRelocating)
        {
            lookTimer = -1f;
            isTurning = false;
            isFacingAwayWhileMoving = false;
            turnDelayTimer = 0f;
            npc.canTurn = true;

            animatorTurnParameter = Mathf.Lerp(animatorTurnParameter, 0f, animatorTurnSmoothing * Time.deltaTime);
            SetSpineRigWeight(0f);
        }
        else
        {
            npc.canTurn = false;

            if (!isPlayer && useDecoupledAiTurn)
            {
                HandleDecoupledAiTurn(targetPosition);
            }
            else
            {
                isFacingAwayWhileMoving = false;
                NPCLookAtPosition(targetPosition);
            }
        }

        UpdateArmRigs();

        // Only write "Turn" for AI; Player's "Turn" stays cleanly driven by NpcAnimator
        if (npc.isTurnDrivenByLook)
        {
            npc.anim.SetFloat("Turn", animatorTurnParameter);
        }
    }

    private void HandleDecoupledAiTurn(Vector3 position)
    {
        Vector3 flatToTarget = position - npc.transform.position;
        flatToTarget.y = 0f;
        if (flatToTarget.sqrMagnitude < 0.0001f) return;

        float signedAngle = Vector3.SignedAngle(npc.transform.forward, flatToTarget, Vector3.up);

        Vector3 flatVel = new Vector3(npc.velocity.x, 0f, npc.velocity.z);
        float moveSpeed = flatVel.magnitude;
        bool isMoving = moveSpeed > 0.25f;

        if (isMoving)
        {
            isTurning = false;
            turnDelayTimer = 0f;
            animatorTurnParameter = Mathf.Lerp(animatorTurnParameter, 0f, animatorTurnSmoothing * Time.deltaTime);

            Vector3 moveDir = flatVel / moveSpeed;
            float moveVsTargetAngle = Vector3.Angle(moveDir, flatToTarget.normalized);

            // Face travel direction when moving at Walk/Run speed (> 2.5) OR moving away from target
            if (moveSpeed > maxStrafeSpeed || moveVsTargetAngle > 105f)
            {
                Quaternion moveRot = Quaternion.LookRotation(moveDir);
                npc.transform.rotation = Quaternion.RotateTowards(
                    npc.transform.rotation,
                    moveRot,
                    moveAlignSpeed * Time.deltaTime
                );

                // Relax gun/spine if body turns away from enemy while relocating
                float postTurnAngle = Vector3.SignedAngle(npc.transform.forward, flatToTarget, Vector3.up);
                isFacingAwayWhileMoving = postTurnAngle < -(maxLeftAimAngle + 15f) || postTurnAngle > (maxRightAimAngle + 15f);
            }
            else
            {
                // Slow tactical walk/strafe: allow sideways shooting, only rotate if exceeding spine limit
                isFacingAwayWhileMoving = false;
                float limit = (signedAngle < 0f) ? maxLeftAimAngle : maxRightAimAngle;
                if (Mathf.Abs(signedAngle) > limit)
                {
                    float overshoot = Mathf.Sign(signedAngle) * (Mathf.Abs(signedAngle) - limit);
                    float step = Mathf.Sign(overshoot) * Mathf.Min(Mathf.Abs(overshoot), aiPivotTurnSpeed * Time.deltaTime);
                    npc.transform.Rotate(0f, step, 0f);
                }
            }
            return;
        }

        // --- STATIONARY DECOUPLED TURN ---
        isFacingAwayWhileMoving = false;
        float activeLimit = (signedAngle < 0f) ? currentLeftLimit : currentRightLimit;
        if (npc.isCrouching || npc.currentPosture < 0.35f) activeLimit += 8f;

        if (!isTurning)
        {
            if (Mathf.Abs(signedAngle) > activeLimit)
            {
                if (turnDelayTimer <= 0f)
                {
                    turnDelayTimer = Random.Range(minTurnDelay, maxTurnDelay);
                }
                else
                {
                    turnDelayTimer -= Time.deltaTime;
                    if (turnDelayTimer <= 0f)
                    {
                        isTurning = true;
                        turnDir = Mathf.Sign(signedAngle);
                        desiredStopOffset = Random.Range(-stanceOffsetRange, stanceOffsetRange);
                    }
                }
            }
            else
            {
                turnDelayTimer = 0f;
            }

            animatorTurnParameter = Mathf.Lerp(animatorTurnParameter, 0f, animatorTurnSmoothing * Time.deltaTime);
        }

        if (isTurning)
        {
            float remaining = signedAngle - desiredStopOffset;

            if (Mathf.Abs(remaining) <= 4f || Mathf.Sign(remaining) != turnDir)
            {
                isTurning = false;
                RollRandomTurnLimits();
                animatorTurnParameter = Mathf.Lerp(animatorTurnParameter, 0f, animatorTurnSmoothing * Time.deltaTime);
            }
            else
            {
                float step = Mathf.Min(Mathf.Abs(remaining), aiPivotTurnSpeed * Time.deltaTime) * turnDir;
                npc.transform.Rotate(0f, step, 0f);
                animatorTurnParameter = Mathf.Lerp(animatorTurnParameter, turnDir, animatorTurnSmoothing * Time.deltaTime);
            }
        }
    }

    private void NPCLookAtPosition(Vector3 position)
    {
        Vector3 directionToTarget = position - npc.transform.position;
        directionToTarget.y = 0f;
        if (directionToTarget.sqrMagnitude < 0.0001f) return;

        Quaternion targetRotation = Quaternion.LookRotation(directionToTarget);
        npc.transform.rotation = Quaternion.RotateTowards(
            npc.transform.rotation,
            targetRotation,
            turnSpeed * Time.deltaTime
        );

        UpdateAnimatorTurnParameter(position);
    }

    private void UpdateAnimatorTurnParameter(Vector3 targetPos)
    {
        Vector3 normalizedDirection = targetPos - npc.transform.position;
        normalizedDirection.y = 0f;
        if (normalizedDirection.sqrMagnitude < 0.0001f) return;
        normalizedDirection.Normalize();

        Vector3 forward = npc.transform.forward;
        float angle = Vector3.SignedAngle(forward, normalizedDirection, Vector3.up);

        float maxAngle = 30f;
        angle = Mathf.Clamp(angle, -maxAngle, maxAngle) / maxAngle;

        animatorTurnParameter = Mathf.Lerp(animatorTurnParameter, angle, animatorTurnSmoothing * Time.deltaTime);
    }

    private void NPCLookForward()
    {
        Vector3 pos = npc.transform.position + npc.transform.forward * 1000.0f + Vector3.up * 1.5f;
        NPCLookAtPosition(pos);
    }

    private void OnDrawGizmos()
    {
        if (npc == null || !drawGizmos || AimTarget == null) return;

        Gizmos.color = gizmosColor;
        Gizmos.DrawLine(npc.SensorPosition, AimTarget.position);
        Gizmos.DrawWireSphere(AimTarget.position, 0.3f);
    }
}