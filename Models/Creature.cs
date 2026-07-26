using System;
using System.Collections.Generic;
using CritterWars.Tools;



namespace CritterWars.Models
{
    public class Creature : Collision.Body
    {
        public Creature(Point Position, int TeamId, double CollisionRadius)
        {
            this.Position = Position;
            this.TeamId = TeamId;
            this.CollisionRadius = CollisionRadius;
            this.Rotation = 0;
            this.Velocity = new();
            this.Mass = 1;
        }


        public Vector Velocity { get; set; }
        public float Rotation { get; set; }
        public int TeamId { get; set; }
        public double MaximumSpeed { get; set; } = 75.0;
        public double Acceleration { get; set; } = 220.0;
        public double Braking { get; set; } = 5.0;
        public double Energy { get; set; }
        public int CollectedEnergyItems { get; set; }

    }
}