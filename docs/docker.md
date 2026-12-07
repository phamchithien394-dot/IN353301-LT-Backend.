# Phần 1 — Docker

## Lệnh đã dùng

| Việc | Lệnh |
|---|---|
| Build image API | `docker build -t eduhub-api .` (hoặc `docker compose build api1`) |
| Dựng và chạy cả hệ thống | `docker compose up -d --build` |
| Xem log một service | `docker compose logs -f api1` (hoặc `worker`, `nginx`, `kafka`, `postgres`) |
| Dừng, giữ dữ liệu | `docker compose down` |
| Dừng, xoá cả volume | `docker compose down -v` |

## Chứng minh dữ liệu còn sau `down` / `up`

Tạo một đăng ký mới (học viên 5 vào khoá 4) → `docker compose down` → `docker compose up -d` → đọc lại vẫn thấy bản ghi vừa tạo:

```text
$ curl -s -i -X POST http://localhost:8080/api/v1/courses/4/registrations \
    -H "Content-Type: application/json" -d '{"memberId":5}'
HTTP/1.1 201 Created
Server: nginx/1.29.8
Content-Type: application/json; charset=utf-8
Location: /api/v1/registrations/8
X-Instance: api1

{"id":8,"memberId":5,"courseId":4,"status":"pending"}

$ docker compose down
$ docker compose up -d

$ curl -s http://localhost:8080/api/v1/courses/4/registrations
[{"id":8,"memberId":5,"memberName":"Huỳnh Quốc Bảo","courseId":4,"status":"pending"}]
```

**Giải thích ngắn vì sao dữ liệu còn, và khi nào thì mất:**

- **Vì sao dữ liệu còn:** Trong `compose.yaml`, thư mục dữ liệu của PostgreSQL 18 (`/var/lib/postgresql`) được gắn vào **named volume** `pgdata`. Named volume do Docker quản lý độc lập với vòng đời của container, nên khi chạy `docker compose down` (xoá container và mạng) rồi `docker compose up -d` (tạo container mới), container `postgres` mới lại gắn vào đúng volume `pgdata` cũ và giữ nguyên toàn bộ dữ liệu đã ghi.
- **Khi nào thì mất:** Dữ liệu chỉ bị xoá khi ta xoá tường minh volume đó — bằng `docker compose down -v` hoặc `docker volume rm eduhub-bt04_pgdata`. Khi volume trống trở lại, lần `up` kế tiếp PostgreSQL mới chạy lại các file trong `./sql` (`/docker-entrypoint-initdb.d`) để tạo bảng và nạp dữ liệu mẫu ban đầu.
