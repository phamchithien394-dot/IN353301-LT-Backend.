# Phần 4 — Kiến trúc

## Sơ đồ lớp

EduHub mini hiện viết theo kiểu Minimal API "tất cả trong `Program.cs`". Nếu tách theo **kiến trúc 3 lớp**
(Presentation → Business Logic → Data Access), cộng với hạ tầng (Kafka, Docker, Nginx) ở bên ngoài:

```mermaid
flowchart TD
    client["Client (trình duyệt, curl)"] --> nginx["Nginx: reverse proxy, load balancer, file tĩnh"]
    nginx --> P

    subgraph API["EduHub.MiniApi (api1, api2)"]
        P["Presentation: endpoint, DTO, middleware, ProblemDetails"]
        B["Business Logic: luật đăng ký (đủ chỗ, không trùng, chuyển trạng thái)"]
        D["Data Access: NpgsqlDataSource, câu SQL có tham số"]
        M["Messaging: IRegistrationEventPublisher (Kafka producer)"]
        P --> B
        B --> D
        B --> M
    end

    D --> pg[("PostgreSQL")]
    M --> kafka[["Kafka topic registration-created"]]
    kafka --> worker["EduHub.EmailWorker (consumer, idempotent)"]
    worker --> pg
```

Mỗi đoạn code hiện có trong `src/Program.cs` thuộc lớp nào:

| Đoạn code trong `src/Program.cs` | Lớp |
|---|---|
| `WebApplication.CreateBuilder`, `AddNpgsqlDataSource`, `AddSingleton<IRegistrationEventPublisher, …>`, `Configure<ForwardedHeadersOptions>` | Composition root / cấu hình (nối các lớp với nhau) |
| `UseForwardedHeaders`, `UseExceptionHandler`, `UseStatusCodePages`, middleware `X-Instance` | Presentation (pipeline HTTP) |
| `MapGroup("/api/v1")`, `MapGet/MapPost/MapPatch`, đọc route/body, trả `Results.Ok / Created / ValidationProblem` | Presentation |
| Hàm `NotFound(...)`, `Conflict(...)` (tạo ProblemDetails 404/409) | Presentation |
| Record `CreateRegistrationRequest`, `UpdateStatusRequest`, `CreatedRegistrationDto`, `RegistrationDto` | Presentation (DTO / hợp đồng API) |
| Kiểm tra `memberId > 0`, `status` chỉ là `confirmed`/`cancelled` | Presentation (validate đầu vào) |
| Luật "khoá đã đủ chỗ" (đếm đăng ký chưa huỷ so với `capacity`), "đã huỷ thì không đổi được", "trùng đăng ký → 409" | Business Logic (luật nghiệp vụ, hiện đang trộn với SQL) |
| Gọi `publisher.PublishAsync(new RegistrationCreated(...))` sau khi lưu, lỗi Kafka chỉ ghi log | Business Logic (quyết định phát sự kiện) + Messaging (`Messaging/RegistrationEventPublisher.cs`) |
| `db.OpenConnectionAsync()`, `NpgsqlCommand` với `SELECT / INSERT … RETURNING / UPDATE`, `CourseExists`, `MemberExists`, `ExistsAsync` | Data Access |
| `KafkaRegistrationEventPublisher` (producer) | Infrastructure (adapter ra Kafka) |
| `worker/EmailWorker.cs` | Một service riêng: lớp Presentation của nó là consumer Kafka, Data Access là bảng `email_log` |

Nếu đi theo **Clean Architecture**, phần luật nghiệp vụ sẽ chuyển vào `Domain` (entity `Course`, `Registration`),
use case `RegisterForCourse` nằm ở `Application` và chỉ phụ thuộc vào interface (`IRegistrationRepository`,
`IRegistrationEventPublisher`); Npgsql và Kafka là `Infrastructure`; endpoint là `Presentation`.
Chiều phụ thuộc luôn hướng vào trong (Domain không biết gì về PostgreSQL hay Kafka).

## Command và Query

| Endpoint | Command hay Query | Tên |
|---|---|---|
| `GET /api/v1/courses/{courseId}/registrations` | Query (chỉ đọc, không đổi trạng thái hệ thống) | `GetCourseRegistrationsQuery` |
| `POST /api/v1/courses/{courseId}/registrations` | Command (tạo đăng ký mới, phát sự kiện `RegistrationCreated`) | `RegisterForCourseCommand` |
| `PATCH /api/v1/registrations/{id}` | Command (đổi trạng thái đăng ký) | `ChangeRegistrationStatusCommand` |

## Aggregate

**Aggregate `Course`** (khoá học):

- **Aggregate Root:** `Course` (`id`, `title`, `capacity`). Mọi thay đổi đăng ký của một khoá đều đi qua
  `Course`, ví dụ `course.Register(memberId)`, `course.Confirm(registrationId)`, `course.Cancel(registrationId)`.
- **Entity con:** `Registration` (`id`, `memberId`, `status`) — chỉ có ý nghĩa bên trong một khoá học,
  không được sửa trực tiếp từ bên ngoài mà không qua `Course`.
- **Aggregate khác chỉ tham chiếu bằng Id:** `Member` là một aggregate riêng; `Registration` chỉ giữ
  `MemberId` (không giữ cả object `Member`). Email của học viên được lấy khi cần (ví dụ để đưa vào sự kiện).

**Luật nhất quán (invariant) mà `Course` giữ:**

1. **Không vượt sức chứa:** số đăng ký chưa huỷ (`pending` + `confirmed`) ≤ `capacity`; đăng ký thêm khi
   đã đủ thì bị từ chối (`409 Course is full`).
2. **Không đăng ký trùng:** mỗi học viên chỉ có tối đa một đăng ký trong một khoá (`UNIQUE (member_id, course_id)`,
   `409 Duplicate registration`).
3. **Vòng đời trạng thái hợp lệ:** đăng ký mới luôn là `pending`; chỉ chuyển sang `confirmed` hoặc `cancelled`;
   đã `cancelled` thì không đổi được nữa (`409 Registration already cancelled`).

Sau khi aggregate lưu thành công (một transaction), nó phát **Domain Event** `RegistrationCreated`; các phần
khác (dịch vụ email) phản ứng **bất đồng bộ** qua Kafka, nên chúng chỉ nhất quán *sau cùng* (eventual consistency)
chứ không nằm trong ranh giới nhất quán của aggregate.
