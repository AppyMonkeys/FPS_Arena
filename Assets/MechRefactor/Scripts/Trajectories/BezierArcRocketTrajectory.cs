using UnityEngine;

/// <summary>
/// Flies a quadratic Bézier curve from the launch point to the target. The curve's control point sits above the
/// midpoint (and optionally off to one side) by a random fraction of the distance, so a salvo fans out and then
/// converges on the target, and the arc keeps the same shape at any range. The rocket ends exactly on the target
/// point; if nothing was hit there it carries on along the curve's final direction.
/// </summary>
[CreateAssetMenu(menuName = "Mech Refactor/Rocket Trajectories/Bezier Arc", fileName = "RocketTrajectory_BezierArc")]
public class BezierArcRocketTrajectory : RocketTrajectory
{
    [Tooltip("Arc height as a fraction of the distance to the target, picked per rocket between these two values.")]
    [SerializeField] private Vector2 _heightFraction = new Vector2(0.15f, 0.35f);
    [Tooltip("Sideways bend as a fraction of the distance, picked per rocket between -this and +this.")]
    [Range(0f, 1f)] [SerializeField] private float _sideFraction = 0.25f;
    [Tooltip("Where along the shot the arc is highest: 0.25 = a quarter of the way to the target (steep climb off " +
             "the mech, long dive in), 0.5 = halfway, 0.75 = late (long climb, steep drop onto the target).")]
    [Range(0.25f, 0.75f)] [SerializeField] private float _peakPosition = 0.5f;
    [Tooltip("Caps the height and sideways bend, in metres, so very long shots don't arc absurdly high.")]
    [Min(0f)] [SerializeField] private float _maxOffset = 40f;
    [Tooltip("Arc 'up', normally world up. Shots aimed nearly along this direction bend sideways instead.")]
    [SerializeField] private Vector3 _arcUp = Vector3.up;

    public override void Begin(RocketFlightState state, Vector3 start, Vector3 target, Vector3 fallbackForward)
    {
        state.Start = start;
        state.Target = target;
        state.ResetProgress();

        Vector3 toTarget = target - start;
        float distance = toTarget.magnitude;
        Vector3 forward = distance > 0.001f ? toTarget / distance : fallbackForward.normalized;

        // "Up" for the arc, made perpendicular to the shot. If the shot is almost straight up or down, any
        // perpendicular will do.
        Vector3 up = Vector3.ProjectOnPlane(_arcUp.sqrMagnitude > 0f ? _arcUp.normalized : Vector3.up, forward);
        if (up.sqrMagnitude < 0.0001f)
        {
            up = Vector3.ProjectOnPlane(Vector3.forward, forward);
            if (up.sqrMagnitude < 0.0001f) up = Vector3.ProjectOnPlane(Vector3.right, forward);
        }
        up.Normalize();
        Vector3 side = Vector3.Cross(forward, up);

        float height = Mathf.Min(_maxOffset, distance * Mathf.Lerp(_heightFraction.x, _heightFraction.y, state.RandomA));
        float bend = Mathf.Clamp(distance * _sideFraction * (state.RandomB * 2f - 1f), -_maxOffset, _maxOffset);
        // A quadratic Bézier is highest at its halfway parameter (t = 0.5), where it reaches half the control point's
        // offset (hence × 2) and lies (2p + 1) / 4 of the way along the shot when the control point sits at fraction
        // p. Solving for the chosen peak position gives p = 2 × peak − 0.5 (0 at peak 0.25, 1 at peak 0.75).
        float controlAlong = 2f * Mathf.Clamp(_peakPosition, 0.25f, 0.75f) - 0.5f;
        state.Control0 = Vector3.LerpUnclamped(start, target, controlAlong) + (up * height + side * bend) * 2f;

        BuildArcLengthTable(state);
        state.Direction = Tangent(state, 0f);
    }

    public override Vector3 Step(RocketFlightState state, Vector3 position, float speed, float dt)
    {
        state.DistanceTravelled += speed * dt;
        if (state.PastEnd || state.DistanceTravelled >= state.PathLength)
        {
            // End of the curve: coast on along its final direction until something is hit or time runs out.
            if (!state.PastEnd)
            {
                state.PastEnd = true;
                state.Direction = Tangent(state, 1f);
            }
            return state.Direction * speed;
        }

        // Velocity that lands exactly on the next point, so the rocket follows the curve instead of drifting.
        Vector3 next = Evaluate(state, TimeAtDistance(state, state.DistanceTravelled));
        Vector3 velocity = (next - position) / dt;
        if (velocity.sqrMagnitude > 0.0001f)
        {
            state.Direction = velocity.normalized;
        }
        return velocity;
    }

    private static Vector3 Evaluate(RocketFlightState s, float t)
    {
        float u = 1f - t;
        return u * u * s.Start + 2f * u * t * s.Control0 + t * t * s.Target;
    }

    private static Vector3 Tangent(RocketFlightState s, float t)
    {
        Vector3 d = 2f * (1f - t) * (s.Control0 - s.Start) + 2f * t * (s.Target - s.Control0);
        return d.sqrMagnitude > 0.0001f ? d.normalized : (s.Target - s.Start).normalized;
    }

    /// <summary>
    /// Cumulative length at evenly spaced t, so the rocket can be moved by distance (keeping its real speed) instead
    /// of by t, which would make it rush through the flat parts of the curve and crawl over the top.
    /// </summary>
    private static void BuildArcLengthTable(RocketFlightState s)
    {
        float[] lengths = s.ArcLengths;
        lengths[0] = 0f;
        Vector3 previous = s.Start;
        for (int i = 1; i <= RocketFlightState.ArcSamples; i++)
        {
            Vector3 point = Evaluate(s, (float)i / RocketFlightState.ArcSamples);
            lengths[i] = lengths[i - 1] + Vector3.Distance(previous, point);
            previous = point;
        }
        s.PathLength = lengths[RocketFlightState.ArcSamples];
    }

    private static float TimeAtDistance(RocketFlightState s, float distance)
    {
        float[] lengths = s.ArcLengths;
        for (int i = 1; i <= RocketFlightState.ArcSamples; i++)
        {
            if (distance <= lengths[i])
            {
                float segment = lengths[i] - lengths[i - 1];
                float f = segment > 0f ? (distance - lengths[i - 1]) / segment : 0f;
                return (i - 1 + f) / RocketFlightState.ArcSamples;
            }
        }
        return 1f;
    }
}
