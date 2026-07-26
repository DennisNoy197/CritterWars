using System;


namespace CritterWars.Tools
{
    public class Vector
    {
        public Vector()
        {
            x = 0;
            y = 0;
            length = 0;
            alpha = new();    
        }

        public Vector(double X, double Y)
        {
            x = X;
            y = Y;
            length = (float)System.Math.Sqrt(x * x + y * y);
            alpha = new Angle
            {
                Radiant = (float)System.Math.Atan2(y, x)
            };
        }

        public Vector(Angle Alpha, double Length)
        {
            alpha = Alpha;
            length = Length;
            x = length * System.Math.Cos(alpha.Radiant);
            y = length * System.Math.Sin(alpha.Radiant);
        }

        public Vector(Point A, Point B)
        {
            x = B.X - A.X;
            y = B.Y - A.Y;
            length = System.Math.Sqrt(x * x + y * y);
            alpha = new Angle
            {
                Radiant = System.Math.Atan2(y, x)
            };
        }


        private double x;
        private double y;
        private double length;
        private Angle alpha;


        public double X
        {
            get { return x; }
        }

        public double Y
        {
            get { return y; }
        }

        public double Length
        {
            get { return length; }
        }

        public double LengthSquared
        {
            get { return length * length; }
        }
        
        public Angle Alpha
        {
            get { return alpha; }
        }

        public Point ToPoint()
        {
            return new Point(x, y);
        }

        public bool IsNearlyZero(double tolerance)
        {
            return LengthSquared <= tolerance * tolerance;
        }

        public void Rotate(Angle degree)
        {
            Vector vector = new(Alpha + degree, Length);
            x = vector.X;
            y = vector.Y;
            alpha = vector.Alpha;
        }

        public double Distance(Vector other)
        {
            return Math.Hypothenuse(other.X - X, other.Y - Y);
        }
        
        public double Dot(Vector v)
        {
            return v.X * x + v.Y * y;
        }

        public double Cross(Vector v)
        {
            return v.X * y - v.Y * x;
        }
        


        public static double Dot(in Vector a, in Vector b)
        {
            return a.X * b.X + a.Y * b.Y;
        }

        public static double Cross(in Vector a, in Vector b)
        {
            return a.X * b.Y - a.Y * b.X;
        }

        public static Vector TripleProduct(Vector a, Vector b, Vector c)
        {
            double ac = Dot(a, c);
            double bc = Dot(b, c);
            return new Vector(b.X * ac - a.X * bc, b.Y * ac - a.Y * bc);
        }

        public static Vector Zero
        {
            get { return new(0, 0); }
        }

        public static Vector Unit
        {
            get { return new(1, 1); }
        }


        public override bool Equals(object? other)
        {
            if (other is null || other.GetType() != typeof(Vector)) return false;
            Vector o = (Vector)other;
            return x == o.X && y == o.Y && length == o.Length && alpha == o.Alpha;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(X, Y, Length, Alpha);
        }

        public override string ToString()
        {
            return $"Vector P=({X},{Y}) L={Length} Angle={Alpha}";
        }

        public static Vector operator +(Vector A, Vector B)
        {
            ArgumentNullException.ThrowIfNull(A);
            ArgumentNullException.ThrowIfNull(B);
            return new Vector(A.X + B.X, A.Y + B.Y);
        }

        public static Vector operator -(Vector A, Vector B)
        {
            ArgumentNullException.ThrowIfNull(A);
            ArgumentNullException.ThrowIfNull(B);
            return new Vector(A.X - B.X, A.Y - B.Y);
        }

        public static Vector operator -(Vector P)
        {
            ArgumentNullException.ThrowIfNull(P);
            return new Vector(-P.X, -P.Y);
        }

        public static Vector operator *(Vector v, double scalar)
        {
            return new Vector(v.X * scalar, v.Y * scalar);
        }

        public static Vector operator *(double scalar, Vector v)
        {
            return new Vector(v.X * scalar, v.Y * scalar);
        }

        public static Vector operator *(Vector v, int scalar)
        {
            return new Vector(v.X * scalar, v.Y * scalar);
        }

        public static Vector operator *(int scalar, Vector v)
        {
            return new Vector(v.X * scalar, v.Y * scalar);
        }

        public static Vector operator /(Vector v, double scalar)
        {
            return new Vector(v.X / scalar, v.Y / scalar);
        }

        public static Vector operator /(Vector v, int scalar)
        {
            return new Vector(v.X / scalar, v.Y / scalar);
        }

        public static bool operator <(Vector a, Vector b)
        {
            return a.LengthSquared < b.LengthSquared;
        }

        public static bool operator >(Vector a, Vector b)
        {
            return a.LengthSquared > b.LengthSquared;
        }

        public static bool operator <=(Vector a, Vector b)
        {
            return a.LengthSquared <= b.LengthSquared;
        }

        public static bool operator >=(Vector a, Vector b)
        {
            return a.LengthSquared >= b.LengthSquared;
        }


        public static bool operator ==(Vector A, Vector B)
        {
            return A.X == B.X && A.Y == B.Y && A.Length == B.Length && A.Alpha == B.Alpha;
        }

        public static bool operator !=(Vector A, Vector B)
        {
            return A.X != B.X || A.Y != B.Y || A.Length != B.Length || A.Alpha != B.Alpha;
        }

    }
}
	
