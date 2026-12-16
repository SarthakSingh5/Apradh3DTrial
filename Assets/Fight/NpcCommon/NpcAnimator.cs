using UnityEngine;

public class NpcAnimator : NpcComponent
{
    private float lastYRotation;
    public float targetPosture = 1.0f;
    private float currentPosture = 1.0f;
    public float currentYRotation;
    public float turnSpeed;
    private float postureHoldTimer = 0f;
    private float lockedPosture = 1.0f;

    private float timeAtRest = 0f;

    private void Start()
    {
        lastYRotation = npc.transform.eulerAngles.y;
    }

    private void LateUpdate()
    {
        // --- 1. MOVEMENT (SmoothDamp feel instead of snappy 1-frame jumps) ---
        float forwardSpeed = Vector3.Dot(npc.velocity, npc.transform.forward);
        float rightSpeed = Vector3.Dot(npc.velocity, npc.transform.right);

        npc.anim.SetFloat("Speed", forwardSpeed, 0.12f, Time.deltaTime);
        npc.anim.SetFloat("StrafeSpeed", rightSpeed, 0.12f, Time.deltaTime);

        // --- 2. TURNING (Only run here if NpcLook is NOT driving Turn) ---
        currentYRotation = npc.transform.eulerAngles.y;
        turnSpeed = Mathf.DeltaAngle(lastYRotation, currentYRotation) / Mathf.Max(Time.deltaTime, 0.0001f);
        lastYRotation = currentYRotation;

        float turnParam = Mathf.Clamp(turnSpeed / 40f, -0.5f, 0.5f);
        if (!npc.isTurnDrivenByLook)
        {
            float currentAnimTurn = npc.anim.GetFloat("Turn");
            npc.anim.SetFloat("Turn", Mathf.Lerp(currentAnimTurn, turnParam, Time.deltaTime * 8f));
        }

        // --- 3. POSTURE (Dynamic Human Movement) ---
        targetPosture = 1.0f;

        // 1. Natural human hunch when running or aiming
        if (forwardSpeed > 3f || npc.Aiming)
        {
            targetPosture = 0.85f;
        }

        bool isPlayer = npc.controller is PlayerController;

        // 2. Evaluate Pressure (ONLY FOR AI)
        if (!isPlayer)
        {
            if (npc.combatPressure > 0.5f)
            {
                lockedPosture = 0.2f; // Hard duck
                postureHoldTimer = 3.0f;
            }
            else if (npc.combatPressure > 0.1f && lockedPosture > 0.2f)
            {
                lockedPosture = 0.5f; // Moderate flinch
                if (postureHoldTimer < 1.5f)
                {
                    postureHoldTimer = 1.5f;
                }
            }
        }

        // 3. Apply the Sustain Timer (Bypassed for player)
        if (postureHoldTimer > 0f && !isPlayer)
        {
            postureHoldTimer -= Time.deltaTime;
            targetPosture = lockedPosture;
        }
        else
        {
            lockedPosture = 1.0f;
        }

        // Stand back up when not aiming (clears combat hunch/flinch out of combat)
        if (!npc.Aiming)
        {
            targetPosture = 1.0f;
        }

        // 4. Final Override: Low Cover / Manual Crouch ALWAYS wins
        if (npc.isCrouching)
        {
            targetPosture = 0.0f;
        }

        // 5. Asymmetric Lerp (Fast drop, responsive rise)
        // Note: 4f takes ~0.55s to rise from 0 to 0.85; bump to 6f-7f if pop-up feels sluggish
        float postureLerpSpeed = (targetPosture < currentPosture) ? 15f : 6f;

        currentPosture = Mathf.Lerp(currentPosture, targetPosture, Time.deltaTime * postureLerpSpeed);
        npc.currentPosture = currentPosture;
        npc.anim.SetFloat("Posture", currentPosture);

        // --- 4. RELAXATION ---
        bool isStill = Mathf.Abs(forwardSpeed) < 0.1f && Mathf.Abs(rightSpeed) < 0.1f && Mathf.Abs(turnParam) < 0.1f;

        if (isStill && currentPosture < 0.05f)
        {
            timeAtRest += Time.deltaTime;
        }
        else
        {
            timeAtRest = 0f;
        }

        float relaxationParam = Mathf.Clamp01(timeAtRest);
        npc.anim.SetFloat("Relaxation", relaxationParam);


        // --- 5. UPPER BODY ---
        if (npc.carryingGun)
        {
            npc.anim.SetLayerWeight(1, 1f);
        }
        else
        {
            npc.anim.SetLayerWeight(1, 0f);
        }

        npc.anim.SetBool("Aim", npc.Aiming);

        // NULL CHECK FIX: Only set the integer if the modular weapon is fully loaded
        if (npc.weapon != null && npc.weapon.shooter != null)
        {
            npc.anim.SetInteger("WeaponType", npc.weapon.shooter.weaponType);
        }
    }
}