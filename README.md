# IN453301-Ch03B-<0024417997>

# EduHub.Api — Ch03B (starter)

Khung bài làm chương 3 phần B môn **IN4533 — Lập trình Back End**. Nền là `EduHub.Api` đã hoàn chỉnh của Ch03A (CRUD khoá học, thành viên, đăng ký, LINQ không N+1); em thêm **cache**, **API Client có resilience**, **xác thực và phân quyền**. Đề bài: `../de-bai.html`. Viết code theo các ghi chú `// TODO(ch3b-Tk)`.

Tìm mọi việc cần làm: `grep -rn "TODO(ch3b-" .` (hoặc Ctrl+Shift+F trong VS Code).

## Yêu cầu

- .NET SDK 10.
- PostgreSQL 14 trở lên và Redis 7. Chưa có thì chạy `docker compose up -d` (PostgreSQL cổng 5433, CSDL `eduhub_ch03b`; Redis cổng 6379).

## Starter đã có gì

Toàn bộ code Ch03A; `.csproj` với đủ gói NuGet; `appsettings*.json` (khoá `Redis`, `Jwt`, `Cors`, `Weather`, `Seed:Admin`); `ApplicationUser`, `AppDbContext` kế thừa `IdentityDbContext` và **hai migration có sẵn** (`InitialCreate`, `AddIdentity`); `IdentitySeeder`; `AuthDtos`; `ICourseCache` và khung `CourseCache`; API thời tiết giả `FakeWeather/`; bộ đếm SQL `Diagnostics/`; `AuthPolicies`, `CachePolicies`; `scripts/smoke.sh`; `docker-compose.yml`. `dotnet build` xanh ngay từ đầu và `dotnet run` chạy được (chưa có cache, chưa có xác thực).

## Làm theo thứ tự

| Mã | Việc | Tệp chính |
|---|---|---|
| ch3b-T1 | `IMemoryCache` cache-aside cho chi tiết khoá học, TTL, xoá khi ghi | `Services/CourseCache.cs` |
| ch3b-T2 | Redis (`IDistributedCache`) cho danh sách khoá học, khoá phiên bản | `Program.cs`, `Services/CourseCache.cs` |
| ch3b-T3 | Output Caching + `[ResponseCache]` cho `GET /api/courses/catalog`, xoá theo tag | `Program.cs`, `Controllers/CoursesController.cs` |
| ch3b-T4 | Typed `HttpClient` + `AddStandardResilienceHandler`; 502/503/504 | `Weather/WeatherClient.cs`, `Controllers/WeatherController.cs`, `Program.cs` |
| ch3b-T5 | Identity + JWT: đăng ký, đăng nhập, `me`, kiểm tra token | `Program.cs`, `Services/TokenService.cs`, `Controllers/AuthController.cs` |
| ch3b-T6 | Role, Claim, Policy, `[Authorize]`, CORS cho `http://localhost:5173` | `Program.cs`, `Controllers/*` |

T1–T4 làm theo thứ tự nào cũng được; T6 cần T5. Xong mỗi nhiệm vụ thì commit một lần.

## Chạy

```bash
docker compose up -d
dotnet run                # http://localhost:5081 ; Scalar: /scalar/v1
```

Ở Development, `Program.cs` tự áp dụng migration và nạp dữ liệu mẫu. Tài khoản Admin mẫu (`admin@eduhub.local` / `Admin@12345`) chỉ được tạo sau khi em bật `IdentitySeeder` ở T5. Dùng CSDL hoặc Redis khác: `export ConnectionStrings__Default="..."`, `export Redis__ConnectionString=localhost:6380`. Không commit khoá hoặc mật khẩu thật; khoá ký JWT trong `appsettings.Development.json` chỉ dành cho máy học tập.

## Tự kiểm tra

API chạy ở Development, cửa sổ khác:

```bash
scripts/smoke.sh          # in PASS/FAIL theo mã nhiệm vụ (68 kiểm tra, khoảng 20 giây); không sửa tệp này
```

Lúc mới tải starter nhiều kiểm tra `FAIL` là bình thường. Các kiểm tra "xoá cache" chỉ tính khi mục đó thực sự đã vào cache. Xem số câu SQL trong cửa sổ `dotnet run`: lần đọc thứ hai của cùng một khoá học không được có câu `SELECT` nào.

## Nộp bài

Kho GitHub công khai `IN4533-Ch03B-<MSSV>`, đủ thư mục `Migrations/`, không có `bin/`, `obj/`, không có chuỗi kết nối, mật khẩu hay khoá ký JWT thật.
