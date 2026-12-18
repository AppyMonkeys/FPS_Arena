using UnityEngine;

/// <summary>Flies straight from the launch point at the target and keeps going if it gets there without a hit.</summary>
[CreateAssetMenu(menuName = "Mech Refactor/Rocket Trajectories/Straight", fileName = "RocketTrajectory_Straight")]
public class StraightRocketTrajectory : RocketTrajectory
{
    public override void Begin(RocketFlightState state, Vector3 start, Vector3 target, Vector3 fallbackForward)
    {
        state.Start = start;
        state.Target = target;
        state.ResetProgress();
        Vector3 toTarget = target - start;
        state.Direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : fallbackForward.normalized;
    }

    public override Vector3 Step(RocketFlightState state, Vector3 position, float speed, float dt)
    {
        state.DistanceTravelled += speed * dt;
        return state.Direction * speed;
    }
}
