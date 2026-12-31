
# Оглавление


# Введение

В современном цифровом пространстве веб-приложения стали основным инструментом взаимодействия пользователей с развлекательным и информационным контентом. Ежегодно выходят тысячи фильмов, сериалов и видеоигр, а выбор подходящего проекта на вечер для себя или компании друзей всё чаще превращается в сложную задачу. Несмотря на наличие крупных международных киноагрегаторов и игровых баз данных, их функционал преимущественно ориентирован на массовые обезличенные рейтинги и рекламные подборки, что не решает задачу комфортного обмена мнениями внутри узкого круга друзей.

Актуальность выбранной темы обусловлена потребностью в персонализированном и защищённом веб-пространстве, где группа друзей или небольшое сообщество может вести совместный учёт просмотренных фильмов и пройденных видеоигр, обмениваться честными рецензиями с гибкими настройками приватности и совместно формировать тематические коллекции (папки). Отдельной практической проблемой является преодоление эффекта «мук выбора», когда участники группы не могут решить, что посмотреть или во что поиграть, — для этого в системе востребован интерактивный механизм случайного подбора контента как из глобальной базы, так и прямо из сохранённых папок.

Целью данной работы является проектирование и программная реализация полнофункционального веб-приложения — кино-игрового медиапортала «RateDeck» — на платформе ASP.NET Core MVC (C#) с использованием чистого ADO.NET (провайдера Npgsql) для взаимодействия с реляционной базой данных PostgreSQL.

Для достижения поставленной цели были сформулированы следующие задачи:

- провести обзор и сравнительный анализ существующих кино- и игровых платформ-аналогов, выявить их недостатки и обосновать выбор темы;
- выбрать и обосновать технологический стек: язык программирования, веб-фреймворк, технологию доступа к БД и систему управления базами данных;
- спроектировать нормализованную реляционную модель данных в PostgreSQL, отражающую связи между пользователями, медиа-проектами, рецензиями, группами друзей и тематическими папками;
- реализовать многослойную архитектуру серверной части на ASP.NET Core MVC и чистом ADO.NET (NpgsqlConnection, NpgsqlCommand, NpgsqlDataReader, NpgsqlTransaction) без использования ORM;
- разработать систему аутентификации и авторизации с разграничением ролей (Гость, Пользователь, Администратор) и гибкой видимостью рецензий;
- создать современный адаптивный пользовательский интерфейс (более 8 Razor-страниц) и интерактивное «Колесо Фортуны»;
- оформить техническую документацию к разработанному проекту со схемами и листингами программного кода.
Объектом исследования выступают веб-системы каталогизации, оценки и социального взаимодействия вокруг медиаконтента (фильмов и видеоигр). Предметом исследования являются архитектурные подходы, алгоритмы фильтрации, разграничения прав доступа и методы прямого взаимодействия веб-приложений на C# с СУБД PostgreSQL средствами ADO.NET.

Практическая значимость работы заключается в создании готового к локальному и серверному развёртыванию веб-приложения (включая контейнеризацию базы данных через Docker Compose), которое может использоваться друзьями и локальными сообществами для ведения единой истории оценок, организации совместных просмотров и быстрой аналитики предпочтений критиков.


# 1 Обзор предметной области и обоснование выбора темы


## 1.1 Обзор существующих аналогов и проектов

Перед началом проектирования был проведён анализ наиболее популярных современных сервисов, позволяющих оценивать фильмы и видеоигры, вести списки просмотренного и читать рецензии.

1. Кинопоиск (kinopoisk.ru) — крупнейший русскоязычный интернет-сервис о кино. Предоставляет обширную базу фильмов и сериалов, пользовательские оценки и рецензии. Недостатки для локальной компании друзей: интерфейс перегружен рекламой и продвижением онлайн-кинотеатра, отсутствует раздел видеоигр, нет закрытых групповых папок с совместным наполнением и интерактивной рулетки выбора по папке.

2. IMDb (imdb.com) — глобальная база данных о кинематографе. Отличается полнотой метаданных, однако ориентирована на усреднённые миллионные рейтинги. Для небольшой группы друзей общий рейтинг часто не отражает реальных вкусов конкретной компании, а интерфейс не поддерживает создание общих командных папок под конкретные вечера.

3. Letterboxd (letterboxd.com) — популярная социальная сеть для киноманов с красивыми списками и дневником просмотров. Сильной стороной является социальная лента и списки, однако сервис полностью сфокусирован только на кино (без видеоигр), не поддерживает русскоязычную локализацию и не предлагает совместных закрытых групп с интерактивным колесом выбора.

4. Backloggd и Metacritic — профильные сервисы для оценки видеоигр. Backloggd удобен как личный трекер пройденных игр, но не объединяет кино и игры в одном месте. Metacritic агрегирует оценки прессы и пользователей, но не имеет инструментов создания закрытых групп друзей, ролевой модели сообщества и тематических папок.


*Таблица 1.1 – Сравнительный анализ существующих аналогов и разрабатываемого портала*
| Критерий сравнения | Кинопоиск / IMDb | Letterboxd | Backloggd | RateDeck (проект) |
| --- | --- | --- | --- | --- |
| Фильмы и видеоигры в одном портале | Нет (только кино) | Нет (только кино) | Нет (только игры) | Да (единая БД и поиск) |
| Закрытые группы друзей с инвайтами | Нет | Ограниченно | Нет | Да (инвайт-код и логин) |
| Тематические папки внутри групп | Только личные списки | Личные списки | Личные списки | Да (совместные папки группы) |
| Приватность рецензий (Личная / Для групп / Публичная) | Нет | Нет | Нет | Да (3 уровня видимости) |
| Интерактивное Колесо Фортуны по папкам и каталогу | Нет | Нет | Нет | Да (Кинопоиск + пул + папки) |
| Аналитика рейтинга среди друзей | Нет | Платно (Pro) | Нет | Да (бесплатно в базе) |


## 1.2 Обоснование выбора темы и новизна разрабатываемого решения

Анализ аналогов показал, что на рынке отсутствуют доступные единые веб-платформы, которые одновременно объединяют два главных вида современного досуга — кинематограф и видеоигры — и при этом выстраивают социальное взаимодействие вокруг небольших дружеских групп.

Выбор темы «Кино-игровой медиапортал с системой рецензий, групп друзей и тематических папок» обусловлен следующими причинами:

- Объединение фильмов и игр в единую реляционную структуру данных позволяет друзьям не распыляться между разными сайтами и вести общий журнал впечатлений.
- Переход от хаотичного обмена ссылками в мессенджерах к структурированным группам и папкам (например, «Золотая коллекция», «Полный Рофл», «Посмотреть в пятницу») решает проблему потери рекомендаций.
- В отличие от статических каталогов, в проекте реализована практическая новизна: система гибкой видимости рецензий через пересечение членства в группах на уровне SQL-запросов, интеграция «Колеса Фортуны» одновременно с внешним сервисом случайных фильмов Кинопоиска, расширенным пулом и пользовательскими папками (с защитой от повторов), а также аналитический модуль, вычисляющий средние баллы, строгость и любимые жанры каждого участника.
- Использование классического серверного стека ASP.NET Core MVC и чистого ADO.NET (Npgsql) с СУБД PostgreSQL делает проект показательным с точки зрения программной инженерии и баз данных, не перегружая при этом пользовательский интерфейс техническими деталями.

## 1.3 Формирование функциональных и нефункциональных требований

На основе анализа предметной области и технического задания сформулированы требования к разрабатываемому веб-приложению:

- Система учётных записей: регистрация, вход по логину/email и паролю (хеширование PBKDF2-SHA256), редактирование профиля, сохранение сессии через Cookie Authentication.
- Разграничение прав доступа: роль «Гость» (просмотр публичных каталогов, колеса и аналитики), роль «User» (создание и редактирование своих рецензий, создание групп и папок, добавление друзей), роль «Admin» (панель администратора, управление ролями и блокировками пользователей, ведение справочника жанров).
- Каталог фильмов и видеоигр: добавление, редактирование и удаление карточек (CRUD), мульти-выбор жанров, платформ (для игр) или страны происхождения (для фильмов), многокритериальный SQL-поиск и сортировка.
- Группы друзей и папки: создание группы с генерацией уникального 6-символьного инвайт-кода, вступление по коду, добавление друга по логину, создание папок с цветовым и буквенным маркером, размещение и удаление тайтлов внутри папок с заметками.
- Интерактивные и аналитические модули: «Колесо Фортуны» (по мировому топу с подключением API Кинопоиска и расширенного пула, по базе портала или выбранной папке группы, с защитой от повторов) и «Аналитика» (лидерборд авторов, гистограмма оценок от 0 до 10, популярность жанров).
- Надёжность и архитектура: не менее 8 отдельных динамических Razor-страниц, защита от SQL-инъекций за счёт строго параметризованных команд ADO.NET и защита форм от CSRF-атак через AntiForgeryToken.

# 2 Используемые технологии, архитектура и функционал проекта


## 2.1 Выбор языка программирования и веб-фреймворка

При выборе серверной платформы для клиент-серверного веб-приложения рассматривались три наиболее распространённых стека: Java (Spring Boot), Python (Django / FastAPI) и C# (.NET / ASP.NET Core).

Язык программирования C# на современной кроссплатформенной базе .NET 10 обладает строгой статической типизацией, высокой производительностью, встроенной поддержкой асинхронного программирования (async/await), мощной системой внедрения зависимостей (Dependency Injection) и единой экосистемой для работы с сетью, безопасностью и базами данных.

В качестве веб-фреймворка выбран ASP.NET Core MVC (Model-View-Controller). Шаблон MVC разделяет приложение на три чёткие составляющие: модели данных (Models), контроллеры обработки HTTP-запросов (Controllers) и серверные представления Razor (Views с расширением .cshtml). Такой подход позволяет генерировать динамические HTML-страницы на стороне сервера, использовать встроенную валидацию моделей (Data Annotations), тег-хелперы (asp-controller, asp-action) и декларативное разграничение доступа с помощью атрибутов [Authorize] и [Authorize(Roles = "Admin")].


*Таблица 2.1 – Сравнение серверных стеков разработки*
| Характеристика | C# / ASP.NET Core MVC | Java / Spring Boot | Python / Django |
| --- | --- | --- | --- |
| Типизация и надёжность | Строгая статическая, Null-safety | Строгая статическая | Динамическая (опционально type hints) |
| Производительность сервера Kestrel | Очень высокая (нативная компиляция JIT/AOT) | Высокая (JVM) | Средняя (GIL, интерпретация) |
| Встроенная поддержка MVC и Cookie Auth | Из коробки (единый стандарт) | Через модули Spring Web + Security | Из коробки (Django Templates) |
| Инструментарий ADO.NET | Нативная часть .NET (Npgsql) | JDBC | psycopg2 / psycopg3 |


## 2.2 Выбор технологии доступа к данным (ADO.NET) и СУБД PostgreSQL

Для взаимодействия с базой данных в экосистеме .NET существуют три основных подхода: полноценные ORM (Entity Framework Core), микро-ORM (Dapper) и классический низкоуровневый интерфейс ADO.NET (ActiveX Data Objects for .NET).

В данном проекте осознанно выбран чистый ADO.NET на базе официального высокопроизводительного провайдера Npgsql 11.0.0. В отличие от ORM, которые скрывают реальные SQL-запросы за автогенерируемым кодом и нередко порождают избыточные выборки (проблема N+1), чистый ADO.NET даёт разработчику 100%-ный контроль над каждым SQL-запросом, планами выполнения, использованием транзакций и специфическими возможностями конкретной СУБД (например, массивами TEXT[], предложениями ON CONFLICT DO UPDATE, оконными и агрегатными функциями PostgreSQL).

В качестве СУБД выбрана объектно-реляционная система управления базами данных PostgreSQL 16. Реляционная модель данных гарантирует соблюдение принципов ACID (атомарность, согласованность, изолированность, долговечность), строгую ссылочную целостность с каскадным удалением и высокую скорость сложных JOIN-запросов по индексам.


*Таблица 2.2 – Сравнение подходов к работе с БД в .NET*
| Критерий | Чистый ADO.NET (Npgsql) | Dapper (Микро-ORM) | Entity Framework Core (ORM) |
| --- | --- | --- | --- |
| Контроль над SQL-запросами | Полный (ручные оптимальные SQL) | Полный | Частичный (генерация через LINQ) |
| Накладные расходы памяти и CPU | Минимальные (потоковый Reader) | Низкие | Повышенные (Change Tracker) |
| Поддержка транзакций и массивов PostgreSQL | Нативная (NpgsqlTransaction, TEXT[]) | Ограниченная | Требуются доп. провайдеры |
| Наглядность для изучения БД и SQL | Максимальная | Высокая | Низкая (SQL скрыт) |


## 2.3 Многослойная архитектура и функциональные модули приложения

Приложение спроектировано по принципам многослойной («слоёной») архитектуры (N-Tier / Layered Architecture), при которой ответственность каждого уровня строго изолирована, а связывание выполняется через интерфейсы и встроенный DI-контейнер ASP.NET Core. На рисунке 2.1 представлена схема архитектуры разработанного портала.


![Рисунок 2.1 – Многослойная архитектура веб-приложения RateDeck](images/fig_architecture.png)
*Рисунок 2.1 – Многослойная архитектура веб-приложения RateDeck*

В приложении реализованы следующие функциональные модули и 14 отдельных представлений/маршрутов, что полностью покрывает требования технического задания:

- / (Home/Index) — главная страница: панель общих показателей, блок ленты недавних оценок друзей из групп пользователя, витрина свежих фильмов и игр;
- /Media/Movies и /Media/Games — каталоги фильмов и видеоигр с комбинированным поиском по названию/тексту/автору, фильтрацией по жанрам, оценке, происхождению или платформе и сортировкой;
- /Media/Details/{id} — детальная карточка тайтла: постер, метаданные, средний рейтинг, видимые рецензии, форма добавления/обновления собственной оценки и блок помещения тайтла в любую папку своих групп;
- /Media/Create и /Media/Edit/{id} — формы добавления и редактирования фильмов/игр и рецензий;
- /Groups и /Groups/Details/{id} — управление дружескими группами (создание, вход по инвайт-коду, добавление друзей по логину, удаление участников), создание и просмотр папок внутри группы, размещение тайтлов с заметками и общая лента оценок участников группы;
- /Wheel — интерактивное «Колесо Фортуны» на Canvas со звуковым сопровождением (Web Audio API) и эффектом конфетти;
- /Analytics — аналитическая страница рейтинга критиков с залом славы авторов, гистограммой оценок (0–10) и рейтингом жанров;
- /Account/Login, /Account/Register, /Account/Profile, /Account/AccessDenied — система учётных записей, регистрация, личный кабинет и страница ограничения доступа;
- /Admin — защищённая ролью Admin панель управления пользователями (смена ролей, блокировка) и справочником жанров.
Сценарии взаимодействия пользователя с основными модулями системы приведены на рисунке 2.2.


![Рисунок 2.2 – Схема пользовательских сценариев (User Flow)](images/fig_user_flow.png)
*Рисунок 2.2 – Схема пользовательских сценариев (User Flow)*


# 3 Описание готового проекта, база данных и программный код


## 3.1 Проектирование реляционной базы данных PostgreSQL и ER-схема

Для обеспечения 3-й нормальной формы (3НФ) и исключения дублирования данных спроектирована схема базы данных media_reviews_db, состоящая из 9 взаимосвязанных таблиц в PostgreSQL 16. В отличие от плоских структур хранения, выделение отдельных сущностей для медиа-проектов и рецензий позволяет разным друзьям оставлять независимые оценки на один и тот же фильм или игру, а также объединять тайтлы в папки групп через связующие таблицы «многие-ко-многим».


![Рисунок 3.1 – ER-диаграмма реляционной базы данных PostgreSQL](images/fig_er_diagram.png)
*Рисунок 3.1 – ER-диаграмма реляционной базы данных PostgreSQL*


*Таблица 3.1 – Назначение таблиц базы данных PostgreSQL*
| Таблица | Назначение | Ключевые поля и связи |
| --- | --- | --- |
| users | Учётные записи и роли | id (PK, UUID), username (UQ), email (UQ), password_hash, role (User/Admin) |
| genres | Справочник жанров кино и игр | id (PK, SERIAL), name, media_type (Movie/Game), badge_color |
| media_items | Каталог фильмов и игр | id (PK, UUID), title, media_type, origin, platforms (TEXT[]), created_by (FK -> users) |
| media_genres | Связь M:N тайтлов и жанров | media_item_id (FK -> media_items), genre_id (FK -> genres) |
| reviews | Оценки и тексты рецензий | id (PK), media_item_id (FK), user_id (FK), rating (0..10), visibility |
| friend_groups | Группы друзей | id (PK, UUID), name, invite_code (UQ), owner_id (FK -> users) |
| group_members | Связь M:N групп и участников | group_id (FK), user_id (FK), member_role (Owner/Moderator/Member) |
| group_folders | Тематические папки в группе | id (PK, UUID), group_id (FK -> friend_groups), name, icon, color |
| folder_items | Связь M:N папок и тайтлов | folder_id (FK -> group_folders), media_item_id (FK -> media_items), note |


**Листинг 3.1 – Фрагмент DDL-скрипта создания ключевых таблиц (Data/schema.sql)**
```
CREATE TABLE IF NOT EXISTS reviews (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    media_item_id UUID NOT NULL REFERENCES media_items(id) ON DELETE CASCADE,
    user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    rating INT NOT NULL CHECK (rating >= 0 AND rating <= 10),
    review_text TEXT NOT NULL DEFAULT '',
    visibility VARCHAR(20) NOT NULL DEFAULT 'Public' CHECK (visibility IN ('Private', 'Groups', 'Public')),
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (media_item_id, user_id)
);

CREATE TABLE IF NOT EXISTS group_folders (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    group_id UUID NOT NULL REFERENCES friend_groups(id) ON DELETE CASCADE,
    name VARCHAR(100) NOT NULL,
    description TEXT NOT NULL DEFAULT '',
    icon VARCHAR(16) NOT NULL DEFAULT 'DIR',
    color VARCHAR(24) NOT NULL DEFAULT '#e8a838',
    created_by UUID REFERENCES users(id) ON DELETE SET NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS folder_items (
    folder_id UUID NOT NULL REFERENCES group_folders(id) ON DELETE CASCADE,
    media_item_id UUID NOT NULL REFERENCES media_items(id) ON DELETE CASCADE,
    added_by UUID REFERENCES users(id) ON DELETE SET NULL,
    note TEXT NOT NULL DEFAULT '',
    added_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (folder_id, media_item_id)
);
```


## 3.2 Реализация слоя доступа к данным на чистом ADO.NET (Npgsql)

Работа с PostgreSQL инкапсулирована в папке Repositories и опирается на фабрику подключений IDbConnectionFactory (класс DbConnectionFactory), которая создаёт и асинхронно открывает экземпляры NpgsqlConnection по строке подключения из конфигурации appsettings.json.

Все SQL-запросы выполняются через NpgsqlCommand с явной привязкой параметров (Parameters.AddWithValue), что полностью исключает риск SQL-инъекций. Для операций, затрагивающих несколько таблиц (создание проекта с жанрами и рецензией, создание группы с добавлением владельца и стартовой папки, первичное наполнение БД из seed.json), применяются транзакции NpgsqlTransaction.


**Листинг 3.2 – Транзакционное создание медиа-проекта и рецензии в MediaRepository.cs (ADO.NET)**
```
public async Task<Guid> CreateMediaWithReviewAsync(MediaFormViewModel model, Guid userId)
{
    await using var conn = await _dbFactory.CreateOpenConnectionAsync();
    await using var tx = await conn.BeginTransactionAsync();

    try
    {
        var mediaId = Guid.NewGuid();
        const string insertMedia = @"
            INSERT INTO media_items (id, title, media_type, origin, platforms, poster_url, release_year, created_by)
            VALUES (@id, @title, @type, @origin, @platforms, @poster, @year, @uid);";

        await using (var cmd = new NpgsqlCommand(insertMedia, conn, tx))
        {
            cmd.Parameters.AddWithValue("id", mediaId);
            cmd.Parameters.AddWithValue("title", model.Title.Trim());
            cmd.Parameters.AddWithValue("type", model.MediaType);
            cmd.Parameters.AddWithValue("origin", model.Origin ?? "Не русский");
            cmd.Parameters.AddWithValue("platforms", (model.SelectedPlatforms ?? []).ToArray());
            cmd.Parameters.AddWithValue("poster", string.IsNullOrWhiteSpace(model.PosterUrl) ? DBNull.Value : model.PosterUrl.Trim());
            cmd.Parameters.AddWithValue("year", model.ReleaseYear.HasValue ? model.ReleaseYear.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("uid", userId);
            await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return mediaId;
    }
    catch
    {
        await tx.RollbackAsync();
        throw;
    }
}
```

Особый интерес представляет SQL-фильтрация видимости оценок друзей в общих группах. С помощью коррелированного подзапроса EXISTS по таблице group_members пользователь автоматически видит все рецензии с уровнем видимости 'Groups' только тех авторов, с которыми он состоит хотя бы в одной общей группе:


**Листинг 3.3 – SQL-предикат проверки доступа к рецензиям друзей в MediaRepository.cs**
```
private const string VisibilityClause = @"
    (
        r.visibility = 'Public'
        OR (@uid IS NOT NULL AND r.user_id = @uid)
        OR (@uid IS NOT NULL AND r.visibility = 'Groups' AND EXISTS (
            SELECT 1 FROM group_members gm1
            JOIN group_members gm2 ON gm1.group_id = gm2.group_id
            WHERE gm1.user_id = r.user_id AND gm2.user_id = @uid
        ))
    )";
```


## 3.3 Реализация серверной логики, аутентификации и групп друзей

Безопасность учётных записей обеспечивается классом PasswordService, использующим криптографически стойкий алгоритм PBKDF2 на базе SHA-256 (100 000 итераций и случайная 16-байтная соль для каждого пароля) и сравнение с постоянным временем выполнения CryptographicOperations.FixedTimeEquals. После проверки логина и пароля в AccountController формируются Claims (идентификатор пользователя, логин, email, роль User/Admin, отображаемое имя и цвет профиля) и выдаётся подписанная HttpOnly Cookie-сессия.

Контроллер GroupsController отвечает за жизненный цикл дружеских групп и папок внутри них: создание новой группы с уникальным инвайт-кодом, вступление по коду, добавление друга по логину (AddMember), создание тематических папок (CreateFolder) и добавление/удаление тайтлов в папки (AddToFolder / RemoveFromFolder). При открытии страницы группы (Details) из PostgreSQL через ADO.NET загружаются состав участников с их статистикой, список папок с карточками и заметками, а также лента оценок всех друзей этой группы.


## 3.4 Реализация пользовательского интерфейса (Razor Views) и Колеса Фортуны

Пользовательский интерфейс построен на серверных представлениях Razor (.cshtml) с единым шаблоном Views/Shared/_Layout.cshtml в строгом угловатом ретро-стиле (Tailwind CSS и кастомная таблица стилей wwwroot/css/site.css): тёмный графитовый фон (#111215) с фоновыми волнами, чёткие рамки без скругления, жёсткие сдвинутые тени, янтарные (#e8a838) и бирюзовые (#2dd4bf) акценты, а также комбинация шрифтов Space Grotesk, Inter и JetBrains Mono без визуального шума.

Страница «Колесо Фортуны» (Views/Wheel/Index.cshtml) сочетает серверную логику подбора (WheelController + WheelService) с клиентской графикой на HTML5 Canvas: плавное вращение с кубическим замедлением сопровождается синтезированными 8-битными щелчками через Web Audio API и салютом из частиц (Confetti). Сервис WheelService поддерживает три режима источника: «Мировой топ» (живой запрос случайного фильма к API Кинопоиска с резервным пулом из 34 фильмов, либо пул из 66 игр), «Каталог портала» (случайный выбор из всех фильмов и игр базы данных) и «Папка группы» (выбор тайтла прямо из выбранной подборки друзей), при этом клиент передаёт список недавно выпавших названий (exclude) для исключения повторов.

При первом запуске системы класс DatabaseInitializer в рамках транзакции автоматически перенёс 32 исторических фильма и 25 видеоигр из файла seed.json, создал 5 учётных записей (egor, leha, dima, sidorov67, admin), 24 жанра, 2 группы («Киноклуб 67» и «Кооп и Хардкор») и 4 тематические папки (TOP, ROFL, EVE, COOP) с 22 предзаполненными тайтлами.


# Заключение

В ходе выполнения курсовой работы было спроектировано и разработано полноценное веб-приложение — кино-игровой медиапортал «RateDeck».

Анализ предметной области и существующих аналогов (Кинопоиск, IMDb, Letterboxd, Backloggd) подтвердил актуальность создания единой платформы, объединяющей рецензирование фильмов и видеоигр в кругу друзей. На основе сформированных требований был выбран и обоснован современный технологический стек: платформа .NET 10, веб-фреймворк ASP.NET Core MVC с серверной генерацией представлений Razor (.cshtml), чистая технология доступа к данным ADO.NET (официальный провайдер Npgsql) и реляционная СУБД PostgreSQL 16.

Спроектированная схема базы данных состоит из 9 нормализованных таблиц со строгими ограничениями ссылочной целостности и индексами. Весь слой доступа к данным реализован без использования сторонних ORM с применением параметризованных команд, потокового чтения NpgsqlDataReader и транзакций NpgsqlTransaction. В приложении реализованы все ключевые требования: 14 отдельных представлений и маршрутов с удобной навигацией, система учётных записей с хешированием паролей PBKDF2-SHA256, ролевая модель доступа (Гость, Пользователь, Администратор), механизм дружеских групп с инвайт-кодами и добавлением друзей по логину, система тематических папок внутри групп, «Колесо Фортуны» с поддержкой API Кинопоиска, расширенных пулов и выбора из папок, а также аналитический модуль.

Таким образом, цель курсовой работы достигнута, а все поставленные задачи выполнены в полном объёме. В дальнейшем проект может быть расширен интеграцией с внешними игровыми API, системой комментариев под отдельными рецензиями и уведомлениями в реальном времени через SignalR.


# Список использованных источников

1. Официальная документация Microsoft по платформе ASP.NET Core MVC [Электронный ресурс]. – URL: https://learn.microsoft.com/ru-ru/aspnet/core/mvc/overview (дата обращения: 01.12.2026).

2. Официальная документация Microsoft по ADO.NET и работе с базами данных в .NET [Электронный ресурс]. – URL: https://learn.microsoft.com/ru-ru/dotnet/framework/data/adonet/ (дата обращения: 01.12.2026).

3. Официальная документация провайдера Npgsql (ADO.NET Data Provider for PostgreSQL) [Электронный ресурс]. – URL: https://www.npgsql.org/doc/ (дата обращения: 01.12.2026).

4. Официальная документация СУБД PostgreSQL 16 [Электронный ресурс]. – URL: https://www.postgresql.org/docs/16/ (дата обращения: 01.12.2026).

5. Фримен А. ASP.NET Core MVC с примерами на C# для профессионалов / А. Фримен. – М.: Диалектика, 2023. – 880 с.

6. Троелсен Э. Язык программирования C# 10 и платформа .NET 6 / Э. Троелсен, Ф. Джепикс. – СПб.: БХВ-Петербург, 2023. – 1312 с.

7. Мартин Р. Чистая архитектура. Искусство разработки программного обеспечения / Р. Мартин. – СПб.: Питер, 2022. – 352 с.

8. Дейт К. Дж. Введение в системы баз данных / К. Дж. Дейт. – 8-е изд. – М.: Вильямс, 2021. – 1328 с.

9. Кузнецов С. Д. Основы баз данных / С. Д. Кузнецов. – М.: Интернет-Университет Информационных Технологий, 2020. – 484 с.

10. Моргунов Е. П. PostgreSQL. Основы языка SQL / Е. П. Моргунов. – СПб.: БХВ-Петербург, 2022. – 336 с.

11. Рогов Е. В. PostgreSQL изнутри / Е. В. Рогов. – М.: ДМК Пресс, 2023. – 660 с.

12. Документация фреймворка Tailwind CSS [Электронный ресурс]. – URL: https://tailwindcss.com/docs (дата обращения: 01.12.2026).

13. ГОСТ 2.105-95. Единая система конструкторской документации. Общие требования к текстовым документам. – М.: ИПК Издательство стандартов, 1996.

14. ГОСТ 7.1-2003. Библиографическая запись. Библиографическое описание. Общие требования и правила составления. – М.: Стандартинформ, 2004.


# Приложение А. Полный SQL-скрипт схемы базы данных (Data/schema.sql)


**Листинг А.1 – Data/schema.sql**
```
CREATE EXTENSION IF NOT EXISTS pgcrypto;

CREATE TABLE IF NOT EXISTS users (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    username VARCHAR(50) NOT NULL UNIQUE,
    display_name VARCHAR(100) NOT NULL,
    email VARCHAR(150) NOT NULL UNIQUE,
    password_hash TEXT NOT NULL,
    role VARCHAR(20) NOT NULL DEFAULT 'User' CHECK (role IN ('User', 'Admin')),
    avatar_color VARCHAR(20) NOT NULL DEFAULT '#6366f1',
    bio TEXT NOT NULL DEFAULT '',
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS genres (
    id SERIAL PRIMARY KEY,
    name VARCHAR(60) NOT NULL,
    media_type VARCHAR(10) NOT NULL CHECK (media_type IN ('Movie', 'Game')),
    badge_color VARCHAR(30) NOT NULL DEFAULT 'indigo',
    UNIQUE (name, media_type)
);

CREATE TABLE IF NOT EXISTS media_items (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    title VARCHAR(200) NOT NULL,
    media_type VARCHAR(10) NOT NULL CHECK (media_type IN ('Movie', 'Game')),
    origin VARCHAR(50) NOT NULL DEFAULT 'Не русский',
    platforms TEXT[] NOT NULL DEFAULT ARRAY[]::TEXT[],
    poster_url TEXT,
    release_year INT,
    created_by UUID REFERENCES users(id) ON DELETE SET NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS media_genres (
    media_item_id UUID NOT NULL REFERENCES media_items(id) ON DELETE CASCADE,
    genre_id INT NOT NULL REFERENCES genres(id) ON DELETE CASCADE,
    PRIMARY KEY (media_item_id, genre_id)
);

CREATE TABLE IF NOT EXISTS reviews (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    media_item_id UUID NOT NULL REFERENCES media_items(id) ON DELETE CASCADE,
    user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    rating INT NOT NULL CHECK (rating >= 0 AND rating <= 10),
    review_text TEXT NOT NULL DEFAULT '',
    visibility VARCHAR(20) NOT NULL DEFAULT 'Public' CHECK (visibility IN ('Private', 'Groups', 'Public')),
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (media_item_id, user_id)
);

CREATE TABLE IF NOT EXISTS friend_groups (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    name VARCHAR(120) NOT NULL,
    description TEXT NOT NULL DEFAULT '',
    invite_code VARCHAR(16) NOT NULL UNIQUE,
    owner_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS group_members (
    group_id UUID NOT NULL REFERENCES friend_groups(id) ON DELETE CASCADE,
    user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    member_role VARCHAR(20) NOT NULL DEFAULT 'Member' CHECK (member_role IN ('Owner', 'Moderator', 'Member')),
    joined_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (group_id, user_id)
);

CREATE TABLE IF NOT EXISTS group_folders (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    group_id UUID NOT NULL REFERENCES friend_groups(id) ON DELETE CASCADE,
    name VARCHAR(100) NOT NULL,
    description TEXT NOT NULL DEFAULT '',
    icon VARCHAR(16) NOT NULL DEFAULT 'DIR',
    color VARCHAR(24) NOT NULL DEFAULT '#e8a838',
    created_by UUID REFERENCES users(id) ON DELETE SET NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS folder_items (
    folder_id UUID NOT NULL REFERENCES group_folders(id) ON DELETE CASCADE,
    media_item_id UUID NOT NULL REFERENCES media_items(id) ON DELETE CASCADE,
    added_by UUID REFERENCES users(id) ON DELETE SET NULL,
    note TEXT NOT NULL DEFAULT '',
    added_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (folder_id, media_item_id)
);

CREATE INDEX IF NOT EXISTS ix_media_items_type_created ON media_items (media_type, created_at DESC);
CREATE INDEX IF NOT EXISTS ix_reviews_user_id ON reviews (user_id);
CREATE INDEX IF NOT EXISTS ix_reviews_media_item_id ON reviews (media_item_id);
CREATE INDEX IF NOT EXISTS ix_reviews_rating ON reviews (rating);
CREATE INDEX IF NOT EXISTS ix_group_members_user_id ON group_members (user_id);
CREATE INDEX IF NOT EXISTS ix_group_folders_group_id ON group_folders (group_id);
```


# Приложение Б. Фрагмент репозитория групп и папок (Repositories/GroupRepository.cs)


**Листинг Б.1 – Создание группы, инвайты и работа с папками (строки 1–170)**
```
using MediaReviewsPortal.Data;
using MediaReviewsPortal.Models;
using Npgsql;

namespace MediaReviewsPortal.Repositories;

public interface IGroupRepository
{
    Task<List<FriendGroup>> GetUserGroupsAsync(Guid userId);
    Task<Guid> CreateGroupAsync(string name, string description, Guid ownerId);
    Task<(bool Success, string Message, Guid? GroupId)> JoinByInviteCodeAsync(string inviteCode, Guid userId);
    Task<(bool Success, string Message)> AddMemberByUsernameAsync(Guid groupId, string username, Guid actorUserId);
    Task<bool> RemoveMemberAsync(Guid groupId, Guid targetUserId, Guid actorUserId);
    Task<bool> DeleteGroupAsync(Guid groupId, Guid actorUserId);
    Task<GroupDetailsViewModel?> GetGroupDetailsAsync(Guid groupId, Guid currentUserId, Guid? selectedFolderId = null);

    Task<Guid?> CreateFolderAsync(Guid groupId, string name, string description, string icon, string color, Guid userId);
    Task<bool> DeleteFolderAsync(Guid folderId, Guid groupId, Guid userId);
    Task<bool> AddItemToFolderAsync(Guid folderId, Guid mediaItemId, Guid userId, string? note);
    Task<bool> RemoveItemFromFolderAsync(Guid folderId, Guid mediaItemId, Guid userId);

    Task<List<GroupFolderOption>> GetUserFolderOptionsAsync(Guid userId);
    Task<List<GroupReviewFeedItem>> GetFriendsActivityFeedAsync(Guid userId, int limit = 8);
    Task<WheelItem?> GetRandomFromFolderAsync(Guid folderId, Guid userId);
}

public class GroupRepository : IGroupRepository
{
    private readonly IDbConnectionFactory _dbFactory;

    public GroupRepository(IDbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<List<FriendGroup>> GetUserGroupsAsync(Guid userId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT fg.id, fg.name, fg.description, fg.invite_code, fg.owner_id, u.display_name, fg.created_at,
                   (SELECT COUNT(*) FROM group_members gm2 WHERE gm2.group_id = fg.id) AS members_cnt,
                   (SELECT COUNT(*) FROM group_folders gf WHERE gf.group_id = fg.id) AS folders_cnt
            FROM friend_groups fg
            JOIN group_members gm ON gm.group_id = fg.id
            JOIN users u ON u.id = fg.owner_id
            WHERE gm.user_id = @uid
            ORDER BY fg.created_at DESC;";

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("uid", userId);

        var list = new List<FriendGroup>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new FriendGroup
            {
                Id = r.GetGuid(0),
                Name = r.GetString(1),
                Description = r.GetString(2),
                InviteCode = r.GetString(3),
                OwnerId = r.GetGuid(4),
                OwnerDisplayName = r.GetString(5),
                CreatedAt = r.GetDateTime(6),
                MembersCount = Convert.ToInt32(r.GetInt64(7)),
                FoldersCount = Convert.ToInt32(r.GetInt64(8))
            });
        }
        return list;
    }

    public async Task<Guid> CreateGroupAsync(string name, string description, Guid ownerId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            var groupId = Guid.NewGuid();
            var inviteCode = GenerateInviteCode();

            const string insertGroup = @"
                INSERT INTO friend_groups (id, name, description, invite_code, owner_id)
                VALUES (@id, @name, @desc, @code, @ownerId);";
            await using (var cmd = new NpgsqlCommand(insertGroup, conn, tx))
            {
                cmd.Parameters.AddWithValue("id", groupId);
                cmd.Parameters.AddWithValue("name", name.Trim());
                cmd.Parameters.AddWithValue("desc", description?.Trim() ?? "");
                cmd.Parameters.AddWithValue("code", inviteCode);
                cmd.Parameters.AddWithValue("ownerId", ownerId);
                await cmd.ExecuteNonQueryAsync();
            }

            const string insertOwner = @"
                INSERT INTO group_members (group_id, user_id, member_role)
                VALUES (@gid, @uid, 'Owner');";
            await using (var cmd = new NpgsqlCommand(insertOwner, conn, tx))
            {
                cmd.Parameters.AddWithValue("gid", groupId);
                cmd.Parameters.AddWithValue("uid", ownerId);
                await cmd.ExecuteNonQueryAsync();
            }

            const string insertDefaultFolder = @"
                INSERT INTO group_folders (id, group_id, name, description, icon, color, created_by)
                VALUES (@fid, @gid, @fname, @fdesc, @icon, @color, @uid);";
            await using (var cmd = new NpgsqlCommand(insertDefaultFolder, conn, tx))
            {
                cmd.Parameters.AddWithValue("fid", Guid.NewGuid());
                cmd.Parameters.AddWithValue("gid", groupId);
                cmd.Parameters.AddWithValue("fname", "Посмотреть / поиграть вместе");
                cmd.Parameters.AddWithValue("fdesc", "Общий список кандидатов для совместного отдыха.");
                cmd.Parameters.AddWithValue("icon", "EVE");
                cmd.Parameters.AddWithValue("color", "#e8a838");
                cmd.Parameters.AddWithValue("uid", ownerId);
                await cmd.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
            return groupId;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<(bool Success, string Message, Guid? GroupId)> JoinByInviteCodeAsync(string inviteCode, Guid userId)
    {
        if (string.IsNullOrWhiteSpace(inviteCode))
            return (false, "Введите инвайт-код группы.", null);

        await using var conn = await _dbFactory.CreateOpenConnectionAsync();

        const string findSql = "SELECT id, name FROM friend_groups WHERE UPPER(invite_code) = UPPER(@code);";
        Guid? groupId = null;
        string groupName = "";
        await using (var cmd = new NpgsqlCommand(findSql, conn))
        {
            cmd.Parameters.AddWithValue("code", inviteCode.Trim());
            await using var r = await cmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                groupId = r.GetGuid(0);
                groupName = r.GetString(1);
            }
        }

        if (!groupId.HasValue)
            return (false, "Группа с таким инвайт-кодом не найдена.", null);

        const string insertSql = @"
            INSERT INTO group_members (group_id, user_id, member_role)
            VALUES (@gid, @uid, 'Member')
            ON CONFLICT (group_id, user_id) DO NOTHING;";
        await using (var cmd = new NpgsqlCommand(insertSql, conn))
        {
            cmd.Parameters.AddWithValue("gid", groupId.Value);
            cmd.Parameters.AddWithValue("uid", userId);
            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0)
                return (true, $"Вы уже состоите в группе «{groupName}».", groupId);
        }

        return (true, $"Вы успешно присоединились к группе «{groupName}»!", groupId);
    }

    public async Task<(bool Success, string Message)> AddMemberByUsernameAsync(Guid groupId, string username, Guid actorUserId)
```


# Приложение В. Контроллер аутентификации и ролей (Controllers/AccountController.cs)


**Листинг В.1 – Controllers/AccountController.cs**
```
using System.Security.Claims;
using MediaReviewsPortal.Infrastructure;
using MediaReviewsPortal.Models;
using MediaReviewsPortal.Repositories;
using MediaReviewsPortal.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediaReviewsPortal.Controllers;

public class AccountController : Controller
{
    private readonly IUserRepository _userRepo;
    private readonly IMediaRepository _mediaRepo;
    private readonly IGroupRepository _groupRepo;

    public AccountController(
        IUserRepository userRepo,
        IMediaRepository mediaRepo,
        IGroupRepository groupRepo)
    {
        _userRepo = userRepo;
        _mediaRepo = mediaRepo;
        _groupRepo = groupRepo;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userRepo.GetByLoginAsync(model.Login);
        if (user == null || !PasswordService.VerifyPassword(model.Password, user.PasswordHash))
        {
            ModelState.AddModelError(string.Empty, "Неверный логин или пароль.");
            return View(model);
        }

        if (!user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Учетная запись заблокирована администратором.");
            return View(model);
        }

        await SignInUserAsync(user);
        TempData["ToastSuccess"] = $"С возвращением, {user.DisplayName}!";

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return Redirect(model.ReturnUrl);

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View(new RegisterViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        if (await _userRepo.ExistsAsync(model.Username, model.Email))
        {
            ModelState.AddModelError(string.Empty, "Пользователь с таким логином или Email уже существует.");
            return View(model);
        }

        var palette = new[] { "#6366f1", "#ec4899", "#10b981", "#f59e0b", "#06b6d4", "#8b5cf6" };
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = model.Username.Trim(),
            DisplayName = model.DisplayName.Trim(),
            Email = model.Email.Trim(),
            PasswordHash = PasswordService.HashPassword(model.Password),
            Role = "User",
            AvatarColor = palette[Random.Shared.Next(palette.Length)],
            Bio = "Новый участник медиапортала."
        };

        await _userRepo.CreateAsync(user);
        await SignInUserAsync(user);
        TempData["ToastSuccess"] = "Регистрация прошла успешно! Создайте свою первую группу друзей.";
        return RedirectToAction("Index", "Groups");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["ToastInfo"] = "Вы вышли из аккаунта.";
        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var userId = User.GetUserId()!.Value;
        var user = await _userRepo.GetByIdAsync(userId);
        if (user == null) return RedirectToAction(nameof(Login));

        var reviews = await _mediaRepo.GetUserReviewsAsync(userId);
        var groups = await _groupRepo.GetUserGroupsAsync(userId);

        var vm = new ProfileViewModel
        {
            User = user,
            ReviewsCount = reviews.Count,
            AverageRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.Rating), 1) : 0,
            GroupsCount = groups.Count,
            MyReviews = reviews
        };

        return View(vm);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(string displayName, string bio, string avatarColor)
    {
        var userId = User.GetUserId()!.Value;
        if (string.IsNullOrWhiteSpace(displayName))
        {
            TempData["ToastError"] = "Имя не может быть пустым.";
            return RedirectToAction(nameof(Profile));
        }

        await _userRepo.UpdateProfileAsync(userId, displayName, bio ?? "", avatarColor ?? "#6366f1");
        var updatedUser = await _userRepo.GetByIdAsync(userId);
        if (updatedUser != null) await SignInUserAsync(updatedUser);

        TempData["ToastSuccess"] = "Профиль обновлён!";
        return RedirectToAction(nameof(Profile));
    }

    public IActionResult AccessDenied()
    {
        return View();
    }

    private async Task SignInUserAsync(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new("DisplayName", user.DisplayName),
            new("AvatarColor", user.AvatarColor)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(14) });
    }
}
```
