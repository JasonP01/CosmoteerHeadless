using System;
using System.Diagnostics;
using Cosmoteer;
using Cosmoteer.Simulation;
using Halfling;

namespace CosmoteerServer;

// Simulation ticks over the last second, measured like the game's own FPS counter.
internal static class TpsService
{
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static SimRoot? _sim;
    private static int _ticks;
    private static double? _tps;

    public static void Start() => App.Director.FrameEnded += Update;

    public static string Describe()
    {
        if (_sim is not { } sim || _tps is not { } tps) return "Still measuring, try again in a second.";
        if (sim.IsPaused.Confirmed) return "TPS: 0 (paused)";
        return $"TPS: {tps:0.0} of {GameApp.Rules.Simulation.PhysicsUpdatesPerSecond * sim.ClockScale.Confirmed:0.#}, FPS: {App.Director.Fps:0}";
    }

    private static void Update(object? sender, EventArgs e)
    {
        var sim = SessionService.Game?.Sim;
        if (sim is not null && ReferenceEquals(sim, _sim))
        {
            if (Clock.Elapsed.TotalSeconds < 1) return;
            _tps = (sim.FixedUpdater.FixedUpdateCount - _ticks) / Clock.Elapsed.TotalSeconds;
        }
        else
        {
            _sim = sim;
            _tps = null;
        }
        _ticks = sim?.FixedUpdater.FixedUpdateCount ?? 0;
        Clock.Restart();
    }
}
