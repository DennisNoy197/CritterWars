using System;
using System.IO;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CritterWars.World;

namespace CritterWars.Bridge;

public sealed class Server : IDisposable
{
    private readonly Session session;
    private readonly TcpListener listener;
    private readonly CancellationTokenSource stop = new();
    private readonly TimeSpan idleTimeout;
    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
    public Server(Session session, int port, TimeSpan? idleTimeout = null)
    {
        this.session = session; this.idleTimeout = idleTimeout ?? TimeSpan.FromSeconds(30);
        listener = new(IPAddress.Loopback, port); listener.Start(); _ = Accept();
    }
    private async Task Accept()
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var socket = await listener.AcceptTcpClientAsync(stop.Token);
                _ = Serve(socket);
            }
        }
        catch (OperationCanceledException) { }
        catch (SocketException) when (stop.IsCancellationRequested) { }
    }
    private async Task Serve(TcpClient client)
    {
        object owner = new(); int id = -1, version = 0;
        using (client)
            try
            {
                client.NoDelay = true;
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
                using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                char[] buffer = new char[2048]; var line = new StringBuilder();
                while (!stop.IsCancellationRequested)
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                    timeout.CancelAfter(idleTimeout);
                    int n = await reader.ReadAsync(buffer.AsMemory(), timeout.Token);
                    if (n == 0) break;
                    for (int i = 0; i < n; i++)
                    {
                        if (buffer[i] != '\n') { if (line.Length >= 16384) return; line.Append(buffer[i]); continue; }
                        string response;
                        try
                        {
                            using var json = JsonDocument.Parse(line.ToString());
                            lock (session.Gate)
                            {
                                if(stop.IsCancellationRequested) return;
                                var message = Handle(json.RootElement, ref id, ref version, owner);
                                response = JsonSerializer.Serialize(message, Definitions.Json);
                            }
                        }
                        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException)
                        { response = "{\"type\":\"error\",\"reason\":\"invalid_message\"}"; }
                        line.Clear(); await writer.WriteLineAsync(response.AsMemory(), timeout.Token);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or DecoderFallbackException or ObjectDisposedException) { }
            finally { session.Release(id, owner); }
    }
    private object Handle(JsonElement msg, ref int id, ref int version, object owner)
    {
        static object Error(string reason) => new { type = "error", reason };
        var world = session.World;
        switch (msg.GetProperty("type").GetString())
        {
            case "hello":
                if (id >= 0) return Error("already_registered");
                version = msg.GetProperty("version").GetInt32();
                if (world.ProtocolVersion >= 2 ? version is not (2 or 3) : version != 1) return Error("protocol_version");
                int requested = msg.GetProperty("animal").GetInt32();
                string claim = session.Claim(requested, owner);
                if (claim != "ok") return Error(claim);
                id = requested; return new { type = "welcome", version, animal = id, world.Episode, world.Tick, synchronous = session.Synchronous };
            case "schema":
                if (version != 3 || !session.Owns(id, owner)) return Error("protocol_version");
                return new { type = "schema", version, axes = BodyChannels.Axes, muscles=BodyChannels.Muscles,
                    signals=BodyChannels.Signals, zones = BodyChannels.Zones,
                    touchFields = BodyChannels.TouchFields, referenceForce = world.Config.Body!.Contacts.TouchReferenceForce };
            case "observe":
                if (!session.Owns(id, owner)) return Error("not_controller");
                if(world.ProtocolVersion>=2) return world.PhysicalObservation(world.Animals[id], version);
                string t = msg.TryGetProperty("template", out var template) ? template.GetString() ?? "" : "brick";
                string? r = msg.TryGetProperty("recipe", out var recipe) ? recipe.GetString() : null;
                if (!world.Config.Templates.ContainsKey(t) || r != null && !world.Config.Recipes.ContainsKey(r)) return Error("unknown_recipe");
                var observation = world.Observe(id, t, r);
                if (!msg.TryGetProperty("gait", out var gait) || !gait.GetBoolean()) return observation;
                var detailed = JsonSerializer.SerializeToNode(observation, Definitions.Json)!;
                var actor = world.Animals[id];
                detailed["body"]!["gait"] = JsonSerializer.SerializeToNode(new
                {
                    swing = actor.Swing,
                    feet = world.Feet(actor)
                }, Definitions.Json);
                return detailed;
            case "action":
                if (!session.Owns(id, owner)) return Error("not_controller");
                var cmd = msg.GetProperty("action").Deserialize<Command>(Definitions.Json);
                if (cmd?.GroundCell != null) return Error("invalid_message");
                if (cmd == null) return Error("invalid_action");
                string reason = session.Input(new(msg.GetProperty("episode").GetInt32(), msg.GetProperty("tick").GetInt64(), id, cmd), owner);
                if (reason != "accepted") return Error(reason);
                if (session.Synchronous) session.Advance();
                return new { type = "accepted", episode = world.Episode, tick = world.Tick };
            default: return Error("unknown_message");
        }
    }
    public void Dispose() { stop.Cancel(); listener.Stop(); }
}
