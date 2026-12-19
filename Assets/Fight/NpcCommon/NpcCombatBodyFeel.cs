using UnityEngine;

[DefaultExecutionOrder(200)]
public class NpcCombatBodyFeel : NpcComponent
{
    [Header("Optional Manual Bone Overrides (Auto-Detected from Humanoid Animator)")]
    [SerializeField] private Transform spineBone;
    [SerializeField] private Transform chestBone;
    [SerializeField] private Transform neckBone;
    [SerializeField] private Transform leftShoulderBone;
    [SerializeField] private Transform rightShoulderBone;

    [Header("Scared Hunched Sprint (When !Aiming)")]
    [SerializeField] private float baseSprintHunch = 10f;
    [SerializeField] private float maxPressureHunch = 20f;
    [SerializeField] private float neckCounterPitchRatio = 0.72f;
    [SerializeField] private float maxShoulderShrug = 14f;
    [SerializeField] private float maxShoulderRollForward = 12f;
    [SerializeField] private float hunchSmoothSpeed = 9f;

    [Header("Adrenaline Bounce & Sidestep Weight (Aiming-Safe)")]
    [SerializeField] private float maxBreathShoulderLift = 4.2f;
    [SerializeField] private float maxAimSidestepLean = 3.8f;
    [SerializeField] private float headPostureStabilize = 5.5f;

    [Header("Damped Spring: Bullet Flinch & Hit Twitch")]
    [SerializeField] private float flinchStiffness = 140f;
    [SerializeField] private float flinchDamping = 15f;
    [SerializeField] private float pressureFlinchPitch = 14f;
    [SerializeField] private float pressureFlinchTwist = 9f;
    [SerializeField] private float hitFlinchPitch = 22f;

    [Header("Damped Spring: Recoil Kick")]
    [SerializeField] private float recoilStiffness = 220f;
    [SerializeField] private float recoilDamping = 19f;
    [SerializeField] private float shotChestKick = 5.5f;
    [SerializeField] private float shotShoulderKick = 7.5f;

    [Header("Sprint Turn Banking & Hard-Stop Lean")]
    [SerializeField] private float maxTurnBankAngle = 11f;
    [SerializeField] private float brakeForwardPitch = 6f;

    [Header("Calm Idle Head Glances (Out of Combat)")]
    [SerializeField] private float idleYawRange = 28f;
    [SerializeField] private float idlePitchRange = 8f;
    [SerializeField] private float idleGlanceSpeed = 3.5f;

    private bool isPlayer;

    // Pure per-NPC random rolls (easy to swap for faction/unit stats later)
    private float aiHunchScale = 1f;
    private float aiFlinchScale = 1f;
    private float aiBreathSpeed = 2.2f;
    private float aiNoiseSeed = 0f;

    // Smoothed sustained hunch, banking & sidestep lean
    private float currentHunch;
    private float currentScaredShrug;
    private float currentTurnBank;
    private float currentSidestepLean;
    private float currentBrakePitch;
    private float currentHeadStabilize;

    // Damped spring states
    private float flinchPitch, flinchPitchVel;
    private float flinchTwist, flinchTwistVel;
    private float recoilKick, recoilKickVel;

    // Delta trackers
    private float lastPressure;
    private float lastRecoilBloom;
    private float lastForwardSpeed;
    private float lastPosture = 1f;
    private float lastYRot;

    // Out-of-combat head glance state
    private float targetGlanceYaw;
    private float targetGlancePitch;
    private float currentGlanceYaw;
    private float currentGlancePitch;
    private float nextGlanceTime;

    private void Start()
    {
        isPlayer = npc.controller is PlayerController
            || (PlayerController.Instance != null && PlayerController.Instance.IsPlayer(npc.transform));

        if (!isPlayer)
        {
            aiHunchScale = Random.Range(0.78f, 1.28f);
            aiFlinchScale = Random.Range(0.75f, 1.35f);
            aiBreathSpeed = Random.Range(1.7f, 3.1f);
            aiNoiseSeed = Random.Range(0f, 100f);
        }

        AutoBindHumanoidBones();
        lastYRot = npc.transform.eulerAngles.y;
        lastPosture = npc.currentPosture;
        nextGlanceTime = Time.time + Random.Range(1.0f, 3.0f);
    }

    private void AutoBindHumanoidBones()
    {
        if (npc == null || npc.anim == null || !npc.anim.isHuman) return;

        if (spineBone == null) spineBone = npc.anim.GetBoneTransform(HumanBodyBones.Spine);
        if (chestBone == null)
        {
            chestBone = npc.anim.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chestBone == null) chestBone = npc.anim.GetBoneTransform(HumanBodyBones.Chest);
        }
        if (neckBone == null) neckBone = npc.anim.GetBoneTransform(HumanBodyBones.Neck);
        if (leftShoulderBone == null) leftShoulderBone = npc.anim.GetBoneTransform(HumanBodyBones.LeftShoulder);
        if (rightShoulderBone == null) rightShoulderBone = npc.anim.GetBoneTransform(HumanBodyBones.RightShoulder);
    }

    public void TriggerHitFlinch(Vector3 incomingDirection)
    {
        Vector3 localDir = npc.transform.InverseTransformDirection(incomingDirection);
        float twistSign = localDir.x >= 0f ? 1f : -1f;

        flinchPitchVel += hitFlinchPitch * aiFlinchScale * 12f;
        flinchTwistVel += twistSign * Random.Range(10f, 18f) * aiFlinchScale * 12f;
    }

    private void LateUpdate()
    {
        if (npc == null || !npc.Alive || spineBone == null) return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0.0001f) return;

        Transform root = npc.transform;
        float forwardSpeed = Vector3.Dot(npc.velocity, root.forward);
        float rightSpeed = Vector3.Dot(npc.velocity, root.right);
        float flatSpeed = new Vector3(npc.velocity.x, 0f, npc.velocity.z).magnitude;

        // --- 1. DETECT IMPULSES AUTOMATICALLY FROM NPC STATE ---
        if (npc.recoilBloom - lastRecoilBloom > 0.01f)
        {
            recoilKickVel += Random.Range(0.85f, 1.15f) * 26f;
        }

        if (!isPlayer && npc.combatPressure - lastPressure > 0.06f)
        {
            float strength = Mathf.Clamp01((npc.combatPressure - lastPressure) * 3.5f);
            float impulseScale = Mathf.Max(0.45f, strength) * aiFlinchScale;
            flinchPitchVel += pressureFlinchPitch * impulseScale * 11f;
            flinchTwistVel += (Random.value > 0.5f ? 1f : -1f) * pressureFlinchTwist * impulseScale * 10f;
        }

        // Hard braking pitch
        float speedDrop = lastForwardSpeed - forwardSpeed;
        float targetBrake = (speedDrop > 1.8f && forwardSpeed < 1.5f) ? brakeForwardPitch : 0f;
        currentBrakePitch = Mathf.Lerp(currentBrakePitch, targetBrake, dt * 10f);

        // Sprint turn banking (!Aiming)
        float yRot = root.eulerAngles.y;
        float angularVelY = Mathf.DeltaAngle(lastYRot, yRot) / dt;
        float targetBank = 0f;
        if (!npc.Aiming && flatSpeed > 2.2f)
        {
            targetBank = Mathf.Clamp(-angularVelY * 0.045f, -maxTurnBankAngle, maxTurnBankAngle);
        }
        currentTurnBank = Mathf.Lerp(currentTurnBank, targetBank, dt * 8f);

        // Subtle sidestep lean during Aiming combat steps (rightSpeed > 0 leans right -> -roll)
        float targetSidestepLean = 0f;
        if (npc.Aiming && Mathf.Abs(rightSpeed) > 0.45f)
        {
            targetSidestepLean = Mathf.Clamp(-rightSpeed * 1.35f, -maxAimSidestepLean, maxAimSidestepLean);
        }
        currentSidestepLean = Mathf.Lerp(currentSidestepLean, targetSidestepLean, dt * 10f);

        // Head stabilization against fast knee-bounce posture dips
        float postureVel = (npc.currentPosture - lastPosture) / dt;
        float targetHeadStab = Mathf.Clamp(postureVel * headPostureStabilize, -4.5f, 4.5f);
        currentHeadStabilize = Mathf.Lerp(currentHeadStabilize, targetHeadStab, dt * 14f);

        lastPressure = npc.combatPressure;
        lastRecoilBloom = npc.recoilBloom;
        lastForwardSpeed = forwardSpeed;
        lastPosture = npc.currentPosture;
        lastYRot = yRot;

        // --- 2. STEP DAMPED SPRINGS ---
        StepSpring(ref flinchPitch, ref flinchPitchVel, flinchStiffness, flinchDamping, dt, -10f, 24f);
        StepSpring(ref flinchTwist, ref flinchTwistVel, flinchStiffness, flinchDamping, dt, -18f, 18f);
        StepSpring(ref recoilKick, ref recoilKickVel, recoilStiffness, recoilDamping, dt, -2f, 12f);

        // --- 3. SUSTAINED HUNCHED SPRINT & SHOULDER SHRUG ---
        float targetHunch = 0f;
        float targetShrug = 0f;

        if (!npc.Aiming)
        {
            if (npc.isRelocating || flatSpeed > npc.WalkSpeed + 0.4f)
            {
                targetHunch = (baseSprintHunch + maxPressureHunch * npc.combatPressure) * aiHunchScale;
                targetShrug = Mathf.Clamp01(0.25f + npc.combatPressure * 0.9f);
            }
            else if (!isPlayer && npc.combatPressure > 0.15f)
            {
                targetHunch = maxPressureHunch * 0.7f * npc.combatPressure * aiHunchScale;
                targetShrug = npc.combatPressure;
            }
        }
        else if (!isPlayer && npc.combatPressure > 0.25f)
        {
            // Keep spine upright while aiming so Arm IK never drifts; add shoulder tension only
            targetShrug = npc.combatPressure * 0.45f;
        }

        currentHunch = Mathf.Lerp(currentHunch, targetHunch, dt * hunchSmoothSpeed);
        currentScaredShrug = Mathf.Lerp(currentScaredShrug, targetShrug, dt * hunchSmoothSpeed);

        // Uneven adrenaline shoulder breathing (AI while aiming or pressured)
        float breathLift = 0f;
        if (!isPlayer && (npc.Aiming || npc.combatPressure > 0.1f))
        {
            float adrenaline = Mathf.Clamp01(0.3f + npc.combatPressure * 0.9f + (npc.isPanicking ? 0.35f : 0f));
            float breathNoise = Mathf.PerlinNoise(aiNoiseSeed + 17.3f, Time.time * aiBreathSpeed * (1f + adrenaline * 0.65f));
            breathLift = breathNoise * maxBreathShoulderLift * adrenaline;
        }

        // --- 4. CALM IDLE HEAD GLANCES ---
        if (!isPlayer && !npc.Aiming && !npc.isRelocating && flatSpeed < 1.5f && npc.combatPressure < 0.1f)
        {
            if (Time.time >= nextGlanceTime)
            {
                targetGlanceYaw = Random.Range(-idleYawRange, idleYawRange);
                targetGlancePitch = Random.Range(-idlePitchRange, idlePitchRange);
                nextGlanceTime = Time.time + Random.Range(1.6f, 4.2f);
            }
        }
        else
        {
            targetGlanceYaw = 0f;
            targetGlancePitch = 0f;
        }

        currentGlanceYaw = Mathf.Lerp(currentGlanceYaw, targetGlanceYaw, dt * idleGlanceSpeed);
        currentGlancePitch = Mathf.Lerp(currentGlancePitch, targetGlancePitch, dt * idleGlanceSpeed);

        // --- 5. APPLY ROOT-SPACE BONE ROTATIONS ---
        float totalTorsoPitch = currentHunch + flinchPitch + currentBrakePitch - (recoilKick * shotChestKick * 0.2f);
        float spinePitch = totalTorsoPitch * 0.45f;
        float chestPitch = totalTorsoPitch * 0.55f - (recoilKick * shotChestKick * 0.15f);
        float totalRoll = currentTurnBank + currentSidestepLean;

        ApplyRootSpaceRotation(spineBone, root, spinePitch, flinchTwist * 0.35f, totalRoll * 0.45f);

        if (chestBone != null)
        {
            ApplyRootSpaceRotation(chestBone, root, chestPitch, flinchTwist * 0.65f, totalRoll * 0.55f);
        }

        if (neckBone != null)
        {
            float neckPitch = -(currentHunch + currentBrakePitch) * neckCounterPitchRatio
                              + (flinchPitch * 0.2f)
                              + currentHeadStabilize
                              + currentGlancePitch;
            float neckYaw = -flinchTwist * 0.4f + currentGlanceYaw;
            ApplyRootSpaceRotation(neckBone, root, neckPitch, neckYaw, -totalRoll * 0.45f);
        }

        float shrugUp = (currentScaredShrug * maxShoulderShrug) + (Mathf.Max(0f, flinchPitch) * 0.55f) + breathLift;
        float shrugFwd = (currentScaredShrug * maxShoulderRollForward) + (Mathf.Max(0f, flinchPitch) * 0.4f) + (breathLift * 0.5f);
        float rightKickYaw = recoilKick * shotShoulderKick * 0.18f;

        if (leftShoulderBone != null)
        {
            ApplyRootSpaceRotation(leftShoulderBone, root, 0f, shrugFwd, -shrugUp);
        }

        if (rightShoulderBone != null)
        {
            ApplyRootSpaceRotation(rightShoulderBone, root, 0f, -shrugFwd + rightKickYaw, shrugUp);
        }
    }

    private static void StepSpring(ref float value, ref float velocity, float stiffness, float damping, float dt, float min, float max)
    {
        float accel = -stiffness * value - damping * velocity;
        velocity += accel * dt;
        value += velocity * dt;

        if (value < min)
        {
            value = min;
            if (velocity < 0f) velocity = 0f;
        }
        else if (value > max)
        {
            value = max;
            if (velocity > 0f) velocity = 0f;
        }
    }

    private static void ApplyRootSpaceRotation(Transform bone, Transform root, float pitch, float yaw, float roll)
    {
        if (Mathf.Abs(pitch) < 0.02f && Mathf.Abs(yaw) < 0.02f && Mathf.Abs(roll) < 0.02f) return;

        Quaternion delta = Quaternion.AngleAxis(yaw, root.up)
                         * Quaternion.AngleAxis(pitch, root.right)
                         * Quaternion.AngleAxis(roll, root.forward);
        bone.rotation = delta * bone.rotation;
    }
}