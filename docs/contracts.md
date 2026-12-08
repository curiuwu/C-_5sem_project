# Контракт сайта «Точка»

Стек: .NET 10, ASP.NET Core, EF Core SQLite, ASP.NET Core Identity (cookie), React + TypeScript + Vite + React Router + CSS Modules. Backend — один проект с каталогами Domain/Application/Infrastructure/Endpoints. UI и API в production на одном origin; Vite proxy /api -> http://127.0.0.1:5080.

Пользователь подтвердил: независимые рабочие места и переговорные без вложенных бронирований; каждый день 09:00–21:00 Europe/Moscow; шаг/минимум 1 час, максимум 8 часов; 30 дней вперёд; отмена строго до начала; почасовой тариф без оплаты. Принято: горизонт — даты от сегодня до сегодня+30 включительно; оба конца на целом часе, один московский день. UTC в хранении, московское время в интерфейсе. Валюта RUB, суммы в целых копейках; цена фиксируется в брони.

## HTTP

JSON camelCase. Ошибки ProblemDetails {title,status,detail,errors?}. POST/PUT/PATCH/DELETE требуют X-CSRF-TOKEN, полученный GET /api/auth/csrf -> {token}. Cookie HttpOnly, SameSite=Lax, Secure в production; никакие токены не хранятся в localStorage. Клиент fetch credentials:'include'. Регистрация автоматически входит. Авторизация по cookie, 401/403 без redirect. Регистрация никогда не выдаёт Admin.

Типы (ID — целые числа; user ID — строка Identity):

User {id,email,displayName,role:'Client'|'Moderator'|'Admin'}
Resource {id,spaceId,name,kind:'Desk'|'MeetingRoom',capacity,hourlyRateKopecks,isActive,x,y,width,height,rotation}
Space {id,name,kind:'OpenSpace'|'MeetingRoom',description,capacity,amenities:string[],imageUrl:string,minHourlyRateKopecks:number,resources:Resource[]}
Booking {id,resourceId,resourceName,spaceId,spaceName,startUtc,endUtc,totalKopecks,status:'Confirmed'|'Cancelled'|'Completed',canCancel}

- GET /api/health -> {status:'ok'}; проверяет БД.
- GET /api/settings -> {timeZone:'Europe/Moscow',opensAt:'09:00',closesAt:'21:00',stepMinutes:60,minDurationMinutes:60,maxDurationMinutes:480,advanceDays:30,currency:'RUB'}
- GET /api/spaces?search=&kind=&minCapacity=&maxHourlyRateKopecks=&amenity=&sort=priceAsc|priceDesc|name&page=1&pageSize=12 -> {items:Space[],total,page,pageSize}. Только активные помещения; фильтры серверные, размер страницы ограничен 50.
- GET /api/spaces/{id} -> Space
- GET /api/spaces/{id}/map -> {viewBox:'0 0 800 480',resources:Resource[]}
- GET /api/availability?spaceId=&startUtc=&endUtc= -> {resources:[{resourceId,status:'Available'|'Occupied'|'Unavailable'}]}
- POST /api/bookings/quote {resourceId,startUtc,endUtc} -> {resourceId,startUtc,endUtc,totalKopecks}; публичный с CSRF.
- POST /api/bookings {resourceId,startUtc,endUtc} -> Booking, 201; цена только сервером; 409 при конфликте.
- GET /api/bookings/my?page=1&pageSize=20 -> {items:Booking[],total,page,pageSize}; по startUtc desc.
- GET /api/bookings/{id} -> Booking; чужая бронь 404.
- POST /api/bookings/{id}/cancel {} -> Booking; после начала 409; повторная отмена возвращает отменённую запись.
- GET /api/auth/csrf -> {token}
- GET /api/auth/me -> User или 401
- POST /api/auth/register {email,password,displayName} -> User, 201
- POST /api/auth/login {email,password} -> User
- POST /api/auth/logout {} -> 204
- GET /api/profile -> User
- PUT /api/profile {displayName} -> User

Служебные маршруты:

- GET /api/staff/bookings?page=&pageSize= -> {items:StaffBooking[],total,page,pageSize}; Moderator/Admin. StaffBooking расширяет Booking полем customerName.
- POST /api/staff/bookings/{id}/cancel {} -> Booking; Moderator/Admin. Допустима только отмена будущей брони. Отмена освобождает слоты.
- GET /api/admin/users?page=&pageSize= -> {items:User[],total,page,pageSize}; только Admin.
- PUT /api/admin/users/{id}/role {role:'Client'|'Moderator'} -> User; только Admin. Роли администраторов меняются оператором через локальную команду назначения.

Регистрация всегда выдаёт Client. Роль для служебного доступа читается из БД, включая запросы из открытых сессий. Маршруты личных бронирований проверяют владельца при любой роли.

Пароль минимум 10 символов, минимум буква в верхнем/нижнем регистре и цифра. Ошибка входа единая. Lockout 5 неудачных входов/15 минут + rate limit. После register/login/logout обновлять CSRF (он связан с identity).

## Схема и конкурентность

Identity tables, Spaces, Resources, Tariffs (ресурс -> тариф), Bookings, BookingSlots. Суммы в копейках long; даты UTC DateTime. BookingSlots: уникальный ключ (ResourceId, StartUtc), FK BookingId. В одной транзакции записывать бронь и все часовые слоты. Уникальный индекс — окончательная гарантия конфликта, без process-local lock. Отмена атомарно меняет статус и освобождает слоты. Цена и активность читаются в той же транзакции. Конфликт уникальности -> 409. Даты входного DTO DateTimeOffset со смещением, для запросов EF приводить к UTC DateTime.

Статусы в хранении Confirmed/Cancelled; Completed — представление Confirmed с endUtc <= now. Тарифы и сущности не удаляются каскадно с бронями. Seed: три демонстрационных пространства, тарифы и ресурсы; никаких seed-паролей и пользователей. Изображения /images/loft.svg, /images/meeting.svg, /images/focus.svg создаёт frontend, это иллюстрации, не фотографии.

## UI первой итерации

Русский интерфейс «Точка • коворкинг». Роуты /, /spaces, /spaces/:id, /login, /register, /account, /bookings/:id. Реальные API-данные; никакой имитации бронирования. Каталог, фильтры, карточка, SVG-карта и альтернативный список, дата/время по Москве, серверная quote, модальное подтверждение, результат, кабинет и отмена. Кнопки неработающих будущих функций не показывать. Состояния загрузки/ошибки/пусто, AbortController или защита от устаревших ответов, сброс выбора при новом занятом слоте, обновление при 409. Адаптивность 390/1440, клавиатура, видимый focus. Перед отправкой новой брони отключать повторный submit. Настройки времени брать с API.
