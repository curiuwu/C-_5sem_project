# Архитектура

```mermaid
flowchart LR
  Browser[React / TypeScript] -->|HTTP same-origin, cookie + CSRF| API[ASP.NET Core endpoints]
  API --> App[Application services]
  App --> Rules[Domain: расписание, цена, статусы]
  App --> EF[EF Core / Identity]
  EF --> DB[(SQLite)]
```

Один backend-проект разделён по ответственности, чтобы сохранить простоту учебного проекта. Контроллеры/endpoints не являются единственным местом бизнес-логики. Production-сборка frontend размещается в wwwroot; при разработке Vite проксирует /api.

```mermaid
erDiagram
  Users ||--o{ Bookings : owns
  Users ||--o{ AspNetUserRoles : assigned
  Roles ||--o{ AspNetUserRoles : grants
  Room_Types o|--o{ Rooms : classifies
  Rooms ||--o{ Resources : contains
  Rooms ||--o{ RoomTables : contains
  RoomTables o|--o{ Resources : groups
  Tariffs ||--o{ Resources : prices
  Resources ||--o{ Bookings : reserved
  Bookings ||--o{ BookingSlots : occupies
  Resources ||--o{ BookingSlots : locks
  Rooms {
    int Id PK
    int RoomTypeId FK
    string Name
    string Kind
    bool IsActive
  }
  Resources {
    int Id PK
    int RoomId FK
    int TariffId FK
    int TableId FK
    int SeatNumber
    string Kind
    int Capacity
    bool IsActive
    double X
    double Y
    double Width
    double Height
    double Rotation
  }
  Tariffs {
    int Id PK
    long HourlyRateKopecks
  }
  Bookings {
    int Id PK
    string UserId FK
    int ResourceId FK
    datetime StartUtc
    datetime EndUtc
    long TotalKopecks
    string Status
  }
  BookingSlots {
    int Id PK
    int ResourceId FK
    datetime StartUtc
    int BookingId FK
  }
```

Уникальный индекс слота содержит идентификатор ресурса и начало часа. Пересечение определяется занятыми часами [start,end). Сервер заново проверяет расписание и тариф при сохранении. Предварительный расчёт стоимости не резервирует место.

В Лофте места группируются в столы, но в новых бронях блокируется только выбранное место. Слоты действующих броней целого стола сохраняются для всех его мест и освобождаются вместе при отмене.

Физическая схема также содержит таблицы отзывов, событий и регистраций, допуслуг и уведомлений. Эти таблицы задают связи хранения данных. Пользовательские сценарии для них не входят в реализацию выбора места. Таблиц лояльности и наград в схеме нет.
