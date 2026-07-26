

namespace CritterWars.Tools
{
    public class Polygon
    {
        public Polygon(Point[] Shape)
        {
            points = new Point[Shape.Length];
            double x = 0;
            double y = 0;

            foreach (Point p in Shape)
            {
                x += p.X;
                y += p.Y;
            }
            position = new Point((int)(x / Shape.Length), (int)(y / Shape.Length));

            shell = new Vector[Shape.Length];
            for (int i = 0; i < Shape.Length; i++)
            {
                shell[i] = new Vector(Shape[i].X - position.X, Shape[i].Y - position.Y);
            }
        }


        Point[] points;
        Vector[] shell;
        Point position;


        public Point[] Points
        {
            get
            {
                for (int i = 0; i < shell.Length; i++)
                {
                    points[i] = new Point((int)shell[i].X, (int)shell[i].Y);
                }

                return points;
            }
        }

        public void Move(Point Direction)
        {
            position.X += Direction.X;
            position.Y += Direction.Y;

            for (int i = 0; i < shell.Length; i++)
            {
                shell[i] = new Vector(shell[i].X + Direction.X, shell[i].Y + Direction.Y);
            }
        }

        public void Reposition(Point Position)
        {
            Point diff = new Point(Position.X - position.X, Position.Y - position.Y);

            for (int i = 0; i < shell.Length; i++)
            {
                shell[i] = new Vector(shell[i].X + diff.X, shell[i].Y + diff.Y);
            }

            position = Position;
        }

        public void Rotate(Angle Angle)
        {
            Angle angle = new();
            double length = 0f;

            for (int i = 0; i < shell.Length; i++)
            {
                angle = new Angle(Angle.Normalize(shell[i].Alpha.Degree + Angle.Degree));
                length = shell[i].Length;
                shell[i] = new Vector(angle, length);
            }
        }


    }
}