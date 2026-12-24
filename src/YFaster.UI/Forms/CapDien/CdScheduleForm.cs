using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using YFaster.Core.CapDien;
using YFaster.UI.Forms.ThoatNuoc;

namespace YFaster.UI.Forms.CapDien
{
    /// <summary>Hộp thoại không modal của YT_CD_THONGKE.</summary>
    public sealed class CdScheduleForm : CdFormBase
    {
        private readonly RadioButton _all, _picked;
        private readonly Label _pickedText;
        private readonly NumericUpDown _route;
        private readonly CheckBox _cable;
        private List<string> _handles = new List<string>();

        public event Action<DeviceScheduleInput>? RunRequested;
        public event Action? PickRequested;
        public event Action? DevicesRequested;
        public event Action? CableRequested;

        /// <param name="hasRoutes">Có Civil 3D để tra tuyến, lý trình.</param>
        public CdScheduleForm(DeviceScheduleInput last, bool hasRoutes) : base("Thống kê thiết bị điện (YT_CD_THONGKE)", 620, 390)
        {
            _all = Radio("Mọi block trong Model Space", true);
            _picked = Radio("Chỉ các block đã chọn", false);
            _pickedText = TnFormKit.Label("(chưa chọn)", true);
            _picked.CheckedChanged += (s, e) => { if (_picked.Checked && _handles.Count == 0) PickRequested?.Invoke(); };

            var route = TnFormKit.Grid(2);
            _route = TnFormKit.Number((decimal)last.MaxRouteDistance, 0, 1000, 1, 5);
            _route.Enabled = hasRoutes;
            route.Controls.Add(TnFormKit.Label("Cách tim tuyến không quá (m):"), 0, 0);
            route.Controls.Add(_route, 1, 0);
            var note = TnFormKit.Label(hasRoutes ? "Cột do YT_CD_COT rải dùng tuyến đã ghi. Đèn, tủ và block khác lấy tuyến gần nhất. 0 = không tra tuyến."
                                                 : "Chỉ có trong Civil 3D. AutoCAD thuần chỉ ghi lý trình của cột do YT_CD_COT rải.", true);
            route.Controls.Add(note, 0, 1);
            route.SetColumnSpan(note, 2);

            _cable = TnFormKit.Check("Kèm bảng cáp, theo khai báo và dự phòng đang dùng ở YT_CD_CAP", last.IncludeCables);

            var run = Button("Thống kê", Run, true);
            AcceptButton = run;
            Build(new Control[]
            {
                TnFormKit.Group("Phạm vi", Row(_all, _picked, Button("Chọn...", () => PickRequested?.Invoke()), _pickedText)),
                TnFormKit.Group("Tuyến và lý trình", route),
                TnFormKit.Group("Cáp", Row(_cable, Button("Mở YT_CD_CAP...", () => CableRequested?.Invoke()))),
            }, run, Button("Khai báo thiết bị...", () => DevicesRequested?.Invoke()));
        }

        /// <summary>Các block người dùng vừa chọn.</summary>
        public void SetPicked(IReadOnlyList<string>? handles)
        {
            if (IsDisposed) return;
            if (handles != null && handles.Count > 0) _handles = handles.ToList();
            _pickedText.Text = _handles.Count == 0 ? "(chưa chọn)" : "(" + _handles.Count + " block)";
            if (_handles.Count > 0) _picked.Checked = true;
            else _all.Checked = true;
        }

        private void Run()
        {
            if (_picked.Checked && _handles.Count == 0) { SetStatus("Chưa chọn block nào."); return; }
            SetStatus("Đang đọc bản vẽ...");
            RunRequested?.Invoke(new DeviceScheduleInput
            {
                Handles = _picked.Checked ? _handles.ToList() : new List<string>(), MaxRouteDistance = (double)_route.Value, IncludeCables = _cable.Checked,
            });
        }
    }
}
