# API Danger Monitor

Документ описывает публичный JSON API и административные HTML endpoints сервиса Danger Monitor. Все примеры рассчитаны на локальный запуск по адресу `http://localhost:5127`; при запуске в Docker обычно используется `http://localhost:8080`.

## Назначение API

Danger Monitor читает настроенные Telegram-каналы, сохраняет сообщения, классифицирует их по типам угроз и поддерживает текущий статус опасности для:

- БПЛА (`drone`);
- ракетной угрозы (`missile`);
- общего агрегированного статуса (`overall`), который выбирается по более высокому уровню из отдельных угроз.

Публичные endpoints предназначены для витрин, ботов, дашбордов и внешних интеграций. Административные endpoints возвращают HTML-страницы для ручной проверки состояния, сообщений и расхождений классификаторов.

## Базовые адреса

- Локальный профиль разработки: `http://localhost:5127`
- Docker/container: `http://localhost:8080`
- Swagger UI: `/swagger`
- Runtime OpenAPI JSON: `/openapi/v1.json`
- Зафиксированная спецификация в репозитории: `openapi/danger-monitor.openapi.json`

## Формат данных

JSON API возвращает `application/json`. В приложении настроена сериализация в `snake_case`; перечисления сериализуются строками в `snake_case`.

Основные перечисления:

| Поле | Значения | Смысл |
| --- | --- | --- |
| `level`, `danger_level`, `previous_level`, `new_level` | `unknown`, `clear`, `attention`, `danger`, `active` | Уровень опасности. Числовой порядок: `unknown = -1`, `clear = 0`, `attention = 1`, `danger = 2`, `active = 3`. |
| `threat_type` | `none`, `drone`, `missile`, `mixed`, `unknown` | Тип угрозы. |
| `message_kind` | `status_update`, `report`, `promo`, `noise`, `unknown` | Тип сообщения. Только `status_update` меняет текущий статус; остальные сообщения сохраняются для анализа. |
| `location_scope` | `city`, `district`, `region`, `sea`, `direction`, `unknown` | Тип географической привязки. |

Временные поля возвращаются в формате `date-time` с часовым поясом, обычно UTC.

## Аутентификация

Публичные JSON endpoints под `/api` не требуют аутентификации.

HTML endpoints админ-панели под `/admin` требуют HTTP Basic authentication. Логин и пароль берутся из конфигурации:

```json
{
  "AdminAuth": {
    "Username": "admin",
    "Password": "change-me"
  }
}
```

Для production пароль нужно переопределить переменной окружения `AdminAuth__Password`. При необходимости можно также переопределить `AdminAuth__Username`.

Пример:

```bash
curl -u admin:change-me http://localhost:5127/admin/status
```

## Публичные endpoints

### GET `/api/status`

Возвращает текущий общий статус опасности, отдельный статус БПЛА и отдельный статус ракетной угрозы.

Аутентификация: не требуется.

Пример запроса:

```bash
curl http://localhost:5127/api/status
```

Пример ответа:

```json
{
  "overall": {
    "level": "danger",
    "numeric_level": 2,
    "stale": false,
    "updated_at": "2026-06-14T10:15:30+00:00",
    "reason": "Обнаружено сообщение о текущей угрозе",
    "location": null,
    "confidence": 0.92
  },
  "drone": {
    "level": "danger",
    "numeric_level": 2,
    "stale": false,
    "updated_at": "2026-06-14T10:15:30+00:00",
    "reason": "БПЛА в направлении города",
    "location": {
      "location_scope": "city",
      "location_name": "Таганрог",
      "raw_location": "Таганрог"
    },
    "confidence": 0.92
  },
  "missile": {
    "level": "clear",
    "numeric_level": 0,
    "stale": false,
    "updated_at": "2026-06-14T09:50:00+00:00",
    "reason": "Нет активной ракетной угрозы",
    "location": {
      "location_scope": "unknown",
      "location_name": null,
      "raw_location": null
    },
    "confidence": 0.8
  }
}
```

Поля объекта статуса:

| Поле | Тип | Описание |
| --- | --- | --- |
| `level` | string | Уровень опасности. |
| `numeric_level` | integer | Числовое значение уровня для сортировки и простых клиентов. |
| `stale` | boolean | `true`, если статус устарел по TTL из секции `Classification`. |
| `updated_at` | string/null | Время последнего примененного изменения. |
| `reason` | string | Краткое объяснение классификатора или состояние по умолчанию. |
| `location` | object/null | Локация угрозы; у `overall` может быть `null`. |
| `confidence` | number | Уверенность классификатора от 0 до 1. |

### GET `/api/history`

Возвращает историю изменений уровней опасности, отсортированную от новых записей к старым.

Аутентификация: не требуется.

Query-параметры:

| Параметр | По умолчанию | Описание |
| --- | --- | --- |
| `limit` | `100` | Максимальное число записей. Значение автоматически ограничивается диапазоном 1-500. |

Пример запроса:

```bash
curl "http://localhost:5127/api/history?limit=20"
```

Пример ответа:

```json
[
  {
    "id": 42,
    "applied_at": "2026-06-14T10:15:30+00:00",
    "threat_type": "drone",
    "previous_level": "attention",
    "new_level": "danger",
    "source_classifier": "algorithmic",
    "reason": "Сообщение классифицировано как status_update для БПЛА",
    "telegram_message_id": 123456
  }
]
```

### GET `/api/messages`

Возвращает последние сохраненные Telegram-сообщения и результаты классификации каждого сообщения.

Аутентификация: не требуется.

Query-параметры:

| Параметр | По умолчанию | Описание |
| --- | --- | --- |
| `limit` | `100` | Максимальное число сообщений. Значение автоматически ограничивается диапазоном 1-500. |

Пример запроса:

```bash
curl "http://localhost:5127/api/messages?limit=10"
```

Пример ответа:

```json
[
  {
    "id": 1001,
    "source_channel": "radar_tgn",
    "telegram_message_id": 123456,
    "telegram_date": "2026-06-14T10:14:50+00:00",
    "received_at": "2026-06-14T10:15:01+00:00",
    "raw_text": "Опасность БПЛА...",
    "clean_text": "Опасность БПЛА...",
    "message_url": "https://t.me/radar_tgn/123456",
    "is_processed": true,
    "classifications": [
      {
        "classifier_name": "algorithmic",
        "message_kind": "status_update",
        "threat_type": "drone",
        "danger_level": "danger",
        "location_scope": "city",
        "location_name": "Таганрог",
        "raw_location": "Таганрог",
        "confidence": 0.92,
        "reason": "Найдены признаки активной угрозы БПЛА",
        "error": null
      }
    ]
  }
]
```

### GET `/api/health`

Проверяет доступность базы данных и показывает, настроены ли Telegram listener и LLM-классификация.

Аутентификация: не требуется.

Пример запроса:

```bash
curl http://localhost:5127/api/health
```

Пример ответа:

```json
{
  "status": "ok",
  "database": "ok",
  "telegram_listener": "configured",
  "llm": "disabled",
  "checked_at": "2026-06-14T10:20:00+00:00"
}
```

Возможные значения:

- `status`: `ok`, если база доступна; `degraded`, если база недоступна.
- `database`: `ok` или `unavailable`.
- `telegram_listener`: `configured`, если заданы `Telegram:ApiId`, `Telegram:ApiHash` и хотя бы один канал; иначе `disabled`.
- `llm`: `enabled` или `disabled` по настройке `Llm:Enabled`.

## Административные endpoints

Все endpoints этого раздела возвращают `text/html; charset=utf-8` и требуют Basic Auth.

### GET `/admin`

Алиас для `/admin/status`.

Пример:

```bash
curl -u admin:change-me http://localhost:5127/admin
```

### GET `/admin/status`

HTML-страница с текущим общим статусом, статусом БПЛА и статусом ракетной угрозы.

Ответы:

- `200 OK` с HTML при корректной Basic Auth;
- `401 Unauthorized` при отсутствии или ошибке аутентификации.

### GET `/admin/messages`

HTML-страница со 100 последними сохраненными Telegram-сообщениями и результатами классификаторов.

Ответы:

- `200 OK` с HTML при корректной Basic Auth;
- `401 Unauthorized` при отсутствии или ошибке аутентификации.

### GET `/admin/disagreements`

HTML-страница со 100 последними расхождениями между классификаторами. Используется для ручной проверки случаев, где алгоритмический и LLM-классификатор дали разные результаты.

Ответы:

- `200 OK` с HTML при корректной Basic Auth;
- `401 Unauthorized` при отсутствии или ошибке аутентификации.

## Локальный запуск API

Требования:

- .NET SDK, совместимый с проектом;
- доступ к SQLite-файлу, который задается строкой подключения.

Проверка и запуск:

```bash
dotnet test DangerMonitor.slnx
dotnet run --project DangerMonitor.Api
```

При старте приложение применяет EF Core миграции автоматически. По умолчанию SQLite-база создается в файле `danger-monitor.db`.

Минимальная проверка после запуска:

```bash
curl http://localhost:5127/api/health
curl http://localhost:5127/api/status
```

## Конфигурация API и интеграций

Настройки берутся из `DangerMonitor.Api/appsettings.json` и переменных окружения в стандартном формате ASP.NET Core с двойным подчеркиванием.

Ключевые переменные для API:

| Переменная | Назначение |
| --- | --- |
| `ASPNETCORE_URLS` | Адреса, на которых слушает приложение. В контейнере по умолчанию `http://+:8080`. |
| `Database__ConnectionString` | SQLite connection string, например `Data Source=/app/data/danger-monitor.db`. |
| `AdminAuth__Username` | Логин админ-панели. |
| `AdminAuth__Password` | Пароль админ-панели. Обязательно переопределить для production. |
| `Telegram__ApiId`, `Telegram__ApiHash`, `Telegram__PhoneNumber` | Учетные данные Telegram User API. |
| `Telegram__Channels__0` | Первый отслеживаемый канал; можно добавлять индексы `__1`, `__2` и так далее. |
| `Telegram__SessionPath` | Путь к файлу Telegram-сессии. Для Docker лучше хранить в volume. |
| `Llm__Enabled` | Включение OpenAI-compatible LLM-классификатора. |
| `Llm__BaseUrl`, `Llm__ApiKey`, `Llm__Model` | Настройки LLM endpoint `/chat/completions`. |
| `Classification__AttentionTtlMinutes`, `Classification__DangerTtlMinutes`, `Classification__ActiveTtlMinutes` | TTL, после которого статус считается устаревшим (`stale`). |

Telegram API credentials создаются на `https://my.telegram.org`. Сервис использует Telegram User API через `WTelegramClient`, читает только настроенные каналы и не отправляет сообщения.

## Docker и deploy

Локальная сборка контейнера:

```bash
docker build -t danger-monitor .
docker run --rm -p 8080:8080 \
  -e Telegram__ApiId=123 \
  -e Telegram__ApiHash=... \
  -e Telegram__PhoneNumber=+10000000000 \
  -e AdminAuth__Password=strong-password \
  -e Database__ConnectionString="Data Source=/app/data/danger-monitor.db" \
  -v "$PWD/data:/app/data" \
  danger-monitor
```

Запуск через Compose:

```bash
docker compose up --build
```

Для production:

- храните SQLite DB и `telegram.session` в постоянном volume;
- задавайте сильный `AdminAuth__Password`;
- публикуйте только нужный порт API;
- обновляйте `OPENAPI_PUBLIC_URL` при генерации спецификации, если внешний адрес отличается от локального;
- храните Telegram и LLM credentials вне репозитория.

## OpenAPI и Swagger

Во время работы приложения доступны:

- Swagger UI: `/swagger`
- OpenAPI JSON: `/openapi/v1.json`

Чтобы обновить зафиксированный OpenAPI-файл после изменения endpoints или описаний:

```bash
scripts/generate-openapi.sh
```

Для генерации со своим публичным адресом:

```bash
OPENAPI_PUBLIC_URL=https://example.com scripts/generate-openapi.sh
```

Скрипт собирает API, запускает его с временной SQLite-базой в `/tmp`, скачивает `/openapi/v1.json` и записывает результат в `openapi/danger-monitor.openapi.json`.
