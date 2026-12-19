using UnityEngine;

public class NpcAnimator : NpcComponent
{
    [Header("Posture & Hunched Sprint")]
    [SerializeField] private float defaultAimPosture = 0.85f;
    [SerializeField] private float sprintPosture = 0.78f;
    [SerializeField] private float minAiSprintPostureUnderFire = 0.45f;

    [Header("Procedural Spring Feel (Posture)")]
    [SerializeField] private float springStiffness = 95f;
    [SerializeField] private float springDamping = 14f;
    [SerializeField] private float shotBounceImpulse = 0.95f;
    [SerializeField] private float aiFlinchImpulse = 5.8f;
    [SerializeField] private float ambushSnapDuckImpulse = 8.5f;
    [SerializeField] private float hardStopImpulse = 1.15f;
    [SerializeField] private float stepPlantImpulse = 0.75f;

    [Header("Street Bounce & Weight Shifts (AI Random)")]
    [SerializeField] private float maxCombatDriftAmount = 0.075f;
    [SerializeField] private float weightShiftImpulse = 1.15f;

    private float lastYRotation;
    public float targetPosture = 1.0f;
    private float currentPosture = 1.0f;
    public float currentYRotation;
    public float turnSpeed;

    private float postureHoldTimer = 0f;
    private float lockedPosture = 1.0f;
    private float timeAtRest = 0f;

    // Spring & delta trackers
    private float postureSpringOffset = 0f;
    private float postureSpringVel = 0f;
    private float lastRecoilBloom = 0f;
    private float lastPressure = 0f;
    private float lastFlatSpeed = 0f;
    private float calmTimer = 5f;

    // Pure per-NPC random rolls (easy to replace with faction/unit stats later)
    private float aiAimPosture;
    private float aiBounceScale;
    private float aiNoiseSeed;
    private float aiDriftSpeed;
    private float nextWeightShiftTime;

    private void Start()
    {
        lastYRotation = npc.transform.eulerAngles.y;

        bool isPlayer = npc.controller is PlayerController
            || (PlayerController.Instance != null && PlayerController.Instance.IsPlayer(npc.transform));

        if (!isPlayer)
        {
            aiAimPosture = Random.Range(0.72f, 0.93f);
            aiBounceScale = Random.Range(0.65f, 1.35f);
            aiNoiseSeed = Random.Range(0f, 100f);
            aiDriftSpeed = Random.Range(1.2f, 2.3f);
            nextWeightShiftTime = Time.time + Random.Range(0.5f, 1.6f);

            if (npc.anim != null)
            {
                npc.anim.speed = Random.Range(0.94f, 1.06f);
            }
        }
        else
        {
            aiAimPosture = defaultAimPosture;
            aiBounceScale = 1f;
        }
    }

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        bool isPlayer = npc.controller is PlayerController;

        // --- 1. MOVEMENT ---
        float forwardSpeed = Vector3.Dot(npc.velocity, npc.transform.forward);
        float rightSpeed = Vector3.Dot(npc.velocity, npc.transform.right);
        float flatSpeed = new Vector3(npc.velocity.x, 0f, npc.velocity.z).magnitude;

        float moveDamp = npc.Aiming ? 0.05f : 0.12f;
        npc.anim.SetFloat("Speed", forwardSpeed, moveDamp, dt);
        npc.anim.SetFloat("StrafeSpeed", rightSpeed, moveDamp, dt);

        // --- 2. TURNING ---
        currentYRotation = npc.transform.eulerAngles.y;
        turnSpeed = Mathf.DeltaAngle(lastYRotation, currentYRotation) / Mathf.Max(dt, 0.0001f);
        lastYRotation = currentYRotation;

        float turnParam = Mathf.Clamp(turnSpeed / 40f, -0.5f, 0.5f);
        if (!npc.isTurnDrivenByLook)
        {
            float currentAnimTurn = npc.anim.GetFloat("Turn");
            npc.anim.SetFloat("Turn", Mathf.Lerp(currentAnimTurn, turnParam, dt * 8f));
        }

        // --- 3. POSTURE (Dynamic Human Movement) ---
        targetPosture = 1.0f;

        if (!isPlayer && npc.isRelocating)
        {
            targetPosture = Mathf.Lerp(sprintPosture, minAiSprintPostureUnderFire, npc.combatPressure);
        }
        else if (forwardSpeed > 3f)
        {
            targetPosture = sprintPosture;
        }
        else if (npc.Aiming)
        {
            targetPosture = isPlayer ? defaultAimPosture : aiAimPosture;
        }

        // Combat pressure & irregular street knee-bounce (AI ONLY)
        if (!isPlayer)
        {
            if (npc.combatPressure > 0.5f)
            {
                lockedPosture = 0.22f;
                postureHoldTimer = Random.Range(2.0f, 3.0f);
            }
            else if (npc.combatPressure > 0.12f && lockedPosture > 0.25f)
            {
                lockedPosture = Random.Range(0.42f, 0.56f);
                if (postureHoldTimer < 1.3f) postureHoldTimer = 1.3f;
            }

            if (postureHoldTimer > 0f)
            {
                postureHoldTimer -= dt;
                float sustained = npc.isRelocating
                    ? Mathf.Max(lockedPosture, minAiSprintPostureUnderFire)
                    : lockedPosture;
                targetPosture = Mathf.Min(targetPosture, sustained);
            }
            else
            {
                lockedPosture = 1.0f;
            }

            if (npc.Aiming && !npc.isCrouching)
            {
                // Irregular Perlin knee bob (faster & slightly deeper when moving or pressured)
                float energy = Mathf.Clamp01(0.35f + npc.combatPressure * 0.8f + (flatSpeed > 0.4f ? 0.35f : 0f));
                float noise = (Mathf.PerlinNoise(aiNoiseSeed, Time.time * aiDriftSpeed * (1f + energy * 0.6f)) - 0.5f) * 2f;
                targetPosture += noise * maxCombatDriftAmount * aiBounceScale * energy;

                // Occasional random foot-to-foot knee weight shift so they never look frozen
                if (Time.time >= nextWeightShiftTime)
                {
                    float shiftDir = Random.value > 0.25f ? -1f : 0.65f; // Bias toward subtle knee dips
                    postureSpringVel += shiftDir * weightShiftImpulse * aiBounceScale * Random.Range(0.7f, 1.25f);
                    nextWeightShiftTime = Time.time + Random.Range(0.55f, 1.75f);
                }
            }
        }

        if (npc.isCrouching)
        {
            targetPosture = 0.0f;
        }

        float postureLerpSpeed = (targetPosture < currentPosture) ? 14f : 6f;
        currentPosture = Mathf.Lerp(currentPosture, Mathf.Clamp01(targetPosture), dt * postureLerpSpeed);

        // --- 4. MICRO SPRING IMPULSES ---
        if (npc.combatPressure < 0.04f)
        {
            calmTimer += dt;
        }

        if (!npc.isCrouching)
        {
            // Shot bounce (Player + AI)
            if (npc.recoilBloom - lastRecoilBloom > 0.01f)
            {
                postureSpringVel -= shotBounceImpulse * aiBounceScale * Random.Range(0.85f, 1.2f);
            }

            // Hard sprint brake (Player + AI)
            float speedDrop = lastFlatSpeed - flatSpeed;
            if (speedDrop > 2.2f && flatSpeed < 1.0f)
            {
                postureSpringVel -= hardStopImpulse;
            }
            // Quick knee-plant when braking out of a combat sidestep/lunge (AI)
            else if (!isPlayer && npc.Aiming && speedDrop > 0.85f && flatSpeed < 0.6f)
            {
                postureSpringVel -= stepPlantImpulse * aiBounceScale;
            }

            // Bullet-whiz flinch & opening ambush snap-duck (AI ONLY)
            if (!isPlayer && npc.combatPressure - lastPressure > 0.06f)
            {
                if (calmTimer > 3.5f)
                {
                    // Sudden first-shot survival knee-drop (rebounds cleanly back up)
                    postureSpringVel -= ambushSnapDuckImpulse * Random.Range(0.85f, 1.15f);
                }
                else
                {
                    float strength = Mathf.Clamp01((npc.combatPressure - lastPressure) * 3.5f);
                    postureSpringVel -= aiFlinchImpulse * aiBounceScale * Mathf.Max(0.45f, strength);
                }

                calmTimer = 0f;
            }
        }

        lastRecoilBloom = npc.recoilBloom;
        lastPressure = npc.combatPressure;
        lastFlatSpeed = flatSpeed;

        float springAccel = -springStiffness * postureSpringOffset - springDamping * postureSpringVel;
        postureSpringVel += springAccel * dt;
        postureSpringOffset = Mathf.Clamp(postureSpringOffset + postureSpringVel * dt, -0.65f, 0.15f);

        float finalPosture = npc.isCrouching ? 0f : Mathf.Clamp01(currentPosture + postureSpringOffset);
        npc.currentPosture = finalPosture;
        npc.anim.SetFloat("Posture", finalPosture);

        // --- 5. RELAXATION ---
        bool isStill = Mathf.Abs(forwardSpeed) < 0.1f && Mathf.Abs(rightSpeed) < 0.1f && Mathf.Abs(turnParam) < 0.1f;

        if (isStill && finalPosture < 0.05f)
        {
            timeAtRest += dt;
        }
        else
        {
            timeAtRest = 0f;
        }

        npc.anim.SetFloat("Relaxation", Mathf.Clamp01(timeAtRest));

        // --- 6. UPPER BODY ---
        npc.anim.SetLayerWeight(1, npc.carryingGun ? 1f : 0f);
        npc.anim.SetBool("Aim", npc.Aiming);

        if (npc.weapon != null && npc.weapon.shooter != null)
        {
            npc.anim.SetInteger("WeaponType", npc.weapon.shooter.weaponType);
        }
    }
}