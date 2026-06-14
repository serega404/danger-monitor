using System.Text.Json.Serialization;
using DangerMonitor.Api.Classification;
using DangerMonitor.Api.Configuration;
using DangerMonitor.Api.Persistence;
using DangerMonitor.Api.Processing;
using DangerMonitor.Api.Security;
using DangerMonitor.Api.State;
using DangerMonitor.Api.Telegram;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var isOpenApiGeneration = AppDomain.CurrentDomain.GetAssemblies()
    .Any(assembly => assembly.GetName().Name == "GetDocument.Insider");

builder.Services.Configure<TelegramOptions>(builder.Configuration.GetSection("Telegram"));
builder.Services.Configure<DatabaseOptions>(builder.Configuration.GetSection("Database"));
builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection("Llm"));
builder.Services.Configure<AdminAuthOptions>(builder.Configuration.GetSection("AdminAuth"));
builder.Services.Configure<ClassificationOptions>(builder.Configuration.GetSection("Classification"));

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.SnakeCaseLower));
    });

builder.Services.AddDbContext<DangerMonitorDbContext>(options =>
{
    var connectionString = builder.Configuration.GetValue<string>("Database:ConnectionString") ?? "Data Source=danger-monitor.db";
    options.UseSqlite(connectionString);
});

builder.Services.AddHttpClient();
builder.Services.AddSingleton<AlgorithmicClassifier>();
builder.Services.AddScoped<IThreatStateManager, ThreatStateManager>();
builder.Services.AddScoped<MessageProcessingService>();
builder.Services.AddScoped<ILlmClassifier>(sp =>
{
    var llmOptions = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<LlmOptions>>().Value;
    return llmOptions.Enabled
        ? ActivatorUtilities.CreateInstance<OpenAiCompatibleLlmClassifier>(sp)
        : new DisabledLlmClassifier();
});
if (!isOpenApiGeneration)
{
    builder.Services.AddHostedService<TelegramIngestionService>();
}

builder.Services.AddAuthentication("Basic")
    .AddScheme<AuthenticationSchemeOptions, BasicAuthenticationHandler>("Basic", null);
builder.Services.AddAuthorization();

builder.Services.AddOpenApi();

var app = builder.Build();

if (!isOpenApiGeneration)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<DangerMonitorDbContext>();
    db.Database.Migrate();
}

app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
