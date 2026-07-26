using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp;
using SixLabors;
using System.Runtime.CompilerServices;



namespace CritterWars.Tools
{  
    public class Point
    {
        public Point()
        {
            X = 0;
            Y = 0;
        }

        [JsonConstructor]
        public Point(double x, double y)
        {
            X = x;
            Y = y;
        }


        public double X
        {
            get; set;
        }

        public double Y
        {
            get; set;
        }


        public SixLabors.ImageSharp.Point SixLabors()
        {
            return new SixLabors.ImageSharp.Point((int)X, (int)Y);
        }
        public System.Drawing.Point SystemDrawing()
        {
            return new System.Drawing.Point((int)X, (int)Y);
        }

        public double Distance(Point other)
        {
            return Math.Hypothenuse(X - other.X, Y - other.Y);
        }

        public Vector Vector(Point direction)
        {
            return new Vector(direction.X - X, direction.Y - Y);
        }

        public double Dot(Point other)
        {
            return X * other.X + Y * other.Y;
        }

        public static double Dot(Point A, Point B)
        {
            return (A.X * B.X) + (A.Y * B.Y);
        }

        public double Cross(Point other)
        {
            return X * other.Y - Y * other.X;
        }


        public static double Cross(Point A, Point B)
        {
            return A.X * B.Y - A.Y * B.X;
        }

        public static double Cross(Point a, Point b, Point c)
        {
            double bax = (double)b.X - a.X;
            double bay = (double)b.Y - a.Y;
            double cax = (double)c.X - a.X;
            double cay = (double)c.Y - a.Y;
            return bax * cay - bay * cax;

        }

        public override bool Equals(object? other)
        {
            if (other is null || other.GetType() != typeof(Point)) return false;
            Point o = (Point)other;
            return X == o.X && Y == o.Y;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(X, Y);
        }

        public override string ToString()
        {
            return "Point: X " + X + " / Y " + Y + " ";
        }


        public static Point Empty
        {
            get { return new Point(0, 0); }
        }



        // Impliziter Cast von System.Drawing.Point
        public static explicit operator Point(System.Drawing.Point p)
        {
            return new Point(p.X, p.Y);
        }

        // Impliziter Cast von SixLabors.ImageSharp.Point
        public static implicit operator Point(SixLabors.ImageSharp.Point p)
        {
            return new Point(p.X, p.Y);
        }

        // Impliziter Cast von System.Drawing.Point
        public static explicit operator System.Drawing.Point(Point p)
        {
            return new System.Drawing.Point((int)p.X, (int)p.Y);
        }

        // Impliziter Cast von SixLabors.ImageSharp.Point
        public static implicit operator SixLabors.ImageSharp.Point(Point p)
        {
            return new SixLabors.ImageSharp.Point((int)p.X, (int)p.Y);
        }



        public static Point operator +(Point A, Point B)
        {
            ArgumentNullException.ThrowIfNull(A);
            ArgumentNullException.ThrowIfNull(B);
            return new Point(A.X + B.X, A.Y + B.Y);
        }

        public static Point operator -(Point A, Point B)
        {
            ArgumentNullException.ThrowIfNull(A);
            ArgumentNullException.ThrowIfNull(B);
            return new Point(A.X - B.X, A.Y - B.Y);
        }

        public static Point operator -(Point P)
        {
            ArgumentNullException.ThrowIfNull(P);
            return new Point(-P.X, -P.Y);
        }

        public static bool operator ==(Point A, Point B)
        {
            return A.X == B.X && A.Y == B.Y;
        }

        public static bool operator !=(Point A, Point B)
        {
            return A.X != B.X || A.Y != B.Y;
        }


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (Point P, Point Q) Sort(Point p1, Point p2)
        {
            // lexikografisch: zuerst Y, bei Gleichheit X
            return (p1.Y < p2.Y) || (p1.Y == p2.Y && p1.X <= p2.X)
                ? (p1, p2)
                : (p2, p1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (Point P, Point Q, Point R) Sort(Point p1, Point p2, Point p3)
        {
            if (LexYX(p1, p2) > 0) (p1, p2) = (p2, p1);
            if (LexYX(p1, p3) > 0) (p1, p3) = (p3, p1);
            if (LexYX(p2, p3) > 0) (p2, p3) = (p3, p2);

            return (p1, p2, p3);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (Point P, Point Q, Point R, Point S) Sort(Point p1, Point p2, Point p3, Point p4)
        {
            // Optimal network: (1,2), (3,4), (1,3), (2,4), (2,3)
            if (LexYX(p1, p2) > 0) (p1, p2) = (p2, p1);
            if (LexYX(p3, p4) > 0) (p3, p4) = (p4, p3);
            if (LexYX(p1, p3) > 0) (p1, p3) = (p3, p1);
            if (LexYX(p2, p4) > 0) (p2, p4) = (p4, p2);
            if (LexYX(p2, p3) > 0) (p2, p3) = (p3, p2);

            return (p1, p2, p3, p4);
        }

    
        /// <summary>
        /// Returns a new list of points sorted deterministically by Y, then by X (ascending).
        /// The input list is not modified.
        /// </summary>
        /// <param name="points">Points to sort.</param>
        /// <returns>New list sorted by (Y, then X).</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="points"/> is null.</exception>
        public static List<Point> Sort(List<Point> points)
        {
            ArgumentNullException.ThrowIfNull(points);

            var sorted = new List<Point>(points);
            sorted.Sort((p, q) =>
            {
                int byY = p.Y.CompareTo(q.Y);
                if (byY != 0) return byY;

                int byX = p.X.CompareTo(q.X);
                if (byX != 0) return byX;

                // Points are identical in (X,Y); keep as equal.
                return 0;
            });
            return sorted;
        }
    
    
    
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int LexYX(in Point a, in Point b)
        {
            int cy = a.Y.CompareTo(b.Y);
            return cy != 0 ? cy : a.X.CompareTo(b.X);
        }
    }
}


