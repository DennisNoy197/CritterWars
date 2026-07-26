using System;
using System.Text.Json.Serialization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace CritterWars.Tools
{

    public static partial class Math
    {
        public const double EPS6 = 1e-6;
        public const double EPS9 = 1e-9;
        public const double EPS12 = 1e-12;
        public const double EPS15 = 1e-15;

        public const double PI = 3.1415926535897932384626433832795;
        public const double TwoPI = 6.283185307179586476925286766559;
        public const double Deg2Rad = 0.01745329251994329576923690768489;
        public const double Rad2Deg = 57.295779513082320876798154814105;


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Abs(int x)
        {
            if (x < 0) return -x;
            return x;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Abs(double x)
        {
            if (x < 0) return -x;
            return x;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Abs(float x)
        {
            if (x < 0) return -x;
            return x;
        }



        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Clamp(int x, int min, int max)
        {
            return x < min ? min : (x > max ? max : x);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Clamp(double x, double min, double max)
        {
            return x < min ? min : (x > max ? max : x);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Clamp(float x, float min, float max)
        {
            return x < min ? min : (x > max ? max : x);
        }




        /// <summary>(b - a) · (d - c)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Dot(int x1, int y1, int x2, int y2)
        {
            return (double)x1 * x2 + (double)y1 * y2;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Dot(double x1, double y1, double x2, double y2)
        {
            return x1 * x2 + y1 * y2;
        }



        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetExponent10(double value)
        {
            if (value == 0)
                return 0;

            return (int)System.Math.Round(System.Math.Log10(System.Math.Abs(value)) / 3.0) * 3;
        }


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Hypothenuse(int a, int b)
        {
            return (int)System.Math.Sqrt((double)a * a + (double)b * b);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Hypothenuse(double a, double b)
        {
            return System.Math.Sqrt(a * a + b * b);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Hypothenuse(float a, float b)
        {
            return (float)System.Math.Sqrt(a * a + b * b);
        }


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int DistanceSquare(int a, int b)
        {
            return a * a + b * b;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double DistanceSquare (double a, double b)
        {
            return a * a + b * b;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float DistanceSquare (float a, float b)
        {
            return a * a + b * b;
        }



        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsZero(double x)
        {
            return Abs(x) <= EPS9;
        }




        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Kat(int c, int a)
        {
            return System.Math.Sqrt((double)c * c - (double)a * a);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Kat(double c, double a)
        {
            return System.Math.Sqrt(c * c - a * a);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Kat(float c, float a)
        {
            return (float)System.Math.Sqrt(c * c - a * a);
        }




        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Max(int a, int b)
        {
            if (a > b) return a;
            return b;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Max(int a, int b, int c)
        {
            int x;

            if (a > b) x = a;
            else x = b;

            if (x > c) return x;
            return c;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Max(int a, int b, int c, int d)
        {
            int x;
            int y;

            if (a > b) x = a;
            else x = b;

            if (c > d) y = c;
            else y = d;

            if (x > y) return x;
            return y;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Max(double a, double b)
        {
            if (a > b) return a;
            return b;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Max(double a, double b, double c)
        {
            double x;

            if (a > b) x = a;
            else x = b;

            if (x > c) return x;
            return c;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Max(double a, double b, double c, double d)
        {
            double x;
            double y;

            if (a > b) x = a;
            else x = b;

            if (c > d) y = c;
            else y = d;

            if (x > y) return x;
            return y;
        }


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Max(float a, float b)
        {
            if (a > b) return a;
            return b;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Max(float a, float b, float c)
        {
            float x;

            if (a > b) x = a;
            else x = b;

            if (x > c) return x;
            return c;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Max(float a, float b, float c, float d)
        {
            float x;
            float y;

            if (a > b) x = a;
            else x = b;

            if (c > d) y = c;
            else y = d;

            if (x > y) return x;
            return y;
        }




        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Mean(double a, double b)
        {
            return (a + b) / 2;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Mean(double a, double b, double c)
        {
            return (a + b + c) / 3;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Mean(double a, double b, double c, double d)
        {
            return (a + b + c + d) / 4;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Mean(int a, int b)
        {
            return (a + b) / 2;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Mean(int a, int b, int c)
        {
            return (a + b + c) / 3;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Mean(int a, int b, int c, int d)
        {
            return (a + b + c + d) / 4;
        }


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Mean(float a, float b)
        {
            return (a + b) / 2;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Mean(float a, float b, float c)
        {
            return (a + b + c) / 3;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Mean(float a, float b, float c, float d)
        {
            return (a + b + c + d) / 4;
        }

        
        
        
        public enum MetricFactor
        {
            y = -24, z = -21, a = -18, f = -15, p = -12, n = -9, µ = -6, m = -3, c = -2, d = -1,
            None = 0,
            da = 1, h = 2, k = 3, M = 6, G = 9, T = 12, P = 15, E = 18, Z = 21
        }


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Min(int a, int b)
        {
            if (a < b) return a;
            return b;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Min(int a, int b, int c)
        {
            int x;

            if (a < b) x = a;
            else x = b;

            if (x < c) return x;
            return c;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Min(int a, int b, int c, int d)
        {
            int x;
            int y;

            if (a < b) x = a;
            else x = b;

            if (c < d) y = c;
            else y = d;

            if (x < y) return x;
            return y;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Min(double a, double b)
        {
            if (a < b) return a;
            return b;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Min(double a, double b, double c)
        {
            double x;

            if (a < b) x = a;
            else x = b;

            if (x < c) return x;
            return c;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Min(double a, double b, double c, double d)
        {
            double x;
            double y;

            if (a < b) x = a;
            else x = b;

            if (c < d) y = c;
            else y = d;

            if (x < y) return x;
            return y;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Min(float a, float b)
        {
            if (a < b) return a;
            return b;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Min(float a, float b, float c)
        {
            float x;

            if (a < b) x = a;
            else x = b;

            if (x < c) return x;
            return c;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Min(float a, float b, float c, float d)
        {
            float x;
            float y;

            if (a < b) x = a;
            else x = b;

            if (c < d) y = c;
            else y = d;

            if (x < y) return x;
            return y;
        }






        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool NearlyEqual(double a, double b)
        {
            return Abs(a - b) <= EPS9 * Max(1.0, Abs(a), Abs(b));
        }

        private static long LongRound(double value)
        {
           if (value >= 0)
            {
                long i = (long)value;
                return (value - i) < 0.5 ? i : i + 1;
            }
            else
            {
                long i = (long)value;
                return (value - i) <= -0.5 ? i - 1 : i;
            }            
        }

        public static int Round(double value)
        {
            return (int)LongRound(value);
        }

        /// <summary>
        /// Rounds a value to the nearest multiple of a given step.
        /// </summary>
        public static double Round(double value, double step)
        {
            if (step == 0) return LongRound(value);
            return LongRound(value / step) * step;
        }

        public static double Round(double value, int digits)
        {
            if (digits == 0) return LongRound(value);
            double factor = System.Math.Pow(10, digits);
            return LongRound(value * factor) / factor;
        }

        /// <summary>
        /// Returns the largest integer less than or equal to <paramref name="value"/>.
        /// Fully self-contained, without System.Math.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Floor(double value)
        {
            long i = (long)value;
            // Wenn value negativ und nicht ganzzahlig ist → eine Stufe kleiner
            return (value < 0 && value != i) ? i - 1 : i;
        }

        /// <summary>
        /// Returns the smallest integer greater than or equal to <paramref name="value"/>.
        /// Fully self-contained, without System.Math.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Ceiling(double value)
        {
            long i = (long)value;
            // Wenn value positiv und nicht ganzzahlig ist → eine Stufe größer
            return (value > 0 && value != i) ? i + 1 : i;
        }
        
        /// <summary>
        /// Removes the fractional part of a number, moving towards zero.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Truncate(double value)
        {
            return (long)value;
        }


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double SqRt(int x)
        {
            return System.Math.Sqrt(x);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double SqRt(double x)
        {
            return System.Math.Sqrt(x);
        }




        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long Square(int x)
        {
            return (long)x * x;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Square(double x)
        {
            return (double)x * x;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Square(float x)
        {
            return (double)x * x;
        }
    }
}