using System.Collections;
using UnityEngine;

public enum AiFireIntent
{
    CeaseFire,
    DirectFire,
    SuppressLKP,
    HoldAngle
}

public class AiFireDirector : MonoBehaviour
{
    private Coroutine shootCoroutine;
    private Dog dog;
    private bool combatEngaged = false;
    private bool wakeUpForPeek = false;

    public AiFireIntent CurrentIntent { get; private set; } = AiFireIntent.CeaseFire;
    public bool IsSuppressing => combatEngaged && CurrentIntent == AiFireIntent.SuppressLKP;
    public bool TargetSprintedAway { get; private set; }

    // Last-seen target speed tracking (strictly while TargetInSight == true, no wallhacks)
    private Vector3 lastSeenTargetPos;
    private bool hasLastSeenPos;
    private float smoothedTargetSpeed;

    // Occluded-target one-and-done suppression state
    private float occludedExposeTimer;
    private float occludedDecisionDelay;
    private float suppressTimeRemaining;
    private bool resolvedOccludedRoll;
    private bool holdsPinSlot;

    public void SetCombatEngagement(Dog owner, bool engaged)
    {
        dog = owner;
        combatEngaged = engaged;

        if (!engaged)
        {
            ClearOcclusionState();
            CurrentIntent = AiFireIntent.CeaseFire;
        }
        else
        {
            ResetForFreshSight();
        }
    }

    public void StartDirector(Dog dog)
    {
        this.dog = dog;
        wakeUpForPeek = false;
        if (shootCoroutine == null)
            shootCoroutine = StartCoroutine(ShootingRoutine());
    }

    public void StopDirector()
    {
        if (shootCoroutine != null)
        {
            StopCoroutine(shootCoroutine);
            shootCoroutine = null;
        }
        if (dog != null)
        {
            dog.npc.NotShoot?.Invoke();
        }
    }

    public void NotifyPeekStarted()
    {
        wakeUpForPeek = true;
    }

    private void OnDisable()
    {
        ReleasePinSlotIfHeld();
    }

    private void Update()
    {
        if (!combatEngaged || dog == null || dog.targeting == null || !dog.targeting.HasTarget)
        {
            if (holdsPinSlot) ReleasePinSlotIfHeld();
            CurrentIntent = AiFireIntent.CeaseFire;
            return;
        }

        // 1. TARGET VISIBLE -> DirectFire + track target velocity before sight breaks
        if (dog.targeting.TargetInSight)
        {
            Vector3 currentPos = dog.targeting.TargetPosition;
            if (hasLastSeenPos && Time.deltaTime > 0.0001f)
            {
                Vector3 delta = currentPos - lastSeenTargetPos;
                delta.y = 0f;
                float instSpeed = delta.magnitude / Time.deltaTime;
                smoothedTargetSpeed = Mathf.Lerp(smoothedTargetSpeed, instSpeed, 1f - Mathf.Exp(-8f * Time.deltaTime));
            }
            lastSeenTargetPos = currentPos;
            hasLastSeenPos = true;

            if (CurrentIntent != AiFireIntent.DirectFire || resolvedOccludedRoll || holdsPinSlot)
            {
                ResetForFreshSight();
            }

            CurrentIntent = AiFireIntent.DirectFire;
            return;
        }

        // 2. TARGET OCCLUDED -> Check if target sprinted away on last visible frame
        TargetSprintedAway = smoothedTargetSpeed > 4.2f;

        // While tucked safely behind cover or sprinting/relocating, hold off deciding until exposed
        bool isExposedAndReady = (!dog.npc.inCover || (dog.coverMovement != null && dog.coverMovement.isPeeking))
            && !dog.npc.isRelocating;

        if (!isExposedAndReady)
        {
            if (CurrentIntent == AiFireIntent.SuppressLKP)
            {
                // Pause suppression while ducking back behind own cover
                CurrentIntent = AiFireIntent.CeaseFire;
                ReleasePinSlotIfHeld();
            }
            return;
        }

        // Active suppression window countdown
        if (CurrentIntent == AiFireIntent.SuppressLKP)
        {
            suppressTimeRemaining -= Time.deltaTime;
            if (suppressTimeRemaining <= 0f || IsLowAmmoOrReloading() || HasCloseWallInFront())
            {
                ReleasePinSlotIfHeld();
                CurrentIntent = AiFireIntent.HoldAngle;
            }
            return;
        }

        // Already ran our one-and-done roll for this lost-sight event
        if (resolvedOccludedRoll)
        {
            CurrentIntent = AiFireIntent.HoldAngle;
            return;
        }

        // Brief human reaction delay before deciding SuppressLKP vs HoldAngle
        occludedExposeTimer += Time.deltaTime;
        if (occludedExposeTimer < occludedDecisionDelay)
        {
            CurrentIntent = AiFireIntent.HoldAngle;
            return;
        }

        resolvedOccludedRoll = true;
        TryBeginSuppression();
    }

    private void TryBeginSuppression()
    {
        if (TargetSprintedAway || IsLowAmmoOrReloading() || dog.targeting.TargetDistance > 26f)
        {
            CurrentIntent = AiFireIntent.HoldAngle;
            return;
        }

        // Don't shoot into a wall right in front of our own face
        if (HasCloseWallInFront())
        {
            CurrentIntent = AiFireIntent.HoldAngle;
            return;
        }

        TeamIdentifier myTeam = dog.targeting.MyTeam;
        int agentId = dog.targeting.GetInstanceID();

        // If a teammate is already covering/reloading nearby, bias strongly toward suppressing
        float baseSuppress = dog.config != null ? dog.config.suppressChance : 0.55f;
        bool buddyNeedsCover = myTeam != null && TeamBlackboard.HasCoverRequestNear(myTeam.team, dog.targeting.TargetPosition);
        float suppressChance = buddyNeedsCover ? Mathf.Max(baseSuppress, 0.85f) : baseSuppress;

        if (Random.value > suppressChance)
        {
            CurrentIntent = AiFireIntent.HoldAngle;
            return;
        }

        if (myTeam != null && !TeamBlackboard.TryClaimPinSlot(myTeam.team, agentId, dog.targeting.TargetPosition))
        {
            CurrentIntent = AiFireIntent.HoldAngle;
            return;
        }

        holdsPinSlot = true;
        CurrentIntent = AiFireIntent.SuppressLKP;
        suppressTimeRemaining = Random.Range(2.0f, 3.2f);
    }

    private bool HasCloseWallInFront()
    {
        if (dog == null || dog.coverMovement == null) return false;

        Vector3 eyePos = dog.npc.transform.position + Vector3.up * 1.45f;
        Vector3 lkp = dog.targeting.TargetPosition + Vector3.up * 1.35f;
        Vector3 dir = lkp - eyePos;
        float dist = dir.magnitude;
        if (dist < 2.5f) return false;

        if (Physics.Raycast(eyePos, dir / dist, out RaycastHit hit, dist, dog.coverMovement.VisionBlockingLayers, QueryTriggerInteraction.Ignore))
        {
            // Blocked right in front of the AI -> abort suppression
            if (hit.distance < 2.6f) return true;
        }
        return false;
    }

    private bool IsLowAmmoOrReloading()
    {
        if (dog == null || dog.npc.weapon == null || dog.npc.weapon.shooter == null) return true;
        FireModeState state = dog.npc.weapon.state;
        Shooter shooter = dog.npc.weapon.shooter;
        if (state.isReloading) return true;
        return shooter.magSize > 0 && (state.currAmmo / shooter.magSize) <= 0.2f;
    }

    private void ResetForFreshSight()
    {
        ReleasePinSlotIfHeld();
        occludedExposeTimer = 0f;
        occludedDecisionDelay = Random.Range(0.30f, 0.65f);
        suppressTimeRemaining = 0f;
        resolvedOccludedRoll = false;
        TargetSprintedAway = false;
    }

    private void ClearOcclusionState()
    {
        ResetForFreshSight();
        hasLastSeenPos = false;
        smoothedTargetSpeed = 0f;
    }

    private void ReleasePinSlotIfHeld()
    {
        if (holdsPinSlot && dog != null && dog.targeting != null && dog.targeting.MyTeam != null)
        {
            TeamBlackboard.ReleasePinSlot(dog.targeting.MyTeam.team, dog.targeting.GetInstanceID());
        }
        holdsPinSlot = false;
    }

    private IEnumerator ShootingRoutine()
    {
        while (true)
        {
            if (!CanFireNow())
            {
                yield return null;
                continue;
            }

            Shooter shooter = dog.npc.weapon.shooter;

            // Brief human aim-settle beat when popping out of cover
            if (wakeUpForPeek)
            {
                wakeUpForPeek = false;
                float settle = Random.Range(shooter.aiAimSettleMin, shooter.aiAimSettleMax);
                yield return WaitInterruptible(settle, allowPeekInterrupt: false);
                if (!CanFireNow()) continue;
            }

            bool suppressingNow = IsSuppressing;
            bool startedPanicking = dog.npc.isPanicking && !suppressingNow;
            int shots = suppressingNow
                ? Random.Range(2, 5)
                : GetBurstLength(shooter, startedPanicking);

            // --- FIRE BURST ---
            for (int i = 0; i < shots; i++)
            {
                if (!CanFireNow()) break;
                if (startedPanicking && !dog.npc.isPanicking && i >= 5) break;

                float directorBloom = EvaluateBurstBloom(shooter, i, dog.npc.isPanicking);
                if (suppressingNow) directorBloom *= 1.25f;
                dog.npc.currentBloom = Mathf.Max(dog.npc.currentBloom, directorBloom);

                dog.npc.TryShoot?.Invoke();
                yield return null;
                dog.npc.NotShoot?.Invoke();

                float mechanicalWait = Mathf.Max(0f, dog.npc.weapon.state.nextFireTime - Time.time);
                float humanDelay = (!dog.npc.isPanicking && shooter.aiExtraShotDelayMax > 0f)
                    ? Random.Range(shooter.aiExtraShotDelayMin, shooter.aiExtraShotDelayMax)
                    : 0f;

                yield return WaitInterruptible(mechanicalWait + humanDelay, allowPeekInterrupt: false);
            }

            // --- BETWEEN-BURST PAUSE ---
            float pause = dog.npc.isPanicking
                ? shooter.aiPanicPause
                : Random.Range(shooter.aiBurstPauseMin, shooter.aiBurstPauseMax);

            if (suppressingNow)
            {
                pause = Random.Range(0.45f, 0.85f);
            }
            else if (dog.targeting.MyTeam != null
                && TeamBlackboard.HasCoverRequestNear(dog.targeting.MyTeam.team, dog.targeting.TargetPosition))
            {
                // Buddy is reloading or heavily pinned -> double fire tempo to cover them
                pause *= 0.45f;
            }

            yield return WaitInterruptible(pause, allowPeekInterrupt: true);
        }
    }

    private bool CanFireNow()
    {
        if (dog == null || dog.npc.weapon == null || dog.npc.weapon.shooter == null)
            return false;

        FireModeState state = dog.npc.weapon.state;
        bool hasFirePermission = dog.targeting.TargetInSight || IsSuppressing;

        return dog.npc.canShoot
            && hasFirePermission
            && !state.isReloading
            && state.currAmmo > 0f;
    }

    private int GetBurstLength(Shooter shooter, bool panicking)
    {
        if (panicking) return shooter.aiPanicMaxShots;

        float dist = Vector3.Distance(dog.npc.transform.position, dog.targeting.TargetPosition);
        float distT = Mathf.InverseLerp(shooter.aiCloseRange, shooter.aiLongRange, dist);

        int minShots = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(shooter.aiCloseMinShots, shooter.aiFarMinShots, distT)));
        int maxShots = Mathf.Max(minShots, Mathf.RoundToInt(Mathf.Lerp(shooter.aiCloseMaxShots, shooter.aiFarMaxShots, distT)));

        return Random.Range(minShots, maxShots + 1);
    }

    private float EvaluateBurstBloom(Shooter shooter, int shotIndex, bool panicking)
    {
        float bloom;
        int dialShots = Mathf.Max(1, shooter.aiShotsToDialIn);

        if (shotIndex < dialShots)
        {
            float t = (dialShots > 1) ? (float)shotIndex / (dialShots - 1) : 1f;
            bloom = Mathf.Lerp(shooter.aiOpeningBloom, shooter.aiAccurateBloom, t);
        }
        else
        {
            int recoilShots = shotIndex - (dialShots - 1);
            bloom = Mathf.Min(
                shooter.aiMaxRecoilBloom,
                shooter.aiAccurateBloom + (recoilShots * shooter.aiRecoilClimbPerShot)
            );
        }

        if (panicking) bloom *= 1.4f;
        return bloom;
    }

    private IEnumerator WaitInterruptible(float duration, bool allowPeekInterrupt)
    {
        float timer = 0f;
        while (timer < duration)
        {
            if (allowPeekInterrupt && wakeUpForPeek) yield break;
            timer += Time.deltaTime;
            yield return null;
        }
    }
}