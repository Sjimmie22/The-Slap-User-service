using Prometheus;
// using Consul;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Hosting.Server;
using System.Net;
using RabbitMQ.Client;
using userService.Services;
using Sentry;
using Microsoft.EntityFrameworkCore;
using userService.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// -------------------
// SENTRY (NIEUW - ACTIEF)
// -------------------
builder.WebHost.UseSentry(o =>
{
    o.Dsn = Environment.GetEnvironmentVariable("SENTRY_DSN") ??
            "https://207585b538292261975401c56eeea594@o4509486496808960.ingest.de.sentry.io/4509486499299408";
    o.Debug = true; // Zet uit in productie
    o.TracesSampleRate = 1.0; // Verlagen in productie
});

// Voeg controllers en API-documentatie toe
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// -------------------
// PROMETHEUS (GEACTIVEERD)
// -------------------
builder.Services.AddSingleton<CollectorRegistry>(Prometheus.Metrics.DefaultRegistry);
builder.Services.AddMetricServer(options => { });

// -------------------
// ENTITY FRAMEWORK CORE + MYSQL (NIEUW - ACTIEF)
// -------------------
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        new MySqlServerVersion(new Version(8, 0, 36)) // Pas aan indien nodig
    )
);

// -------------------
// JWT AUTHENTICATIE (NIEUW - ACTIEF)
// -------------------
var jwtKey = Encoding.UTF8.GetBytes("SuperSecretJwtToken");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false; // Zet op true in productie
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = "TheSlapBackend",
        ValidAudience = "TheSlapFrontend",
        IssuerSigningKey = new SymmetricSecurityKey(jwtKey)
    };
});

builder.Services.AddAuthorization();

// -------------------
// CONSUL (GEDEACTIVEERD)
// -------------------
// builder.Services.AddSingleton<IConsulClient, ConsulClient>(p => new ConsulClient(consulConfig =>
// {
//     consulConfig.Address = new Uri("http://consul:8500");
// }));

// -------------------
// RABBITMQ (ACTIEF)
// -------------------
builder.Services.AddSingleton<IConnection>(sp =>
{
    var factory = new ConnectionFactory
    {
        HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost",
        Port = int.Parse(Environment.GetEnvironmentVariable("RABBITMQ_PORT") ?? "5672")
    };

    return factory.CreateConnectionAsync().GetAwaiter().GetResult();
});

builder.Services.AddSingleton<IChannel>(sp =>
{
    var connection = sp.GetRequiredService<IConnection>();
    return connection.CreateChannelAsync().GetAwaiter().GetResult();
});

builder.Services.AddSingleton<RabbitMqListenerService>();

var app = builder.Build();

// -------------------
// DATABASE MIGRATIES BINNEN K8S (ACTIEF)
// -------------------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        db.Database.Migrate(); // Voert migraties alleen uit als nodig
        Console.WriteLine("Database migrated successfully.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Database migration failed: {ex.Message}");
        throw;
    }
}

// -------------------
// RabbitMQ Listener (ACTIEF)
// -------------------
var rabbitMqListener = app.Services.GetRequiredService<RabbitMqListenerService>();
rabbitMqListener.StartListening();

// Health Check Endpoint
app.MapGet("/health", () => Results.Ok("Healthy"));

// Middleware pipeline
app.UseSwagger();
app.UseSwaggerUI();
app.UseHttpsRedirection();

// -------------------
// AUTHENTICATIE EN AUTORISATIE (JWT)
// -------------------
app.UseAuthentication(); // <--- MOET VOOR UseAuthorization()
app.UseAuthorization();

app.MapControllers();

// -------------------
// Prometheus middleware (GEACTIVEERD)
// -------------------
app.UseMetricServer();
app.UseHttpMetrics();

app.Run();
