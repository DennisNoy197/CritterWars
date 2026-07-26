using System;
using System.Collections.Generic;



namespace CritterWars.Tools
{
    /// <summary>
    /// Gilbert-Johnson-Keerthi distance algorithm for 2D convex shapes.
    /// </summary>
    public static class GJK
    {
        private const int DefaultMaxIterations = 32;
        private const double Tolerance = Math.EPS9;

        public readonly struct Result
        {
            public Result(bool intersects, double distance, Point pointOnA, Point pointOnB, int iterations)
            {
                Intersects = intersects;
                Distance = distance;
                PointOnA = pointOnA;
                PointOnB = pointOnB;
                Iterations = iterations;
            }

            public bool Intersects { get; }

            public double Distance { get; }

            public Point PointOnA { get; }

            public Point PointOnB { get; }

            public int Iterations { get; }
        }

        public static Result Distance(Point[] shapeA, Point[] shapeB, int maxIterations = DefaultMaxIterations)
        {
            ArgumentNullException.ThrowIfNull(shapeA);
            ArgumentNullException.ThrowIfNull(shapeB);

            return Distance((ReadOnlySpan<Point>)shapeA, (ReadOnlySpan<Point>)shapeB, maxIterations);
        }

        public static Result Distance(IReadOnlyList<Point> shapeA, IReadOnlyList<Point> shapeB, int maxIterations = DefaultMaxIterations)
        {
            ArgumentNullException.ThrowIfNull(shapeA);
            ArgumentNullException.ThrowIfNull(shapeB);

            var bufferA = CopyToArray(shapeA, nameof(shapeA));
            var bufferB = CopyToArray(shapeB, nameof(shapeB));

            return Distance(bufferA, bufferB, maxIterations);
        }

        public static Result Distance(ReadOnlySpan<Point> shapeA, ReadOnlySpan<Point> shapeB, int maxIterations = DefaultMaxIterations)
        {
            if (maxIterations < 1) throw new ArgumentOutOfRangeException(nameof(maxIterations), "Iterations must be positive.");

            EnsureValidShape(shapeA, nameof(shapeA));
            EnsureValidShape(shapeB, nameof(shapeB));

            var simplex = new Simplex();
            Vector direction = InitialDirection(shapeA, shapeB);

            var initialVertex = Support(shapeA, shapeB, direction);
            simplex.Add(initialVertex);

            bool containsOrigin = simplex.Reduce(Tolerance, ref direction);
            if (containsOrigin)
            {
                simplex.GetWitnessPoints(out Vector originA, out Vector originB);
                return new Result(true, 0.0, originA.ToPoint(), originB.ToPoint(), 0);
            }

            int iterations = 0;
            while (iterations < maxIterations)
            {
                if (direction.IsNearlyZero(Tolerance))
                {
                    break;
                }

                var next = Support(shapeA, shapeB, direction);
                double projection = Vector.Dot(next.Point, direction);

                if (projection <= Tolerance || simplex.Contains(next.IndexA, next.IndexB))
                {
                    break;
                }

                simplex.Add(next);
                iterations++;

                if (simplex.Reduce(Tolerance, ref direction))
                {
                    simplex.GetWitnessPoints(out Vector contactA, out Vector contactB);
                    return new Result(true, 0.0, contactA.ToPoint(), contactB.ToPoint(), iterations);
                }
            }

            Vector closest = simplex.GetClosestPoint();
            double distance = closest.Length;
            bool intersects = distance <= Tolerance;
            simplex.GetWitnessPoints(out Vector pointA, out Vector pointB);

            return new Result(intersects, intersects ? 0.0 : distance, pointA.ToPoint(), pointB.ToPoint(), iterations);
        }

        public static bool Intersects(Point[] shapeA, Point[] shapeB, int maxIterations = DefaultMaxIterations)
        {
            return Distance(shapeA, shapeB, maxIterations).Intersects;
        }

        public static bool Intersects(ReadOnlySpan<Point> shapeA, ReadOnlySpan<Point> shapeB, int maxIterations = DefaultMaxIterations)
        {
            return Distance(shapeA, shapeB, maxIterations).Intersects;
        }

        private static SimplexVertex Support(ReadOnlySpan<Point> shapeA, ReadOnlySpan<Point> shapeB, Vector direction)
        {
            Vector dir = direction;
            if (dir.IsNearlyZero(Tolerance))
            {
                dir = new Vector(1, 0);
            }

            int indexA = FindSupport(shapeA, dir.X, dir.Y);
            int indexB = FindSupport(shapeB, -dir.X, -dir.Y);

            var pointA = new Vector(shapeA[indexA].X, shapeA[indexA].Y);
            var pointB = new Vector(shapeB[indexB].X, shapeB[indexB].Y);

            return new SimplexVertex
            {
                Point = pointA - pointB,
                PointA = pointA,
                PointB = pointB,
                IndexA = indexA,
                IndexB = indexB,
                Weight = 0.0
            };
        }

        private static Vector InitialDirection(ReadOnlySpan<Point> shapeA, ReadOnlySpan<Point> shapeB)
        {
            Vector centroidA = ComputeCentroid(shapeA);
            Vector centroidB = ComputeCentroid(shapeB);
            Vector direction = centroidA - centroidB;

            if (direction.IsNearlyZero(Tolerance))
            {
                direction = new Vector(1, 0);
            }

            return direction;
        }

        private static Vector ComputeCentroid(ReadOnlySpan<Point> shape)
        {
            double sumX = 0.0;
            double sumY = 0.0;

            for (int i = 0; i < shape.Length; i++)
            {
                sumX += shape[i].X;
                sumY += shape[i].Y;
            }

            double inv = 1.0 / shape.Length;
            return new Vector(sumX * inv, sumY * inv);
        }

        private static int FindSupport(ReadOnlySpan<Point> points, double dirX, double dirY)
        {
            int bestIndex = 0;
            double bestProjection = points[0].X * dirX + points[0].Y * dirY;

            for (int i = 1; i < points.Length; i++)
            {
                double projection = points[i].X * dirX + points[i].Y * dirY;
                if (projection > bestProjection)
                {
                    bestProjection = projection;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private static void EnsureValidShape(ReadOnlySpan<Point> shape, string name)
        {
            if (shape.Length == 0)
            {
                throw new ArgumentException("Convex shape must contain at least one point.", name);
            }

            for (int i = 0; i < shape.Length; i++)
            {
                if (shape[i] is null)
                {
                    throw new ArgumentException("Shape contains a null point reference.", name);
                }
            }
        }

        private static Point[] CopyToArray(IReadOnlyList<Point> source, string name)
        {
            var buffer = new Point[source.Count];
            for (int i = 0; i < source.Count; i++)
            {
                Point point = source[i] ?? throw new ArgumentException("Shape contains a null point reference.", name);
                buffer[i] = point;
            }

            return buffer;
        }

        private struct Simplex
        {
            public SimplexVertex V0;
            public SimplexVertex V1;
            public SimplexVertex V2;
            public int Count;

            public void Add(SimplexVertex vertex)
            {
                switch (Count)
                {
                    case 0:
                        V0 = vertex;
                        Count = 1;
                        break;
                    case 1:
                        V1 = V0;
                        V0 = vertex;
                        Count = 2;
                        break;
                    case 2:
                        V2 = V1;
                        V1 = V0;
                        V0 = vertex;
                        Count = 3;
                        break;
                    default:
                        V2 = V1;
                        V1 = V0;
                        V0 = vertex;
                        Count = 3;
                        break;
                }
            }

            public bool Contains(int indexA, int indexB)
            {
                if (Count >= 1 && V0.IndexA == indexA && V0.IndexB == indexB) return true;
                if (Count >= 2 && V1.IndexA == indexA && V1.IndexB == indexB) return true;
                if (Count >= 3 && V2.IndexA == indexA && V2.IndexB == indexB) return true;
                return false;
            }

            public bool Reduce(double tolerance, ref Vector direction)
            {
                switch (Count)
                {
                    case 1:
                        V0.Weight = 1.0;
                        direction = -V0.Point;
                        return V0.Point.LengthSquared <= tolerance * tolerance;
                    case 2:
                        return ReduceLine(tolerance, ref direction);
                    case 3:
                        return ReduceTriangle(tolerance, ref direction);
                    default:
                        direction = new Vector(1, 0);
                        return false;
                }
            }

            private bool ReduceLine(double tolerance, ref Vector direction)
            {
                Vector A = V0.Point;
                Vector B = V1.Point;
                Vector AB = B - A;
                double abLengthSquared = AB.LengthSquared;

                if (abLengthSquared <= tolerance * tolerance)
                {
                    V0.Weight = 1.0;
                    Count = 1;
                    direction = -A;
                    return A.LengthSquared <= tolerance * tolerance;
                }

                double t = Vector.Dot(-A, AB) / abLengthSquared;
                t = Math.Clamp(t, 0.0, 1.0);

                if (t <= tolerance)
                {
                    V0.Weight = 1.0;
                    Count = 1;
                    direction = -A;
                    return A.LengthSquared <= tolerance * tolerance;
                }

                if (t >= 1.0 - tolerance)
                {
                    V1.Weight = 1.0;
                    V0 = V1;
                    Count = 1;
                    direction = -V0.Point;
                    return V0.Point.LengthSquared <= tolerance * tolerance;
                }

                V0.Weight = 1.0 - t;
                V1.Weight = t;
                Vector closest = V0.Point * V0.Weight + V1.Point * V1.Weight;
                direction = -closest;
                return closest.LengthSquared <= tolerance * tolerance;
            }

            private bool ReduceTriangle(double tolerance, ref Vector direction)
            {
                Vector A = V0.Point;
                Vector B = V1.Point;
                Vector C = V2.Point;

                Vector AB = B - A;
                Vector AC = C - A;
                Vector AO = -A;

                Vector abPerp = Vector.TripleProduct(AC, AB, AB);
                if (!abPerp.IsNearlyZero(tolerance) && Vector.Dot(abPerp, AO) > 0.0)
                {
                    Count = 2;
                    return Reduce(tolerance, ref direction);
                }

                Vector acPerp = Vector.TripleProduct(AB, AC, AC);
                if (!acPerp.IsNearlyZero(tolerance) && Vector.Dot(acPerp, AO) > 0.0)
                {
                    V1 = V2;
                    Count = 2;
                    return Reduce(tolerance, ref direction);
                }

                double area = Vector.Cross(AB, AC);
                if (System.Math.Abs(area) <= tolerance)
                {
                    V1 = V2;
                    Count = 2;
                    return Reduce(tolerance, ref direction);
                }

                V0.Weight = Vector.Cross(B, C) / area;
                V1.Weight = Vector.Cross(C, A) / area;
                V2.Weight = Vector.Cross(A, B) / area;

                direction = Vector.Zero;
                return true;
            }

            public Vector GetClosestPoint()
            {
                return Count switch
                {
                    1 => V0.Point,
                    2 => V0.Point * V0.Weight + V1.Point * V1.Weight,
                    3 => Vector.Zero,
                    _ => Vector.Zero
                };
            }

            public void GetWitnessPoints(out Vector pointA, out Vector pointB)
            {
                switch (Count)
                {
                    case 1:
                        pointA = V0.PointA;
                        pointB = V0.PointB;
                        break;
                    case 2:
                        pointA = V0.PointA * V0.Weight + V1.PointA * V1.Weight;
                        pointB = V0.PointB * V0.Weight + V1.PointB * V1.Weight;
                        break;
                    case 3:
                        pointA = V0.PointA * V0.Weight + V1.PointA * V1.Weight + V2.PointA * V2.Weight;
                        pointB = V0.PointB * V0.Weight + V1.PointB * V1.Weight + V2.PointB * V2.Weight;
                        break;
                    default:
                        pointA = Vector.Zero;
                        pointB = Vector.Zero;
                        break;
                }
            }
        }

        private struct SimplexVertex
        {
            public Vector Point;
            public Vector PointA;
            public Vector PointB;
            public double Weight;
            public int IndexA;
            public int IndexB;
        }

        // private readonly struct Vector
        // {
        //     public Vector(double x, double y)
        //     {
        //         X = x;
        //         Y = y;
        //     }

        //     public double X { get; }

        //     public double Y { get; }

        //     public static Vector Zero => new Vector(0.0, 0.0);

        //     public double Length => System.Math.Sqrt(LengthSquared);

        //     public double LengthSquared => X * X + Y * Y;

        //     public bool IsNearlyZero(double tolerance)
        //     {
        //         return LengthSquared <= tolerance * tolerance;
        //     }

        //     public Point ToPoint()
        //     {
        //         return new Point(X, Y);
        //     }

        //     public static Vector operator +(Vector a, Vector b)
        //     {
        //         return new Vector(a.X + b.X, a.Y + b.Y);
        //     }

        //     public static Vector operator -(Vector a, Vector b)
        //     {
        //         return new Vector(a.X - b.X, a.Y - b.Y);
        //     }

        //     public static Vector operator -(Vector v)
        //     {
        //         return new Vector(-v.X, -v.Y);
        //     }

        //     public static Vector operator *(Vector v, double scalar)
        //     {
        //         return new Vector(v.X * scalar, v.Y * scalar);
        //     }

        //     public static Vector operator *(double scalar, Vector v)
        //     {
        //         return new Vector(v.X * scalar, v.Y * scalar);
        //     }

        //     public static double Dot(Vector a, Vector b)
        //     {
        //         return a.X * b.X + a.Y * b.Y;
        //     }

        //     public static double Cross(Vector a, Vector b)
        //     {
        //         return a.X * b.Y - a.Y * b.X;
        //     }
        // }

        // private static Vector TripleProduct(Vector a, Vector b, Vector c)
        // {
        //     double ac = Vector.Dot(a, c);
        //     double bc = Vector.Dot(b, c);
        //     return new Vector(b.X * ac - a.X * bc, b.Y * ac - a.Y * bc);
        // }
    }
}
