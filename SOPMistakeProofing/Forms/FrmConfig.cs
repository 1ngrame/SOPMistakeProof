using System;
using System.ComponentModel;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;

namespace SOPMistakeProofing.Forms
{
    public partial class FrmConfig : Form
    {
        private readonly string _projectName;

        public object ObjParam = null;

        public FrmConfig() : this(null, RuntimeContextService.CurrentProjectName)
        {
        }

        public FrmConfig(string projectName) : this(null, projectName)
        {
        }

        public FrmConfig(object obj, string projectName)
        {
            ObjParam = obj;
            _projectName = string.IsNullOrWhiteSpace(projectName) ? RuntimeContextService.CurrentProjectName : projectName;
            InitializeComponent();
            LoadConfig();
            SetupTreeView();
        }

        private void SetupTreeView()
        {
            treeView1.Nodes.Clear();

            var productionConfig = ObjParam as ProductionConfig;
            if (productionConfig == null)
            {
                productionConfig = new ProductionConfig();
                ObjParam = productionConfig;
            }

            var item = new TreeNode
            {
                Text = "生产参数",
                Tag = productionConfig
            };

            treeView1.Nodes.Add(item);
            treeView1.SelectedNode = item;
            propertyGrid1.SelectedObject = productionConfig;
            propertyGrid1.ExpandAllGridItems();
        }

        //private void CreateOneCamTreeView(Parameter param)
        //{
        //    treeView1.Nodes.Clear();

        //    var item = new TreeNode { Text = "相机设置" ,Tag = param.OneCamParam};
        //    treeView1.Nodes.Add(item);

        //    item = new TreeNode { Text = "算法参数" ,Tag = param.ProcessParams};
        //    treeView1.Nodes.Add(item);

        //    item = new TreeNode { Text = "生产参数" ,Tag = param.ProductParams};
        //    treeView1.Nodes.Add(item);

        //    item = new TreeNode { Text = "PLC通信" ,Tag = param.PLCParams};
        //    treeView1.Nodes.Add(item);
        //}

        private void treeView1_AfterSelect(object sender, TreeViewEventArgs e)
        {
            propertyGrid1.SelectedObject = e.Node.Tag;
            propertyGrid1.ExpandAllGridItems();
        }

        private void FrmConfig_Shown(object sender, EventArgs e)
        {
            treeView1.ExpandAll();
        }

        private void btn_Confirm_Click(object sender, EventArgs e)
        {
            SaveConfig();
            Close();
        }

        private void LoadConfig()
        {
            if (ObjParam != null)
            {
                return;
            }

            ObjParam = string.Equals(_projectName, RuntimeContextService.CurrentProjectName, StringComparison.OrdinalIgnoreCase)
                ? RuntimeContextService.CurrentProjectParameters.ProductionConfig ?? new ProductionConfig()
                : ProjectManagerService.LoadProjectParameters(_projectName).ProductionConfig ?? new ProductionConfig();
        }

        private void SaveConfig()
        {
            var config = ObjParam as ProductionConfig;
            if (config == null)
            {
                return;
            }

            RuntimeContextService.UpdateProjectParameters(_projectName, parameters =>
            {
                parameters.ProductionConfig = new ProductionConfig
                {
                    SaveImageEnabled = config.SaveImageEnabled,
                    SaveImagePath = config.SaveImagePath,
                    SaveImageRetentionDays = config.SaveImageRetentionDays
                };
            });
        }
    }
}
