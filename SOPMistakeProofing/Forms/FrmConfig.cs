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
        private bool _globalHoleMinimumStayChanged;
        private bool _globalHoleRoiRadiusChanged;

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
            ProjectConfigurationNormalizer.Normalize(parameters);
            ObjParam = parameters;
            var plc1Node = new TreeNode("PLC1通讯（S7-1500）") { Tag = parameters.PlcVariables };
            var plc2Node = new TreeNode("PLC2通讯（S7-1500）") { Tag = parameters.Plc2Variables };
            var productionNode = new TreeNode("生产参数") { Tag = parameters.ProductionConfig };
            var cameraRoot = new TreeNode("相机参数");
            foreach (var camera in parameters.Cameras)
            {
                cameraRoot.Nodes.Add(new TreeNode(camera.DisplayName) { Tag = camera });
            }
            var workpieceRoot = new TreeNode("工件与拉铆枪");
            foreach (var workpiece in parameters.WorkpieceSlots)
            {
                workpieceRoot.Nodes.Add(new TreeNode(workpiece.DisplayName) { Tag = workpiece });
            }
            treeView1.Nodes.Add(plc1Node);
            treeView1.Nodes.Add(plc2Node);
            treeView1.Nodes.Add(productionNode);
            treeView1.Nodes.Add(cameraRoot);
            treeView1.Nodes.Add(workpieceRoot);
            treeView1.SelectedNode = plc1Node;
            propertyGrid1.SelectedObject = parameters.PlcVariables;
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

        /// <summary>
        /// 记录用户是否实际修改全局孔位ROI或停留时间，避免保存其他参数时覆盖SOP中的单孔例外值。
        /// </summary>
        private void propertyGrid1_PropertyValueChanged(object s, PropertyValueChangedEventArgs e)
        {
            if (e?.ChangedItem?.PropertyDescriptor?.Name == nameof(ProductionConfig.DynamicPositioningMinimumCornerCount)
                && propertyGrid1.SelectedObject is ProductionConfig production)
            {
                production.DynamicPositioningMinimumCornerCount = Math.Max(3, Math.Min(4, production.DynamicPositioningMinimumCornerCount));
                propertyGrid1.Refresh();
            }
            if (e?.ChangedItem?.PropertyDescriptor != null
                && string.Equals(
                    e.ChangedItem.PropertyDescriptor.Name,
                    nameof(ProductionConfig.GlobalHoleMinimumStayMilliseconds),
                    StringComparison.Ordinal))
            {
                _globalHoleMinimumStayChanged = true;
            }
            if (e?.ChangedItem?.PropertyDescriptor != null
                && string.Equals(
                    e.ChangedItem.PropertyDescriptor.Name,
                    nameof(ProductionConfig.HoleRoiRadiusPixels),
                    StringComparison.Ordinal))
            {
                _globalHoleRoiRadiusChanged = true;
            }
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
                parameters.PlcVariables = config.PlcVariables.Clone();
                parameters.Plc2Variables = config.Plc2Variables.Clone();
                parameters.ProductionConfig = config.ProductionConfig.Clone();
                if (_globalHoleRoiRadiusChanged)
                {
                    ProjectConfigurationNormalizer.ApplyGlobalHoleRoiRadiusPixels(
                        parameters,
                        config.ProductionConfig.HoleRoiRadiusPixels);
                }
                if (_globalHoleMinimumStayChanged)
                {
                    ProjectConfigurationNormalizer.ApplyGlobalHoleMinimumStayMilliseconds(
                        parameters,
                        config.ProductionConfig.GlobalHoleMinimumStayMilliseconds);
                }
                parameters.Cameras = config.Cameras.ConvertAll(item => item.Clone());
                parameters.WorkpieceSlots = config.WorkpieceSlots.ConvertAll(item => item.Clone());
                ProjectConfigurationNormalizer.SynchronizeLegacyFields(parameters);
            });
        }
    }
}
