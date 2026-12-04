using CritterWars.World;
using System;
using System.Collections.Generic;
using CritterWars.Tools;


namespace CritterWars.Models
{
    public sealed class Arena(int columns, int rows, float tileSize) : ArenaFloor(columns, rows, tileSize)
    {
        public Dot WorldToTile(float worldX, float worldY)
        {
            return new((int)MathF.Floor(worldX / TileSize), (int)MathF.Floor(worldY / TileSize));
        }
    
        public Rectangle GetTileBounds(int column, int row)
        {
            EnsureValidTile(column, row);
            Point topLeft = new(column * TileSize, row * TileSize);

            return new Rectangle(topLeft, new(TileSize, TileSize));
        }

        public List<Obstacle> CreateObstacles()
        {
            List<Obstacle> obstacles = [];
            for (int row = 0; row < Rows; row++)
                for (int column = 0; column < Columns; column++)
                    if (this[column, row] == TileType.Wall) obstacles.Add(new Obstacle(new Point(column * TileSize, row * TileSize), TileSize));
            return obstacles;
        }

        public static Arena CreateTestArena()
        {
            const int columns = 20;
            const int rows = 12;
            const float tileSize = 32f;

            var arena = new Arena(columns, rows, tileSize);

            for (int x = 0; x < columns; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    bool isBorder =
                        x == 0 ||
                        y == 0 ||
                        x == columns - 1 ||
                        y == rows - 1;

                    arena[x, y] = isBorder
                        ? TileType.Wall
                        : TileType.Floor;
                }
            }

            arena[7, 4] = TileType.Wall;
            arena[7, 5] = TileType.Wall;
            arena[8, 4] = TileType.Wall;
            arena[8, 5] = TileType.Wall;

            return arena;
        }
    }

}
