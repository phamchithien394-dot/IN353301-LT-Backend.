# EduHub.Api — Ch03C (`IN453301-Ch03c-<0024417997>`)

Khung bài làm chương 3 phần C môn **IN4533 — Lập trình Back End**. Em nhận EduHub.Api đã chạy được (Ch03A) và bổ sung **log**, **test**, **deploy**. Đề bài: `../de-bai.html`. Làm theo các ghi chú `// TODO(ch3c-Tk)`.

Tìm mọi việc cần làm: `grep -rn "TODO(ch3c-" .` (hoặc Ctrl+Shift+F trong VS Code).

## Yêu cầu

- .NET SDK 10; Docker; Node.js (để chạy Newman bằng `npx`); PostgreSQL 14 trở lên (Docker là đủ).

## Starter đã có gì

Toàn bộ mã Ch03A và `Migrations/`; hai dự án `.csproj` với đủ gói NuGet; `appsettings*.json`; các lớp hỗ trợ test trong `tests/EduHub.Api.Tests/Support/`; các test có sẵn cho T1, T2, T5 (đỏ cho tới khi em làm xong); `scripts/smoke.sh`; `postman/` (environment và request 01); `.env.example`; `docker-compose.yml` (chỉ PostgreSQL). `dotnet build` xanh ngay từ đầu; `dotnet test` đỏ ở đúng các phần em chưa làm.

## Làm theo thứ tự

| Mã | Việc | Tệp chính |
|---|---|---|
| ch3c-T1 | Serilog: Console + File JSON, enricher, request logging | `src/EduHub.Api/Program.cs` |
| ch3c-T2 | Middleware correlation id; `ILogger<T>` trong service, không log dữ liệu nhạy cảm | `Middleware/CorrelationIdMiddleware.cs`, `Program.cs`, `Services/` |
| ch3c-T3 | Unit test xUnit + Moq | `tests/EduHub.Api.Tests/Unit/` |
| ch3c-T4 | Integration test (`WebApplicationFactory`) và Postman collection chạy bằng Newman | `tests/EduHub.Api.Tests/Integration/`, `postman/` |
| ch3c-T5 | `/health` và Dockerfile multi-stage | `Program.cs`, `Dockerfile`, `.dockerignore` |
| ch3c-T6 | `docker-compose.yml` (api + postgres) và GitHub Actions | `docker-compose.yml`, `.github/workflows/ci.yml` |

Xong mỗi nhiệm vụ thì commit một lần.

## Chạy

```bash
docker compose up -d postgres            # PostgreSQL cho dotnet run (cổng máy 5433)
export ConnectionStrings__Default="Host=localhost;Port=5433;Database=eduhub_ch03c;Username=eduhub;Password=<DB_PASSWORD trong .env>"
dotnet run --project src/EduHub.Api      # http://localhost:5082 ; Scalar: /scalar/v1
```

(Trước khi chạy `docker compose` hãy `cp .env.example .env` và đặt `DB_PASSWORD`.) Ở Development, ứng dụng tự áp dụng migration và nạp dữ liệu mẫu. Không commit mật khẩu thật.

## Tự kiểm tra

```bash
dotnet test                                   # càng nhiều test xanh càng tốt; không còn Assert.Fail("TODO ...")
scripts/smoke.sh                              # API đang chạy (Development, CSDL trống); không sửa tệp này
npx -y newman run postman/eduhub.postman_collection.json -e postman/eduhub.postman_environment.json
docker build -t eduhub-api:ch03c .
DB_PASSWORD=... docker compose up -d --build --wait && curl localhost:5082/health
```

Chạy `scripts/smoke.sh` với container: `SKIP_LOGFILE=1 scripts/smoke.sh`. Thử xong thì `docker compose down`.

## Nộp bài

Kho GitHub công khai `IN453301-Ch03c-<0024417997>`: không có `bin/`, `obj/`, `logs/`, `.env`; không có mật khẩu thật; có `Migrations/`, `postman/`, `.github/workflows/ci.yml`. Đừng sửa `Support/`, các test có sẵn của T1/T2/T5, `scripts/smoke.sh` và `Data/DbSeeder.cs`.
