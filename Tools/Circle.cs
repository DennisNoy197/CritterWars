using System;



namespace CritterWars.Tools
{
    public class Circle
    {
        public Circle(Point centre, double radius)
        {
            Centre = centre;
            Radius = radius;
        }


        public Point Centre
        {
            get; set;
        }

        public double Radius
        {
            get; set;
        }

        public bool Intersects(Point point)
        {
            double dx = Centre.X - point.X;
            double dy = Centre.Y - point.Y;

            return Math.DistanceSquare(dx, dy) < Radius * Radius;
        }

        public bool Intersects(Circle other)
        {
            double dx = Centre.X - other.Centre.X;
            double dy = Centre.Y - other.Centre.Y;

            return Math.DistanceSquare(dx, dy) < Radius * Radius;
        }

    }
}