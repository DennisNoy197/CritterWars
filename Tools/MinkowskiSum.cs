using System.Collections.Generic;

namespace CritterWars.Tools
{
    public class MinkowskiSum
	{	
		public MinkowskiSum(Point[] ShapeA, Point[] ShapeB)
		{		
			shape = [];
			dots = [];
			center = new();
			sectors = [];

			int count = ShapeA.Length * ShapeB.Length;
			Point[] Dots = new Point[count];
			
			int i = 0;
			foreach (Point a in ShapeA) 
			{
				foreach (Point b in ShapeB) 
				{
					Dots[i] = new Point(a.X - b.X, a.Y - b.Y);
					i++;
				}				
			}
			
			Cloud(Dots);
			Sectors();
			Shell();
		}		
		
		
		Vector[] dots;
		Point center;
		int sectorCounth;
		float sectorWidth;
		List<List<Vector>> sectors;
		List<Vector> shape;

		
		

		
		
		private void Cloud(Point[] Dots)
		{
			double cX = 0; 
			double cY = 0;
			dots = new Vector[Dots.Length];
			
			foreach (Point d in Dots) 
			{
				cX += d.X;
				cY += d.Y;				
			}
			
			center = new Point( cX / dots.Length, cY / dots.Length);
			
			for (int i = 0; i < Dots.Length; i++)
			{
				dots[i] = new Vector(Dots[i].X - center.X, Dots[i].Y - center.Y);
			}		
		}
		
		private void Sectors()
		{
			sectorCounth = dots.Length / 2;
			sectorWidth = 380 / sectorCounth;
			
			sectors = new List<List<Vector>>(sectorCounth);	
			for (int i = 0; i < sectorCounth; i++) sectors.Add(new List<Vector>());
			
			int sectorIndex;			
			foreach (Vector d in dots)
			{
				sectorIndex = (int)(Angle.Normalize(d.Alpha.Degree) / sectorWidth);
				sectors[sectorIndex].Add(d);				
			}			
		}
		
		private void Shell()
		{
			Vector smallest = new(1.0E-44f, 1.0E-44f);		
			Vector biggest;
			shape = [];
			bool found;
			
			foreach (List<Vector> sector in sectors)
			{
				found = sector.Count > 0;
				biggest = smallest;
				foreach (Vector dot in sector) 
				{
					if (biggest.Length < dot.Length ) biggest = dot;
				}
				if (found) shape.Add(new Vector(biggest.X, biggest.Y));
			}
		}
	}
}