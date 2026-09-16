# SOPMistakeProofing 开发上下文

> 更新时间：2026-09-02  
> 代码基线：分支 `codex/net8-yolodotnet-gpu`，`HEAD 528481a`。当前工作树包含大量未提交修改；继续开发前不要重置、覆盖或整批提交未确认的外部文件。本文只记录会影响后续开发的状态。

## 1. 项目目标和当前范围

- Windows x64 / .NET 8 WinForms 拉铆 SOP 防错软件。
- 使用 2～4 路海康相机在线预览、录像和抽帧，通过外部 AIDT Runtime 检测工件角点、铆枪及枪嘴关键点。
- 按项目保存相机、工件位、PLC、定位方式、孔位 ROI、通路顺序和生产参数。
- 支持工件 A/B、双通路 SOP、在线检测、离线图片/双视频验证、周期录像、统计与日志。
- 当前开发重点是：固定坐标工位自动启停、近孔防重复命中、AIDT 启停/结果监听，以及现场“在线角点少于离线视频”的诊断。

## 2. 已确认的技术方案和关键决策

- 登录暂不使用：`Program.Main` 直接进入 `FrmMain`，`FrmLogin` 仅保留备用。
- 软件启动时并行启动 AIDT 与相机预览；在线模式、AIDT 就绪、拓扑正确且全部启用相机在线时，自动调用现有“开始检测”流程。
- AIDT 包目录来自项目参数 `ProductionConfig.AidtRuntimePackageDirectory`；程序以 4 路方式调用 `control/sop_control.ps1 start -WaitSeconds 200 -Cameras 4`。
- AIDT 健康拓扑为四路 Runtime `51052/52052/53052/54052` 和两个汇合器 `56001/56002`；推理端口为 `51051/52051/53051/54051`。
- 当前启动复用策略只检查六个健康端点是否返回成功，尚未校验健康信息中的 `version_id` 是否与配置包一致。
- AIDT 完整结果按 `request_id` 与原始帧关联；监听异常自动重试/重同步，连续失败且健康端点不可用后才显示未连接。
- 定位模式按工件位配置：
  - 四角点动态定位：角点用于当前画面 ROI 映射；无 PLC 自动开始仍要求双相机各 4 点。
  - 固定坐标定位：直接使用已保存相机 ROI，不做角点透视变换；角点只作为无 PLC 自动到位/离开信号。
- 固定坐标自动开始：任意一台所属相机检测到至少 `FixedCoordinateStartMinimumCornerCount` 个有效角点，且角点与 SOP 参考角点一对一距离不超过 100 px。
- 固定坐标自动结束：两台相机均无有效角点，并持续 `AutomaticDepartureConfirmationSeconds` 后认定工件移走并复位。
- PLC 启用时由 PLC 周期信号驱动；PLC 关闭且启用自动采集时才使用上述角点信号。手动开始/结束接口继续保留用于调试和固定工位兜底。
- 低置信度目标允许显示在画面上，但角点、铆枪框和枪嘴关键点必须分别通过参数阈值后才参与定位或 SOP 判定。
- 近孔组合模式按同一通路、顺序相邻和中心距阈值归组，配合枪嘴跟踪与停留门控，避免连续两次命中同一近孔。
- 全局孔位 ROI 扩散像素只在参数设置中配置并可批量应用；SOP 编辑页的“当前孔位扩散像素”只修改当前相机、当前孔位。
- 一个周期证据不足应判为 `Invalid`，不伪装成普通 `NG`；工件结束后界面回到“待检测”。
- 不允许通过结束所有 `python.exe` 清理 AIDT；只能依据 AIDT 端口、命令行和包目录确认进程身份后处理。

## 3. 当前已经完成的功能

- 跳过登录、单实例运行、主界面初始化自动启动 AIDT、自动预览和条件满足后的自动检测。
- AIDT 运行包目录、图片目录、视频目录可在参数页通过目录选择器配置。
- 主界面移除饼图，仅显示正确作业、错误作业、检测异常三个计数。
- “开始检测/停止检测”移入“相机操作”菜单，并按运行状态互斥置灰；移除原 A 开始/A 结束顶层按钮。
- 检测日志统一时间格式 `MM-dd_HH:mm:ss:fff`。
- 右下 SOP 表移除“行为名称”，列顺序为 `AIDT序号、孔位、通路、动作耗时、工件A、工件B`；标题显示双通路孔数合计和判定模式。
- 动态/固定坐标定位模式、固定模式角点数量参数、100 px 参考点限制、自动离开复位和最长周期录像限制。
- SOP 基准点编辑、孔位 ROI 编辑、当前孔位局部扩散像素、全局扩散参数的职责分离。
- 角点/铆枪框/枪嘴关键点置信度过滤参与业务判断；低分检测框仍可显示。
- 近孔组合解析、枪嘴轨迹跟踪、停留门控、孔位覆盖层及状态颜色。
- 双相机离线视频、200 ms 抽帧、原速播放、完整 SOP 闭环和离线画面覆盖显示。
- AIDT 完整结果监听、断线状态控制、周期评价、结束后待检测复位和 PENDING→OK/NG/INVALID 录像归档。
- 每个已完成工件周期会在程序目录的 `MissingHoleRecords/yyyyMMdd/漏检孔位统计.csv` 追加项目、工件位、起止时间、判定、总孔数、漏检数量和漏检孔位；不写入检测日志。
- 本地内置烟雾测试覆盖固定定位、近孔、置信度、菜单、日志、ROI、四相机拓扑、PLC/双工件和录像路径等逻辑。

## 4. 当前尚未完成的功能

- **现场在线角点诊断**：同一现场原始码流录像离线可检出 3～4 个角点，但在线送入 AIDT 常为 0～1 个。根因尚未确认，不能继续归因于人员遮挡或仅归因于 r92/r98。
- **同帧证据采集**：尚未保存在线实际送入 AIDT 的 BGR 帧、原始 JSON、`request_id`、宽高、置信度/关键点，以及 `PlayM4_InputData` 失败次数和错误码。
- **AIDT 版本一致性**：启动复用已运行服务时未比较配置包 manifest 与各健康端点的 `version_id`，旧服务占端口时仍可能被误复用。
- **AIDT STOP 兜底**：包内 STOP 正常按 `lite_pid.json` 结束进程树，但 PID 文件缺失/失效、状态目录变化或孤儿进程时，应用尚无按端口和命令行精确清理的兜底。
- **漏检孔位图片归档**：当前只有缺孔识别/状态和周期录像，未发现“只保存漏检孔位对应图片”的实现。
- **Windows 开机自启**：应用内未实现注册开机启动；现场建议暂由任务计划程序配置，是否集成到软件仍待确认。
- 现场相机、PLC、真实 AIDT r98 和生产节拍的整机验证尚未完成；本地烟雾测试不能替代现场验收。

## 5. 关键目录、文件及其职责

| 路径 | 职责 |
| --- | --- |
| `SOPMistakeProofing.sln` / `SOPMistakeProofing.csproj` | .NET 8 WinForms x64 解决方案；引用海康、HSL、AIDT 客户端和本机 SDK 路径。 |
| `Program.cs` | 程序入口、跳过登录、命令行诊断模式和内置烟雾测试。 |
| `Common/Models/ProjectParameters.cs` | 项目、相机、工件、PLC、定位、置信度、近孔和存储参数模型。 |
| `Common/Services/ProjectParameterService.cs` | `ProjectManagerService` 实现；以程序目录为根读写项目清单和参数。 |
| `Common/Services/ProjectConfigurationNormalizer.cs` | 旧配置迁移、默认值/范围归一化和生产拓扑校验。 |
| `Common/Controls/FolderPathEditor.cs` | PropertyGrid 目录选择编辑器。 |
| `Core/Camera/Services/HikvisionPreviewService.cs` | 海康取流、PlayCtrl 解码、实时帧回调、录像和覆盖绘制。 |
| `Core/Camera/Services/OfflineVideoPlaybackService.cs` | 离线视频原速播放、200 ms 抽帧和覆盖绘制。 |
| `Core/Detection/Services/AidtDetectionClient.cs` | 向单路 AIDT Runtime 发送图像并解析检测结果。 |
| `Core/Detection/Services/AidtSopFullResultClient.cs` / `AidtSopResultMonitor.cs` | 完整结果读取、游标/快照、重试和业务状态发布。 |
| `Core/Detection/Services/SopSequenceStateMachine.cs` | 双通路步骤推进、候选/完成/漏孔状态与顺序判定。 |
| `Core/Detection/Services/WorkpieceCycleEvaluationService.cs` | 周期结束时生成 OK/NG/Invalid 结论。 |
| `Core/Detection/Services/NearHoleGroupResolver.cs` | 根据顺序相邻与中心距解析近孔组合命中。 |
| `Core/Detection/Services/GunTipTracker.cs` / `GunTipDwellGate.cs` | 多枪嘴轨迹及孔位停留完成判定。 |
| `Forms/FrmMain.cs` / `.Designer.cs` | 主界面、启动编排、相机/AIDT/PLC、自动周期、在线/离线 SOP 和状态显示。 |
| `Forms/FrmActionEdit.cs` / `.Designer.cs` | 四基准点、孔位顺序、相机 ROI 和单孔扩散编辑。 |
| `Forms/FrmConfig.cs` / `.Designer.cs` | 参数树、目录选择及全局 ROI 参数应用。 |
| `bin/<配置>/net8.0-windows7.0/Config/Projects.json` | 运行时当前项目清单。 |
| `bin/<配置>/net8.0-windows7.0/Projects/<项目>/Config/ProjectParameters.json` | 每个项目的实际参数；现场值以此为准。 |

## 6. 已修改文件及修改目的

当前工作树未提交，修改按职责归并如下：

- `Common/Models/ProjectParameters.cs`、`Common/Services/ProjectConfigurationNormalizer.cs`：新增/规范定位模式、自动采集、置信度、近孔、目录和全局 ROI 参数。
- `Common/Controls/FolderPathEditor.cs`（未跟踪）：参数页目录选择器。
- `Core/Camera/Services/HikvisionPreviewService.cs`、`OfflineVideoPlaybackService.cs`：实时/离线抽帧、覆盖显示和原生播放处理。
- `Core/Camera/Services/SopHoleOverlayRenderer.cs`（未跟踪）、`Core/Detection/Models/SopHoleOverlayItem.cs`（未跟踪）：孔位状态覆盖数据与绘制。
- `Core/Detection/Models/MultiCameraDetectionModels.cs`、`SopSequenceJudgeResult.cs`：检测证据和 SOP 判定结果字段。
- `Core/Detection/Services/AidtSopFullResultClient.cs`、`AidtSopResultMonitor.cs`：完整结果同步、健康判断、错误去重和重连。
- `Core/Detection/Services/SopSequenceStateMachine.cs`、`WorkpieceCycleEvaluationService.cs`：双通路推进、漏孔/候选状态与周期结算。
- `Core/Detection/Services/NearHoleGroupResolver.cs`、`GunTipTracker.cs`、`GunTipDwellGate.cs`（未跟踪）：近孔组合、枪嘴轨迹与停留门控。
- `Core/Detection/Services/MissingHoleRecordService.cs`（未跟踪）：按日期将每个已完成周期的漏检孔位追加到独立 UTF-8 CSV。
- `Forms/FrmActionEdit.cs` / `.Designer.cs`：基准点、SOP 孔位和局部 ROI 扩散编辑。
- `Forms/FrmConfig.cs` / `.Designer.cs`：参数页目录选择和全局 ROI 修改处理。
- `Forms/FrmMain.cs` / `.Designer.cs`：主 UI、AIDT/相机自动初始化、定位模式、自动周期、置信度过滤、近孔、日志、表格与状态复位。
- `Program.cs`：直接进入主界面并扩充烟雾测试。

`../AIDT_SOP.zip`、`../AIDT_Update/`、`../video/`、`../sop_ai/`、`outputs/`、`tmp/` 和操作手册/表格等也处于未跟踪状态，多为运行包、样本、产物或文档；在明确发布范围前不要执行 `git add --all`。

## 7. 启动、构建和测试命令

在 `E:\Project\SOPMistakeProofing\SOPMistakeProofing` 执行：

```powershell
# Debug 构建
dotnet msbuild SOPMistakeProofing.sln /t:Build /p:Configuration=Debug /v:minimal

# 启动软件（也可直接运行同目录 EXE）
.\bin\Debug\net8.0-windows7.0\SOPMistakeProofing.exe

# 不连接现场硬件的内置逻辑烟雾测试
.\bin\Debug\net8.0-windows7.0\SOPMistakeProofing.exe --smoke-test

# 需要 AIDT 服务/本机原生客户端的测试
.\bin\Debug\net8.0-windows7.0\SOPMistakeProofing.exe --aidt-smoke-test
.\bin\Debug\net8.0-windows7.0\SOPMistakeProofing.exe --aidt-full-result-smoke-test

# 双视频离线闭环
.\bin\Debug\net8.0-windows7.0\SOPMistakeProofing.exe --dual-video-offline-test <CAM1视频> <CAM2视频>
```

AIDT 也可在参数所指运行包中手动执行 `start.cmd`/`START.cmd` 并选择 4 路；停止使用同包的 `STOP.cmd`。不要混用不同版本包的启动与停止脚本。

## 8. 已验证结果、已知问题和风险

### 本次已验证

- 2026-09-02：Debug 构建成功，0 错误。
- 2026-09-02：`--smoke-test` 返回 `SMOKE_TEST_OK`；固定角点到位、近孔、置信度过滤、自动预览/自动检测、菜单/日志、SOP 表、PLC/双工件和录像归档相关检查均为 `PASS`。
- 上述验证属于本地编译与无硬件逻辑验证；未执行现场相机、PLC 或真实 AIDT 推理验收。

### 已知问题和风险

- 在线与离线角点结果不一致是当前最高风险，尚无“同一实际送检帧”的证据链。
- 在线录像保存的是相机原始压缩码流，而在线 AIDT 使用 PlayCtrl 解码帧；录像离线正常不能证明在线送检帧正常。
- `HikvisionPreviewService` 的 PlayCtrl 输入缓冲区为 2 MB，`PlayM4_InputData` 仅短暂重试后返回；缺少失败日志，存在缓冲溢出/丢包风险。
- 在线帧缓存与高频复制对 2560×1440 YV12 帧可能造成较大内存和 GC 压力；是否为现场主因待确认。
- r98 可热加载 `control/sop_tuning.yaml`；即使 `version_id` 相同，阈值文件不同也会产生结果差异。
- 源码中的旧项目兼容默认 AIDT 目录仍指向 r92；新项目/现场必须核对实际 `ProjectParameters.json` 的包目录。
- 工作树存在 17 个已跟踪修改文件和多个未跟踪源码/外部产物，尚未形成干净提交；后续合并或发布前需分组审查。
- `.csproj` 的海康 SDK 默认路径是本机绝对路径；换机后需通过 `HikvisionSdkPath` 指定有效 SDK。

## 9. 下一步最合理的开发任务

先完成“在线送检同帧诊断”，不要继续调整角点业务阈值：

1. 在在线 AIDT 返回角点数低于固定模式最小值时，限频保存**实际送入 AIDT 的 BGR 帧**。
2. 同时保存相机号、时间、帧宽高、`request_id`、原始 AIDT JSON、角点框/关键点分数和当前 `version_id`/调参文件摘要。
3. 为 `PlayM4_InputData` 增加失败计数、`PlayM4_GetLastError` 和限频日志，确认是否出现 `NET_PLAYM4_BUF_OVER=511`。
4. 将保存的同一 BGR 帧在现场同一个 r98 Runtime 立即重发；比较在线首次结果和同帧重发结果。
5. 证据确认后再选择修复：调整在线抽帧节拍、扩大 PlayCtrl 缓冲/改善喂流重试，或统一 r98 调参文件。完成后分别跑烟雾测试、真实 AIDT 测试和现场相机验证。

次优先任务：为启动增加 `version_id` 一致性校验；为 STOP 增加严格限定到 AIDT 端口和命令行的孤儿进程兜底；最后实现漏检孔位图片归档。

## 10. 已废弃的方案或不能继续使用的尝试

- 已移除“基于四角点区域平均灰度/灰度分块判断工件到位”的方案：受反光、曝光和人员影响，现场稳定性不足。
- 固定坐标模式不再要求双相机各检测 4 个角点，也不再用角点做透视变换；现行规则是任意相机达到可配置有效点数后开始、双相机均无点后结束。
- 不采用“低于置信度的检测完全不显示”：按用户最终决定可显示，但不得参与 SOP 评估。
- “人员遮挡导致在线角点少”和“仍是 r92 服务”都不能作为当前故障结论；现场在无遮挡、已切 r98 后仍复现。
- 不再通过继续调高/调低角点阈值猜测在线故障，必须先取得实际送检帧与原始回执。
- 不允许无差别结束所有 `python.exe`，以免误杀其他 Python 应用。

## 长期开发约束

- 新增函数或方法必须添加清晰、简洁的注释。
- WinForms 控件和事件尽量保持 Designer 可见；修改 ListView 列时必须同步检查所有 `SubItems[index]` 和烟雾测试。
- 区分“构建通过、烟雾测试通过、AIDT 服务健康、现场硬件验证、生产验收”，不可互相替代。
