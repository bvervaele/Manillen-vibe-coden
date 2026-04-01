using CardGame.API.Models;
using Microsoft.EntityFrameworkCore;

namespace CardGame.API.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Lobby> Lobbies => Set<Lobby>();
    public DbSet<LobbyPlayer> LobbyPlayers => Set<LobbyPlayer>();
    public DbSet<Game> Games => Set<Game>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasKey(u => u.Id);
            e.HasIndex(u => u.Username).IsUnique();
            e.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<Lobby>(e =>
        {
            e.HasKey(l => l.Id);
            e.HasIndex(l => l.Code).IsUnique();
        });

        modelBuilder.Entity<LobbyPlayer>(e =>
        {
            e.HasKey(lp => new { lp.LobbyId, lp.UserId });
            e.HasOne(lp => lp.Lobby).WithMany(l => l.Players).HasForeignKey(lp => lp.LobbyId);
            e.HasOne(lp => lp.User).WithMany(u => u.LobbyPlayers).HasForeignKey(lp => lp.UserId);
        });

        modelBuilder.Entity<Game>(e =>
        {
            e.HasKey(g => g.Id);
            e.HasOne(g => g.Lobby).WithOne(l => l.Game).HasForeignKey<Game>(g => g.LobbyId);
        });
    }
}
