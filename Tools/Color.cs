using System;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp;

namespace CritterWars.Tools
{
    /// <summary>
    /// Represents a color value with red, green, blue, and alpha components (0–255 each).
    /// Compatible with System.Drawing.Color and SixLabors.ImageSharp.Color.
    /// </summary>
    public class Color
    {
        // --------------------------------------------------------------------
        // Constructors
        // --------------------------------------------------------------------

        public Color(byte r, byte g, byte b, byte a = 255)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public Color(uint argb)
        {
            A = (byte)((argb >> 24) & 0xFF);
            R = (byte)((argb >> 16) & 0xFF);
            G = (byte)((argb >> 8) & 0xFF);
            B = (byte)(argb & 0xFF);
        }

        public Color(object? value)
        {
            if (value is Color c)
            {
                R = c.R; G = c.G; B = c.B; A = c.A;
            }
            else if (value is uint u)
            {
                A = (byte)((u >> 24) & 0xFF);
                R = (byte)((u >> 16) & 0xFF);
                G = (byte)((u >> 8) & 0xFF);
                B = (byte)(u & 0xFF);
            }
            else if (value is string s)
            {
                uint parsed = ParseHex(s);
                A = (byte)((parsed >> 24) & 0xFF);
                R = (byte)((parsed >> 16) & 0xFF);
                G = (byte)((parsed >> 8) & 0xFF);
                B = (byte)(parsed & 0xFF);
            }
            else
            {
                R = G = B = 0;
                A = 255;
            }
        }

        public Color(object? value, Color standard)
        {
            if (value is Color c)
            {
                R = c.R; G = c.G; B = c.B; A = c.A;
            }
            else if (value is uint u)
            {
                A = (byte)((u >> 24) & 0xFF);
                R = (byte)((u >> 16) & 0xFF);
                G = (byte)((u >> 8) & 0xFF);
                B = (byte)(u & 0xFF);
            }
            else if (value is string s)
            {
                uint parsed = ParseHex(s);
                A = (byte)((parsed >> 24) & 0xFF);
                R = (byte)((parsed >> 16) & 0xFF);
                G = (byte)((parsed >> 8) & 0xFF);
                B = (byte)(parsed & 0xFF);
            }
            else
            {
                R = standard.R; G = standard.G; B = standard.B; A = standard.A;
            }
        }
        // --------------------------------------------------------------------
        // Properties
        // --------------------------------------------------------------------

        public byte R
        {
            get; private set;
        }

        public byte G
        {
            get;
            private set;
        }

        public byte B
        {
            get;
            private set;
        }

        public byte A
        {
            get;
            private set;
        }

        public SixLabors.ImageSharp.Color SixLabors
        {
            get{ return new SixLabors.ImageSharp.PixelFormats.Rgba32(R, G, B, A); }
        }


        /// <summary>32-bit packed ARGB value (A in highest byte).</summary>
        public uint Value
        {
            get { return ((uint)A << 24) | ((uint)R << 16) | ((uint)G << 8) | B; }
        }


        // --------------------------------------------------------------------
        // Methods
        // --------------------------------------------------------------------

        public override string ToString()
        {
            return $"#{A:X2}{R:X2}{G:X2}{B:X2}";
        }

        public static uint ParseHex(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
                return 0xFF000000; // Default black

            hex = hex.Trim().TrimStart('#');

            if (uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out uint val))
            {
                if (hex.Length == 6)
                    val |= 0xFF000000; // add alpha if missing
                return val;
            }

            return 0xFF000000;
        }

        public static double Luma(Rgba32 c)
        {
            var (r, g, b) = ToLinear(c);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }

        public static (double r, double g, double b) ToLinear(Rgba32 c)
        {
            double r = Linearize(c.R);
            double g = Linearize(c.G);
            double b = Linearize(c.B);
            return (r, g, b);
        }

        public static double DeltaLinear(Rgba32 a, Rgba32 b)
        {
            var (ar, ag, ab) = ToLinear(a);
            var (br, bg, bb) = ToLinear(b);
            var dr = ar - br;
            var dg = ag - bg;
            var db = ab - bb;
            var d = Math.SqRt(dr * dr + dg * dg + db * db);
            return Math.Clamp(d / Math.SqRt(3.0), 0, 1);
        }

        private static double Linearize(byte v)
        {
            double s = v / 255.0;
            return s <= 0.04045 ? s / 12.92 : System.Math.Pow((s + 0.055) / 1.055, 2.4);
        }


        // --------------------------------------------------------------------
        // Cast Operators
        // --------------------------------------------------------------------

        public static implicit operator System.Drawing.Color(Color c)
        {
            return System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);
        }

        public static implicit operator Color(System.Drawing.Color c)
        {
            return new Color(c.R, c.G, c.B, c.A);
        }

#if HAS_SIXLABORS
        public static implicit operator SixLabors.ImageSharp.Color(Color c)
        {
            return new SixLabors.ImageSharp.Color(new SixLabors.ImageSharp.PixelFormats.Rgba32(c.R, c.G, c.B, c.A));
        }

        public static implicit operator Color(SixLabors.ImageSharp.Color c)
        {
            var rgba = c.ToPixel<SixLabors.ImageSharp.PixelFormats.Rgba32>();
            return new Color(rgba.R, rgba.G, rgba.B, rgba.A);
        }
#endif



        public static Color Red
        {
            get { return new Color(255, 0, 0); }
        }

        public static Color Green
        {
            get { return new Color(0, 255, 0); }
        }

        public static Color Blue
        {
            get { return new Color(0, 0, 255); }
        }

        public static Color Black
        {
            get { return new Color(0, 0, 0); }
        }

        public static Color White
        {
            get { return new Color(255, 255, 255); }
        }

    }
}