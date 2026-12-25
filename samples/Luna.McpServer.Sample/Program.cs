using System.Collections.Concurrent;
using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Server;

// Máy chủ MCP mẫu cho Luna (remote tool). Chạy trên máy chủ CỦA BẠN; Luna gọi qua HTTPS.
// Hướng dẫn đầy đủ: docs/remote-tool-mcp.md

var builder = WebApplication.CreateBuilder(args);

// Token do Luna cấp cho từng tổ chức (Developer Portal › Remote tool › Cấp token), cách nhau bằng dấu phẩy.
// Đặt trong biến môi trường hoặc kho bí mật — không commit vào mã nguồn.
var tokens = (Environment.GetEnvironmentVariable("LUNA_MCP_TOKEN") ?? string.Empty)
	.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
	.Select(Encoding.UTF8.GetBytes)
	.ToArray();
if (tokens.Length == 0)
	throw new InvalidOperationException("Thiếu biến môi trường LUNA_MCP_TOKEN (token do Luna cấp).");

builder.Services
	.AddMcpServer(o => o.ServerInfo = new() { Name = "Acme Orders for Luna", Version = "1.0.0" })
	.WithHttpTransport(o => o.Stateless = true)   // mỗi request độc lập — hợp với cách Luna kết nối
	.WithTools<OrderTools>();

var app = builder.Build();

// Từ chối mặc định: mọi request (trừ /healthz) phải mang đúng token trong header X-Luna-Token.
app.Use(async (ctx, next) =>
{
	if (ctx.Request.Path == "/healthz") { await next(ctx); return; }
	var sent = Encoding.UTF8.GetBytes(ctx.Request.Headers["X-Luna-Token"].ToString());
	if (!tokens.Any(t => CryptographicOperations.FixedTimeEquals(t, sent)))
	{
		ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
		return;
	}
	await next(ctx);
});

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));
app.MapMcp("/mcp");
app.Run();

/// <summary>
/// Tool mẫu trên dữ liệu giả lập. Tên tool và tham số chỉ gồm chữ, số, gạch dưới; tham số dùng kiểu nguyên thủy
/// (string / number / integer / boolean); kết quả là văn bản (JSON gọn).
/// </summary>
[McpServerToolType]
public sealed class OrderTools
{
	private static readonly ConcurrentDictionary<string, Order> Orders = new(StringComparer.OrdinalIgnoreCase)
	{
		["SO-2026-0001"] = new("SO-2026-0001", "Công ty Gỗ An Phát", "packed", 12_500_000),
		["SO-2026-0002"] = new("SO-2026-0002", "Dệt may Hòa Bình", "shipping", 48_200_000),
	};
	private static readonly ConcurrentDictionary<string, Shipment> Shipments = new(StringComparer.Ordinal);

	// Kết quả là văn bản cho mô hình đọc: JSON gọn, tên trường camelCase, giữ nguyên chữ có dấu.
	private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
	{
		Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
	};

	// ReadOnly = true → readOnlyHint: Luna gọi ngay, không cần phiếu duyệt.
	[McpServerTool(Name = "GetOrder", ReadOnly = true), Description("Tra cứu đơn hàng theo mã: khách hàng, trạng thái, tổng tiền.")]
	public static string GetOrder([Description("Mã đơn hàng, ví dụ SO-2026-0001")] string id)
	{
		// McpException → kết quả isError kèm thông điệp; Luna chuyển nguyên văn cho người dùng.
		if (!Orders.TryGetValue(id.Trim(), out var order)) throw new McpException($"Không tìm thấy đơn hàng {id}.");
		return JsonSerializer.Serialize(order, Json);
	}

	// Không khai ReadOnly → Luna coi là hành động GHI: tạo phiếu duyệt, người có thẩm quyền duyệt xong mới gọi.
	[McpServerTool(Name = "CreateShipment"), Description("Tạo lệnh giao hàng cho một đơn đã đóng gói.")]
	public static string CreateShipment(
		[Description("Mã đơn hàng")] string orderId,
		[Description("Hãng vận chuyển (GHN, GHTK, VTP…); bỏ trống = GHN")] string? carrier = null)
	{
		if (!Orders.TryGetValue(orderId.Trim(), out var order)) throw new McpException($"Không tìm thấy đơn hàng {orderId}.");

		// Luna có thể gọi lại khi lỗi mạng — hành động ghi phải tự chống trùng: đơn đã có lệnh giao thì trả lại lệnh đó.
		if (Shipments.TryGetValue(order.Id, out var existing)) return JsonSerializer.Serialize(existing, Json);
		if (order.Status != "packed") throw new McpException($"Đơn {order.Id} đang ở trạng thái {order.Status}, chưa tạo lệnh giao được.");

		var shipment = Shipments.GetOrAdd(order.Id, _ => new Shipment(
			$"SH-{Random.Shared.Next(100000, 999999)}", order.Id, string.IsNullOrWhiteSpace(carrier) ? "GHN" : carrier.Trim()));
		Orders[order.Id] = order with { Status = "shipping" };
		return JsonSerializer.Serialize(shipment, Json);
	}

	private sealed record Order(string Id, string Customer, string Status, long Total);
	private sealed record Shipment(string ShipmentId, string OrderId, string Carrier);
}
