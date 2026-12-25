# Luna.Sdk

Tài liệu và mã mẫu để nhà phát triển bên thứ ba thêm tool cho [Luna Copilot](https://fizibox.com) — nền tảng AI vận hành doanh nghiệp của Fizibox. Repo này có hai phần:

- **Remote tool** — hệ thống của bạn chạy một máy chủ MCP, Luna gọi qua HTTPS: [hướng dẫn](https://github.com/Fizibox-Corp/Luna.Sdk/blob/main/docs/remote-tool-mcp.md) và [máy chủ mẫu chạy được](https://github.com/Fizibox-Corp/Luna.Sdk/blob/main/samples/Luna.McpServer.Sample/Program.cs). Tự làm được, bằng ngôn ngữ bất kỳ.
- **Plugin trong tiến trình** — gói NuGet `Fizibox.Luna.Sdk` (hợp đồng .NET 10 trên Microsoft Semantic Kernel) và [plugin mẫu](https://github.com/Fizibox-Corp/Luna.Sdk/blob/main/samples/Luna.Sdk.Sample/SamplePlugin.cs). Chỉ chạy khi Fizibox duyệt và cài đặt.

> **English:** Docs and samples for extending Luna Copilot (Fizibox) with your own tools. Start with the [remote tool guide](https://github.com/Fizibox-Corp/Luna.Sdk/blob/main/docs/remote-tool-mcp.md) (an MCP server you host, any language). The `Fizibox.Luna.Sdk` NuGet package contains the contracts for in-process plugins, which run only after Fizibox reviews and installs them.

## Chọn đường tích hợp trước khi bắt đầu

Luna có hai cách để thêm tool. **Phần lớn nhu cầu nên dùng cách thứ nhất** — tự làm được, không cần Fizibox cài đặt gì.

| | Remote tool (MCP / HTTP) + Developer API | Plugin trong tiến trình (`Fizibox.Luna.Sdk`) |
|---|---|---|
| Mã chạy ở đâu | Máy chủ của bạn | Trong tiến trình Luna |
| Ai bật | Owner / Admin của tổ chức, tại **Quản trị tổ chức › Developer Portal** | Fizibox, theo thỏa thuận riêng |
| Cần gì | Tổ chức đang dùng Luna + token do Luna cấp ở Developer Portal | Fizibox duyệt, ký số và cài plugin lên Luna |
| Ngôn ngữ | Bất kỳ | .NET 10 |
| Bắt đầu | [docs/remote-tool-mcp.md](https://github.com/Fizibox-Corp/Luna.Sdk/blob/main/docs/remote-tool-mcp.md) | Phần còn lại của trang này |

- **Chưa có tổ chức trên Luna?** Đăng ký qua [Microsoft Marketplace](https://marketplace.microsoft.com/en-us/product/fizibox_com.fizibox_luna) hoặc liên hệ Fizibox tại [fizibox.com](https://fizibox.com).
- **Token và khóa** đều do Owner / Admin tự tạo ở Developer Portal: token `luna_mcp_…` để Luna gọi máy chủ MCP của bạn; khóa API `luna_sk_…` khi hệ thống của bạn cần gọi ngược Developer API của Luna. Gói SDK plugin trong tiến trình **không dùng token hay khóa nào**.
- **Plugin trong tiến trình**: ai cũng tải gói và biên dịch được, nhưng plugin chỉ chạy sau khi Fizibox duyệt và cài đặt (xem mục «Đưa plugin lên Luna» bên dưới). Muốn chạy thử cần môi trường thử do Fizibox cấp — hãy liên hệ trước khi đầu tư viết plugin.

## Gói `Fizibox.Luna.Sdk` có gì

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

## Ghi chú

- Namespace `Teller.Services.Tools` giữ nguyên vì lý do tương thích nhị phân.
- Phiên bản theo dạng `năm.tháng.đợt` của Luna; số thứ tư (nếu có) là bản phát hành lại không đổi hợp đồng.

## Giấy phép

[Apache-2.0](https://github.com/Fizibox-Corp/Luna.Sdk/blob/main/LICENSE) © Fizibox Corp
