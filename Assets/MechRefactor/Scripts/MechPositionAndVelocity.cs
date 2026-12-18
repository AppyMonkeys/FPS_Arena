using UnityEngine;

[CreateAssetMenu(fileName = "MechPositionAndVelocity", menuName = "Scriptable Objects/MechPositionAndVelocity")]
public class MechPositionAndVelocity : ScriptableObject
{
    public Vector3 currentPlayerMechPosition = Vector3.zero;
    public Vector3 currentPlayerMechVelocity = Vector3.zero;
    public bool isGrounded = true;
    public bool isFlying = false;
}
