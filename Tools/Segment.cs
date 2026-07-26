using System;
using System.Text.Json.Serialization;
using System.Numerics;
using System.Runtime.CompilerServices;


namespace CritterWars.Tools
{
    public class Segment
    {
        public Segment()
        {
            A = new();
            B = new();
        }

        [JsonConstructor]
        public Segment(Point a, Point b)
        {
            A = a;
            B = b;
        }

        public Segment(Point a, Angle angle, double length)
        {
            int xDiff = (int)System.Math.Round(length * System.Math.Cos(angle.Radiant), 0);
            int yDiff = (int)System.Math.Round(length * System.Math.Sin(angle.Radiant), 0);

            A = a;
            B = new Point(xDiff + a.X, yDiff + a.Y);
        }




        public Point A
        {
            get; set;
        }

        public Point B
        {
            get; set;
        }

        public double Length
        {
            get { return Math.Hypothenuse(A.X - B.X, A.Y - B.Y); }
        }

        public Vector Vector
        {
            get { return new Vector(B.X - A.X, B.Y - A.Y); }
        }

        public bool Perpendicular
        {
            get { return B.X - A.X == 0; }
        }

        public bool Horizontal
        {
            get { return B.Y - A.Y == 0; }
        }

        public NormalForm CanonionForm
        {
            get
            {
                double slope;
                double offset;

                if (Perpendicular)
                {
                    slope = float.MaxValue;
                    offset = 0;
                }
                else
                {
                    slope = (B.Y - A.Y) / (B.X - A.X);
                    offset = B.Y - (B.X * slope);
                }

                return new NormalForm(slope, offset);
            }
        }


        public bool Intersects(Point p)
        {
            return p.X >= Math.Min(A.X, B.X) - Math.EPS9 && p.X <= Math.Max(A.X, B.X) + Math.EPS9 &&
                   p.Y >= Math.Min(A.Y, B.Y) - Math.EPS9 && p.Y <= Math.Max(A.Y, B.Y) + Math.EPS9;
        }

        public bool Intersects(Segment other)
        {
            if (!Overlap(A.X, B.X, other.A.X, other.B.X) || !Overlap(A.Y, B.Y, other.A.Y, other.B.Y)) return false;

            double o1 = Point.Cross(A, B, other.A);
            double o2 = Point.Cross(A, B, other.B);
            double o3 = Point.Cross(other.A, other.B, A);
            double o4 = Point.Cross(other.A, other.B, B);

            // Strenger Schnitt
            if ((o1 > Math.EPS9 && o2 < -Math.EPS9 || o1 < -Math.EPS9 && o2 > Math.EPS9) &&
                (o3 > Math.EPS9 && o4 < -Math.EPS9 || o3 < -Math.EPS9 && o4 > Math.EPS9))
                return true;

            // Kolinear & Überlappung (inklusive Endpunkte)
            if (Math.Abs(o1) <= Math.EPS9 && Intersects(other.A)) return true;
            if (Math.Abs(o2) <= Math.EPS9 && Intersects(other.B)) return true;
            if (Math.Abs(o3) <= Math.EPS9 && Intersects(A, other.A, other.B)) return true;
            if (Math.Abs(o4) <= Math.EPS9 && Intersects(B, other.A, other.B)) return true;

            return false;
        }

		public bool Intersects(Circle c)
		{
			if (c.Intersects(A)) return true;
			if (c.Intersects(B)) return true;
			
			Vector directLine = new(A, c.Centre);
			Angle alpha = Vector.Alpha - directLine.Alpha;
			double hyp = directLine.Length;

            Segment AnKa = new(c.Centre, alpha, hyp * alpha.Cosine);
			
			AnKa.Translate(B);
			Point intersection = new(AnKa.A.X, AnKa.B.Y );
			// Nach dem der theoretische Schnittpunkt berechnet wurde, muss überprüft werden ob der Punkt auch:
			// Innerhalb von Circle liegt.
			// Innerhalb der Linie liegt.
			double gegKa = Math.Abs(hyp * alpha.Sine);
			return  Intersects(intersection) && c.Radius >= gegKa;
		}

        public Vector EdgeNormal(Point inner)
        {
            double dx = B.X - A.X;
            double dy = B.Y - A.Y;
            if (dx == 0 && dy == 0) return new Vector(0, 0);

            double nx = -dy, ny = dx;

            double midX = (A.X + B.X) / 2.0;
            double midY = (A.Y + B.Y) / 2.0;
            double toOtherX = inner.X - midX;
            double toOtherY = inner.Y - midY;

            double dot = nx * toOtherX + ny * toOtherY;
            if (dot > 0) { nx = -nx; ny = -ny; }

            double len = System.Math.Sqrt(nx * nx + ny * ny);
            if (len <= Math.EPS9) return new Vector(0, 0);

            return new Vector(nx / len, ny / len);
        }
            
        public override bool Equals(object? other)
        {
            if (other is null || other.GetType() != typeof(Segment)) return false;
            Segment o = (Segment)other;
            return A == o.A && B == o.B;
        }

        public bool EqualsShape(Segment? other)
        {
            if (other is null) return false;

            // Endpunkte beider Segmente kanonisch sortieren
            var (p1, p2) = Point.Sort(A, B);
            var (q1, q2) = Point.Sort(other.A, other.B);

            // Differenzvektoren vergleichen (translation-invariant, richtungsstabil)
            double dx1 = p2.X - p1.X, dy1 = p2.Y - p1.Y;
            double dx2 = q2.X - q1.X, dy2 = q2.Y - q1.Y;

            return dx1 == dx2 && dy1 == dy2;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(A, B);
        }

        public override string ToString()
        {
            return $"Strip: A({A.X},{A.Y}) → B({B.X},{B.Y})"; 
        }

        public void Translate(Point offset)
        {
            A = new(A.X + offset.X, A.Y + offset.Y);
            B = new(B.X + offset.X, B.Y + offset.Y);
        }

        public void Rotate(Point axis, Angle degree)
        {
            Vector vecA = new(A.X - axis.X, A.Y - axis.Y);
            Vector vecAA = new(vecA.Alpha + degree, vecA.Length);
            Vector vecB = new(B.X - axis.X, B.Y - axis.Y);
            Vector vecBB = new(vecB.Alpha + degree, vecB.Length);

            A = new(vecAA.X, vecAA.Y);
            B = new(vecBB.X, vecBB.Y);
        }



        public static Segment operator +(Segment A, Segment B)
        {
            ArgumentNullException.ThrowIfNull(A);
            ArgumentNullException.ThrowIfNull(B);
            return new Segment(new(A.A.X, A.A.Y), new(A.B.X + B.B.X - B.A.X, A.B.Y + B.B.Y - B.A.Y));
        }

        public static Segment operator -(Segment A, Segment B)
        {
            ArgumentNullException.ThrowIfNull(A);
            ArgumentNullException.ThrowIfNull(B);
            return new Segment(new(A.A.X, A.A.Y), new(A.B.X - B.B.X - B.A.X, A.B.Y - B.B.Y - B.A.Y));
        }

        public static Segment operator -(Segment P)
        {
            ArgumentNullException.ThrowIfNull(P);
            return new Segment(P.B, P.A);
        }

        public static bool operator ==(Segment A, Segment B)
        {
            return A.A.X == B.A.X && A.A.Y == B.A.Y && A.B.X == B.B.X && A.B.Y == B.B.Y;
        }

        public static bool operator !=(Segment A, Segment B)
        {
            return A.A.X != B.A.X || A.A.Y != B.A.Y || A.B.X != B.B.X || A.B.Y != B.B.Y;
        }


        // AABB-Check
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Overlap(double a1, double a2, double b1, double b2)
        {
            if (a1 > a2) (a1, a2) = (a2, a1);
            if (b1 > b2) (b1, b2) = (b2, b1);
            return a2 >= b1 && b2 >= a1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Intersects(Point p, Point a, Point b)
        {
            return p.X >= Math.Min(a.X, b.X) - Math.EPS9 && p.X <= Math.Max(a.X, b.X) + Math.EPS9 &&
                   p.Y >= Math.Min(a.Y, b.Y) - Math.EPS9 && p.Y <= Math.Max(a.Y, b.Y) + Math.EPS9;
        }

    }
}