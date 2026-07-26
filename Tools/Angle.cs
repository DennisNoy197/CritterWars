using System;


namespace CritterWars.Tools
{
    /// <summary>
    /// Präzise Winkelklasse (double) für Simulation, Physik, Geometrie.
    /// Verwendet System.Math für maximale Genauigkeit.
    /// </summary>
    public class Angle : IAngle
    {
        public Angle()
        {
            _rad = 0.0;
        }  
        
        public Angle(double degree)
        {
            _rad = degree * Math.Deg2Rad;
        }

        public Angle(double value, bool radians) 
        {
            _rad = value;
            if(radians) _rad *= Math.Deg2Rad; 
        }


        private double _rad;


        public double Degree
        {
            get { return _rad * Math.Rad2Deg; }
            set { _rad = value * Math.Deg2Rad; }
        }

        public double Radiant
        {
            get { return _rad; }
            set { _rad = value; }
        }

        public double Sine
        {
            get { return System.Math.Sin(_rad); }
        }

        public double Cosine
        {
            get { return System.Math.Cos(_rad); }
        }
        
        public double Tangens
        {
            get { return System.Math.Tan(_rad); }
        }

        public void Normalize()
        {
            _rad %= Math.TwoPI;
            if (_rad < 0) _rad += Math.TwoPI;
        }

        public override bool Equals(object? obj)
        {
            return obj is Angle other && _rad.Equals(other._rad);
        }
        
        public override int GetHashCode()
        {
            return _rad.GetHashCode();
        }

        public override string ToString()
        {
            return $"{Degree:F3}°";
        }
        
        
        public static Angle FromDegrees(double degree)
        {
            return new Angle(degree);
        }
         
        public static Angle FromRadians(double rad) 
        {
            return new Angle(rad, true);
        }


        // Operatoren
        public static Angle operator +(Angle a, Angle b) 
        {
            return FromRadians(a._rad + b._rad);
        }

        public static Angle operator -(Angle a, Angle b)
        {
            return FromRadians(a._rad - b._rad);
        }
 
        public static Angle operator -(Angle a) 
        {
            return FromRadians(a._rad + Math.PI); 
        }

        public static Angle operator *(Angle a, double k)
        {
            return FromRadians(a._rad * k);
        }

        public static Angle operator /(Angle a, double k)
        {
            return FromRadians(a._rad / k);
        }

        public static bool operator <(Angle a, Angle b) 
        {
            return a._rad < b._rad; 
        }

        public static bool operator >(Angle a, Angle b)
        {
            return a._rad > b._rad;
        }

        public static bool operator ==(Angle a, Angle b)
        {
            return a._rad == b._rad;
        }
 
        public static bool operator !=(Angle a, Angle b) 
        {
            return a._rad != b._rad; 
        }


        public static double Normalize(double radians)
        {
            radians %= Math.TwoPI;
            return radians < 0 ? radians + Math.TwoPI : radians;
        }

        public static double Rad(double degree)
        {
            return degree * Math.Deg2Rad;
        }
        
        public static double Deg(double radian) 
        {
            return radian * Math.Rad2Deg;
        }
    }



    /// <summary>
    /// Schnelle Winkelklasse (float) für Grafik, Darstellung, Echtzeitsysteme.
    /// Verwendet Lookup-Tabellen für Sinus, Cosinus, Tangens.
    /// </summary>
    public class FastAngle : IAngle
    {        
       private FastAngle()
        {
            for (int i = 0; i <= TableSize; i++)
            {
                float a = i * Step;
                sinTable[i] = (float)System.Math.Sin(a);
                cosTable[i] = (float)System.Math.Cos(a);
                tanTable[i] = (float)System.Math.Tan(a);
            }
        }

        public FastAngle(float degree)
        {
            _rad = degree * (float)Math.Deg2Rad;
        }

        public FastAngle(float value, bool radians)
        {
            _rad = radians ? value : value * (float)Math.Deg2Rad;
        }


        private const int TableSize = 30000;
        private const float Step = (float)(Math.PI / 4 / TableSize);
        private static readonly float[] sinTable = new float[TableSize + 1];
        private static readonly float[] cosTable = new float[TableSize + 1];
        private static readonly float[] tanTable = new float[TableSize + 1];
        private static readonly Lazy<FastAngle> _lazy = new(() => new FastAngle());
        private readonly float _rad;

        
        public static FastAngle Instance
        { 
            get { return _lazy.Value; } 
        }

        
        public float Degree
        {
            get { return _rad * (float)Math.Rad2Deg; }
        }

        public float Radiant
        { 
            get { return _rad; } 
        }

        public float Sine
        {
            get { return Sin(_rad); }
        }

        public float Cosine
        { 
            get { return Cos(_rad); } 
        }

        public float Tangens
        { 
            get { return Tan(_rad); } 
        }


        public override bool Equals(object? obj)
        {
            return obj is FastAngle other && _rad.Equals(other._rad);
        }
        
        public override int GetHashCode()
        {
            return _rad.GetHashCode();
        }

        public override string ToString() 
        {
            return $"{Degree:F3}° (fast)";
        }


        


        public static FastAngle FromDegrees(float degree) => new(degree);
        
        public static FastAngle FromRadians(float rad) => new(rad, true);

        public static float Sin(float radians)
        {
            radians = Normalize(radians);

            bool neg = false;
            if (radians > Math.PI)
            {
                radians -= (float)Math.PI;
                neg = true;
            }

            if (radians > Math.PI / 2)
                radians = (float)Math.PI - radians;

            bool flip = false;
            if (radians > Math.PI / 4)
            {
                radians = (float)(Math.PI / 2 - radians);
                flip = true;
            }

            int i = Index(radians);
            float val = flip ? cosTable[i] : sinTable[i];
            return neg ? -val : val;
        }

        public static float Cos(float radians)
        {
            return Sin((float)(Math.PI / 2 - radians));
        }

        public static float Tan(float radians)
        {
            float s = Sin(radians);
            float c = Cos(radians);
            return s / c;
        }

           // Operatoren
        public static FastAngle operator +(FastAngle a, FastAngle b) 
        {
            return FromRadians(a._rad + b._rad);
        }

        public static FastAngle operator -(FastAngle a, FastAngle b)
        {
            return FromRadians(a._rad - b._rad);
        }
 
        public static FastAngle operator -(FastAngle a) 
        {
            return FromRadians(a._rad + (float)Math.PI); 
        }

        public static FastAngle operator *(FastAngle a, double k)
        {
            return FromRadians(a._rad * (float)k);
        }

        public static FastAngle operator /(FastAngle a, double k)
        {
            return FromRadians(a._rad / (float)k);
        }

        public static bool operator <(FastAngle a, FastAngle b) 
        {
            return a._rad < b._rad; 
        }

        public static bool operator >(FastAngle a, FastAngle b)
        {
            return a._rad > b._rad;
        }

        public static bool operator ==(FastAngle a, FastAngle b)
        {
            return a._rad == b._rad;
        }
 
        public static bool operator !=(FastAngle a, FastAngle b) 
        {
            return a._rad != b._rad; 
        }


        private static float Normalize(float radians)
        {
            radians %= (float)Math.TwoPI;
            if (radians < 0) radians += (float)Math.TwoPI;
            return radians;
        }

        private static int Index(float radians)
        {
            int idx = (int)(radians / Step);
            if (idx < 0) idx = 0;
            if (idx > TableSize) idx = TableSize;
            return idx;
        }
    
    }

    public interface IAngle
    {      
        public double Degree
        {
            get { return 0; }
            set { }
        }

        public double Radiant
        {
            get { return 0; }
            set { }
        }

        public double Sine
        {
            get { return 0; }
        }

        public double Cosine
        {
            get { return 0; }
        }
        
        public double Tangens
        {
            get { return 0; }
        }

        public void Normalize()
        {
        }

        public bool Equals(object? obj)
        {
            return false;
        }
        
        public  int GetHashCode()
        {
            return 0;
        }

        public string ToString()
        {
            return "";
        }
        
    }
}
