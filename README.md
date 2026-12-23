# Đề tài 01: Hệ thống xử lý đơn hàng và thông báo trạng thái phân tán

- **Sinh viên thực hiện:** Nguyễn Thành Long — MSSV: `DTC245200171` — Lớp: `CNTT K23C`
- **Giảng viên hướng dẫn:** TS. Dương Thu Mây
- **Công nghệ:** `.NET 10`, ASP.NET Core Minimal API, EF Core + PostgreSQL, RabbitMQ (`RabbitMQ.Client` v7), SignalR, Docker Compose, xUnit.

---

## 1. Kiến trúc hệ thống

```text
Web Dashboard (wwwroot) ---> OrderService.Api (:5101) ---> RabbitMQ [order.commands -> order.processing]
         ^                             |                                       |
         |                             v                                       v
         |                        PostgreSQL <------------------------ OrderService.Worker
         |                                                             (Retry / Idempotency / DLQ)
         |                                                                     |
         +--- SignalR (/hubs/orders) <--- NotificationService (:5104) <--- [order.events -> notification.order-status]
```

### Cấu trúc Solution (`HeThongXuLyDonHang.slnx`)
- `src/BuildingBlocks/OrderSystem.Contracts`: `OrderStatus`, `MessagingTopology`, DTOs (`CreateOrderRequest`, `OrderResponse`), message & event (`ProcessOrderMessage`, `OrderStatusChangedEvent`).
- `src/BuildingBlocks/OrderSystem.Infrastructure`: `Order`, `OrderItem`, `OrderStatusHistory`, `OrderDbContext`, `RabbitMqConnectionManager`, `RabbitMqTopologySetup` (tự động khai báo exchange/queue/DLQ), `RabbitMqOrderMessagePublisher`.
- `src/OrderService.Api`: REST API (`POST /api/orders`, `GET /api/orders`, `GET /api/orders/{id}`, `POST /api/orders/{id}/requeue`, `GET /api/config`, `GET /health`) và Web UI realtime tại `wwwroot/`.
- `src/OrderService.Worker`: Background Worker tiêu thụ `order.processing` với `PrefetchCount = 1`, manual `Ack/Nack`, kiểm tra **Idempotency**, cơ chế **Retry** lỗi tạm thời (`[transient]`), và chuyển **Dead-Letter Queue** (`order.processing.dlq`) khi lỗi nghiệp vụ (`fail`).
- `src/NotificationService`: Lắng nghe sự kiện từ `notification.order-status` và đẩy thông báo realtime tới client qua SignalR Hub `/hubs/orders`.
- `tests/OrderSystem.Tests`: Bộ kiểm thử tự động (xUnit) cho Worker Processor, Idempotency, Retry/DLQ và REST API Integration Tests.

---

## 2. Hướng dẫn chạy hệ thống (Giai đoạn hiện tại: Tuần 1–3)

### Bước 1: Khởi động hạ tầng PostgreSQL & RabbitMQ bằng Docker
```powershell
Copy-Item .env.example .env
docker compose up -d
```
- RabbitMQ Management UI: http://localhost:15672 (user/pass: `guest` / `guest`).
- PostgreSQL: `localhost:5432`, database `order_system`.

### Bước 2: Áp dụng EF Core migration (tùy chọn — API cũng tự migrate khi khởi động)
```powershell
dotnet tool restore
dotnet ef database update --project src/BuildingBlocks/OrderSystem.Infrastructure --startup-project src/OrderService.Api
```

### Bước 3: Chạy 3 service local ở 3 cửa sổ terminal
```powershell
# Terminal 1 - NotificationService (cổng 5104)
dotnet run --project src/NotificationService/NotificationService.csproj

# Terminal 2 - OrderService.Worker
dotnet run --project src/OrderService.Worker/OrderService.Worker.csproj

# Terminal 3 - OrderService.Api + Web UI (cổng 5101)
dotnet run --project src/OrderService.Api/OrderService.Api.csproj
```
Mở trình duyệt tại: http://localhost:5101

### Bước 4: Chạy kiểm thử tự động (không cần Docker)
```powershell
dotnet test
```

---

## 3. Kịch bản Thí nghiệm lỗi (Fault Experiments)

1. **Thí nghiệm 1 — Lỗi nghiệp vụ & Dead-Letter Queue (`[fail]`):**
   - Tạo đơn có tên khách hàng chứa `fail` (ví dụ `Khách Test [fail]`).
   - Worker chuyển đơn sang `Failed`, lưu `FailureReason`, phát sự kiện realtime về UI và gọi `BasicNack(requeue: false)` để đẩy message sang `order.processing.dlq`.
   - Kiểm tra message nằm trong `order.processing.dlq` trên RabbitMQ UI, sau đó thử nút **Gửi lại (`POST /api/orders/{id}/requeue`)**.
2. **Thí nghiệm 2 — Lỗi tạm thời & Tự động Retry (`[transient]`):**
   - Tạo đơn có tên khách hàng chứa `[transient]`.
   - Lần thử `#1` gặp lỗi giả lập, Worker tăng `RetryCount`, phát sự kiện về UI và đẩy lại message với `Attempt = 2`; lần thử `#2` xử lý thành công (`Completed`).
3. **Thí nghiệm 3 — Worker dừng đột ngột (Crash Recovery):**
   - Tắt `OrderService.Worker`, gửi 3 đơn hàng mới qua Web UI -> API vẫn trả `201 Created`, đơn ở trạng thái `Pending`, message nằm bền vững (`durable`) trong `order.processing`.
   - Bật lại `OrderService.Worker` -> toàn bộ đơn tồn đọng tự động được xử lý tuần tự và cập nhật realtime qua SignalR.
4. **Thí nghiệm 4 — Thông điệp trùng lặp (Idempotency):**
   - Nếu message của đơn đã `Completed`/`Failed` bị gửi lại, `OrderProcessor` kiểm tra trạng thái hiện tại và trả về `SkippedIdempotent`, không xử lý lặp lại.

---

## 4. Nhật ký tiến độ theo tuần
- **Tuần 1:** [docs/Tuan1_ThietKe.md](docs/Tuan1_ThietKe.md) — Phân tích bài toán, thiết kế kiến trúc phân tán, mô hình dữ liệu và topology RabbitMQ.
- **Tuần 2:** [docs/Tuan2_Backend_Worker.md](docs/Tuan2_Backend_Worker.md) — Dựng solution `.NET 10`, PostgreSQL + EF Core, REST API và RabbitMQ Worker xử lý bất đồng bộ.
- **Tuần 3:** [docs/Tuan3_Realtime_ThuNghiemLoi.md](docs/Tuan3_Realtime_ThuNghiemLoi.md) — Bổ sung `NotificationService` (SignalR), Web Dashboard realtime, cơ chế Retry/DLQ/Idempotency và bộ test tự động `xUnit`.
