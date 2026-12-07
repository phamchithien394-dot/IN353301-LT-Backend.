# IN4533-BT04-<0024417997>

# EduHub mini — Bài tập 04 (starter)

Khung bài làm cho [Bài tập 04](../../../02_Bai-tap/bai-tap-04-docker-nginx-kafka.html), môn **IN4533 — Lập trình Back End**. API của Bài tập 02 đã chạy được với PostgreSQL; em đóng gói nó bằng Docker, đặt sau Nginx và thêm Kafka. Hoàn thiện các chỗ có ghi chú `TODO(bt04-…)`.

```
src/                API (đã chạy được) + Messaging/ (producer: khung)      # Phần 2.1, 2.2, 3.2
worker/             EduHub.EmailWorker (consumer: khung) + Dockerfile       # Phần 3.3
sql/                01-schema, 02-seed (như BT02), 03-email-log (tuỳ chọn)
nginx/eduhub.conf   cấu hình Nginx (khung)                                  # Phần 2
public/index.html   trang tĩnh (có sẵn)                                     # Phần 2.3
docs/               docker.md, webserver.md, architecture.md (mẫu)          # Phần 1.3, 2, 4
Dockerfile          image API (khung)                                       # Phần 1.1
compose.yaml        mới có postgres (khung)                                 # Phần 1.2, 2, 3.1
scripts/smoke.sh    tự kiểm tra khi làm xong
```

Tìm việc cần làm: `grep -rn "TODO(bt04" .` (hoặc Ctrl+Shift+F trong VS Code).

## Bắt đầu

1. Cài Docker (Docker Desktop, hoặc OrbStack trên macOS). Kiểm tra: `docker compose version`.
2. `cp .env.example .env` rồi đổi `DB_PASSWORD`. Tệp `.env` đã nằm trong `.gitignore`.
3. Làm theo thứ tự Phần 1 → 2 → 3; mỗi bước chạy lại `docker compose up -d --build` và xem `docker compose ps`, `docker compose logs <service>`.
4. Khi xong: `scripts/smoke.sh` phải in toàn `PASS`.

Hai project hiện biên dịch được (`dotnet build` trong `src/` và `worker/`). Muốn chạy API ngoài Docker: `cd src && dotnet run` (cổng 5000, đọc `appsettings.Development.json`, cần PostgreSQL ở `localhost:5432` với CSDL `eduhub` đã nạp `sql/`).

## Lỗi hay gặp

| Hiện tượng | Nguyên nhân thường gặp |
|---|---|
| API trong container báo không kết nối được `localhost:5432` | trong container phải dùng `Host=postgres` (tên service) |
| Sửa tệp trong `sql/` mà CSDL không đổi | các tệp chỉ chạy khi volume trống: `docker compose down -v` |
| Nginx trả `502 Bad Gateway` | API chưa chạy, sai tên/cổng trong `proxy_pass`, hoặc API không nghe cổng 8080 |
| `curl localhost:8080` ra trang "Welcome to nginx!" | `eduhub.conf` chưa thay `/etc/nginx/conf.d/default.conf` |
| Worker không nhận tin | chưa tạo topic, sai `BootstrapServers` (trong mạng Docker là `kafka:9092`) |

## Nộp bài

Kho GitHub công khai `IN4533-BT04-<MSSV>` theo cấu trúc trong đề. Không đưa `.env` hay mật khẩu thật lên GitHub.
