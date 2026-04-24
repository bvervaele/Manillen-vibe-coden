using System.Security.Claims;
using CardGame.API.Data;
using CardGame.API.Models;
using CardGame.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CardGame.API.Hubs;

[Authorize]
public class GameHub : Hub
{
    private readonly AppDbContext _db;

    public GameHub(AppDbContext db)
    {
        _db = db;
    }

    private Guid GetUserId() => Guid.Parse(Context.User!.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string GetUsername() => Context.User!.FindFirstValue(ClaimTypes.Name)!;

    public async Task JoinLobby(string lobbyId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, lobbyId);

        var lobby = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby != null)
        {
            var state = new { lobby.Id, lobby.Name, lobby.Code, lobby.HostId, Status = lobby.Status.ToString(), Players = lobby.Players.Select(p => new { p.UserId, p.User.Username, p.Seat }).ToList() };
            // Send updated state to everyone in the group so all clients see the full player list
            await Clients.Group(lobbyId).SendAsync("LobbyState", state);
        }
    }

    public async Task LeaveLobby(string lobbyId)
    {
        var username = GetUsername();
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, lobbyId);
        await Clients.Group(lobbyId).SendAsync("PlayerLeft", username);

        // Broadcast updated lobby state to remaining players
        var lobby = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby != null)
        {
            var state = new { lobby.Id, lobby.Name, lobby.Code, lobby.HostId, Status = lobby.Status.ToString(), Players = lobby.Players.Select(p => new { p.UserId, p.User.Username, p.Seat }).ToList() };
            await Clients.Group(lobbyId).SendAsync("LobbyState", state);
        }
    }

    public async Task StartGame(string lobbyId)
    {
        var userId = GetUserId();
        var lobby = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .Include(l => l.Game)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby == null || lobby.HostId != userId || lobby.Players.Count != 4 || lobby.Game != null)
        {
            await Clients.Caller.SendAsync("Error", "Cannot start game");
            return;
        }

        // Dealer is seat 0 for the first round
        var game = new Game
        {
            LobbyId = lobby.Id,
            DeckState = string.Empty,
            HandsState = string.Empty,
            TrickState = GameService.Serialize(new List<object>()),
            ScoresState = GameService.Serialize(new Dictionary<int, int> { [0] = 0, [1] = 0 }),
            RoundScoresState = GameService.Serialize(new Dictionary<int, int> { [0] = 0, [1] = 0 }),
            DealerSeat = 0,
            CurrentPlayerSeat = 0,
            TrumpSuit = -1,
            WaitingForTrump = true
        };

        lobby.Status = LobbyStatus.InGame;
        _db.Games.Add(game);
        await _db.SaveChangesAsync();

        // Tell all clients to navigate to the game page
        await Clients.Group(lobbyId).SendAsync("GameStarted", new
        {
            GameId = game.Id
        });

        await StartNewRound(lobby, game);
    }

    public async Task ChooseTrump(string lobbyId, int trumpSuit)
    {
        var userId = GetUserId();
        var lobby = await _db.Lobbies
            .Include(l => l.Players)
            .Include(l => l.Game)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby?.Game == null)
        {
            await Clients.Caller.SendAsync("Error", "No active game");
            return;
        }

        var game = lobby.Game;
        var player = lobby.Players.FirstOrDefault(p => p.UserId == userId);

        if (player == null || player.Seat != game.DealerSeat || !game.WaitingForTrump)
        {
            await Clients.Caller.SendAsync("Error", "You cannot choose trump");
            return;
        }

        if (trumpSuit < 0 || trumpSuit > 3)
        {
            await Clients.Caller.SendAsync("Error", "Invalid trump suit");
            return;
        }

        game.TrumpSuit = trumpSuit;
        game.TrumpChosenBy = player.Seat;
        game.WaitingForTrump = false;
        game.Multiplier = 1;
        game.CounterPhase = 1;
        game.CurrentPlayerSeat = (game.DealerSeat + 1) % 4;

        await _db.SaveChangesAsync();

        var trumpName = GameService.GetSuitName(trumpSuit);
        int dealerTeam = GameService.GetTeam(game.DealerSeat);
        int opponentTeam = 1 - dealerTeam;

        await Clients.Group(lobbyId).SendAsync("TrumpChosen", new
        {
            Trump = trumpName,
            TrumpSuit = trumpSuit,
            ChosenBy = game.DealerSeat,
            CurrentPlayerSeat = game.CurrentPlayerSeat,
            CounterPhase = 1,
            CounterTeam = opponentTeam,
            Multiplier = 1
        });
    }

    public async Task Counter(string lobbyId)
    {
        var userId = GetUserId();
        var lobby = await _db.Lobbies
            .Include(l => l.Players)
            .Include(l => l.Game)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby?.Game == null) return;
        var game = lobby.Game;
        var player = lobby.Players.FirstOrDefault(p => p.UserId == userId);
        if (player == null) return;

        int dealerTeam = GameService.GetTeam(game.DealerSeat);
        int playerTeam = GameService.GetTeam(player.Seat);

        if (game.CounterPhase == 1 && playerTeam != dealerTeam)
        {
            game.Multiplier = 2;
            game.CounterPhase = 2;
            await _db.SaveChangesAsync();

            await Clients.Group(lobbyId).SendAsync("Countered", new
            {
                CounterPhase = 2,
                CounterTeam = dealerTeam,
                Multiplier = 2
            });
        }
        else if (game.CounterPhase == 2 && playerTeam == dealerTeam && player.Seat != game.DealerSeat)
        {
            game.Multiplier = 4;
            game.CounterPhase = 0;
            await _db.SaveChangesAsync();

            await Clients.Group(lobbyId).SendAsync("CounterResolved", new
            {
                Multiplier = 4,
                CurrentPlayerSeat = game.CurrentPlayerSeat
            });
        }
    }

    public async Task PassCounter(string lobbyId)
    {
        var userId = GetUserId();
        var lobby = await _db.Lobbies
            .Include(l => l.Players)
            .Include(l => l.Game)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby?.Game == null) return;
        var game = lobby.Game;

        if (game.CounterPhase == 0) return;

        game.CounterPhase = 0;
        await _db.SaveChangesAsync();

        await Clients.Group(lobbyId).SendAsync("CounterResolved", new
        {
            Multiplier = game.Multiplier,
            CurrentPlayerSeat = game.CurrentPlayerSeat
        });
    }

    public async Task PlayCard(string lobbyId, string cardJson)
    {
        var userId = GetUserId();
        var lobby = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .Include(l => l.Game)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby?.Game == null)
        {
            await Clients.Caller.SendAsync("Error", "No active game");
            return;
        }

        var game = lobby.Game;

        if (game.WaitingForTrump || game.CounterPhase > 0)
        {
            await Clients.Caller.SendAsync("Error", "Waiting for trump or counter phase");
            return;
        }

        var player = lobby.Players.FirstOrDefault(p => p.UserId == userId);
        if (player == null || player.Seat != game.CurrentPlayerSeat)
        {
            await Clients.Caller.SendAsync("Error", "Not your turn");
            return;
        }

        var card = GameService.Deserialize<Card>(cardJson);
        var hands = GameService.Deserialize<Dictionary<int, List<Card>>>(game.HandsState);
        var trick = GameService.Deserialize<List<TrickPlay>>(game.TrickState);
        var scores = GameService.Deserialize<Dictionary<int, int>>(game.ScoresState);
        var roundScores = GameService.Deserialize<Dictionary<int, int>>(game.RoundScoresState);

        var hand = hands[player.Seat];
        var cardIndex = hand.FindIndex(c => c.Suit == card.Suit && c.Rank == card.Rank);
        if (cardIndex == -1)
        {
            await Clients.Caller.SendAsync("Error", "Card not in hand");
            return;
        }

        // Validate Manillen rules (follow suit + must trump)
        var (isValid, error) = GameService.ValidatePlay(card, hand, trick, game.TrumpSuit, player.Seat);
        if (!isValid)
        {
            await Clients.Caller.SendAsync("Error", error);
            return;
        }

        hand.RemoveAt(cardIndex);
        trick.Add(new TrickPlay(player.Seat, card));

        await Clients.Group(lobbyId).SendAsync("CardPlayed", new { Seat = player.Seat, Card = card });

        if (trick.Count == 4)
        {
            // Determine trick winner
            var trickCards = trick.Select(t => (t.Seat, t.Card)).ToList();
            var winnerSeat = GameService.DetermineTrickWinner(trickCards, game.TrumpSuit);
            var trickPoints = trick.Sum(t => t.Card.Value);
            var winnerTeam = GameService.GetTeam(winnerSeat);

            // Last trick bonus: +1 point
            bool isLastTrick = hands.Values.All(h => h.Count == 0);
            if (isLastTrick)
                trickPoints += 1;

            // Points go into round scores (not game score yet)
            roundScores[winnerTeam] += trickPoints;

            await Clients.Group(lobbyId).SendAsync("TrickComplete", new
            {
                WinnerSeat = winnerSeat,
                WinnerTeam = winnerTeam,
                Points = trickPoints,
                RoundScores = roundScores,
                Scores = scores,
                IsLastTrick = isLastTrick,
                TrickNumber = game.TrickNumber
            });

            trick.Clear();
            game.CurrentPlayerSeat = winnerSeat;
            game.TrickNumber++;

            if (isLastTrick)
            {
                // Round over — only points over 30 count, multiplied by counter
                int team0Earned = Math.Max(0, roundScores[0] - 30) * game.Multiplier;
                int team1Earned = Math.Max(0, roundScores[1] - 30) * game.Multiplier;
                scores[0] += team0Earned;
                scores[1] += team1Earned;

                // Check if a team reached 101
                bool gameOver = scores[0] >= 101 || scores[1] >= 101;

                if (gameOver)
                {
                    game.IsFinished = true;
                    lobby.Status = LobbyStatus.Finished;

                    int winningTeam = scores[0] >= 101 ? 0 : 1;
                    var team0Players = lobby.Players.Where(p => GameService.GetTeam(p.Seat) == 0).Select(p => p.User.Username).ToList();
                    var team1Players = lobby.Players.Where(p => GameService.GetTeam(p.Seat) == 1).Select(p => p.User.Username).ToList();

                    await Clients.Group(lobbyId).SendAsync("GameOver", new
                    {
                        Scores = scores,
                        RoundScores = roundScores,
                        Team0Earned = team0Earned,
                        Team1Earned = team1Earned,
                        WinningTeam = winningTeam,
                        Team0Players = team0Players,
                        Team1Players = team1Players
                    });
                }
                else
                {
                    // Save state before sending RoundOver
                    game.HandsState = GameService.Serialize(hands);
                    game.TrickState = GameService.Serialize(trick);
                    game.ScoresState = GameService.Serialize(scores);
                    game.RoundScoresState = GameService.Serialize(roundScores);
                    await _db.SaveChangesAsync();

                    await Clients.Group(lobbyId).SendAsync("RoundOver", new
                    {
                        Scores = scores,
                        RoundScores = roundScores,
                        Team0Earned = team0Earned,
                        Team1Earned = team1Earned,
                        Round = game.Round
                    });
                    // Client will call StartNextRound after a delay
                    return;
                }
            }
        }
        else
        {
            game.CurrentPlayerSeat = (game.CurrentPlayerSeat + 1) % 4;
        }

        game.HandsState = GameService.Serialize(hands);
        game.TrickState = GameService.Serialize(trick);
        game.ScoresState = GameService.Serialize(scores);
        game.RoundScoresState = GameService.Serialize(roundScores);

        await _db.SaveChangesAsync();

        if (!game.IsFinished && trick.Count == 0 && !hands.Values.All(h => h.Count == 0))
        {
            await Clients.Group(lobbyId).SendAsync("NextTurn", game.CurrentPlayerSeat);
        }
        else if (!game.IsFinished && trick.Count > 0)
        {
            await Clients.Group(lobbyId).SendAsync("NextTurn", game.CurrentPlayerSeat);
        }
    }

    public async Task StartNextRound(string lobbyId)
    {
        var userId = GetUserId();
        var lobby = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .Include(l => l.Game)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby?.Game == null || lobby.Game.IsFinished) return;

        // Only the host triggers the next round (to avoid duplicates)
        if (lobby.HostId != userId) return;

        var game = lobby.Game;
        game.Round++;
        game.TrickNumber = 1;
        game.DealerSeat = (game.DealerSeat + 1) % 4;
        game.TrumpSuit = -1;
        game.WaitingForTrump = true;
        game.Multiplier = 1;
        game.CounterPhase = 0;

        await _db.SaveChangesAsync();
        await StartNewRound(lobby, game);
    }

    public async Task GetGameState(string lobbyId)
    {
        var userId = GetUserId();
        var lobby = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .Include(l => l.Game)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby?.Game == null) return;

        var game = lobby.Game;
        var player = lobby.Players.FirstOrDefault(p => p.UserId == userId);
        if (player == null) return;

        var scores = GameService.Deserialize<Dictionary<int, int>>(game.ScoresState);
        var roundScores = GameService.Deserialize<Dictionary<int, int>>(game.RoundScoresState);
        var trick = GameService.Deserialize<List<TrickPlay>>(game.TrickState);

        // Send full game state to the requesting client
        await Clients.Caller.SendAsync("GameState", new
        {
            Round = game.Round,
            DealerSeat = game.DealerSeat,
            TrumpSuit = game.TrumpSuit,
            Trump = game.TrumpSuit >= 0 ? GameService.GetSuitName(game.TrumpSuit) : (string?)null,
            CurrentPlayerSeat = game.CurrentPlayerSeat,
            WaitingForTrump = game.WaitingForTrump,
            Scores = scores,
            RoundScores = roundScores,
            CurrentTrick = trick.Select(t => new { t.Seat, t.Card }).ToList(),
            IsFinished = game.IsFinished,
            Multiplier = game.Multiplier,
            CounterPhase = game.CounterPhase
        });

        // Send this player's hand
        if (!string.IsNullOrEmpty(game.HandsState))
        {
            var hands = GameService.Deserialize<Dictionary<int, List<Card>>>(game.HandsState);
            if (hands.ContainsKey(player.Seat))
            {
                await Clients.Caller.SendAsync("MyHand", hands[player.Seat]);
            }
        }
    }

    public async Task SendMessage(string lobbyId, string message)
    {
        await Clients.Group(lobbyId).SendAsync("ChatMessage", GetUsername(), message);
    }

    public async Task ReturnToLobby(string lobbyId)
    {
        var userId = GetUserId();
        var lobby = await _db.Lobbies
            .Include(l => l.Players)
            .Include(l => l.Game)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby == null) return;

        // Only host can reset the lobby
        if (lobby.HostId != userId)
        {
            await Clients.Caller.SendAsync("Error", "Only the host can return to the lobby");
            return;
        }

        // Remove the finished game
        if (lobby.Game != null)
        {
            _db.Games.Remove(lobby.Game);
        }

        lobby.Status = LobbyStatus.Waiting;
        await _db.SaveChangesAsync();

        await Clients.Group(lobbyId).SendAsync("ReturnedToLobby");
    }

    private async Task StartNewRound(Lobby lobby, Game game)
    {
        var lobbyId = lobby.Id.ToString();
        var deck = GameService.Shuffle(GameService.CreateDeck());
        var hands = GameService.Deal(deck);

        game.DeckState = GameService.Serialize(deck);
        game.HandsState = GameService.Serialize(hands);
        game.TrickState = GameService.Serialize(new List<object>());
        game.RoundScoresState = GameService.Serialize(new Dictionary<int, int> { [0] = 0, [1] = 0 });
        game.WaitingForTrump = true;
        game.CurrentPlayerSeat = game.DealerSeat;

        await _db.SaveChangesAsync();

        var scores = GameService.Deserialize<Dictionary<int, int>>(game.ScoresState);

        await Clients.Group(lobbyId).SendAsync("NewRound", new
        {
            Round = game.Round,
            DealerSeat = game.DealerSeat,
            Scores = scores
        });

        // Send each player their hand
        await Clients.Group(lobbyId).SendAsync("HandsDealt", hands);

        // Tell the dealer to choose trump
        await Clients.Group(lobbyId).SendAsync("ChooseTrumpRequest", new
        {
            DealerSeat = game.DealerSeat
        });
    }
}
