# Thiết kế REST API — registrations

| Chức năng | Method | URI | Mã thành công | Mã lỗi có thể gặp |
|---|---|---|---|---|
| Xem danh sách đăng ký của một khoá học | `GET` | `/api/v1/courses/{courseId}/registrations` | `200 OK` | `400 Bad Request`, `404 Not Found` |
| Tạo đăng ký | `POST` | `/api/v1/courses/{courseId}/registrations` | `201 Created` (kèm header `Location`) | `400 Bad Request`, `404 Not Found`, `409 Conflict` |
| Xác nhận đăng ký | `PATCH` | `/api/v1/registrations/{id}` (body `{"status": "confirmed"}`) | `200 OK` | `400 Bad Request`, `404 Not Found`, `409 Conflict` |
| Huỷ đăng ký | `PATCH` | `/api/v1/registrations/{id}` (body `{"status": "cancelled"}`) | `200 OK` | `400 Bad Request`, `404 Not Found`, `409 Conflict` |

> **Ghi chú thiết kế:**
> - Toàn bộ URI sử dụng danh từ số nhiều (`courses`, `registrations`), không chứa động từ (`confirm`, `cancel`, `create`, ...).
> - Thao tác xác nhận và huỷ đăng ký đều là cập nhật một phần thuộc tính `status` của tài nguyên đăng ký (`pending` → `confirmed` hoặc `cancelled`), nên dùng `PATCH /api/v1/registrations/{id}` để giữ lại bản ghi theo đúng ràng buộc 3 trạng thái trong CSDL.

## JSON mẫu cho chức năng tạo đăng ký

### Request

```http
POST /api/v1/courses/2/registrations HTTP/1.1
Host: localhost:5000
Content-Type: application/json

{
  "memberId": 5
}
```

### Response thành công (`201 Created`)

```http
HTTP/1.1 201 Created
Location: /api/v1/registrations/7
Content-Type: application/json; charset=utf-8

{
  "id": 7,
  "memberId": 5,
  "courseId": 2,
  "status": "pending"
}
```

### Response lỗi trùng đăng ký (`409 Conflict`, Problem Details — RFC 9457)

```http
HTTP/1.1 409 Conflict
Content-Type: application/problem+json; charset=utf-8

{
  "type": "https://httpstatuses.io/409",
  "title": "Đăng ký đã tồn tại",
  "status": 409,
  "detail": "Thành viên 5 đã đăng ký khoá học 2 trước đó.",
  "instance": "/api/v1/courses/2/registrations"
}
```
