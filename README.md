# IN453301-baitapbt03-<0024417997>

# EduHub mini — Bài tập 03 (starter)

Khung bài làm cho [Bài tập 03](../../../02_Bai-tap/bai-tap-03-cache-baomat-test.html), môn **IN4533 — Lập trình Back End**. Đây là API của BT02 (cùng schema, cùng dữ liệu mẫu) đã được tách sau interface `IEduHubRepository` để dễ kiểm thử. Em hoàn thiện các chỗ có ghi chú `TODO(bt03-…)`.

```
sql/01-schema.sql   sql/02-seed.sql            # giống BT02 (CSDL eduhub_bt03)
src/EduHub.MiniApi/
  Program.cs                                   # Phần 1.2–1.3, Phần 2: cấu hình và endpoint
  Data/                                        # repository PostgreSQL (đã viết sẵn)
  Caching/CourseService.cs                     # Phần 1.2–1.3: cache-aside
  Rules/RegistrationRules.cs                   # quy tắc nghiệp vụ (đã viết sẵn, Phần 3.1 viết test cho nó)
tests/EduHub.MiniApi.Tests/                    # Phần 3: xUnit + Moq + WebApplicationFactory
  Support/FakeEduHubRepository.cs              # CSDL giả trong bộ nhớ (đã viết sẵn)
docs/redis.md   docs/security.md               # Phần 1.1 và Phần 2
docker-compose.yml                             # PostgreSQL 18 + Redis 7
```

Tìm việc cần làm: `grep -rn "TODO(bt03" .` (hoặc Ctrl+Shift+F trong VS Code).

## Bắt đầu

Cần .NET SDK 10 và Docker.

1. `docker compose up -d`: chạy PostgreSQL (cổng 5432) và Redis (cổng 6379); lần đầu PostgreSQL tự chạy hai tệp SQL. Nếu máy đã có PostgreSQL ở 5432, đổi cổng bên trái trong `ports` (ví dụ `"5433:5432"`) và sửa `Port=` trong connection string.
2. `cd src/EduHub.MiniApi && dotnet run`: API ở `http://localhost:5003`.
3. `dotnet test` ở thư mục gốc: biên dịch được; hai test giữ chỗ `TODO_…` đang đỏ cho tới khi em viết test thật.

Khung chạy được ngay: `POST` và `PATCH` hoạt động như BT02; `GET /api/v1/courses` trả `501 Not Implemented` cho tới khi em làm xong `TODO(bt03-1.2)`. Cache đang tạm dùng bộ nhớ trong (`AddDistributedMemoryCache`); em đổi sang Redis ở mục 1.2.

Muốn dữ liệu sạch lại từ đầu: `docker compose down -v && docker compose up -d`.

## Nộp bài

Kho GitHub công khai `IN4533-BT03-<MSSV>` theo cấu trúc trong đề; ảnh chụp màn hình để trong `docs/images/`. Trước khi push, kiểm tra `git log -p` không còn mật khẩu thật nào.
