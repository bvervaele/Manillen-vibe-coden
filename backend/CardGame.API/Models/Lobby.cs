namespace CardGame.API.Models;

public enum LobbyStatus
{
    Waiting,
    InGame,
    Finished
}

public class Lobby
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public Guid HostId { get; set; }
    public bool IsPrivate { get; set; }
    public LobbyStatus Status { get; set; } = LobbyStatus.Waiting;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<LobbyPlayer> Players { get; set; } = new List<LobbyPlayer>();
    public Game? Game { get; set; }
}
