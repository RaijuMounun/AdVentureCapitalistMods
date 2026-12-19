using System;
using System.Collections.Generic;
using System.Linq;
using AC.Logic;
using BB.Game.FTUE;
using BB.Game.GameScripts;
using BB.Game.GameScripts.Player;
using BB.Game.Tiles;
using HarmonyLib;
using UnityEngine;

namespace AC.Auto
{
    /// <summary>
    /// Spec 008: plays Business Blocks for Eren, only against the game's own bot (BotPlayer), never online. On each of
    /// Eren's turns it reads the board, picks the best move (<see cref="BlocksAi"/>, like the game's Hard bot but for
    /// player 1) and places it through the human path, Draggable.SnapToGridAndPlacePolyomino, which checks the move and
    /// the mana itself: a move the game disagrees with is refused, never forced. When no move is left it presses end
    /// turn. It never starts a match, continues one, buys tokens or watches ads.
    /// </summary>
    internal sealed class BlocksBot
    {
        /// <summary>Built on first use inside Tick, so a renamed member turns only this bot off (as LemonadeBot does).</summary>
        private static class Refs
        {
            internal static readonly AccessTools.FieldRef<TurnManager, bool> TurnActive =
                AccessTools.FieldRefAccess<TurnManager, bool>("isTurnActive");

            internal static readonly AccessTools.FieldRef<TurnManager, bool> Networked =
                AccessTools.FieldRefAccess<TurnManager, bool>("networkedGame");

            internal static readonly AccessTools.FieldRef<TurnManager, GameSetup> Setup =
                AccessTools.FieldRefAccess<TurnManager, GameSetup>("gameSetup");
        }

        private const float StartDelay = 1.5f;   // let the round-start banner finish
        private const float StepSeconds = 0.4f;  // one placement per step, so the board animates
        private const int MaxRefusals = 3;

        private readonly ActionLog log;
        private float nextStep;
        private int turn = -1;
        private bool turnDone;
        private int placedThisTurn;
        private int pointsThisTurn;
        private int refusals;
        private readonly HashSet<string> refused = new HashSet<string>();
        private bool inMatch;
        private int turnsPlayed;

        internal string Status { get; private set; } = "off";

        internal BlocksBot(ActionLog log) => this.log = log;

        public void Tick()
        {
            if (!AutoPlugin.Enabled.Value || !AutoPlugin.PlayBlocks.Value)
            {
                Status = "off";
                return;
            }
            var tm = TurnManager.instance;
            GameSetup? setup = tm != null ? Refs.Setup(tm) : null;
            if (tm == null || setup == null || !tm.isActiveAndEnabled || !setup.GameActive)
            {
                if (inMatch && tm != null)
                    log.Add($"{DateTime.Now:HH:mm:ss} business blocks match over after {turnsPlayed} turns: me {tm.Player1?.Score}, bot {tm.Player2?.Score}");
                inMatch = false;
                turn = -1; // the next match starts at turn 1 again (PR 28 review)
                Status = "waiting for a match (start it yourself)";
                return;
            }
            // Spec 008 guard: only the game's local bot, never a real (Photon) opponent.
            if (!(tm.Player2 is BotPlayer) || Refs.Networked(tm))
            {
                Status = "opponent is not the game's bot: not playing";
                return;
            }
            // The game may still count its tutorial as unfinished after a few matches (seen 2026-12-19: a normal match with
            // one tip). Wait only while a tutorial step forces a piece or has paused the clock; otherwise play.
            var ftue = BBFTUEManager.instance;
            if (tm.GridManager.IsFTUEForcedPolyomino || (ftue != null && !ftue.IsFTUEComplete && ftue.IsTimeStopped))
            {
                Status = "tutorial step: do it yourself";
                return;
            }
            if (!inMatch)
            {
                inMatch = true;
                turnsPlayed = 0;
            }
            if (!Refs.TurnActive(tm) || tm.CompletedOurTurn || tm.TurnTimeRemaining <= 0)
            {
                Status = $"turn {tm.CurrentTurn}: waiting";
                return;
            }
            if (tm.CurrentTurn != turn)
            {
                turn = tm.CurrentTurn;
                turnDone = false;
                placedThisTurn = 0;
                pointsThisTurn = 0;
                refusals = 0;
                refused.Clear();
                turnsPlayed++;
            }
            if (turnDone || tm.TurnMoveTime < StartDelay || Time.realtimeSinceStartup < nextStep)
                return;
            nextStep = Time.realtimeSinceStartup + StepSeconds;
            Step(tm, setup);
        }

        private void Step(TurnManager tm, GameSetup setup)
        {
            var board = ReadBoard(tm, setup);
            var hand = ReadHand(tm, setup, out var draggables, out var degrees);
            int mana = tm.Player1.CurrentMana;
            // A move the game refused this turn is left out, so the next best one is tried (PR 28 review).
            var pieceIds = draggables.Select(d => d.GetInstanceID()).ToList();
            var move = BlocksAi.Best(board, hand, mana, m => refused.Contains(Key(pieceIds[m.Piece], m)));
            bool dry = AutoPlugin.DryRun.Value || AutoPlugin.BlocksDryRun.Value;

            if (move == null)
            {
                FinishTurn(tm, dry, mana);
                return;
            }
            string what = $"{hand[move.Piece].Color} {hand[move.Piece].Id} at ({move.X},{move.Y}), +{move.Score}";
            if (dry)
            {
                log.Add($"{DateTime.Now:HH:mm:ss} business blocks turn {turn}: would place {what} (mana {mana})");
                Status = $"turn {turn}: dry run, would place {what}";
                turnDone = true;
                return;
            }

            var d = draggables[move.Piece];
            int rotation = degrees[move.Piece][move.Rotation];
            if (Place(tm, setup, d, rotation, move))
            {
                placedThisTurn++;
                pointsThisTurn += move.Score;
                Status = $"turn {turn}: placed {placedThisTurn}, mana {tm.Player1.CurrentMana}";
                AutoPlugin.Log.LogInfo($"AC.Auto business blocks turn {turn}: placed {what}");
            }
            else
            {
                refused.Add(Key(pieceIds[move.Piece], move));
                AutoPlugin.Log.LogWarning($"AC.Auto business blocks turn {turn}: the game refused {what}");
                if (++refusals >= MaxRefusals)
                    FinishTurn(tm, dry, tm.Player1.CurrentMana);
            }
        }

        private void FinishTurn(TurnManager tm, bool dry, int mana)
        {
            turnDone = true;
            if (dry)
            {
                Status = $"turn {turn}: dry run, nothing more to place";
                return;
            }
            log.Add($"{DateTime.Now:HH:mm:ss} business blocks turn {turn}: placed {placedThisTurn} pieces (+{pointsThisTurn}), {mana} mana left, end turn");
            Status = $"turn {turn}: done, ended the turn";
            tm.EndTurnWithButton();
        }

        /// <summary>Keyed on the piece object, not its size label: two pieces of one size have different shapes.</summary>
        private static string Key(int pieceId, BlocksMove m) => $"{pieceId}|{m.Rotation}|{m.X}|{m.Y}";

        /// <summary>The human path: the same snap a drag ends with, so the game checks the cells and the mana.</summary>
        private static bool Place(TurnManager tm, GameSetup setup, Draggable d, int rotation, BlocksMove move)
        {
            TileData? tile = tm.GridManager.GetTile(new Vector2Int(move.X, move.Y));
            if (tile == null)
                return false;
            d.SetRotation(rotation);
            Vector3 target = tile.transform.position;
            d.transform.position = new Vector3(target.x, target.y, d.transform.position.z) - d.ShapeOffset;
            d.transform.localScale = Vector3.one * setup.GameSettings.NormalSizeScale;
            if (!d.SnapToGridAndPlacePolyomino(checkValidPosition: false))
            {
                d.SetRotation(0);
                return false;
            }
            d.RemoveCurrentPiecesThatAreInvalid();
            return true;
        }

        private static BlocksBoard ReadBoard(TurnManager tm, GameSetup setup)
        {
            var s = setup.GameSettings;
            var board = new BlocksBoard(s.BaseTilePoints, (s.Player1AreaStartRow, s.Player1AreaEndRow),
                (s.Player2AreaStartRow, s.Player2AreaEndRow), setup.CurrentGameModifier == GameModifierType.Invasion);
            var gas = new HashSet<Vector2Int>(tm.GasLeakBombs ?? new List<Vector2Int>());
            foreach (var kv in tm.GridManager.GetAllTiles())
            {
                TileData t = kv.Value;
                if (t == null)
                    continue;
                var p = kv.Key;
                board.Add(p.x, p.y);
                var owner = t.OwnerPlayer == PlayerID.Player1 ? BlocksOwner.Me
                    : t.OwnerPlayer == PlayerID.Player2 ? BlocksOwner.Opponent : BlocksOwner.None;
                bool danger = t.Type == TileType.Bomb || t.Type == TileType.MysteryBomb || gas.Contains(p);
                board.Set(p.x, p.y, owner, owner == BlocksOwner.None ? null : t.Color, danger ? 0 : t.BonusMultiplier,
                    danger, placedThisTurn: t.IsOccupied && t.TurnPlaced >= tm.CurrentTurn);
            }
            return board;
        }

        private static List<BlocksPiece> ReadHand(TurnManager tm, GameSetup setup, out List<Draggable> draggables, out List<int[]> degrees)
        {
            var hand = new List<BlocksPiece>();
            draggables = new List<Draggable>();
            degrees = new List<int[]>();
            bool sale = setup.CurrentGameModifier == GameModifierType.Sale;
            bool freeze = setup.CurrentGameModifier == GameModifierType.Freeze;
            foreach (Transform slot in tm.BarPlayer1.Slots)
            {
                if (slot == null || slot.childCount == 0)
                    continue;
                var d = slot.GetChild(0).GetComponent<Draggable>();
                var poly = d != null ? d.GetComponent<BB.Game.GameScripts.Poly.Polyomino>() : null;
                if (d == null || poly == null || d.IsPlaced || poly.ShapePositionsRotation == null || poly.ShapePositionsRotation.Count == 0)
                    continue;
                var shapes = poly.ShapePositionsRotation.OrderBy(r => r.rotation).ToList();
                if (freeze && poly.IsFrozen)
                    shapes = shapes.Take(1).ToList(); // a frozen piece cannot turn (Draggable.RotatePiece)
                int cost = poly.ManaCost - (sale ? setup.GameSettings.SaleManaCostReductionPerPiece : 0);
                // Every prefab is named "Polyomino": the size says more in the log.
                hand.Add(new BlocksPiece($"{shapes[0].ShapePositions.Length}-tile", poly.ColorString, cost,
                    shapes.Select(r => r.ShapePositions.Select(v => (v.x, v.y)).ToArray()).ToList()));
                draggables.Add(d);
                degrees.Add(shapes.Select(r => r.rotation).ToArray());
            }
            return hand;
        }
    }
}
