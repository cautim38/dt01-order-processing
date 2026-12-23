# Tuần 3 — NotificationService (SignalR), Web UI Realtime & Thí nghiệm lỗi

- **Sinh viên:** Nguyễn Thành Long (`DTC245200171`)

## Kết quả đạt được Tuần 3
1. Triển khai `NotificationService` (`OrderNotificationHub` tại `/hubs/orders` và `OrderStatusEventConsumer` đọc queue `notification.order-status`).
2. Xây dựng Web Dashboard realtime (`src/OrderService.Api/wwwroot/`) hiển thị bảng đơn hàng, timeline lịch sử trạng thái, nhật ký sự kiện SignalR và nút `Gửi lại` (`POST /api/orders/{id}/requeue`) cho đơn lỗi.
3. Hoàn thiện 4 kịch bản thí nghiệm lỗi & độ tin cậy:
   - `[fail]` -> Dead-Letter Queue (`order.processing.dlq`).
   - `[transient]` -> Tự động Retry (`Attempt 1 -> Attempt 2 -> Completed`).
   - Crash/Stop Worker -> Queue giữ message bền vững và tự phục hồi khi Worker chạy lại.
   - Idempotency -> Không xử lý trùng lặp đơn hàng đã hoàn tất/thất bại.
4. Viết bộ kiểm thử tự động `tests/OrderSystem.Tests` (xUnit + `WebApplicationFactory` + EF InMemory).
