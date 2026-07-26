using System;
using System.Text.Json.Serialization;



namespace CritterWars.Tools
{
    /// <summary>
    /// Represents an axis-aligned, integer-based bounding box in pixel space (AABB).
    /// </summary>
    public class Box
    {

        public Box(Dot position, BoxSize size)
        {
            X = position.X;
            Y = position.Y;
            Width = size.Width;
            Height = size.Height;
        }

        [JsonConstructor]
        public Box(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public Box(BoxSize size)
        {
            X = 0;
            Y = 0;
            Width = size.Width;
            Height = size.Height;
        }



        public int X
        {
            get; set;
        }

        public int Y
        {
            get; set;
        }

        public int X2
        {
            get { return X + Width; }
        }

        public int Y2
        {
            get { return Y + Height; }
        }

        public int Width
        {
            get; set;
        }

        public int Height
        {
            get; set;
        }

        public SixLabors.ImageSharp.Rectangle SixLabors
        {
            get
            {
                if (Width < 0 || Height < 0)
                {
                    Box normal = Normalize(this);
                    return new SixLabors.ImageSharp.Rectangle(normal.X, normal.Y, normal.Width, normal.Height);
                }
                return new SixLabors.ImageSharp.Rectangle(X, Y, Width, Height);
            }
        }

        public System.Drawing.Rectangle SystemDrawing
        {
            get
            {
                if (Width < 0 || Height < 0)
                {
                    Box normal = Normalize(this);
                    return new System.Drawing.Rectangle(normal.X, normal.Y, normal.Width, normal.Height);
                }
                return new System.Drawing.Rectangle(X, Y, Width, Height);
            }
        }


        public BoxSize Size
        {
            get { return new BoxSize(Width, Height); }
            set
            {
                Width = value.Width;
                Height = value.Height;
            }
        }

        public Dot Position
        {
            get { return new Dot(X, Y); }
            set
            {
                X = value.X;
                Y = value.Y;
            }
        }

        public int Top
        {
            get { return Math.Min(Y, Y + Height); }
        }

        public int Bottom
        {
            get { return Math.Max(Y, Y + Height); }
        }

        public int Right
        {
            get { return Math.Max(X, X + Width); }
        }

        public int Left
        {
            get { return Math.Min(X, X + Width); }
        }

        public bool IsEmpty
        {
            get { return Width == 0 || Height == 0; }
        }

        /// <summary>
        /// Returns true if this box overlaps the other box.
        /// Touching edges do not count as intersection.
        /// </summary>
        public bool Intersects(Box other)
        {
            // konsistent mit negativen Größen
            return !(this.Right <= other.Left ||
                     this.Left >= other.Right ||
                     this.Bottom <= other.Top ||
                     this.Top >= other.Bottom);
        }
        
        /// <summary>
        /// Returns the overlapping area of two boxes, or an empty box if none.
        /// </summary>
        public Box Intersection(Box other)
        {
            int left = Math.Max(this.Left, other.Left);
            int top = Math.Max(this.Top, other.Top);
            int right = Math.Min(this.Right, other.Right);
            int bottom = Math.Min(this.Bottom, other.Bottom);

            if (right <= left || bottom <= top) return Box.Empty;
            return new Box(left, top, right - left, bottom - top);
        }

        public override bool Equals(object? obj)
        {
            if (obj is not Box o) return false;
            var a = Normalize(this);
            var b = Normalize(o);
            return a.X == b.X && a.Y == b.Y && a.Width == b.Width && a.Height == b.Height;
        }

        public override int GetHashCode()
        {
            var n = Normalize(this);
            return HashCode.Combine(n.X, n.Y, n.Width, n.Height);
        }

        public override string ToString()
        {
            return "Box: X " + X + " / Y " + Y + " / Width " + Width + " / Height " + Height + " ";
        }



        public static Box Unit
        {
            get { return new Box(0, 0, 1, 1); }
        }

        public static Box Empty
        {
            get { return new Box(0, 0, 0, 0); }
        }

        public static Box Normalize(Box box)
        {
            int top = box.Y;
            int left = box.X;
            int width = box.Width;
            int height = box.Height;

            if (width < 0) left += width;
            if (height < 0) top += height;

            return new Box(left, top, Math.Abs(width), Math.Abs(height));
        }

        public static Box Clamp(Box area, Box part)
        {
            // auf Bereichskanten klemmen – inkl. Offsets
            int x = Math.Clamp(part.X, area.Left, area.Right);
            int y = Math.Clamp(part.Y, area.Top, area.Bottom);

            // verfügbare Breite/Höhe ab Startpunkt
            int maxW = Math.Max(0, area.Right - x);
            int maxH = Math.Max(0, area.Bottom - y);

            int w = Math.Clamp(part.Width, 0, maxW);
            int h = Math.Clamp(part.Height, 0, maxH);

            return new Box(x, y, w, h);
        }


        public static bool operator ==(Box a, Box b)
        {
            Box A = Normalize(a);
            Box B = Normalize(b);
            return A.X == B.X && A.Y == B.Y && A.Width == B.Width && A.Height == B.Height;
        }

        public static bool operator !=(Box a, Box b)
        {
            Box A = Normalize(a);
            Box B = Normalize(b);
            return A.X != B.X || A.Y != B.Y || A.Width != B.Width || A.Height != B.Height;
        }

        public static explicit operator Box(System.Drawing.Rectangle r)
        {
            return new(r.X, r.Y, r.Width, r.Height);
        }

        public static explicit operator Box(SixLabors.ImageSharp.Rectangle r)
        {
            return new(r.X, r.Y, r.Width, r.Height);
        }

        public static explicit operator System.Drawing.Rectangle(Box r)
        {
            return new(r.X, r.Y, r.Width, r.Height);
        }

        public static explicit operator SixLabors.ImageSharp.Rectangle(Box r)
        {
            return new(r.X, r.Y, r.Width, r.Height);
        }


    }
}