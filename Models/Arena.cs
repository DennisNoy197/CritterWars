using System;
using System.Collections.Generic;
using CritterWars.Tools;


namespace CritterWars.Models
{
    public sealed class Arena
    {
        private readonly TileType[,] _tiles;

        public Arena(int columns, int rows, float tileSize)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tileSize);

            Columns = columns;
            Rows = rows;
            TileSize = tileSize;

            _tiles = new TileType[columns, rows];
        }

        public int Columns { get; }
        public int Rows { get; }
        public float TileSize { get; }
        public float WorldWidth => Columns * TileSize;
        public float WorldHeight => Rows * TileSize;



        public TileType this[int column, int row]
        {
            get
            {
                EnsureValidTile(column, row);
                return _tiles[column, row];
            }
            set
            {
                EnsureValidTile(column, row);
                _tiles[column, row] = value;
            }
        }

        public bool IsInside(int column, int row)
        {
            return column >= 0 &&
                row >= 0 &&
                column < Columns &&
                row < Rows;
        }

        public bool IsWalkable(int column, int row)
        {
            if (!IsInside(column, row))
                return false;

            return _tiles[column, row] == TileType.Floor;
        }

        private void EnsureValidTile(int column, int row)
        {
            if (!IsInside(column, row))
            {
                throw new ArgumentOutOfRangeException(nameof(column), $"Tile ({column}, {row}) liegt außerhalb der Arena.");
            }
        }
    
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
                    if (_tiles[column, row] == TileType.Wall) obstacles.Add(new Obstacle(new Point(column * TileSize, row * TileSize), TileSize));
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

    public enum TileType
    {
        Floor,
        Wall,
        Water,
        Mud,
        Grass,
        Ice,
        Lava
    }    
}