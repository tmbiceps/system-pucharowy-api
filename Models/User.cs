using HotChocolate;

namespace TournamentApi.Models;

public class User
{
    public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";

    [GraphQLIgnore]
    public string PasswordHash { get; set; } = "";

    [GraphQLIgnore]
    public List<TournamentParticipant> TournamentParticipants { get; set; } = new();
}
