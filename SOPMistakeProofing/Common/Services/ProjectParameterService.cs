using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using SOPMistakeProofing.DAL;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.Common.Services
{
    /// <summary>
    /// 项目参数持久化服务。
    /// 负责项目目录、项目清单以及项目参数文件的读写。
    /// </summary>
    public static class ProjectManagerService
    {
        private const string ProjectCatalogRelativePath = "Config\\Projects.json";
        private const string ProjectRootRelativePath = "Projects";
        private const string DefaultProjectName = "默认项目";
        private const string ProjectParameterFileName = "ProjectParameters.json";

        public static ProjectCatalog LoadCatalog()
        {
            var filePath = GetCatalogPath();
            var catalog = File.Exists(filePath) ? XmlHelper.LoadObjFromJson<ProjectCatalog>(filePath) : null;
            if (catalog == null)
            {
                catalog = CreateDefaultCatalog();
            }

            if (catalog.Projects == null)
            {
                catalog.Projects = new System.Collections.Generic.List<ProjectProfile>();
            }

            if (catalog.Projects.Count == 0)
            {
                catalog.Projects.Add(CreateDefaultProject());
            }

            foreach (var project in catalog.Projects)
            {
                if (string.IsNullOrWhiteSpace(project.FolderName))
                {
                    project.FolderName = BuildProjectFolderName(project.ProjectName);
                }

                EnsureProjectDirectory(project);
            }

            if (!catalog.Projects.Any(item => string.Equals(item.ProjectName, catalog.CurrentProjectName, StringComparison.OrdinalIgnoreCase)))
            {
                catalog.CurrentProjectName = catalog.Projects[0].ProjectName;
            }

            SaveCatalog(catalog);
            return catalog;
        }

        public static void SaveCatalog(ProjectCatalog catalog)
        {
            var filePath = GetCatalogPath();
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            XmlHelper.SaveObjToJson(catalog, filePath);
        }

        public static string GetCurrentProjectName()
        {
            return LoadCatalog().CurrentProjectName;
        }

        public static string GetProjectDirectory(string projectName)
        {
            var catalog = LoadCatalog();
            var project = catalog.Projects.FirstOrDefault(item => string.Equals(item.ProjectName, projectName, StringComparison.OrdinalIgnoreCase));
            var folderName = project == null ? BuildProjectFolderName(projectName) : project.FolderName;
            return BuildProjectDirectory(folderName);
        }

        public static void EnsureProjectDirectory(ProjectProfile project)
        {
            var folderName = string.IsNullOrWhiteSpace(project.FolderName) ? BuildProjectFolderName(project.ProjectName) : project.FolderName;
            var projectDirectory = BuildProjectDirectory(folderName);
            Directory.CreateDirectory(projectDirectory);
            Directory.CreateDirectory(Path.Combine(projectDirectory, "Config"));
            Directory.CreateDirectory(Path.Combine(projectDirectory, "Images"));
        }

        public static string BuildProjectFolderName(string projectName)
        {
            if (string.IsNullOrWhiteSpace(projectName))
            {
                return "Project";
            }

            var invalidChars = Path.GetInvalidFileNameChars();
            var builder = new StringBuilder(projectName.Length);
            foreach (var item in projectName)
            {
                builder.Append(invalidChars.Contains(item) ? '_' : item);
            }

            return builder.ToString().Trim().TrimEnd('.');
        }

        public static ProjectParameters LoadProjectParameters(string projectName)
        {
            var filePath = GetProjectParameterFilePath(projectName);
            var parameters = File.Exists(filePath) ? XmlHelper.LoadObjFromJson<ProjectParameters>(filePath) : null;
            if (parameters == null)
            {
                parameters = CreateDefaultParameters();
                MigrateLegacyConfig(projectName, parameters);
                SaveProjectParameters(projectName, parameters);
            }

            if (parameters.ProductionConfig == null)
            {
                parameters.ProductionConfig = new ProductionConfig();
            }

            if (parameters.CameraConfig == null)
            {
                parameters.CameraConfig = new HikCameraParameterInfo();
            }

            if (parameters.Camera2DeviceConfig == null)
            {
                parameters.Camera2DeviceConfig = parameters.CameraConfig.Clone();
            }

            if (parameters.Camera1Config == null)
            {
                parameters.Camera1Config = new CameraTuningParameters
                {
                    ExposureTime = parameters.CameraConfig.ExposureTime,
                    Gain = parameters.CameraConfig.Gain
                };
            }
            else if (parameters.CameraConfig.ExposureTime > 0D
                     && parameters.Camera1Config.ExposureTime == 10000D
                     && parameters.Camera1Config.Gain == 0D)
            {
                // 兼容旧项目：旧 JSON 没有 Camera1Config 时，沿用原单相机参数。
                parameters.Camera1Config.ExposureTime = parameters.CameraConfig.ExposureTime;
                parameters.Camera1Config.Gain = parameters.CameraConfig.Gain;
            }

            if (parameters.Camera2Config == null)
            {
                parameters.Camera2Config = new CameraTuningParameters();
            }

            if (parameters.SopActions == null)
            {
                parameters.SopActions = new System.Collections.Generic.List<SopActionItem>();
            }

            ProjectConfigurationNormalizer.Normalize(parameters);

            return parameters;
        }

        public static void SaveProjectParameters(string projectName, ProjectParameters parameters)
        {
            ProjectConfigurationNormalizer.Normalize(parameters);
            var filePath = GetProjectParameterFilePath(projectName);
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            XmlHelper.SaveObjToJson(parameters, filePath);
        }

        public static void UpdateProjectParameters(string projectName, Action<ProjectParameters> updater)
        {
            var parameters = LoadProjectParameters(projectName);
            updater(parameters);
            SaveProjectParameters(projectName, parameters);
        }

        /// <summary>对调两台相机的SOP参考图、定位角点和逐孔观察ROI，保持硬件连接参数不变。</summary>
        public static void SwapCameraSopViews(ProjectParameters parameters, string firstCameraId, string secondCameraId)
        {
            if (parameters == null)
            {
                throw new ArgumentNullException(nameof(parameters));
            }
            ProjectConfigurationNormalizer.Normalize(parameters);
            var firstCamera = ProjectConfigurationNormalizer.FindCamera(parameters, firstCameraId);
            var secondCamera = ProjectConfigurationNormalizer.FindCamera(parameters, secondCameraId);
            if (firstCamera == null || secondCamera == null)
            {
                throw new InvalidOperationException("需要对调的相机配置不存在。");
            }

            var localization = firstCamera.Localization;
            firstCamera.Localization = secondCamera.Localization;
            secondCamera.Localization = localization;
            var referenceImagePath = firstCamera.SopReferenceImagePath;
            firstCamera.SopReferenceImagePath = secondCamera.SopReferenceImagePath;
            secondCamera.SopReferenceImagePath = referenceImagePath;

            foreach (var action in parameters.SopActions.Where(item => item != null))
            {
                var firstObservation = action.GetCameraObservation(firstCameraId, false);
                var secondObservation = action.GetCameraObservation(secondCameraId, false);
                if (firstObservation != null)
                {
                    firstObservation.CameraId = secondCameraId;
                }
                if (secondObservation != null)
                {
                    secondObservation.CameraId = firstCameraId;
                }
                var currentFirst = action.GetCameraObservation(firstCameraId, false);
                if (currentFirst != null && currentFirst.Roi != null)
                {
                    action.Roi = currentFirst.Roi.Clone();
                }
            }
            ProjectConfigurationNormalizer.Normalize(parameters);
        }

        public static string GetProjectParameterFilePath(string projectName)
        {
            return Path.Combine(GetProjectDirectory(projectName), "Config", ProjectParameterFileName);
        }

        private static ProjectCatalog CreateDefaultCatalog()
        {
            return new ProjectCatalog
            {
                CurrentProjectName = DefaultProjectName,
                Projects = new System.Collections.Generic.List<ProjectProfile> { CreateDefaultProject() }
            };
        }

        private static ProjectProfile CreateDefaultProject()
        {
            return new ProjectProfile
            {
                ProjectName = DefaultProjectName,
                Description = "系统默认项目",
                CreatedTime = DateTime.Now,
                FolderName = BuildProjectFolderName(DefaultProjectName)
            };
        }

        private static ProjectParameters CreateDefaultParameters()
        {
            return new ProjectParameters();
        }

        private static string GetCatalogPath()
        {
            return Path.Combine(GetApplicationDataRoot(), ProjectCatalogRelativePath);
        }

        private static string BuildProjectDirectory(string folderName)
        {
            return Path.Combine(GetApplicationDataRoot(), ProjectRootRelativePath, folderName);
        }

        /// <summary>
        /// 统一使用程序启动目录保存项目、SOP、参考图和用户配置。
        /// </summary>
        private static string GetApplicationDataRoot()
        {
            return Application.StartupPath.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
        }

        private static void MigrateLegacyConfig(string projectName, ProjectParameters parameters)
        {
            var projectConfigDirectory = Path.Combine(GetProjectDirectory(projectName), "Config");
            var legacySopPath = Path.Combine(projectConfigDirectory, "SopActions.json");
            var legacyProductPath = Path.Combine(projectConfigDirectory, "ProductConfig.json");
            var legacyCameraPath = Path.Combine(projectConfigDirectory, "CameraConfig.json");

            if (File.Exists(legacySopPath))
            {
                var actions = XmlHelper.LoadObjFromJson<System.Collections.Generic.List<SopActionItem>>(legacySopPath);
                if (actions != null)
                {
                    parameters.SopActions = actions;
                }
            }

            if (File.Exists(legacyProductPath))
            {
                var productionConfig = XmlHelper.LoadObjFromJson<ProductionConfig>(legacyProductPath);
                if (productionConfig != null)
                {
                    parameters.ProductionConfig = productionConfig;
                }
            }

            if (File.Exists(legacyCameraPath))
            {
                var cameraConfig = XmlHelper.LoadObjFromJson<HikCameraParameterInfo>(legacyCameraPath);
                if (cameraConfig != null)
                {
                    parameters.CameraConfig = cameraConfig;
                    parameters.Camera1Config = new CameraTuningParameters
                    {
                        ExposureTime = cameraConfig.ExposureTime,
                        Gain = cameraConfig.Gain
                    };
                }
            }
        }
    }
}
