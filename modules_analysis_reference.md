# Справочник по модулям `Signal.Server`, `Signal.Andriod` и `Signal.desktop`

Ниже собрана полная инвентаризация классов, структур, интерфейсов, функций, методов, команд, моделей и DTO по всем трём модулям репозитория. Все пути и имена символов проверены напрямую по исходным файлам.

---

## 1. Модуль `Signal.Server`

Решение [Signal.Server.slnx](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server.slnx) объединяет 4 проекта: основной Web API `Signal.Server`, консольного опросчика `Signal.agent`, эмулятор спутникового модема `Signal.ModemEmulator` и тестовый проект `Signal.Test`.

### 1.1. Подмодуль `Signal.Server` (ASP.NET Core Web API)

#### Конфигурация и запуск
- **[Program.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Program.cs#L11-L81)** — точка входа ASP.NET Core: регистрирует контроллеры, Swagger/OpenAPI, сервисы `AuthService`, `EquipmentService`, `AuditLogService` (Scoped), `ApplicationDbContext` с PostgreSQL (`UseNpgsql`), JWT Bearer-аутентификацию, CORS-политику `AllowAndroidClient`, `ForwardedHeaders` (`X-Forwarded-For`, `X-Forwarded-Proto`), аутентификацию/авторизацию и маршруты контроллеров.
- **`AuthOptions`** ([AuthOptions.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/AuthOptions.cs#L6-L14)) — статический класс констант безопасности:
  - `secretKey` / `keyBytes` — симметричный ключ для подписи JWT.
  - `validIssuer` / `validAudience` — издатель и аудитория токена (`"SignalTrack"`).
  - `algorithm` — алгоритм подписи (`SecurityAlgorithms.HmacSha256`).
  - `workFactor` — фактор сложности BCrypt (`11`).

#### Контроллеры (`Controllers/`)
- **`PingController`** ([PingController.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Controllers/PingController.cs#L8-L16), маршрут `api`)
  - `Ping()` (`GET api/ping`, `[AllowAnonymous]`) — health-check эндпоинт, возвращает `{ service = "SignalTrack.Api" }`.

- **`AuditController`** ([AuditController.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Controllers/AuditController.cs#L11-L26), маршрут `api/audit`, `[Authorize(Roles = "Администратор")]`)
  - `GetAuditLogs(page, pageSize, entityName, action, userLogin, ipAddress)` (`GET api/audit`) — возвращает пагинированный и отфильтрованный журнал действий администраторов через `AuditLogService.GetAuditLogsAsync`.

- **`AuthController`** ([AuthController.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Controllers/AuthController.cs#L12-L202), маршрут `api/auth`)
  - `GetCurrentUserId()` *(private)* — извлекает числовой ID пользователя из claims (`NameIdentifier` / `Sub` / `"sub"`).
  - `GetClientIp()` *(private)* — определяет IP клиента через `AuditLogService.ResolveClientIp`.
  - `GetUserAsync(int id)` (`GET api/auth/{id}`, `[Authorize(Roles = "Администратор")]`) — возвращает `UserDto` по ID или `400`.
  - `GetUsersAsync(page, pageSize)` (`GET api/auth`, `[Authorize]`) — возвращает страницу пользователей (`UsersResponce`).
  - `GetRolesAsync()` (`GET api/auth/roles`, `[Authorize(Roles = "Администратор")]`) — возвращает список всех названий ролей.
  - `Login(LoginRequest payload, string? deviceName)` (`POST api/auth/login`) — аутентифицирует по логину/паролю, читает заголовок `X-Device-Name` (по умолчанию `"Unknown Android Device"`), выдаёт пару JWT-токенов и создаёт сессию.
  - `Logout(RefreshRequest payload)` (`POST api/auth/logout`) — удаляет сессию по `refreshToken`.
  - `Refresh(RefreshRequest payload)` (`POST api/auth/refresh`) — проверяет refresh-токен и ротирует пару токенов.
  - `Register(RegisterRequest dto)` (`POST api/auth/register`) — регистрирует нового пользователя (без атрибута `[Authorize]`), назначает роль (по умолчанию `"Инженер"`) и пишет событие `CREATE_USER` в аудит.
  - `ResetPassword(int id, string newPassworrd)` (`POST api/auth/{id}/reset-password`, `[Authorize(Roles = "Администратор")]`) — сбрасывает пароль пользователя и пишет `RESET_PASSWORD` в аудит.
  - `UpdateUser(int id, UserDto dto)` (`PUT api/auth/{id}`, `[Authorize(Roles = "Администратор")]`) — обновляет профиль пользователя и пишет `UPDATE_USER` в аудит.
  - `DeleteUser(int id)` (`DELETE api/auth/{id}`, `[Authorize(Roles = "Администратор")]`) — удаляет пользователя и пишет `DELETE_USER` в аудит.
  - `UpdateRoles(int id, UpdateUserRolesDto dto)` (`PUT api/auth/{id}/roles`, `[Authorize(Roles = "Администратор")]`) — перезаписывает роли пользователя и пишет `UPDATE_USER_ROLES` в аудит.

- **`EquipmentController`** ([EquipmentController.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Controllers/EquipmentController.cs#L12-L280), маршрут `api/equipment`)
  - `GetCurrentUserId()` / `GetClientIp()` *(private)* — извлечение ID пользователя из JWT и IP клиента.
  - `GetEquipmentLogs(serialNumber, period, identifier, page, pageSize)` (`GET api/equipment/{serialNumber}/logs`, `[Authorize]`) — отдаёт нештатные логи прибора (`status != "ok"`) с фильтрацией по периоду, метрике и пагинацией.
  - `GetGraphData(serialNumber, period)` (`GET api/equipment/{serialNumber}/graph`, `[Authorize]`) — отдаёт все точки для графиков за период.
  - `GetEquipment()` (`GET api/equipment`, `[Authorize]`) — отдаёт полный список активного (`!IsDeleted`) оборудования.
  - `GetEquipment(page, pageSize)` (`GET api/equipment/admin-panel`) — отдаёт пагинированный список оборудования для десктопной админки.
  - `GetReadingTypes(page, pageSize)` (`GET api/equipment/reading-types`) — отдаёт пагинированный список типов показаний.
  - `Create(CreateReadingLogDto dto)` (`POST api/equipment/logs`) — принимает одиночную метрику от агента и сохраняет в БД.
  - `CreateBatch(List<CreateReadingLogDto> dtos)` (`POST api/equipment/logs/batch`) — принимает пакет метрик (например, при выгрузке офлайн-кэша агента).
  - `GetAgentConfig()` (`GET api/equipment/agent-config`) — экспортирует конфигурацию опроса агента из БД.
  - `SaveAgentConfig(List<AgentDeviceConfigDto> devices)` (`POST api/equipment/agent-config`) — импортирует конфигурацию устройств и команд агента в БД и пишет событие `IMPORT_AGENT_CONFIG` в аудит.
  - `GetUnreadAlerts()` (`GET api/equipment/alerts/unread`, `[Authorize]`) — отдаёт непрочитанные уведомления текущего пользователя.
  - `MarkAlertRead(int userAlertId)` (`POST api/equipment/alerts/{userAlertId}/read`, `[Authorize]`) — помечает уведомление пользователя прочитанным.
  - `GetFleetSummary()` (`GET api/equipment/fleet-summary`, `[Authorize]`) — возвращает сводную статистику по парку устройств и активным алертам.
  - `GetLatestReadings(string serialNumber)` (`GET api/equipment/{serialNumber}/latest`, `[Authorize]`) — проверяет существование прибора и возвращает его актуальные показания.
  - `CreateEquipment(EquipmentDto dto)` (`POST api/equipment`, `[Authorize(Roles = "Администратор")]`) — создаёт или восстанавливает (если было мягко удалено) оборудование, пишет `CREATE_EQUIPMENT` в аудит.
  - `DeleteEquipment(int id)` (`DELETE api/equipment/{id}`, `[Authorize(Roles = "Администратор")]`) — мягко удаляет оборудование (`IsDeleted = true`, `PollEnabled = false`), пишет `DELETE_EQUIPMENT` в аудит.
  - `UpdateEquipment(int id, EquipmentDto dto)` (`PUT api/equipment/{id}`, `[Authorize(Roles = "Администратор")]`) — обновляет данные оборудования, пишет `UPDATE_EQUIPMENT` в аудит.
  - `DeleteReadingType(int id)` (`DELETE api/equipment/reading-types/{id}`, `[Authorize(Roles = "Администратор")]`) — удаляет тип показания, пишет `DELETE_READING_TYPE` в аудит.
  - `UpdateReadingType(int id, ReadingTypeDto dto)` (`PUT api/equipment/reading-types/{id}`, `[Authorize(Roles = "Администратор")]`) — обновляет тип показания и его пороги, пишет `UPDATE_READING_TYPE` в аудит.

#### Сервисы (`Services/`)
- **`AuthService`** ([AuthService.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Services/AuthService.cs#L13-L349))
  - `VerifyPassword(inputPassword, hashedPassword)` — проверяет пароль через `BCrypt.Verify`.
  - `HashRawPassword(password)` — хеширует пароль через `BCrypt.HashPassword` с фактором `AuthOptions.workFactor`.
  - `GenerateJwtTokens(userId, first, last, middle, roles)` — генерирует access-токен (15 минут, с claim-ами `sub` и `Role`) и refresh-токен (3 дня), упаковывает в `TokenResponse`.
  - `GetUserAsync(id)` — выбирает `UserDto` по `UserId`.
  - `GetUsersAsync(page, pageSize)` — постраничная выборка пользователей с их ролями (`UsersResponce`).
  - `AuthenticateUserAsync(login, passwordRaw, deviceName)` — проверяет логин/пароль, генерирует токены и сохраняет запись `Session`.
  - `RefreshUserTokensAsync(refreshToken)` — валидирует JWT refresh-токена, сверяет сессию в БД, ротирует `RefreshToken` и продлевает `SessionEndDateTime` на 3 дня.
  - `InvalidateSessionAsync(refreshToken)` — удаляет сессию по `RefreshToken`.
  - `RegisterUserAsync(RegisterRequest dto)` — хеширует `dto.HashedPassword`, подбирает роль (или `"Инженер"`) и создаёт `User`.
  - `UpdateUserAsync(id, UserDto dto)` — проверяет уникальность логина и обновляет ФИО/логин пользователя.
  - `ResetPasswordAsync(id, newPassword)` — хеширует и обновляет только поле `HashedPassword` через EF ChangeTracker.
  - `DeleteUserAsync(id)` — удаляет пользователя из БД.
  - `UpdateUserRolesAsync(userId, newRoles)` — очищает текущие роли пользователя и привязывает новые из таблицы `role`.
  - `GetRolesAsync()` — возвращает список имён всех ролей.

- **`EquipmentService`** ([EquipmentService.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Services/EquipmentService.cs#L9-L883))
  - Константа `MaxNotificationsPerBatch = 5` — ограничение количества непрочитанных уведомлений за один ответ.
  - `GetEquipmentLogsAsync(serialNumber, periodType, readingIdentifier, page, pageSize)` — собирает список доступных метрик прибора и пагинированную выборку нештатных логов за период.
  - `GetEquipmentAsync()` — синхронизирует алерты и возвращает все неудалённые приборы, отсортированные по модели и имени.
  - `GetEquipmentAsync(page, pageSize)` — синхронизирует алерты и возвращает страницу оборудования (`EquipmentResponce`).
  - `GetFullGraphDataAsync(serialNumber, periodType)` — возвращает хронологический ряд `GraphPointResponse` за указанный период.
  - `CheckEquipmentExistsAsync(serialNumber)` — проверяет наличие активного оборудования по серийнику.
  - `GetLatestReadingsAsync(serialNumber)` — синхронизирует алерты и читает актуальные метрики из представления `ViewLatestEquipmentReadings`.
  - `SyncAlertsWithDatabaseStateAsync()` — сверяет статусы приборов и последних показаний, автоматически закрывает (`IsResolved = true`) дубли и нормализовавшиеся алерты, создаёт/обновляет активные `Alert` (`WARNING` / `CRITICAL`) и рассылает `UserAlert` всем пользователям.
  - `AddReadingLogAsync(CreateReadingLogDto dto)` — находит или автосоздаёт прибор по IP и `ReadingType` по идентификатору; вычисляет статус (`ok`, `warning`, `error`) по текстам `"n/a"`/`"error"`/`"fail"` и числовым порогам `MinValue`/`MaxValue`.
  - `CreateEquipmentLogAsync(...)` *(private)* — сохраняет `ReadingLog`, обновляет `equipment.StatusId`, перезагружает запись из БД (чтобы подтянуть БД-дефолты) и запускает `SyncAlertsWithDatabaseStateAsync`.
  - `AddReadingLogsBatchAsync(dtos)` — сортирует пачку по `WriteDateTime` и последовательно обрабатывает через `AddReadingLogAsync`.
  - `ExportAgentConfigAsync()` — выгружает из таблиц `Equipment` и `EquipmentCommands` конфигурацию опроса (`List<AgentDeviceConfigDto>`).
  - `ImportAgentConfigAsync(devices)` — создаёт/обновляет приборы, `ReadingType` и команды `EquipmentCommand` по присланному конфигу агента.
  - `GetUnreadUserAlertsAsync(userId)` — синхронизирует алерты, группирует непрочитанные `UserAlert` по оборудованию (старые дубли авто-помечаются прочитанными) и возвращает до `MaxNotificationsPerBatch` записей.
  - `MarkAlertAsReadAsync(userId, userAlertId)` — отмечает пользовательское уведомление прочитанным.
  - `GetFleetSummaryAsync()` — подсчитывает общую сводку: всего приборов, `ok`, `warning`, `error`, количество нерешённых алертов.
  - `CreateEquipmentAsync(dto)` — добавляет новый прибор или «воскрешает» мягко удалённый прибор с тем же серийным номером.
  - `DeleteEquipmentAsync(id)` — выполняет мягкое удаление прибора (`IsDeleted = true`, `PollEnabled = false`).
  - `UpdateEquipmentAsync(id, dto)` — обновляет карточку прибора с проверкой уникальности серийного номера и синхронизацией алертов.
  - `GetReadingTypesAsync(page, pageSize)` — возвращает страницу типов показаний (`ReadingTypeResponce`).
  - `DeleteReadingTypeAsync(id)` — удаляет `ReadingType`.
  - `UpdateReadingTypeAsync(id, dto)` — обновляет `ReadingType` с проверкой уникальности `Identifier`.
  - `ApplyPeriod(...)` *(private static)* — преобразует строковые коды периодов (`HOUR_1`, `TODAY`, `YESTERDAY`, `CURRENT_WEEK`, `LAST_WEEK`, `CURRENT_MONTH`, `LAST_MONTH`, `ALL_TIME`) в границы `startDate`/`endDate`.

- **`AuditLogService`** ([AuditLogService.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Services/AuditLogService.cs#L12-L205))
  - `ResolveClientIp(HttpContext?)` *(static)* — вытаскивает реальный IP из `X-Forwarded-For`, `X-Real-IP` или `RemoteIpAddress`.
  - `NormalizeIpAddress(IPAddress?)` и `NormalizeIpAddress(string?)` *(static)* — переводит IPv4-mapped IPv6 и `::1` в чистый IPv4 (`127.0.0.1`), отрезает порт и обрезает длину до 45 символов.
  - `LogActionAsync(userId, action, entityName, entityId, detailsObj, ipAddress)` — сериализует детали в JSON и сохраняет запись `AdminAuditLog`.
  - `GetAuditLogsAsync(page, pageSize, entityName, actionFilter, userLogin, ipAddress)` — фильтрует и постранично возвращает журнал аудита (`PagedAuditLogsResponse`).

#### Слой данных (`Data/ApplicationDbContext.cs`, `Data/Models/`, `Data/Dtos/`)
- **`ApplicationDbContext`** ([ApplicationDbContext.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/ApplicationDbContext.cs#L9-L232)) — EF Core контекст с 13 `DbSet`-свойствами, методами `OnConfiguring(...)` (подтягивает `DefaultConnection` при отсутствии внешней конфигурации) и `OnModelCreating(...)` (описывает ключи, индексы, check-ограничения, many-to-many `user_role` и привязку view-сущностей).
- **Модели БД (`Data/Models/`)**:
  - `AdminAuditLog` ([AdminAuditLog.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/AdminAuditLog.cs#L11-L44)) — таблица `admin_audit_log` (журнал действий админа с `Details` в `jsonb`).
  - `Alert` ([Alert.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/Alert.cs#L10-L49)) — таблица `alert` (инцидент на приборе со степенью `Severity` и флагом `IsResolved`).
  - `Equipment` ([equipment.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/equipment.cs#L11-L54)) — таблица `equipment` (оборудование: `SerialNumber`, `Name`, `Model`, `IpAddress`, `IsDeleted`, `PollEnabled`).
  - `EquipmentCommand` ([EquipmentCommand.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/EquipmentCommand.cs#L10-L40)) — таблица `equipment_command` (Telnet-команда опроса, `InvalidValue` и интервал `PollIntervalSeconds`).
  - `ReadingLog` ([ReadingLog.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/ReadingLog.cs#L11-L47)) — таблица `reading_log` (историческая запись значения метрики).
  - `ReadingType` ([ReadingType.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/ReadingType.cs#L11-L42)) — таблица `reading_type` (справочник метрик, единиц измерения и допустимых границ `MinValue`/`MaxValue`).
  - `Role` ([role.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/role.cs#L11-L24)) — таблица `role` (роли пользователей).
  - `Session` ([session.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/session.cs#L12-L34)) — таблица `session` (активные refresh-сессии и устройства).
  - `Status` ([status.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/status.cs#L11-L26)) — таблица `status` (справочник статусов `ok`/`warning`/`error`).
  - `User` ([user.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/user.cs#L11-L49)) — таблица `user` (учётка, хеш пароля, ФИО, связи с ролями/сессиями/алертами).
  - `UserAlert` ([UserAlert.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/UserAlert.cs#L10-L35)) — таблица `user_alert` (статус прочтения алерта конкретным пользователем).
  - `ViewLatestEquipmentReading` ([ViewLatestEquipmentReading.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/ViewLatestEquipmentReading.cs#L10-L43)) — keyless-представление `view_latest_equipment_readings` для последних показаний.
  - `ViewNewEquipment` ([ViewNewEquipment.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Models/ViewNewEquipment.cs#L8-L31)) — keyless-представление `view_new_equipment` (в коде сервисов не используется).
- **DTO (`Data/Dtos/`)**:
  - `EquipmentDto` ([EquipmentDto.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/EquipmentDto.cs#L5-L14)) — record карточки прибора.
  - `EquipmentResponce` ([EquipmentResponce.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/EquipmentResponce.cs#L3-L7)) — пагинированный ответ списка приборов.
  - `GraphPointResponse` ([GraphPointResponse.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/GraphPointResponse.cs#L5-L9)) — точка графика (`param`, `value`, `dt`).
  - `LatestReadingResponse` ([LatestReadingResponse.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/LatestReadingResponse.cs#L5-L15)) — актуальная метрика прибора с порогами.
  - `LoginRequest` ([LoginRequest.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/LoginRequest.cs#L5-L8)) — логин/пароль.
  - `PagedLogsResponse` ([PagedLogsResponse.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/PagedLogsResponse.cs#L5-L9)) — логи, список доступных параметров и общее число записей.
  - `ReadingLogResponse` ([ReadingLogResponse.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/ReadingLogResponse.cs#L5-L11)) — элемент таблицы нештатных логов.
  - `ReadingTypeDto` ([ReadingTypeDto.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/ReadingTypeDto.cs#L3-L11)) и `ReadingTypeResponce` ([ReadingTypeResponce.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/ReadingTypeResponce.cs#L3-L7)) — тип показания и его постраничная обёртка.
  - `RefreshRequest` ([RefreshRequest.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/RefreshRequest.cs#L5-L7)) — запрос с `refreshToken`.
  - `RegisterRequest` ([RegisterRequest.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/RegisterRequest.cs#L3-L11)) — данные регистрации нового пользователя.
  - `TokenResponse` ([TokenResponse.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/TokenResponse.cs#L5-L12)) — access/refresh токены, ФИО и роли.
  - `UpdateUserRolesDto` ([UpdateUserRolesDto.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/UpdateUserRolesDto.cs#L3-L6)) — список ролей для обновления.
  - `UserDto` ([UserDto.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/UserDto.cs#L3-L12)) и `UsersResponce` ([UsersResponce.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/UsersResponce.cs#L3-L7)) — профиль пользователя и страница пользователей.
  - Из [SignalExtendedDtos.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Server/Data/Dtos/SignalExtendedDtos.cs#L7-L88): `CreateReadingLogDto`, `AgentParamConfigDto`, `AgentDeviceConfigDto`, `AdminAuditLogDto`, `PagedAuditLogsResponse`, `UserAlertDto`, `FleetSummaryDto`.

---

### 1.2. Подмодуль `Signal.agent` (агент опроса оборудования)

- **`Program`** ([Program.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.agent/Program.cs#L11-L45))
  - `Main(string[] args)` — запрашивает из консоли хост и порт API, настраивает `HttpClient`, DI-контейнер и запускает `NetworkPollingService` как `BackgroundService`.
- **`AgentConfigurationManager`** ([Program.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.agent/Program.cs#L47-L80))
  - `LoadLocalConfigAsync(filePath = "devices.json")` — читает и десериализует список `DeviceConfig` из локального JSON (создаёт пустой `[]`, если файла нет).
- **`OfflineTelemetryQueue`** ([Program.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.agent/Program.cs#L82-L159))
  - `EnqueueAsync(CreateReadingLogDto dto)` — потокобезопасно (через `SemaphoreSlim`) дописывает неотправленную метрику в файл `telemetry_queue.jsonl`.
  - `FlushIfAvailableAsync(HttpClient httpClient, int batchSize = 50)` — вычитывает кэш, сортирует по времени и досылает пачками на `api/equipment/logs/batch`, удаляя файл после полной отправки.
- **`NetworkPollingService`** ([Program.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.agent/Program.cs#L161-L365))
  - `ExecuteAsync(CancellationToken)` — бесконечный цикл каждые 10 секунд: сбрасывает офлайн-очередь, перечитывает `devices.json` и опрашивает каждое устройство.
  - `PollDeviceAsync(DeviceConfig device)` — открывает TCP-сокет (порт по умолчанию `23`), проходит Telnet-авторизацию (`Enter name:` / `Enter password:`), ждёт приглашения `(Q=Quit) Telnet-->`, шлёт команды, парсит значения и отправляет на `api/equipment/logs` (при сбое — в `OfflineTelemetryQueue`), затем посылает `Q`.
  - `ParseHostAndPort(endpoint, defaultPort = 23)` *(private static)* — разбирает IPv4/IPv6/домен с портом.
  - `ReadUntilTimeoutOrTokenAsync(reader, token)` *(private)* — побайтно читает поток с 5-секундным таймаутом до появления ожидаемого токена.
  - `ExtractValueFromResponse(rawResponse)` *(private)* — выделяет значение после `=` в первой непустой строке ответа.
  - `ProcessValue(value, ParamConfig param)` *(private)* — заменяет `Uncorrect`-значение на `"n/a"` и маппит коды через словарь `Annotations` (отсутствующие в словаре значения также превращаются в `"n/a"`).
- **Модели и DTO**:
  - `DeviceConfig` ([DeviceConfig.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.agent/Models/DeviceConfig.cs#L5-L11)) — `Ip`, `Login`, `Password`, `Params`.
  - `ParamConfig` ([ParamConfig.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.agent/Models/ParamConfig.cs#L3-L10)) — `Command`, `Name`, `Uncorrect`, `PollIntervalSeconds`, `Annotations`.
  - `CreateReadingLogDto` ([CreateReadingLogDto.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.agent/Dtos/CreateReadingLogDto.cs#L5-L11)) — локальная копия DTO отправки показания (в `Signal.Server.Data.Dtos`).

---

### 1.3. Подмодуль `Signal.ModemEmulator` (эмулятор Telnet-модема)

- **Top-level CLI в [Program.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.ModemEmulator/Program.cs#L1-L166)** — загружает/создаёт `modem_config.json`, применяет CLI-флаги (`--port`, `--ip`, `--login`, `--password`, `--mode`), запускает `TelnetModemServer` в фоне и крутит интерактивную консоль управления (`status`, `mode`, `set`, `clear`, `auto`, `help`, `exit`).
  - `ApplyModeByName(service, name)` — переводит строковое имя режима в `ModemSimulationMode`.
  - `PrintHelp()` — выводит подсказку по консольным командам.
- **`ModemConfig`** ([ModemConfig.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.ModemEmulator/Models/ModemConfig.cs#L6-L31)) — конфигурация эмулятора (`ListenIp`, `Port`, `ModemAddress`, `Login`, `Password`, `EchoInput`, `AutoDrift`, `CustomMetrics`).
- **`ModemSimulationMode`** ([ModemStateService.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.ModemEmulator/Services/ModemStateService.cs#L6-L12)) — enum режимов симуляции: `Normal`, `NoLock`, `Warning`, `Overheat`.
- **`ModemStateService`** ([ModemStateService.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.ModemEmulator/Services/ModemStateService.cs#L14-L263))
  - Конструктор `ModemStateService(ModemConfig)` — задаёт адрес модема, базовые статические метрики (`TXO`, `TTC`, `FLT`, `LKS`, `TXF`, `RXF`, `SNM`, `CID`) и ручные переопределения из `CustomMetrics`.
  - `SetMode(ModemSimulationMode)` — сбрасывает ручные оверрайды и выставляет значения под выбранный сценарий.
  - `SetMetric(commandCode, value)` / `ClearOverride(commandCode)` — ручная фиксация/сброс метрики.
  - `HandleComtechCommand(rawCommand)` — парсит команды формата `<0000/EBN?` (чтение) и `<0000/EBN=14.2` (запись), возвращает ответ вида `>0000/EBN=...`.
  - `GetMetricValue(commandCode)` — выдаёт текущее значение метрики (с учётом ручных правок и автодрейфа).
  - `GetSnapshot()` — снимает слепок всех основных метрик без срабатывания автодрейфа.
  - `ApplySmallDriftLocked()` / `NextDelta()` / `FormatSignedTemp()` *(private)* — имитация плавного шума метрик и форматирование температуры со знаком `+`.
- **`TelnetModemServer`** ([TelnetModemServer.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.ModemEmulator/Services/TelnetModemServer.cs#L8-L256))
  - `StartAsync(CancellationToken)` — поднимает `TcpListener` и принимает клиентов асинхронно.
  - `HandleClientAsync(TcpClient, CancellationToken)` *(private)* — обслуживает Telnet-сессию: приветствие, 3 попытки авторизации (`Enter name:` / `Enter password:`), цикл команд с приглашением `(Q=Quit) Telnet-->` и выходом по `Q`/`QUIT`/`EXIT`.
  - `WriteAsciiAsync(...)` *(private static)* — отправка ASCII-строк в поток.
  - `TelnetLineReader` *(private sealed class)* — побайтный парсер ввода с методами `ReadLineAsync(echo, ct)` (поддержка CR/LF, Backspace/DEL, эха) и `SkipTelnetIacAsync(ct)` (пропуск Telnet IAC/SB переговоров).

---

### 1.4. Подмодуль `Signal.Test` (xUnit-тесты сервера)

- **`DbTestBase`** ([DbTestBase.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Test/DbTestBase.cs#L6-L25)) — базовый класс тестов с изолированной EF Core InMemory БД (`IDisposable`).
- **`TestApplicationDbContext`** ([TestApplicationDbContext.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Test/TestApplicationDbContext.cs#L6-L14)) — наследник `ApplicationDbContext` с пустым `OnConfiguring` для подмены провайдера в тестах.
- **`AuthServiceTests`** ([AuthServiceTests .cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Test/AuthServiceTests%20.cs#L8-L91)) — 4 юнит-теста: `GetUserAsync_UserExists_ReturnUserDto`, `GetUserAsync_UserDoesNotExist_ReturnNull`, `UpdateUserAsync_LoginIsAlreadyTaken_ThrowException`, `HashPassword_VerifyPassword_ShouldWorkInPair`.
- **`EquipmentServiceTests`** ([EquipmentServiceTests.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Server/Signal.Test/EquipmentServiceTests.cs#L8-L70)) — 2 юнит-теста: `GetEquipmentLogsAsync_CorrectParams_ReturnFilteredOutOkStatusLogsResponceWithPagination`, `CheckEquipmentExistsAsync_EquipmentExists_ReturnTrue`.

---

## 2. Модуль Android (`Signal.Andriod`)

Мобильный клиент мониторинга на Kotlin + Jetpack Compose + Retrofit/OkHttp + Vico Charts.

#### Точка входа и Application
- **`MainActivity`** ([MainActivity.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/MainActivity.kt#L24-L42))
  - `onCreate(Bundle?)` — включает `enableEdgeToEdge()`, подключает `SignalTheme` и корневой экран `AppNavigationScreen(appViewModel)`.
- **`SignalApplication`** ([SignalApplication.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/models/SignalApplication.kt#L6-L17))
  - `onCreate()` — инициализирует синглтон `TokenManager` в `companion object`.

#### Сеть и хранение токенов (`services/`)
- **`ApiService`** ([ApiService.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/services/ApiService.kt#L29-L70)) — Retrofit-интерфейс с эндпоинтами:
  - `login(LoginRequest, deviceName)` -> `POST api/auth/login`
  - `refreshTokens(RefreshRequest)` -> синхронный `Call<TokenResponse>` на `POST api/auth/refresh` (для `Authenticator`)
  - `refreshTokensAsync(RefreshRequest)` -> suspend `POST api/auth/refresh` (для автологина)
  - `logoutServer(RefreshRequest)` -> `POST api/auth/logout`
  - `getEquipmentLogs(serialNumber, period, identifier, page, pageSize)` -> `GET api/equipment/{serialNumber}/logs`
  - `getEquipmentList()` -> `GET api/equipment`
  - `checkApiHealth(url)` -> `GET` по произвольному `@Url` для проверки `/api/ping`
  - `getFullGraphData(serialNumber, period)` -> `GET api/equipment/{serialNumber}/graph`
  - `getLatestReadings(serialNumber)` -> `GET api/equipment/{serialNumber}/latest`
- **`NetworkClient`** ([ApiService.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/services/ApiService.kt#L72-L162))
  - `init(MainUiState, TokenManager?)` — пересобирает базовый URL из адреса/порта/протокола, вешает `authInterceptor` (добавляет `Bearer` из `TokenManager`) и `tokenAuthenticator` (синхронно обновляет протухший токен через `refreshTokens` при `401`, при ошибке чистит токены).
  - `getApi()` — отдаёт инициализированный `ApiService` (или кидает `UninitializedPropertyAccessException`).
  - `Response.responseCount` *(private extension)* — считает глубину цепочки `priorResponse` для защиты от бесконечных повторов `401`.
- **`TokenManager`** ([TokenManager.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/services/TokenManager.kt#L9-L62))
  - `createEncryptedPrefs()` *(private)* — создаёт `EncryptedSharedPreferences` (`AES256_GCM` / `AES256_SIV`).
  - `deleteAllEncryptedFiles()` *(private)* — удаляет повреждённые файлы шифрованных преференсов при сбое расшифровки.
  - `getAccessToken()`, `getRefreshToken()`, `saveTokens(access, refresh)`, `clearTokens()` — чтение, сохранение и очистка JWT-токенов.

#### ViewModel (`viewmodel/AppViewModel.kt`)
- **`AppViewModel`** ([AppViewModel.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/viewmodel/AppViewModel.kt#L31-L520)) — держит `StateFlow<MainUiState>`, `SharedPreferences` (`"app_prefs"`) и логику всего приложения:
  - `updateClient()` — переинициализирует `NetworkClient`.
  - `loadDataForCurrentView()` — подгружает данные под текущий `ViewMode` (`LATEST`, `GRAPH`, `TABLE`).
  - `loadAllData()` — загружает список оборудования, выбирает устройство (из состояния или сохранённое в префах) и подтягивает данные для активного режима просмотра.
  - `setFirstParam()` — выбирает первый параметр из `availableParams`, если ещё не выбран.
  - `loadLatestReadings()` / `loadDeviceData()` / `loadGraphData()` — загрузка актуальных карточек, таблицы логов (по 8 строк на страницу) или точек графика (с заменой `"n/a"` на `null` в `loadGraphData`).
  - `selectDevice(id)` — сохраняет выбранный `serialNumber` в `SharedPreferences` и перезагружает данные.
  - `refreshData()` — pull-to-refresh обёртка над `loadAllData()`.
  - `tryAutoLogin()` *(private)* — при старте пробует обновить сессию по сохранённому `refreshToken`.
  - `login(loginText, passwordText)` — авторизует пользователя, сохраняет токены, собирает ФИО и открывает `MONITORING`.
  - `loadConnectionSettings(...)` / `saveSettings(...)` / `onSettingsInputChanged(...)` / `checkConnection(...)` — управление настройками сервера, валидация адреса/порта и тест-пинг `/api/ping`.
  - `validateAddress(address)` / `validatePort(port)` *(private)* — regex-валидация IPv4/домена и диапазона порта `1..65535`.
  - `navigateTo(screen)` — переключение между `MONITORING`, `SETTINGS`, `CONTACT`.
  - `logout()` — дёргает `logoutServer`, очищает токены и выбранный прибор, возвращает на экран входа.
  - `selectPeriod(period)` / `selectParamIdentifier(identifier)` / `changePage(page)` / `toggleViewMode(newMode)` — управление фильтрами, пагинацией и режимом отображения.
  - `getCurrentFormattedTime()` *(private)* — форматирует время обновления `dd.MM.yyyy HH:mm:ss`.
  - `getParamColor(paramId)` — детерминированно вычисляет цвет для метрики по `hashCode()`.
  - `getDeviceName()` — возвращает строку `MANUFACTURER MODEL` для заголовка `X-Device-Name`.

#### Экраны и UI-компоненты (`screens/`, `ui/theme/`)
- `AppNavigationScreen(vm)` ([AppNavigationScreen.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/screens/AppNavigationScreen.kt#L20-L76)) — корневой роутер: экран спиннера при автологине, `AuthorizationScreen` / `SettingsScreen` до входа, или `MainNavigationContainer` после авторизации.
- `AuthorizationScreen(...)` ([AuthorizationScreen.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/screens/AuthorizationScreen.kt#L28-L141)) — форма входа с полями логина/пароля, переключением видимости пароля и кнопкой перехода в настройки.
- `ContactScreen()` и `LinkedText(...)` ([ContactScreen.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/screens/ContactScreen.kt#L34-L111)) — экран обратной связи с кликабельными ссылками на GitHub и `mailto:` (подставляет модель устройства и версию Android).
- `SettingsScreen(...)` ([SettingsScreen.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/screens/SettingsScreen.kt#L46-L216)) — форма настройки IP/домена, порта, переключателя HTTPS, проверки соединения и сохранения.
- Компоненты в [MainScreen.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/screens/MainScreen.kt#L130-L1140):
  - `MainNavigationContainer(vm)` — боковое меню (`ModalNavigationDrawer`), `TopAppBar` с ФИО, `PullToRefreshBox` и `HorizontalPager` (страница `0` — дашборд, `1` — список приборов).
  - `DashboardScreen(...)` — фильтр-чипсы параметров, выбор периода, переключатель режимов: график на Vico (`CartesianChartHost` с зумом и маркером), таблица нештатных логов с пагинацией и список карточек актуальных показаний.
  - `LatestReadingCard(...)` — карточка актуальной метрики с порогом `min | max`, значением и иконкой статуса.
  - `PaginationControl(...)` — панель постраничной навигации (`◀◀`, `◀`, `page / maxPages`, `▶`, `▶▶`).
  - `DeviceListScreen(...)` — список оборудования, сгруппированный по `model` со сворачиваемыми `stickyHeader`-секциями.
  - `LoadingStateScreen()` / `EmptyStateScreen(onRefresh)` — экраны загрузки и отсутствия подключения с кнопкой повтора.
- Тема (`ui/theme/`): палитра [Color.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/ui/theme/Color.kt#L6-L16) (`SignalPurple` и светлые/тёмные цвета), `SignalTheme` / `DarkColorScheme` / `LightColorScheme` ([Theme.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/ui/theme/Theme.kt#L18-L61)) и `Typography` ([Type.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/ui/theme/Type.kt#L10-L17)).

#### Модели, Enum-ы, DTO и тесты (`models/`, `dtos/`, `test/`)
- **Модели**:
  - `MainUiState` ([MainUiState.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/models/MainUiState.kt#L8-L40)) — единый state-объект экрана и сетевых настроек.
  - `AppScreen` ([AppScreen.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/models/AppScreen.kt#L3-L5)) — экраны (`MONITORING`, `SETTINGS`, `CONTACT`).
  - `ViewMode` ([ViewMode.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/models/ViewMode.kt#L3-L7)) — режимы дашборда (`LATEST`, `GRAPH`, `TABLE`).
  - `PeriodType` ([PeriodType.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/models/PeriodType.kt#L6-L15)) — временные периоды со ссылками на строковые ресурсы.
  - `ConnectionStatus` ([ConnectionStatus.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/models/ConnectionStatus.kt#L3-L7)) — статус пинга (`NOT_TESTED`, `SUCCESS`, `FAILED`).
  - `UnitSettings` ([UnitSettings.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/main/java/com/rtsr/signal/models/UnitSettings.kt#L3-L7)) — модель настроек (`address`, `port`, `poolPeriod`); в остальном коде не используется.
- **DTO (`dtos/`)**: `EquipmentDto`, `GraphPointDto`, `LatestReadingResponse`, `LoginRequest`, `PagedLogsDto`, `PingResponse`, `ReadingLogDto`, `RefreshRequest`, `TokenResponse`.
- **Тесты**: `ExampleUnitTest` ([ExampleUnitTest.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/test/java/com/rtsr/signal/ExampleUnitTest.kt#L12-L17)) и `ExampleInstrumentedTest` ([ExampleInstrumentedTest.kt](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.Andriod/app/src/androidTest/java/com/rtsr/signal/ExampleInstrumentedTest.kt#L17-L23)) — стандартные шаблонные тесты Android Studio.

---

## 3. Модуль Desktop (`Signal.desktop`)

Решение [Signal.desktop.slnx](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal.desktop.slnx) содержит кроссплатформенный Avalonia MVVM-проект **`Signal`** (панель администратора). Рядом в папке `Signal.desktop/Signal.desktop` лежит не подключённая к solution WPF-заглушка.

### 3.1. Основной проект `Signal` (Avalonia UI)

#### Точка входа, инфраструктура и ресурсы
- **`Program`** ([Program.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Program.cs#L6-L20)) — `Main(string[] args)` и `BuildAvaloniaApp()`, настраивает Avalonia-приложение с `UsePlatformDetect`, DevTools в Debug и Inter-шрифтом.
- **`App`** ([App.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/App.axaml.cs#L13-L51))
  - `Initialize()` — загружает `App.axaml`.
  - `OnFrameworkInitializationCompleted()` — открывает `LoginWindow` и подписывается на `Exit`.
  - `ConfigureServices(...)` — пустая заготовка под DI (`ServiceProvider` не инициализируется).
  - `OnApplicationExit(...)` — при закрытии вызывает `ApiService.Instance.LogutAsync()`, если есть `AccessToken`.
- **`ViewLocator`** ([ViewLocator.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewLocator.cs#L15-L37)) — `IDataTemplate`, резолвит View по имени ViewModel (`Build` / `Match`).
- **`Resources`** ([Resources.Designer.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Properties/Resources.Designer.cs#L25-L62)) — автогенерированный класс доступа к `.resx`-ресурсам.

#### Сервисы и контекст (`Services/`)
- **`ApiService`** ([ApiService.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Services/ApiService.cs#L11-L359)) — потокобезопасный синглтон (`Instance`) для всех HTTP-вызовов к API:
  - `ConfigureClient()` — читает `SettingsService.Load()`, собирает цепочку `AuthTokenHandler -> HttpClientHandler` и создаёт `HttpClient`.
  - `CheckConnectionAsync(Uri)` — GET-пинг и проверка `service == "SignalTrack.Api"`.
  - `LoginAsync(loign, password)` / `LogutAsync()` / `RefreshTokensAsync()` — вход, выход и обновление токенов с записью в `SessionContext`.
  - Пользователи и роли: `GetUsersAsync(page)`, `GetUserAsync(id)`, `DeleteUserAsync(id)`, `UpdateUserAsync(id, UserDto)`, `UpdateUserRolesAsync(id, UpdateUserRolesDto)`, `ResetUserPasswordAsync(id, newPassword)`, `GetRolesAsync()`, `AddUserAsync(RegisterRequest)`.
  - Оборудование: `GetEquipmentAsync(page)`, `AddEquipmentAsync(EquipmentDto)`, `DeleteEquipmentAsync(id)`, `UpdateEquipmentAsync(id, EquipmentDto)`.
  - Типы показаний: `GetReadingTypesAsync(page)`, `DeleteReadingTypeAsync(id)`, `UpdateReadingTypeAsync(id, ReadingTypeDto)`.
  - Аудит и конфиг агента: `GetAuditLogsAsync(...)`, `GetAgentConfigAsync()`, `SaveAgentConfigAsync(devices)`.
- **`AuthTokenHandler`** ([AuthTokenHandler.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Services/AuthTokenHandler.cs#L13-L81)) — `DelegatingHandler`:
  - `SendAsync(...)` — подставляет `Bearer` из `SessionContext.AccessToken`; при `401` на защищённых маршрутах вызывает `TryRefreshTokensAsync()` и повторяет запрос. Для auth-запросов добавляет `X-Device-Name` из `GetDeviceName()`, но только внутри ветки `401`.
  - `TryRefreshTokensAsync()` / `GetDeviceName()` *(private)* — обновление токенов и определение имени ПК/ОС.
- **`SessionContext`** ([SessionContext.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Services/SessionContext.cs#L7-L12)) — статическое хранилище `AccessToken`, `RefreshToken`, `FullName` в памяти.
- **`SettingsService`** ([SettingsService.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Services/SettingsService.cs#L8-L51)) — `Save(NetworkSettings)` и `Load()` для `%AppData%/signal/network_settings.json` + событие `SettingsChanged`.

#### Модели и DTO (`Models/`, `Dtos/`)
- **Модели (`Models/`)**:
  - `DeviceConfig` ([DeviceConfig.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Models/DeviceConfig.cs#L5-L11)) — устройство в конфиге агента (`Ip`, `Login`, `Password`, `Params`).
  - `ParamConfig` ([ParamConfig.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Models/ParamConfig.cs#L5-L11)) — параметр опроса (`Command`, `Name`, `Uncorrect`, `Annotations`).
  - `NetworkSettings` ([NetworkSettings.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Models/NetworkSettings.cs#L3-L9)) — настройки подключения (`Address`, `Port`, `UseHttps`, `AgentConfigFolderPath`).
  - `MainViewModelHandler` ([MainViewModelHandler.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Models/MainViewModelHandler.cs#L5-L18)) — статическая обёртка, хранящая единственный экземпляр `MainWindowViewModel` для навигации со страниц.
  - `RoleSelectionItem` ([RoleSelectionItem.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Models/RoleSelectionItem.cs#L8-L12)) — `ObservableObject` с `IsSelected` и `RoleName` для чекбоксов ролей.
- **DTO (`Dtos/`)**: `AuditLogDto` (с вычисляемым `DisplayIpAddress`), `PagedAuditLogsResponse`, `EquipmentDto`, `EquipmentResponce`, `LoginRequest`, `PingResponce`, `ReadingTypeDto`, `ReadingTypeResponce`, `RegisterRequest`, `TokenResponse`, `UpdateUserRolesDto`, `UserDto`, `UsersResponce`.

#### ViewModel-и (`ViewModels/`)
- **`ViewModelBase`** ([ViewModelBase.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/ViewModelBase.cs#L5-L7)) — базовый класс на основе `ObservableObject`.
- **`LoginWindowViewModel`** ([LoginWindowViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/LoginWindowViewModel.cs#L16-L62)) — команды `OpenSettings` (модальное окно настроек) и `LoginAsync` (валидация полей, вход через `ApiService.Instance`, открытие `MainWindow`).
- **`MainWindowViewModel`** ([MainWindowViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/MainWindowViewModel.cs#L14-L92)) — боковое меню и навигация (`ToggleMenu`, `NavigateToUsersPage`, `OpenSettingsAsync`, `OpenUsersPage`, `OpenEquipmentPage`, `OpenReadingTypePage`, `OpenJsonConfigPage`, `OpenAuditLogsPage`, `ExitApplication`).
- **`SettingsWindowViewModel`** ([SettingsWindowViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/SettingsWindowViewModel.cs#L11-L124)) — валидация адреса/порта (`ValidateInput`), отслеживание несохранённых правок (`UpdateSavedState`), команды `TryConnectAsync` (тест `/api/ping`) и `SaveSettings` (сохранение и переконфигурация `ApiService`).
- **`UsersPageViewModel`** ([UsersPageViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/UsersPageViewModel.cs#L12-L87)) — загрузка и пагинация пользователей (`LoadUsersAsync`, `NextPageAsync`, `PrevPageAsync`, `AddUserAsync`, `EditUserAsync`, `DeleteUserAsync`).
- **`UserRedactorPageViewModel`** ([UserRedactorPageViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/UserRedactorPageViewModel.cs#L16-L126)) — создание/редактирование пользователя, выбор ролей и сброс пароля (`InitializeAsync`, `SaveAsync`, `Close`).
- **`EquipmentPageViewModel`** ([EquipmentPageViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/EquipmentPageViewModel.cs#L14-L86)) — таблица и пагинация оборудования (`LoadEquipmentAsync`, `NextPageAsync`, `PrevPageAsync`, `AddEquipmentAsync`, `EditEquipmentAsync`, `DeleteEquipmentAsync`).
- **`EquipmentRedactorPageViewModel`** ([EquipmentRedactorPageViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/EquipmentRedactorPageViewModel.cs#L15-L101)) — создание/редактирование прибора (`SaveAsync`, `Close`).
- **`ReadingTypesPageViewModel`** ([ReadingTypesPageViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/ReadingTypesPageViewModel.cs#L14-L79)) — список и пагинация типов показаний (`LoadReadingTypesAsync`, `NextPageAsync`, `PrevPageAsync`, `EditReadingTypeAsync`, `DeleteReadingTypeAsync`).
- **`ReadingTypeRedactorPageViewModel`** ([ReadingTypeRedactorPageViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/ReadingTypeRedactorPageViewModel.cs#L10-L68)) — редактирование типа показаний и его порогов (`SaveAsync`, `Close`).
- **`AuditLogsPageViewModel`** ([AuditLogsPageViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/AuditLogsPageViewModel.cs#L11-L100)) — просмотр аудита с фильтрами (`EntityFilter`, `ActionFilter`, `UserLoginFilter`, `IpAddressFilter`), пагинацией и командами `LoadAuditLogsAsync`, `ApplyFilterAsync`, `ResetFilterAsync`, `NextPageAsync`, `PrevPageAsync`.
- **`JsonConfigPageViewModel`** ([JsonConfigPageViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/JsonConfigPageViewModel.cs#L18-L424)) — визуальный редактор `configs/devices.json` с подпиской на `SettingsService.SettingsChanged` через `WeakReference`:
  - `LoadConfig()`, `SaveConfig()`, `ApplyConfigToAgent()` (копирует `devices.json` в папку агента из настроек).
  - `ExportConfigAsync()`, `ImportConfigAsync()` — системные диалоги сохранения/открытия JSON-файла через `StorageProvider`.
  - `UploadToServerAsync()`, `ImportFromServerAsync()` — синхронизация конфига агента с сервером (при импорте с сервера бережно сохраняет локальные `Login`/`Password`/`Annotations`).
  - `AddParam()`, `DeleteParam()`, `AddAnnotation()`, `DeleteAnnotation()`, `SyncAnnotationsToDictionary()` — управление параметрами и словарями аннотаций.
- **`AnnotationItemViewModel`** ([AnnotationItemViewModel.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/ViewModels/AnnotationItemViewModel.cs#L7-L28)) — пара `Key`/`Value` для редактирования словаря аннотаций с коллбэком `onChanged`.

#### Представления (`Views/*.axaml.cs`)
Code-behind классы связывают XAML/AXAML с соответствующими ViewModel-ами и вызывают начальную загрузку по событию `Loaded`:
- Окна: `LoginWindow` ([LoginWindow.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/LoginWindow.axaml.cs#L9-L16)), `MainWindow` ([MainWindow.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/MainWindow.axaml.cs#L7-L16)), `SettingsWindow` ([SettingsWindow.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/SettingsWindow.axaml.cs#L8-L14)).
- Страницы: `UsersPage` ([UsersPage.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/UsersPage.axaml.cs#L8-L20)), `UserRedactorPage` ([UserRedactorPage.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/UserRedactorPage.axaml.cs#L11-L23)), `EquipmentPage` ([EquipmentPage.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/EquipmentPage.axaml.cs#L10-L22)), `EquipmentRedactorPage` ([EquipmentRedactorPage.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/EquipmentRedactorPage.axaml.cs#L10-L16)), `ReadingTypesPage` ([ReadingTypesPage.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/ReadingTypesPage.axaml.cs#L10-L22)), `ReadingTypeRedactorPage` ([ReadingTypeRedactorPage.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/ReadingTypeRedactorPage.axaml.cs#L10-L16)), `AuditLogsPage` ([AuditLogsPage.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/AuditLogsPage.axaml.cs#L8-L20)), `JsonConfigPage` ([JsonConfigPage.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/JsonConfigPage.axaml.cs#L9-L20)), `SessionsPage` ([SessionsPage.axaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal/Views/SessionsPage.axaml.cs#L7-L12) — пустая страница-заглушка).

### 3.2. Заброшенный шаблонный проект `Signal.desktop/Signal.desktop` (WPF)

В решение не включён и содержит только стандартные пустые классы шаблона WPF:
- `App` ([App.xaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal.desktop/App.xaml.cs#L10-L12))
- `MainWindow` ([MainWindow.xaml.cs](file:///c:/Users/THUNDER/Documents/repos/rursach/Pract/Signal.desktop/Signal.desktop/MainWindow.xaml.cs#L17-L23))

---

## 4. Замеченные особенности, косяки и неиспользуемые заготовки

1. **Безопасность и авторизация (`Signal.Server`)**:
   - Эндпоинт `POST api/auth/register` и часть методов `EquipmentController` (`admin-panel`, `reading-types`, `logs`, `logs/batch`, `agent-config`) не закрыты атрибутом `[Authorize]`; при анонимном вызове `SaveAgentConfig` в аудит попадёт `userId = null`.
   - В `RegisterRequest` поле сырого пароля названо `HashedPassword`, хотя сервер сам хеширует его в `AuthService.RegisterUserAsync`.
   - Ключ подписи JWT (`AuthOptions.secretKey`) захардкожен в исходнике.
2. **Опрос в `Signal.agent`**:
   - Цикл `NetworkPollingService.ExecuteAsync` ждёт фиксированные 10 секунд, не используя `ParamConfig.PollIntervalSeconds`.
3. **Заголовок `X-Device-Name` в Desktop (`Signal.desktop`)**:
   - В `AuthTokenHandler.SendAsync` заголовок `X-Device-Name` выставляется только внутри ветки `if (response.StatusCode == HttpStatusCode.Unauthorized)` — при успешном логине сервер его не получает и записывает сессию как `"Unknown Android Device"`.
4. **Нестыковки в `Signal.Andriod`**:
   - В `AppViewModel.loadAllData()` для режима `GRAPH` не выполняется очистка `"n/a"` -> `null` (в отличие от `loadGraphData()`).
   - В `MainUiState` дефолтный `apiPort` указан `"22"`, хотя `AppViewModel` сразу перезаписывает его значением `"5000"` из `SharedPreferences`.
   - `UnitSettings` и `ExampleInstrumentedTest` (проверяет `"com.example.signal"`) остались в виде незадействованных/шаблонных кусков.
5. **Заготовки в `Signal.desktop`**:
   - Неиспользуемые `SessionsPage`, `App.ServiceProvider` и пустой WPF-проект `Signal.desktop/Signal.desktop`.
   - В `UsersPageViewModel`, `EquipmentPageViewModel` и `ReadingTypesPageViewModel` при открытии редактора (`Add*`/`Edit*`) сразу же вызывается `Load*Async()` до завершения редактирования.
   - В `UsersPageViewModel` и `ReadingTypesPageViewModel` при 0 записей `TotalPages` становится `0` (нет `Math.Max(1, ...)`), а у `SettingsWindowViewModel.TryConnectCommand` / `SaveSettingsCommand` не настроены предикаты `CanExecute` несмотря на `[NotifyCanExecuteChangedFor]`.
