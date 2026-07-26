namespace CritterWars.Tools
{
    public class Line
    {
        public Line(Point a, Point b)
        {
            Alpha = new()
            {
                Radiant = GetAngle(a, b)
            };
            _a = a;
            _b = b;

        }

        public Line(Point a, Angle alpha)
        {
            Alpha = alpha;
            _a = a;
            _b = GetSecond(1.0);
        }

        private Point _a;
        private Point _b;


        public Point A => _a;
        public Point B => _b;

        public Angle Alpha
        {
            get;
        }



        public bool Intersects(Segment Other)
        {
            bool change = false;

            double x12 = A.X - B.X;
            double x13;
            double x34;

            double y12 = A.Y - B.Y;
            double y13;
            double y34;

            if (A.Y >= B.Y) change |= Other.A.X > Other.B.X;
            else change |= Other.A.X < Other.B.X;

            if (A.X <= B.X) change |= Other.A.Y > Other.B.Y;
            else change |= Other.A.Y < Other.B.Y;

            if (change)
            {
                x13 = A.X - Other.B.X;
                x34 = Other.B.X - Other.A.X;
                y13 = A.Y - Other.B.Y;
                y34 = Other.B.Y - Other.A.Y;
            }
            else
            {
                x13 = A.X - Other.A.X;
                x34 = Other.A.X - Other.B.X;
                y13 = A.Y - Other.A.Y;
                y34 = Other.A.Y - Other.B.Y;
            }

            double divisor = x12 * y34 - y12 * x34;
            if (divisor * 1000000 < 1) return false;

            double t = (x13 * y34 - y13 * x34) / divisor;
            double u = -((x12 * y13 - y12 * x13) / divisor);

            if (0 <= u && u <= 1 && 0 <= t) return true;

            return false;
        }

        public bool Intersects(Segment Other, out Segment? Result)
        {
            Result = null;
            bool change = false;

            double x12 = A.X - B.X;
            double x13;
            double x34;

            double y12 = A.Y - B.Y;
            double y13;
            double y34;

            if (A.Y >= B.Y) change |= Other.A.X > Other.B.X;
            else change |= Other.A.X < Other.B.X;

            if (A.X <= B.X) change |= Other.A.Y > Other.B.Y;
            else change |= Other.A.Y < Other.B.Y;

            if (change)
            {
                x13 = A.X - Other.B.X;
                x34 = Other.B.X - Other.A.X;
                y13 = A.Y - Other.B.Y;
                y34 = Other.B.Y - Other.A.Y;
            }
            else
            {
                x13 = A.X - Other.A.X;
                x34 = Other.A.X - Other.B.X;
                y13 = A.Y - Other.A.Y;
                y34 = Other.A.Y - Other.B.Y;
            }

            double divisor = x12 * y34 - y12 * x34;
            if (divisor * 1000000 < 1) return false;

            double t = (x13 * y34 - y13 * x34) / divisor;
            double u = -((x12 * y13 - y12 * x13) / divisor);

            if (0 <= u && u <= 1 && 0 <= t)
            {
                Result = new Segment(A, new Point((int)(A.X + t * (B.X - A.X)), (int)(A.Y + t * (B.Y - A.Y))));
                return true;
            }
            else return false;

        }


        private Point GetSecond(double distance)
        {
            double dx = System.Math.Cos(Alpha.Radiant) * distance;
            double dy = System.Math.Sin(Alpha.Radiant) * distance;

            return new Point(A.X + dx, A.Y + dy);
        }

        private static double GetAngle(Point A, Point B)
        {
            double dx = B.X - A.X;
            double dy = B.Y - A.Y;

            return System.Math.Atan2(dy, dx); // Radiant
        }
    }
}


