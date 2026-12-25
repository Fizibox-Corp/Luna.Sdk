using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;

namespace Teller.Services.Tools;

/// <summary>Kênh chat đang lắp tool — quyết định bộ tool và cách khởi tạo.</summary>
public enum LunaChannel
{
    /// <summary>Luna nội bộ của Fizibox.</summary>
    Internal,
    /// <summary>Trợ lý của một tổ chức (tenant) dùng Luna — kênh plugin bên thứ ba thường nhắm tới.</summary>
    Tenant,
}

/// <summary>
/// Ngữ cảnh một lượt lắp tool: kênh, người dùng, phiên, tenant và các module tenant đã bật.
/// Module tool chỉ nhìn ngữ cảnh này + IServiceProvider, không biết gì về service chat gọi mình.
/// </summary>
public sealed record LunaToolContext(
    LunaChannel Channel,
    ClaimsPrincipal Principal,
    string UserId,
    string UserName,
    string? Email,
    string? SessionId,
    IReadOnlySet<string> TenantModules,
    IReadOnlyList<(bool IsUser, string Content)>? ConversationHistory)
{
    public bool IsInternal => Channel == LunaChannel.Internal;
    public bool IsTenant => Channel == LunaChannel.Tenant;
    public bool HasModule(string module) => TenantModules.Contains(module);

    /// <summary>Module của trang người dùng đang mở (khóa manifest, vd "crm") — tool của module này được ưu tiên. Null = không rõ.</summary>
    public string? PageModule { get; init; }

    /// <summary>Chế độ "trợ lý theo trang" (tổ chức tắt Chat chung): CHỈ nạp tool của <see cref="PageModule"/> và các module nó phụ thuộc; không nạp bộ tool tổng quát.</summary>
    public bool PageOnly { get; init; }

    /// <summary>Người dùng không có quyền <c>assistant.write</c>: mọi hàm ghi bị từ chối trước khi chạy, chỉ còn đọc/giải thích.</summary>
    public bool ReadOnly { get; init; }

    /// <summary>Kiểm tra policy ủy quyền ASP.NET cho người dùng hiện tại; không có IAuthorizationService → false.</summary>
    public async ValueTask<bool> SatisfiesAsync(IServiceProvider sp, string policy)
    {
        var authz = sp.GetService<IAuthorizationService>();
        if (authz is null) return false;
        return (await authz.AuthorizeAsync(Principal, policy)).Succeeded;
    }
}

/// <summary>
/// Một module tool của Luna: tự khai báo tên, điều kiện khả dụng, cách tạo plugin và (tùy chọn) đoạn hướng dẫn
/// chèn vào system prompt. Thêm tool mới = thêm một lớp này + đăng ký DI; KHÔNG sửa service chat.
/// </summary>
public interface ILunaToolModule
{
    /// <summary>Tên plugin trong kernel (vd "SessionFiles") — model gọi tool dạng Tên.Hàm.</summary>
    string Name { get; }

    /// <summary>Thứ tự nạp (nhỏ trước). Giữ thứ tự cũ để prompt/tool list ổn định.</summary>
    int Order => 100;

    /// <summary>Mức truy cập dữ liệu của module: mặc định Mixed — từng hàm phân loại theo thuộc tính/tiền tố tên.</summary>
    LunaToolAccess Access => LunaToolAccess.Mixed;

    /// <summary>Module tự xử lý phiếu duyệt của Luna → bộ lọc chung không gác thêm lần nữa. Plugin bên thứ ba để mặc định <c>false</c>.</summary>
    bool SelfGoverned => false;

    /// <summary>Có nạp cho ngữ cảnh này không (kênh, quyền, module tenant, cấu hình).</summary>
    ValueTask<bool> IsAvailableAsync(LunaToolContext ctx, IServiceProvider sp);

    /// <summary>Tạo đối tượng plugin (các hàm [KernelFunction]). Trả null → bỏ qua không lỗi.</summary>
    ValueTask<object?> CreatePluginAsync(LunaToolContext ctx, IServiceProvider sp);

    /// <summary>Đoạn hướng dẫn dùng tool chèn vào prompt; null nếu [Description] trên hàm đã đủ.</summary>
    ValueTask<string?> PromptHintAsync(LunaToolContext ctx, IServiceProvider sp) => ValueTask.FromResult<string?>(null);
}

/// <summary>
/// Module tool ĐỘNG: tự dựng <see cref="KernelPlugin"/> (hàm tạo từ manifest/MCP/HTTP) thay vì object phản chiếu.
/// Dùng cho remote tool của nhà phát triển bên ngoài. Hàm ghi đánh dấu qua Metadata.AdditionalProperties["luna.write"] = true.
/// </summary>
public interface ILunaDynamicToolModule : ILunaToolModule
{
    /// <summary>Dựng plugin cho ngữ cảnh này; null → bỏ qua không lỗi. Registry gọi hàm này thay cho CreatePluginAsync.</summary>
    ValueTask<KernelPlugin?> CreateKernelPluginAsync(LunaToolContext ctx, IServiceProvider sp);

    ValueTask<object?> ILunaToolModule.CreatePluginAsync(LunaToolContext ctx, IServiceProvider sp) => ValueTask.FromResult<object?>(null);
}

/// <summary>
/// Nguồn sinh module theo ngữ cảnh: một provider có thể trả 0..n module tùy tenant/người dùng (vd mỗi remote tool
/// tenant đã đăng ký = một module). Registry gọi provider ở MỖI lượt lắp tool — provider tự cache nếu cần.
/// </summary>
public interface ILunaToolModuleProvider
{
    ValueTask<IReadOnlyList<ILunaToolModule>> GetModulesAsync(LunaToolContext ctx, IServiceProvider sp, CancellationToken ct = default);
}

/// <summary>
/// Điểm vào của một plugin in-process do bên thứ ba cung cấp: host quét assembly tìm lớp cài interface này,
/// gọi <see cref="ConfigureServices"/> lúc khởi động để plugin đăng ký module/dịch vụ của mình.
/// Host chỉ nạp plugin đã được Fizibox duyệt và ký (allow-list + SHA-256 + chữ ký Authenticode).
/// </summary>
public interface ILunaPlugin
{
    /// <summary>Định danh plugin (vd "acme.weather"); dùng cho log, capabilities và bật/tắt theo tenant.</summary>
    string Id { get; }

    /// <summary>Phiên bản plugin (semver).</summary>
    string Version { get; }

    /// <summary>Đăng ký ILunaToolModule / ILunaToolModuleProvider / dịch vụ phụ trợ vào DI của host.</summary>
    void ConfigureServices(IServiceCollection services, ILunaPluginHostInfo host);
}

/// <summary>Thông tin host cung cấp cho plugin lúc khởi động.</summary>
public interface ILunaPluginHostInfo
{
    /// <summary>Phiên bản năng lực Luna (năm.tháng.đợt).</summary>
    string LunaVersion { get; }

    /// <summary>Thư mục chứa plugin (để đọc file cấu hình/kèm theo).</summary>
    string PluginDirectory { get; }
}
