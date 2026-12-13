# Phần 2 — Bảo mật

## 2.1 CORS

API cấu hình policy `EduHubFrontend` trong `Program.cs` chỉ cho phép duy nhất origin `http://localhost:5173`, các phương thức `GET`, `POST`, `PATCH`, header `Content-Type`, và expose header `X-Cache`. Middleware `app.UseCors(CorsPolicy)` được đặt trước `app.UseRateLimiter()`.

### Preflight với Origin hợp lệ (`http://localhost:5173`)

```bash
curl -i -X OPTIONS http://localhost:5003/api/v1/courses \
  -H "Origin: http://localhost:5173" \
  -H "Access-Control-Request-Method: POST" \
  -H "Access-Control-Request-Headers: Content-Type"
```

Kết quả:

```http
HTTP/1.1 204 No Content
Access-Control-Allow-Headers: Content-Type
Access-Control-Allow-Methods: POST
Access-Control-Allow-Origin: http://localhost:5173
Vary: Origin
```

### Preflight với Origin lạ (`https://evil.example.com`)

```bash
curl -i -X OPTIONS http://localhost:5003/api/v1/courses \
  -H "Origin: https://evil.example.com" \
  -H "Access-Control-Request-Method: POST"
```

Kết quả:

```http
HTTP/1.1 204 No Content
```

**Giải thích:** Khi nhận request preflight `OPTIONS`, CORS middleware của ASP.NET Core kiểm tra header `Origin` so với danh sách `WithOrigins(...)`. Vì `https://evil.example.com` không nằm trong danh sách cho phép, server **không** gửi header `Access-Control-Allow-Origin` trong response. Khi đó trình duyệt sẽ tự động chặn ứng dụng web ở origin lạ gửi request thật hoặc đọc dữ liệu phản hồi theo cơ chế Same-Origin Policy.

## 2.2 Rate limiting

- **Cấu hình:** Fixed Window limiter với policy tên `"writes"`, giới hạn **5 request / 60 giây** (`PermitLimit = 5`, `Window = TimeSpan.FromSeconds(60)`, `QueueLimit = 0`), `RejectionStatusCode = 429`.
- **Phạm vi áp dụng:** Gắn `.RequireRateLimiting("writes")` cho các endpoint ghi dữ liệu:
  - `POST /api/v1/courses/{courseId}/registrations`
  - `PATCH /api/v1/registrations/{id}`
  - Endpoint đọc `GET /api/v1/courses` không bị giới hạn bởi policy này.
- **Phản hồi khi vượt ngưỡng (request thứ 6 trong cùng cửa sổ 60 giây):** trả về mã `429 Too Many Requests` với `Content-Type: application/problem+json` và header `Retry-After`.

```http
HTTP/1.1 429 Too Many Requests
Content-Type: application/problem+json
Retry-After: 58

{
  "type": "https://tools.ietf.org/html/rfc6585#section-4",
  "title": "Too Many Requests",
  "status": 429,
  "detail": "Rate limit exceeded for write endpoints (5 requests per 60 seconds). Please try again later."
}
```

## 2.3 Secret và HTTPS

- **Quản lý mật khẩu và connection string:**
  - Đã xoá `Password=postgres` khỏi `src/EduHub.MiniApi/appsettings.json`.
  - `docker-compose.yml` đọc `POSTGRES_PASSWORD` từ tệp `.env` (`${POSTGRES_PASSWORD:?Set POSTGRES_PASSWORD in .env}`), tệp `.env` nằm trong `.gitignore` và chỉ commit tệp mẫu `.env.example`.
  - Ở môi trường **Development**, lưu connection string có mật khẩu bằng `dotnet user-secrets` (ngoài thư mục Git):
    ```bash
    cd src/EduHub.MiniApi
    dotnet user-secrets init
    dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=eduhub_bt03;Username=postgres;Password=<mat-khau-trong-.env>"
    ```
  - Ở môi trường **Production**, cấu hình qua biến môi trường `ConnectionStrings__Default` (không lưu vào mã nguồn).
- **HTTPS Redirection và HSTS:**
  - `app.UseHsts()` và `app.UseHttpsRedirection()` chỉ bật **ngoài môi trường Development** (và bỏ qua môi trường `Testing` dùng cho `WebApplicationFactory` in-memory):
    ```csharp
    if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
    {
        app.UseHsts();
        app.UseHttpsRedirection();
    }
    ```

## Vì sao truy vấn tham số chống được SQL injection?

Truy vấn tham số (parameterized query, ví dụ `WHERE id = @id` và `SET status = @status` trong `NpgsqlEduHubRepository`) gửi phần khung câu lệnh SQL và các giá trị tham số tách biệt nhau tới PostgreSQL thay vì nối chuỗi trực tiếp. Hệ quản trị CSDL biên dịch và phân tích cú pháp câu lệnh SQL trước, sau đó mới gắn giá trị tham số vào các vị trí placeholder như dữ liệu thuần tuý (literal), không bao giờ diễn giải chúng thành từ khoá hay lệnh SQL. Chẳng hạn, nếu kẻ tấn công gửi một chuỗi độc hại như `status = "cancelled'; DROP TABLE registrations; --"`, PostgreSQL chỉ coi toàn bộ chuỗi đó là một giá trị văn bản thông thường (và bị `CHECK` constraint từ chối) thay vì thực thi lệnh `DROP TABLE`. Nhờ tách biệt hoàn toàn mã lệnh (code) và dữ liệu (data), truy vấn tham số ngăn chặn triệt để lỗi SQL injection.
