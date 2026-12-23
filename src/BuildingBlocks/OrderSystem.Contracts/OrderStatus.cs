using System.Text.Json.Serialization;

namespace OrderSystem.Contracts;

/// <summary>
/// Trạng thái vòng đời của một đơn hàng trong hệ thống phân tán.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderStatus
{
    Pending = 0,
    Processing = 1,
    Completed = 2,
    Failed = 3
}
