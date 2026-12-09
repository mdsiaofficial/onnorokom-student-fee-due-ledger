using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Endpoints;
using StudentFeeLedger.Api.Infrastructure.Caching;
using StudentFeeLedger.Api.Infrastructure.Database;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using StudentFeeLedger.Api.Middleware;
using StudentFeeLedger.Api.Validation;

var builder = WebApplication.CreateBuilder(args);

// 1. ProblemDetails & Exception Handling
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();

// 2. JSON Options
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// 3. CORS — only the origins listed in CORS_ALLOWED_ORIGINS (comma-separated) may call the API
var allowedOrigins = (builder.Configuration["CORS_ALLOWED_ORIGINS"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

if (allowedOrigins.Length == 0)
{
    allowedOrigins = ["http://localhost:3000"];
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders("Date", "Idempotent-Replayed");
    });
});

// 4. Database Context
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var connectionString = config.GetConnectionString("Default");
    options.UseNpgsql(connectionString)
           .UseSnakeCaseNamingConvention();
});

// 5. Validation
builder.Services.AddValidatorsFromAssemblyContaining<CreateBranchRequestValidator>();

// 5b. Cache — Redis when REDIS_CONNECTION_STRING is set, in-memory otherwise (tests, local runs without Redis).
//     Only the branch/program lists are cached; money, receipts and locks always live in PostgreSQL.
var redisConnection = builder.Configuration["REDIS_CONNECTION_STRING"];
if (string.IsNullOrWhiteSpace(redisConnection))
{
    builder.Services.AddDistributedMemoryCache();
}
else
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        var redisOptions = StackExchange.Redis.ConfigurationOptions.Parse(redisConnection);
        redisOptions.AbortOnConnectFail = false;
        redisOptions.ConnectTimeout = 1000;
        redisOptions.SyncTimeout = 1000;
        redisOptions.AsyncTimeout = 1000;
        options.ConfigurationOptions = redisOptions;
        options.InstanceName = "student-fee-ledger:";
    });
}
builder.Services.AddSingleton<CatalogCache>();

// 6. Application Services
builder.Services.AddScoped<IBranchService, BranchService>();
builder.Services.AddScoped<IProgramService, ProgramService>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IReportService, ReportService>();

// 7. Background Services — none; every instance is stateless.

// 8. Swagger / OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.Logger.LogInformation("CORS allowed origins: {Origins}", string.Join(", ", allowedOrigins));

// 9. Startup Migrations and Demo Data Seeder
if (!app.Environment.IsEnvironment("Testing"))
{
    try
    {
        await DatabaseMigrator.MigrateAndSeedAsync(app.Services, app.Configuration, app.Logger);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Failed to run migrations and seeder on startup.");
        if (!app.Environment.IsDevelopment())
        {
            throw;
        }
    }
}

// 10. Middleware Pipeline
app.UseExceptionHandler();
app.UseCors("AllowFrontend");

// Swagger always enabled
app.UseSwagger();
app.UseSwaggerUI();

// Startup informational banner with both URLs
app.Lifetime.ApplicationStarted.Register(() =>
{
    var hostName = System.Net.Dns.GetHostName();
    var ipAddresses = System.Net.Dns.GetHostAddresses(hostName)
        .Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        .Select(a => a.ToString())
        .ToList();

    app.Logger.LogInformation("=================================================");
    app.Logger.LogInformation("  Student Fee Ledger Backend API is live!");
    app.Logger.LogInformation("  ➜ Local:   http://localhost:8080");
    foreach (var ip in ipAddresses)
    {
        app.Logger.LogInformation("  ➜ Network: http://{Ip}:8080", ip);
    }
    app.Logger.LogInformation("  ➜ Swagger: http://localhost:8080/swagger");
    app.Logger.LogInformation("=================================================");
});

// 11. Map Endpoints
app.MapBranchEndpoints();
app.MapProgramEndpoints();
app.MapStudentEndpoints();
app.MapPaymentEndpoints();
app.MapHealthEndpoints();

app.Run();

public partial class Program { }
