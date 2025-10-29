using DailyLifeManager.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog for structured logging
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .CreateLogger();

builder.Services.AddSerilog();

try
{
    Log.Information("Starting Daily Life Manager API");

    // Add controllers
    builder.Services.AddControllers();

    // Add OpenAPI/Swagger
    builder.Services.AddOpenApi();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();

    // Add DbContext
    var dbConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Database connection string not configured");

    builder.Services.AddDbContext<DailyLifeManagerDbContext>(options =>
    {
        options.UseNpgsql(dbConnectionString, npgsqlOptions =>
        {
            npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
        });
    });

    // Add OAuth and Token Management services
    builder.Services.Configure<DailyLifeManager.Core.Models.Configuration.OAuthOptions>(
        builder.Configuration.GetSection("OAuth"));
    builder.Services.AddMemoryCache(); // Required for OAuthStateManager
    builder.Services.AddSingleton<DailyLifeManager.Infrastructure.Services.IEncryptionService,
        DailyLifeManager.Infrastructure.Services.EncryptionService>();
    builder.Services.AddSingleton<DailyLifeManager.Infrastructure.Auth.OAuthStateManager>();
    builder.Services.AddHttpClient(); // Required for OAuth services

    // Register OAuth service implementations
    builder.Services.AddScoped<DailyLifeManager.Core.Interfaces.Services.IOAuthService,
        DailyLifeManager.Infrastructure.Services.OAuth.GoogleOAuthService>();
    builder.Services.AddScoped<DailyLifeManager.Core.Interfaces.Services.IOAuthService,
        DailyLifeManager.Infrastructure.Services.OAuth.TodoistOAuthService>();

    // Register OAuth service factory and token manager
    builder.Services.AddScoped<DailyLifeManager.Core.Interfaces.Services.IOAuthServiceFactory,
        DailyLifeManager.Infrastructure.Services.OAuthServiceFactory>();
    builder.Services.AddScoped<DailyLifeManager.Core.Interfaces.Services.ITokenManager,
        DailyLifeManager.Infrastructure.Services.TokenManager>();

    // Add CORS (configure based on your needs)
    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
        {
            policy.AllowAnyOrigin()
                  .AllowAnyMethod()
                  .AllowAnyHeader();
        });
    });

    var app = builder.Build();

    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();
    app.UseCors();
    app.UseAuthorization();
    app.MapControllers();

    Log.Information("API configured successfully");

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "API terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();
}
