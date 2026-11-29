# F-01. Заголовки безпеки відсутні у відповіді 500

**Статус:** Fixed  
**Актив:** HTTP-відповіді API для браузерних клієнтів (захисні заголовки `X-Content-Type-Options`, `Referrer-Policy`, `Content-Security-Policy`)  
**Компонент:** конвеєр middleware в `src/SecureLab.Api/Program.cs` (обробник помилок і middleware заголовків)  
**Пріоритет:** P3

## Передумови і межі огляду

- Commit: review-start `9721d62832c7a149af0bb9cfcee0e094ca74ed5c` (тег `v0.5.0`), гілка `lab/6-hardening-review`.
- Середовище: production-like запуск (`dotnet run --no-launch-profile -c Release`, `ASPNETCORE_ENVIRONMENT=Production`, `http://localhost:5080`); PostgreSQL з Docker Compose, до API передано недосяжний порт БД (`54399`) через `ConnectionStrings__SecureLab`; `infra/compose.yaml` не змінювався.
- Обліковий запис: не потрібен, запит анонімний (`POST /api/auth/login`, вигадані дані `alice` / `NotARealPassword1!`).
- Reset: не потрібен.
- Маршрут: `POST /api/auth/login`; контрольована помилка з'єднання з БД спричиняє необроблений виняток.
- Виключення: інші джерела винятків не перебиралися; перевірено один шлях помилки (недосяжна БД під час входу).

## Відтворення

1. Зупинити API. Запустити production-like профіль із недосяжною БД (порт `54399`).
2. Надіслати один запит:

   ```
   POST http://localhost:5080/api/auth/login
   Content-Type: application/json
   Accept: application/problem+json

   {"userName":"alice","password":"NotARealPassword1!"}
   ```

3. Переглянути заголовки відповіді й порівняти їх із відповідями `200`, `404`, `400` і статичної сторінки.

**Expected:** `500 application/problem+json` із безпечним `title` і `traceId`, а також з тими самими захисними заголовками, що й в інших відповідях API: `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'self'; frame-ancestors 'none'`.

**Actual (до виправлення):** `500 application/problem+json`, `traceId` `00-fcdcee2e65f899cc11b8223854c6bbac-147b1bf9ef1af621-00`; у відповіді є лише `Connection`, `Content-Type`, `Date`, `Server`, `Cache-Control`, `Expires`, `Pragma`, `Transfer-Encoding`. Жодного з трьох захисних заголовків немає. Тіло відповіді безпечне: без stack trace, SQL, шляхів і connection string. У журналі є запис `ExceptionHandlerMiddleware[1]` із тим самим `TraceId` (`fcdcee2e65f899cc11b8223854c6bbac`).

## Вплив і ймовірність

**Статус перевірки:** спостережено локально.

Відповідь 500 надсилалась без заголовків, які застосовуються до решти відповідей (захист від MIME-sniffing, обмеження `Referer`, CSP, заборона вбудовування в чужі iframe). Пряме розкриття даних не спостерігалось. Тому вплив низький: відсутній додатковий рівень захисту саме для відповідей про помилку. Ймовірність низька: сценарій потребує необробленого винятку (наприклад, недоступність БД), а не лише ввід нападника. Оцінка якісна, CVSS не обчислювався.

## Першопричина

У baseline middleware, що додає захисні заголовки, зареєстрований у `Program.cs` після `app.UseExceptionHandler()`. Відповідь 500 формує обробник помилок, і заголовки, встановлені цим middleware, до неї не потрапляли (спостережено: на `200`, `404`, `400` заголовки є, на `500` немає). Причина в порядку обробки в конвеєрі, а не в конкретному payload.

## Виправлення

Middleware, що додає X-Content-Type-Options, Referrer-Policy і Content-Security-Policy, перенесено перед UseExceptionHandler(), а заголовки тепер встановлюються у зворотному виклику Response.OnStarting, який виконується безпосередньо перед відправкою відповіді. Обробник винятків скидає раніше встановлені заголовки, але OnStarting спрацьовує пізніше, тому відповідь 500 (ProblemDetails) отримує той самий набір заголовків, що й решта класів відповідей. Виправлення в коміті 3bb3952 (Program.cs).

Fixed commit: [[ЗАМІНИТИ: hash коміту виправлення з `git log --oneline -15`]].

Виправлення усуває саме причину (порядок конвеєра), а не додає заголовки лише для одного маршруту. Ніяких змін у поведінці API (коди відповідей, `traceId`, безпечне тіло помилки) не вносилось.

## Retest

Повторено початковий негативний сценарій із тим самим запитом (production-like профіль, недосяжна БД, анонімний `POST /api/auth/login`).

**Actual (після виправлення):** `500 application/problem+json`, `traceId` `00-6d738aaa735fcea30d763265d2f383de-d3f800f2c502500c-00`; у відповіді тепер є `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` і `Content-Security-Policy: default-src 'self'; frame-ancestors 'none'`. Тіло лишилось безпечним (без stack trace, SQL, шляхів, connection string).

## Positive regression

Легітимні відповіді зберігають заголовки й працюють:

- статична сторінка `GET /` → `200` із трьома заголовками;
- `GET /api/incidents` → `200` із трьома заголовками;
- `GET /api/incidents?status=Unknown` → `400` із трьома заголовками;
- `GET /api/incidents/99999999-9999-9999-9999-999999999999` → `404` із трьома заголовками;
- повний `dotnet test SecureLab.sln -c Release` проходить (38 тестів, 0 помилок), клієнт `auth-lab.html` і `browser-lab.html` працює.

## Залишковий ризик

- Перевірено один шлях помилки (недосяжна БД під час входу). Інші джерела необроблених винятків окремо не перебиралися, хоча вони проходять через той самий обробник.
- HSTS не налаштовано: профіль лише `http` на `localhost`, транспортна безпека не оцінювалась.
- Набір заголовків не розширювався (немає, наприклад, `Permissions-Policy`); CSP є другим рівнем захисту й не замінює виправлення виявлених причин.

## Доказ

- Команда відтворення: запит `POST /api/auth/login` з `commands/unexpected-error.http`; перевірка заголовків: `curl.exe -i -X POST http://localhost:5080/api/auth/login -H "Content-Type: application/json" -H "Accept: application/problem+json" --data-binary "@(файл із тілом запиту)"`.
- До виправлення: відповідь `500 application/problem+json` без `X-Content-Type-Options`, `Referrer-Policy`, `Content-Security-Policy`; `traceId` `00-fcdcee2e65f899cc11b8223854c6bbac-147b1bf9ef1af621-00`. Запис журналу: `ExceptionHandlerMiddleware[1]`, `TraceId:fcdcee2e65f899cc11b8223854c6bbac`; середній сегмент `traceId` відповіді збігається з `TraceId` у журналі.
- Після виправлення: той самий запит → `500 application/problem+json`, `traceId` `00-6d738aaa735fcea30d763265d2f383de-d3f800f2c502500c-00`, усі три заголовки присутні.
- Positive regression: `curl.exe -s -o NUL -D - http://localhost:5080/` → `200` із трьома заголовками; `GET /api/incidents` → `200`, `GET /api/incidents?status=Unknown` → `400`, `GET /api/incidents/99999999-9999-9999-9999-999999999999` → `404` (у всіх три заголовки); `curl.exe -i http://localhost:5080/health` → `200`; повний `dotnet test SecureLab.sln -c Release`.
- Журнали й відповіді не містять пароля, cookie, токенів і connection string.
