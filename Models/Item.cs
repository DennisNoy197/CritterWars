using System;
using System.Collections.Generic;
using CritterWars.Tools;



namespace CritterWars.Models
{
    public class Item : Collision.Body
    {
        public Item(Point Position, double Size, Types Type)
        {
            this.Position = Position;
            this.Size = Size;
            this.Type = Type;
            this.Mass = 0;
            this.IsCircle = true;
        }


        public Types Type { get; set; }
        public double Radius { get => Size; set => Size = value; }
        public double Value { get; set; }

    
        public enum Types { Energy, Food, Health, Weapon, Ammo, Shield };
    }
}