using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.IO;
using System.Text;
using YFaster.Core.Json;

namespace YFaster.Core.Cad
{
    /// <summary>
    /// Cài đặt chung khối CAD (YT_CAIDAT). Lưu ở %LOCALAPPDATA%\YFaster\cad.settings.json.
    /// Thuộc tính có Category/DisplayName/Description tiếng Việt để hiện trong PropertyGrid.
    /// </summary>
    [Description("Cài đặt chung khối CAD.")]
    public sealed class CadSettings
    {
        public const string FileName = "cad.settings.json";
        public const string DefaultDevice = "DWG To PDF.pc3";
        public const string DefaultStyleSheet = "monochrome.ctb";

        [Category("1. In PDF"), DisplayName("Máy in PDF")]
        [Description("Tệp .pc3 dùng để in PDF. Mặc định DWG To PDF.pc3 (có sẵn trong AutoCAD).")]
        public string PdfDevice { get; set; } = DefaultDevice;

        [Category("1. In PDF"), DisplayName("Bảng nét in")]
        [Description("Tệp .ctb/.stb. monochrome.ctb = in đen trắng.")]
        public string PlotStyle { get; set; } = DefaultStyleSheet;

        [Category("1. In PDF"), DisplayName("Khổ giấy mặc định")]
        [Description("Dùng khi không tự khớp được khổ theo kích thước khung tên: A0, A1, A2, A3, A4 hoặc tên chuẩn của máy in.")]
        public string DefaultPaper { get; set; } = "A3";

        [Category("1. In PDF"), DisplayName("Thư mục xuất")]
        [Description("Thư mục ghi tệp PDF. Để trống = thư mục chứa bản vẽ.")]
        public string OutputFolder { get; set; } = string.Empty;

        [Category("1. In PDF"), DisplayName("Mẫu tên tệp")]
        [Description("Biến: {BanVe} tên bản vẽ, {Layout} tên layout, {STT} số thứ tự tờ, {TT:THE} giá trị thuộc tính THE của khung tên. Ví dụ: {BanVe}_{STT}_{TT:SO_BV}.")]
        public string FileNamePattern { get; set; } = Cad.FileNamePattern.Default;

        [Category("1. In PDF"), DisplayName("Gộp 1 tệp")]
        [Description("Có: gộp mọi tờ vào một tệp PDF nhiều trang. Không: mỗi tờ một tệp.")]
        public bool CombineToOneFile { get; set; } = true;

        [Category("1. In PDF"), DisplayName("Mở thư mục sau khi in")]
        [Description("Mở thư mục chứa tệp PDF khi in xong.")]
        public bool OpenFolderAfterPlot { get; set; } = true;

        [Category("1. In PDF"), DisplayName("Thứ tự khung trong Model")]
        [Description("Rows: theo hàng (trên xuống, trái sang). Columns: theo cột (trái sang, trên xuống).")]
        public SheetOrder ModelSheetOrder { get; set; } = SheetOrder.Rows;

        [Category("1. In PDF"), DisplayName("Tên block khung in (Model)")]
        [Description("Mẫu tên block khung tên dùng khi in theo khung trong Model (* ?, ngăn bằng dấu phẩy). Để trống = dùng \"Tên block khung tên\" ở nhóm 2.")]
        public string PlotFrameNames { get; set; } = string.Empty;

        [Category("2. Khung tên"), DisplayName("Tên block khung tên")]
        [Description("Mẫu tên block khung tên, dùng ký tự đại diện * và ?, nhiều mẫu ngăn bằng dấu phẩy. Ví dụ: KHUNG*,KT_A?. Để trống = mọi block có thuộc tính.")]
        public string TitleBlockNames { get; set; } = string.Empty;

        [Category("2. Khung tên"), DisplayName("Mẫu số tờ")]
        [Description("Định dạng khi đánh số tờ: {0} = số tờ, {1} = tổng số tờ. Ví dụ {0:00}/{1:00} → 03/12.")]
        public string SheetNumberFormat { get; set; } = "{0:00}/{1:00}";

        /// <summary>Mẫu ô chữ cho khung tên XREF/không thuộc tính (lập bằng YT_KHUNGTEN_MAU).</summary>
        [Browsable(false)]
        public List<TextFrameTemplate> TextTemplates { get; set; } = new List<TextFrameTemplate>();

        /// <summary>Mẫu ô chữ của khung tên có tên này (không phân biệt hoa thường), null nếu chưa có.</summary>
        public TextFrameTemplate? FindTextTemplate(string frameName) =>
            (TextTemplates ?? new List<TextFrameTemplate>()).FirstOrDefault(t => string.Equals(t.FrameName, frameName, StringComparison.OrdinalIgnoreCase));

        /// <summary>Thêm hoặc thay mẫu cùng tên khung.</summary>
        public void SetTextTemplate(TextFrameTemplate template)
        {
            if (TextTemplates == null) TextTemplates = new List<TextFrameTemplate>();
            TextTemplates.RemoveAll(t => string.Equals(t.FrameName, template.FrameName, StringComparison.OrdinalIgnoreCase));
            TextTemplates.Add(template);
        }

        /// <summary>Đường dẫn tệp cài đặt của người dùng.</summary>
        public static string DefaultPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YFaster", FileName);

        /// <summary>Đọc từ tệp; tệp thiếu hoặc hỏng → giá trị mặc định (lỗi trả qua <paramref name="error"/>).</summary>
        public static CadSettings Load(string path, out string? error)
        {
            error = null;
            try
            {
                if (!File.Exists(path)) return new CadSettings();
                var s = JsonDto.Deserialize<CadSettings>(File.ReadAllText(path, Encoding.UTF8)) ?? new CadSettings();
                s.Normalize();
                return s;
            }
            catch (Exception ex)
            {
                error = "Tệp cài đặt " + path + " bị lỗi, dùng giá trị mặc định: " + ex.Message;
                return new CadSettings();
            }
        }

        public static CadSettings Load() => Load(DefaultPath, out _);

        public void Save(string path)
        {
            Normalize();
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string json = JsonDto.Serialize(this, true);
            // Tệp cũ đang hỏng: giữ một bản .bak trước khi ghi đè, để không mất hẳn mẫu ô chữ
            Load(path, out var oldError);
            if (oldError != null && File.Exists(path)) File.Copy(path, path + ".bak", true);
            string temp = path + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        /// <summary>
        /// Lưu từ form cài đặt/in PDF: mẫu ô chữ không hiện trên các form này nên luôn giữ bản đang có trong tệp
        /// (kể cả khi bấm "Mặc định", hoặc khi mẫu vừa được lập ở cửa sổ AutoCAD khác).
        /// </summary>
        public void SaveKeepingTemplates(string path)
        {
            if (File.Exists(path))
            {
                var disk = Load(path, out var error);
                if (error == null) TextTemplates = disk.TextTemplates;
            }
            Save(path);
        }

        public void Save() => Save(DefaultPath);

        /// <summary>Mẫu tên block khung khi in theo Model: PlotFrameNames, trống thì TitleBlockNames.</summary>
        public string EffectivePlotFrameNames => string.IsNullOrWhiteSpace(PlotFrameNames) ? TitleBlockNames : PlotFrameNames;

        /// <summary>Bản sao độc lập (form sửa trên bản sao, Hủy thì bỏ).</summary>
        public CadSettings Clone() => JsonDto.Deserialize<CadSettings>(JsonDto.Serialize(this, false));

        /// <summary>Thay chuỗi null/rỗng bắt buộc bằng mặc định.</summary>
        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(PdfDevice)) PdfDevice = DefaultDevice;
            if (string.IsNullOrWhiteSpace(PlotStyle)) PlotStyle = DefaultStyleSheet;
            if (string.IsNullOrWhiteSpace(DefaultPaper)) DefaultPaper = "A3";
            if (string.IsNullOrWhiteSpace(FileNamePattern)) FileNamePattern = Cad.FileNamePattern.Default;
            if (string.IsNullOrWhiteSpace(SheetNumberFormat)) SheetNumberFormat = "{0:00}/{1:00}";
            OutputFolder = (OutputFolder ?? string.Empty).Trim();
            TitleBlockNames = (TitleBlockNames ?? string.Empty).Trim();
            PlotFrameNames = (PlotFrameNames ?? string.Empty).Trim();
            PdfDevice = PdfDevice.Trim();
            PlotStyle = PlotStyle.Trim();
            if (TextTemplates == null) TextTemplates = new List<TextFrameTemplate>();
        }
    }
}
