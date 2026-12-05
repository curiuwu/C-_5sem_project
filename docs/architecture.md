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
  AspNetUsers ||--o{ Bookings : owns
  Spaces ||--o{ Resources : contains
  Tariffs ||--o{ Resources : prices
  Resources ||--o{ Bookings : reserved
  Bookings ||--o{ BookingSlots : occupies
  Resources ||--o{ BookingSlots : locks
  Spaces {
    int Id PK
    string Name
    string Kind
    bool IsActive
  }
  Resources {
    int Id PK
    int SpaceId FK
    int TariffId FK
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
    int ResourceId PK,FK
    datetime StartUtc PK
    int BookingId FK
  }
```

Ключ слота не включает пользователя или ID брони, иначе разные брони смогли бы занять один час. Пересечение определяется занятыми часами [start,end), последний конец не включён. Сервер заново проверяет расписание и тариф при сохранении, предварительный quote не резервирует место.
