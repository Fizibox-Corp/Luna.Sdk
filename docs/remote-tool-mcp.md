# Remote tool cho Luna bằng máy chủ MCP

Hướng dẫn để **hệ thống của bạn** (ERP, WMS, CRM nội bộ, dịch vụ riêng…) trở thành tool mà Luna Copilot gọi được trong lúc trò chuyện — không cần mã nguồn Luna, không cần Fizibox cài đặt gì.

> **English:** How to expose your own system to Luna Copilot as a remote tool using an MCP server (Streamable HTTP). Any language with an MCP SDK works; a runnable .NET sample lives in [`samples/Luna.McpServer.Sample`](../samples/Luna.McpServer.Sample/Program.cs).

Bạn cần: một tổ chức đang dùng Luna (đăng ký qua [Microsoft Marketplace](https://marketplace.microsoft.com/en-us/product/fizibox_com.fizibox_luna) hoặc liên hệ [Fizibox](https://fizibox.com)) và quyền Owner / Admin của tổ chức đó để vào **Quản trị tổ chức › Developer Portal**.

## 1. Luna gọi máy chủ MCP của bạn như thế nào

1. Owner / Admin đăng ký tại **Developer Portal › tab Remote tool**: Tên plugin (ví dụ `Erp`), Kind = `mcp`, Endpoint = `https://…/mcp`, bấm **Cấp token** (Luna sinh `luna_mcp_…`), Timeout.
2. Khi phiên chat cần tool, Luna kết nối bằng **MCP Streamable HTTP** (không dùng SSE kiểu cũ, không stdio), `initialize` với `clientInfo.name = "Luna"`, rồi gọi `tools/list`.
3. Mỗi tool bạn trả về xuất hiện với Luna dưới tên `Ext_<TênPlugin>.<tool>` (ví dụ `Ext_Erp.GetOrder`). Luna gọi `tools/call` với đối số do mô hình sinh từ `inputSchema`.
4. Luna đọc **các `content` kiểu `text`** và nối lại. `isError: true` → Luna coi là lỗi và báo người dùng. Các kiểu content khác (image, resource) hiện bị bỏ qua.

### Quy tắc đọc / ghi — quan trọng

Luna phân loại từng tool để quyết định có cần **phiếu duyệt** hay không:

- `annotations.readOnlyHint = true` → tool **đọc**, Luna gọi ngay.
- Không có annotation, hoặc `readOnlyHint` khác `true` → tool **ghi**: Luna chỉ tạo phiếu duyệt; người có thẩm quyền trong tổ chức duyệt xong Luna mới gọi `tools/call`.

Vì vậy **hãy khai `readOnlyHint: true` cho mọi tool chỉ tra cứu**, nếu không người dùng phải duyệt cả khi hỏi «đơn hàng X đang ở đâu».

Kết quả của tool đọc được Luna coi là **nội dung từ bên ngoài**: trong cùng lượt trò chuyện, sau khi đã đọc dữ liệu từ hệ thống của bạn, mọi hành động ghi đều chờ người duyệt — kể cả khi tổ chức cho phép ghi tự động. Đây là lớp chống chèn lệnh qua dữ liệu (prompt injection), không phải lỗi.

## 2. Yêu cầu kỹ thuật phía máy chủ

| Hạng mục | Yêu cầu |
|---|---|
| Transport | MCP **Streamable HTTP** (spec 2025-03-26 trở lên). Nên bật chế độ stateless nếu SDK hỗ trợ — Luna có thể mở phiên mới mỗi lần lắp tool. |
| URL | **HTTPS**, tên miền / IP **công khai**. Luna từ chối `http://`, localhost, các dải IP nội bộ (10/8, 172.16/12, 192.168/16, link-local, IPv6 ULA…) và tên miền phân giải về các dải đó. Luna không theo redirect — hãy khai đúng URL cuối. |
| Xác thực | **Luna cấp token** (`luna_mcp_…`) khi Owner / Admin bấm **Cấp token**. Luna gửi token trong header **`X-Luna-Token`** ở mọi request MCP. Máy chủ **bắt buộc** so khớp header này (trừ health check). Không hỗ trợ luồng OAuth tương tác. |
| Tên tool / tham số | `^[A-Za-z_][A-Za-z0-9_]{0,63}$`. Tool hoặc tham số có tên khác mẫu này bị **bỏ qua im lặng**. |
| Kiểu tham số | `inputSchema.properties.<p>.type` là `string`, `number`, `integer` hoặc `boolean`. Kiểu khác (object, array) được coi là `string` — Luna truyền chuỗi JSON, bạn tự parse. `required` được tôn trọng. |
| Timeout | Theo đăng ký, trong khoảng 3–60 giây cho cả kết nối lẫn mỗi `tools/call`. Tác vụ dài → trả mã công việc rồi cung cấp thêm tool tra trạng thái. |
| Kích thước | Giữ phản hồi text gọn (dưới 256 KB; mô hình đọc toàn bộ). |
| Giới hạn | Tối đa **10 remote tool mỗi tổ chức**. Owner / Admin có thể giới hạn tập tool Luna thấy bằng ô **Hàm cho phép**. |
| Health | Nên có `GET /healthz` không cần xác thực để nút **Thử** và việc giám sát hoạt động. |

## 3. Token nào dùng ở đâu

| Chiều gọi | Ai cấp | Bạn làm gì |
|---|---|---|
| **Luna → máy chủ MCP của bạn** (tài liệu này) | Developer Portal › **Remote tool** › **Cấp token** → `luna_mcp_…` | Đặt token vào biến môi trường / kho bí mật của máy chủ, kiểm header `X-Luna-Token` |
| **Hệ thống của bạn → Luna** (`/api/v1`, chỉ khi cần gọi ngược) | Developer Portal › tab **Khóa API** (`luna_sk_…`) hoặc **OAuth2 client** | Gửi `Authorization: Bearer luna_sk_…` tới Luna |

Đa số remote tool chỉ cần dòng đầu. Token không hiển thị lại trên Portal; mất thì **Cấp token** mới rồi cập nhật máy chủ.

**Một máy chủ phục vụ nhiều tổ chức:** remote tool luôn gắn với một tổ chức. Mỗi tổ chức đăng ký cùng endpoint và được cấp **token riêng**; máy chủ của bạn nhận nhiều token và ánh xạ token → tổ chức để tách dữ liệu.

## 4. Mẫu chạy được

### .NET 10

[`samples/Luna.McpServer.Sample`](../samples/Luna.McpServer.Sample/Program.cs) — một tool đọc (`GetOrder`), một tool ghi (`CreateShipment`, tự chống tạo trùng), kiểm token, `/healthz`. Dùng gói `ModelContextProtocol.AspNetCore`.

```powershell
cd samples/Luna.McpServer.Sample
$env:LUNA_MCP_TOKEN = "luna_mcp_dev"      # Linux / macOS: export LUNA_MCP_TOKEN=luna_mcp_dev
dotnet run --urls http://localhost:5080
```

Kiểm `tools/list` (bash hoặc PowerShell 7) — phải thấy `GetOrder` có `annotations.readOnlyHint = true`, và `CreateShipment` không có:

```bash
curl -s http://localhost:5080/mcp -H "X-Luna-Token: luna_mcp_dev" -H "Accept: application/json, text/event-stream" -H "Content-Type: application/json" -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}'
```

Bỏ header `X-Luna-Token` thì máy chủ trả 401.

Chạy trên máy chỉ để thử bằng curl hoặc [MCP Inspector](https://github.com/modelcontextprotocol/inspector). Muốn Luna gọi được, máy chủ phải ở địa chỉ HTTPS công khai (mục 2).

### Python (FastMCP)

```python
from mcp.server.fastmcp import FastMCP
mcp = FastMCP("Acme Orders for Luna", stateless_http=True)

@mcp.tool(annotations={"readOnlyHint": True})
def GetOrder(id: str) -> str:
    """Tra cứu đơn hàng theo mã"""
    return '{"id":"%s","status":"shipping"}' % id

@mcp.tool()
def CreateShipment(orderId: str, carrier: str = "GHN") -> str:
    """Tạo lệnh giao hàng cho đơn"""
    return '{"shipmentId":"SH-1","orderId":"%s"}' % orderId

app = mcp.streamable_http_app()   # đặt sau middleware so khớp X-Luna-Token của bạn; chạy bằng uvicorn sau reverse proxy HTTPS
```

## 5. Quy trình đưa vào dùng

1. **Viết và thử trên máy:** kiểm `tools/list` / `tools/call` bằng curl hoặc MCP Inspector. Đặt tên tool / tham số đúng mẫu, khai `readOnlyHint` cho tool đọc, viết `description` ngắn gọn — mô hình dựa vào mô tả này để quyết định gọi tool nào.
2. **Triển khai** lên máy chủ HTTPS công khai (dịch vụ container, App Service, VPS có reverse proxy…).
3. **Đăng ký trên Luna:** Developer Portal › Remote tool › Tạo → Tên plugin, Kind `mcp`, Endpoint → **Cấp token** → chép `luna_mcp_…` vào cấu hình máy chủ (biến môi trường / kho bí mật, không commit vào mã nguồn) → **Lưu** → **Thử**. Luna kết nối, gọi `tools/list` và hiện số tool; lỗi hiển thị ở cột *Lỗi gần nhất*.
4. **Thử trọn luồng:** trong chat hỏi «tra đơn SO-2026-0001» → Luna gọi `Ext_<Tên>.GetOrder` và nêu rõ nguồn là hệ thống ngoài. Thử một hành động ghi để thấy phiếu duyệt xuất hiện.
5. **Cập nhật:** triển khai bản mới là xong — Luna đọc lại `tools/list` ở lần lắp tool kế tiếp (bấm **Thử** để làm mới ngay).
6. **Xoay token:** Sửa → **Cấp token** → Lưu, rồi cập nhật máy chủ. Máy chủ nên chấp nhận cả token cũ và mới trong vài phút chuyển tiếp.

## 6. Lỗi thường gặp

| Triệu chứng trên Portal / chat | Nguyên nhân | Cách xử lý |
|---|---|---|
| «Chỉ chấp nhận HTTPS.» / «Đích trỏ về địa chỉ IP nội bộ.» | Endpoint `http://`, hoặc tên miền nội bộ / VPN | Dùng HTTPS và tên miền công khai, ổn định |
| Thử báo 401 / 403 | Máy chủ không nhận token | So khớp đúng header `X-Luna-Token` với token vừa cấp; nghi lộ thì **Cấp token** mới |
| Thử được nhưng «0 hàm» | Tên tool không khớp mẫu, hoặc bị *Hàm cho phép* lọc hết | Đổi tên tool về `[A-Za-z_][A-Za-z0-9_]*`; kiểm ô Hàm cho phép |
| Luna hỏi duyệt cả khi tra cứu | Thiếu `readOnlyHint: true` | Thêm annotation cho tool đọc |
| Timeout | Tool chạy lâu hơn timeout đã đăng ký (tối đa 60 giây) | Trả nhanh, hoặc tách thành công việc nền + tool tra trạng thái |
| Luna không «thấy» nội dung trả về | Trả content kiểu image / resource | Trả `text` (JSON gọn hoặc câu chữ) |
| Tham số object / array nhận về chuỗi | Luna chỉ ánh xạ bốn kiểu nguyên thủy | Nhận `string` rồi tự parse, hoặc tách thành các tham số phẳng |

## 7. Bảo mật và vận hành

- **Từ chối mặc định:** mọi request không mang đúng `X-Luna-Token` phải bị từ chối và nên được ghi log.
- Luna chỉ gửi tới bạn **đối số của tool** do mô hình sinh — không gửi nội dung hội thoại hay dữ liệu khác của tổ chức. Dữ liệu bạn trả về sẽ được mô hình đọc và có thể hiển thị cho người dùng: **không trả bí mật hay dữ liệu cá nhân thừa**.
- Hành động ghi luôn qua phiếu duyệt phía Luna; dù vậy máy chủ của bạn vẫn nên tự kiểm quyền và **tự chống trùng** — Luna có thể gọi lại khi lỗi mạng.
- Khi thất bại, trả `isError: true` kèm thông điệp ngắn, dễ hiểu — Luna chuyển nguyên văn cho người dùng.
- Khi đổi chữ ký tool (đổi tên, thêm tham số bắt buộc), hãy thêm tool mới và giữ tool cũ một thời gian.

## 8. Cách khác và hỗ trợ

- Không muốn dựng máy chủ MCP? Remote tool còn một dạng nữa: **endpoint HTTP kèm manifest** khai các hàm. Tài liệu cho dạng này, cùng Developer API (`/api/v1`) và webhook, do Fizibox cung cấp cho tổ chức đang dùng Luna — liên hệ qua [fizibox.com](https://fizibox.com).
- Cần hỗ trợ: gửi tên tổ chức, tên plugin, thời điểm và thông điệp ở cột *Lỗi gần nhất* tới Fizibox qua [fizibox.com](https://fizibox.com).
