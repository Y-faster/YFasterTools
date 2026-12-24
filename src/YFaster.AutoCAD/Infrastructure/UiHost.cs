using System;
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
