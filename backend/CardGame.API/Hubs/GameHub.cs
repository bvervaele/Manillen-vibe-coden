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
        await Clients.Group(lobbyId).SendAsync("PlayerJoined", GetUsername());

        var lobby = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .FirstOrDefaultAsync(l => l.Id == Guid.Parse(lobbyId));

        if (lobby != null)
        {
            var players = lobby.Players.Select(p => new { p.UserId, p.User.Username, p.Seat }).ToList();
            await Clients.Caller.SendAsync("LobbyState", new { lobby.Id, lobby.Name, lobby.Code, lobby.HostId, Status = lobby.Status.ToString(), Players = players });
        }
    }

    public async Task LeaveLobby(string lobbyId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, lobbyId);
        await Clients.Group(lobbyId).SendAsync("PlayerLeft", GetUsername());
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

        var deck = GameService.Shuffle(GameService.CreateDeck());
        var hands = GameService.Deal(deck);
        var rng = new Random();

        var game = new Game
        {
            LobbyId = lobby.Id,
            DeckState = GameService.Serialize(deck),
            HandsState = GameService.Serialize(hands),
            TrickState = GameService.Serialize(new List<object>()),
            ScoresState = GameService.Serialize(new Dictionary<int, int> { [0] = 0, [1] = 0, [2] = 0, [3] = 0 }),
            CurrentPlayerSeat = 0,
            TrumpSuit = rng.Next(4)
        };

        lobby.Status = LobbyStatus.InGame;
        _db.Games.Add(game);
        await _db.SaveChangesAsync();

        var trumpNames = new[] { "Hearts", "Diamonds", "Clubs", "Spades" };
        await Clients.Group(lobbyId).SendAsync("GameStarted", new
        {
            GameId = game.Id,
            Trump = trumpNames[game.TrumpSuit],
            CurrentPlayerSeat = game.CurrentPlayerSeat
        });

        // Send each player their hand individually
        foreach (var player in lobby.Players)
        {
            var hand = hands[player.Seat];
            // We'll broadcast hands and let frontend filter by seat
        }

        await Clients.Group(lobbyId).SendAsync("HandsDealt", hands);
    }

    public async Task PlayCard(string lobbyId, string cardJson)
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
        if (player == null || player.Seat != game.CurrentPlayerSeat)
        {
            await Clients.Caller.SendAsync("Error", "Not your turn");
            return;
        }

        var card = GameService.Deserialize<Card>(cardJson);
        var hands = GameService.Deserialize<Dictionary<int, List<Card>>>(game.HandsState);
        var trick = GameService.Deserialize<List<TrickPlay>>(game.TrickState);
        var scores = GameService.Deserialize<Dictionary<int, int>>(game.ScoresState);

        var hand = hands[player.Seat];
        var cardIndex = hand.FindIndex(c => c.Suit == card.Suit && c.Rank == card.Rank);
        if (cardIndex == -1)
        {
            await Clients.Caller.SendAsync("Error", "Card not in hand");
            return;
        }

        // Validate: must follow lead suit if possible
        if (trick.Count > 0)
        {
            var leadSuit = trick[0].Card.Suit;
            if (card.Suit != leadSuit && hand.Any(c => c.Suit == leadSuit))
            {
                await Clients.Caller.SendAsync("Error", "Must follow lead suit");
                return;
            }
        }

        hand.RemoveAt(cardIndex);
        trick.Add(new TrickPlay(player.Seat, card));

        await Clients.Group(lobbyId).SendAsync("CardPlayed", new { Seat = player.Seat, Card = card });

        if (trick.Count == 4)
        {
            var trickCards = trick.Select(t => (t.Seat, t.Card)).ToList();
            var winnerSeat = GameService.DetermineTrickWinner(trickCards, game.TrumpSuit);
            var trickPoints = trick.Sum(t => t.Card.Value);
            scores[winnerSeat] += trickPoints;

            await Clients.Group(lobbyId).SendAsync("TrickComplete", new
            {
                WinnerSeat = winnerSeat,
                Points = trickPoints,
                Scores = scores
            });

            trick.Clear();
            game.CurrentPlayerSeat = winnerSeat;

            // Check if round is over (all cards played)
            if (hands.Values.All(h => h.Count == 0))
            {
                game.IsFinished = true;
                lobby.Status = LobbyStatus.Finished;

                await Clients.Group(lobbyId).SendAsync("GameOver", new { Scores = scores });
            }
        }
        else
        {
            game.CurrentPlayerSeat = (game.CurrentPlayerSeat + 1) % 4;
        }

        game.HandsState = GameService.Serialize(hands);
        game.TrickState = GameService.Serialize(trick);
        game.ScoresState = GameService.Serialize(scores);

        await _db.SaveChangesAsync();

        if (!game.IsFinished)
        {
            await Clients.Group(lobbyId).SendAsync("NextTurn", game.CurrentPlayerSeat);
        }
    }

    public async Task SendMessage(string lobbyId, string message)
    {
        await Clients.Group(lobbyId).SendAsync("ChatMessage", GetUsername(), message);
    }
}

record TrickPlay(int Seat, Card Card);
