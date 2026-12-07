# Phần 2 — Web server

## 2.1 Reverse proxy

Kết quả gọi `GET /api/v1/whoami` qua Nginx (cổng 8080), so sánh với IP container Nginx và thử gửi header `X-Forwarded-For` giả mạo:

```text
$ docker compose exec -T nginx hostname -i
172.21.0.5

$ curl -s http://localhost:8080/api/v1/whoami
{"instance":"api1","remoteIp":"172.21.0.1","scheme":"http"}

$ curl -s -H "X-Forwarded-For: 203.0.113.7" http://localhost:8080/api/v1/whoami
{"instance":"api2","remoteIp":"172.21.0.1","scheme":"http"}
```

**Giải thích `remoteIp`:**

- IP của container `nginx` là `172.21.0.5`, nhưng `remoteIp` mà API nhìn thấy là `172.21.0.1` (gateway máy host gửi request tới Nginx), không phải IP của Nginx.
- Nếu **không** cấu hình `ForwardedHeaders` ở ASP.NET Core, kết nối TCP tới Kestrel xuất phát từ container Nginx nên `ctx.Connection.RemoteIpAddress` sẽ luôn là `172.21.0.5`.
- Khi Nginx đặt `proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;` và `proxy_set_header X-Forwarded-Proto $scheme;`, đồng thời API gọi `app.UseForwardedHeaders()` ở đầu pipeline (với `KnownIPNetworks.Clear()`, `KnownProxies.Clear()`, `ForwardLimit = 1`), ASP.NET Core đọc địa chỉ cuối cùng trong `X-Forwarded-For` — chính là IP thật của client.
- Nhờ giữ `ForwardLimit = 1`, khi client cố tình giả mạo header `X-Forwarded-For: 203.0.113.7`, Nginx nối thêm `172.21.0.1` vào cuối chuỗi và API chỉ tin mục cuối cùng do Nginx thêm vào, nên `remoteIp` vẫn là `172.21.0.1` (bỏ qua `203.0.113.7`).

## 2.2 Load balancing

Vòng lặp `curl` 6 lần liên tiếp kiểm tra header `X-Instance` đổi luân phiên giữa `api1` và `api2`:

```text
$ for i in 1 2 3 4 5 6; do
    curl -s -D - -o /dev/null http://localhost:8080/api/v1/courses/1/registrations | grep -i x-instance
  done
X-Instance: api1
X-Instance: api2
X-Instance: api1
X-Instance: api2
X-Instance: api1
X-Instance: api2
```

**Vì sao API phải stateless thì mới chia tải được?**

Vì mỗi request của cùng một người dùng có thể được Nginx (round robin) gửi sang một instance khác nhau (`api1` hoặc `api2`). Nếu API lưu trạng thái phiên làm việc (session, bộ đếm, dữ liệu tạm) trong bộ nhớ RAM của riêng từng process thì request thứ nhất vào `api1` và request thứ hai vào `api2` sẽ không thấy dữ liệu của nhau, gây lỗi hoặc sai lệch trạng thái. Khi API **stateless**, mọi trạng thái bền vững được đưa ra ngoài (PostgreSQL, Redis, hoặc token tự chứa thông tin như JWT) nên bất kỳ instance nào cũng xử lý được mọi request như nhau, giúp mở rộng ngang (scale out) và thay thế instance hỏng mà không gián đoạn dịch vụ.

## 2.3 File tĩnh và IIS

**IIS (Internet Information Services)** là web server tích hợp sẵn của Windows Server, hỗ trợ tốt các hệ thống doanh nghiệp dùng Windows như xác thực Windows Authentication (Active Directory / Kerberos), quản trị qua GUI/PowerShell và triển khai ứng dụng .NET cùng hạ tầng Windows sẵn có. Ta thường chọn IIS thay vì Nginx khi tổ chức chuẩn hoá hoàn toàn trên Windows Server, cần tích hợp sâu với Active Directory hoặc đã có đội vận hành quen thuộc với IIS; ngược lại, khi triển khai bằng container Linux/Docker và ưu tiên gọn nhẹ, đa nền tảng thì Nginx phù hợp hơn. Để chạy ASP.NET Core trên IIS, máy chủ cần cài **ASP.NET Core Hosting Bundle** — gói cài đặt gồm .NET Runtime và **ASP.NET Core Module (ANCM)**, là module native gắn vào pipeline của IIS để tiếp nhận HTTP request và quản lý vòng đời tiến trình ứng dụng ASP.NET Core. Trong mô hình **In-process** (mặc định), ANCM nạp trực tiếp ứng dụng ASP.NET Core vào bên trong chính worker process `w3wp.exe` của IIS nên không phải chuyển tiếp qua loopback, cho hiệu năng cao hơn; còn ở mô hình **Out-of-process**, IIS đóng vai trò reverse proxy chuyển request qua HTTP nội bộ tới Kestrel chạy ở tiến trình `dotnet.exe` riêng biệt (tương tự cách Nginx đứng trước Kestrel trong bài này).
