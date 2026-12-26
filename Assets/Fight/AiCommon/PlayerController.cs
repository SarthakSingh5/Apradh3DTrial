using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

public partial class PlayerController : NpcController
{
    [SerializeField]
    CharacterController characterController;

    private Vector2 LookInput;
    private Vector2 MoveInput;
    private bool RunInput = false;
    private Vector2 LookAngle = Vector2.zero;

    [SerializeField]
    Vector3 CameraOffset = new Vector3(0f, 1.2f, 0f);

    [SerializeField]
    Transform CameraTarget;

    [SerializeField]
    private float LookSmoothing = 5f;

    [SerializeField]
    private Vector2 LookSensitivity = Vector2.one * 0.4f;

    [SerializeField]
    float MoveSmoothing = 5f;

    NavMeshAgent agent;

    bool attacking = false;
    bool inputEnabled = true;

    #region Recoil Variables

    private float totalRecoilAppliedY = 0f;
    [SerializeField] private float recoilRecoverySpeed = 15f;
    [SerializeField] private float recoveryDelay = 0.1f;
    private float lastShotTime;

    private float totalRecoilAppliedX = 0f;
    [SerializeField] private float horizontalRecoverySpeed = 10f;

    private float currentCameraRoll = 0f;
    [SerializeField] private float rollReturnSpeed = 20f;

    #endregion

    public void SetInputEnabled(bool inputEnabled)
    {
        this.inputEnabled = inputEnabled;
        if (!inputEnabled)
        {
            MoveInput = Vector2.zero;
            LookInput = Vector2.zero;
            RunInput = false;
            attacking = false;
            npc?.NotShoot?.Invoke();
        }
    }

    public void ReleaseControlForTakeover()
    {
        SetInputEnabled(false);

        if (TryGetComponent(out PlayerInput pi))
        {
            pi.enabled = false;
        }

        if (Instance == this)
        {
            Instance = null;
        }

        enabled = false;
    }

    private void EnsureCameraReferences()
    {
        if (CameraTarget == null)
        {
            ThirdPersonCameraTarget targetObj = FindFirstObjectByType<ThirdPersonCameraTarget>();
            if (targetObj != null) CameraTarget = targetObj.transform;
        }

        if (CameraFollow == null)
        {
            CameraFollow = FindFirstObjectByType<CinemachineThirdPersonFollow>();
        }
    }

    public void SnapCameraToFacing(float yawDegrees)
    {
        EnsureCameraReferences();

        LookAngle = new Vector2(yawDegrees, 0f);
        totalRecoilAppliedX = 0f;
        totalRecoilAppliedY = 0f;
        currentCameraRoll = 0f;

        if (CameraTarget == null || npc == null) return;

        Vector3 oldPos = CameraTarget.position;
        Vector3 newPos = npc.transform.position + CameraOffset;

        CameraTarget.position = newPos;
        CameraTarget.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

        CinemachineCamera cmCam = CameraFollow != null
            ? CameraFollow.GetComponent<CinemachineCamera>()
            : FindFirstObjectByType<CinemachineCamera>();

        if (cmCam != null)
        {
            if (cmCam.Follow == null) cmCam.Follow = CameraTarget;
            cmCam.OnTargetObjectWarped(CameraTarget, newPos - oldPos);
        }
    }

    #region Input Callbacks

    void OnTestKill(InputValue input)
    {
        if (npc != null && npc.health != null)
            npc.health.Points = 0f;
    }

    void OnTestRevive(InputValue input)
    {
        if (npc != null && npc.health != null)
            npc.health.Points = npc.health.MaxPoints;
    }

    void OnMove(InputValue input)
    {
        MoveInput = input.Get<Vector2>();
    }

    void OnAim(InputValue input)
    {
        if (!inputEnabled || npc == null || !npc.Alive) return;

        aiming = !aiming;
        npc.SetAim(aiming);
    }

    void OnAttack(InputValue input)
    {
        attacking = input.isPressed;

        if (npc == null) return;

        if (!inputEnabled || !npc.Alive)
        {
            if (!attacking) npc.NotShoot?.Invoke();
            return;
        }

        if (attacking)
        {
            npc.TryShoot?.Invoke();
        }
        else
        {
            npc.NotShoot?.Invoke();
        }
    }

    void OnLook(InputValue input)
    {
        LookInput = input.Get<Vector2>();
    }

    void OnRun(InputValue input)
    {
        RunInput = input.isPressed;
    }

    void OnReload(InputValue input)
    {
        if (inputEnabled && npc != null && npc.Alive)
        {
            npc.TryReload?.Invoke();
        }
    }

    #endregion

    #region Base Class Overrides

    public override void SetNpc(Npc npc)
    {
        if (this.npc != null)
        {
            this.npc.Died -= OnPlayerDied;
        }

        base.SetNpc(npc);

        if (npc != null)
        {
            npc.Died += OnPlayerDied;

            if (characterController == null)
            {
                characterController = npc.GetComponentInParent<CharacterController>();
            }

            if (characterController == null)
            {
                Debug.LogError($"Character Controller not found on {npc.gameObject.name}");
            }

            agent = npc.GetComponentInParent<NavMeshAgent>();
            if (agent != null)
            {
                agent.enabled = false;
            }
        }
    }

    private void OnPlayerDied()
    {
        attacking = false;
        aiming = false;
        MoveInput = Vector2.zero;
        RunInput = false;
        totalRecoilAppliedX = 0f;
        totalRecoilAppliedY = 0f;
        currentCameraRoll = 0f;

        if (npc != null)
        {
            npc.SetAim(false);
            npc.NotShoot?.Invoke();
        }
    }

    private void OnDestroy()
    {
        if (npc != null)
        {
            npc.Died -= OnPlayerDied;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    #endregion

    #region Unity Callbacks

    void Start()
    {
        Instance = this;

        if (CameraTarget == null)
        {
            ThirdPersonCameraTarget targetObj = FindFirstObjectByType<ThirdPersonCameraTarget>();
            if (targetObj != null) CameraTarget = targetObj.transform;
        }

        if (CameraFollow == null)
        {
            CameraFollow = FindFirstObjectByType<CinemachineThirdPersonFollow>();
        }

        // Align camera to spawn/takeover facing direction instead of world +Z
        if (npc != null)
        {
            SnapCameraToFacing(npc.transform.eulerAngles.y);
        }
    }

    void Update()
    {
        if (npc == null) return;

        UpdateLookAngle();

        if (npc.Alive)
        {
            UpdateMovement();
            ApplyGravity();
            UpdateAiming();

            if (characterController != null && characterController.enabled)
            {
                characterController.Move(npc.velocity * Time.deltaTime);
            }
        }
    }

    void LateUpdate()
    {
        if (CameraTarget == null || npc == null) return;

        CameraTarget.position = npc.transform.position + CameraOffset;

        Quaternion targetRotation = Quaternion.Euler(-LookAngle.y, LookAngle.x, currentCameraRoll);
        CameraTarget.rotation = Quaternion.Lerp(CameraTarget.rotation, targetRotation, LookSmoothing * Time.deltaTime);
    }

    #endregion

    #region Movement and Looking Method

    void ApplyGravity()
    {
        if (characterController == null || !characterController.enabled) return;

        if (!characterController.isGrounded)
        {
            npc.velocity.y += Physics.gravity.y * Time.deltaTime;
        }
        else
        {
            npc.velocity.y = -3f;
        }
    }

    void UpdateLookAngle()
    {
        if (!inputEnabled) return;

        LookAngle.x += LookInput.x * LookSensitivity.x;
        LookAngle.y += LookInput.y * LookSensitivity.y;

        if (Mathf.Abs(LookInput.y) > 0.01f) totalRecoilAppliedY = 0f;
        if (Mathf.Abs(LookInput.x) > 0.01f) totalRecoilAppliedX = 0f;

        if (Time.time > lastShotTime + recoveryDelay)
        {
            if (totalRecoilAppliedY > 0f && Mathf.Abs(LookInput.y) < 0.01f)
            {
                float recoveryAmountY = Mathf.Min(recoilRecoverySpeed * Time.deltaTime, totalRecoilAppliedY);
                LookAngle.y -= recoveryAmountY;
                totalRecoilAppliedY -= recoveryAmountY;
            }

            if (totalRecoilAppliedX != 0f && Mathf.Abs(LookInput.x) < 0.01f)
            {
                float targetXMemory = Mathf.MoveTowards(totalRecoilAppliedX, 0f, horizontalRecoverySpeed * Time.deltaTime);
                float deltaX = totalRecoilAppliedX - targetXMemory;
                LookAngle.x -= deltaX;
                totalRecoilAppliedX = targetXMemory;
            }
        }

        currentCameraRoll = Mathf.MoveTowards(currentCameraRoll, 0f, rollReturnSpeed * Time.deltaTime);
        LookAngle.y = Mathf.Clamp(LookAngle.y, -70f, 70f);
    }

    void UpdateMovement()
    {
        if (!inputEnabled || !npc.Alive || CameraTarget == null) return;

        Vector3 forward = CameraTarget.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 motion = forward * MoveInput.y + CameraTarget.right * MoveInput.x;
        motion.y = 0f;
        motion.Normalize();

        float targetSpeed = RunInput ? npc.RunSpeed : npc.WalkSpeed;

        float velocityX = Mathf.Lerp(npc.velocity.x, motion.x * targetSpeed, Time.deltaTime * MoveSmoothing);
        float velocityZ = Mathf.Lerp(npc.velocity.z, motion.z * targetSpeed, Time.deltaTime * MoveSmoothing);

        npc.velocity = new Vector3(velocityX, npc.velocity.y, velocityZ);

        if (motion.sqrMagnitude > 0.01f && !aiming)
        {
            Quaternion targetRotation = Quaternion.LookRotation(motion);
            npc.transform.rotation = Quaternion.Lerp(npc.transform.rotation, targetRotation, MoveSmoothing * Time.deltaTime);
        }
    }

    #endregion

    public void ApplyCameraKick(float verticalKick, float horizontalKick, float rollKick)
    {
        if (npc == null || !npc.Alive || !inputEnabled) return;

        LookAngle.y += verticalKick;
        totalRecoilAppliedY += verticalKick;

        float randomHoriz = Random.Range(-horizontalKick, horizontalKick);
        LookAngle.x += randomHoriz;
        totalRecoilAppliedX += randomHoriz;

        currentCameraRoll += Random.Range(-rollKick, rollKick);

        LookAngle.y = Mathf.Clamp(LookAngle.y, -70f, 70f);
        lastShotTime = Time.time;
    }
}