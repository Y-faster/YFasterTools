# YFaster Tools

Bộ công cụ **mã nguồn mở (MIT)** cho **AutoCAD và Civil 3D 2024 trở lên**, dành cho kỹ sư hạ tầng kỹ thuật,
giao thông, cấp thoát nước, điện, PCCC và kiến trúc. Plugin tạo tab **YFaster** riêng trên Ribbon,
mỗi chuyên ngành một panel, giao diện WPF hỗ trợ theme sáng/tối theo AutoCAD.

> Trạng thái: **v0.1.0, khung nền**. Đã biên dịch được cho cả 3 dòng phiên bản và có unit test cho phần lõi;
> **chưa chạy thử trên AutoCAD/Civil 3D thật** (xem `docs/ASSUMPTIONS.md`, mục "Cần kiểm chứng").

## Phiên bản hỗ trợ

| AutoCAD / Civil 3D | Mã phiên bản | .NET | Target build | Thư mục trong bundle |
|---|---|---|---|---|
| 2024 | R24.3 | .NET Framework 4.8 | `net48` | `Contents/Windows/R24` |
| 2025, 2026 | R25.0, R25.1 | .NET 8 | `net8.0-windows` | `Contents/Windows/R25` |
| 2027 | R26.0 | .NET 10 | `net10.0-windows` | `Contents/Windows/R26` |

## Cấu trúc

```
YFaster.sln
├─ src/
│  ├─ YFaster.Core      netstandard2.0. Lõi nghiệp vụ, KHÔNG phụ thuộc AutoCAD -> unit test được
│  ├─ YFaster.UI        WPF dùng chung: theme sáng/tối, cửa sổ About, cửa sổ bảng kết quả, icon tự sinh
│  ├─ YFaster.AutoCAD   Plugin chính: IExtensionApplication, Ribbon, danh mục lệnh, lệnh AutoCAD
│  └─ YFaster.Civil3D   Lệnh riêng Civil 3D, chỉ nạp khi đang chạy trong Civil 3D
├─ tests/YFaster.Core.Tests   xUnit
├─ bundle/PackageContents.xml Autoloader
├─ build/build.ps1            Build + test + đóng gói + cài đặt
├─ lib/Civil3D/               Nơi đặt DLL Civil 3D để build (không commit)
└─ docs/ASSUMPTIONS.md        Giả định kỹ thuật và rủi ro
```

## Lệnh có sẵn

| Lệnh | Panel | Chức năng |
|---|---|---|
| `YT_TONGDAI` | Tiện ích chung | Thống kê tổng chiều dài Line/Arc/Circle/Polyline/Spline/Ellipse theo layer. Sao chép sang Excel, xuất CSV |
| `YT_C3D_TUYEN` | Giao thông (chỉ Civil 3D) | Danh sách Alignment: lý trình đầu/cuối dạng `Km1+234.56`, chiều dài |
| `YT_ABOUT` | Tiện ích chung | Thông tin phiên bản và môi trường |
| `YT_RIBBON` | Tiện ích chung | Dựng lại tab YFaster (khi bị mất sau khi đổi workspace) |

Các panel Cấp thoát nước, Điện, PCCC, Kiến trúc đã có sẵn trên Ribbon với nút "Đang phát triển".

## Build và cài đặt (Windows)

Yêu cầu: .NET SDK 10 (build được cả 3 target), PowerShell 7 hoặc Windows PowerShell 5.1.

```powershell
./build/build.ps1 -Install      # build, chạy test, đóng gói dist/YFaster.bundle và cài cho người dùng hiện tại
./build/build.ps1 -Uninstall    # gỡ
```

Mở AutoCAD/Civil 3D, tab **YFaster** xuất hiện. Nếu không thấy, gõ `YT_RIBBON`. Gõ `APPAUTOLOADER` → `List`
để kiểm tra bundle đã được nhận.

Để có nhóm lệnh Civil 3D trong bundle, máy build phải có Civil 3D cùng năm (hoặc copy DLL vào `lib/Civil3D/`, xem README trong đó).

**Debug nhanh không cần bundle:** build `YFaster.AutoCAD`, trong AutoCAD gõ `NETLOAD` và chọn
`src/YFaster.AutoCAD/bin/Debug/<target>/YFaster.AutoCAD.dll` đúng với phiên bản đang chạy.

## Thêm một lệnh mới

Viết 1 phương thức với 2 attribute, Ribbon tự cập nhật, không phải sửa code Ribbon:

```csharp
[assembly: CommandClass(typeof(MyCommands))]

public sealed class MyCommands
{
    [CommandMethod("YT_DEMSO")]
    [RibbonCommand(Discipline.Dien, "Đếm\nthiết bị", Glyph = "Đ", Order = 10,
        Tooltip = "Đếm block thiết bị điện theo tên.")]
    public void DemThietBi() { /* ... */ }
}
```

- **Tên lệnh bắt đầu bằng `YT_`** để gõ được khi đang bật bộ gõ tiếng Việt. Với `YF`, Telex hiểu `F` là dấu huyền và đổi thành `Ỳ`. Tránh thêm các tổ hợp sau: `S F R X J` hoặc chữ số đứng sau nguyên âm trong cùng một đoạn, chữ `W`, và các cặp `AA EE OO DD`. `CommandNameRules` trong Core kiểm tra các quy tắc này. Khi thêm lệnh mới, thêm tên vào `CommandNameRulesTests` để CI chặn tên sai. Plugin cũng cảnh báo ở dòng lệnh khi nạp phải tên vi phạm.
- `Discipline` quyết định panel. `Large = false` cho nút nhỏ (xếp 3 hàng). `RequiresCivil3D = true` để chỉ hiện trong Civil 3D.
- Logic tính toán đặt trong `YFaster.Core` (không gọi API AutoCAD) và viết test kèm theo.
- Lệnh dùng API Civil 3D đặt trong `YFaster.Civil3D`.
- Cửa sổ mới kế thừa `YFWindowBase` để tự có theme. Hiển thị bằng `Application.ShowModalWindow(...)`.

## Giấy phép

MIT. Xem `LICENSE`.
