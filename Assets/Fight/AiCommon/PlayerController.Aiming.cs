using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Cinemachine;

public partial class PlayerController
{
	public static PlayerController Instance { get; private set; }

	[Header("Camera")]
	[SerializeField] CinemachineThirdPersonFollow CameraFollow;
	[SerializeField] float CameraAimSmoothness = 5f;

	[Header("Camera Regular Mode")]
	[SerializeField] private Vector3 CamShoulderOffset = Vector3.zero;
	[SerializeField] private float CamVerticalArmLength = 0.5f;
	[SerializeField] private float CamDistance = 3.5f;

	[Header("Camera Aiming Mode")]
	[SerializeField] private float CamAimVerticalArmLength = 0.4f;
	[SerializeField] private float CamAimDistance = 1.3f;
	[SerializeField] private Vector3 CamAimShoulderOffset = new Vector3(0.75f, 0f, 0f);

	[Header("Aim Raycast")]
	[SerializeField] private LayerMask aimLayerMask = ~0; // Uncheck Player & Bullet layers in Inspector!
	[SerializeField] private float maxAimDistance = 150f;

	bool aiming = false;
	public bool Aiming => aiming;
	public Vector3 CurrentAimPoint { get; private set; }



	public bool IsPlayer(Transform ownerTransform)
	{
		if (npc == null || ownerTransform == null) return false;
		return ownerTransform == npc.transform
			|| ownerTransform.IsChildOf(npc.transform)
			|| npc.transform.IsChildOf(ownerTransform);
	}

	public Vector3 GetCrosshairAimPoint(Vector3 muzzlePos)
	{
		Camera cam = Camera.main;
		if (cam == null) return CurrentAimPoint;

		Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
		Vector3 targetPoint = ray.GetPoint(maxAimDistance);

		if (Physics.Raycast(ray, out RaycastHit hit, maxAimDistance, aimLayerMask, QueryTriggerInteraction.Ignore))
		{
			// Guard: only accept hits physically in front of the muzzle (prevents backwards shots near walls)
			Vector3 toHit = (hit.point - muzzlePos).normalized;
			if (Vector3.Dot(toHit, cam.transform.forward) > 0.25f)
			{
				targetPoint = hit.point;
			}
		}

		return targetPoint;
	}

	void UpdateAiming()
	{
		if (aiming)
		{
			Camera cam = Camera.main;
			if (cam != null)
			{
				Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
				CurrentAimPoint = Physics.Raycast(ray, out RaycastHit hit, maxAimDistance, aimLayerMask, QueryTriggerInteraction.Ignore)
					? hit.point
					: ray.GetPoint(maxAimDistance);

				npc.LookAt(CurrentAimPoint);
			}
		}

		Vector3 targetShoulderOffset = aiming ? CamAimShoulderOffset : CamShoulderOffset;
		float targetCamDistance = aiming ? CamAimDistance : CamDistance;
		float targetVerticalArmLength = aiming ? CamAimVerticalArmLength : CamVerticalArmLength;

		float t = CameraAimSmoothness * Time.deltaTime;

		if (CameraFollow == null) return;

		if (Mathf.Abs(CameraFollow.CameraDistance - targetCamDistance) <= 0.05f)
		{
			CameraFollow.ShoulderOffset = targetShoulderOffset;
			CameraFollow.CameraDistance = targetCamDistance;
			CameraFollow.VerticalArmLength = targetVerticalArmLength;
		}
		else
		{
			CameraFollow.ShoulderOffset = Vector3.Lerp(CameraFollow.ShoulderOffset, targetShoulderOffset, t);
			CameraFollow.CameraDistance = Mathf.Lerp(CameraFollow.CameraDistance, targetCamDistance, t);
			CameraFollow.VerticalArmLength = Mathf.Lerp(CameraFollow.VerticalArmLength, targetVerticalArmLength, t);
		}
	}
}