using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using Autodesk.Windows;
using YFaster.AutoCAD.Commands;
using YFaster.AutoCAD.Infrastructure;
using YFaster.Core;
using YFaster.UI.Icons;

namespace YFaster.AutoCAD.Ribbon
{
    /// <summary>Dựng tab "YFaster" với các panel chuyên ngành từ danh mục lệnh.</summary>
    internal static class RibbonBuilder
    {
        public const string TabId = "YFASTER_TAB";
        public const string TabTitle = "YFaster";

        private static bool _waitingForRibbon;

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
                // TẠM (hợp đồng GĐ0): dựng mỗi tab từ RibbonLayout.Build. Agent Lập trình AutoCAD hoàn thiện.
                foreach (var kind in new[] { RibbonTabKind.Civil3D, RibbonTabKind.Cad })
                {
                    var old = ribbon.FindTab(DisciplineInfo.TabId(kind));
                    if (old != null) ribbon.Tabs.Remove(old);
                }
                foreach (var layout in RibbonLayout.Build(CommandCatalog.Discover(), Civil3DLoader.IsLoaded))
                {
                    var tab = new RibbonTab { Title = layout.Title, Id = layout.Id };
                    foreach (var p in layout.Panels)
                        tab.Panels.Add(BuildPanel(p.Info, p.Commands));
                    ribbon.Tabs.Add(tab);
                }
            }
            catch (System.Exception ex)
            {
                Log.Error("Không dựng được Ribbon", ex);
            }
        }

        private static RibbonPanel BuildPanel(DisciplineInfo info, IReadOnlyList<CommandDescriptor> commands)
        {
            var source = new RibbonPanelSource { Title = info.Title, Id = TabId + "_" + info.Discipline };
            if (commands.Count == 0)
            {
                // Panel trống vẫn hiện để người dùng thấy lộ trình; nút bị vô hiệu hóa.
                source.Items.Add(new RibbonButton
                {
                    Text = "Đang\nphát triển",
                    ShowText = true,
                    ShowImage = true,
                    Size = RibbonItemSize.Large,
                    Orientation = Orientation.Vertical,
                    LargeImage = IconFactory.Create("…", info.ColorHex, 32),
                    IsEnabled = false,
                });
                return new RibbonPanel { Source = source };
            }

            RibbonRowPanel? smallStack = null;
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
                    if (smallStack == null || smallStack.Items.Count(i => i is RibbonButton) >= 3)
                    {
                        smallStack = new RibbonRowPanel();
                        source.Items.Add(smallStack);
                    }
                    else
                    {
                        smallStack.Items.Add(new RibbonRowBreak());
                    }
                    smallStack.Items.Add(btn);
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
                Orientation = m.Large ? Orientation.Vertical : Orientation.Horizontal,
                Image = IconFactory.Create(m.Glyph, info.ColorHex, 16),
                LargeImage = IconFactory.Create(m.Glyph, info.ColorHex, 32),
                CommandParameter = c.Macro,
                CommandHandler = RibbonCommandHandler.Instance,
                ToolTip = new RibbonToolTip
                {
                    Title = m.TooltipTitle ?? m.Label.Replace("\n", " "),
                    Content = m.Tooltip ?? string.Empty,
                    Command = c.GlobalName,
                },
            };
        }
    }
}
