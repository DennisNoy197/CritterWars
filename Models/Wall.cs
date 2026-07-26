using System;
using System.Collections.Generic;
using CritterWars.Tools;



namespace CritterWars.Models
{
    public class Obstacle : Collision.Body
    {
        public Obstacle(Point Position, double Size)
        {
            this.Position = Position;
            this.Size = Size;
            
            this.Mass = 100;
            this.IsCircle = false;
        }

        public double SideLength { get => Size; set => Size = value; }
    }
}