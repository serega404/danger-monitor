using System.Text.Json.Serialization;
using System.Text.Json.Nodes;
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
        OpenApiDocumentation.ApplyDocumentMetadata(document);
        OpenApiDocumentation.ApplySchemaMetadata(document);

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["BasicAuth"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "basic",
            Description = "HTTP Basic authentication для HTML endpoints админ-панели. Логин и пароль задаются в секции конфигурации AdminAuth; публичные JSON endpoints из группы \"Публичный статус\" не требуют авторизации."
        };

        return Task.CompletedTask;
    });
    options.AddOperationTransformer((operation, context, _) =>
    {
        OpenApiDocumentation.ApplyOperationMetadata(operation, context.Description.RelativePath);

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
    <html lang="ru">
    <head>
      <meta charset="utf-8">
      <title>Danger Monitor API</title>
      <link rel="stylesheet" href="https://unpkg.com/swagger-ui-dist@5/swagger-ui.css">
      <link rel="icon" href="data:,">
      <style>
        :root { color-scheme: light; }
        body {
          margin: 0;
          background: #f4f6f8;
          color: #17202a;
          font-family: Inter, ui-sans-serif, system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif;
        }
        .api-header {
          background: #111827;
          color: #fff;
          border-bottom: 4px solid #ef4444;
          padding: 22px 32px 20px;
        }
        .api-header h1 { margin: 0 0 6px; font-size: 28px; line-height: 1.15; letter-spacing: 0; }
        .api-header p { margin: 0; color: #cbd5e1; max-width: 960px; line-height: 1.5; }
        .api-header code { color: #fff; background: rgba(255,255,255,.12); padding: 2px 6px; border-radius: 6px; }
        .swagger-ui .topbar { display: none; }
        .swagger-ui { max-width: 1280px; margin: 0 auto; }
        .swagger-ui .info { margin: 28px 0 18px; }
        .swagger-ui .scheme-container {
          background: #fff;
          border: 1px solid #d8dee8;
          border-radius: 8px;
          box-shadow: none;
        }
        .swagger-ui .opblock-tag {
          border-bottom: 1px solid #d8dee8;
          color: #17202a;
          font-size: 20px;
        }
        .swagger-ui .opblock {
          border-radius: 8px;
          box-shadow: none;
        }
        .swagger-ui .opblock.opblock-get { border-color: #2563eb; background: rgba(37,99,235,.04); }
        .swagger-ui .opblock.opblock-get .opblock-summary-method { background: #2563eb; }
        .swagger-ui .btn.authorize { border-color: #b91c1c; color: #b91c1c; }
        .swagger-ui table tbody tr td { vertical-align: top; }
        @media (max-width: 720px) {
          .api-header { padding: 18px 16px; }
          .api-header h1 { font-size: 22px; }
          .swagger-ui { padding: 0 8px; }
        }
      </style>
    </head>
    <body>
      <header class="api-header">
        <h1>Danger Monitor API</h1>
        <p>Документация публичных JSON endpoints мониторинга опасности и защищенных HTML endpoints админ-панели. Для раздела <code>Администрирование</code> используйте HTTP Basic Auth.</p>
      </header>
      <div id="swagger-ui"></div>
      <script src="https://unpkg.com/swagger-ui-dist@5/swagger-ui-bundle.js"></script>
      <script>
        window.ui = SwaggerUIBundle({
          url: '/openapi/v1.json',
          dom_id: '#swagger-ui',
          deepLinking: true,
          displayOperationId: true,
          defaultModelsExpandDepth: 2,
          defaultModelExpandDepth: 2,
          docExpansion: 'list',
          filter: true,
          persistAuthorization: true,
          tryItOutEnabled: true,
          tagsSorter: 'alpha',
          operationsSorter: 'alpha',
          presets: [SwaggerUIBundle.presets.apis],
          layout: 'BaseLayout'
        });
      </script>
    </body>
    </html>
    """;
}

internal static class OpenApiDocumentation
{
    public static void ApplyDocumentMetadata(OpenApiDocument document)
    {
        document.Info = new OpenApiInfo
        {
            Title = "Danger Monitor API",
            Version = "v1",
            Description = """
            API сервиса мониторинга опасности по Telegram-сообщениям. Публичные JSON endpoints возвращают текущий статус, историю изменений, последние сообщения и состояние сервиса. HTML endpoints админ-панели защищены HTTP Basic authentication.
            """
        };

        document.Tags = new HashSet<OpenApiTag>
        {
            new OpenApiTag
            {
                Name = "Публичный статус",
                Description = "JSON endpoints без авторизации: текущий агрегированный статус, история изменений, последние Telegram-сообщения и health-check."
            },
            new OpenApiTag
            {
                Name = "Администрирование",
                Description = "HTML endpoints админ-панели. Все операции требуют HTTP Basic Auth с учетными данными из AdminAuth."
            }
        };
    }

    public static void ApplyOperationMetadata(OpenApiOperation operation, string? relativePath)
    {
        var path = "/" + (relativePath ?? string.Empty).Trim('/');

        switch (path)
        {
            case "/api/status":
                operation.OperationId = "getCurrentDangerStatus";
                operation.Summary = "Текущий статус опасности";
                operation.Description = "Возвращает агрегированный уровень опасности и отдельные состояния по БПЛА и ракетной угрозе. Endpoint публичный, авторизация не требуется.";
                SetJsonExample(operation, "200", StatusExample());
                SetResponseDescription(operation, "200", "Текущий статус опасности по всем отслеживаемым типам угроз.");
                SetTags(operation, "Публичный статус");
                break;

            case "/api/history":
                operation.OperationId = "getStatusHistory";
                operation.Summary = "История изменений статуса";
                operation.Description = "Возвращает последние сохраненные переходы между уровнями опасности, отсортированные от новых к старым. Query-параметр limit ограничивается диапазоном 1-500.";
                SetLimitParameter(operation);
                SetJsonExample(operation, "200", HistoryExample());
                SetResponseDescription(operation, "200", "Массив последних изменений статуса.");
                SetTags(operation, "Публичный статус");
                break;

            case "/api/messages":
                operation.OperationId = "getTelegramMessages";
                operation.Summary = "Последние Telegram-сообщения";
                operation.Description = "Возвращает последние сохраненные Telegram-сообщения вместе с исходным текстом, очищенным текстом, ссылкой на сообщение и результатами классификаторов. Query-параметр limit ограничивается диапазоном 1-500.";
                SetLimitParameter(operation);
                SetJsonExample(operation, "200", MessagesExample());
                SetResponseDescription(operation, "200", "Массив Telegram-сообщений и связанных классификаций.");
                SetTags(operation, "Публичный статус");
                break;

            case "/api/health":
                operation.OperationId = "getServiceHealth";
                operation.Summary = "Состояние сервиса";
                operation.Description = "Проверяет доступность базы данных и показывает, настроены ли Telegram listener и LLM-классификация. Endpoint публичный, авторизация не требуется.";
                SetJsonExample(operation, "200", HealthExample());
                SetResponseDescription(operation, "200", "Состояние базовой готовности сервиса и интеграций.");
                SetTags(operation, "Публичный статус");
                break;

            case "/admin":
            case "/admin/status":
                operation.OperationId = path == "/admin" ? "getAdminStatusRoot" : "getAdminStatus";
                operation.Summary = "Админ-страница статуса";
                operation.Description = "HTML-страница защищенной админ-панели с общим статусом опасности, состоянием БПЛА и ракетной угрозы. Требует HTTP Basic authentication.";
                SetHtmlExample(operation, "200", "<!doctype html><html lang=\"ru\"><body><main><h1>Current status</h1><section><h2>Overall: Danger</h2></section></main></body></html>");
                SetResponseDescription(operation, "200", "HTML-страница текущего статуса.");
                SetResponseDescription(operation, "401", "Basic Auth не передан или учетные данные неверны.");
                SetTags(operation, "Администрирование");
                break;

            case "/admin/messages":
                operation.OperationId = "getAdminMessages";
                operation.Summary = "Админ-страница сообщений";
                operation.Description = "HTML-страница защищенной админ-панели со списком последних Telegram-сообщений и результатов классификаторов. Требует HTTP Basic authentication.";
                SetHtmlExample(operation, "200", "<!doctype html><html lang=\"ru\"><body><main><h1>Messages</h1><article><h2>radar_channel #12345</h2></article></main></body></html>");
                SetResponseDescription(operation, "200", "HTML-страница последних сообщений.");
                SetResponseDescription(operation, "401", "Basic Auth не передан или учетные данные неверны.");
                SetTags(operation, "Администрирование");
                break;

            case "/admin/disagreements":
                operation.OperationId = "getAdminDisagreements";
                operation.Summary = "Админ-страница расхождений";
                operation.Description = "HTML-страница защищенной админ-панели со списком последних расхождений между алгоритмическим и LLM-классификатором. Требует HTTP Basic authentication.";
                SetHtmlExample(operation, "200", "<!doctype html><html lang=\"ru\"><body><main><h1>Disagreements</h1><article class=\"disagreement\"><h2>Message #12345</h2></article></main></body></html>");
                SetResponseDescription(operation, "200", "HTML-страница расхождений классификаторов.");
                SetResponseDescription(operation, "401", "Basic Auth не передан или учетные данные неверны.");
                SetTags(operation, "Администрирование");
                break;
        }
    }

    public static void ApplySchemaMetadata(OpenApiDocument document)
    {
        var schemas = document.Components?.Schemas;
        if (schemas is null)
        {
            return;
        }

        ConfigureEnum(schemas, "DangerLevel", "Уровень опасности: unknown=-1, clear=0, attention=1, danger=2, active=3.", ["unknown", "clear", "attention", "danger", "active"]);
        ConfigureEnum(schemas, "ThreatType", "Тип угрозы: none, drone, missile, mixed, unknown.", ["none", "drone", "missile", "mixed", "unknown"]);
        ConfigureEnum(schemas, "MessageKind", "Тип Telegram-сообщения после классификации: status_update, report, promo, noise, unknown.", ["status_update", "report", "promo", "noise", "unknown"]);
        ConfigureEnum(schemas, "LocationScope", "Гранулярность локации: city, district, region, sea, direction, unknown.", ["city", "district", "region", "sea", "direction", "unknown"]);

        SetPropertyDescription(schemas, "StatusPartDto", "level", "Строковое значение уровня опасности.");
        SetPropertyDescription(schemas, "StatusPartDto", "numericLevel", "Числовое значение уровня для сортировки и сравнения.");
        SetPropertyDescription(schemas, "StatusPartDto", "stale", "true, если состояние устарело относительно настроенного TTL.");
        SetPropertyDescription(schemas, "StatusPartDto", "confidence", "Уверенность классификации от 0 до 1.");
        SetPropertyDescription(schemas, "TelegramMessageResponse", "rawText", "Исходный текст Telegram-сообщения.");
        SetPropertyDescription(schemas, "TelegramMessageResponse", "cleanText", "Текст после очистки перед классификацией.");
        SetPropertyDescription(schemas, "MessageClassificationResponse", "error", "Текст ошибки классификатора, если классификация завершилась неуспешно.");
    }

    private static void SetTags(OpenApiOperation operation, string tagName)
    {
        operation.Tags = new HashSet<OpenApiTagReference> { new(tagName, null) };
    }

    private static void SetLimitParameter(OpenApiOperation operation)
    {
        var limit = operation.Parameters?.FirstOrDefault(parameter => parameter.Name == "limit");
        if (limit is null)
        {
            return;
        }

        if (limit is OpenApiParameter openApiParameter)
        {
            openApiParameter.Description = "Максимальное число записей в ответе. По умолчанию 100; значения меньше 1 приводятся к 1, больше 500 - к 500.";
            openApiParameter.Example = JsonValue.Create(100);
        }
    }

    private static void SetJsonExample(OpenApiOperation operation, string statusCode, JsonNode example)
    {
        if (operation.Responses?.TryGetValue(statusCode, out var response) == true &&
            response.Content?.TryGetValue("application/json", out var mediaType) == true)
        {
            mediaType.Example = example;
        }
    }

    private static void SetHtmlExample(OpenApiOperation operation, string statusCode, string example)
    {
        if (operation.Responses?.TryGetValue(statusCode, out var response) == true &&
            response.Content?.TryGetValue("text/html", out var mediaType) == true)
        {
            mediaType.Example = JsonValue.Create(example);
        }
    }

    private static void SetResponseDescription(OpenApiOperation operation, string statusCode, string description)
    {
        if (operation.Responses?.TryGetValue(statusCode, out var response) == true)
        {
            response.Description = description;
        }
    }

    private static void ConfigureEnum(IDictionary<string, IOpenApiSchema> schemas, string name, string description, string[] values)
    {
        if (schemas.TryGetValue(name, out var schema) && schema is OpenApiSchema openApiSchema)
        {
            openApiSchema.Type = JsonSchemaType.String;
            openApiSchema.Format = null;
            openApiSchema.Description = description;
            openApiSchema.Enum = values.Select(value => JsonValue.Create(value)).ToList<JsonNode>();
            openApiSchema.Example = JsonValue.Create(values[0]);
        }
    }

    private static void SetPropertyDescription(IDictionary<string, IOpenApiSchema> schemas, string schemaName, string propertyName, string description)
    {
        if (schemas.TryGetValue(schemaName, out var schema) &&
            schema is OpenApiSchema { Properties: not null } openApiSchema &&
            openApiSchema.Properties.TryGetValue(propertyName, out var property) &&
            property is OpenApiSchema openApiProperty)
        {
            openApiProperty.Description = description;
        }
    }

    private static JsonNode StatusExample() => JsonNode.Parse("""
    {
      "overall": {
        "level": "danger",
        "numeric_level": 2,
        "stale": false,
        "updated_at": "2026-06-14T09:15:00Z",
        "reason": "Зафиксирована угроза БПЛА по направлению области.",
        "location": null,
        "confidence": 0.92
      },
      "drone": {
        "level": "danger",
        "numeric_level": 2,
        "stale": false,
        "updated_at": "2026-06-14T09:15:00Z",
        "reason": "БПЛА в направлении региона.",
        "location": {
          "location_scope": "region",
          "location_name": "Одесская область",
          "raw_location": "Одещина"
        },
        "confidence": 0.92
      },
      "missile": {
        "level": "clear",
        "numeric_level": 0,
        "stale": false,
        "updated_at": "2026-06-14T09:00:00Z",
        "reason": "Актуальных сообщений о ракетной угрозе нет.",
        "location": {
          "location_scope": "unknown",
          "location_name": null,
          "raw_location": null
        },
        "confidence": 0.8
      }
    }
    """)!;

    private static JsonNode HistoryExample() => JsonNode.Parse("""
    [
      {
        "id": 42,
        "applied_at": "2026-06-14T09:15:00Z",
        "threat_type": "drone",
        "previous_level": "attention",
        "new_level": "danger",
        "source_classifier": "algorithmic",
        "reason": "Сообщение указывает на движение БПЛА в сторону региона.",
        "telegram_message_id": 12345
      }
    ]
    """)!;

    private static JsonNode MessagesExample() => JsonNode.Parse("""
    [
      {
        "id": 1001,
        "source_channel": "radar_channel",
        "telegram_message_id": 12345,
        "telegram_date": "2026-06-14T09:14:30Z",
        "received_at": "2026-06-14T09:14:45Z",
        "raw_text": "БПЛА курсом на область.",
        "clean_text": "БПЛА курсом на область.",
        "message_url": "https://t.me/radar_channel/12345",
        "is_processed": true,
        "classifications": [
          {
            "classifier_name": "algorithmic",
            "message_kind": "status_update",
            "threat_type": "drone",
            "danger_level": "danger",
            "location_scope": "region",
            "location_name": "Одесская область",
            "raw_location": "область",
            "confidence": 0.92,
            "reason": "Найдено указание на БПЛА и направление движения.",
            "error": null
          }
        ]
      }
    ]
    """)!;

    private static JsonNode HealthExample() => JsonNode.Parse("""
    {
      "status": "ok",
      "database": "ok",
      "telegram_listener": "configured",
      "llm": "enabled",
      "checked_at": "2026-06-14T09:20:00Z"
    }
    """)!;
}
