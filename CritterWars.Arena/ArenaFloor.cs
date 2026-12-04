namespace CritterWars.World
{
    public class ArenaFloor
    {
        private readonly TileType[,] _tiles;

        public ArenaFloor(int columns, int rows, float tileSize)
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

        protected void EnsureValidTile(int column, int row)
        {
            if (!IsInside(column, row))
            {
                throw new ArgumentOutOfRangeException(nameof(column), $"Tile ({column}, {row}) liegt außerhalb der Arena.");
            }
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
