using System.Security.Claims;
using CardGame.API.Data;
using CardGame.API.Dtos;
using CardGame.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardGame.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LobbyController : ControllerBase
{
    private readonly AppDbContext _db;

    public LobbyController(AppDbContext db)
    {
        _db = db;
    }

    private Guid GetUserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<List<LobbyResponse>>> GetLobbies()
    {
        var lobbies = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .Where(l => l.Status == LobbyStatus.Waiting && !l.IsPrivate)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();

        return Ok(lobbies.Select(MapLobby));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<LobbyResponse>> GetLobby(Guid id)
    {
        var lobby = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .FirstOrDefaultAsync(l => l.Id == id);

        if (lobby == null) return NotFound();
        return Ok(MapLobby(lobby));
    }

    [HttpPost]
    public async Task<ActionResult<LobbyResponse>> CreateLobby(LobbyCreateRequest req)
    {
        var userId = GetUserId();
        var code = GenerateCode();

        var lobby = new Lobby
        {
            Name = req.Name,
            Code = code,
            HostId = userId,
            IsPrivate = req.IsPrivate
        };

        lobby.Players.Add(new LobbyPlayer { UserId = userId, Seat = 0 });

        _db.Lobbies.Add(lobby);
        await _db.SaveChangesAsync();

        var result = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .FirstAsync(l => l.Id == lobby.Id);

        return Ok(MapLobby(result));
    }

    [HttpPost("join/{code}")]
    public async Task<ActionResult<LobbyResponse>> JoinLobby(string code)
    {
        var userId = GetUserId();

        var lobby = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .FirstOrDefaultAsync(l => l.Code == code);

        if (lobby == null) return NotFound("Lobby not found");
        if (lobby.Status != LobbyStatus.Waiting) return BadRequest("Game already started");
        if (lobby.Players.Count >= 4) return BadRequest("Lobby is full");
        if (lobby.Players.Any(p => p.UserId == userId)) return Ok(MapLobby(lobby));

        var nextSeat = Enumerable.Range(0, 4).First(s => !lobby.Players.Any(p => p.Seat == s));
        lobby.Players.Add(new LobbyPlayer { UserId = userId, Seat = nextSeat });
        await _db.SaveChangesAsync();

        // Reload with User navigation properties populated
        var result = await _db.Lobbies
            .Include(l => l.Players).ThenInclude(p => p.User)
            .FirstAsync(l => l.Id == lobby.Id);

        return Ok(MapLobby(result));
    }

    [HttpPost("{id}/leave")]
    public async Task<ActionResult> LeaveLobby(Guid id)
    {
        var userId = GetUserId();
        var lobby = await _db.Lobbies
            .Include(l => l.Players)
            .FirstOrDefaultAsync(l => l.Id == id);

        if (lobby == null) return NotFound();

        var player = lobby.Players.FirstOrDefault(p => p.UserId == userId);
        if (player == null) return NotFound();

        lobby.Players.Remove(player);

        if (lobby.Players.Count == 0)
        {
            _db.Lobbies.Remove(lobby);
        }
        else if (lobby.HostId == userId)
        {
            lobby.HostId = lobby.Players.First().UserId;
        }

        await _db.SaveChangesAsync();
        return Ok();
    }

    private static LobbyResponse MapLobby(Lobby l) => new(
        l.Id, l.Name, l.Code, l.HostId, l.Status.ToString(),
        l.Players.Select(p => new PlayerResponse(p.UserId, p.User.Username, p.Seat)).ToList()
    );

    private static string GenerateCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var rng = new Random();
        return new string(Enumerable.Range(0, 6).Select(_ => chars[rng.Next(chars.Length)]).ToArray());
    }
}
