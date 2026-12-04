using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CritterWars.World;

namespace CritterWars.Bridge;

public sealed class Session
{
    public object Gate { get; } = new();
    public Simulation World { get; private set; }
    public bool Synchronous { get; }
    public long TickLimit { get; init; } = long.MaxValue;
    private readonly object?[] owners = new object?[2];
    private readonly bool[] ready = new bool[2];
    private readonly TextWriter? recording;
    public Session(Simulation world, bool synchronous = false, TextWriter? recording = null)
    {
        World = world; Synchronous = synchronous; this.recording = recording; Attach();
    }
    private void Attach()
    {
        if (recording != null)
        {
            recording.WriteLine(JsonSerializer.Serialize(new { type = "reset", World.Seed, World.Episode,
                bodyRevision = World.ProtocolVersion, config = World.Config }, Definitions.Json));
            World.Applied += p => recording.WriteLine(JsonSerializer.Serialize(new { type = "action", packet = p }, Definitions.Json));
        }
    }
    public void Reset(Definitions config, int seed)
    {
        lock (Gate)
        {
            var next = new Simulation(config, seed, checked(World.Episode + 1));
            for (int i = 0; i < 2; i++) next.Animals[i].Controller = World.Animals[i].Controller;
            if(World.ProtocolVersion!=next.ProtocolVersion) Array.Clear(owners);
            if(World.Config.Version==3) World.Dispose();
            World = next; Array.Clear(ready); Attach();
        }
    }
    public void Assign(int id, Controller mode)
    {
        lock (Gate) { World.Animals[id].Controller = mode; owners[id] = null; ready[id] = false; World.ClearInput(id); }
    }
    public string Claim(int id, object owner)
    {
        lock (Gate)
        {
            if (id is < 0 or > 1 || World.Animals[id].Controller != Controller.External) return "not_external";
            if (owners[id] != null) return "already_claimed"; owners[id] = owner; return "ok";
        }
    }
    public bool Owns(int id, object owner) => id is >= 0 and <= 1 && owners[id] == owner;
    public void Release(int id, object owner)
    {
        lock (Gate) if (Owns(id, owner)) { owners[id] = null; ready[id] = false; World.ClearInput(id); }
    }
    public string Input(Packet p, object? owner = null)
    {
        lock (Gate)
        {
            if (p.Animal is < 0 or > 1) return "unknown_animal";
            if (World.Tick >= TickLimit) return "episode_finished";
            if (owner == null ? World.Animals[p.Animal].Controller != Controller.Human : !Owns(p.Animal, owner)) return "not_controller";
            var result = World.Submit(p);
            if (result == "accepted") ready[p.Animal] = true;
            return result;
        }
    }
    public bool Advance()
    {
        lock (Gate)
        {
            if (World.Tick >= TickLimit || Synchronous && World.Animals.Any(a => a.Controller == Controller.External && !ready[a.Id])) return false;
            World.Step(); Array.Clear(ready);
            recording?.WriteLine(JsonSerializer.Serialize(new { type = "step", World.Episode, World.Tick }, Definitions.Json));
            return true;
        }
    }
}
