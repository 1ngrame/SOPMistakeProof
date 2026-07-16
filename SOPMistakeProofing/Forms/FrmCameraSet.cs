using System;
using System.Drawing;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;

namespace SOPMistakeProofing.Forms
{
    public class FrmCameraSet : Form
    {
        public delegate void ExposureTimeChangedHandler(decimal exposureTime);
        public delegate void GainChangedHandler(decimal gain);
        public delegate void TriggerModeChangedHandler(HikTriggerMode triggerMode);
        public delegate void CameraParametersChangedHandler(HikCameraParameterInfo parameterInfo);

        private HikCameraParameterInfo _currentParameters = new HikCameraParameterInfo();
        private readonly string _projectName;

        private Panel panelHeader;
        private Label labelTitle;
        private Label lblCameraName;
        private GroupBox groupBoxParams;
        private TableLayoutPanel tableLayoutPanel1;
        private NumericUpDown numExposure;
        private NumericUpDown numGain;
        private ComboBox cboTriggerMode;
        private Panel panelButtons;
        private Button btnReset;
        private Button btnApply;
        private Button btnSaveClose;
        private Button btnClose;
        private Label lblHint;
        private Label lblExposureTitle;
        private Label lblGainTitle;
        private Label lblTriggerModeTitle;

        public ExposureTimeChangedHandler ExposureTimeChangedDelegate { get; set; }

        public GainChangedHandler GainChangedDelegate { get; set; }

        public TriggerModeChangedHandler TriggerModeChangedDelegate { get; set; }

        public CameraParametersChangedHandler CameraParametersChangedDelegate { get; set; }

        public FrmCameraSet() : this(RuntimeContextService.CurrentProjectName)
        {
        }

        public FrmCameraSet(string projectName)
        {
            _projectName = string.IsNullOrWhiteSpace(projectName) ? RuntimeContextService.CurrentProjectName : projectName;
            InitializeComponent();
            InitializeCameraSetForm();
        }

        private void InitializeComponent()
        {
            this.panelHeader = new System.Windows.Forms.Panel();
            this.lblCameraName = new System.Windows.Forms.Label();
            this.labelTitle = new System.Windows.Forms.Label();
            this.groupBoxParams = new System.Windows.Forms.GroupBox();
            this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            this.lblExposureTitle = new System.Windows.Forms.Label();
            this.lblGainTitle = new System.Windows.Forms.Label();
            this.lblTriggerModeTitle = new System.Windows.Forms.Label();
            this.numExposure = new System.Windows.Forms.NumericUpDown();
            this.numGain = new System.Windows.Forms.NumericUpDown();
            this.cboTriggerMode = new System.Windows.Forms.ComboBox();
            this.panelButtons = new System.Windows.Forms.Panel();
            this.btnClose = new System.Windows.Forms.Button();
            this.btnSaveClose = new System.Windows.Forms.Button();
            this.btnApply = new System.Windows.Forms.Button();
            this.btnReset = new System.Windows.Forms.Button();
            this.lblHint = new System.Windows.Forms.Label();
            this.panelHeader.SuspendLayout();
            this.groupBoxParams.SuspendLayout();
            this.tableLayoutPanel1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numExposure)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numGain)).BeginInit();
            this.panelButtons.SuspendLayout();
            this.SuspendLayout();
            // 
            // panelHeader
            // 
            this.panelHeader.Controls.Add(this.lblCameraName);
            this.panelHeader.Controls.Add(this.labelTitle);
            this.panelHeader.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelHeader.Location = new System.Drawing.Point(0, 0);
            this.panelHeader.Name = "panelHeader";
            this.panelHeader.Padding = new System.Windows.Forms.Padding(16, 18, 16, 10);
            this.panelHeader.Size = new System.Drawing.Size(564, 74);
            this.panelHeader.TabIndex = 2;
            // 
            // lblCameraName
            // 
            this.lblCameraName.AutoSize = true;
            this.lblCameraName.Font = new System.Drawing.Font("微软雅黑", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.lblCameraName.Location = new System.Drawing.Point(104, 23);
            this.lblCameraName.Name = "lblCameraName";
            this.lblCameraName.Size = new System.Drawing.Size(79, 19);
            this.lblCameraName.TabIndex = 0;
            this.lblCameraName.Text = "当前未连接";
            // 
            // labelTitle
            // 
            this.labelTitle.AutoSize = true;
            this.labelTitle.Location = new System.Drawing.Point(18, 24);
            this.labelTitle.Name = "labelTitle";
            this.labelTitle.Size = new System.Drawing.Size(83, 17);
            this.labelTitle.TabIndex = 1;
            this.labelTitle.Text = "当前相机名称:";
            // 
            // groupBoxParams
            // 
            this.groupBoxParams.Controls.Add(this.tableLayoutPanel1);
            this.groupBoxParams.Dock = System.Windows.Forms.DockStyle.Top;
            this.groupBoxParams.Location = new System.Drawing.Point(0, 74);
            this.groupBoxParams.Name = "groupBoxParams";
            this.groupBoxParams.Padding = new System.Windows.Forms.Padding(16, 12, 16, 12);
            this.groupBoxParams.Size = new System.Drawing.Size(564, 208);
            this.groupBoxParams.TabIndex = 1;
            this.groupBoxParams.TabStop = false;
            this.groupBoxParams.Text = "Hik相机参数";
            // 
            // tableLayoutPanel1
            // 
            this.tableLayoutPanel1.ColumnCount = 2;
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 110F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tableLayoutPanel1.Controls.Add(this.lblExposureTitle, 0, 0);
            this.tableLayoutPanel1.Controls.Add(this.lblGainTitle, 0, 1);
            this.tableLayoutPanel1.Controls.Add(this.lblTriggerModeTitle, 0, 2);
            this.tableLayoutPanel1.Controls.Add(this.numExposure, 1, 0);
            this.tableLayoutPanel1.Controls.Add(this.numGain, 1, 1);
            this.tableLayoutPanel1.Controls.Add(this.cboTriggerMode, 1, 2);
            this.tableLayoutPanel1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tableLayoutPanel1.Location = new System.Drawing.Point(16, 28);
            this.tableLayoutPanel1.Name = "tableLayoutPanel1";
            this.tableLayoutPanel1.RowCount = 3;
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 48F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 48F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 48F));
            this.tableLayoutPanel1.Size = new System.Drawing.Size(532, 168);
            this.tableLayoutPanel1.TabIndex = 0;
            // 
            // lblExposureTitle
            // 
            this.lblExposureTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblExposureTitle.AutoSize = true;
            this.lblExposureTitle.Location = new System.Drawing.Point(3, 15);
            this.lblExposureTitle.Name = "lblExposureTitle";
            this.lblExposureTitle.Size = new System.Drawing.Size(89, 17);
            this.lblExposureTitle.TabIndex = 0;
            this.lblExposureTitle.Text = "曝光时间(us)：";
            // 
            // lblGainTitle
            // 
            this.lblGainTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblGainTitle.AutoSize = true;
            this.lblGainTitle.Location = new System.Drawing.Point(3, 63);
            this.lblGainTitle.Name = "lblGainTitle";
            this.lblGainTitle.Size = new System.Drawing.Size(68, 17);
            this.lblGainTitle.TabIndex = 1;
            this.lblGainTitle.Text = "增益设置：";
            // 
            // lblTriggerModeTitle
            // 
            this.lblTriggerModeTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblTriggerModeTitle.AutoSize = true;
            this.lblTriggerModeTitle.Location = new System.Drawing.Point(3, 123);
            this.lblTriggerModeTitle.Name = "lblTriggerModeTitle";
            this.lblTriggerModeTitle.Size = new System.Drawing.Size(68, 17);
            this.lblTriggerModeTitle.TabIndex = 2;
            this.lblTriggerModeTitle.Text = "触发模式：";
            // 
            // numExposure
            // 
            this.numExposure.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.numExposure.DecimalPlaces = 2;
            this.numExposure.Location = new System.Drawing.Point(113, 12);
            this.numExposure.Maximum = new decimal(new int[] {
            999999,
            0,
            0,
            0});
            this.numExposure.Name = "numExposure";
            this.numExposure.Size = new System.Drawing.Size(416, 23);
            this.numExposure.TabIndex = 3;
            // 
            // numGain
            // 
            this.numGain.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.numGain.DecimalPlaces = 2;
            this.numGain.Location = new System.Drawing.Point(113, 60);
            this.numGain.Maximum = new decimal(new int[] {
            1000,
            0,
            0,
            0});
            this.numGain.Name = "numGain";
            this.numGain.Size = new System.Drawing.Size(416, 23);
            this.numGain.TabIndex = 4;
            // 
            // cboTriggerMode
            // 
            this.cboTriggerMode.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.cboTriggerMode.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cboTriggerMode.Location = new System.Drawing.Point(113, 122);
            this.cboTriggerMode.Name = "cboTriggerMode";
            this.cboTriggerMode.Size = new System.Drawing.Size(416, 25);
            this.cboTriggerMode.TabIndex = 5;
            // 
            // panelButtons
            // 
            this.panelButtons.Controls.Add(this.btnClose);
            this.panelButtons.Controls.Add(this.btnSaveClose);
            this.panelButtons.Controls.Add(this.btnApply);
            this.panelButtons.Controls.Add(this.btnReset);
            this.panelButtons.Controls.Add(this.lblHint);
            this.panelButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panelButtons.Location = new System.Drawing.Point(0, 282);
            this.panelButtons.Name = "panelButtons";
            this.panelButtons.Padding = new System.Windows.Forms.Padding(16, 8, 16, 16);
            this.panelButtons.Size = new System.Drawing.Size(564, 140);
            this.panelButtons.TabIndex = 0;
            // 
            // btnClose
            // 
            this.btnClose.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.btnClose.Location = new System.Drawing.Point(446, 97);
            this.btnClose.Name = "btnClose";
            this.btnClose.Size = new System.Drawing.Size(92, 32);
            this.btnClose.TabIndex = 0;
            this.btnClose.Text = "关闭";
            // 
            // btnSaveClose
            // 
            this.btnSaveClose.Location = new System.Drawing.Point(336, 97);
            this.btnSaveClose.Name = "btnSaveClose";
            this.btnSaveClose.Size = new System.Drawing.Size(104, 32);
            this.btnSaveClose.TabIndex = 1;
            this.btnSaveClose.Text = "保存并关闭";
            // 
            // btnApply
            // 
            this.btnApply.Location = new System.Drawing.Point(238, 97);
            this.btnApply.Name = "btnApply";
            this.btnApply.Size = new System.Drawing.Size(92, 32);
            this.btnApply.TabIndex = 2;
            this.btnApply.Text = "应用参数";
            // 
            // btnReset
            // 
            this.btnReset.Location = new System.Drawing.Point(140, 97);
            this.btnReset.Name = "btnReset";
            this.btnReset.Size = new System.Drawing.Size(92, 32);
            this.btnReset.TabIndex = 3;
            this.btnReset.Text = "恢复当前值";
            // 
            // lblHint
            // 
            this.lblHint.Dock = System.Windows.Forms.DockStyle.Top;
            this.lblHint.ForeColor = System.Drawing.Color.DimGray;
            this.lblHint.Location = new System.Drawing.Point(16, 8);
            this.lblHint.Name = "lblHint";
            this.lblHint.Size = new System.Drawing.Size(532, 68);
            this.lblHint.TabIndex = 4;
            this.lblHint.Text = "说明：参数修改通过委托回调实现。点击“应用参数”或“保存并关闭”后，将把曝光、增益和触发模式变更通过委托传出。";
            // 
            // FrmCameraSet
            // 
            this.AcceptButton = this.btnApply;
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.CancelButton = this.btnClose;
            this.ClientSize = new System.Drawing.Size(564, 422);
            this.Controls.Add(this.panelButtons);
            this.Controls.Add(this.groupBoxParams);
            this.Controls.Add(this.panelHeader);
            this.Font = new System.Drawing.Font("微软雅黑", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "FrmCameraSet";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Hik相机配置";
            this.panelHeader.ResumeLayout(false);
            this.panelHeader.PerformLayout();
            this.groupBoxParams.ResumeLayout(false);
            this.tableLayoutPanel1.ResumeLayout(false);
            this.tableLayoutPanel1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numExposure)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numGain)).EndInit();
            this.panelButtons.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        private void InitializeCameraSetForm()
        {
            cboTriggerMode.Items.Clear();
            cboTriggerMode.Items.Add(new TriggerModeOption(HikTriggerMode.Continuous, "连续模式"));
            cboTriggerMode.Items.Add(new TriggerModeOption(HikTriggerMode.Trigger, "触发模式"));
            cboTriggerMode.SelectedIndex = 0;

            btnApply.Click += BtnApply_Click;
            btnSaveClose.Click += BtnSaveClose_Click;
            btnReset.Click += BtnReset_Click;
            btnClose.Click += BtnClose_Click;

            LoadCameraParameters(new HikCameraParameterInfo
            {
                CameraName = "当前未连接",
                ExposureTime = 0,
                Gain = 0,
                TriggerMode = HikTriggerMode.Continuous
            });

            LoadCameraParametersFromStorage();
        }

        public void LoadCameraParameters(HikCameraParameterInfo parameterInfo)
        {
            _currentParameters = parameterInfo == null ? new HikCameraParameterInfo() : parameterInfo.Clone();
            lblCameraName.Text = string.IsNullOrWhiteSpace(_currentParameters.CameraName) ? "当前未连接" : _currentParameters.CameraName;
            numExposure.Value = ClampDecimal((decimal)_currentParameters.ExposureTime, numExposure.Minimum, numExposure.Maximum);
            numGain.Value = ClampDecimal((decimal)_currentParameters.Gain, numGain.Minimum, numGain.Maximum);
            SelectTriggerMode(_currentParameters.TriggerMode);
        }

        private void BtnApply_Click(object sender, EventArgs e)
        {
            ApplyCameraParameters(true);
        }

        private void BtnSaveClose_Click(object sender, EventArgs e)
        {
            if (!ApplyCameraParameters(false))
            {
                return;
            }

            SaveCameraParametersToStorage();

            DialogResult = DialogResult.OK;
            Close();
        }

        private void BtnReset_Click(object sender, EventArgs e)
        {
            LoadCameraParameters(_currentParameters);
        }

        private void BtnClose_Click(object sender, EventArgs e)
        {
            Close();
        }

        private bool ApplyCameraParameters(bool showMessage)
        {
            var newParameters = BuildParametersFromControls();

            try
            {
                if (newParameters.ExposureTime != _currentParameters.ExposureTime && ExposureTimeChangedDelegate != null)
                {
                    ExposureTimeChangedDelegate((decimal)newParameters.ExposureTime);
                }

                if (newParameters.Gain != _currentParameters.Gain && GainChangedDelegate != null)
                {
                    GainChangedDelegate((decimal)newParameters.Gain);
                }

                if (newParameters.TriggerMode != _currentParameters.TriggerMode && TriggerModeChangedDelegate != null)
                {
                    TriggerModeChangedDelegate(newParameters.TriggerMode);
                }

                if (CameraParametersChangedDelegate != null)
                {
                    CameraParametersChangedDelegate(newParameters.Clone());
                }

                _currentParameters = newParameters;

                if (showMessage)
                {
                    MessageBox.Show(this, "相机参数已应用。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "相机参数应用失败：" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private HikCameraParameterInfo BuildParametersFromControls()
        {
            return new HikCameraParameterInfo
            {
                CameraName = lblCameraName.Text,
                ExposureTime = (double)numExposure.Value,
                Gain = (double)numGain.Value,
                TriggerMode = GetSelectedTriggerMode()
            };
        }

        private HikTriggerMode GetSelectedTriggerMode()
        {
            var option = cboTriggerMode.SelectedItem as TriggerModeOption;
            return option == null ? HikTriggerMode.Continuous : option.Mode;
        }

        private void SelectTriggerMode(HikTriggerMode triggerMode)
        {
            for (var i = 0; i < cboTriggerMode.Items.Count; i++)
            {
                var option = cboTriggerMode.Items[i] as TriggerModeOption;
                if (option != null && option.Mode == triggerMode)
                {
                    cboTriggerMode.SelectedIndex = i;
                    return;
                }
            }

            cboTriggerMode.SelectedIndex = 0;
        }

        private decimal ClampDecimal(decimal value, decimal min, decimal max)
        {
            if (value < min)
            {
                return min;
            }

            if (value > max)
            {
                return max;
            }

            return value;
        }

        public void SetCameraName(string cameraName)
        {
            if (string.IsNullOrWhiteSpace(cameraName))
            {
                return;
            }

            _currentParameters.CameraName = cameraName;
            lblCameraName.Text = cameraName;
        }

        private void LoadCameraParametersFromStorage()
        {
            var parameterInfo = string.Equals(_projectName, RuntimeContextService.CurrentProjectName, StringComparison.OrdinalIgnoreCase)
                ? RuntimeContextService.CurrentProjectParameters.CameraConfig
                : ProjectManagerService.LoadProjectParameters(_projectName).CameraConfig;
            if (parameterInfo != null)
            {
                LoadCameraParameters(parameterInfo);
            }
        }

        private void SaveCameraParametersToStorage()
        {
            RuntimeContextService.UpdateProjectParameters(_projectName, parameters =>
            {
                parameters.CameraConfig = _currentParameters.Clone();
            });
        }

        private class TriggerModeOption
        {
            public TriggerModeOption(HikTriggerMode mode, string text)
            {
                Mode = mode;
                Text = text;
            }

            public HikTriggerMode Mode { get; private set; }

            public string Text { get; private set; }

            public override string ToString()
            {
                return Text;
            }
        }

    }
}
