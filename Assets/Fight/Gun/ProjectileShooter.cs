using UnityEngine;

[CreateAssetMenu(fileName = "Shooter", menuName = "Gun/Shooter/Projectile")]
public class ProjectileShooter : Shooter
{
    public override void Shoot(Transform muzzle, float bloom, Transform ownerTransform)
    {
        Quaternion baseRotation = muzzle.rotation;

        if (PlayerController.Instance != null && PlayerController.Instance.IsPlayer(ownerTransform))
        {
            Vector3 targetPoint = PlayerController.Instance.GetCrosshairAimPoint(muzzle.position);
            Vector3 dirToTarget = (targetPoint - muzzle.position).normalized;

            if (dirToTarget.sqrMagnitude > 0.001f)
            {
                baseRotation = Quaternion.LookRotation(dirToTarget);
            }
        }

        for (int i = 0; i < bulletsPerShot; i++)
        {
            Vector2 spread = Random.insideUnitCircle * bloom * spreadMultiplier;
            Quaternion spreadRotation = Quaternion.Euler(spread.x, spread.y, 0f);
            Quaternion finalRotation = baseRotation * spreadRotation;

            GameObject currentBullet = Instantiate(bullet, muzzle.position, finalRotation);

            Bullet bulletScript = currentBullet.GetComponent<Bullet>();
            bulletScript.shooter = this;
            bulletScript.dir = finalRotation * Vector3.forward;
            bulletScript.ownerTransform = ownerTransform;

            Rigidbody rb = currentBullet.GetComponent<Rigidbody>();
            rb.AddForce(bulletScript.dir * bulletVelocity, ForceMode.Impulse);
        }
    }
}