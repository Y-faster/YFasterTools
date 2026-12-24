using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using YFaster.AutoCAD.Infrastructure;
using YFaster.Core.CapDien;
using YFaster.Core.Json;

namespace YFaster.AutoCAD.CapDien
{
    /// <summary>Loại cáp theo layer, layer hào và dung sai, nhớ giữa các phiên. Dự phòng k, a KHÔNG nhớ (mặc định 0, Yan chốt 22/12/2026).</summary>
    public sealed class CableSettings
    {
        public List<CableLayerSpec> Layers { get; set; } = new List<CableLayerSpec>();
        public List<string> TrenchLayers { get; set; } = new List<string>();
        public double Tolerance { get; set; } = 0.5;
    }

    /// <summary>Khai báo của nhóm Cấp điện lưu trên máy: %LOCALAPPDATA%\YFaster\cd-thiet-bi.json và cd-cap.json.</summary>
    public static class CdStore
    {
        private static string Dir => Path.GetDirectoryName(StandardsProvider.OverridePath) ?? string.Empty;

        public static string DevicePath => Path.Combine(Dir, "cd-thiet-bi.json");

        public static string CablePath => Path.Combine(Dir, "cd-cap.json");

        internal sealed class DeviceFile
        {
            public List<CdDevice> Items { get; set; } = new List<CdDevice>();
        }

        public static List<CdDevice> Devices()
            => TryLoad(DevicePath, out DeviceFile f) ? (f.Items ?? new List<CdDevice>()).Where(d => d != null && !string.IsNullOrWhiteSpace(d.BlockName)).ToList() : new List<CdDevice>();

        /// <summary>false = không ghi được, hoặc tệp cũ hỏng nên không ghi đè (tránh mất khai báo).</summary>
        public static bool SaveDevices(IEnumerable<CdDevice> items) => Save(DevicePath, new DeviceFile { Items = items.ToList() });

        public static CableSettings Cable()
        {
            var s = TryLoad(CablePath, out CableSettings f) ? f : new CableSettings();
            s.Layers = (s.Layers ?? new List<CableLayerSpec>()).Where(l => l?.Spec != null && !string.IsNullOrWhiteSpace(l.Layer)).ToList();
            s.TrenchLayers ??= new List<string>();
            if (!(s.Tolerance > 0)) s.Tolerance = 0.5;
            return s;
        }

        public static bool SaveCable(CableSettings s) => Save(CablePath, s);

        /// <summary>false = tệp có nhưng không đọc được (khác với chưa có tệp).</summary>
        private static bool TryLoad<T>(string path, out T value) where T : class, new()
        {
            value = new T();
            try
            {
                if (File.Exists(path)) value = JsonDto.Deserialize<T>(File.ReadAllText(path)) ?? new T();
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Không đọc được " + path, ex);
                return false;
            }
        }

        private static bool Save<T>(string path, T value) where T : class, new()
        {
            if (!TryLoad(path, out T _)) return false;
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(path, JsonDto.Serialize(value), new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Không lưu được " + path, ex);
                return false;
            }
        }
    }
}
