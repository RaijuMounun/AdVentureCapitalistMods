using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AC.Logic
{
    public enum BlocksOwner { None, Me, Opponent }

    /// <summary>
    /// Business Blocks (spec 008) from player 1's side: the cells the game's GridManager holds, and its rules
    /// (Draggable.SnapToGridAndPlacePolyomino, PlacedPolyomino.CalculateScore, TurnManager.CalculateBusinessBlockBonus).
    /// </summary>
    public sealed class BlocksBoard
    {
        private sealed class Cell
        {
            public BlocksOwner Owner;
            public string? Color;
            public int Bonus;
            public bool Danger;
            public bool PlacedThisTurn;
        }

        private static readonly (int, int)[] Sides = { (0, 1), (0, -1), (1, 0), (-1, 0) };
        private readonly Dictionary<(int, int), Cell> cells = new Dictionary<(int, int), Cell>();
        private readonly int baseTilePoints;
        private readonly (int From, int To) myStartRows;
        private readonly (int From, int To) opponentArea;
        private readonly bool invasion;

        public BlocksBoard(int baseTilePoints, (int, int) myStartRows, (int, int) opponentArea, bool invasion)
        {
            this.baseTilePoints = baseTilePoints;
            this.myStartRows = myStartRows;
            this.opponentArea = opponentArea;
            this.invasion = invasion;
        }

        public IEnumerable<(int X, int Y)> Positions => cells.Keys;

        public void Add(int x, int y) => cells[(x, y)] = new Cell();

        /// <summary>
        /// One cell's state. <paramref name="danger"/>: a bomb, a mystery bomb or a gas leak, never placed on.
        /// <paramref name="placedThisTurn"/>: an opponent tile from this turn, which the game still lets us take.
        /// </summary>
        public void Set(int x, int y, BlocksOwner owner, string? color, int bonus = 0, bool danger = false, bool placedThisTurn = false)
        {
            var c = cells[(x, y)];
            c.Owner = owner;
            c.Color = color;
            c.Bonus = bonus;
            c.Danger = danger;
            c.PlacedThisTurn = placedThisTurn;
        }

        public bool CanPlace(IReadOnlyCollection<(int X, int Y)> shape)
        {
            if (shape.Count == 0)
                return false;
            bool adjacent = false;
            bool inStartRows = true;
            bool inOpponentArea = false;
            foreach (var p in shape)
            {
                if (!cells.TryGetValue(p, out var c) || c.Danger || c.Owner == BlocksOwner.Me
                    || (c.Owner == BlocksOwner.Opponent && !c.PlacedThisTurn))
                    return false;
                adjacent |= Sides.Any(s => Owner(Step(p, s)) == BlocksOwner.Me);
                inStartRows &= p.Y >= myStartRows.From && p.Y <= myStartRows.To;
                inOpponentArea |= p.Y >= opponentArea.From && p.Y <= opponentArea.To;
            }
            return (adjacent || inStartRows) && (invasion || !inOpponentArea);
        }

        public int TilePoints(IEnumerable<(int X, int Y)> shape) => shape.Sum(p => baseTilePoints + cells[p].Bonus);

        /// <summary>The end-of-match bonus for one connected same-colour group (TurnManager.CalculateBusinessBlockBonus).</summary>
        public static int BlockValue(int size, int baseTilePoints)
        {
            double multiplier = size >= 15 ? 5 : size >= 11 ? 3 : size >= 7 ? 2 : size >= 5 ? 1.5 : 1;
            return (int)Math.Round(size * baseTilePoints * multiplier);
        }

        /// <summary>
        /// My total block bonus now: every connected group of my tiles of one colour that touches none of my tiles of
        /// another colour.
        /// </summary>
        public int BlockBonus()
        {
            var seen = new HashSet<(int, int)>();
            int total = 0;
            foreach (var start in cells.Where(kv => kv.Value.Owner == BlocksOwner.Me).Select(kv => kv.Key))
            {
                if (!seen.Add(start))
                    continue;
                string? color = cells[start].Color;
                var group = new List<(int X, int Y)> { start };
                for (int i = 0; i < group.Count; i++)
                    foreach (var s in Sides)
                    {
                        var n = Step(group[i], s);
                        if (Owner(n) == BlocksOwner.Me && cells[n].Color == color && seen.Add(n))
                            group.Add(n);
                    }
                bool spoiled = group.Any(g => Sides.Any(s =>
                {
                    var n = Step(g, s);
                    return Owner(n) == BlocksOwner.Me && cells[n].Color != color;
                }));
                if (!spoiled)
                    total += BlockValue(group.Count, baseTilePoints);
            }
            return total;
        }

        /// <summary>Counts neighbours of the shape (outside it) that are mine in <paramref name="color"/>, and the opponent's.</summary>
        internal (int SameColour, int Opponent) Neighbours(IReadOnlyCollection<(int X, int Y)> shape, string color)
        {
            int same = 0, opponent = 0;
            foreach (var p in shape)
                foreach (var s in Sides)
                {
                    var n = Step(p, s);
                    if (shape.Contains(n))
                        continue;
                    var owner = Owner(n);
                    if (owner == BlocksOwner.Me && cells[n].Color == color)
                        same++;
                    else if (owner == BlocksOwner.Opponent)
                        opponent++;
                }
            return (same, opponent);
        }

        /// <summary>Marks the shape as mine (after a placement, or to try one).</summary>
        public void Apply(IEnumerable<(int X, int Y)> shape, string color)
        {
            foreach (var p in shape)
            {
                cells[p].Owner = BlocksOwner.Me;
                cells[p].Color = color;
            }
        }

        internal BlocksBoard Copy()
        {
            var b = new BlocksBoard(baseTilePoints, myStartRows, opponentArea, invasion);
            foreach (var kv in cells)
                b.cells[kv.Key] = new Cell
                {
                    Owner = kv.Value.Owner, Color = kv.Value.Color, Bonus = kv.Value.Bonus,
                    Danger = kv.Value.Danger, PlacedThisTurn = kv.Value.PlacedThisTurn,
                };
            return b;
        }

        // Stryker disable once Arithmetic : equivalent, Sides holds each direction and its opposite
        private static (int X, int Y) Step((int X, int Y) p, (int, int) side) => (p.X + side.Item1, p.Y + side.Item2);

        private BlocksOwner Owner((int, int) p) => cells.TryGetValue(p, out var c) ? c.Owner : BlocksOwner.None;
    }

    /// <summary>A piece in hand: its colour, mana cost (after any Sale discount) and shape per allowed rotation.</summary>
    public sealed class BlocksPiece
    {
        public BlocksPiece(string id, string color, int cost, IReadOnlyList<(int X, int Y)[]> rotations)
        {
            Id = id;
            Color = color;
            Cost = cost;
            Rotations = rotations;
        }

        public string Id { get; }
        public string Color { get; }
        public int Cost { get; }
        public IReadOnlyList<(int X, int Y)[]> Rotations { get; }
    }

    public sealed class BlocksMove
    {
        public BlocksMove(int piece, int rotation, int x, int y, IReadOnlyList<(int X, int Y)> cells, int score)
        {
            Piece = piece;
            Rotation = rotation;
            X = x;
            Y = y;
            Cells = cells;
            Score = score;
        }

        /// <summary>Index into the hand list given to <see cref="BlocksAi.Best"/>.</summary>
        public int Piece { get; }
        /// <summary>Index into that piece's rotations.</summary>
        public int Rotation { get; }
        /// <summary>The base cell the shape offsets are added to.</summary>
        public int X { get; }
        public int Y { get; }
        public IReadOnlyList<(int X, int Y)> Cells { get; }
        public int Score { get; }

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "piece {0} rot {1} at ({2},{3}), +{4}", Piece, Rotation, X, Y, Score);
    }

    /// <summary>
    /// The move search, like the game's Hard bot (BotPlayer.PlayTurn): try every affordable piece × rotation × cell,
    /// keep the best. The score is the real points the move adds (tiles, bonuses, change in block bonus), plus +2 per
    /// touching same-colour tile (groups pay more from 5 tiles up) and +1 per touching opponent tile (blocking, as
    /// the game's bot does).
    /// </summary>
    public static class BlocksAi
    {
        public static int Score(BlocksBoard board, IReadOnlyCollection<(int X, int Y)> cells, string color)
        {
            int before = board.BlockBonus();
            var (same, opponent) = board.Neighbours(cells, color);
            var after = board.Copy();
            after.Apply(cells, color);
            return board.TilePoints(cells) + after.BlockBonus() - before + 2 * same + opponent;
        }

        /// <param name="skip">Moves to leave out, e.g. ones the game already refused this turn (PR 28 review).</param>
        public static BlocksMove? Best(BlocksBoard board, IReadOnlyList<BlocksPiece> hand, int mana, Func<BlocksMove, bool>? skip = null)
        {
            BlocksMove? best = null;
            var bases = board.Positions.ToList();
            for (int i = 0; i < hand.Count; i++)
            {
                var piece = hand[i];
                if (piece.Cost > mana)
                    continue;
                for (int r = 0; r < piece.Rotations.Count; r++)
                    foreach (var (x, y) in bases)
                    {
                        var cells = piece.Rotations[r].Select(o => (x + o.X, y + o.Y)).ToList();
                        if (!board.CanPlace(cells))
                            continue;
                        int score = Score(board, cells, piece.Color);
                        if (best != null && score <= best.Score)
                            continue;
                        var move = new BlocksMove(i, r, x, y, cells, score);
                        if (skip == null || !skip(move))
                            best = move;
                    }
            }
            return best;
        }
    }
}
