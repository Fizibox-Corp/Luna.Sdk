namespace Teller.Services.Tools;

/// <summary>Mức truy cập dữ liệu của một module tool (khai báo ở cấp module; hàm có thể ghi đè bằng thuộc tính).</summary>
public enum LunaToolAccess
{
    /// <summary>Chỉ đọc — không bao giờ cần duyệt.</summary>
    ReadOnly,
    /// <summary>Có hàm ghi dữ liệu; từng hàm được phân loại theo <see cref="LunaWriteToolAttribute"/> hoặc tiền tố tên hàm.</summary>
    Mixed,
    /// <summary>Mọi hàm đều ghi dữ liệu.</summary>
    Write,
}

/// <summary>
/// Đánh dấu một [KernelFunction] là hành động GHI (tạo/sửa/xóa/gửi...). Dùng khi tên hàm không bộc lộ (vd "Process", "Run").
/// ActionType mặc định là "Plugin.Function".
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = true, AllowMultiple = false)]
public sealed class LunaWriteToolAttribute : Attribute
{
    public string? ActionType { get; init; }
    public string? Description { get; init; }
}

/// <summary>Đánh dấu một [KernelFunction] là CHỈ ĐỌC dù tên hàm có tiền tố gợi ghi (vd "SetFilter", "AddToSearch").</summary>
[AttributeUsage(AttributeTargets.Method, Inherited = true, AllowMultiple = false)]
public sealed class LunaReadOnlyToolAttribute : Attribute;

/// <summary>
/// Action Guard: đánh dấu một [KernelFunction] ĐỌC NỘI DUNG KHÔNG TIN CẬY do bên ngoài soạn (trang web, email/Zalo/ticket
/// của khách, tệp đính kèm, hệ thống ngoài). Sau khi hàm này chạy, lượt chat bị "nhiễm" (tainted): mọi hành động GHI tiếp theo
/// trong cùng lượt bị chặn chờ người duyệt kể cả khi tổ chức cho phép ghi tự động — chống prompt injection kiểu
/// "email bảo Luna gửi báo giá cho địa chỉ lạ".
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = true, AllowMultiple = false)]
public sealed class LunaUntrustedContentToolAttribute : Attribute;

/// <summary>Trạng thái một lần gọi tool trong lượt chat.</summary>
public static class ToolReceiptStatus
{
    public const string Ok = "ok";
    public const string Error = "error";
    public const string Pending = "pending";
    public const string Denied = "denied";
}

/// <summary>
/// "Biên nhận" một lần gọi tool: hiển thị inline trong chat và lưu kèm tin nhắn để truy vết sau.
/// <paramref name="DataAsOf"/> (thời điểm dữ liệu, UTC) và <paramref name="DataScope"/> (phạm vi/nguồn an toàn để hiển thị)
/// là tuỳ chọn ở cuối để biên nhận cũ vẫn đọc được.
/// </summary>
public sealed record ToolReceipt(
    string Tool,
    bool IsWrite,
    string Status,
    int DurationMs,
    string? Summary = null,
    string? ApprovalId = null,
    string? ActionType = null,
    DateTime? DataAsOf = null,
    string? DataScope = null,
    bool? Untrusted = null);

/// <summary>
/// Module tool có thể cài thêm để khai báo XUẤT XỨ dữ liệu cho từng hàm (thời điểm dữ liệu + phạm vi) — hệ thống dùng để gắn
/// nhãn minh bạch trên chart/khối dữ liệu thay vì tin vào trường "source" do model viết. Trả (null, null) nếu không biết.
/// </summary>
public interface ILunaDataProvenance
{
    (DateTime? AsOf, string? Scope) DescribeProvenance(string functionName);
}
