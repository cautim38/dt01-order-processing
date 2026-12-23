# Tuần 1 — Thiết kế kiến trúc & Hạ tầng cơ sở

- **Sinh viên:** Nguyễn Thành Long (`DTC245200171`)
- **Đề tài:** 01 — Hệ thống xử lý đơn hàng và thông báo trạng thái phân tán

## Mục tiêu Tuần 1
1. Xác định ranh giới dịch vụ:
   - `OrderService.Api`: tiếp nhận đơn hàng (`POST /api/orders`), lưu trạng thái khởi tạo `Pending`, phát lệnh xử lý bất đồng bộ.
   - `OrderService.Worker`: xử lý đơn hàng ở nền (`Pending -> Processing -> Completed / Failed`).
   - `NotificationService`: nhận sự kiện thay đổi trạng thái và phát realtime qua SignalR.
2. Thiết kế topology RabbitMQ (`MessagingTopology`):
   - Command: Exchange `order.commands` (`direct`) -> Queue `order.processing` (có cấu hình `x-dead-letter-exchange: order.dlx`).
   - Dead-Letter: Exchange `order.dlx` (`direct`) -> Queue `order.processing.dlq`.
   - Event: Exchange `order.events` (`fanout`) -> Queue `notification.order-status`.
3. Thiết kế cơ sở dữ liệu PostgreSQL:
   - Bảng `orders`, `order_items`, `order_status_histories`.
4. Cấu hình `docker-compose.yml` cho PostgreSQL 16 và RabbitMQ 3.13 Management.
