using System;

namespace CritterWars.Tools
{
    public class Ray
    {
        public Ray(Point origin, Angle direction)
        {
            Origin = origin;
            Direction = direction;
        }


        public Point Origin
        {
            get; set;
        }

        public Angle Direction
        {
            get; set;
        }


        public void Translate(Point offset)
        {
            Origin += offset;
            Vector v = new(offset.X, offset.Y);
            var b = v.Alpha;
        }

        public void Rotate(Angle offset)
        {
            Direction += offset;
        }

        public bool Intersects(Line l)
        {
            ArgumentNullException.ThrowIfNull(l);

            Point rayDir = DirectionVector(Direction);
            Point lineDir = l.B - l.A;
            Point diff = l.A - Origin;

            double denom = Point.Cross(rayDir, lineDir);

            if (Math.Abs(denom) <= Math.EPS9)
            {
                // Parallel: intersect iff the ray lies on the line (colinear)
                return Math.Abs(Point.Cross(diff, rayDir)) <= Math.EPS9;
            }

            double t = Point.Cross(diff, lineDir) / denom;
            return t >= -Math.EPS9;
        }

        public bool Intersects(Ray other)
        {
            ArgumentNullException.ThrowIfNull(other);

            Point r = DirectionVector(Direction);
            Point s = DirectionVector(other.Direction);
            Point diff = other.Origin - Origin;

            double denom = Point.Cross(r, s);

            if (Math.Abs(denom) <= Math.EPS9)
            {
                // Parallel rays: they intersect only if they share the same support line
                if (Math.Abs(Point.Cross(diff, r)) > Math.EPS9) return false;

                double dot = Point.Dot(r, s);
                if (dot >= 0) return true; // Same direction -> infinite overlap

                double rLenSq = Point.Dot(r, r);
                if (rLenSq <= Math.EPS9) return false;

                double coord = Point.Dot(diff, r) / rLenSq;
                return coord >= -Math.EPS9;
            }

            double t = Point.Cross(diff, s) / denom;
            double u = Point.Cross(diff, r) / denom;
            return t >= -Math.EPS9 && u >= -Math.EPS9;
        }

        public bool Intersects(Segment s)
        {
            return TryIntersect(s, out _);
        }

        public bool TryIntersect(Segment s, out Point intersection)
        {
            ArgumentNullException.ThrowIfNull(s);

            Point rayDir = DirectionVector(Direction);
            Point a = new(s.A.X, s.A.Y);
            Point b = new(s.B.X, s.B.Y);
            Point segDir = b - a;
            Point diff = a - Origin;

            double denom = Point.Cross(rayDir, segDir);

            if (Math.Abs(denom) <= Math.EPS9)
            {
                if (Math.Abs(Point.Cross(diff, rayDir)) > Math.EPS9)
                {
                    intersection = new Point();
                    return false;
                }

                double rLenSq = Point.Dot(rayDir, rayDir);
                if (rLenSq <= Math.EPS9)
                {
                    intersection = new Point();
                    return false;
                }

                double projA = Point.Dot(a - Origin, rayDir) / rLenSq;
                double projB = Point.Dot(b - Origin, rayDir) / rLenSq;
                double maxProj = Math.Max(projA, projB);

                if (maxProj < -Math.EPS9)
                {
                    intersection = new Point();
                    return false;
                }

                double minProj = Math.Min(projA, projB);
                double tProj = Math.Max(0.0, minProj);

                if (tProj - maxProj > Math.EPS9)
                {
                    intersection = new Point();
                    return false;
                }

                intersection = new Point(
                    Origin.X + tProj * rayDir.X,
                    Origin.Y + tProj * rayDir.Y);
                return true;
            }

            double t = Point.Cross(diff, segDir) / denom;
            double u = Point.Cross(diff, rayDir) / denom;

            if (t >= -Math.EPS9 && u >= -Math.EPS9 && u <= 1 + Math.EPS9)
            {
                intersection = new Point(
                    Origin.X + t * rayDir.X,
                    Origin.Y + t * rayDir.Y);
                return true;
            }

            intersection = new Point();
            return false;
        }

        public double Intersects(Point p)
        {
            return Math.Hypothenuse(Origin.X - p.X, Origin.Y - p.Y);
        }

        private static Point DirectionVector(Angle angle)
        {
            return new Point(System.Math.Cos(angle.Radiant), System.Math.Sin(angle.Radiant));
        }
    }
}
