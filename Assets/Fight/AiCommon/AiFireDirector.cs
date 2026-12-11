using System.Collections;
using UnityEngine;

public class AiFireDirector : MonoBehaviour
{
    private Coroutine shootCoroutine;
    private Dog dog;
    private bool wakeUpForPeek = false;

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

            bool startedPanicking = dog.npc.isPanicking;
            int shots = GetBurstLength(shooter, startedPanicking);

            // --- FIRE BURST ---
            for (int i = 0; i < shots; i++)
            {
                if (!CanFireNow()) break;
                if (startedPanicking && !dog.npc.isPanicking && i >= 5) break;

                float directorBloom = EvaluateBurstBloom(shooter, i, dog.npc.isPanicking);
                dog.npc.currentBloom = Mathf.Max(dog.npc.currentBloom, directorBloom);

                // Inline trigger pull (works for both FireModeAuto & FireModeSemi, 0 GC)
                dog.npc.TryShoot?.Invoke();
                yield return null;
                dog.npc.NotShoot?.Invoke();

                // Sync to true gun RPM via nextFireTime + human semi-auto cadence
                float mechanicalWait = Mathf.Max(0f, dog.npc.weapon.state.nextFireTime - Time.time);
                float humanDelay = (!dog.npc.isPanicking && shooter.aiExtraShotDelayMax > 0f)
                    ? Random.Range(shooter.aiExtraShotDelayMin, shooter.aiExtraShotDelayMax)
                    : 0f;

                yield return WaitInterruptible(mechanicalWait + humanDelay, allowPeekInterrupt: false);
            }

            // --- BETWEEN-BURST PAUSE (Wakes immediately on a fresh cover peek) ---
            float pause = dog.npc.isPanicking
                ? shooter.aiPanicPause
                : Random.Range(shooter.aiBurstPauseMin, shooter.aiBurstPauseMax);

            yield return WaitInterruptible(pause, allowPeekInterrupt: true);
        }
    }

    private bool CanFireNow()
    {
        if (dog == null || dog.npc.weapon == null || dog.npc.weapon.shooter == null)
            return false;

        FireModeState state = dog.npc.weapon.state;
        return dog.npc.canShoot
            && dog.targeting.TargetInSight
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
            // Shot 0 warns near the target, tightening into accurateBloom
            float t = (dialShots > 1) ? (float)shotIndex / (dialShots - 1) : 1f;
            bloom = Mathf.Lerp(shooter.aiOpeningBloom, shooter.aiAccurateBloom, t);
        }
        else
        {
            // Sustained spray recoil climb (makes SMG/AR mag-dumps feel wild)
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