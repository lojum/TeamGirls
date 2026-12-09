# Безпека SmartLib

## Повідомлення про вразливість

Якщо ви знайшли вразливість у SmartLib, **не створюйте публічний issue з подробицями**. Напишіть команді напряму (особисте повідомлення або командний чат) і вкажіть:

- що саме не так і в якому файлі чи вікні;
- як відтворити проблему;
- до чого вона може призвести.

Ми підтвердимо отримання, перевіримо проблему, підготуємо виправлення через pull request і лише після цього розповімо подробиці.

Виправлення безпеки потрапляють у гілку `main`.

---

## Базова перевірка безпеки (етап 8)

Дата перевірки: 25.11.2026. Перевіряли: Софія Шелеп, Юлія Назарова.

### Перевірені ризики і виконані заходи

| Ризик | STRIDE | Що перевірили | Захід | Де / чим підтверджено |
|---|---|---|---|---|
| Викрадення паролів з бази | I | як зберігаються паролі | PBKDF2-SHA256, 210 000 ітерацій, випадкова сіль 16 байт, порівняння за сталий час (`FixedTimeEquals`); старі хеші BCrypt теж підтримуються | `PasswordHasher.cs`; `PasswordHasherTests`; `SecurityIntegrationTests.PasswordHashes_InDatabase_AreNeverPlainText` |
| Підбір пароля, перевірка, чи існує акаунт | S / I | повідомлення при невдалому вході | однакове повідомлення для всіх причин («Incorrect email or password, or the account is inactive.»); кожна спроба записується в журнал з причиною | `LoginViewModel`; `AuthServiceTests` |
| SQL-ін'єкції | T / I | чи є в коді «сирий» SQL | лише LINQ / EF Core, тобто параметризовані запити; `FromSqlRaw` / `ExecuteSqlRaw` не використовуються | пошук у коді; `SecurityIntegrationTests` — 4 спроби ін'єкції в пошуку книг і при вході на справжній PostgreSQL |
| Дії не за роллю | E | хто може видавати книги та формувати звіти | роль перевіряється в сервісі, а не лише в інтерфейсі: видавати може тільки активний бібліотекар, звіти — лише активний адміністратор | `LoanService`, `ReportService`; `LoanServiceTests`, `ReportServiceTests`; `LoanTriggerTests`, `ReportIntegrationTests` |
| Витік секретів | I | історія git, конфігурація | рядок підключення — у user-secrets, `appsettings.json` порожній; пароль бази, що був в історії git (коміти `1c99b07`, `c13a2ee`), **змінено 25.11.2026** — старий не діє; увімкнено Secret scanning і Push protection | README, розділ «Підключення до бази даних»; Settings → Code security |
| Персональні дані в журналі | I / R | вміст журналу; сповіщення CodeQL | у журнал не пишуться паролі, хеші, email і рядок підключення — лише id користувача і причина. CodeQL знайшов email у 6 записах журналу (`cs/exposure-of-private-information`) — виправлено в PR #90, усі 6 сповіщень закрито | `AppLoggingTests`, `AuthServiceTests`, `UserServiceTests`; Security → Code scanning |
| Некоректні дані | T | правила форм і бази | email у формах перевіряється тим самим правилом, що й `DOMAIN email_address` у базі; у базі — `DOMAIN` (email, ISBN, рік), CHECK, унікальні індекси | `RegistrationValidator`; тести email; `SchemaConstraintTests` |
| Одночасні зміни | T / D | дві видачі того самого примірника | унікальний індекс `ux_loans_one_active_per_copy` + зрозуміле повідомлення замість технічної помилки | `LoanTriggerTests.IssueBook_CopyIssuedConcurrently_…` |
| Аварійне завершення | D | необроблені винятки | глобальний перехоплювач: запис у журнал і зрозуміле вікно, застосунок працює далі | `GlobalExceptionHandler`; `GlobalExceptionHandlerTests` |
| Вразливі залежності, помилки в коді | T / E / D | пакети NuGet, C#-код | Dependabot (щотижня), CodeQL на кожен PR і щотижня, аудит NuGet у CI (`dotnet list package --vulnerable --include-transitive`) | вкладка Security; `.github/workflows/ci.yml` |
| Неперевірені зміни в основній гілці | T / E / R | налаштування гілки `main` | захист `main`: лише через PR, 1 схвалення іншої учасниці, обов'язкові перевірки CI, заборона force push і видалення | Settings → Rules |

---

## Модель загроз STRIDE (етап 9)

### Схема меж довіри

```text
+-----------------------------------+
| Користувач (Reader/Librarian/Admin)|
+-----------------+-----------------+
                  |  WPF UI (логін, пошук, дії, звіти)
                  v
+-----------------------------------+
| Trust Boundary 1: WPF-клієнт      |
| (Views, ViewModels, BusinessLogic)|
+-----------------+-----------------+
                  |  Npgsql / EF Core (user-secrets, TLS/SSL)
                  v
+-----------------------------------+
| Trust Boundary 2: База даних      |
| (PostgreSQL / Supabase, тригери,  |
|  домени, CHECK, представлення)    |
+-----------------------------------+