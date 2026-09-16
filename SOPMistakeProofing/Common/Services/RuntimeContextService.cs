using System;
using System.Linq;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.Common.Services
{
    /// <summary>
    /// 运行时上下文服务。
    /// 统一管理当前项目、当前参数以及检测、相机、统计运行状态。
    /// </summary>
    public static class RuntimeContextService
    {
        private static readonly object SyncRoot = new object();
        private static AppRuntimeContext _currentContext;

        public static event Action<AppRuntimeContext> CurrentProjectChanged;

        public static event Action<AppRuntimeContext> RuntimeContextChanged;

        public static AppRuntimeContext CurrentContext
        {
            get
            {
                EnsureInitialized();
                return _currentContext.Clone();
            }
        }

        public static string CurrentProjectName
        {
            get
            {
                EnsureInitialized();
                return _currentContext.CurrentProjectName;
            }
        }

        public static ProjectParameters CurrentProjectParameters
        {
            get
            {
                EnsureInitialized();
                return _currentContext.CurrentProjectParameters.Clone();
            }
        }

        public static DetectionRuntimeState CurrentDetectionState
        {
            get
            {
                EnsureInitialized();
                return _currentContext.CurrentDetectionState.Clone();
            }
        }

        public static CameraRuntimeState CurrentCameraState
        {
            get
            {
                EnsureInitialized();
                return _currentContext.CurrentCameraState.Clone();
            }
        }

        public static StatisticsRuntimeState CurrentStatisticsState
        {
            get
            {
                EnsureInitialized();
                return _currentContext.CurrentStatisticsState.Clone();
            }
        }

        public static void EnsureInitialized()
        {
            if (_currentContext != null)
            {
                return;
            }

            lock (SyncRoot)
            {
                if (_currentContext == null)
                {
                    _currentContext = BuildContext(ProjectManagerService.GetCurrentProjectName());
                }
            }
        }

        public static AppRuntimeContext Reload()
        {
            lock (SyncRoot)
            {
                _currentContext = BuildContext(ProjectManagerService.GetCurrentProjectName());
                var context = _currentContext.Clone();
                RaiseRuntimeContextChanged(context);
                return context;
            }
        }

        public static AppRuntimeContext SwitchProject(string projectName)
        {
            var catalog = ProjectManagerService.LoadCatalog();
            var project = catalog.Projects.FirstOrDefault(item => string.Equals(item.ProjectName, projectName, StringComparison.OrdinalIgnoreCase));
            if (project == null)
            {
                throw new InvalidOperationException("目标项目不存在。");
            }

            catalog.CurrentProjectName = project.ProjectName;
            ProjectManagerService.SaveCatalog(catalog);

            var context = Reload();
            RaiseCurrentProjectChanged(context);
            return context;
        }

        public static void UpdateCurrentProjectParameters(Action<ProjectParameters> updater)
        {
            EnsureInitialized();
            UpdateProjectParameters(CurrentProjectName, updater);
        }

        public static void UpdateProjectParameters(string projectName, Action<ProjectParameters> updater)
        {
            if (updater == null)
            {
                return;
            }

            lock (SyncRoot)
            {
                var parameters = ProjectManagerService.LoadProjectParameters(projectName);
                updater(parameters);
                ProjectManagerService.SaveProjectParameters(projectName, parameters);

                if (_currentContext != null && string.Equals(_currentContext.CurrentProjectName, projectName, StringComparison.OrdinalIgnoreCase))
                {
                    _currentContext.CurrentProjectParameters = parameters.Clone();
                    // 参数保存只更新配置摘要，连接标志继续由相机服务维护，不能因PLC等参数变更而清零。
                    var cameraState = BuildCameraState(parameters.CameraConfig, parameters.Camera1Config);
                    cameraState.IsConnected = _currentContext.CurrentCameraState?.IsConnected == true;
                    _currentContext.CurrentCameraState = cameraState;
                    _currentContext.CurrentDetectionState.CurrentActionName = BuildCurrentActionName(parameters);
                    RaiseRuntimeContextChanged(_currentContext.Clone());
                }
            }
        }

        public static void StartDetection(string currentActionName = null)
        {
            UpdateCurrentDetectionState(state =>
            {
                state.IsRunning = true;
                if (!string.IsNullOrWhiteSpace(currentActionName))
                {
                    state.CurrentActionName = currentActionName;
                }
            });
        }

        public static void StopDetection()
        {
            UpdateCurrentDetectionState(state =>
            {
                state.IsRunning = false;
            });
        }

        public static void SetInspectionEnabled(bool enabled)
        {
            UpdateCurrentDetectionState(state =>
            {
                state.IsInspectionEnabled = enabled;
            });
        }

        public static void SetCurrentActionName(string actionName)
        {
            UpdateCurrentDetectionState(state =>
            {
                state.CurrentActionName = string.IsNullOrWhiteSpace(actionName) ? state.CurrentActionName : actionName;
            });
        }

        public static void UpdateCurrentDetectionState(Action<DetectionRuntimeState> updater)
        {
            EnsureInitialized();
            if (updater == null)
            {
                return;
            }

            lock (SyncRoot)
            {
                updater(_currentContext.CurrentDetectionState);
                RaiseRuntimeContextChanged(_currentContext.Clone());
            }
        }

        public static void UpdateCurrentCameraState(Action<CameraRuntimeState> updater)
        {
            EnsureInitialized();
            if (updater == null)
            {
                return;
            }

            lock (SyncRoot)
            {
                updater(_currentContext.CurrentCameraState);
                RaiseRuntimeContextChanged(_currentContext.Clone());
            }
        }

        public static void UpdateCurrentStatisticsState(Action<StatisticsRuntimeState> updater)
        {
            EnsureInitialized();
            if (updater == null)
            {
                return;
            }

            lock (SyncRoot)
            {
                updater(_currentContext.CurrentStatisticsState);
                RaiseRuntimeContextChanged(_currentContext.Clone());
            }
        }

        public static void ResetCurrentStatistics()
        {
            UpdateCurrentStatisticsState(state =>
            {
                state.OkCount = 0;
                state.NgCount = 0;
                state.ErrorCount = 0;
            });
        }

        private static AppRuntimeContext BuildContext(string projectName)
        {
            var catalog = ProjectManagerService.LoadCatalog();
            var project = catalog.Projects.FirstOrDefault(item => string.Equals(item.ProjectName, projectName, StringComparison.OrdinalIgnoreCase))
                          ?? catalog.Projects.First();
            var parameters = ProjectManagerService.LoadProjectParameters(project.ProjectName);

            return new AppRuntimeContext
            {
                CurrentProjectName = project.ProjectName,
                CurrentProjectProfile = project.Clone(),
                CurrentProjectParameters = parameters,
                CurrentDetectionState = new DetectionRuntimeState
                {
                    IsRunning = false,
                    IsInspectionEnabled = true,
                    CurrentActionName = BuildCurrentActionName(parameters)
                },
                CurrentCameraState = BuildCameraState(parameters.CameraConfig, parameters.Camera1Config),
                CurrentStatisticsState = new StatisticsRuntimeState()
            };
        }

        private static CameraRuntimeState BuildCameraState(HikCameraParameterInfo cameraConfig, CameraTuningParameters tuning)
        {
            var safeCameraConfig = cameraConfig ?? new HikCameraParameterInfo();
            var safeTuning = tuning ?? new CameraTuningParameters();
            return new CameraRuntimeState
            {
                // 设备地址和名称仅代表配置完成，真实连接状态只能由实时预览服务在运行时更新。
                IsConnected = false,
                CameraName = safeCameraConfig.CameraName,
                ExposureTime = safeTuning.ExposureTime,
                Gain = safeTuning.Gain,
                TriggerMode = safeCameraConfig.TriggerMode
            };
        }

        private static string BuildCurrentActionName(ProjectParameters parameters)
        {
            var safeParameters = parameters ?? new ProjectParameters();
            var action = safeParameters.SopActions.FirstOrDefault(item => item.Enabled) ?? safeParameters.SopActions.FirstOrDefault();
            return action == null ? "未配置SOP" : action.ActionName;
        }

        private static void RaiseCurrentProjectChanged(AppRuntimeContext context)
        {
            var handler = CurrentProjectChanged;
            if (handler != null)
            {
                handler(context.Clone());
            }
        }

        private static void RaiseRuntimeContextChanged(AppRuntimeContext context)
        {
            var handler = RuntimeContextChanged;
            if (handler != null)
            {
                handler(context.Clone());
            }
        }
    }
}
