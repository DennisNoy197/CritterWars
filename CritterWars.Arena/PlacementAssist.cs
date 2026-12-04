using System.Numerics;

namespace CritterWars.World;

public sealed record ContactSettings(float PositionFraction = .15f, float AngleDegrees = 10, float RelativeSpeed = .18f,
    float Compliance = .025f, float GripForce = 12, int MinimumSubsteps = 4, float TouchTolerance = .002f, float ContactMargin = .015f,
    float ContactFrequency = 60, float SlipDistance = .015f, float BreakDistance = .075f, float TouchReferenceForce = 10);

internal readonly record struct SnapError(Vector3 Translation, Vector3 Rotation)
{
    internal static SnapError Between(SolidPose from, SolidPose to)
    {
        var q = Quaternion.Normalize(to.Rotation * Quaternion.Conjugate(from.Rotation));
        if (q.W < 0) q = new(-q.X, -q.Y, -q.Z, -q.W);
        var v = new Vector3(q.X, q.Y, q.Z);
        float length = v.Length();
        return new(to.Center - from.Center, length < 1e-7f ? Vector3.Zero : v * (2 * MathF.Atan2(length, q.W) / length));
    }
}

// Desired offsets only become opposing motor requests. Contacts remain active throughout the motion.
internal sealed class PlacementAssist(ContactSettings settings)
{
    internal string State { get; private set; } = "outside";
    internal SnapError Error { get; private set; }
    private readonly float[] trim = new float[6];
    private float lastDistance = float.PositiveInfinity, stalled;
    internal void Update(SolidPose stone, SolidPose? target, float relativeSpeed, IReadOnlyList<MuscleJoint> axes,
        Span<float> activations, float dt)
    {
        if (target is null || activations.ContainsAnyExcept(0f))
        { Clear(); return; }
        Error = SnapError.Between(stone, target.Value);
        float distance = Error.Translation.Length(), angle = Error.Rotation.Length();
        if (distance > Math.Min(stone.Size.X, Math.Min(stone.Size.Y, stone.Size.Z)) * settings.PositionFraction ||
            angle > settings.AngleDegrees * MathF.PI / 180 || relativeSpeed > settings.RelativeSpeed) { Clear(); return; }
        if (distance <= .002f && angle <= .006f) { State = "aligned"; stalled = 0; return; }
        float metric = distance + angle * .25f;
        if (metric < lastDistance - .00005f) { stalled = 0; lastDistance = metric; }
        else stalled += dt;
        if (stalled > 1f) { State = "blocked"; return; }
        State = "adjusting";
        for (int i = 0; i < axes.Count; i++)
        {
            float error = axes[i].Correction(stone.Center, Error.Translation, Error.Rotation);
            trim[i] = Math.Clamp(trim[i] + error * dt * 14, -.24f, .24f);
            float correction = Math.Clamp(error * 8 + trim[i] - axes[i].Velocity * .15f, -.5f, .5f);
            activations[2 * i] = Math.Max(0, correction);
            activations[2 * i + 1] = Math.Max(0, -correction);
        }
    }
    internal void Clear() { Array.Clear(trim); Error = default; State = "outside"; stalled = 0; lastDistance = float.PositiveInfinity; }
}
