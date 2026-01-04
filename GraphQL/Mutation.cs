using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TournamentApi.Auth;
using TournamentApi.Data;
using TournamentApi.Models;

namespace TournamentApi.GraphQL;

public record AuthPayload(string Token, User User);

public class Mutation
{

    public async Task<User> Register(
        string firstName,
        string lastName,
        string email,
        string password,
        [Service] AppDbContext db)
    {
        email = email.Trim().ToLowerInvariant();

        if (await db.Users.AnyAsync(u => u.Email == email))
            throw new GraphQLException("Email jest już zajęty.");

        var user = new User
        {
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Email = email,
            PasswordHash = PasswordHasher.Hash(password)
        };

        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public async Task<AuthPayload> Login(
        string email,
        string password,
        [Service] AppDbContext db,
        [Service] JwtTokenService jwt)
    {
        email = email.Trim().ToLowerInvariant();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user is null || !PasswordHasher.Verify(password, user.PasswordHash))
            throw new GraphQLException("Błędny email lub hasło.");

        return new AuthPayload(jwt.CreateToken(user), user);
    }


    public async Task<Tournament> CreateTournament(
        string name,
        DateTime startDate,
        [Service] AppDbContext db)
    {
        var t = new Tournament
        {
            Name = name.Trim(),
            StartDate = startDate,
            Status = "Draft"
        };

        db.Tournaments.Add(t);
        await db.SaveChangesAsync();
        return t;
    }

    public async Task<Tournament> AddParticipant(
        int tournamentId,
        int userId,
        [Service] AppDbContext db)
    {
        var t = await db.Tournaments
            .Include(x => x.Participants)
            .FirstOrDefaultAsync(x => x.Id == tournamentId)
            ?? throw new GraphQLException("Nie znaleziono turnieju.");

        if (t.Status != "Draft")
            throw new GraphQLException("Nie można dodawać uczestników po starcie.");

        if (!await db.Users.AnyAsync(u => u.Id == userId))
            throw new GraphQLException("Nie znaleziono użytkownika.");

        var exists = await db.TournamentParticipants
            .AnyAsync(tp => tp.TournamentId == tournamentId && tp.UserId == userId);

        if (!exists)
        {
            db.TournamentParticipants.Add(new TournamentParticipant
            {
                TournamentId = tournamentId,
                UserId = userId
            });
            await db.SaveChangesAsync();
        }

        return t;
    }


    public async Task<Tournament> StartTournament(
        int tournamentId,
        [Service] AppDbContext db)
    {
        var t = await db.Tournaments
            .Include(x => x.Participants).ThenInclude(tp => tp.User)
            .Include(x => x.Bracket).ThenInclude(b => b!.Matches)
            .FirstOrDefaultAsync(x => x.Id == tournamentId)
            ?? throw new GraphQLException("Nie znaleziono turnieju.");

        if (t.Status != "Draft")
            throw new GraphQLException("Turniej już wystartował lub jest zakończony.");

        var participantIds = t.Participants.Select(p => p.UserId).ToList();
        if (participantIds.Count < 2)
            throw new GraphQLException("Wymagane min. 2 osoby.");

        t.Status = "InProgress";

        if (t.Bracket is null)
        {
            var b = new Bracket { TournamentId = t.Id };
            db.Brackets.Add(b);
            await db.SaveChangesAsync();

            await GenerateBracketInternal(b.Id, participantIds, db);
        }
        else if (!t.Bracket.Matches.Any())
        {
            await GenerateBracketInternal(t.Bracket.Id, participantIds, db);
        }

        await db.SaveChangesAsync();
        return t;
    }

    public async Task<Tournament> FinishTournament(
        int tournamentId,
        [Service] AppDbContext db)
    {
        var t = await db.Tournaments.FirstOrDefaultAsync(x => x.Id == tournamentId)
            ?? throw new GraphQLException("Nie znaleziono turnieju.");

        t.Status = "Finished";
        await db.SaveChangesAsync();
        return t;
    }

 public async Task<Bracket> GenerateBracket(
        int bracketId,
        List<int> participantIds,
        [Service] AppDbContext db)
    {
        return await GenerateBracketInternal(bracketId, participantIds, db);
    }

    private static async Task<Bracket> GenerateBracketInternal(
        int bracketId,
        List<int> participantIds,
        AppDbContext db)
    {
        var bracket = await db.Brackets
            .Include(b => b.Matches)
            .FirstOrDefaultAsync(b => b.Id == bracketId)
            ?? throw new GraphQLException("Nie znaleziono drabinki.");

        if (bracket.Matches.Any())
            throw new GraphQLException("Drabinka już wygenerowana.");

        participantIds = participantIds.Distinct().ToList();
        if (participantIds.Count < 2)
            throw new GraphQLException("Wymagane min. 2 osoby.");

        var rnd = new Random();
        participantIds = participantIds.OrderBy(_ => rnd.Next()).ToList();

        for (int i = 0; i < participantIds.Count; i += 2)
        {
            var p1 = participantIds[i];
            int? p2 = (i + 1 < participantIds.Count) ? participantIds[i + 1] : null;

            bracket.Matches.Add(new Match
            {
                Round = 1,
                Player1Id = p1,
                Player2Id = p2,
                WinnerId = p2 is null ? p1 : null
            });
        }

        await db.SaveChangesAsync();
        return bracket;
    }

    public async Task<List<Match>> GetMatchesForRound(
        int bracketId,
        int round,
        [Service] AppDbContext db)
    {
        return await db.Matches.AsNoTracking()
            .Include(m => m.Player1)
            .Include(m => m.Player2)
            .Include(m => m.Winner)
            .Where(m => m.BracketId == bracketId && m.Round == round)
            .OrderBy(m => m.Id)
            .ToListAsync();
    }

    public async Task<Match> PlayMatch(
        int matchId,
        int winnerUserId,
        [Service] AppDbContext db)
    {
        var match = await db.Matches
            .FirstOrDefaultAsync(m => m.Id == matchId)
            ?? throw new GraphQLException("Nie znaleziono meczu.");

        if (match.WinnerId is not null)
            throw new GraphQLException("Mecz już jest rozegrany.");

        if (match.Player1Id != winnerUserId && match.Player2Id != winnerUserId)
            throw new GraphQLException("Zwycięzca musi być jednym z graczy meczu.");

        match.WinnerId = winnerUserId;
        await db.SaveChangesAsync();
        return match;
    }
}
