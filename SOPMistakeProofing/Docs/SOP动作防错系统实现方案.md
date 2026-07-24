# SOP 拉铆动作防错系统实现方案

## 1. 系统目标

本系统用于在装配工位上通过海康摄像头实时监控员工拉铆作业过程，判断拉铆枪是否按照预设 SOP 顺序依次完成指定孔位的拉铆动作。

初版系统目标：

- 实时显示工位视频画面；
- 在视频中标记拉铆枪、枪嘴、孔位 ROI、当前 SOP 步骤和检测状态；
- 判断枪嘴是否到达指定孔位 ROI；
- 判断枪体角度、枪嘴指向、停留时间、动作轨迹是否满足有效动作要求；
- 根据 SOP 时序判断孔位拉铆顺序是否正确；
- 出现错序、漏序、重复、超时、动作无效时报警；
- 保存当前异常图像作为追溯证据；
- 按时间、班次统计 OK/NG、良率，并以直方图展示。

## 2. 总体技术路线

系统采用连续视频流检测方式，不采用 PLC 触发拍照方式。

```text
海康摄像头连续视频流
    ↓
WinForm 实时视频显示
    ↓
每 200ms 抽取最新一帧进行 AI 检测
    ↓
YOLO 检测拉铆枪 / 枪嘴 / 工件区域
    ↓
动作事件生成器判断是否形成一次视觉有效拉铆动作
    ↓
SOP 状态机判断该动作孔位顺序是否正确
    ↓
OK / NG / 报警 / 截图 / 统计
```

推荐频率：

```text
视频显示：20~25 FPS
AI 推理：5 FPS，每 200ms 检测一帧
SOP 判断：跟随 AI 推理结果更新
```

## 3. 系统架构

```mermaid
flowchart TD
    A["海康摄像头<br/>RTSP/SDK 视频流"] --> B["视频采集模块"]
    B --> C["帧缓存模块"]
    C --> D["WinForm 实时视频显示"]
    C --> E["抽帧推理调度<br/>5 FPS"]
    E --> F["YOLO 检测模块"]
    F --> G["枪嘴/工具结果解析"]
    G --> H["动作事件生成器<br/>RivetingActionDetector"]
    H --> I["视觉有效拉铆动作事件"]
    I --> J["SOP 时序状态机"]
    J --> K["OK/NG/报警判定"]
    K --> L["异常截图保存"]
    K --> M["检测记录保存"]
    M --> N["良率统计与直方图"]
    K --> D
```

## 4. 核心检测逻辑

### 4.1 两层判断模型

系统必须把“动作是否有效”和“动作顺序是否正确”拆开。

第一层：动作事件层

```text
判断是否发生了一次视觉有效拉铆动作。
输出：孔位 H03 发生一次视觉有效拉铆动作，耗时 1.4 秒。
```

第二层：SOP 顺序层

```text
判断这次有效动作是否发生在当前 SOP 期望孔位。
例如当前应拉 H02，但检测到 H03，则判定错序 NG。
```

这样可以避免逻辑混乱：

```text
H03 这次动作本身可能是视觉有效动作；
但如果当前 SOP 期望 H02，则 SOP 结果仍然是 NG。
```

### 4.2 视觉有效动作判定规则

当前方案已增加一个差异项：可获取拉铆枪启动/停止信号。该信号用于确认工具在视觉有效区域内确实发生了一次工作周期。

如果启用工具信号判定，则动作有效性由两部分组成：

```text
视觉条件：枪嘴位置、枪体角度、枪嘴指向、稳定停留；
工具条件：核心 ROI 内出现拉铆枪启动信号和停止信号。
```

在只有单个 2D 相机、不贴靶标时，视觉仍然不能直接获取深度；但加入拉铆枪启停信号后，可以显著降低“枪嘴悬空但投影落入 ROI”造成的误判。

初版有效动作判定规则如下：

```text
1. 枪嘴先进入目标孔位外围 ROI；
2. 枪嘴再进入目标孔位核心 ROI；
3. 枪体角度符合该孔位配置范围；
4. 枪嘴方向指向孔位中心；
5. 枪嘴在核心 ROI 内稳定停留达到阈值；
6. 停留时间处于合理范围；
7. 停留期间允许少量 YOLO 丢帧；
8. 如果启用工具信号判定，核心 ROI 内必须检测到拉铆枪启动和停止信号；
9. 最后离开核心 ROI 后生成动作完成事件。
```

推荐不要使用单个大 ROI，而是每个孔位配置两个 ROI：

```text
外围 ROI：用于判断靠近过程；
核心 ROI：用于有效动作判定。
```

### 4.3 动作状态机

动作事件生成器内部状态：

```text
Idle
    ↓ 枪嘴进入外围 ROI
Approaching
    ↓ 枪嘴进入核心 ROI
Holding
    ↓ 角度、指向、稳定性、停留时间满足
ValidCandidate
    ↓ 枪嘴离开核心 ROI
Completed
```

如果中途角度不满足、目标丢失、离开 ROI 或停留不足，则输出无效动作或取消当前动作。

启用拉铆枪启停信号后的推荐状态机差异：

```text
Idle
    ↓ 枪嘴进入外围 ROI
Approaching
    ↓ 枪嘴进入核心 ROI
Holding
    ↓ 视觉条件满足，且检测到拉铆枪启动信号
GunStarted
    ↓ 检测到拉铆枪停止信号
ValidCandidate
    ↓ 枪嘴离开核心 ROI
Completed
```

当前代码实现中未额外新增 `GunStarted` 枚举阶段，而是在 `Holding / ValidCandidate` 内部记录：

```text
_hasGunStartSignal
_hasGunStopSignal
_gunStartTime
_gunStopTime
```

当 `RequireGunStartStopSignal = true` 时，只有视觉条件满足且启停信号完整，才会进入有效候选。

### 4.4 动作耗时计算

动作耗时建议分两个时间：

```text
动作总耗时 = 离开核心 ROI 时间 - 进入外围 ROI 时间
核心停留时间 = 离开核心 ROI 时间 - 进入核心 ROI 时间
```

用于判定有效性的主要是“核心停留时间”。

示例：

```text
10:01:02.200 进入 H03 外围 ROI
10:01:02.400 进入 H03 核心 ROI
10:01:03.400 停留满足 1 秒
10:01:03.600 离开 H03 核心 ROI

输出：
孔位：H03
动作总耗时：1.4 秒
核心停留时间：1.2 秒
结果：视觉有效动作
```

### 4.5 为什么要离开核心 ROI 后再确认完成

如果枪嘴进入 ROI 并停留满足时间后立即判定完成，可能导致枪嘴长时间悬停时提前计数。

因此初版建议：

```text
停留时间满足 → 有效候选；
离开核心 ROI → 确认一次动作完成。
```

界面可以在停留满足时提示“动作已满足”，但检测记录建议在离开核心 ROI 后生成。

## 5. 已新增代码类

当前项目已新增一套独立动作判定核心类，路径：

```text
Core/Detection/Models
Core/Detection/Services
```

### 5.1 HoleRoiDefinition

文件：

```text
Core/Detection/Models/HoleRoiDefinition.cs
```

作用：

```text
定义每个拉铆孔位的核心 ROI、外围 ROI、角度范围、最短停留时间、最长允许时间和步骤号。
```

核心字段：

```text
HoleId
StepNo
DisplayName
CoreRoi
OuterRoi
MinAngleDegrees
MaxAngleDegrees
MinStayMilliseconds
MaxStayMilliseconds
Enabled
```

### 5.2 NozzleFrameObservation

文件：

```text
Core/Detection/Models/NozzleFrameObservation.cs
```

作用：

```text
表示单帧 YOLO 检测后的枪嘴/枪体状态。
```

核心字段：

```text
Timestamp
IsDetected
NozzleCenter
GunAngleDegrees
Confidence
GunStartSignal
GunStopSignal
IsGunSignalAvailable
```

后续 YOLO 模块只需要把检测结果转换成该对象，再输入动作判定器。

其中：

```text
GunStartSignal：当前帧是否收到拉铆枪启动信号；
GunStopSignal：当前帧是否收到拉铆枪停止信号；
IsGunSignalAvailable：当前帧是否包含可用工具信号。
```

### 5.3 RivetingActionJudgeConfig

文件：

```text
Core/Detection/Models/RivetingActionJudgeConfig.cs
```

作用：

```text
配置动作有效性判定参数。
```

核心字段：

```text
MinConfidence
MaxLostFrames
MaxPositionJitterPixels
MaxAngleJitterDegrees
MaxPointingErrorDegrees
RequireOuterBeforeCore
CompleteOnLeaveCoreRoi
RequireGunStartStopSignal
```

建议初始值：

```text
MinConfidence = 0.5
MaxLostFrames = 2
MaxPositionJitterPixels = 12
MaxAngleJitterDegrees = 20
MaxPointingErrorDegrees = 45
RequireOuterBeforeCore = true
CompleteOnLeaveCoreRoi = true
RequireGunStartStopSignal = false
```

如果现场已接入拉铆枪启停信号，建议设置：

```text
RequireGunStartStopSignal = true
```

### 5.4 RivetingActionEvent

文件：

```text
Core/Detection/Models/RivetingActionEvent.cs
```

作用：

```text
表示一次拉铆动作事件。
```

核心字段：

```text
HoleId
StepNo
StartTime
HoldQualifiedTime
GunStartTime
GunStopTime
EndTime
DurationMilliseconds
HoldMilliseconds
GunRunMilliseconds
HasGunStartStopSignal
IsValid
Message
```

注意：

```text
该事件表示视觉有效动作，不等价于真实拉铆完成质量确认。
```

启用工具信号后，可通过以下字段追溯工具动作周期：

```text
GunStartTime：拉铆枪启动时间；
GunStopTime：拉铆枪停止时间；
GunRunMilliseconds：启动到停止的耗时。
```

### 5.5 RivetingActionJudgeResult

文件：

```text
Core/Detection/Models/RivetingActionJudgeResult.cs
```

作用：

```text
表示每一帧动作判定后的实时状态，用于 WinForm 界面显示。
```

核心字段：

```text
Stage
CurrentHoleId
HoldMilliseconds
IsInCoreRoi
IsInOuterRoi
IsAngleOk
IsPointingOk
IsStable
Message
CompletedEvent
```

### 5.6 RivetingActionDetector

文件：

```text
Core/Detection/Services/RivetingActionDetector.cs
```

作用：

```text
动作事件生成器。
输入每一帧的 NozzleFrameObservation；
输出每帧判定状态；
当一次动作完成时输出 RivetingActionEvent。
```

调用方式示例：

```csharp
var holes = LoadHoleRoisFromRecipe();
var config = new RivetingActionJudgeConfig
{
    RequireGunStartStopSignal = true
};
var detector = new RivetingActionDetector(holes, config);

// 每 200ms 调用一次
NozzleFrameObservation frame = ConvertYoloResultToObservation(yoloResult);
frame.IsGunSignalAvailable = true;
frame.GunStartSignal = ReadGunStartSignal();
frame.GunStopSignal = ReadGunStopSignal();
RivetingActionJudgeResult result = detector.ProcessFrame(frame);

if (result.CompletedEvent != null && result.CompletedEvent.IsValid)
{
    // 将有效动作事件交给 SOP 状态机判断顺序
    sopStateMachine.ProcessAction(result.CompletedEvent);
}
```

## 6. SOP 时序校验逻辑

### 6.1 标准孔位顺序

示例：

```text
H01 → H02 → H03 → H04 → H05 → H06 → H07 → H08 → H09 → H10
```

系统运行时维护一个当前索引：

```text
currentIndex = 0
expectedHole = H01
```

### 6.2 动作事件与 SOP 比对

当 `RivetingActionDetector` 输出一次有效动作事件：

```text
动作事件：H03，有效，耗时 1.4 秒
```

SOP 状态机执行：

```text
当前期望孔位 = SOP[currentIndex]
实际动作孔位 = event.HoleId

如果实际动作孔位 == 当前期望孔位：
    记录该孔位 OK
    currentIndex++
    进入下一个孔位
否则：
    判定错序 NG
    报警
    保存异常图像
```

### 6.3 SOP 异常类型

需要支持：

```text
错序：当前应拉 H02，但检测到 H04；
漏序：未完成 H02，直接进入后续孔位；
重复：已完成 H02，再次检测到 H02；
超时：当前孔位超过设定时间仍未完成；
动作无效：进入 ROI 但角度、指向、稳定性或停留时间不满足。
```

## 7. WinForm 实时显示建议

主界面建议实时显示：

```text
当前 SOP 名称
当前期望孔位
当前检测孔位
动作阶段：Idle / Approaching / Holding / ValidCandidate / Completed
当前停留时间
枪体角度
枪嘴是否在核心 ROI
枪嘴是否在外围 ROI
角度是否合格
指向是否合格
稳定性是否合格
拉铆枪启动/停止信号是否满足
OK / NG / 报警信息
```

视频叠加内容：

```text
枪嘴检测点
拉铆枪检测框
孔位外围 ROI
孔位核心 ROI
当前期望孔位高亮
错误孔位红色高亮
当前动作状态文字
```

## 8. 异常报警与截图保存

出现以下情况时报警：

```text
孔位顺序错误
当前孔位超时未完成
枪嘴进入错误孔位
枪体角度不符合
枪嘴指向孔位不符合
核心 ROI 内停留时间不足
核心 ROI 内未检测到拉铆枪启动/停止信号
重复拉铆
检测目标连续丢失
```

报警时保存：

```text
报警时间
班次
产品/工单信息
当前 SOP 步骤
期望孔位
实际检测孔位
异常类型
异常描述
当前画面截图
检测框与 ROI 叠加图
```

截图保存建议：

```text
Data/Images/NG/yyyyMMdd/班次/时间_孔位_异常类型.jpg
```

示例：

```text
Data/Images/NG/20260717/白班/103015_H02_WrongSequence.jpg
```

## 9. 检测记录与良率统计

### 9.1 检测记录

每个 SOP 周期结束后保存一条检测记录：

```text
记录ID
产品编号/工单号
开始时间
结束时间
班次
SOP名称
总孔位数
完成孔位数
OK/NG结果
NG孔位
NG类型
异常截图路径
操作员，可选
```

每个孔位步骤保存一条步骤记录：

```text
产品记录ID
孔位编号
标准顺序号
实际完成时间
动作总耗时
核心停留时间
检测结果
异常类型
```

### 9.2 良率统计

统计维度：

```text
日期
班次
小时
产品型号
工单
SOP版本
异常类型
孔位编号
```

核心指标：

```text
检测总数
OK数量
NG数量
良率
错序次数
超时次数
动作无效次数
各孔位 NG 分布
```

良率计算：

```text
良率 = OK数量 / 检测总数 × 100%
```

WinForm 可使用：

```text
System.Windows.Forms.DataVisualization.Charting.Chart
```

推荐图表：

```text
柱状图：每小时 OK/NG 数量
柱状图：各孔位 NG 次数
折线图：良率趋势
饼图：异常类型占比
```

## 10. 关键风险与边界

### 10.1 单目 2D 投影误判风险

由于采用单目 2D 倾斜拍摄，存在以下风险：

```text
枪嘴实际悬浮在孔位上方；
但在 2D 图像投影中落入孔位 ROI；
若角度、停留时间也满足，系统可能误判为视觉有效动作。
```

如果未启用工具信号，在当前约束下：

```text
单个 2D 相机 + 不贴靶标 + 不接工具信号
```

该风险不能彻底消除，只能通过规则降低概率。

如果启用拉铆枪启动/停止信号：

```text
枪嘴悬空但未触发拉铆枪启动/停止信号 → 不判定为有效动作；
枪嘴位于正确核心 ROI，且启停信号完整 → 判定可信度显著提升。
```

因此，启停信号是当前单目 2D 方案中最重要的可靠性增强项。

### 10.2 降低误判措施

初版已采用以下措施：

```text
外围 ROI → 核心 ROI；
枪体角度约束；
枪嘴指向孔位中心；
核心 ROI 内稳定性判断；
最短停留时间；
最长停留时间；
拉铆枪启动/停止信号；
允许短暂丢帧；
离开核心 ROI 后才确认完成；
SOP 当前步骤强绑定。
```

仍需在方案和验收中明确：

```text
系统用于判断拉铆动作过程是否符合视觉规范；
启用拉铆枪启停信号后，可进一步确认工具发生了一次工作周期；
但仍不等价于拉铆质量检测或铆钉成型质量确认。
```

如果客户要求确认真实拉铆完成，建议扩展：

```text
拉铆枪触发/完成信号；
侧向辅助相机；
局部高分辨率相机；
3D/深度信息。
```

## 11. 初版最小可交付范围

初版建议优先完成：

```text
1. 海康视频接入与实时显示；
2. YOLO 模型加载与枪嘴/工具检测；
3. 孔位外围 ROI / 核心 ROI 配置；
4. 动作事件生成器接入；
5. 枪体角度、指向、稳定性、停留时间判断；
6. 拉铆枪启动/停止信号接入，可配置是否强制参与有效动作判定；
7. SOP 孔位顺序配置；
8. SOP 错序、漏序、重复、超时报警；
9. 异常截图保存；
10. 检测记录保存；
11. 按时间/班次统计良率；
12. 良率与异常直方图展示。
```

初版不建议强依赖：

```text
铆钉小目标检测；
真实拉铆力确认；
3D 深度判断；
复杂人体骨骼动作识别；
MES/PLC 深度集成。
```

这些作为后续增强项。

## 12. 一句话总结

本系统初版采用“海康摄像头连续视频流 + YOLO 枪嘴/工具检测 + 外围 ROI/核心 ROI + 枪体角度/枪嘴指向/稳定停留 + 拉铆枪启动/停止信号 + 动作事件生成器 + SOP 时序状态机”的方式，实现拉铆动作的合规判断；当孔位顺序错误、停留不足、角度异常、指向异常、工具信号缺失或超时时进行报警并保存异常图像，同时按时间和班次统计检测良率并以直方图展示。
