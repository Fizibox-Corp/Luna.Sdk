# Luna.Sdk

Hợp đồng (contract) để nhà phát triển bên thứ ba viết **tool/plugin in-process** cho [Luna Copilot](https://fizibox.com) — nền tảng AI vận hành doanh nghiệp của Fizibox.

> **English:** Contracts for third-party developers to build in-process AI tools/plugins for Luna Copilot (Fizibox). Built on Microsoft Semantic Kernel, .NET 10.

Gói NuGet: `Fizibox.Luna.Sdk`

## Gói này có gì

| Kiểu | Vai trò |
|---|---|
| `ILunaPlugin` | Điểm vào của plugin: host gọi `ConfigureServices` lúc khởi động để plugin đăng ký module tool. |
| `ILunaToolModule` | Một nhóm tool: tên, điều kiện khả dụng theo ngữ cảnh, cách tạo plugin Semantic Kernel, gợi ý chèn vào prompt. |
| `ILunaDynamicToolModule`, `ILunaToolModuleProvider` | Tool dựng động (từ manifest/MCP/HTTP) và nguồn sinh nhiều module theo tổ chức/người dùng. |
| `LunaToolContext` | Ngữ cảnh một lượt chat: kênh, người dùng, tổ chức, module đã bật, chế độ chỉ đọc. |
| `[LunaReadOnlyTool]`, `[LunaWriteTool]` | Phân loại hàm đọc/ghi. Hàm ghi được Luna tự đưa qua phiếu duyệt theo chính sách tổ chức. |
| `[LunaUntrustedContentTool]` | Đánh dấu hàm đọc nội dung bên ngoài (web, email, tin nhắn khách…). Sau khi hàm chạy, mọi hành động ghi trong lượt đó phải chờ người duyệt — chống prompt injection. |
| `ToolReceipt`, `ILunaDataProvenance` | Biên nhận mỗi lần gọi tool và xuất xứ dữ liệu (thời điểm, phạm vi) để hiển thị minh bạch. |

## Bắt đầu

```bash
dotnet new classlib -n Acme.Luna.Weather -f net10.0
cd Acme.Luna.Weather
dotnet add package Fizibox.Luna.Sdk
```

Trong `.csproj` của plugin:

```xml
<PropertyGroup>
  <EnableDynamicLoading>true</EnableDynamicLoading>
</PropertyGroup>
<ItemGroup>
  <FrameworkReference Include="Microsoft.AspNetCore.App" />
  <PackageReference Include="Fizibox.Luna.Sdk" Version="*">
	<ExcludeAssets>runtime</ExcludeAssets>
  </PackageReference>
</ItemGroup>
```

Ví dụ tối thiểu (xem đầy đủ ở [`samples/Luna.Sdk.Sample`](https://github.com/Fizibox-Corp/Luna.Sdk/blob/main/samples/Luna.Sdk.Sample/SamplePlugin.cs)):

```csharp
public sealed class WeatherPlugin : ILunaPlugin
{
	public string Id => "acme.weather";
	public string Version => "1.0.0";
	public void ConfigureServices(IServiceCollection services, ILunaPluginHostInfo host)
		=> services.AddSingleton<ILunaToolModule, WeatherModule>();
}

public sealed class WeatherModule : ILunaToolModule
{
	public string Name => "AcmeWeather";
	public ValueTask<bool> IsAvailableAsync(LunaToolContext ctx, IServiceProvider sp) => ValueTask.FromResult(ctx.IsTenant);
	public ValueTask<object?> CreatePluginAsync(LunaToolContext ctx, IServiceProvider sp) => ValueTask.FromResult<object?>(new WeatherTools());
}

public sealed class WeatherTools
{
	[KernelFunction, LunaReadOnlyTool, Description("Thời tiết hiện tại của một thành phố.")]
	public string GetWeather(string city) => $"{city}: 31°C";
}
```

## Quy tắc khi viết tool

- Hàm **ghi** (tạo/sửa/xóa/gửi) gắn `[LunaWriteTool]`. Plugin không tự xử lý duyệt — Luna làm việc đó theo chính sách của tổ chức.
- Hàm đọc nội dung do người ngoài soạn gắn `[LunaUntrustedContentTool]`.
- Kiểm tra quyền bằng `LunaToolContext.SatisfiesAsync(sp, policy)`, tôn trọng `ReadOnly` và `HasModule(...)`.
- `[Description]` của hàm và tham số là thứ model đọc để quyết định gọi tool: viết ngắn, rõ, đúng nghĩa.

## Đưa plugin lên Luna

Luna chỉ nạp plugin **đã được Fizibox duyệt và ký**: tệp phải có trong danh sách cho phép, khớp SHA-256 đã đăng ký và mang chữ ký số của Fizibox. Thiếu một điều kiện là plugin không được nạp. Gửi mã nguồn hoặc bản build để duyệt qua [fizibox.com](https://fizibox.com).

Muốn tích hợp mà không chạy mã trong Luna, dùng Developer API (HTTP) hoặc remote tool qua MCP — tài liệu có trong Cổng nhà phát triển của Luna.

## Ghi chú

- Namespace `Teller.Services.Tools` giữ nguyên vì lý do tương thích nhị phân.
- Phiên bản theo dạng `năm.tháng.đợt` của Luna; số thứ tư (nếu có) là bản phát hành lại không đổi hợp đồng.

## Giấy phép

[Apache-2.0](https://github.com/Fizibox-Corp/Luna.Sdk/blob/main/LICENSE) © Fizibox Corp
