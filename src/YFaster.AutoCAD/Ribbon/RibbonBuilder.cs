using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Windows;
using YFaster.AutoCAD.Commands;
using YFaster.AutoCAD.Infrastructure;
using YFaster.Core;
using YFaster.UI.Icons;
using DrawingBitmap = System.Drawing.Bitmap;
using DrawingImageFormat = System.Drawing.Imaging.ImageFormat;
// Bật cả WPF và WinForms -> "Orientation" nhập nhằng; Ribbon AdWindows dùng bản WPF.
using WpfOrientation = System.Windows.Controls.Orientation;

namespace YFaster.AutoCAD.Ribbon
{
    /// <summary>
    /// Dựng 2 tab "YT Civil 3D" và "YT CAD" theo <see cref="RibbonLayout.Build"/> từ danh mục lệnh.
    /// Tab Civil 3D chỉ có khi Civil 3D đã nạp; panel không có lệnh bị ẩn.
    /// </summary>
    internal static class RibbonBuilder
    {
        /// <summary>Id tab duy nhất của v0.1; xóa khi dựng lại để không còn tab cũ.</summary>
        private const string LegacyTabId = "YFASTER_TAB";

        private static bool _waitingForRibbon;

        /// <summary>Cache ảnh theo (glyph, màu, cỡ): tránh vẽ lại mỗi lần dựng Ribbon.</summary>
        private static readonly Dictionary<string, ImageSource> ImageCache = new Dictionary<string, ImageSource>(StringComparer.Ordinal);

        /// <summary>Dựng tab nếu Ribbon đã sẵn sàng, nếu không thì chờ sự kiện ItemInitialized.</summary>
        public static void EnsureRibbon()
        {
            if (ComponentManager.Ribbon != null)
            {
                Rebuild();
                return;
            }
            if (_waitingForRibbon) return;
            _waitingForRibbon = true;
            ComponentManager.ItemInitialized += OnItemInitialized;
        }

        private static void OnItemInitialized(object? sender, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon == null) return;
            ComponentManager.ItemInitialized -= OnItemInitialized;
            _waitingForRibbon = false;
            Rebuild();
        }

        public static void Rebuild()
        {
            var ribbon = ComponentManager.Ribbon;
            if (ribbon == null) return;
            try
            {
                // Xóa tab cũ (cả tab v0.1) trước khi dựng lại
                foreach (var id in new[] { DisciplineInfo.TabId(RibbonTabKind.Civil3D), DisciplineInfo.TabId(RibbonTabKind.Cad), LegacyTabId })
                {
                    RibbonTab? old;
                    while ((old = ribbon.FindTab(id)) != null)
                        ribbon.Tabs.Remove(old);
                }

                foreach (var layout in RibbonLayout.Build(CommandCatalog.Discover(), Civil3DLoader.IsLoaded))
                {
                    var tab = new RibbonTab { Title = layout.Title, Id = layout.Id };
                    foreach (var p in layout.Panels)
                        tab.Panels.Add(BuildPanel(layout.Id, p.Info, p.Commands));
                    ribbon.Tabs.Add(tab);
                }
            }
            catch (System.Exception ex)
            {
                Log.Error("Không dựng được Ribbon", ex);
            }
        }

        private static RibbonPanel BuildPanel(string tabId, DisciplineInfo info, IReadOnlyList<CommandDescriptor> commands)
        {
            var source = new RibbonPanelSource { Title = info.Title, Id = tabId + "_" + info.Discipline };

            RibbonRowPanel? smallStack = null;
            int smallCount = 0;
            foreach (var c in commands)
            {
                var btn = CreateButton(c, info);
                if (c.Meta.Large)
                {
                    smallStack = null;
                    source.Items.Add(btn);
                }
                else
                {
                    // Nút nhỏ xếp tối đa 3 hàng trong một cột
                    if (smallStack == null || smallCount >= 3)
                    {
                        smallStack = new RibbonRowPanel();
                        smallCount = 0;
                        source.Items.Add(smallStack);
                    }
                    else
                    {
                        smallStack.Items.Add(new RibbonRowBreak());
                    }
                    smallStack.Items.Add(btn);
                    smallCount++;
                }
            }
            return new RibbonPanel { Source = source };
        }

        private static RibbonButton CreateButton(CommandDescriptor c, DisciplineInfo info)
        {
            var m = c.Meta;
            return new RibbonButton
            {
                Id = "YT_BTN_" + c.GlobalName,
                Text = m.Large ? m.Label : m.Label.Replace("\n", " "),
                ShowText = true,
                ShowImage = true,
                Size = m.Large ? RibbonItemSize.Large : RibbonItemSize.Standard,
                Orientation = m.Large ? WpfOrientation.Vertical : WpfOrientation.Horizontal,
                Image = GetImage(m.Glyph, info.ColorHex, 16),
                LargeImage = GetImage(m.Glyph, info.ColorHex, 32),
                CommandParameter = c.Macro,
                CommandHandler = RibbonCommandHandler.Instance,
                ToolTip = new RibbonToolTip
                {
                    Title = m.TooltipTitle ?? m.Label.Replace("\n", " "),
                    Content = m.Tooltip ?? m.EffectiveDescription,
                    Command = c.GlobalName,
                },
            };
        }

        private static ImageSource? GetImage(string glyph, string colorHex, int size)
        {
            var key = glyph + "|" + colorHex + "|" + size;
            if (ImageCache.TryGetValue(key, out var cached)) return cached;
            try
            {
                using (var bmp = IconFactory.Create(glyph, colorHex, size))
                {
                    var img = ToImageSource(bmp);
                    ImageCache[key] = img;
                    return img;
                }
            }
            catch (System.Exception ex)
            {
                // Lỗi vẽ icon không được làm mất nút: hiện nút không ảnh.
                Log.Error("Không tạo được icon '" + glyph + "'", ex);
                return null;
            }
        }

        /// <summary>Chuyển Bitmap GDI+ sang ImageSource WPF qua PNG trong bộ nhớ (giữ kênh alpha).</summary>
        internal static ImageSource ToImageSource(DrawingBitmap bitmap)
        {
            if (bitmap == null) throw new ArgumentNullException(nameof(bitmap));
            using (var ms = new MemoryStream())
            {
                bitmap.Save(ms, DrawingImageFormat.Png);
                ms.Position = 0;
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad; // đọc hết luồng ngay để đóng MemoryStream được
                img.StreamSource = ms;
                img.EndInit();
                img.Freeze();
                return img;
            }
        }
    }
}
