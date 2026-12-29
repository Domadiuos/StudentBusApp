using Microsoft.AspNetCore.HttpOverrides;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Models;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddScoped<IQrTokenService, QrTokenService>();
builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<IQrImageService, QrImageService>();
builder.Services.AddScoped<IStudentExcelParser, StudentExcelParser>();

builder.Services.AddAuthentication("SessionToken")
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, SessionTokenAuthHandler>("SessionToken", null);
builder.Services.AddAuthorization();
builder.Services.AddHostedService<SessionCleanupService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddHostedService<StaleTripCloser>();

var app = builder.Build();

var forwardedOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};

// Keep the framework's default trusted proxy/network list. Only add explicitly
// configured proxy IPs; never trust every sender of X-Forwarded-* headers.
var trustedProxyIps = builder.Configuration
    .GetSection("ForwardedHeaders:KnownProxies")
    .Get<string[]>() ?? [];

foreach (var proxyIp in trustedProxyIps)
{
    if (!IPAddress.TryParse(proxyIp, out var address))
        throw new InvalidOperationException($"Invalid ForwardedHeaders:KnownProxies entry: '{proxyIp}'.");

    forwardedOptions.KnownProxies.Add(address);
}

app.UseForwardedHeaders(forwardedOptions);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Apply pending migrations automatically on startup (fine for MVP / pilot;
// revisit for a proper release pipeline later).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

if (args.Length > 0 && args[0] == "seed-admin")
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

    Console.Write("Username: ");
    var username = (Console.ReadLine() ?? "").Trim();

    if (string.IsNullOrWhiteSpace(username))
    {
        Console.WriteLine("Username can't be empty. Aborting.");
        return;
    }

    if (await db.Supervisors.AnyAsync(s => s.Username == username))
    {
        Console.WriteLine($"Username '{username}' already exists. Aborting.");
        return;
    }

    Console.Write("Full name: ");
    var name = (Console.ReadLine() ?? "").Trim();

    Console.Write("Phone: ");
    var phone = (Console.ReadLine() ?? "").Trim();

    Console.Write("Password: ");
    var password = ReadPasswordMasked();

    if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
    {
        Console.WriteLine("Password must be at least 8 characters. Aborting.");
        return;
    }

    var admin = new Supervisor
    {
        Name = name,
        Phone = phone,
        Username = username,
        PasswordHash = hasher.Hash(password),
        Active = true,
        Role = SupervisorRole.Admin
    };

    db.Supervisors.Add(admin);
    await db.SaveChangesAsync();

    Console.WriteLine($"Admin '{username}' created with id {admin.Id}.");
    return;
}

app.Run();

static string ReadPasswordMasked()
{
    var password = new System.Text.StringBuilder();
    ConsoleKeyInfo key;
    do
    {
        key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Backspace && password.Length > 0)
        {
            password.Length--;
            Console.Write("\b \b");
        }
        else if (!char.IsControl(key.KeyChar))
        {
            password.Append(key.KeyChar);
            Console.Write("*");
        }
    } while (key.Key != ConsoleKey.Enter);
    Console.WriteLine();
    return password.ToString();
}
