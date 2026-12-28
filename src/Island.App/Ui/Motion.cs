using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Island.Core;

namespace Island.App.Ui;

/// <summary>Everything that moves goes through here, so nothing is redrawn while the island is still.</summary>
static class Motion
{
    static readonly List<Func<double, bool>> running = [];
    static double last;
    static TimeSpan frame, shown;
    static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    public static bool IsReduced => !SystemParameters.ClientAreaAnimation;
    public static bool IsBusy => running.Count > 0;
    static double readyUntil; static bool ticks;
    /// <summary>Changes something nobody can see, as frames only come in time while something changes.</summary>
    public static Action? Nudge;
    /// <summary>The first frames after a rest come late, so the screen is kept awake while the pointer is on its way.</summary>
    public static void GetReady() { readyUntil = Now + 1.2; Begin(); }
    static void Begin() { if (ticks) return; ticks = true; last = Now; shown = default; CompositionTarget.Rendering += Tick; }
#if PROBE
    public static List<double>? Log;
    public static HashSet<string> Without = [];
    static double busy, began;
    public static readonly List<string> Slow = [];
#endif

    public static void Run(Func<double, bool> step)
    {
        if (running.Contains(step)) return;
#if PROBE
        if (running.Count == 0) began = Now;
#endif
        Begin(); running.Add(step);
    }

    static void Tick(object? sender, EventArgs e)
    {
        var at = ((RenderingEventArgs)e).RenderingTime; if (at == frame) return; frame = at;
        double now = Now, d = now - last, even = shown == TimeSpan.Zero ? 0 : (at - shown).TotalSeconds; last = now; shown = at;
#if PROBE
        if (running.Count > 0) Log?.Add(d * 1000); if (Log != null && running.Count > 0 && d > .012) Slow.Add($"{d * 1000:0}@{(now - began) * 1000:0}");
#endif
        for (int i = running.Count - 1; i >= 0; i--) if (!running[i](Math.Clamp(even > 0 ? even : d, .001, .033))) running.RemoveAt(i);
        if (running.Count == 0 && now <= readyUntil) Nudge?.Invoke();
        if (running.Count == 0 && now > readyUntil) { ticks = false; CompositionTarget.Rendering -= Tick; }
#if PROBE
        busy = Now - now;
#endif
    }
}

sealed class Live
{
    readonly Spring spring;
    readonly Action<double> apply;
    readonly Func<double, bool> step;

    public Live(double at, Action<double> apply, double rest = .002)
    {
        spring = new(at, rest); this.apply = apply; apply(at);
        step = d => { bool more = spring.Step(d); apply(spring.X); return more; };
    }

    public double X => spring.X;
    public double Target => spring.Target;
    public void Jump(double to) { spring.Jump(to); apply(to); }
    public void To(double to, Move move, bool fades = false)
    {
        if (to == spring.Target) return;
        if (Motion.IsReduced && !fades) { Jump(to); return; }
        spring.Aim(to, move); Motion.Run(step);
    }
}

sealed class Delay
{
    readonly DispatcherTimer timer = new(DispatcherPriority.Input);
    Action? then;
    public Delay() => timer.Tick += (_, _) => { timer.Stop(); then?.Invoke(); };
    public void Set(double ms, Action what) { timer.Stop(); then = what; timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, ms)); timer.Start(); }
    public void Clear() => timer.Stop();
}
