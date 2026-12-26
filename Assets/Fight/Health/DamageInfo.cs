using UnityEngine;

public struct DamageInfo
{
    public float Damage;
    public GameObject Attacker;
    public Vector3 HitPoint;
    public Vector3 HitForce;
    public Collider HitCollider;
    public bool IsHeadshot;

    public static implicit operator DamageInfo(float damage)
    {
        return new DamageInfo { Damage = damage };
    }
}