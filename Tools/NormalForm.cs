using System;


namespace CritterWars.Tools
{
    public struct NormalForm
    {
        public NormalForm(double Slope, double Offset)
        {
            slope = Slope;
            offset = Offset;
        }


        double slope;
        double offset;


        public double Slope
        {
            get { return slope; }
            set { slope = value; }
        }

        public double Offset
        {
            get { return offset; }
            set { offset = value; }
        }
    } 
}
