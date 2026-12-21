# SkipMaster

Команды выполняются из корня проекта. Для локального запуска нужен .NET 10 SDK, для контейнеров — Docker Compose. Данные PostgreSQL сохраняются в именованном томе.

## 4. PostgreSQL и EF Core

```sh
docker compose up -d --wait database
dotnet run --project SkipMaster.DatabaseApp -- new --days 100 --seed 123 --pause-ms 1000
```

Остановите процесс через Ctrl+C после нескольких дней. Следующая команда выбирает последний начатый незавершённый семестр и запускает следующий день.

```sh
dotnet run --project SkipMaster.DatabaseApp -- resume
```

Без параметров new создаёт семестр на 100 дней со случайным seed и без паузы. Условие точного повтора — та же реализация стратегии и генератора. Если история не совпадает с повтором, загрузка прерывается.

Подключение с компьютера идёт через 127.0.0.1:5433. Для другой базы задайте SKIPMASTER_CONNECTION_STRING. Схема создаётся при запуске через MigrateAsync. Модель и миграции находятся в SkipMaster.Persistence.

```sh
docker compose exec database psql -U skipmaster -d skipmaster -c 'SELECT * FROM semester_sessions ORDER BY "StartedAtUtc" DESC LIMIT 5'
docker compose exec database psql -U skipmaster -d skipmaster -c 'SELECT * FROM teacher_rules WHERE "SessionId" = (SELECT "Id" FROM semester_sessions ORDER BY "StartedAtUtc" DESC LIMIT 1)'
```

Интеграционный тест использует собственную сессию и удаляет её после проверки. При отсутствии переменной тест пропускается.

```sh
SKIPMASTER_TEST_CONNECTION='Host=127.0.0.1;Port=5433;Database=skipmaster;Username=skipmaster;Password=skipmaster' dotnet test SkipMaster.Tests
```

## 5. HTTP

Если Docker не может скачать образ .NET, запустите `bash run-http.sh` из корня проекта. Скрипт использует PostgreSQL в Docker и локальный .NET 10 для семи HTTP-сервисов. Когда появится «HTTP services ready», во втором терминале выполните `dotnet run --project SkipMaster.StudentClient`. Ctrl+C в первом терминале остановит сервисы. Одновременно запускать эти же сервисы в Compose нельзя, они используют те же порты.

Для запуска всех сервисов в Docker выполните

```sh
docker compose up -d --build --wait
dotnet run --project SkipMaster.StudentClient
```

История слушает порт 5100. Шесть экземпляров TeacherService слушают 5101–5106 в порядке Subject. Клиент отправляет POST /api/teacher/ask с sessionId, day и attended. Правило определяется для пары «семестр, предмет» и не возвращается клиенту. Преподаватель ждёт успешного POST /api/history перед ответом.

Для просмотра результата запустите `dotnet run --project SkipMaster.StudentClient -- --show-id` и замените SESSION_ID на идентификатор из строки Session.

```sh
curl http://localhost:5100/api/history/SESSION_ID/1/Physics
docker compose down
```

## 6. RabbitMQ

```sh
docker compose -f docker-compose.yml -f docker-compose.queue.yml up -d --build --wait
dotnet run --project SkipMaster.StudentClient
docker compose -f docker-compose.yml -f docker-compose.queue.yml down
```

При наличии RabbitMq__Uri преподаватель ждёт подтверждения публикации в skipmaster.history. HistoryConsumer подтверждает получение после записи в PostgreSQL. Повтор того же результата не создаёт вторую строку.

В первый день вчерашние ответы равны false. Далее каждый преподаватель запрашивает GET /api/history/{sessionId}/{day}/complete за предыдущий день. История возвращает массив в порядке Subject, когда в базе есть все шесть предметов этого семестра за день. Если за 10 секунд набор не собрался, запрос завершается с HTTP 503 и клиент прекращает прогон. Для запуска студента в Docker вместо dotnet run используйте docker compose run --rm --build student-client с теми же параметрами -f, что при запуске сервисов.
