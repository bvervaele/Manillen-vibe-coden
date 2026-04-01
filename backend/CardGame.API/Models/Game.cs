namespace CardGame.API.Models;

public class Game
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LobbyId { get; set; }
    public Lobby Lobby { get; set; } = null!;

    public string DeckState { get; set; } = string.Empty; // JSON serialized deck
    public string HandsState { get; set; } = string.Empty; // JSON serialized hands
    public string TrickState { get; set; } = string.Empty; // JSON serialized current trick
    public string ScoresState { get; set; } = string.Empty; // JSON serialized scores

    public int CurrentPlayerSeat { get; set; }
    public int TrumpSuit { get; set; } // 0=Hearts,1=Diamonds,2=Clubs,3=Spades
    public int Round { get; set; } = 1;
    public bool IsFinished { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
}
