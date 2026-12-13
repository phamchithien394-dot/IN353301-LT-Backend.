# IN453301-bt02-<0024417997>

# EduHub mini — Bài tập 02

Bài làm cho Bài tập 02, môn **IN4533 — Lập trình Back End**.

## Cấu trúc dự án

```
sql/01-schema.sql   sql/02-seed.sql   sql/03-queries.sql   # Phần 1: CSDL PostgreSQL
docs/api.md         docs/requests.md                        # Phần 2 và 3.1: Thiết kế REST API & lệnh curl
src/                Minimal API (.NET 10 + Npgsql)          # Phần 3.2: Hiện thực API
docker-compose.yml  PostgreSQL 18 (Docker)
```

## Cách cài đặt PostgreSQL đã chọn

- **Docker Compose** (`postgres:18` trong `docker-compose.yml`, CSDL `eduhub_bt02`, cổng `5432`).
- Lưu ý: nếu máy đã có dịch vụ PostgreSQL chạy sẵn ở cổng `5432`, có thể đổi cổng ánh xạ trong `docker-compose.yml` (ví dụ `"5434:5432"`) và truyền biến môi trường `ConnectionStrings__Default="Host=localhost;Port=5434;Database=eduhub_bt02;Username=postgres;Password=postgres"` khi chạy API.

## Hướng dẫn chạy và kiểm thử

1. Khởi động PostgreSQL bằng Docker:
   ```bash
   docker compose up -d
   ```
2. Nạp schema, dữ liệu mẫu và chạy các truy vấn kiểm tra:
   ```bash
   docker compose exec -T postgres psql -U postgres -d eduhub_bt02 < sql/01-schema.sql
   docker compose exec -T postgres psql -U postgres -d eduhub_bt02 < sql/02-seed.sql
   docker compose exec -T postgres psql -U postgres -d eduhub_bt02 < sql/03-queries.sql
   ```
3. Chạy Minimal API (cần .NET SDK 10):
   ```bash
   cd src
   dotnet run
   ```
   API lắng nghe tại `http://localhost:5000`.
4. Kiểm thử các endpoint (`GET`, `POST`, `PATCH`) bằng các lệnh `curl` trong [`docs/requests.md`](docs/requests.md).

## Nộp bài

- Kho GitHub công khai `IN4533-BT02-<MSSV>` theo cấu trúc trong đề; bổ sung ảnh chụp màn hình kết quả chạy vào `docs/images/` trước khi nộp.
- Không đưa mật khẩu thật lên GitHub.
