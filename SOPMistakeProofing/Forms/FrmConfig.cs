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

            var parameters = ObjParam as ProjectParameters ?? new ProjectParameters();
            parameters.CameraConfig = parameters.CameraConfig ?? new HikCameraParameterInfo();
            parameters.Camera2DeviceConfig = parameters.Camera2DeviceConfig ?? parameters.CameraConfig.Clone();
            ObjParam = parameters;
            var productionNode = new TreeNode("生产参数") { Tag = parameters.ProductionConfig };
            var cameraRoot = new TreeNode("相机参数");
            cameraRoot.Nodes.Add(new TreeNode("相机 1") { Tag = parameters.CameraConfig });
            cameraRoot.Nodes.Add(new TreeNode("相机 2") { Tag = parameters.Camera2DeviceConfig });
            treeView1.Nodes.Add(productionNode);
            treeView1.Nodes.Add(cameraRoot);
            treeView1.SelectedNode = productionNode;
            propertyGrid1.SelectedObject = parameters.ProductionConfig;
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
                ? RuntimeContextService.CurrentProjectParameters
                : ProjectManagerService.LoadProjectParameters(_projectName);
        }

        private void SaveConfig()
        {
            var config = ObjParam as ProjectParameters;
            if (config == null)
            {
                return;
            }

            RuntimeContextService.UpdateProjectParameters(_projectName, parameters =>
            {
                parameters.ProductionConfig = config.ProductionConfig.Clone();
                parameters.CameraConfig = config.CameraConfig.Clone();
                parameters.Camera2DeviceConfig = config.Camera2DeviceConfig.Clone();
                parameters.Camera1Config = config.Camera1Config.Clone();
                parameters.Camera2Config = config.Camera2Config.Clone();
            });
        }
    }
}
