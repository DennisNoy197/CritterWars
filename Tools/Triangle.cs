using System;
using System.Text.Json.Serialization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace CritterWars.Tools
{

    public class Triangle
    {
        // ───────────────────────────────────────────────────────────────
        // Konstruktoren
        // ───────────────────────────────────────────────────────────────

        [JsonConstructor]
        internal Triangle(Point center, Vector a, Vector b, Vector c)
        {
            this.center = center;
            this.a = a;
            this.b = b;
            this.c = c;
            angle = a.Alpha;
        }

        public Triangle(Point a, Point b, Point c)
        {
            // Schwerpunkt berechnen
            center = new Point((a.X + b.X + c.X) / 3.0, (a.Y + b.Y + c.Y) / 3.0);

            // lokale Vektoren von Center zu Eckpunkten
            this.a = new Vector(center, a);
            this.b = new Vector(center, b);
            this.c = new Vector(center, c);
            
            angle = new Angle(System.Math.Atan2(b.Y - a.Y, b.X - a.X));
        }

        public Triangle()
        {
            center = new Point(0, 0);
            a = b = c = new Vector(0, 0);
            angle = new();
        }

        public Triangle(Point center, Size size, Angle degree)
        {
            this.center = center;
            this.a = new(center.X, center.Y - size.Height / 2);
            this.b = new(center.X + size.Width / 2, center.Y + size.Height / 2);
            this.c = new(center.X - size.Width / 2, center.Y + size.Height / 2);
            a.Rotate(degree);
            b.Rotate(degree);
            c.Rotate(degree);
            angle = new(degree.Radiant);
        }
        

        // ───────────────────────────────────────────────────────────────
        // Private Felder
        // ───────────────────────────────────────────────────────────────

        private Point center;
        private Vector a, b, c;
        private Angle angle;

        // ───────────────────────────────────────────────────────────────
        // Öffentliche Eigenschaften
        // ───────────────────────────────────────────────────────────────

        public Point Center
        {
            get => center;
            set
            {
                center = value;
                UpdatePoints();
            }
        }

        public (Point A, Point B, Point C) Points
        {
            get
            {
                return (
                    center + a.ToPoint(),
                    center + b.ToPoint(),
                    center + c.ToPoint()
                );
            }
        }

        public (Segment AB, Segment BC, Segment CA) Edges
        {
            get
            {
                var (A, B, C) = Points;
                return (new Segment(A, B), new Segment(B, C), new Segment(C, A));
            }
        }

        public (Vector AB, Vector BC, Vector CA) Normals
        {
            get
            {
                var e = Edges;
                return (e.AB.EdgeNormal(center), e.BC.EdgeNormal(center), e.CA.EdgeNormal(center));
            }
        }

        // ───────────────────────────────────────────────────────────────
        // Berechnete Geometrie
        // ───────────────────────────────────────────────────────────────

        public double Area
        {
            get
            {
                var (A, B, C) = Points;
                return Math.Abs(0.5 * ((B.X - A.X) * (C.Y - A.Y) - (B.Y - A.Y) * (C.X - A.X)));
            }
        }

        public bool IsDegenerate
        {
            get { return Area <= Math.EPS9; } 
        }

        public Box GetBoundingBox()
        {
            var (A, B, C) = Points;
            double minX = Math.Min(A.X, B.X, C.X);
            double maxX = Math.Max(A.X, B.X, C.X);
            double minY = Math.Min(A.Y, B.Y, C.Y);
            double maxY = Math.Max(A.Y, B.Y, C.Y);
            return new Box((int)Math.Floor(minX), (int)Math.Floor(minY),
                                (int)Math.Ceiling(maxX - minX), (int)Math.Ceiling(maxY - minY));
        }

        // ───────────────────────────────────────────────────────────────
        // Transformationen
        // ───────────────────────────────────────────────────────────────

        public void Translate(Vector direction)
        {
            center += direction.ToPoint();
        }

        public void Rotate(Angle delta)
        {
            a.Rotate(delta);
            b.Rotate(delta);
            c.Rotate(delta);
            angle += delta;
        }
        
        public void Rotate(Point axis, Angle delta)
        {
            Vector AxisCenter = new(axis, center);
            AxisCenter.Rotate(delta);

            center = AxisCenter.ToPoint();
            angle += delta;
        }

        public void Scale(double factor)
        {
            a = new Vector(a.Alpha, a.Length * factor);
            b = new Vector(b.Alpha, b.Length * factor);
            c = new Vector(c.Alpha, c.Length * factor);
        }

        // ───────────────────────────────────────────────────────────────
        // Intersection / Contains
        // ───────────────────────────────────────────────────────────────

        public bool Contains(Point p)
        {
            var (A, B, C) = Points;
            // baryzentrische Koordinaten
            double v0x = C.X - A.X, v0y = C.Y - A.Y;
            double v1x = B.X - A.X, v1y = B.Y - A.Y;
            double v2x = p.X - A.X, v2y = p.Y - A.Y;

            double d00 = Math.Dot(v0x, v0y, v0x, v0y);
            double d01 = Math.Dot(v0x, v0y, v1x, v1y);
            double d11 = Math.Dot(v1x, v1y, v1x, v1y);
            double d20 = Math.Dot(v2x, v2y, v0x, v0y);
            double d21 = Math.Dot(v2x, v2y, v1x, v1y);

            double denom = d00 * d11 - d01 * d01;
            if (Math.Abs(denom) < Math.EPS9) return false;

            double v = (d11 * d20 - d01 * d21) / denom;
            double w = (d00 * d21 - d01 * d20) / denom;
            double u = 1.0 - v - w;
            return u >= -Math.EPS9 && v >= -Math.EPS9 && w >= -Math.EPS9;
        }

        public bool Intersects(Triangle other)
        {
            var (A1, B1, C1) = Points;
            var (A2, B2, C2) = other.Points;

            // Punkt-in-Dreieck-Test
            if (Contains(A2) || Contains(B2) || Contains(C2) ||
                other.Contains(A1) || other.Contains(B1) || other.Contains(C1))
                return true;

            // Kanten-Schnitt-Test
            var e1 = Edges;
            var e2 = other.Edges;
            return e1.AB.Intersects(e2.AB) ||
                   e1.AB.Intersects(e2.BC) ||
                   e1.AB.Intersects(e2.CA) ||
                   e1.BC.Intersects(e2.AB) ||
                   e1.BC.Intersects(e2.BC) ||
                   e1.BC.Intersects(e2.CA) ||
                   e1.CA.Intersects(e2.AB) ||
                   e1.CA.Intersects(e2.BC) ||
                   e1.CA.Intersects(e2.CA);
        }
        
        
        // ───────────────────────────────────────────────────────────────
        // Operatoren & Konvertierungen
        // ───────────────────────────────────────────────────────────────

        public override bool Equals(object? obj)
        {
            return obj is Triangle r
            && this.a == r.a
            && this.b == r.b
            && this.c == r.c
            && this.center == r.center;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(a, b, c, center);
        }

        public override string ToString()
        {
            return $"Triangle Center={center} A({a.X},{a.Y}) → B({b.X},{b.Y}) → C({c.X},{c.Y}) Angle={angle.Degree:F1}°";
        }


        public static bool operator ==(Triangle a, Triangle b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null) return false;
            return a.a == b.a && a.b == b.b && a.c == b.c && a.center == b.center;
        }
        
        public static bool operator !=(Triangle a, Triangle b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (b is null) return false;
            return a.a != b.a || a.b != b.b || a.c != b.c || a.center != b.center;
        }


        // ───────────────────────────────────────────────────────────────
        // Hilfen / intern
        // ───────────────────────────────────────────────────────────────

        private void UpdatePoints()
        {
            // wird nur benötigt, falls du Setter für Center/Vertices erweiterst
        }

    }
}


