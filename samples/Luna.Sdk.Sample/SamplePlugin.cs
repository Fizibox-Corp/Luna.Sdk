using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Teller.Services.Tools;

namespace Luna.Sdk.Sample;

/// <summary>
/// Điểm vào plugin mẫu. Host quét assembly trong thư mục plugins/ (allow-list), gọi ConfigureServices để plugin
/// đăng ký module tool của mình. Không cần sửa gì ở host.
/// </summary>
public sealed class SamplePlugin : ILunaPlugin
{
    public string Id => "fizibox.sample";
    public string Version => "1.0.0";

    public void ConfigureServices(IServiceCollection services, ILunaPluginHostInfo host)
    {
        services.AddSingleton<ILunaToolModule, SampleToolModule>();
    }
}

/// <summary>
/// Module tool mẫu: chỉ nạp ở kênh Tenant. Hàm đọc gắn [LunaReadOnlyTool]; hàm ghi gắn [LunaWriteTool] để host
/// tự đưa qua phiếu duyệt theo chính sách tổ chức — plugin KHÔNG tự xử lý duyệt.
/// </summary>
public sealed class SampleToolModule : ILunaToolModule
{
    public string Name => "SampleWeather";
    public int Order => 950;

    public ValueTask<bool> IsAvailableAsync(LunaToolContext ctx, IServiceProvider sp) => ValueTask.FromResult(ctx.IsTenant);

    public ValueTask<object?> CreatePluginAsync(LunaToolContext ctx, IServiceProvider sp) => ValueTask.FromResult<object?>(new SampleWeatherTools(ctx));

    public ValueTask<string?> PromptHintAsync(LunaToolContext ctx, IServiceProvider sp)
        => ValueTask.FromResult<string?>("- SampleWeather: tool mẫu của plugin bên thứ ba (dữ liệu giả lập) — chỉ dùng khi người dùng hỏi thời tiết demo.");
}

public sealed class SampleWeatherTools(LunaToolContext ctx)
{
    [KernelFunction, LunaReadOnlyTool]
    [Description("Trả về thời tiết giả lập cho một thành phố (demo plugin).")]
    public string GetWeather([Description("Tên thành phố")] string city)
        => $"{city}: 31°C, nắng nhẹ (dữ liệu demo cho {ctx.UserName}).";

    [KernelFunction, LunaWriteTool(ActionType = "Sample.SetDefaultCity", Description = "Lưu thành phố mặc định cho người dùng (demo plugin)")]
    [Description("Lưu thành phố mặc định của người dùng (demo plugin — hành động ghi, cần duyệt theo chính sách).")]
    public string SetDefaultCity([Description("Tên thành phố")] string city)
        => $"Đã ghi nhận thành phố mặc định: {city}.";
}
