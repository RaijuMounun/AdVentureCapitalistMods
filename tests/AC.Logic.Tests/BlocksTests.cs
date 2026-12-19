using System.Collections.Generic;
using System.Linq;
using AC.Logic;
using Xunit;

public class BlocksTests
{
    // A 4 × 6 board: rows 0-1 are my starting rows, rows 4-5 the opponent's area, base 10 points a tile.
    private static BlocksBoard Board(bool invasion = false)
    {
        var b = new BlocksBoard(baseTilePoints: 10, myStartRows: (0, 1), opponentArea: (4, 5), invasion: invasion);
        for (int x = 0; x < 4; x++)
            for (int y = 0; y < 6; y++)
                b.Add(x, y);
        return b;
    }

    private static readonly (int, int)[] Domino = { (0, 0), (1, 0) };
    private static readonly (int, int)[] Single = { (0, 0) };
    private static readonly (int, int)[] Vertical = { (0, 0), (0, 1) };

    private static (int, int)[] Cells(BlocksMove m) => m.Cells.ToArray();

    // ---- placement rules (Draggable.SnapToGridAndPlacePolyomino) ----

    [Fact] public void Valid_InStartRows() => Assert.True(Board().CanPlace(new[] { (0, 0), (1, 0) }));
    [Fact] public void Invalid_OffGrid() => Assert.False(Board().CanPlace(new[] { (3, 0), (4, 0) }));
    [Fact] public void Invalid_NegativeOffGrid() => Assert.False(Board().CanPlace(new[] { (-1, 0) }));
    [Fact] public void Invalid_NotAdjacentOutsideStartRows() => Assert.False(Board().CanPlace(new[] { (0, 2) }));
    [Fact] public void Invalid_PartlyOutsideStartRows() => Assert.False(Board().CanPlace(new[] { (0, 1), (0, 2) }));

    [Fact]
    public void Valid_AdjacentToMine()
    {
        var b = Board();
        b.Set(0, 1, BlocksOwner.Me, "Red");
        Assert.True(b.CanPlace(new[] { (0, 2), (1, 2) }));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    public void Adjacency_AllFourSides(int dx, int dy)
    {
        var b = Board();
        b.Set(1 + dx, 3 + dy, BlocksOwner.Me, "Red");
        Assert.True(b.CanPlace(new[] { (1, 3) }));
    }

    [Fact]
    public void Invalid_AdjacentOnlyToOpponent()
    {
        var b = Board();
        b.Set(0, 2, BlocksOwner.Opponent, "Red");
        Assert.False(b.CanPlace(new[] { (0, 3) }));
    }

    [Fact]
    public void Invalid_OnMyTile()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.Me, "Red");
        Assert.False(b.CanPlace(new[] { (0, 0) }));
    }

    [Fact]
    public void Invalid_OnOpponentTileFromEarlierTurn()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.Opponent, "Red");
        Assert.False(b.CanPlace(new[] { (0, 0) }));
    }

    [Fact]
    public void Valid_OnOpponentTilePlacedThisTurn()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.Opponent, "Red", placedThisTurn: true);
        Assert.True(b.CanPlace(new[] { (0, 0) }));
    }

    [Fact]
    public void Invalid_InOpponentArea()
    {
        var b = Board();
        b.Set(0, 3, BlocksOwner.Me, "Red");
        Assert.False(b.CanPlace(new[] { (0, 4) }));
    }

    [Fact]
    public void Invalid_OpponentAreaLastRow()
    {
        var b = Board();
        b.Set(0, 4, BlocksOwner.Me, "Red");
        Assert.False(b.CanPlace(new[] { (0, 5) }));
    }

    [Fact]
    public void Invasion_AllowsOpponentArea()
    {
        var b = Board(invasion: true);
        b.Set(0, 3, BlocksOwner.Me, "Red");
        Assert.True(b.CanPlace(new[] { (0, 4) }));
    }

    [Fact] public void Invasion_StillNeedsAdjacency() => Assert.False(Board(invasion: true).CanPlace(new[] { (0, 4) }));

    [Fact]
    public void Invalid_DangerTile()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.None, null, danger: true);
        Assert.False(b.CanPlace(new[] { (0, 0) }));
    }

    // ---- scoring (PlacedPolyomino.CalculateScore, TurnManager.CalculateBusinessBlockBonus) ----

    [Fact] public void TilePoints_BasePlusBonus()
    {
        var b = Board();
        b.Set(1, 0, BlocksOwner.None, null, bonus: 5);
        Assert.Equal(25, b.TilePoints(new[] { (0, 0), (1, 0) }));
    }

    [Theory]
    [InlineData(1, 10)]     // 1 × 10 × 1
    [InlineData(4, 40)]
    [InlineData(5, 75)]     // × 1.5
    [InlineData(6, 90)]
    [InlineData(7, 140)]    // × 2
    [InlineData(10, 200)]
    [InlineData(11, 330)]   // × 3
    [InlineData(14, 420)]
    [InlineData(15, 750)]   // × 5
    public void BlockValue(int size, int expected) => Assert.Equal(expected, BlocksBoard.BlockValue(size, 10));

    [Fact] public void BlockValue_RoundsToEven() => Assert.Equal(8, BlocksBoard.BlockValue(5, 1)); // 7.5 -> 8

    [Fact]
    public void BlockBonus_OneGroup()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.Me, "Red");
        b.Set(1, 0, BlocksOwner.Me, "Red");
        Assert.Equal(20, b.BlockBonus());
    }

    [Fact]
    public void BlockBonus_TouchingOtherColourScoresNothing()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.Me, "Red");
        b.Set(1, 0, BlocksOwner.Me, "Blue");
        Assert.Equal(0, b.BlockBonus());
    }

    [Fact]
    public void BlockBonus_OpponentTilesDoNotSpoil()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.Me, "Red");
        b.Set(1, 0, BlocksOwner.Opponent, "Blue");
        Assert.Equal(10, b.BlockBonus());
    }

    [Fact]
    public void BlockBonus_TwoSeparateGroups()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.Me, "Red");
        b.Set(3, 0, BlocksOwner.Me, "Blue");
        Assert.Equal(20, b.BlockBonus());
    }

    [Fact]
    public void BlockBonus_ConnectsVertically()
    {
        var b = Board();
        for (int y = 0; y < 5; y++)
            b.Set(2, y, BlocksOwner.Me, "Red");
        Assert.Equal(75, b.BlockBonus());
    }

    [Fact]
    public void BlockBonus_SpoiledFromAnySide()
    {
        foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
        {
            var b = Board();
            b.Set(1, 2, BlocksOwner.Me, "Red");
            b.Set(1 + dx, 2 + dy, BlocksOwner.Me, "Blue");
            Assert.Equal(0, b.BlockBonus());
        }
    }

    // ---- choosing a move ----

    [Fact]
    public void Best_NoPieces_Null() => Assert.Null(BlocksAi.Best(Board(), new List<BlocksPiece>(), mana: 5));

    [Fact]
    public void Best_NotEnoughMana_Null() =>
        Assert.Null(BlocksAi.Best(Board(), new List<BlocksPiece> { new BlocksPiece("d", "Red", 2, new[] { Domino }) }, mana: 1));

    [Fact]
    public void Best_ExactMana_Ok() =>
        Assert.NotNull(BlocksAi.Best(Board(), new List<BlocksPiece> { new BlocksPiece("d", "Red", 2, new[] { Domino }) }, mana: 2));

    [Fact]
    public void Best_NoValidCell_Null()
    {
        var b = new BlocksBoard(10, (0, 0), (5, 5), false);
        b.Add(0, 0);
        Assert.Null(BlocksAi.Best(b, new List<BlocksPiece> { new BlocksPiece("d", "Red", 2, new[] { Domino }) }, mana: 5));
    }

    [Fact]
    public void Best_TakesTheBonusTile()
    {
        var b = Board();
        b.Set(2, 1, BlocksOwner.None, null, bonus: 50);
        var m = BlocksAi.Best(b, new List<BlocksPiece> { new BlocksPiece("s", "Red", 1, new[] { Single }) }, mana: 1)!;
        Assert.Equal(new[] { (2, 1) }, Cells(m));
        Assert.Equal(0, m.Piece);
        Assert.Equal(0, m.Rotation);
    }

    [Fact]
    public void Best_GrowsItsOwnColour_NotSpoilsIt()
    {
        // Under 5 tiles the block bonus is linear, so the same-colour neighbour term decides: +2 for touching red.
        var b = Board();
        b.Set(0, 0, BlocksOwner.Me, "Red");
        b.Set(3, 1, BlocksOwner.None, null, bonus: 1); // a tiny bonus far away must not beat growing the group
        var m = BlocksAi.Best(b, new List<BlocksPiece> { new BlocksPiece("s", "Red", 1, new[] { Single }) }, mana: 1)!;
        Assert.Contains(Cells(m)[0], new[] { (1, 0), (0, 1) });
    }

    [Fact]
    public void Best_KeepsAwayFromOtherColour()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.Me, "Red");
        var m = BlocksAi.Best(b, new List<BlocksPiece> { new BlocksPiece("s", "Blue", 1, new[] { Single }) }, mana: 1)!;
        var c = Cells(m)[0];
        Assert.NotEqual((1, 0), c);
        Assert.NotEqual((0, 1), c);
    }

    [Fact]
    public void Best_PicksTheRotationThatFits()
    {
        // Only column 0 rows 0-1 is free in the start rows: the vertical rotation fits, the horizontal one does not.
        var b = Board();
        for (int x = 1; x < 4; x++)
        {
            b.Set(x, 0, BlocksOwner.Opponent, "Red");
            b.Set(x, 1, BlocksOwner.Opponent, "Red");
        }
        var m = BlocksAi.Best(b, new List<BlocksPiece> { new BlocksPiece("d", "Red", 2, new[] { Domino, Vertical }) }, mana: 2)!;
        Assert.Equal(1, m.Rotation);
        Assert.Equal(new[] { (0, 0), (0, 1) }, Cells(m));
        Assert.Equal(0, m.X);
        Assert.Equal(0, m.Y);
    }

    [Fact]
    public void Best_PicksTheBetterPiece()
    {
        var pieces = new List<BlocksPiece> { new BlocksPiece("s", "Red", 1, new[] { Single }), new BlocksPiece("d", "Red", 2, new[] { Domino }) };
        var m = BlocksAi.Best(Board(), pieces, mana: 2)!;
        Assert.Equal(1, m.Piece);
    }

    [Fact]
    public void Best_SkipsUnaffordablePieceButUsesTheNext()
    {
        var pieces = new List<BlocksPiece> { new BlocksPiece("d", "Red", 2, new[] { Domino }), new BlocksPiece("s", "Red", 1, new[] { Single }) };
        var m = BlocksAi.Best(Board(), pieces, mana: 1)!;
        Assert.Equal(1, m.Piece);
    }

    [Fact]
    public void Best_ScoreIsReported()
    {
        var m = BlocksAi.Best(Board(), new List<BlocksPiece> { new BlocksPiece("s", "Red", 1, new[] { Single }) }, mana: 1)!;
        Assert.Equal(20, m.Score); // 10 tile + 10 new 1-block
    }

    [Fact]
    public void Score_CohesionAndBlocking()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.Me, "Red");
        b.Set(2, 0, BlocksOwner.Opponent, "Red");
        // (1,0): tile 10, block 10 -> 20 (+10), touches red (+2), touches the opponent (+1).
        Assert.Equal(23, BlocksAi.Score(b, new[] { (1, 0) }, "Red"));
    }

    [Fact]
    public void Best_BlockingBreaksTies()
    {
        // Two otherwise equal cells; the one next to an opponent tile wins (the game's bot does the same).
        var b = new BlocksBoard(10, (0, 0), (5, 5), false);
        for (int x = 0; x < 3; x++) b.Add(x, 0);
        b.Add(2, 1);
        b.Set(2, 1, BlocksOwner.Opponent, "Red");
        b.Set(1, 0, BlocksOwner.Opponent, "Red");
        var m = BlocksAi.Best(b, new List<BlocksPiece> { new BlocksPiece("s", "Red", 1, new[] { Single }) }, mana: 1)!;
        Assert.Equal((2, 0), Cells(m)[0]);
    }

    [Fact]
    public void Apply_MarksMyTiles()
    {
        var b = Board();
        Assert.False(b.CanPlace(new[] { (0, 2) }));
        b.Apply(new[] { (0, 1) }, "Red");
        Assert.False(b.CanPlace(new[] { (0, 1) }));
        Assert.True(b.CanPlace(new[] { (0, 2) }));
        Assert.Equal(10, b.BlockBonus());
    }

    [Fact]
    public void Valid_EveryCellAdjacent()
    {
        var b = Board();
        b.Set(0, 2, BlocksOwner.Me, "Red");
        b.Set(1, 2, BlocksOwner.Me, "Red");
        Assert.True(b.CanPlace(new[] { (0, 3), (1, 3) }));
    }

    [Fact]
    public void Invalid_WhollyInOpponentArea()
    {
        var b = Board();
        b.Set(0, 3, BlocksOwner.Me, "Red");
        b.Set(1, 3, BlocksOwner.Me, "Red");
        Assert.False(b.CanPlace(new[] { (0, 4), (1, 4) }));
    }

    [Fact]
    public void BlockBonus_OneSpoiledCellSpoilsTheGroup()
    {
        var b = Board();
        b.Set(0, 0, BlocksOwner.Me, "Red");
        b.Set(1, 0, BlocksOwner.Me, "Red");
        b.Set(2, 0, BlocksOwner.Me, "Blue");
        Assert.Equal(0, b.BlockBonus());
    }

    [Fact]
    public void Score_ShapeOverOpponentTileThisTurn_NotCountedAsNeighbour()
    {
        var b = Board();
        b.Set(1, 0, BlocksOwner.Opponent, "Red", placedThisTurn: true);
        Assert.Equal(40, BlocksAi.Score(b, new[] { (0, 0), (1, 0) }, "Red"));
    }

    [Fact]
    public void Best_OffsetsAreAdded()
    {
        var b = new BlocksBoard(10, (0, 0), (5, 5), false);
        b.Add(0, 0);
        b.Add(1, 0);
        var m = BlocksAi.Best(b, new List<BlocksPiece> { new BlocksPiece("d", "Red", 2, new[] { Domino }) }, mana: 2)!;
        Assert.Equal(0, m.X);
        Assert.Equal(new[] { (0, 0), (1, 0) }, Cells(m));
    }

    [Fact]
    public void Best_TieKeepsTheFirst()
    {
        var b = new BlocksBoard(10, (0, 0), (5, 5), false);
        b.Add(0, 0);
        b.Add(1, 0);
        var m = BlocksAi.Best(b, new List<BlocksPiece> { new BlocksPiece("s", "Red", 1, new[] { Single }) }, mana: 1)!;
        Assert.Equal(0, m.X);
    }

    [Fact]
    public void Best_SkipsExcludedMoves_TakesTheNextBest()
    {
        var b = Board();
        b.Set(3, 1, BlocksOwner.None, null, bonus: 50);
        var hand = new List<BlocksPiece> { new BlocksPiece("s", "Red", 1, new[] { Single }) };
        var top = BlocksAi.Best(b, hand, 1)!;
        Assert.Equal((3, 1), (top.X, top.Y));
        var next = BlocksAi.Best(b, hand, 1, m => m.X == 3 && m.Y == 1)!;
        Assert.NotEqual((3, 1), (next.X, next.Y));
        Assert.Equal(20, next.Score);
    }

    [Fact]
    public void Best_AllExcluded_Null()
    {
        var hand = new List<BlocksPiece> { new BlocksPiece("s", "Red", 1, new[] { Single }) };
        Assert.Null(BlocksAi.Best(Board(), hand, 1, _ => true));
    }

    [Fact]
    public void Invalid_EmptyShape()
    {
        Assert.False(Board().CanPlace(new (int, int)[0]));
        Assert.False(new BlocksBoard(10, (0, 1), (4, 5), invasion: true).CanPlace(new (int, int)[0]));
    }

    [Fact]
    public void Describe_Readable()
    {
        var m = new BlocksMove(1, 2, 3, 4, new[] { (3, 4) }, 55);
        Assert.Equal("piece 1 rot 2 at (3,4), +55", m.ToString());
    }
}
