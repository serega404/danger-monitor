# Danger Monitor

ASP.NET Core Web API сервис для мониторинга Telegram-каналов с сообщениями об опасности для Таганрога и Ростовской области.

Подробная русскоязычная документация API находится в [docs/API.ru.md](docs/API.ru.md). OpenAPI-спецификация генерируется штатными средствами ASP.NET Core и хранится в [openapi/DangerMonitor.Api.json](openapi/DangerMonitor.Api.json).

## Что реализовано

- Rule-based `AlgorithmicClassifier` с fixture-датасетом `DangerMonitor.Tests/fixtures/radar_tgn_samples.json`.
- SQLite persistence через EF Core: raw/clean Telegram messages, algorithmic/LLM classifications, disagreements, state changes, current states.
- State manager применяет только `status_update`; `report`, `promo`, `noise` сохраняются, но не меняют текущий статус.
- Public API:
  - `GET /api/status`
  - `GET /api/history?limit=100`
  - `GET /api/messages?limit=100`
  - `GET /api/health`
- OpenAPI:
  - Runtime OpenAPI JSON: `/openapi/v1.json`
  - Build-time OpenAPI документ: `openapi/DangerMonitor.Api.json`
- Telegram User API listener через `WTelegramClient`; только чтение.
- OpenAI-compatible LLM classifier через `/chat/completions`; включается конфигом.
- Простая admin UI за Basic Auth:
  - `/admin`
  - `/admin/status`
  - `/admin/messages`
  - `/admin/disagreements`

## API документация

- Полное описание публичных и административных endpoints, схем ответов, требований к Basic Auth, примеров `curl`, локального запуска и deploy: [docs/API.ru.md](docs/API.ru.md).
- Runtime OpenAPI JSON: `/openapi/v1.json`.
- Версионируемая копия OpenAPI: [openapi/DangerMonitor.Api.json](openapi/DangerMonitor.Api.json).

## Запуск локально

```bash
dotnet test DangerMonitor.slnx
dotnet run --project DangerMonitor.Api
```

По умолчанию SQLite создается автоматически применением EF Core миграций в файл `danger-monitor.db`.

## OpenAPI

OpenAPI JSON отдается приложением по адресу:

```text
http://localhost:5127/openapi/v1.json
```

В Docker endpoint доступен через опубликованный порт, например `http://localhost:8080/openapi/v1.json`.

В репозитории хранится build-time копия спецификации:

```text
openapi/DangerMonitor.Api.json
```

Файл обновляется штатной build-time генерацией ASP.NET Core:

```bash
dotnet build DangerMonitor.Api/DangerMonitor.Api.csproj
```

## Миграции

Локальный `dotnet-ef` сохранен в tool manifest:

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Name> --project DangerMonitor.Api --startup-project DangerMonitor.Api --output-dir Persistence/Migrations
dotnet tool run dotnet-ef database update --project DangerMonitor.Api --startup-project DangerMonitor.Api
```

## Конфигурация

Настройки находятся в `DangerMonitor.Api/appsettings.json` и могут переопределяться переменными окружения:

```json
{
  "Telegram": {
    "ApiId": 0,
    "ApiHash": "",
    "PhoneNumber": "",
    "SessionPath": "telegram.session",
    "VerificationCode": "",
    "TwoFactorPassword": "",
    "Channels": [ "radar_tgn" ],
    "BackfillOnStartup": false,
    "BackfillLimit": 50,
    "Proxy": {
      "Enabled": false,
      "MtProxyUrl": "",
      "Host": "",
      "Port": 0,
      "Secret": ""
    }
  },
  "Database": {
    "ConnectionString": "Data Source=danger-monitor.db"
  },
  "Llm": {
    "Enabled": false,
    "BaseUrl": "https://api.openai.com/v1",
    "ApiKey": "",
    "Model": "gpt-4.1-mini",
    "TimeoutSeconds": 20
  },
  "AdminAuth": {
    "Username": "admin",
    "Password": "change-me"
  }
}
```

Telegram API credentials берутся на https://my.telegram.org. Сервис использует User API через `WTelegramClient`, не отправляет сообщения и обрабатывает только входящие/историю настроенных каналов.

## Docker

```bash
docker build -t danger-monitor .
docker run --rm -p 8080:8080 \
  -e Telegram__ApiId=123 \
  -e Telegram__ApiHash=... \
  -e Telegram__PhoneNumber=+10000000000 \
  -e AdminAuth__Password=strong-password \
  danger-monitor
```

Для production смонтируйте volume под SQLite DB и `telegram.session`.
