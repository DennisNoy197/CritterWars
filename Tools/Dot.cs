using System;
using System.Text.Json.Serialization;
using System.Runtime.CompilerServices;



namespace CritterWars.Tools
{
     public class Dot
    {
        public Dot()
        {
            X = 0;
            Y = 0;
        }

        [JsonConstructor]
        public Dot(int x, int y)
        {
            X = x;
            Y = y;
        }


        public int X
        {
            get; set;
        }
        
        public int Y
        {
            get; set;
        }


        public Point Flat()
        {
            return new Point(X, Y);
        }
        
        public SixLabors.ImageSharp.Point SixLabors()
        {
            return new SixLabors.ImageSharp.Point(X, Y);
        }

        public System.Drawing.Point SystemDrawing()
        {
            return new System.Drawing.Point(X, Y);
        }


        /// <summary>
        /// Calculates the Euclidean distance to another dot.
        /// </summary>
        public double Distance(Dot other)
        {
            return Math.Hypothenuse(X - other.X, Y - other.Y);
        }

        public override bool Equals(object? other)
        {
            if (other is null || other.GetType() != typeof(Dot)) return false;
            Dot o = (Dot)other;
            return X == o.X && Y == o.Y;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(X, Y);
        }

        public override string ToString()
        {
            return $"Dot: X {X} / Y {Y} ";
        }
 

        // Expliziter Cast von Flat.Point
        public static explicit operator Dot(Point p)
        {
            return new Dot(Math.Round(p.X), Math.Round(p.Y));
        }

        // Expliziter Cast zu Flat.Point
        public static explicit operator Point(Dot d)
        {
            return new Point(d.X, d.Y);
        }

        // Expliziter Cast von System.Drawing.Point
        public static explicit operator Dot(System.Drawing.Point p)
        {
            return new Dot(p.X, p.Y);
        }

        // Expliziter Cast zu System.Drawing.Point
        public static explicit operator System.Drawing.Point(Dot d)
        {
            return new System.Drawing.Point(d.X, d.Y);
        }

        // Impliziter Cast von SixLabors.ImageSharp.Point
        public static implicit operator Dot(SixLabors.ImageSharp.Point p)
        {
            return new Dot(p.X, p.Y);
        }

        // Impliziter Cast zu SixLabors.ImageSharp.Point
        public static implicit operator SixLabors.ImageSharp.Point(Dot d)
        {
            return new Dot(d.X, d.Y);
        }


        public static Dot operator +(Dot A, Dot B)
        {
            ArgumentNullException.ThrowIfNull(A);
            ArgumentNullException.ThrowIfNull(B);
            return new Dot(A.X + B.X, A.Y + B.Y);
        }

        public static Dot operator -(Dot A, Dot B)
        {
            ArgumentNullException.ThrowIfNull(A);
            ArgumentNullException.ThrowIfNull(B);
            return new Dot(A.X - B.X, A.Y - B.Y);
        }

        public static Dot operator -(Dot P)
        {
            ArgumentNullException.ThrowIfNull(P);
            return new Dot(-P.X, -P.Y);
        }

        public static bool operator ==(Dot A, Dot B)
        {
            return A.X == B.X && A.Y == B.Y;
        }

        public static bool operator !=(Dot A, Dot B)
        {
            return A.X != B.X || A.Y != B.Y;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int DoT(Dot u, Dot v)
        {
            return u.X * v.X + u.Y * v.Y;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Cross(Dot a, Dot b, Dot c)
        {
            return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (Dot P, Dot Q) Sort(Dot p1, Dot p2)
        {
            // lexikografisch: zuerst Y, bei Gleichheit X
            return (p1.Y < p2.Y) || (p1.Y == p2.Y && p1.X <= p2.X)
                ? (p1, p2)
                : (p2, p1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (Dot P, Dot Q, Dot R) Sort(Dot p1, Dot p2, Dot p3)
        {
            if (LexYX(p1, p2) > 0) (p1, p2) = (p2, p1);
            if (LexYX(p1, p3) > 0) (p1, p3) = (p3, p1);
            if (LexYX(p2, p3) > 0) (p2, p3) = (p3, p2);

            return (p1, p2, p3);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (Dot P, Dot Q, Dot R, Dot S) Sort(Dot p1, Dot p2, Dot p3, Dot p4)
        {
            // Optimal network: (1,2), (3,4), (1,3), (2,4), (2,3)
            if (LexYX(p1, p2) > 0) (p1, p2) = (p2, p1);
            if (LexYX(p3, p4) > 0) (p3, p4) = (p4, p3);
            if (LexYX(p1, p3) > 0) (p1, p3) = (p3, p1);
            if (LexYX(p2, p4) > 0) (p2, p4) = (p4, p2);
            if (LexYX(p2, p3) > 0) (p2, p3) = (p3, p2);

            return (p1, p2, p3, p4);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int LexYX(in Dot a, in Dot b)
        {
            int cy = a.Y.CompareTo(b.Y);
            return cy != 0 ? cy : a.X.CompareTo(b.X);
        }
    }
}


