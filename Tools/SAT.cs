using System;
using System.Collections.Generic;


namespace CritterWars.Tools
{
    /// <summary>
    /// Separating Axis Theorem helper for convex polygon intersection checks.
    /// </summary>
    public static class SAT
    {
        private const double AxisTolerance = Math.EPS9;

        public static bool Intersects(Point[] polygonA, Point[] polygonB)
        {
            ArgumentNullException.ThrowIfNull(polygonA);
            ArgumentNullException.ThrowIfNull(polygonB);

            return Intersects((ReadOnlySpan<Point>)polygonA, (ReadOnlySpan<Point>)polygonB);
        }

        public static bool Intersects(IReadOnlyList<Point> polygonA, IReadOnlyList<Point> polygonB)
        {
            ArgumentNullException.ThrowIfNull(polygonA);
            ArgumentNullException.ThrowIfNull(polygonB);

            var copyA = CopyToArray(polygonA, nameof(polygonA));
            var copyB = CopyToArray(polygonB, nameof(polygonB));

            return Intersects(copyA, copyB);
        }

        public static bool Intersects(ReadOnlySpan<Point> polygonA, ReadOnlySpan<Point> polygonB)
        {
            EnsureValidPolygon(polygonA, nameof(polygonA));
            EnsureValidPolygon(polygonB, nameof(polygonB));

            if (HasSeparatingAxis(polygonA, polygonB)) return false;
            if (HasSeparatingAxis(polygonB, polygonA)) return false;

            return true;
        }

        private static bool HasSeparatingAxis(ReadOnlySpan<Point> source, ReadOnlySpan<Point> target)
        {
            int count = source.Length;
            for (int i = 0; i < count; i++)
            {
                Point current = source[i];
                Point next = source[(i + 1) % count];

                var edge = new Segment(current, next);
                Vector edgeVector = edge.Vector;
                double axisLength = edgeVector.Length;
                if (axisLength <= AxisTolerance)
                {
                    continue; // Degenerate edge, skip axis.
                }

                double axisX = -edgeVector.Y / axisLength;
                double axisY = edgeVector.X / axisLength;

                (double minSource, double maxSource) = Project(source, axisX, axisY);
                (double minTarget, double maxTarget) = Project(target, axisX, axisY);

                if (maxSource < minTarget - AxisTolerance || maxTarget < minSource - AxisTolerance)
                {
                    return true;
                }
            }

            return false;
        }

        private static (double Min, double Max) Project(ReadOnlySpan<Point> polygon, double axisX, double axisY)
        {
            double min = double.PositiveInfinity;
            double max = double.NegativeInfinity;

            for (int i = 0; i < polygon.Length; i++)
            {
                Point p = polygon[i];
                double projection = p.X * axisX + p.Y * axisY;

                if (projection < min) min = projection;
                if (projection > max) max = projection;
            }

            return (min, max);
        }

        private static void EnsureValidPolygon(ReadOnlySpan<Point> polygon, string paramName)
        {
            if (polygon.Length < 3)
            {
                throw new ArgumentException("A polygon requires at least three points for SAT collision tests.", paramName);
            }

            for (int i = 0; i < polygon.Length; i++)
            {
                if (polygon[i] is null)
                {
                    throw new ArgumentException("Polygon contains a null point reference.", paramName);
                }
            }
        }

        private static Point[] CopyToArray(IReadOnlyList<Point> source, string paramName)
        {
            var buffer = new Point[source.Count];
            for (int i = 0; i < source.Count; i++)
            {
                Point point = source[i] ?? throw new ArgumentException("Polygon contains a null point reference.", paramName);
                buffer[i] = point;
            }

            return buffer;
        }
    }
}
