# Lệnh kiểm thử API (curl)

Các lệnh kiểm thử cho 4 chức năng trong [docs/api.md](api.md) (chạy sau khi đã nạp `sql/01-schema.sql`, `sql/02-seed.sql` và khởi động API tại `http://localhost:5000`):

```bash
# 1. Xem danh sách đăng ký của khoá học 2
curl -i http://localhost:5000/api/v1/courses/2/registrations   # 200 OK

# 2. Tạo đăng ký mới (thành viên 5 đăng ký khoá học 2)
curl -i -X POST http://localhost:5000/api/v1/courses/2/registrations \
  -H "Content-Type: application/json" \
  -d '{"memberId": 5}'                                         # 201 Created (+ Location)

# 2b. Kiểm thử trùng đăng ký (gửi lại cùng thành viên 5 và khoá học 2)
curl -i -X POST http://localhost:5000/api/v1/courses/2/registrations \
  -H "Content-Type: application/json" \
  -d '{"memberId": 5}'                                         # 409 Conflict (Problem Details)

# 3. Xác nhận đăng ký vừa tạo (id = 7)
curl -i -X PATCH http://localhost:5000/api/v1/registrations/7 \
  -H "Content-Type: application/json" \
  -d '{"status": "confirmed"}'                                 # 200 OK

# 4. Huỷ đăng ký (id = 7)
curl -i -X PATCH http://localhost:5000/api/v1/registrations/7 \
  -H "Content-Type: application/json" \
  -d '{"status": "cancelled"}'                                 # 200 OK

# (Bổ sung) Xem khoá học không tồn tại
curl -i http://localhost:5000/api/v1/courses/999/registrations # 404 Not Found (Problem Details)
```
