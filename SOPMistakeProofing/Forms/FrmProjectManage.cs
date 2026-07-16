using System;
using System.Linq;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;

namespace SOPMistakeProofing.Forms
{
    public partial class FrmProjectManage : Form
    {
        private ProjectCatalog _catalog;

        public FrmProjectManage()
        {
            InitializeComponent();
            InitializeProjectManager();
        }

        private void InitializeProjectManager()
        {
            btnAdd.Click += BtnAdd_Click;
            btnDelete.Click += BtnDelete_Click;
            btnSwitch.Click += BtnSwitch_Click;
            btnClose.Click += BtnClose_Click;
            lstProjects.SelectedIndexChanged += LstProjects_SelectedIndexChanged;
            lstProjects.DoubleClick += LstProjects_DoubleClick;

            _catalog = ProjectManagerService.LoadCatalog();
            RefreshProjectList();
            UpdateCurrentProjectLabel();
        }

        private void BtnAdd_Click(object sender, EventArgs e)
        {
            var projectName = txtProjectName.Text.Trim();
            if (string.IsNullOrWhiteSpace(projectName))
            {
                MessageBox.Show(this, "请输入项目名称。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtProjectName.Focus();
                return;
            }

            if (_catalog.Projects.Any(item => string.Equals(item.ProjectName, projectName, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(this, "该项目已存在。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var project = new ProjectProfile
            {
                ProjectName = projectName,
                Description = txtProjectDescription.Text.Trim(),
                CreatedTime = DateTime.Now,
                FolderName = ProjectManagerService.BuildProjectFolderName(projectName)
            };

            _catalog.Projects.Add(project);
            if (string.IsNullOrWhiteSpace(_catalog.CurrentProjectName))
            {
                _catalog.CurrentProjectName = project.ProjectName;
            }

            ProjectManagerService.EnsureProjectDirectory(project);
            ProjectManagerService.SaveCatalog(_catalog);
            RefreshProjectList(project.ProjectName);
            UpdateCurrentProjectLabel();
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            var project = GetSelectedProject();
            if (project == null)
            {
                MessageBox.Show(this, "请先选择要删除的项目。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_catalog.Projects.Count <= 1)
            {
                MessageBox.Show(this, "至少需要保留一个项目。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show(this, string.Format("确认删除项目“{0}”吗？\r\n仅删除项目注册信息，不删除磁盘上的项目文件。", project.ProjectName), "删除确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            _catalog.Projects.RemoveAll(item => string.Equals(item.ProjectName, project.ProjectName, StringComparison.OrdinalIgnoreCase));
            if (string.Equals(_catalog.CurrentProjectName, project.ProjectName, StringComparison.OrdinalIgnoreCase))
            {
                _catalog.CurrentProjectName = _catalog.Projects[0].ProjectName;
            }

            ProjectManagerService.SaveCatalog(_catalog);
            RefreshProjectList(_catalog.CurrentProjectName);
            UpdateCurrentProjectLabel();
        }

        private void BtnSwitch_Click(object sender, EventArgs e)
        {
            var project = GetSelectedProject();
            if (project == null)
            {
                MessageBox.Show(this, "请先选择要切换的项目。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            RuntimeContextService.SwitchProject(project.ProjectName);
            _catalog = ProjectManagerService.LoadCatalog();
            DialogResult = DialogResult.OK;
            Close();
        }

        private void BtnClose_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void LstProjects_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateSelectedProjectDisplay();
        }

        private void LstProjects_DoubleClick(object sender, EventArgs e)
        {
            BtnSwitch_Click(sender, e);
        }

        private void RefreshProjectList(string selectedProjectName = null)
        {
            lstProjects.BeginUpdate();
            lstProjects.Items.Clear();
            foreach (var project in _catalog.Projects.OrderBy(item => item.ProjectName))
            {
                lstProjects.Items.Add(project.ProjectName);
            }
            lstProjects.EndUpdate();

            var projectNameToSelect = string.IsNullOrWhiteSpace(selectedProjectName) ? _catalog.CurrentProjectName : selectedProjectName;
            if (!string.IsNullOrWhiteSpace(projectNameToSelect))
            {
                var index = lstProjects.Items.IndexOf(projectNameToSelect);
                if (index >= 0)
                {
                    lstProjects.SelectedIndex = index;
                }
            }

            UpdateSelectedProjectDisplay();
        }

        private void UpdateSelectedProjectDisplay()
        {
            var project = GetSelectedProject();
            if (project == null)
            {
                txtProjectName.Clear();
                txtProjectDescription.Clear();
                lblProjectFolder.Text = "-";
                return;
            }

            txtProjectName.Text = project.ProjectName;
            txtProjectDescription.Text = project.Description;
            lblProjectFolder.Text = ProjectManagerService.GetProjectDirectory(project.ProjectName);
        }

        private void UpdateCurrentProjectLabel()
        {
            lblCurrentProject.Text = string.IsNullOrWhiteSpace(_catalog.CurrentProjectName) ? "未设置" : _catalog.CurrentProjectName;
        }

        private ProjectProfile GetSelectedProject()
        {
            var projectName = lstProjects.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(projectName))
            {
                return null;
            }

            return _catalog.Projects.FirstOrDefault(item => string.Equals(item.ProjectName, projectName, StringComparison.OrdinalIgnoreCase));
        }
    }
}
