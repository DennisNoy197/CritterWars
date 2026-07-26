using System;
using System.Text.Json;
using System.Text.Json.Serialization;


namespace CritterWars.Tools
{
    public class Size
    {
        [JsonConstructor]
        public Size(double width, double height)
        {
            Width = width;
            Height = height;
        }


        public double Width
        {
            get; set;
        }

        public double Height
        {
            get; set;
        }

        public double Diameter
        {
            get { return Math.Hypothenuse(Width, Height); }
        }

        public bool IsEmpty
        {
            get { return Width == 0 || Height == 0; }
        }

        public override bool Equals(object? other)
        {
            if (other is null || other.GetType() != typeof(Size)) return false;
            Size o = (Size)other;
            return Width == o.Width && Height == o.Height;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Width, Height);
        }

        public override string ToString()
        {
            return "Size: Width " + Width + " / Width " + Width + " ";
        }

        public SixLabors.ImageSharp.Size SixLabors()
        {
            return new SixLabors.ImageSharp.Size((int)Width, (int)Height);
        }

        public System.Drawing.Size SystemDrawing()
        {
            return new System.Drawing.Size((int)Width, (int)Height);
        }



        // Expliziter Cast von System.Drawing.Size
        public static explicit operator Size(System.Drawing.Size r)
        {
            return new Size(r.Width, r.Height);
        }

        // Impliziter Cast von SixLabors.ImageSharp.Size
        public static implicit operator Size(SixLabors.ImageSharp.Size r)
        {
            return new Size(r.Width, r.Height);
        }

        public static bool operator ==(Size A, Size B)
        {
            return A.Width == B.Width && A.Height == B.Height;
        }

        public static bool operator !=(Size A, Size B)
        {
            return A.Width != B.Width || A.Height != B.Height;
        }

    }
}