namespace CardGame.API.Dtos;

public record RegisterRequest(string Username, string Email, string Password);
public record LoginRequest(string Email, string Password);
public record AuthResponse(string Token, string Username, Guid UserId);
public record LobbyCreateRequest(string Name, bool IsPrivate = false);
public record LobbyResponse(Guid Id, string Name, string Code, Guid HostId, string Status, List<PlayerResponse> Players);
public record PlayerResponse(Guid UserId, string Username, int Seat);
public record PlayCardRequest(string Card);
