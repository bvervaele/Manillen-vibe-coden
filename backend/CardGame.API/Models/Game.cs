namespace CardGame.API.Models;

public class Game
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LobbyId { get; set; }
    public Lobby Lobby { get; set; } = null!;

    public string DeckState { get; set; } = string.Empty;
    public string HandsState { get; set; } = string.Empty;
    public string TrickState { get; set; } = string.Empty;
    public string ScoresState { get; set; } = string.Empty; // JSON: { "0": totalGameScore, "1": totalGameScore }
    public string RoundScoresState { get; set; } = string.Empty; // JSON: { "0": roundPoints, "1": roundPoints }

    public int CurrentPlayerSeat { get; set; }
    public int TrumpSuit { get; set; } // 0=Hearts,1=Diamonds,2=Clubs,3=Spades
    public int TrumpChosenBy { get; set; } = -1; // -1 = not yet chosen
    public int DealerSeat { get; set; }
    public int Round { get; set; } = 1;
    public int TrickNumber { get; set; } = 1;
    public bool IsFinished { get; set; }
    public bool WaitingForTrump { get; set; }
    public int Multiplier { get; set; } = 1;
    public int CounterPhase { get; set; } // 0=none, 1=waiting for opponent counter, 2=waiting for partner counter-back
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
}
