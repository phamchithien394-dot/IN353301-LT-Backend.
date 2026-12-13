# Phần 1.1 — Redis bằng Docker và redis-cli

## Cách dựng Redis

Sử dụng `docker-compose.yml` có sẵn (PostgreSQL 18 + Redis 7):

```bash
cp .env.example .env
# Sửa POSTGRES_PASSWORD trong .env
docker compose up -d
```

Hoặc chạy riêng container Redis 7 bằng Docker:

```bash
docker run -d --name eduhub-redis -p 6379:6379 redis:7
```

Kết nối vào `redis-cli` bên trong container:

```bash
docker compose exec redis redis-cli
```

## Lệnh đã chạy và kết quả

> Lưu ý: Khi khởi động Docker trên máy cá nhân, bạn có thể chạy lại chuỗi lệnh dưới đây trong `docker compose exec redis redis-cli` để chụp ảnh màn hình vào `docs/images/redis-cli.png`.

| Lệnh | Kết quả | Ý nghĩa |
|---|---|---|
| `PING` | `PONG` | Kiểm tra kết nối tới Redis server thành công |
| `SET greeting "Hello EduHub"` | `OK` | Lưu chuỗi `"Hello EduHub"` vào key `greeting` |
| `GET greeting` | `"Hello EduHub"` | Đọc giá trị của key `greeting` |
| `EXPIRE greeting 30` | `(integer) 1` | Đặt thời gian sống (TTL) là 30 giây cho key `greeting` |
| `TTL greeting` (lần 1) | `(integer) 28` | Kiểm tra thời gian sống còn lại của key (giây) |
| `TTL greeting` (lần 2, sau vài giây) | `(integer) 23` | TTL giảm dần theo thời gian thực |
| `SET otp "123456" EX 5` | `OK` | Tạo key `otp` kèm thời hạn tự xoá sau 5 giây |
| `GET otp` (sau > 5 giây) | `(nil)` | Key đã hết hạn nên tự động bị xoá |
| `INCR visits` (lần 1) | `(integer) 1` | Khởi tạo key `visits = 0` rồi tăng thêm 1 nguyên tử (atomic) |
| `INCR visits` (lần 2) | `(integer) 2` | Tăng giá trị `visits` từ 1 lên 2 |
| `DEL greeting` | `(integer) 1` | Xoá key `greeting` khỏi Redis (trả 1 vì đã xoá 1 key) |
| `GET greeting` | `(nil)` | Key không còn tồn tại sau khi xoá |
| `TTL greeting` | `(integer) -2` | `-2` biểu thị key không tồn tại (`-1` là tồn tại không có TTL) |

## Key của API trong Redis

Cấu hình `AddStackExchangeRedisCache` dùng `InstanceName = "eduhub:"` và `CourseService.ListKey = "courses:list"`, nên key thực tế trong Redis là `eduhub:courses:list` với TTL là `60` giây.

1. Gọi `GET http://localhost:5003/api/v1/courses` lần 1 → header trả về `X-Cache: MISS` (đọc PostgreSQL rồi ghi cache).
2. Gọi `GET http://localhost:5003/api/v1/courses` lần 2 → header trả về `X-Cache: HIT` (đọc từ Redis).
3. Kiểm tra trong `redis-cli`:

```text
127.0.0.1:6379> SCAN 0 MATCH eduhub:*
1) "0"
2) 1) "eduhub:courses:list"

127.0.0.1:6379> TTL eduhub:courses:list
(integer) 54

127.0.0.1:6379> TYPE eduhub:courses:list
hash

127.0.0.1:6379> HGET eduhub:courses:list data
"[{\"Id\":1,\"Title\":\"Lập trình Web\",\"Capacity\":40,\"Registered\":3},...]"
```

*(Ghi chú: `IDistributedCache` của .NET lưu entry trong Redis dưới dạng `hash` gồm các field `absexp`, `sldexp`, `data`, nên dùng `HGET ... data` thay vì `GET`.)*

4. Sau một lệnh ghi thành công (`POST /api/v1/courses/4/registrations` hoặc `PATCH /api/v1/registrations/2`), `CourseService.InvalidateAsync` xoá key khỏi Redis:

```text
127.0.0.1:6379> EXISTS eduhub:courses:list
(integer) 0
```

Lần gọi `GET /api/v1/courses` tiếp theo sẽ trả `X-Cache: MISS` và nạp lại dữ liệu sĩ số mới nhất từ PostgreSQL.

Ảnh chụp (cần chụp từ máy của bạn khi chạy Docker và lưu vào thư mục tương ứng): `docs/images/redis-cli.png`, `docs/images/x-cache.png`.
