namespace Island.Core;

public readonly record struct Move(double Response, double Damping)
{
    public static readonly Move Open = new(.44, .82), Close = new(.40, 1), Peek = new(.5, 1), Flash = new(.34, .86), Hold = new(.16, .95),
        Fade = new(.30, 1), Soft = new(.20, 1), Press = new(.22, .62), Lyric = new(.62, 1), Still = new(.12, 1);
}

public sealed class Spring(double at = 0, double rest = .03)
{
    double pull = 14, damping = 1;
    public double X { get; private set; } = at;
    public double V { get; private set; }
    public double Target { get; private set; } = at;
    public bool IsStill => X == Target && V == 0;

    public void Aim(double target, Move move)
    {
        if (target == Target) return;
        Target = target; pull = 2 * Math.PI / move.Response; damping = move.Damping;
    }

    public void Jump(double to) { X = Target = to; V = 0; }

    public bool Step(double seconds)
    {
        if (IsStill) return false;
        int n = Math.Max(1, (int)Math.Ceiling(seconds / .003));
        double d = seconds / n;
        for (int i = 0; i < n; i++) { V += (-(pull * pull) * (X - Target) - 2 * damping * pull * V) * d; X += V * d; }
        if (Math.Abs(X - Target) < rest && Math.Abs(V) < rest * 14) { X = Target; V = 0; return false; }
        return true;
    }
}
