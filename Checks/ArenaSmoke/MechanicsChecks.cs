using System.Numerics;
using BepuPhysics;
using CritterWars.World;

internal static class MechanicsChecks
{
    internal static void Run(Definitions config)
    {
        using var m = new RigidMechanics(config);
        var e = m.Engine;
        const float dt = 1f / 240;
        BodyHandle Box(Vector3 at, Vector3 size, float mass) =>
            m.Body(new(at, Quaternion.Identity, size), mass, .8f);
        var mount = Box(new(4, 5, .72f), new(.1f), 1);
        e.Bodies[mount].BecomeKinematic();
        var palm = Box(new(4.5f, 5, .72f), new(.12f, .8f, .14f), .6f);
        var wrist = new MuscleJoint(m, mount, palm, new(4, 5, .72f), Vector3.UnitZ, false, 2.4f, 5, 4, .02f);
        var claw = new PhysicalClaw(m, palm, 1, 45, .02f);
        Vector3 size = new(.68f, .46f, .28f);
        var stone = Box(new(4.91f, 5, .72f), size, .35f);
        m.AddStatic(new(5, 5, .29f), new(2.4f, 2.4f, .58f));
        // At zero and at pi/2 the far corner clears this thin post. It sweeps through it in between.
        m.AddStatic(new(4.96f, 5.64f, .74f), new(.07f, .07f, .48f));
        var objects = new HashSet<int> { stone.Value };
        var claimed = new HashSet<int>();
        var skin = new BodySkin(m);
        skin.Register(claw.Jaws[0],5); skin.Register(claw.Jaws[1],6); skin.Register(palm,4);
        void Step(float close, float open, float positive, float negative)
        {
            claw.Drive(close, open, 1); wrist.Drive(positive, negative, 1); m.Substep(dt);
            wrist.Read(dt, .012f); foreach (var rail in claw.Rails) rail.Read(dt, .012f);
            claimed.Clear(); if (claw.Held is { } held) claimed.Add(held.Value);
            claw.Sense(objects.Contains, claimed);
        }
        void Require(bool ok, string condition)
        {
            if (!ok) throw new InvalidOperationException($"{condition} (Winkel {wrist.Position:F4}, Last {wrist.Force[0]:F3}, Griff {claw.Held?.Value}, Stein {e.Bodies[stone].Pose.Position})");
        }
        for (int i = 0; i < 180; i++) Step(1, 0, 0, 0);
        Require(claw.Held == stone && claw.Contacts.All(c => c), "Beidseitiger Griff nach Schließen");
        var assist = new PlacementAssist(new());
        float[] signals = new float[2];
        var initial = e.Bodies[stone].Pose;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .035f);
        var pivot = e.Bodies[mount].Pose.Position;
        var target = new SolidPose(pivot + Vector3.Transform(initial.Position - pivot, turn), turn * initial.Orientation, size);
        for (int i = 0; i < 360; i++)
        {
            Array.Clear(signals); var actual = e.Bodies[stone].Pose;
            assist.Update(new(actual.Position, actual.Orientation, size), target, e.Bodies[stone].Velocity.Linear.Length(),
                [wrist], signals, dt);
            Step(1, 0, signals[0], signals[1]);
        }
        Require(assist.State == "aligned" && Math.Abs(wrist.Position - .035f) < .008f, "Feinkorrektur über Handgelenk " + assist.State + " " + assist.Error);
        bool hit = false;
        for (int i = 0; i < 900; i++)
        {
            Step(1, 0, 1, 0);
            hit |= m.Contacts.Contains(RigidMechanics.Pair(stone.Value, -7));
        }
        Require(hit && wrist.Position < .85f && wrist.Force[0] > .85f, "Dünnes Hindernis stoppt rotierende Steinkante bei anhaltender Last");
        skin.Read();
        Require(skin.Values[5].Contact && skin.Values[6].Contact && !skin.Values[4].Contact &&
            skin.Values[5].Normal+skin.Values[6].Normal>1,"Klemmkontakt und freie Handfläche bei äußerer Last");
        var at = e.Bodies[stone].Pose; var velocity = e.Bodies[stone].Velocity;
        claw.Release();
        Require(claw.Held == null && e.Bodies[stone].Pose.Position == at.Position && e.Bodies[stone].Velocity.Linear == velocity.Linear, "Impulserhalt beim Loslassen");
        for (int i = 0; i < 360; i++) Step(0, 1, 0, 0);
        Require(Math.Abs(e.Bodies[stone].Pose.Position.Z - .72f) < .01f, "Freier Stein auf Auflage");
        Console.WriteLine($"Mechanik bei 240 Hz: beidseitiger Griff, Feinkorrektur, Rotationskontakt, Loslassen und Auflage bestanden.");
    }
}
