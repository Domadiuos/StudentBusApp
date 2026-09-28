using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StudentBusApp.Api.Data;

namespace StudentBusApp.Api.Services;

public class SessionTokenAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string TokenClaimType = "SessionToken";

    private readonly AppDbContext _db;

    public SessionTokenAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        AppDbContext db)
        : base(options, logger, encoder)
    {
        _db = db;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var authHeader))
            return AuthenticateResult.NoResult();

        var headerValue = authHeader.ToString();
        if (!headerValue.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var token = headerValue["Bearer ".Length..].Trim();
        if (string.IsNullOrWhiteSpace(token))
            return AuthenticateResult.Fail("Empty token.");

        var session = await _db.Sessions
            .Include(s => s.Supervisor)
            .FirstOrDefaultAsync(s => s.Token == token);

        if (session is null)
            return AuthenticateResult.Fail("Invalid token.");

        if (session.RevokedAt is not null)
            return AuthenticateResult.Fail("Session revoked.");

        if (session.ExpiresAt <= DateTime.UtcNow)
            return AuthenticateResult.Fail("Session expired.");

        if (session.Supervisor is null || !session.Supervisor.Active)
            return AuthenticateResult.Fail("Supervisor inactive.");

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, session.SupervisorId.ToString()),
            new Claim(ClaimTypes.Name, session.Supervisor.Username),
            new Claim(ClaimTypes.Role, session.Supervisor.Role.ToString()),
            new Claim(TokenClaimType, token)
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }
}
