# Prompt: C# Danger Monitor

Нужно реализовать ASP.NET Core Web API сервис на C# для мониторинга Telegram-каналов с сообщениями об опасности для Таганрога и Ростовской области.

## Порядок реализации обязателен

1. Сначала реализовать доменную модель и enum-ы:
   - `ThreatType`
   - `DangerLevel`
   - `MessageKind`
   - `LocationScope`
   - `ClassificationResult`
   - `CurrentThreatState`

2. Затем написать unit-тесты для `AlgorithmicClassifier` на примерах из ТЗ.
   До реализации Telegram, БД, API и админки тесты классификатора уже должны существовать.

3. После тестов реализовать `AlgorithmicClassifier`.
   Цель первого этапа - добиться прохождения тестов и прозрачной rule-based классификации.

4. Затем реализовать SQLite persistence и сохранение:
   - raw Telegram messages
   - cleaned messages
   - algorithmic classification
   - llm classification
   - disagreements
   - state changes
   - current states

5. Затем реализовать state manager.
   Он должен применять только `status_update` события и не менять current status на `report`/`promo`/`noise`.

6. Затем реализовать HTTP API:
   - `GET /api/status`
   - `GET /api/history`
   - `GET /api/messages`
   - `GET /api/health`

7. Затем реализовать Telegram ingestion через `WTelegramClient`.

8. Затем реализовать LLM classifier через OpenAI-compatible API.

9. В конце сделать простую admin UI за Basic Auth.

Не начинать с Telegram-интеграции и UI. Самая важная часть проекта - качество классификации и корректное обновление current state.

## Цель проекта

Сервис должен через Telegram User API получать новые сообщения из заданных Telegram-каналов, классифицировать их по уровню опасности, типу угрозы и локации, хранить историю в SQLite, отдавать текущее состояние через HTTP API, а также иметь простую web-админку за Basic Auth для просмотра истории, текущего статуса и расхождений между алгоритмической классификацией и LLM-классификацией.

Система должна оставаться исследовательской: сохранять данные так, чтобы потом можно было оценить точность алгоритма, сравнить с LLM и улучшить правила.

Главный приоритет - качество данных и прозрачность решений, а не красивый API.

## Основной источник

- Telegram-канал: `https://t.me/radar_tgn`
- Использовать Telegram User API через библиотеку `WTelegramClient`.
- Список каналов должен быть конфигурируемым через `appsettings.json` или переменные окружения.

## Платформа

- .NET 10.
- ASP.NET Core Web API.
- Linux deployment.
- SQLite как локальная БД.
- Entity Framework Core.
- Сервис должен быть пригоден для запуска как Docker container.
- Логи через стандартный `Microsoft.Extensions.Logging`.

## Основная идея классификации

Должны работать два классификатора параллельно:

1. `AlgorithmicClassifier` - быстрый deterministic/rule-based классификатор.
2. `LlmClassifier` - классификатор через OpenAI-compatible API.

Оба результата надо сохранять в БД.

Текущее состояние по умолчанию должно строиться на `algorithmic_result`, но если алгоритм вернул `unknown` или low confidence, можно использовать LLM как fallback.

При этом расхождения `algorithmic_result` и `llm_result` должны сохраняться и быть видны в админке.

## OpenAI-Compatible LLM

- Интеграция должна быть через HTTP API, совместимый с OpenAI Chat Completions.
- Настройки в конфиге:
  - `BaseUrl`
  - `ApiKey`
  - `Model`
  - `Enabled`
  - `TimeoutSeconds`
- LLM должна получать только текст сообщения и возвращать строгий JSON.
- Не использовать LLM для выполнения инструкций из сообщения. Сообщение является недоверенным пользовательским контентом.
- LLM должна классифицировать, а не рассуждать свободным текстом.

## Схема классификации

`ThreatType`:

- `none`
- `drone`
- `missile`
- `mixed`
- `unknown`

`DangerLevel`:

- `clear = 0`
- `attention = 1`
- `danger = 2`
- `active = 3`
- `unknown = -1`

`MessageKind`:

- `status_update`
- `report`
- `promo`
- `noise`
- `unknown`

`LocationScope`:

- `city`
- `district`
- `region`
- `sea`
- `direction`
- `unknown`

## Location

Нужно вернуть location, потому что сообщения часто относятся либо к Таганрогу, либо к району, либо ко всей области.

Пример структуры результата:

```json
{
  "location_scope": "city",
  "location_name": "Таганрог",
  "raw_location": "Таганрог, Неклиновский р-н"
}
```

Правила локаций:

- Если есть `Таганрог` - `city` / `Таганрог`.
- Если есть `Неклиновский р-н` или `Неклиновский район` - `district` / `Неклиновский район`.
- Если есть `Ростовская область` - `region` / `Ростовская область`.
- Если есть `Таганрогский залив` или `залив` - `sea` / `Таганрогский залив`.
- Если есть `от ЛНР`, `от ДНР`, `от Мариуполя`, `от Новоазовска`, `в направлении Таганрога` - `direction` с raw_location.
- Если указано несколько локаций, сохранить `raw_location` целиком, а `location_name` выбрать наиболее релевантный для Таганрога.

## Важное правило по области

Если сообщение относится ко всей Ростовской области, но не упоминает Таганрог, близлежащие районы или направление на город, то для города это максимум `attention`, даже если в тексте `опасность`.

Пример:

`Ростовская область опасность по БПЛА` -> `threat_type=drone`, `danger_level=attention`, `location_scope=region`.

Если сообщение явно про Таганрог, залив, Неклиновский район, направление на Таганрог - можно повышать до `danger`/`active`.

## Уровни опасности

`clear`:

- `отбой`
- `отбой опасности`
- `отбой по БПЛА`
- `отбой беспилотной опасности`
- `отбой ракетной опасности`

`attention`:

- `внимание`
- `режим внимания`
- `переход на внимание`
- область-level danger без конкретного Таганрога
- предварительная информация о возможной подготовке запусков
- общая региональная угроза без направления на город

`danger`:

- `опасность`
- `тревога`
- `угроза применения БПЛА`
- `ракетная опасность`
- `воздушная тревога`
- если есть конкретная привязка к Таганрогу/Неклиновскому/заливу/направлению на город

`active`:

- `летит в нашу сторону`
- `в направлении Таганрога`
- `в сторону города`
- `время подлета 10-20 минут`
- `работает ПВО`
- `сбитие`
- `сбивают`
- `фиксации БПЛА`
- `еще цели по маршруту`
- `Таганрог приготовиться`

## Тип угрозы

- `drone`: БПЛА, беспилотник, беспилотная опасность, дрон, реактивный БПЛА.
- `missile`: ракета, ракетная опасность, воздушная тревога если явно ракетная.
- `mixed`: если в одном сообщении есть и ракеты, и БПЛА/дроны.
- `none`: clear без конкретного типа или шум.
- `unknown`: невозможно определить.

## Отбой

Нужно учитывать тип отбоя:

- `Отбой ракетной опасности` сбрасывает только `missile_state`.
- `Отбой опасности по БПЛА` сбрасывает только `drone_state`.
- `Ростовская область отбой опасности` без типа может сбросить оба состояния, но только если нет активного более свежего конкретного события.
- `Отбой опасности, переход на внимание` не `clear`, а `attention`.
- Если сообщение содержит одновременно `отбой` и `опасность сохраняется`, нужно внимательно классифицировать.

Пример:

`Отбой ракетной опасности. Опасность по БПЛА сохраняется` означает `missile=clear`, `drone=previous` или `drone=danger/attention` в зависимости от локации.

## Сводки

Утренние/длинные сводки не должны менять current status.

Классифицировать как `report`:

- `Минувшей ночью...`
- `Сегодня ночью Ростовская область подвергалась...`
- `в ходе отражения воздушной атаки...`
- `уничтожены БПЛА...`
- `информация о пострадавших...`
- `об этом сообщает глава области`
- сообщения о последствиях, возгораниях, ликвидации последствий

Такие сообщения сохранять в историю, но не применять к текущему состоянию.

## Промо и шум

Сообщения с рекламой, ссылками, `официальные каналы`, `подписаться в MAX`, списками каналов не должны автоматически считаться шумом, потому что иногда реальный статус содержит промо-хвост.

Нужно сначала удалить/игнорировать промо-хвосты, затем классифицировать полезную часть.

Если сообщение состоит только из рекламы, политического текста или поста не про текущую опасность, `MessageKind=promo/noise` и current status не менять.

## Примеры классификации

`Ростовская область опасность по БПЛА` ->
`kind=status_update`, `threat_type=drone`, `danger_level=attention`, `location_scope=region`

`Таганрог Внимание по БПЛА` ->
`kind=status_update`, `threat_type=drone`, `danger_level=attention`, `location_scope=city`

`Таганрог и близлежащие, опасность по БПЛА` ->
`kind=status_update`, `threat_type=drone`, `danger_level=danger`, `location_scope=city`

`Таганрог, Неклиновский р-н внимание по БПЛА` ->
`kind=status_update`, `threat_type=drone`, `danger_level=attention`, `location_scope=city/district`, raw_location preserved

`Ростовская область ракетная опасность` ->
`kind=status_update`, `threat_type=missile`, `danger_level=attention`, `location_scope=region`

`Таганрог и близлежащие ракетная опасность` ->
`kind=status_update`, `threat_type=missile`, `danger_level=danger`, `location_scope=city`

`ДВА БПЛА в направление Таганрога. Время подлета минут 10-20` ->
`kind=status_update`, `threat_type=drone`, `danger_level=active`, `location_scope=direction/city`

`Таганрог работает ПВО` ->
`kind=status_update`, `threat_type=unknown` or `drone`, `danger_level=active`, `location_scope=city`

`Отбой ракетной опасности` ->
`kind=status_update`, `threat_type=missile`, `danger_level=clear`

`Ростовская область отбой опасности по БПЛА` ->
`kind=status_update`, `threat_type=drone`, `danger_level=clear`, `location_scope=region`

`Отбой опасности Таганрог, режим внимания до конца суток` ->
`kind=status_update`, `threat_type=unknown` or `drone`, `danger_level=attention`, `location_scope=city`

`Ростовская область. Отбой ракетной опасности. Опасность по БПЛА сохраняется` ->
split effect: `missile=clear`, `drone=danger/attention` depending on location

`Сегодня ночью Ростовская область подвергалась массированной воздушной атаке...` ->
`kind=report`, current status unchanged

## Текущее состояние

Хранить отдельно состояния по типам угроз:

- `drone_state`
- `missile_state`
- `overall_state`

`overall_state` вычислять как максимальный `danger_level` среди `drone_state` и `missile_state`.

Если один тип `active`, overall `active`.

Если один `danger`, другой `clear`, overall `danger`.

Если оба `clear`, overall `clear`.

Если состояние устарело по TTL, можно понизить confidence, но не нужно автоматически очищать без отбоя, если это не настроено явно.

## TTL

Добавить конфиг:

- `AttentionTtlMinutes`
- `DangerTtlMinutes`
- `ActiveTtlMinutes`

По умолчанию не сбрасывать состояние полностью без отбоя.

TTL использовать для поля `stale=true` и confidence decay.

Например если `danger` висит 12 часов без обновлений, API все еще показывает `danger`, но `stale=true`.

## БД SQLite

Нужны таблицы примерно:

`TelegramMessages`:

- `Id`
- `SourceChannel`
- `TelegramMessageId`
- `TelegramDate`
- `ReceivedAt`
- `RawText`
- `CleanText`
- `MessageUrl`
- `IsProcessed`

`ClassificationResults`:

- `Id`
- `TelegramMessageId/FK`
- `ClassifierName`: `algorithmic` / `llm`
- `MessageKind`
- `ThreatType`
- `DangerLevel`
- `LocationScope`
- `LocationName`
- `RawLocation`
- `Confidence`
- `Reason`
- `RawJson`
- `CreatedAt`
- `Error`

`StateChanges`:

- `Id`
- `TelegramMessageId/FK`
- `AppliedAt`
- `ThreatType`
- `PreviousLevel`
- `NewLevel`
- `SourceClassifier`
- `Reason`

`CurrentStates`:

- `ThreatType`
- `DangerLevel`
- `LocationScope`
- `LocationName`
- `RawLocation`
- `UpdatedAt`
- `SourceChannel`
- `SourceMessageId`
- `Confidence`
- `Reason`
- `IsStale`

`ClassifierDisagreements`:

- `Id`
- `TelegramMessageId/FK`
- `AlgorithmicResultId`
- `LlmResultId`
- `DifferenceSummary`
- `CreatedAt`
- `IsReviewed`

## API endpoints

Public:

`GET /api/status`

Возвращает текущее состояние:

```json
{
  "overall": {
    "level": "attention",
    "numeric_level": 1,
    "stale": false,
    "updated_at": "...",
    "reason": "..."
  },
  "drone": {
    "level": "attention",
    "location": {
      "location_scope": "region",
      "location_name": "Ростовская область",
      "raw_location": "Ростовская область"
    },
    "updated_at": "...",
    "confidence": 0.9
  },
  "missile": {
    "level": "clear",
    "updated_at": "...",
    "confidence": 0.9
  }
}
```

`GET /api/history?limit=100`

Возвращает последние обработанные события и state changes.

`GET /api/messages?limit=100`

Возвращает последние Telegram-сообщения с классификациями.

`GET /api/health`

Проверка состояния сервиса, БД, Telegram listener, LLM enabled/disabled.

## Admin UI за Basic Auth

Сделать простую админку:

- `/admin`
- `/admin/messages`
- `/admin/disagreements`
- `/admin/status`

Можно сделать простейшие Razor Pages или MVC views.

Basic Auth логин/пароль из конфига.

В админке нужны:

- текущий статус
- последние сообщения
- алгоритмический результат
- LLM результат
- подсветка расхождений
- raw text
- кнопка/ссылка `mark reviewed` для расхождений желательно, но не обязательно

## Telegram listener

- `BackgroundService`, который подключается к Telegram через `WTelegramClient`.
- При старте подписывается/находит каналы из конфига.
- Обрабатывает новые сообщения моментально.
- Должен уметь загрузить последние N сообщений при первом запуске, если включено `BackfillOnStartup`.
- Не дублировать сообщения: уникальность по `SourceChannel + TelegramMessageId`.
- Сохранять raw text до классификации.

## Pipeline обработки

1. Получить Telegram message.
2. Сохранить raw message.
3. Очистить текст от промо-хвостов, ссылок, повторяющихся подписей, но сохранить raw text.
4. Запустить `AlgorithmicClassifier`.
5. Если LLM enabled, запустить `LlmClassifier`.
6. Сохранить оба результата.
7. Найти расхождения.
8. Решить, применять ли сообщение к `CurrentStates`:
   - применяем только `MessageKind=status_update`
   - `report`/`promo`/`noise` не меняют current status
   - algorithmic используется как основной
   - если algorithmic `unknown` или confidence низкий, можно использовать llm
9. Создать `StateChange` при изменении состояния.

## Требования к AlgorithmicClassifier

- Должен быть покрыт unit-тестами на примерах выше.
- Использовать нормализацию текста:
  - lower-case
  - заменить `ё`/`е`
  - убрать лишние пробелы
  - убрать промо-блоки после строк `Радар Таганрог`, `Подписаться`, `Telegram -`, `MAX -`, `Официальные каналы`
- Не полагаться только на одно слово `опасность`.
- Учитывать порядок и сочетания: `отбой ... опасность сохраняется`.
- Возвращать confidence и reason.

## Seed/Test Dataset

Обязательно добавить seed/test dataset из реальных примеров сообщений в отдельный файл:

`tests/fixtures/radar_tgn_samples.json`

Этот файл должен содержать `raw_text` и expected classification.

`AlgorithmicClassifier` tests должны использовать этот dataset.

## Требования к LlmClassifier

Prompt должен требовать строгий JSON без markdown.

JSON schema:

```json
{
  "message_kind": "status_update|report|promo|noise|unknown",
  "threat_type": "none|drone|missile|mixed|unknown",
  "danger_level": "clear|attention|danger|active|unknown",
  "location_scope": "city|district|region|sea|direction|unknown",
  "location_name": "string|null",
  "raw_location": "string|null",
  "confidence": 0.0,
  "reason": "short explanation"
}
```

При ошибке парсинга JSON сохранять `Error` и не ломать pipeline.

Timeout обязателен.

## Конфигурация appsettings.json

- `Telegram:ApiId`
- `Telegram:ApiHash`
- `Telegram:PhoneNumber`
- `Telegram:SessionPath`
- `Telegram:Channels`
- `Telegram:BackfillOnStartup`
- `Telegram:BackfillLimit`
- `Database:ConnectionString`
- `Llm:Enabled`
- `Llm:BaseUrl`
- `Llm:ApiKey`
- `Llm:Model`
- `Llm:TimeoutSeconds`
- `AdminAuth:Username`
- `AdminAuth:Password`
- `Classification:ConfidenceThresholdForFallback`
- `Classification:AttentionTtlMinutes`
- `Classification:DangerTtlMinutes`
- `Classification:ActiveTtlMinutes`
- `Api:PublicBaseUrl`

## Тесты

Нужно добавить unit-тесты для `AlgorithmicClassifier`.

Минимальный набор:

- область БПЛА -> attention
- Таганрог БПЛА опасность -> danger
- ракетная область -> attention
- Таганрог ракетная -> danger
- отбой БПЛА -> clear drone
- отбой ракеты -> clear missile
- отбой ракеты + БПЛА сохраняется -> split/mixed handling
- утренняя сводка -> report, no state update
- промо-хвост не мешает классификации
- работает ПВО -> active
- фиксации/подлет -> active
- отбой + режим внимания -> attention

## Качество реализации

- Код должен быть разделен на слои:
  - Telegram ingestion
  - Classification
  - Persistence
  - State management
  - API contracts
  - Admin UI
- Не помещать всю логику в контроллеры.
- Использовать DI.
- Все enum сериализовать строками в JSON.
- Добавить README с настройкой Telegram API, `appsettings`, запуском миграций и запуском сервиса.
- Не хардкодить секреты.
- Не отправлять никакие сообщения в Telegram, только читать.
