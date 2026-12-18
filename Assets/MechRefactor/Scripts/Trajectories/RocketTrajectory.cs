using UnityEngine;

/// <summary>
/// A rocket flight path. Assets hold settings only and are shared by every rocket that uses them; anything that
/// differs per rocket (its random roll, where it is along the path) lives in that rocket's
/// <see cref="RocketFlightState"/>.
///
/// The projectile calls <see cref="Begin"/> when flight starts (and while hovering, to know which way to face), then
/// <see cref="Step"/> every FixedUpdate and sets its Rigidbody velocity to the result, so collisions keep working.
/// </summary>
public abstract class RocketTrajectory : ScriptableObject
{
    /// <summary>
    /// Sets up <paramref name="state"/> for a flight from <paramref name="start"/> to <paramref name="target"/>,
    /// including <see cref="RocketFlightState.Direction"/> (the initial heading). Must be repeatable: called again
    /// with the same state and endpoints, it gives the same path (use the state's pre-rolled random values, not
    /// Random). <paramref name="fallbackForward"/> is used when start and target coincide.
    /// </summary>
    public abstract void Begin(RocketFlightState state, Vector3 start, Vector3 target, Vector3 fallbackForward);

    /// <summary>
    /// Advances the flight by <paramref name="dt"/> at <paramref name="speed"/> and returns the velocity that takes
    /// the rocket from <paramref name="position"/> to its next point on the path.
    /// </summary>
    public abstract Vector3 Step(RocketFlightState state, Vector3 position, float speed, float dt);
}

/// <summary>Per-rocket flight data used by <see cref="RocketTrajectory"/> implementations. Reused across launches.</summary>
public class RocketFlightState
{
    public const int ArcSamples = 16;

    /// <summary>Two random values in 0..1, rolled once per launch so the path is stable while hovering.</summary>
    public float RandomA, RandomB;

    public Vector3 Start, Target;
    /// <summary>Current heading (unit vector). Set by Begin to the initial heading.</summary>
    public Vector3 Direction;
    /// <summary>Distance flown along the path so far, in metres.</summary>
    public float DistanceTravelled;
    /// <summary>True once the rocket has reached the end of the path and is coasting straight on.</summary>
    public bool PastEnd;

    // Curve data for trajectories that need it (control points and a cumulative arc-length table).
    public Vector3 Control0, Control1;
    public float PathLength;
    public readonly float[] ArcLengths = new float[ArcSamples + 1];

    public void RollRandom()
    {
        RandomA = Random.value;
        RandomB = Random.value;
    }

    public void ResetProgress()
    {
        DistanceTravelled = 0f;
        PastEnd = false;
    }
}
