using UnityEngine;
using UnityEngine.AI;

public class NpcHealth : NpcComponent, IDamageable, IHealth
{
    [SerializeField] protected float points = 100.0f;
    [SerializeField] protected float maxPoints = 100.0f;

    protected bool alive = true;
    public bool Alive => alive;
    public DamageInfo LastDamageInfo { get; private set; }

    public float Points
    {
        get => points;
        set
        {
            points = Mathf.Clamp(value, 0f, maxPoints);

            if (alive && points <= 0f)
            {
                alive = false;
                ShutdownOnDeath();
                npc.Died?.Invoke();
                npc.velocity = Vector3.zero;
            }
            else if (!alive && points > 0f)
            {
                alive = true;
                RestoreOnRevive();
                npc.Revived?.Invoke();
            }
        }
    }

    public float MaxPoints
    {
        get => maxPoints;
        set
        {
            maxPoints = Mathf.Max(value, 1f);
            points = Mathf.Min(points, maxPoints);
        }
    }

    public override void SetNpc(Npc npc)
    {
        base.SetNpc(npc);
        if (npc != null)
        {
            npc.health = this;
        }
    }

    // Used at battle start (GangsterCard max HP) and during Ad-Takeover (inheriting ally's remaining HP)
    public void ResetHealth(float newMaxHp, float currentHp = -1f)
    {
        maxPoints = Mathf.Max(1f, newMaxHp);
        float targetHp = currentHp < 0f ? maxPoints : Mathf.Clamp(currentHp, 1f, maxPoints);

        if (!alive)
        {
            Points = targetHp; // Triggers revive cleanly
        }
        else
        {
            points = targetHp;
        }
    }

    public void Damage(DamageInfo damageInfo)
    {
        if (!alive || damageInfo.Damage <= 0f) return;

        LastDamageInfo = damageInfo;
        Points -= damageInfo.Damage;

        if (!alive) return;

        // Notify AI systems when damaged while alive
        if (dog != null && dog.coverMovement != null && npc.inCover)
        {
            dog.coverMovement.OnTakeDamageInCover();
        }

        if (damageInfo.Attacker != null)
        {
            TeamBlackboard.NotifyDamage(
                npc.gameObject,
                damageInfo.Attacker,
                damageInfo.Attacker.transform.position,
                isDirectHit: true
            );
        }
    }

    private void ShutdownOnDeath()
    {
        if (npc == null) return;

        // 1. Immediately stop firing, aiming, and locomotion flags
        npc.NotShoot?.Invoke();
        npc.SetAim(false);
        npc.SetReload(false);
        npc.canShoot = false;
        npc.canMove = false;
        npc.canTurn = false;
        npc.inCover = false;
        npc.isCrouching = false;
        npc.isRelocating = false;
        npc.isPanicking = false;
        npc.combatPressure = 0f;

        // 2. Shut down AI brain cleanly (releases cover, flank, pin, and ambush slots)
        if (dog != null)
        {
            if (dog.stateMachine != null)
            {
                dog.stateMachine.GetState(dog.stateMachine.currentState)?.Exit(dog);
            }

            dog.fireDirector?.StopDirector();
            dog.coverMovement?.StopHiding(dog);

            if (dog.targeting != null) dog.targeting.enabled = false;
            if (dog.sensor != null) dog.sensor.enabled = false;
            if (dog.coverMovement != null) dog.coverMovement.enabled = false;

            dog.enabled = false;
        }

        // 3. Disable NavMeshAgent & any NavMeshObstacle BEFORE ragdoll physics wake up
        NavMeshAgent agent = npc.GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.ResetPath();
            }
            agent.enabled = false;
        }

        NavMeshObstacle obstacle = npc.GetComponent<NavMeshObstacle>();
        if (obstacle != null)
        {
            obstacle.enabled = false;
        }

        // 4. Report death to TeamBlackboard (creates fatal-funnel danger zone + ally revenge snap)
        TeamIdentifier teamId = npc.GetComponentInChildren<TeamIdentifier>(true);
        if (teamId != null)
        {
            TeamBlackboard.ReportAllyDeath(teamId.team, npc.transform.position, LastDamageInfo.Attacker);
        }
    }

    private void RestoreOnRevive()
    {
        if (npc == null) return;

        npc.canTurn = true;

        if (dog != null)
        {
            NavMeshAgent agent = npc.GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = true;

            if (dog.sensor != null) dog.sensor.enabled = true;
            if (dog.targeting != null) dog.targeting.enabled = true;
            if (dog.coverMovement != null) dog.coverMovement.enabled = true;

            dog.enabled = true;
            dog.fireDirector?.StartDirector(dog);
            dog.stateMachine?.ChangeState(dog.initialState);
        }
    }

    #region Testing Methods

    [ContextMenu("Test Kill")]
    void TestKill() => Points = 0f;

    [ContextMenu("Test Revive")]
    void TestRevive() => Points = maxPoints;

    [ContextMenu("Test Damage")]
    void TestDamage() => Damage(25f);

    #endregion
}