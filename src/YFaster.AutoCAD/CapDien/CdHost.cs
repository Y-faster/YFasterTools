using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using YFaster.AutoCAD.Infrastructure;
using YFaster.Core.Services;
using YFaster.UI.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace YFaster.AutoCAD.CapDien
{
    /// <summary>
    /// Gắn hộp thoại không modal của nhóm Cấp điện với bản vẽ đã mở nó: đóng bản vẽ thì đóng hộp thoại; thao tác chỉ chạy khi bản vẽ đó đang
    /// hiện hành; thao tác ghi và thao tác chọn trên bản vẽ chạy trong ngữ cảnh lệnh để là một nhóm Undo.
    /// Mở cửa sổ qua <see cref="UiHost"/> chung; lớp này thêm phần gắn với một bản vẽ mà UiHost chưa có.
    /// </summary>
    public sealed class CdHost
    {
        private readonly Form _owner;

        public CdHost(Document doc, Form owner)
        {
            Document = doc;
            _owner = owner;
            owner.Tag = this;
            DocumentCollectionEventHandler onClose = (s, e) =>
            {
                if (e.Document == doc && !owner.IsDisposed) owner.Close();
            };
            AcApp.DocumentManager.DocumentToBeDestroyed += onClose;
            owner.FormClosed += (s, e) => AcApp.DocumentManager.DocumentToBeDestroyed -= onClose;
        }

        public Document Document { get; }

        public string Name => Path.GetFileName(Document.Name);

        /// <summary>Bản vẽ của hộp thoại có đang hiện hành không; không thì báo người dùng.</summary>
        public bool EnsureActive()
        {
            if (AcApp.DocumentManager.MdiActiveDocument == Document) return true;
            MessageBox.Show(_owner, "Hộp thoại đang làm việc với bản vẽ " + Name + ". Chuyển về bản vẽ đó, hoặc đóng hộp thoại rồi gọi lại lệnh trên bản vẽ đang mở.",
                            "YFaster", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        /// <summary>Phóng màn hình tới điểm (x, y) WCS, khung cao <paramref name="size"/> m.</summary>
        public void ZoomTo(double x, double y, double size = 40)
        {
            if (!EnsureActive()) return;
            var ed = Document.Editor;
            try
            {
                using (Document.LockDocument())
                using (var view = ed.GetCurrentView())
                {
                    var wcsToDcs = (Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target)
                                    * Matrix3d.Displacement(view.Target - Point3d.Origin)
                                    * Matrix3d.PlaneToWorld(view.ViewDirection)).Inverse();
                    var c = new Point3d(x, y, 0).TransformBy(wcsToDcs);
                    double ratio = view.Width / Math.Max(view.Height, 1e-9);
                    view.CenterPoint = new Point2d(c.X, c.Y);
                    view.Height = size;
                    view.Width = size * ratio;
                    ed.SetCurrentView(view);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Cấp điện: phóng tới đối tượng thất bại", ex);
            }
        }

        /// <summary>Chạy <paramref name="work"/> trong ngữ cảnh lệnh của bản vẽ; <paramref name="done"/> luôn được gọi đúng một lần (null khi lỗi).</summary>
        public void InCommandContext<T>(Func<T?> work, Action<T?> done) where T : class
        {
            if (!EnsureActive()) { done(null); return; }
            bool called = false;
            void Finish(T? result)
            {
                if (called) return;
                called = true;
                try { done(result); }
                catch (Exception ex) { Log.Error("Cấp điện: cập nhật hộp thoại sau thao tác thất bại", ex); }
            }
            try
            {
                _ = AcApp.DocumentManager.ExecuteInCommandContextAsync(_ =>
                {
                    T? result = null;
                    try { result = work(); }
                    catch (Exception ex)
                    {
                        Log.Error("Cấp điện: thao tác từ hộp thoại thất bại", ex);
                        Document.Editor.WriteMessage("\n[YFaster] Lỗi: " + ex.Message);
                    }
                    Finish(result);
                    return Task.CompletedTask;
                }, null);
            }
            catch (Exception ex)
            {
                // AutoCAD đang chạy lệnh khác (ngữ cảnh lệnh không sẵn sàng)
                Log.Error("Cấp điện: không vào được ngữ cảnh lệnh", ex);
                MessageBox.Show(_owner, "AutoCAD đang bận lệnh khác. Nhấn Esc trên bản vẽ để kết thúc lệnh rồi bấm lại.\n" + ex.Message, "YFaster",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                Finish(null);
            }
        }

        /// <summary>Hộp thoại của lệnh đang mở: cùng bản vẽ thì đưa lên trước (trả true); khác bản vẽ thì đóng để mở lại cho bản vẽ hiện hành.</summary>
        public static bool Reuse(Form? form, Document doc)
        {
            if (form == null || form.IsDisposed) return false;
            if (form.Tag is CdHost h && h.Document == doc)
            {
                form.WindowState = FormWindowState.Normal;
                form.Activate();
                return true;
            }
            form.Close();
            return false;
        }

        /// <summary>Mở hộp thoại không modal qua <see cref="UiHost"/> và nhớ vào <paramref name="slot"/>. Gọi sau <see cref="Reuse"/>.</summary>
        public static void Track<T>(ref Form? slot, T form) where T : Form => slot = UiHost.ShowModeless(() => form);

        /// <summary>
        /// Hiện bảng kết quả không modal; bảng cũ của cùng lệnh đóng lại (tránh chồng nhiều cửa sổ).
        /// Không qua UiHost: UiHost giữ mỗi lớp form một cửa sổ, còn TableResultForm dùng chung cho nhiều lệnh.
        /// </summary>
        public static void ShowResult(ref Form? slot, TableResultForm form)
        {
            if (slot != null && !slot.IsDisposed) slot.Close();
            slot = form;
            AcApp.ShowModelessDialog(form);
        }

        /// <summary>Chạy và in lỗi ra dòng lệnh; lỗi → null.</summary>
        public static T? RunSafe<T>(Editor ed, string command, Func<T> run) where T : class
        {
            try
            {
                return run();
            }
            catch (ServiceException ex)
            {
                ed.WriteMessage("\n[YFaster] " + ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(command + " thất bại", ex);
                ed.WriteMessage("\n[YFaster] " + command + " lỗi: " + ex.Message);
            }
            return null;
        }
    }
}
