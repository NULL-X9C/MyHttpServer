# Clash Royale Wiki

Веб-приложение и справочник карт Clash Royale для помощи в игре Clash Royale Wordle, построенный целиком на **самописном веб-фреймворке (.NET 10, `HttpListener`)**, собственной ORM поверх `Npgsql` и собственном HTML-шаблонизаторе без использования ASP.NET Core и Entity Framework.

---

## Содержание

1. [Возможности проекта](#возможности-проекта)
2. [Технологический стек](#технологический-стек)
3. [Архитектура и структура решения](#архитектура-и-структура-решения)
4. [База данных (PostgreSQL)](#база-данных-postgresql)
5. [Аутентификация, сессии и `[Authorize]`](#аутентификация-сессии-и-authorize)
6. [Валидация и AJAX-формы](#валидация-и-ajax-формы)
7. [Карта маршрутов](#карта-маршрутов)
8. [Запуск через Docker (рекомендуется)](#запуск-через-docker-рекомендуется)
9. [Локальный запуск без Docker](#локальный-запуск-без-docker)
10. [Учётные данные администратора](#учётные-данные-администратора)

---

## Возможности проекта

### Публичная часть
* **Каталог карт (`/cards`):** адаптивная сетка из 123 карт с 3D-переворотом карточек, бейджами редкости, стоимостью эликсира и мини-плашками особых форм (`Hero`, `Evo`).
* **Живая AJAX-фильтрация (`/api/cards`):** поиск по названию с задержкой (`debounce 300 мс`) и выпадающим автодополнением, фильтрация по редкости, наличию особых форм (`all` / `hero` / `evolution` / `both`) и стоимости эликсира (`1–10`) без перезагрузки страницы. На мобильных экранах используется выдвижная шторка фильтров.
* **Детальная страница карты (`/cards/details?slug=...`):** 8 боевых характеристик для Wordle, описание, экспертный разбор стратегии и мгновенное переключение вкладок между базовой версией, Героем и Эволюцией.

### Админ-панель и управление контентом
* **Полный CRUD карт (`/admin`):** создание, редактирование и удаление карт с автоматической синхронизацией таблиц `cards` и `card_stats` (при удалении срабатывает `ON DELETE CASCADE`).
* **Загрузка изображений с ПК:** клиентское превью и кодирование в Base64 через `FileReader` (`.png`, `.webp`, `.jpg`, `.jpeg`, до 5 МБ) с серверным сохранением в `static/images/cards/` через `ImageStorageService`.
* **WYSIWYG-редактор Quill.js:** оформление экспертной тактики с живым счётчиком видимого текста `0 / 500` и серверной проверкой длины без HTML-тегов.
* **Управление особыми формами (`Evolution` / `Hero`):** добавление форм на странице карты (доступно только администратору) с живым счётчиком `0 / 300` и удаление форм на странице редактирования карты.
* **Отказоустойчивость:** глобальный перехват исключений (`ExceptionHandler`), защита от Path Traversal (`403`) и корректная обработка несуществующих маршрутов (`404`) со ссылкой возврата на `/cards`.

---

## Технологический стек

* **Backend:** C# / .NET 10, `System.Net.HttpListener`, самописный MVC-движок (`MyHttpServer.Framework`), самописная ORM (`MyHttpServer.ORM` поверх `Npgsql`), самописный шаблонизатор (`MiniTemplateEngine`).
* **База данных:** PostgreSQL 16 (`sql/init.sql` — 5 связанных таблиц, 123 карты, 63 формы Evolution / Hero).
* **Frontend:** чистый HTML5, CSS3 (методология БЭМ, адаптивная вёрстка), Vanilla JavaScript (`Fetch API`), WYSIWYG-редактор `Quill.js`.
* **Инфраструктура:** Docker, Docker Compose (`healthcheck` для БД, автоинициализация SQL).

---

## Архитектура и структура решения

Решение разделено на 4 независимых проекта без циклических зависимостей, а основное приложение `MyHttpServer` организовано по слоистой архитектуре (**Domain / Application / Infrastructure / Web**):

```text
ClashRoyaleWiki/
├── ClashRoyaleWiki.slnx
├── Dockerfile
├── docker-compose.yml
├── README.md
├── sql/
│   └── init.sql                        # Схема 5 таблиц + 123 карты и 63 формы
└── src/
    ├── MiniTemplateEngine/             # Собственный HTML-шаблонизатор (${Prop}, $if/$else, $foreach)
    ├── MyHttpServer.ORM/               # Собственная ORM (IOrmContext, SqlQueryBuilder, EntityMapper)
    ├── MyHttpServer.Framework/         # Переиспользуемый HTTP/MVC-движок
    │   ├── Abstraction/                # AbstractSettings<TServer>
    │   ├── Attributes/                 # [Controller], [Get], [Post], [Put], [Authorize], [AllowAnonymous]
    │   ├── Auth/                       # AuthenticatedUser, IRequestAuthenticator
    │   ├── Configuration/              # Settings (JSON + переопределение через ENV для Docker)
    │   ├── Handlers/                   # ExceptionHandler, StaticFilesHandler, ControllersHandler, NotFoundHandler
    │   ├── Http/                       # HttpServer, ServerHost, HttpLoger
    │   ├── Results/                    # IActionResult, HtmlResult, JsonResult, PageResult
    │   ├── Routing/                    # EndpointDefinition, MimeTypeResolver
    │   └── ControllerBase.cs           # Page, Html, Json(data, statusCode), Redirect, IsAjaxRequest, Cookie
    └── MyHttpServer/                   # Прикладное веб-приложение
        ├── Domain/Models/              # Сущности БД (Card, CardStat, CardForm, User, UserSessionEntity), Enum, Roles
        ├── Application/                # DTOs, интерфейсы репозиториев/сервисов, CardService, AuthService, ValidationService
        ├── Infrastructure/             # 5 репозиториев PostgreSQL (1 таблица = 1 репозиторий) + ImageStorageService
        ├── Web/                        # Controllers (Cards, Api, Auth, Admin), CookieRequestAuthenticator, ViewModels
        ├── Views/                      # HTML-шаблоны (Cards/, Auth/, Admin/)
        ├── static/                     # css/style.css, js/*.js, images/cards/, 403.html, 404.html
        ├── settings.json               # Конфигурация локального запуска
        ├── Welcome.cs                  # Composition Root (DI-словарь и сборка цепочки обработчиков)
        └── Program.cs
```

### Цепочка обработки HTTP-запросов (Chain of Responsibility)

```text
HttpListener
  └─▶ ExceptionHandler (500 + ссылка на /cards)
        └─▶ StaticFilesHandler (файлы static/ + защита от Path Traversal -> 403)
              └─▶ ControllersHandler (AuthN -> AuthZ -> DI -> Model Binding -> Action -> IActionResult)
                    └─▶ NotFoundHandler (404 + ссылка на /cards)
```

---

## База данных (PostgreSQL)

Схема описана в `sql/init.sql` и содержит **5 таблиц**:

| Таблица | Связь | Назначение и ключевые поля |
| :--- | :--- | :--- |
| **`cards`** | Основная | 123 карты: `slug` (`UNIQUE`), `name`, `rarity` (1–5), `type` (1–3), `elixircost` (1–10), `releaseyear`, `iconurl`, `description`. |
| **`card_stats`** | 1:1 к `cards` (`CASCADE`) | Характеристики Wordle и тактика: `targets`, `rangetype`, `hitspeed`, `movementspeed`, `customstrategyhtml` (`TEXT`). |
| **`card_forms`** | 1:N к `cards` (`CASCADE`) | 63 особые формы (`Evolution` / `Hero`): `formtype`, `title`, `cyclesorcost`, `abilitydescription`, `formiconurl`. |
| **`users`** | Основная | Учётные записи: `username`, `email` (`UNIQUE`), солёный PBKDF2-хэш `passwordhash`, строковая `role`. |
| **`user_sessions`** | 1:N к `users` (`CASCADE`) | Постоянные сессии в БД: `tokenhash` (`VARCHAR(64) UNIQUE`, SHA-256 от токена куки), `userid`, `expiresat` (`TIMESTAMPTZ`). |

Все SQL-запросы в `MyHttpServer.ORM` строятся через `SqlQueryBuilder` с экранированием идентификаторов и параметризацией (`@Param`), что полностью исключает SQL-инъекции.

---

## Аутентификация, сессии и `[Authorize]`

* **Хэширование паролей:** `PBKDF2-SHA256` (100 000 итераций, случайная 16-байтная соль, 32-байтный хэш, сравнение через `CryptographicOperations.FixedTimeEquals`).
* **Постоянные сессии в PostgreSQL (`user_sessions`):**
    * При входе генерируется криптостойкий 32-байтный hex-токен; браузеру он выдаётся в `HttpOnly; SameSite=Lax` куке `clash_session` (срок жизни 12 часов), а в таблицу `user_sessions` записывается только его **SHA-256 хэш**.
    * Сессии сохраняются при перезапуске сервера и контейнеров Docker.
    * Просроченные сессии удаляются при старте сервера (`CleanupExpiredSessionsAsync`) и лениво при проверке.
    * При каждой проверке актуальная роль пользователя подтягивается из таблицы `users`.
* **Декларативная авторизация во фреймворке (DIP):**
    * `MyHttpServer.Framework` не зависит от БД и кук — он вызывает абстракцию `IRequestAuthenticator`, реализованную адаптером `CookieRequestAuthenticator` в слое `Web`.
    * Весь `AdminController` защищён атрибутом `[Authorize(Roles.Admin)]`.
    * Проверка прав выполняется в `ControllersHandler` **строго до создания контроллера и чтения тела POST-запроса**:
        * для обычных браузерных переходов: гость получает `303 See Other` на `/login`, авторизованный пользователь без роли `Admin` — `403 Forbidden`;
        * для `/api/...` и AJAX-запросов (`X-Requested-With: XMLHttpRequest`): `401 Unauthorized` (с `redirectUrl: "/login"`) или `403 Forbidden` в формате JSON.

---

## Валидация и AJAX-формы

Все формы (`POST /login`, `POST /admin/cards/save`, `POST /admin/forms/add`) работают по принципу **Progressive Enhancement**:

1. **Клиентская валидация (Vanilla JS):** `admin-auth.js` и `details-validation.js` мгновенно проверяют поля до отправки, подсвечивают ошибочные инпуты и обновляют живые счётчики (`0 / 500` для Quill.js, `0 / 300` для способностей форм).
2. **AJAX-отправка без перезагрузки страницы:** при прохождении клиентской проверки форма отправляется через `fetch` с заголовком `X-Requested-With: XMLHttpRequest` в формате `application/x-www-form-urlencoded`. Сервер отвечает единым JSON-контрактом (`200` + `redirectUrl`, `400`, `401`, `404`), поэтому при серверной ошибке (например, занятый `Slug` или неверный пароль) страница не перезагружается, а текст в Quill.js и превью картинки сохраняются.
3. **Фоллбек без JavaScript:** если отключить JS в браузере, заголовок `X-Requested-With` не передаётся — контроллеры автоматически переключаются в классический SSR-режим (`Page(...)` с сохранением введённых полей и `303 Redirect`).

### Серверные правила (`ValidationService` с 5 `[GeneratedRegex]`)

* **`EmailRegex`:** корректный Email до 100 символов; пароль — от 4 до 128 символов.
* **`SlugRegex`:** строчная латиница, цифры и дефисы (`^[a-z0-9]+(?:-[a-z0-9]+)*$`, до 64 символов) + проверка уникальности в БД.
* **`HitSpeedRegex`:** формат скорости атаки `0.3s`..`99.99s`, `-` или `—` (соответствует всем значениям БД и блокирует произвольный текст).
* **`ImageUrlRegex`:** путь вида `/images/...` или `https://...` (до 255 символов, без `..`, расширения `.png`, `.webp`, `.jpg`, `.jpeg`) — для `IconUrl` и `FormIconUrl`.
* **`HtmlTagRegex`:** вырезает теги при проверке `CustomStrategyHtml` — максимум **500 символов видимого текста** (и технический потолок 4000 символов сырого HTML).
* **Прочие лимиты:** `Name` / `Title` (`2–100`), `ElixirCost` / `CyclesOrCost` (`1–10`), `ReleaseYear` (`2016–2030`), `Description` (`1–1000`), `AbilityDescription` (`1–300`), валидация всех `enum` через `Enum.IsDefined`.

---

## Карта маршрутов

| Метод | Маршрут | Доступ | Назначение |
| :--- | :--- | :--- | :--- |
| `GET` | `/` | Публичный | Редирект `303` на `/cards` |
| `GET` | `/cards` | Публичный | Каталог карт (SSR + поддержка фильтров без JS) |
| `GET` | `/cards/details?slug=...` | Публичный | Детальная страница карты и вкладок форм (или `404`) |
| `GET` | `/api/cards?...` | Публичный | JSON API каталога для живого поиска, автодополнения и фильтров |
| `GET` | `/login` | Публичный | Страница входа администратора |
| `POST` | `/login` | Публичный | Авторизация (AJAX JSON `200`/`400`/`401` или SSR) |
| `POST` | `/logout` | Публичный | Удаление сессии из `user_sessions` и очистка куки `clash_session` |
| `GET` | `/admin` | `Admin` | Таблица всех карт в админ-панели |
| `GET` | `/admin/cards/create` | `Admin` | Форма создания новой карты |
| `GET` | `/admin/cards/edit?id=...` | `Admin` | Форма редактирования карты и управления её формами |
| `POST` | `/admin/cards/save` | `Admin` | Создание / обновление карты + `card_stats` + сохранение Base64-картинки |
| `POST` | `/admin/cards/delete` | `Admin` | Удаление карты (каскадное удаление статов и форм) |
| `POST` | `/admin/forms/add` | `Admin` | Добавление Evolution / Hero (AJAX JSON `200`/`400`/`404` или SSR) |
| `POST` | `/admin/forms/delete` | `Admin` | Удаление особой формы карты |

---

## Запуск через Docker (рекомендуется)

Требуется только установленный и запущенный **Docker** (Docker Desktop на Windows/macOS или Docker Engine на Linux). Устанавливать .NET SDK и PostgreSQL локально не нужно.

### 1. Первый запуск

1. Клонируйте репозиторий и перейдите в папку проекта:
   ```bash
   git clone [https://github.com/NULL-X9C/MyHttpServer.git](https://github.com/NULL-X9C/MyHttpServer.git)
   cd MyHttpServer/Semestrovka_1/ClashRoyaleWiki
   ```
2. Соберите и запустите контейнеры одной командой:
   ```bash
   docker compose up --build
   ```
   При первом старте автоматически произойдёт следующее:
    * поднимется `clash_royale_db` (PostgreSQL 16) и выполнит `sql/init.sql` (5 таблиц, 123 карты, 63 формы);
    * `clash_royale_app` дождётся готовности базы (`healthcheck`), соберёт и запустит сервер на порту `8080`;
    * при старте `Welcome.cs` создаст администратора по умолчанию и очистит истёкшие сессии.
3. После появления в логах строки `Prefix: http://+:8080/` откройте в браузере:
    * **Каталог карт:** `http://localhost:8080/cards`
    * **Вход в админ-панель:** `http://localhost:8080/login`
    * **JSON API каталога:** `http://localhost:8080/api/cards`

> **Сохранение данных в Docker:** скрипт `sql/init.sql` выполняется только при создании пустого тома `pg_data`. При обычных перезапусках все изменения в БД и активные сессии в `user_sessions` сохраняются.

### 2. Команды управления Docker

Все команды выполняются из папки `Semestrovka_1/ClashRoyaleWiki`:

| Задача | Команда |
| :--- | :--- |
| Запуск / пересборка после правок кода (данные БД сохраняются) | `docker compose up --build` |
| Запуск в фоновом режиме | `docker compose up -d` |
| Остановить без удаления контейнеров | `Ctrl + C` или `docker compose stop` |
| Возобновить остановленные контейнеры | `docker compose start` |
| Остановить и удалить контейнеры (том БД сохраняется) | `docker compose down` |
| Полный сброс БД и повторный прогон `sql/init.sql` | `docker compose down -v && docker compose up --build` |
| Проверить статус контейнеров | `docker ps` |

### 3. Подключение к Docker-БД извне (опционально)

Порт PostgreSQL проброшен на `5433` (чтобы не конфликтовать с локальным PostgreSQL на `5432`):

* **Host:** `localhost`
* **Port:** `5433`
* **Database:** `clash_royale`
* **Username / Password:** `postgres` / `postgres`

---

## Локальный запуск без Docker

Требуются установленные **.NET 10 SDK** и **PostgreSQL 16**.

1. Создайте пустую базу данных `clash_royale` в PostgreSQL и выполните скрипт `sql/init.sql`.
2. Проверьте параметры в `src/MyHttpServer/settings.json` (при необходимости укажите свой пароль PostgreSQL):
   ```json
   {
     "Server": {
       "Host": "127.0.0.1",
       "Port": "1488",
       "Path": "/"
     },
     "Database": {
       "ConnectionString": "Host=localhost;Port=5432;Database=clash_royale;Username=postgres;Password=postgres"
     }
   }
   ```
   *(При запуске в Docker эти значения автоматически переопределяются переменными окружения `SERVER_HOST`, `SERVER_PORT` и `DB_CONNECTION_STRING`.)*
3. Запустите сервер из папки `Semestrovka_1/ClashRoyaleWiki`:
   ```bash
   dotnet run --project src/MyHttpServer/MyHttpServer.csproj
   ```
4. Откройте в браузере `http://127.0.0.1:1488/cards`.
5. Для корректной остановки сервера введите в консоли `exit` и нажмите Enter.

---

## Учётные данные администратора

При запуске сервер автоматически создаёт администратора по умолчанию (если запись ещё отсутствует в таблице `users`):

* **URL входа:** `/login`
* **Email:** `admin@clash.ru`
* **Пароль:** `admin123`