using System;
using System.Text.Json.Serialization;



namespace CritterWars.Tools
{

    /// <summary>
    /// Represents the width and height of a Box.
    /// </summary>
    public class BoxSize
    {
        [JsonConstructor]
        public BoxSize(int width, int height)
        {
            Width = width;
            Height = height;
        }


        public int Width
        {
            get; set;
        }

        public int Height
        {
            get; set;
        }

        public double Diameter
        {
            get { return System.Math.Sqrt(Width * Width + Height * Height); }
        }

        public bool IsEmpty
        {
            get { return Width == 0 || Height == 0; }
        }

        public override bool Equals(object? other)
        {
            if (other is null || other.GetType() != typeof(BoxSize)) return false;
            BoxSize o = (BoxSize)other;
            return Width == o.Width && Height == o.Height;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Width, Height);
        }

        public override string ToString()
        {
            return "Size: Width " + Width + " / Height " + Height + " ";
        }

        public SixLabors.ImageSharp.Size SixLabors()
        {
            return new SixLabors.ImageSharp.Size(Width, Height);
        }

        public System.Drawing.Size SystemDrawing()
        {
            return new System.Drawing.Size(Width, Height);
        }

        public static explicit operator BoxSize(System.Drawing.Size s)
        {
            return new(s.Width, s.Height);
        }

        public static explicit operator BoxSize(SixLabors.ImageSharp.Size s)
        {
            return new(s.Width, s.Height);
        }

        public static explicit operator System.Drawing.Size(BoxSize s)
        {
            return new(s.Width, s.Height);
        }

        public static explicit operator SixLabors.ImageSharp.Size(BoxSize s)
        {
            return new(s.Width, s.Height);
        }


        public static bool operator ==(BoxSize A, BoxSize B)
        {
            return A.Width == B.Width && A.Height == B.Height;
        }

        public static bool operator !=(BoxSize A, BoxSize B)
        {
            return A.Width != B.Width || A.Height != B.Height;
        }

    }
}