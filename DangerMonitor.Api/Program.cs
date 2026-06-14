using System.Text.Json.Serialization;
using DangerMonitor.Api.Classification;
using DangerMonitor.Api.Configuration;
using DangerMonitor.Api.Persistence;
using DangerMonitor.Api.Processing;
using DangerMonitor.Api.Security;
using DangerMonitor.Api.State;
using DangerMonitor.Api.Telegram;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddHostedService<TelegramIngestionService>();

builder.Services.AddAuthentication("Basic")
    .AddScheme<AuthenticationSchemeOptions, BasicAuthenticationHandler>("Basic", null);
builder.Services.AddAuthorization();

builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_0;
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["BasicAuth"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "basic",
            Description = "HTTP Basic authentication for admin HTML endpoints."
        };

        return Task.CompletedTask;
    });
    options.AddOperationTransformer((operation, context, _) =>
    {
        var requiresAuthorization = context.Description.ActionDescriptor.EndpointMetadata
            .OfType<AuthorizeAttribute>()
            .Any();

        if (requiresAuthorization)
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("BasicAuth", context.Document)] = []
            });
        }

        return Task.CompletedTask;
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DangerMonitorDbContext>();
    db.Database.Migrate();
}

app.MapOpenApi();
app.MapGet("/swagger", () => Results.Redirect("/swagger/index.html", permanent: false))
    .ExcludeFromDescription();
app.MapGet("/swagger/index.html", () => Results.Content(SwaggerUiContent.Html, "text/html; charset=utf-8"))
    .ExcludeFromDescription();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

internal static class SwaggerUiContent
{
    public const string Html = """
    <!doctype html>
    <html lang="en">
    <head>
      <meta charset="utf-8">
      <title>Danger Monitor API</title>
      <link rel="stylesheet" href="https://unpkg.com/swagger-ui-dist@5/swagger-ui.css">
      <style>
        body { margin: 0; background: #fafafa; }
        .swagger-ui .topbar { display: none; }
      </style>
    </head>
    <body>
      <div id="swagger-ui"></div>
      <script src="https://unpkg.com/swagger-ui-dist@5/swagger-ui-bundle.js"></script>
      <script>
        window.ui = SwaggerUIBundle({
          url: '/openapi/v1.json',
          dom_id: '#swagger-ui',
          deepLinking: true,
          presets: [SwaggerUIBundle.presets.apis],
          layout: 'BaseLayout'
        });
      </script>
    </body>
    </html>
    """;
}
