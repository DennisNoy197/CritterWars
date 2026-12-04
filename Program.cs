using Avalonia;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using CritterWars.Bridge;
using CritterWars.World;

namespace CritterWars;

sealed class Program
{
    internal static string? ConfigPath;
    internal static bool UiCheck;
    internal static string? CheckImages;
    internal static TextWriter? Recording;
    internal static int Seed = 1, Port = 45671;
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            string? Option(string name)
            {
                int i = Array.IndexOf(args, name); return i < 0 ? null : i + 1 < args.Length ? args[i + 1] : throw new ArgumentException(name + " benötigt einen Wert");
            }
            ConfigPath = Option("--config"); Seed = int.Parse(Option("--seed") ?? "1"); Port = int.Parse(Option("--port") ?? "45671");
            if (args.Contains("--check")) return Checks.Scenarios.Run();
            if (args.Contains("--benchmark-eyes")) return Checks.Scenarios.BenchmarkEyes();
            if (args.Contains("--benchmark-3d")) return Checks.Scenarios.Benchmark3D();
            if (args.Contains("--benchmark")) return Checks.Scenarios.Benchmark();
            if (Option("--replay") is { } replay) return Checks.Scenarios.Replay(replay);
            UiCheck = args.Contains("--ui-check");
            if (UiCheck) CheckImages = Option("--check-images");
            using var log = Option("--record") is { } file ? new StreamWriter(new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true } : null;
            Recording = log;
            if (!args.Contains("--headless")) return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            using var world = new Simulation(ConfigurationFile.Load(ConfigPath), Seed);
            bool sync = args.Contains("--sync");
            int players = int.Parse(Option("--controllers") ?? "1");
            if (players is < 1 or > 2) throw new ArgumentException("--controllers erwartet 1 oder 2");
            for (int i = 0; i < 2; i++) world.Animals[i].Controller = i < players ? Controller.External : Controller.Neutral;
            long limit = long.Parse(Option("--ticks") ?? long.MaxValue.ToString());
            ArgumentOutOfRangeException.ThrowIfNegative(limit);
            var session = new Session(world, sync, log) { TickLimit = limit };
            using var server = new Server(session, Port); Console.WriteLine($"CritterWars TCP 127.0.0.1:{server.Port}, sync={sync}, seed={Seed}");
            using var quit = new ManualResetEventSlim(); Console.CancelKeyPress += (_, e) => { e.Cancel = true; quit.Set(); };
            var clock = Stopwatch.StartNew();
            while (!quit.IsSet)
            {
                lock (session.Gate)
                {
                    if (world.Tick >= limit) break;
                    double due = clock.Elapsed.TotalSeconds;
                    if (!sync) for (int i = 0; i < 12 && world.Tick < limit && world.Tick * world.Dt < due; i++) session.Advance();
                }
                quit.Wait(2);
            }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.ToString()); return 1; }
    }
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect()
        .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software], CompositionMode = [Win32CompositionMode.RedirectionSurface] })
#if DEBUG
        .WithDeveloperTools()
#endif
        .WithInterFont().LogToTrace();
}
