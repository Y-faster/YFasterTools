using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace YFaster.AutoCAD.Infrastructure
{
    /// <summary>
    /// Mở form YFaster theo quy ước chung (Yan 2026-12-17): KHÔNG modal, người dùng chuyển qua lại giữa form và AutoCAD/Civil 3D.
    /// </summary>
    /// <remarks>
    /// Form không modal chạy ngoài ngữ cảnh lệnh, nên mọi thao tác ĐỌC/SỬA bản vẽ từ nút trên form phải đi qua
    /// <see cref="RunOnDocument"/> (khóa tài liệu) và chọn đối tượng trên màn hình đi qua <see cref="Pick{T}"/>.
    /// </remarks>
    public static class UiHost
    {
        /// <summary>
        /// Mở form không modal. Mỗi lớp form chỉ một cửa sổ: gọi lại khi đang mở thì đưa cửa sổ cũ lên trước.
        /// </summary>
        public static T ShowModeless<T>(Func<T> create) where T : Form
        {
            if (create == null) throw new ArgumentNullException(nameof(create));
            HostInfo.ApplyThemeToUi();

            foreach (Form open in System.Windows.Forms.Application.OpenForms)
            {
                if (open is T existing && !existing.IsDisposed)
                {
                    if (existing.WindowState == FormWindowState.Minimized) existing.WindowState = FormWindowState.Normal;
                    existing.Activate();
                    return existing;
                }
            }

            var form = create();
            AcApp.ShowModelessDialog(form);
            return form;
        }

        /// <summary>
        /// Mở form không modal; khi người dùng đóng form bằng OK (form tự đặt DialogResult.OK rồi Close), gọi
        /// <paramref name="onOk"/> ngay lúc form đóng để lấy kết quả; thao tác nó trả về (nếu có) chạy trong ngữ cảnh lệnh
        /// của bản vẽ lúc mở form (khóa bản vẽ, một nhóm Undo, hỏi điểm trên dòng lệnh được).
        /// </summary>
        public static T ShowModeless<T>(Func<T> create, Func<T, Action?> onOk) where T : Form
        {
            if (create == null) throw new ArgumentNullException(nameof(create));
            if (onOk == null) throw new ArgumentNullException(nameof(onOk));
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            return ShowModeless(() => Hook(create()));

            T Hook(T f)
            {
                f.FormClosed += (s, e) =>
                {
                    if (f.DialogResult != DialogResult.OK) return;
                    Action? work;
                    try { work = onOk(f); }
                    catch (System.Exception ex) { Log.Error("Xử lý kết quả hộp thoại thất bại", ex); return; }
                    if (work != null && doc != null) RunInCommandContext(doc, null, work);
                };
                return f;
            }
        }

        /// <summary>Mở form không modal, cho phép nhiều cửa sổ cùng lớp (vd nhiều bảng kết quả để so sánh).</summary>
        public static void Show(Form form)
        {
            if (form == null) throw new ArgumentNullException(nameof(form));
            HostInfo.ApplyThemeToUi();
            AcApp.ShowModelessDialog(form);
        }

        /// <summary>Mở form không modal, đóng cửa sổ cùng lớp đang mở (kết quả lần chạy trước) để chỉ còn kết quả mới.</summary>
        public static void ShowReplacing<T>(T form) where T : Form
        {
            if (form == null) throw new ArgumentNullException(nameof(form));
            var old = new System.Collections.Generic.List<Form>();
            foreach (Form open in System.Windows.Forms.Application.OpenForms)
                if (open is T && !ReferenceEquals(open, form) && !open.IsDisposed) old.Add(open);
            foreach (var f in old) f.Close();
            Show(form);
        }

        /// <summary>
        /// Chạy <paramref name="work"/> trong ngữ cảnh lệnh của <paramref name="doc"/> (gọi từ nút của form không modal).
        /// Bản vẽ khác đang được chọn hoặc AutoCAD đang bận lệnh khác: báo và bỏ qua. Lỗi trong work được ghi log và dòng lệnh.
        /// </summary>
        public static void RunInCommandContext(Document doc, IWin32Window? owner, Action work)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (work == null) throw new ArgumentNullException(nameof(work));
            var dm = AcApp.DocumentManager;
            if (dm.MdiActiveDocument != doc)
            {
                MessageBox.Show(owner, "Hộp thoại này làm việc với bản vẽ " + System.IO.Path.GetFileName(doc.Name)
                    + ". Chuyển về bản vẽ đó rồi bấm lại.", "YFaster", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                _ = dm.ExecuteInCommandContextAsync(_ =>
                {
                    try
                    {
                        work();
                    }
                    catch (System.Exception ex)
                    {
                        Log.Error("Thao tác từ hộp thoại thất bại", ex);
                        doc.Editor.WriteMessage("\n[YFaster] Lỗi: " + ex.Message);
                    }
                    return Task.CompletedTask;
                }, null);
            }
            catch (System.Exception ex)
            {
                Log.Error("Không vào được ngữ cảnh lệnh", ex);
                MessageBox.Show(owner, "AutoCAD đang bận lệnh khác. Nhấn Esc trên bản vẽ để kết thúc lệnh rồi bấm lại.\n" + ex.Message,
                    "YFaster", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        /// <summary>Báo lỗi nếu bản vẽ đang chọn không phải bản vẽ của hộp thoại (thao tác đọc/ghi đồng bộ từ form không modal).</summary>
        public static void EnsureActive(Document doc)
        {
            if (AcApp.DocumentManager.MdiActiveDocument != doc)
                throw new InvalidOperationException("Hộp thoại này làm việc với bản vẽ " + System.IO.Path.GetFileName(doc.Name)
                                                    + ". Chuyển về bản vẽ đó rồi bấm lại.");
        }

        /// <summary>Chạy thao tác trên bản vẽ hiện hành với khóa tài liệu. Không có bản vẽ thì báo và bỏ qua.</summary>
        public static bool RunOnDocument(Action<Document> action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null)
            {
                Log.Info("Không có bản vẽ đang mở.");
                return false;
            }
            using (doc.LockDocument())
            {
                action(doc);
            }
            return true;
        }

        /// <summary>
        /// Cho người dùng chọn trên màn hình từ một form không modal (vd nút "Chọn tuyến trên màn hình"):
        /// đưa tiêu điểm về bản vẽ, chạy <paramref name="pick"/>, xong trả tiêu điểm về form.
        /// </summary>
        public static T? Pick<T>(Form owner, Func<Editor, T> pick) where T : class
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            if (pick == null) throw new ArgumentNullException(nameof(pick));
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return null;

            using (doc.LockDocument())
            using (doc.Editor.StartUserInteraction(owner))
            {
                return pick(doc.Editor);
            }
        }
    }
}
