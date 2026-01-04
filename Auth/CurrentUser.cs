using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace TournamentApi.Auth;

public static class CurrentUser
{
    public static int RequireUserId(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true)
            throw new GraphQLException("Brak autoryzacji (JWT).");

        var sub =
            principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? principal.FindFirstValue("sub")
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(sub, out var id))
            throw new GraphQLException("Nieprawidłowy JWT (brak sub).");

        return id;
    }
}
