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
        float runCap = dog.config != null ? Mathf.Max(npc.RunSpeed, dog.config.runSpeed) : npc.RunSpeed;
        float sprintCutoff = Mathf.Lerp(walkCap, runCap, 0.78f);
        bool isSprinting = flatVel.magnitude > sprintCutoff;

        if (isSprinting)
        {
            npc.SetAim(false);
            npc.canShoot = false;
            npc.canTurn = true;
            return;
        }

        bool inSight = dog.targeting.TargetInSight;
        bool suppressing = !inSight && dog.fireDirector != null && dog.fireDirector.IsSuppressing;

        npc.SetAim(true);
        npc.canShoot = inSight || suppressing;
        npc.canTurn = false;

        float aimHeight = suppressing ? 1.35f : 1.5f;
        npc.LookAt?.Invoke(dog.targeting.TargetPosition + Vector3.up * aimHeight);
    }
}