using System;
using System.Collections.Generic;
using System.IO;
using YFaster.Core.Standards;

namespace YFaster.AutoCAD.Infrastructure
{
    /// <summary>
    /// Nạp ngưỡng tiêu chuẩn: Contents/Resources/standards.vi.json trong bundle, ghi đè bởi
    /// %LOCALAPPDATA%\YFaster\standards.override.json (nếu có, để đơn vị tự nhập giá trị đã đối chiếu).
    /// </summary>
    public static class StandardsProvider
    {
        private static StandardsConfig? _cached;

        public static string OverridePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YFaster", "standards.override.json");

        public static StandardsConfig? Load()
        {
            if (_cached != null) return _cached;
            try
            {
                // DLL nằm ở <bundle>/Contents/Windows/R25/ → file ở <bundle>/Contents/Resources/
                string dir = Path.GetDirectoryName(typeof(StandardsProvider).Assembly.Location) ?? string.Empty;
                string def = Path.GetFullPath(Path.Combine(dir, "..", "..", "Resources", "standards.vi.json"));
                if (!File.Exists(def)) return null;
                _cached = StandardsConfig.LoadFiles(def, OverridePath);
                return _cached;
            }
            catch (Exception ex)
            {
                Log.Error("Không nạp được standards.vi.json", ex);
                return null;
            }
        }

        /// <summary>Giá trị ngưỡng nếu đã nhập; null nếu thiếu file/mã/giá trị. Cảnh báo (chưa đối chiếu...) thêm vào warnings.</summary>
        public static double? TryGetValue(string id, ICollection<string> warnings)
        {
            var cfg = Load();
            if (cfg == null)
            {
                warnings.Add("Không có tệp ngưỡng tiêu chuẩn standards.vi.json trong bundle.");
                return null;
            }
            try
            {
                return cfg.GetValue(id, warnings);
            }
            catch (StandardsException ex)
            {
                warnings.Add(ex.Message);
                return null;
            }
        }
    }
}
