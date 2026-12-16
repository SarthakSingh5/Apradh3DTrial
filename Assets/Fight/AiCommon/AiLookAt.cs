using UnityEngine;

public class AiLookAt : NpcComponent
{
    private void Update()
    {
        if (dog.targeting == null || dog.coverMovement == null) return;

        if (dog.npc.currentAimMode == AimMode.ForceLower || npc.isRelocating)
        {
            npc.SetAim(false);
            npc.canShoot = false;
            npc.canTurn = true;
            return;
        }

        if (dog.npc.currentAimMode == AimMode.ForceAim)
        {
            npc.SetAim(true);
            npc.canShoot = false;
            npc.canTurn = true;
            return;
        }

        bool isExposedAndReady = !npc.inCover || dog.coverMovement.isPeeking;
        bool hasTarget = dog.targeting.HasTarget && isExposedAndReady;

        if (!hasTarget)
        {
            npc.SetAim(false);
            npc.canShoot = false;
            npc.canTurn = true;
            return;
        }

        float walkCap = dog.config != null ? Mathf.Max(npc.WalkSpeed, dog.config.walkSpeed) : npc.WalkSpeed;
        Vector3 flatVel = new Vector3(npc.velocity.x, 0f, npc.velocity.z);
        bool isSprinting = flatVel.magnitude > (walkCap + 0.7f);

        if (isSprinting)
        {
            npc.SetAim(false);
            npc.canShoot = false;
            npc.canTurn = true;
            return;
        }

        bool inSight = dog.targeting.TargetInSight;

        npc.SetAim(true);
        npc.canShoot = inSight;
        npc.canTurn = false;
        npc.LookAt?.Invoke(dog.targeting.TargetPosition + Vector3.up * 1.5f);
    }
}