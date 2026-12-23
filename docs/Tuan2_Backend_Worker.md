# Tuần 2 — OrderService.Api & OrderService.Worker bất đồng bộ

- **Sinh viên:** Nguyễn Thành Long (`DTC245200171`)

## Kết quả đạt được Tuần 2
1. Hoàn thiện `OrderSystem.Contracts` và `OrderSystem.Infrastructure` (`OrderDbContext`, `RabbitMqConnectionManager`, `RabbitMqTopologySetup`, `RabbitMqOrderMessagePublisher`).
2. Triển khai `OrderService.Api`:
   - `POST /api/orders`: kiểm tra hợp lệ dữ liệu, lưu `Order` + `OrderItem` + `OrderStatusHistory` vào PostgreSQL, publish `ProcessOrderMessage`.
   - `GET /api/orders` và `GET /api/orders/{id}`: truy vấn danh sách và lịch sử trạng thái đơn hàng.
3. Triển khai `OrderService.Worker`:
   - Sử dụng `BasicQos(prefetchCount: 1)` và manual `BasicAck`/`BasicNack`.
   - Cập nhật trạng thái trong PostgreSQL và phát sự kiện `OrderStatusChangedEvent` ra exchange `order.events`.
4. Bổ sung file `requests.http` để kiểm thử các endpoint HTTP.
