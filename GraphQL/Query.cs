using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TournamentApi.Auth;
using TournamentApi.Data;
using TournamentApi.Models;

namespace TournamentApi.GraphQL;

public class Query
{
    public IQueryable<User> Users([Service] AppDbContext db) => db.Users.AsNoTracking();

    public IQueryable<Tournament> Tournaments([Service] AppDbContext db) =>
        db.Tournaments.AsNoTracking();

    public Task<Tournament?> Tournament(int id, [Service] AppDbContext db) =>
        db.Tournaments.AsNoTracking()
            .Include(t => t.Bracket)
            .FirstOrDefaultAsync(t => t.Id == id);

 public async Task<List<Match>> MyMatches(ClaimsPrincipal claims, [Service] AppDbContext db)
    {
        var userId = CurrentUser.RequireUserId(claims);

        return await db.Matches.AsNoTracking()
            .Include(m => m.Player1)
            .Include(m => m.Player2)
            .Include(m => m.Winner)
            .Where(m => m.Player1Id == userId || m.Player2Id == userId)
            .OrderBy(m => m.Round).ThenBy(m => m.Id)
            .ToListAsync();
    }
}
