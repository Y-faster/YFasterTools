using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using YFaster.AutoCAD.Infrastructure;
using YFaster.AutoCAD.Services;
using YFaster.Civil3D.Common;
using YFaster.Core;
using YFaster.Core.Export;
using YFaster.Core.Geometry;
using YFaster.Core.SanNen;
using YFaster.Core.Services;
using YFaster.UI.Controls;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(YFaster.Civil3D.SanNen.SanNenPalette))]

namespace YFaster.Civil3D.SanNen
{
    /// <summary>YT_SN_QUANLY: bảng điều khiển San nền neo cạnh màn hình (PaletteSet, nội dung WinForms).</summary>
    public sealed class SanNenPalette
    {
        private static PaletteSet? _ps;
        private static SanNenPanel? _panel;
        private static TableData? _pendingTable;
        private static double _pendingHeight = 2.5;

        [CommandMethod("YT_SN_QUANLY")]
        [RibbonCommand(Discipline.SanNen, "Bảng điều khiển\nSan nền", Glyph = "☰", Order = 1,
            TooltipTitle = "Bảng điều khiển San nền",
            Tooltip = "Mở bảng neo cạnh màn hình: danh sách lô, lưới, tính khối lượng nhiều lô, bảng tổng hợp, xuất Excel, chèn bảng vào CAD.",
            Description = "Mở bảng điều khiển San nền (không chặn bản vẽ) với các tab Lô đất, Lưới, Tính toán, Bảng & xuất. Các nút gọi "
                + "YT_SN_LO, YT_SN_LUOI, YT_SN_KHOILUONG, YT_SN_TINHLAI. Chỉ mở giao diện, không tự sửa bản vẽ.",
            Access = CommandAccess.ReadOnly)]
        public void QuanLy()
        {
            if (_ps == null)
            {
                _panel = new SanNenPanel(new Host());
                _ps = new PaletteSet("YFaster – San nền", new Guid("6F0B7E52-3C1A-4C7E-9B57-2E5A9C4D1F10"))
                {
                    Style = PaletteSetStyles.ShowPropertiesMenu | PaletteSetStyles.ShowAutoHideButton | PaletteSetStyles.ShowCloseButton,
                    MinimumSize = new System.Drawing.Size(340, 420),
                };
                _ps.Add("San nền", _panel);
                AcApp.DocumentManager.DocumentActivated += (s, e) =>
                {
                    try
                    {
                        _panel?.OnDocumentChanged();
                    }
                    catch (System.Exception ex)
                    {
                        Log.Error("YT_SN_QUANLY: đọc lại khi đổi bản vẽ thất bại", ex);
                    }
                };
                HookCommandEnded(AcApp.DocumentManager.MdiActiveDocument);
                AcApp.DocumentManager.DocumentCreated += (s, e) => HookCommandEnded(e.Document);
            }
            _ps.Visible = true;
            _panel?.RefreshSite();
        }

        private static void HookCommandEnded(Document? doc)
        {
            if (doc == null) return;
            doc.CommandEnded += (s, e) =>
            {
                if (!e.GlobalCommandName.StartsWith("YT_SN_", StringComparison.OrdinalIgnoreCase) || _ps == null || !_ps.Visible) return;
                try
                {
                    _panel?.RefreshSite();
                }
                catch (System.Exception ex)
                {
                    Log.Error("YT_SN_QUANLY: đọc lại sau lệnh thất bại", ex);
                }
            };
        }

        /// <summary>Lệnh nội bộ: chèn bảng do bảng điều khiển yêu cầu (cần ngữ cảnh lệnh để hỏi điểm chèn).</summary>
        [CommandMethod("YT_SN_CHENBANG")]
        public void ChenBang()
        {
            var t = _pendingTable;
            _pendingTable = null;
            if (t == null) return;
            CadTableWriter.PromptAndInsert(t, _pendingHeight, SanNenDraw.LayerTable);
        }

        private sealed class Host : ISanNenPanelHost
        {
            public SanNenSite? LoadSite()
            {
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                return doc == null ? null : LotCommands.LoadSite(doc.Database);
            }

            public IReadOnlyDictionary<string, IReadOnlyList<Pt2>> LotBoundaries()
            {
                var res = new Dictionary<string, IReadOnlyList<Pt2>>(StringComparer.OrdinalIgnoreCase);
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc == null) return res;
                var site = LotCommands.LoadSite(doc.Database);
                using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var l in site.Lots) // lô đọc lỗi bị bỏ: bảng điều khiển ghi "Không đọc được ranh"
                    {
                        try
                        {
                            res[l.Name] = DrawingHelpers.ReadClosedBoundary(tr, DrawingHelpers.FromHandle(doc.Database, l.BoundaryHandle, "ranh lô " + l.Name));
                        }
                        catch (System.Exception)
                        {
                            // ranh đã bị xóa hoặc không khép kín: bỏ qua trong hình xem trước
                        }
                    }
                    tr.Commit();
                }
                return res;
            }

            public IReadOnlyList<string> SurfaceNames()
            {
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc == null) return new List<string>();
                using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    var names = CivilHelpers.SurfaceNames(doc.Database, tr);
                    tr.Commit();
                    return names;
                }
            }

            public GridSetupResult? SetupGrid(GridSetupInput input)
            {
                try
                {
                    var res = ServiceRunner.Run(new GridSetupService(), input);
                    AcApp.DocumentManager.MdiActiveDocument?.Editor.Regen();
                    return res;
                }
                catch (ServiceException ex)
                {
                    MessageBox.Show(ex.Message, "San nền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
                catch (System.Exception ex)
                {
                    Log.Error("YT_SN_QUANLY: thiết lập lưới thất bại", ex);
                    MessageBox.Show("Lỗi: " + ex.Message, "San nền", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return null;
                }
            }

            public void SendCommand(string commandLine)
            {
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                doc?.SendStringToExecute("\x03\x03" + commandLine, true, false, true);
            }

            public void ZoomLot(string lotName)
            {
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                try
                {
                    var site = LotCommands.LoadSite(doc.Database);
                    var lot = site.FindLot(lotName);
                    if (lot == null) return;
                    System.Collections.Generic.List<Pt2> b;
                    using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                        b = DrawingHelpers.ReadClosedBoundary(tr, DrawingHelpers.FromHandle(doc.Database, lot.BoundaryHandle, "ranh lô"));
                    double minX = b.Min(p => p.X), maxX = b.Max(p => p.X), minY = b.Min(p => p.Y), maxY = b.Max(p => p.Y);
                    double m = Math.Max(maxX - minX, maxY - minY) * 0.05;
                    string P(double x, double y) => x.ToString("0.###", CultureInfo.InvariantCulture) + "," + y.ToString("0.###", CultureInfo.InvariantCulture);
                    SendCommand("_.ZOOM _W " + P(minX - m, minY - m) + " " + P(maxX + m, maxY + m) + " ");
                }
                catch (System.Exception ex)
                {
                    MessageBox.Show("Không phóng tới lô được: " + ex.Message, "San nền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            public bool DeleteLot(string lotName)
            {
                try
                {
                    ServiceRunner.Run(new LotEditService(), new LotEditInput { Action = LotAction.Xoa, Lot = new SanNenLot { Name = lotName } });
                    return true;
                }
                catch (System.Exception ex)
                {
                    MessageBox.Show(ex.Message, "San nền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }

            public int? PickColor(int current)
            {
                try
                {
                    var dlg = new Autodesk.AutoCAD.Windows.ColorDialog
                    {
                        Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci,
                            (short)Math.Max(1, Math.Min(255, current))),
                        IncludeByBlockByLayer = false,
                    };
                    dlg.SetDialogTabs(Autodesk.AutoCAD.Windows.ColorDialog.ColorTabs.ACITab); // chỉ chỉ số màu (block lưu ACI)
                    if (dlg.ShowDialog() != DialogResult.OK) return null;
                    var c = dlg.Color;
                    return c.IsByAci && c.ColorIndex >= 1 && c.ColorIndex <= 255 ? c.ColorIndex : (int?)null;
                }
                catch (System.Exception ex)
                {
                    Log.Error("YT_SN_QUANLY: hộp chọn màu", ex);
                    return null;
                }
            }

            public DisplayResult? ApplyDisplay(DisplayInput input)
            {
                try
                {
                    var res = ServiceRunner.Run(new DisplayService(), input);
                    AcApp.DocumentManager.MdiActiveDocument?.Editor.Regen();
                    return res;
                }
                catch (ServiceException ex)
                {
                    MessageBox.Show(ex.Message, "San nền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
                catch (System.Exception ex)
                {
                    Log.Error("YT_SN_QUANLY: đổi hiển thị thất bại", ex);
                    MessageBox.Show("Lỗi: " + ex.Message, "San nền", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return null;
                }
            }

            public MultiLotResult? Compute(MultiLotInput input)
            {
                try
                {
                    var res = ServiceRunner.Run(new MultiLotVolumeService(), input);
                    AcApp.DocumentManager.MdiActiveDocument?.Editor.Regen();
                    return res;
                }
                catch (ServiceException ex)
                {
                    MessageBox.Show(ex.Message, "San nền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
                catch (System.Exception ex)
                {
                    Log.Error("YT_SN_QUANLY: tính khối lượng thất bại", ex);
                    MessageBox.Show("Lỗi: " + ex.Message, "San nền", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return null;
                }
            }

            public void InsertTable(TableData table, double textHeight)
            {
                _pendingTable = table;
                _pendingHeight = textHeight;
                SendCommand("YT_SN_CHENBANG\n");
            }
        }
    }
}
