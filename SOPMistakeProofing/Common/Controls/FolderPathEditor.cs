using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.IO;
using System.Windows.Forms;

namespace SOPMistakeProofing.Common.Controls
{
    /// <summary>
    /// 为属性表中的目录字符串提供标准文件夹选择对话框。
    /// </summary>
    public sealed class FolderPathEditor : UITypeEditor
    {
        /// <summary>
        /// 声明该属性通过模态文件夹选择窗口进行编辑。
        /// </summary>
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context)
        {
            return UITypeEditorEditStyle.Modal;
        }

        /// <summary>
        /// 打开文件夹选择窗口；确认后返回所选目录，取消时保留原值。
        /// </summary>
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            var originalPath = value as string ?? string.Empty;
            using var dialog = new FolderBrowserDialog
            {
                Description = context?.PropertyDescriptor == null
                    ? "请选择目录"
                    : "请选择" + context.PropertyDescriptor.DisplayName,
                ShowNewFolderButton = true,
                UseDescriptionForTitle = true
            };
            if (Directory.Exists(originalPath))
            {
                dialog.SelectedPath = originalPath;
            }

            return dialog.ShowDialog() == DialogResult.OK
                ? dialog.SelectedPath
                : originalPath;
        }
    }
}
