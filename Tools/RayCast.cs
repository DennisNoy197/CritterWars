using System;
using System.Collections.Generic;


namespace CritterWars.Tools
{
    public class RayCast
    {
        public RayCast()
        {
            position = new();
            obsticles = [];
            rays = [];
        }


        Point position;
        List<Segment> obsticles;
        List<Segment> rays;



        public Point Position
        {
            get { return position; }
            set { position = value; }
        }

        public List<Segment> Obsticles
        {
            get { return obsticles; }
            set { obsticles = value; }
        }


        public void Update(Angle Direction, Angle View, int Count)
        {
            double min = Direction.Degree - (View.Degree / 2);
            double max = Direction.Degree + (View.Degree / 2);
            double step = View.Degree / Count;

            for (double a = min; a < max; a += step)
            {
                Update(new Angle(a));
            }
        }

        public void Update(int Count)
        {
            float step = 360 / Count;
            for (float a = 0; a < 360; a += 360 / Count)
            {
                Update(new Angle(a));
            }
        }

        public void Update(Angle Direction)
        {
            Point origin = new(position.X, position.Y);
            Ray ray = new(origin, Direction);

            Segment? closest = null;
            double bestDistance = double.PositiveInfinity;

            foreach (Segment obs in obsticles)
            {
                if (!ray.TryIntersect(obs, out Point hit)) continue;

                double dx = hit.X - origin.X;
                double dy = hit.Y - origin.Y;
                double distance = Math.Hypothenuse(dx, dy);

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    Point hitPoint = hit;
                    closest = new Segment(position, hitPoint);
                }
            }

            if (closest is not null) rays.Add(closest);
        }
    }
}
