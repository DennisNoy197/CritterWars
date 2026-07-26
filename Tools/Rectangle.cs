using System;
using System.Text.Json.Serialization;



namespace CritterWars.Tools
{
    public class Rectangle
    {
        [JsonConstructor]
        internal Rectangle(Point center, Vector a, Vector b, Vector c, Vector d)
        {
            this.center = center;
            this.a = a;
            this.b = b;
            this.c = c;
            this.d = d;

            size = new(Math.Abs(b.Distance(a)), Math.Abs(d.Distance(a)));
            angle = new Vector(a.ToPoint(), b.ToPoint()).Alpha;
        }
        
        public Rectangle(Point position, Size size, Angle angle)
        {
            a = new();
            b = new();
            c = new();
            d = new();
            center = new();

            this.size = size;
            this.angle = angle;
            UpdateVectorsFromPosition(position);
        }

        public Rectangle(Point position, Size size) 
        {
            a = new();
            b = new();
            c = new();
            d = new();
            center = new();

            this.size = size;
            this.angle = new();
            UpdateVectorsFromPosition(position);
        }

        public Rectangle(double x, double y, double width, double height, double angleDeg = 0) 
        {
            a = new();
            b = new();
            c = new();
            d = new();
            center = new();

            size = new(width, height);
            angle = new();
            UpdateVectorsFromPosition(new (x, y));
        }

        public Rectangle() 
        {
            a = new();
            b = new();
            c = new();
            d = new();
            center = new();
                        
            size = new Size(0, 0);
            angle = new();
            UpdateVectorsFromPosition(new(0, 0));
        }


        private Point center;
        private Vector a, b, c, d;
        private Size size;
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
                UpdateVectorsFromCenter();
            }
        }

        public Size Size
        {
            get => size;
            set
            {
                size = value;
                UpdateVectorsFromCenter();
            }
        }

        public Angle Angle
        {
            get => angle;
            set
            {
                angle = value;
                UpdateVectorsFromCenter();
            }
        }

        public double Width
        {
            get => size.Width;
            set
            {
                size = new Size(value, size.Height);
                UpdateVectorsFromCenter();
            }
        }

        public double Height
        {
            get => size.Height;
            set
            {
                size = new Size(size.Width, value);
                UpdateVectorsFromCenter();
            }
        }

        // obere linke Ecke wie bei AABB
        public Point Position
        {
            get
            {
                var halfX = new Vector(angle, size.Width / 2.0);
                var halfY = new Vector(angle + Angle.FromDegrees(90), size.Height / 2.0);
                return center - (halfX + halfY).ToPoint();
            }
            set
            {
                UpdateVectorsFromPosition(value);
            }
        }

        public (Point A, Point B, Point C, Point D) Corners
            => (center + a.ToPoint(),
                center + b.ToPoint(),
                center + c.ToPoint(),
                center + d.ToPoint());

        // Kanten als Vektoren AB, BC, CD, DA
        public (Vector AB, Vector BC, Vector CD, Vector DA) Edges
        {
            get
            {
                var (A, B, C, D) = Corners;
                return (new Vector(A, B), new Vector(B, C), new Vector(C, D), new Vector(D, A));
            }
        }

        // ───────────────────────────────────────────────────────────────
        // Hilfsmethoden
        // ───────────────────────────────────────────────────────────────

        private void UpdateVectorsFromCenter()
        {
            double halfW = size.Width / 2.0;
            double halfH = size.Height / 2.0;
            double diag = Math.Hypothenuse(halfW, halfH);

            a = new Vector(angle + Angle.FromDegrees(225), diag);
            b = new Vector(angle + Angle.FromDegrees(315), diag);
            c = new Vector(angle + Angle.FromDegrees(45),  diag);
            d = new Vector(angle + Angle.FromDegrees(135), diag);
        }

        private void UpdateVectorsFromPosition(Point position)
        {
            double halfW = size.Width / 2.0;
            double halfH = size.Height / 2.0;

            Vector halfX = new(angle, halfW);
            Vector halfY = new(angle + Angle.FromDegrees(90), halfH);

            center = position + (halfX + halfY).ToPoint();
            UpdateVectorsFromCenter();
        }

        // ───────────────────────────────────────────────────────────────
        // Geometrische Methoden
        // ───────────────────────────────────────────────────────────────

        public void Translate(Vector direction)
        {
            center += direction.ToPoint();
        }

        public void Rotate(Angle delta)
        {
            angle += delta;
            UpdateVectorsFromCenter();
        }

        public void Rotate(Point axis, Angle delta)
        {
            Vector AxisCenter = new(axis, center);
            AxisCenter.Rotate(delta);

            center = AxisCenter.ToPoint();
            angle += delta; 
            
            UpdateVectorsFromCenter();
        }

        public void Scale(double sx, double sy)
        {
            if (sx == 0 || sy == 0)
                throw new ArgumentException("Scale factors must be non-zero.", nameof(sx));

            // Skalierung relativ zum Mittelpunkt
            size = new Size(size.Width * sx, size.Height * sy);
            UpdateVectorsFromCenter();
        }

        public void Scale(double factor)
        {
            Scale(factor, factor);
        }

        public void Inflate(double dx, double dy)
        {
            // Vergrößert um dx/dy in jede Richtung – Rotation bleibt
            double newW = size.Width + 2 * dx;
            double newH = size.Height + 2 * dy;

            if (newW < 0) newW = 0;
            if (newH < 0) newH = 0;

            size = new Size(newW, newH);
            UpdateVectorsFromCenter();
        }

        public void Deflate(double dx, double dy)
        {
            // Vergrößert um dx/dy in jede Richtung – Rotation bleibt
            double newW = size.Width - 2 * dx;
            double newH = size.Height - 2 * dy;

            if (newW < 0) newW = 0;
            if (newH < 0) newH = 0;

            size = new Size(newW, newH);
            UpdateVectorsFromCenter();
        }

        public Rectangle GetBoundingRectangle()
        {
            // Holt die vier Eckpunkte des gedrehten Rechtecks
            var (A, B, C, D) = Corners;

            // Minimum- und Maximum-Koordinaten bestimmen
            double minX = System.Math.Min(System.Math.Min(A.X, B.X), System.Math.Min(C.X, D.X));
            double maxX = System.Math.Max(System.Math.Max(A.X, B.X), System.Math.Max(C.X, D.X));
            double minY = System.Math.Min(System.Math.Min(A.Y, B.Y), System.Math.Min(C.Y, D.Y));
            double maxY = System.Math.Max(System.Math.Max(A.Y, B.Y), System.Math.Max(C.Y, D.Y));

            // AABB-Rechteck konstruieren (Position = obere linke Ecke)
            return new Rectangle(minX, minY, maxX - minX, maxY - minY);
        }

        public Box GetBoundingBox()
        {
            // Eckpunkte des gedrehten Rechtecks ermitteln
            var (A, B, C, D) = Corners;

            // Minimal- und Maximalwerte bestimmen
            double minX = System.Math.Min(System.Math.Min(A.X, B.X), System.Math.Min(C.X, D.X));
            double maxX = System.Math.Max(System.Math.Max(A.X, B.X), System.Math.Max(C.X, D.X));
            double minY = System.Math.Min(System.Math.Min(A.Y, B.Y), System.Math.Min(C.Y, D.Y));
            double maxY = System.Math.Max(System.Math.Max(A.Y, B.Y), System.Math.Max(C.Y, D.Y));

            // Ganze Zahlen für AABB.Box (auf ganze Pixel gerundet)
            int x = (int)System.Math.Floor(minX);
            int y = (int)System.Math.Floor(minY);
            int width = (int)System.Math.Ceiling(maxX) - x;
            int height = (int)System.Math.Ceiling(maxY) - y;

            return new Box(x, y, width, height);
        }

        public void Clamp(Box bounds)
        {
            // Hole die aktuelle AABB des gedrehten Rechtecks
            var aabb = GetBoundingBox();

            // Verschiebung berechnen, falls das Rechteck außerhalb liegt
            double dx = 0;
            double dy = 0;

            // Links herausragend?
            if (aabb.X < bounds.X)
                dx = bounds.X - aabb.X;

            // Rechts herausragend?
            if (aabb.X + aabb.Width > bounds.X + bounds.Width)
                dx = (bounds.X + bounds.Width) - (aabb.X + aabb.Width);

            // Oben herausragend?
            if (aabb.Y < bounds.Y)
                dy = bounds.Y - aabb.Y;

            // Unten herausragend?
            if (aabb.Y + aabb.Height > bounds.Y + bounds.Height)
                dy = (bounds.Y + bounds.Height) - (aabb.Y + aabb.Height);

            // Wenn Verschiebung nötig → Rechteck verschieben
            if (dx != 0 || dy != 0)
                Translate(new Vector(dx, dy));
        }

        public bool Contains(Point p)
        {
            // Punkt in lokales Koordinatensystem transformieren
            var local = p - center;
            double cos = System.Math.Cos(-angle.Radiant);
            double sin = System.Math.Sin(-angle.Radiant);
            double lx = local.X * cos - local.Y * sin;
            double ly = local.X * sin + local.Y * cos;

            return (lx >= -size.Width / 2.0 && lx <= size.Width / 2.0 &&
                    ly >= -size.Height / 2.0 && ly <= size.Height / 2.0);
        }

        public bool Intersects(Rectangle other)
        {
            var (A, B, C, D) = Corners;
            var (A2, B2, C2, D2) = other.Corners;

            Point[] polyA = [A, B, C, D];
            Point[] polyB = [A2, B2, C2, D2];

            return SAT.Intersects(polyA, polyB);
        }



        // ───────────────────────────────────────────────────────────────
        // Operatoren & Konvertierungen
        // ───────────────────────────────────────────────────────────────

        public override bool Equals(object? obj)
        {
            return obj is Rectangle r
            && this.a == r.a
            && this.b == r.b
            && this.c == r.c
            && this.d == r.d
            && this.center == r.center;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(a, b, c, d, center);
        }

        public override string ToString()
        {
            return $"Rectangle Pos={Position} Size={Size} Angle={Angle.Degree:F1}°";
        }


        public static bool operator ==(Rectangle a, Rectangle b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null) return false;
            return a.a == b.a && a.b == b.b && a.c == b.c && a.d == b.d && a.center == b.center;
        }
        
        public static bool operator !=(Rectangle a, Rectangle b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (b is null) return false;
            return a.a != b.a || a.b != b.b || a.c != b.c || a.d != b.d || a.center != b.center;
        }

        public static explicit operator System.Drawing.Rectangle(Rectangle r)
        {
            var p = r.Position;
            return new System.Drawing.Rectangle(
                (int)p.X,
                (int)p.Y,
                (int)r.Width,
                (int)r.Height
            );
        }

        public static explicit operator Rectangle(System.Drawing.Rectangle r)
        {
            var p = r.Location;
            return new Rectangle(p.X, p.Y, r.Width, r.Height);
        }

        public static explicit operator SixLabors.ImageSharp.Rectangle(Rectangle r)
        {
            Point p = r.Position;
            return new SixLabors.ImageSharp.Rectangle(
                (int)p.X,
                (int)p.Y,
                (int)r.Width,
                (int)r.Height
            );
        }

        public static explicit operator Rectangle(SixLabors.ImageSharp.Rectangle r)
        {
            return new Rectangle(r.X, r.Y, r.Width, r.Height);
        }
        
        public static explicit operator Box(Rectangle r)
        {
            Point p = r.Position;
            return new Box(
                (int)p.X,
                (int)p.Y,
                (int)r.Width,
                (int)r.Height
            );
        }
        
        public static explicit operator Rectangle(Box r)
        {
            return new Rectangle(r.X, r.Y, r.Width, r.Height);
        }

    }
}