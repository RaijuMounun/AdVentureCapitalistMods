# 008: Business Blocks bot

Status: approved by Eren (2026-12-19); done as AC.Auto 0.13.0 (2026-12-19).

## Goal

Play Business Blocks ("İşletme Savaşları", the second mini game) for Eren, as well as the game's own hardest bot
plays, so a token spent on it wins its rewards without Eren dragging pieces. Same rules as the lemonade bot: Eren
starts the match (tokens); the bot never starts, continues, buys or watches ads.

## Opponents are local bots (code check, 2026-12-19)

- `GameStartEndController` runs a `fakeMatchmakingFlowCR` ("finding a real player") and then starts
  `GameType.Player1VsAI`: player 2 gets a `BotPlayer` component with a random name (`LastRandomName`) and a
  difficulty that adapts to Eren's recent wins and losses (`BotDifficultyLevel`, `AIDifficultyController`).
  Eren saw the same in play.
- A real online mode exists in the code (`Player1VsPlayer2Online`, Photon Realtime, `NetBBPlayer`).
  **Guard:** the bot plays only while `TurnManager.Player2` is a `BotPlayer`. Against any other opponent it does
  nothing and the status says so.

## How the game plays (decompiled, not yet checked at runtime)

- A grid shared by both players. Each turn a player gets mana and a hand of polyominoes (`Draggable` +
  `Polyomino`, `ManaCost`, `ColorString`) in `PolyominoBarManager.Slots`.
- A placement is valid when every cell is on the grid and free (`GridManager.CanPlacePiece`), and the piece
  either touches the player's own cells or lies in the player's starting rows; it may not enter the other
  player's area (the "Invasion" modifier lifts that). "Sale" lowers mana costs, "Freeze" stops frozen pieces
  rotating.
- Points: mana cost × base tile points, plus tile bonus multipliers (bombs excluded), plus "business blocks":
  connected same-colour groups of 5, 7, 11 and 15+ cells, each with a bigger multiplier.
- A turn ends on the timer or the end-turn button (`TurnManager.EndTurnWithButton`).
- The game's bot (`BotPlayer.PlayTurn`) is greedy: while it has mana, try every piece × rotation × cell, score it
  (`EvaluatePlacement`: points + bonus tiles + business block potential + blocking potential on Hard), place the
  best, repeat.

## Design

- New row "Play Business Blocks (only against the game's bot)", off by default, with a dry run toggle (on by
  default) that logs the move it would make.
- On Eren's turn, while it is a bot match:
  1. **Choose** the move like the game's Hard bot, mirrored for player 1 (player 1's starting rows, player 2's
     area forbidden): every affordable piece in the hand × rotations × cells, valid moves only, scored by the same
     terms (points, bonus tiles, business block potential, blocking).
  2. **Place** it through the human path: move the piece over the target cell and call
     `Draggable.SnapToGridAndPlacePolyomino(false)`. That path checks the placement and the mana itself, so a
     move the game disagrees with is refused, not forced. If it is refused, the next best move is tried.
  3. Repeat while mana and a valid move remain, one placement every few frames so the board animates. Then press
     end turn (`EndTurnWithButton`).
- **AC.Logic, pure and tested (red tests first, Stryker 100%):** the board model (cells, owner, colour, bonus,
  bomb), placement validity with the modifiers, the score of a move including connected-group sizes, and the move
  search. The Unity side only reads the board into that model and places the chosen move.
- Logs per match: moves, points per turn, the result (win, loss, draw) and the reward.

## Out of scope

- Online matches against real players (the guard above).
- Look-ahead or anything stronger than the game's own Hard bot. A greedy search first; a better one only if
  matches are lost.
- Starting matches, the "continue" option, buying tokens.

## Risks

- The board read-out may not match the game's private state exactly (bonus tiles, mystery tiles, modifiers). The
  human placement path is the safety net: an invalid move is refused by the game, never forced.
- A turn timer: if the search is slow, the turn ends early. The search is small (a hand of pieces × 4 rotations
  × the grid), and it runs once per placement.
- Testing costs tokens. The dry run logs the chosen moves while Eren plays by hand, to compare at no extra cost;
  then one live match.

## Implementation notes (2026-12-19)

Read in the code while building it (not in the design above):

- **Turns are simultaneous.** Both players place during the same timer; at its end the bot plays
  (`TurnManager.EndTurn` calls `BotPlayer.PlayTurn` after us), then `ConflictManager` resolves overlaps tile by
  tile by colour, rock-paper-scissors: Blue beats Yellow, Yellow beats Red, Red beats Blue. A tile the opponent
  placed this turn can still be taken (`GridManager.CanPlacePiece`). The bot cannot enter our area, so conflicts
  only happen in the middle rows. Not modelled: a greedy search, like the game's own bot.
- **Real scoring** (what the search maximises): every tile pays base points plus its bonus
  (`PlacedPolyomino.CalculateScore`); at the end every connected same-colour group of a player's tiles that touches
  none of that player's tiles of another colour pays size × base × 1 / 1.5 / 2 / 3 / 5 (sizes 1, 5, 7, 11, 15+;
  `TurnManager.CalculateBusinessBlockBonus`). Under 5 tiles the bonus is linear, so the score adds +2 per touching
  same-colour tile to make groups grow, and +1 per touching opponent tile (the game's bot blocks too).
- **Danger tiles are skipped:** bombs, mystery bombs (the tile type is known even while hidden) and the turn's gas
  leak positions (`TurnManager.GasLeakBombs`).
- **Tutorial gate:** the game still had `IsFTUEComplete` false after Eren's earlier matches, with only a tip shown,
  so the bot waits only while a tutorial step forces a piece or has stopped the clock.
- **First live match:** 5 turns, 7 placements, none refused by the game; tiles 375 to 375, then the block bonus
  (a 19-tile yellow block ×5, a 6-tile red ×1.5, the bot none): **won 1935 to 375**, 70 chest keys; the Earth goal
  "play Business Blocks" completed and was claimed.
- Code: `AC.Logic/Blocks.cs` (board, rules, scoring, search; tests, Stryker 100%), `AC.Auto/BlocksBot.cs` (guard,
  board read, human-path placement, end turn). Config `[Minigames] PlayBlocks`, `BlocksDryRun`.

