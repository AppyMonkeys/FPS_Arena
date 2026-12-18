using UnityEngine;
using System.Collections.Generic;

public class MechCameraController : MonoBehaviour
{
    [Header("Rotation")]
    public float RotationSpeed = 3f;
    public float RotationSharpness = 20f;
    public float MinVerticalAngle = -80f;
    public float MaxVerticalAngle = 80f;
    public bool InvertX;
    public bool InvertY;

    private Transform Transform;
    private float _yaw;
    private float _pitch;

    private void Awake()
    {
        Transform = this.transform;

        // Seed yaw/pitch from whatever rotation the transform starts with,
        // normalised so the clamps below don't eat an equivalent negative angle.
        Vector3 e = Transform.rotation.eulerAngles;
        _pitch = Mathf.DeltaAngle(0f, e.x);
        _yaw   = Mathf.DeltaAngle(0f, e.y);
    }

    public void UpdateWithInput(float deltaTime, Vector3 rotationInput)
    {
        if (InvertX) rotationInput.x = -rotationInput.x;
        if (InvertY) rotationInput.y = -rotationInput.y;

        _yaw   += rotationInput.x * RotationSpeed;
        _pitch -= rotationInput.y * RotationSpeed;
        _pitch = Mathf.Clamp(_pitch, MinVerticalAngle, MaxVerticalAngle);

        Quaternion targetRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        Transform.rotation = Quaternion.Slerp(
            Transform.rotation,
            targetRotation,
            1f - Mathf.Exp(-RotationSharpness * deltaTime));
    }
}
