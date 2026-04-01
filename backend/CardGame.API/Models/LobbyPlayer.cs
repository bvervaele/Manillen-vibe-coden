namespace CardGame.API.Models;

public class LobbyPlayer
{
    public Guid LobbyId { get; set; }
    public Lobby Lobby { get; set; } = null!;

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public int Seat { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
}
