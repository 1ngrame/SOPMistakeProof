# .NET 8 海康视频抽帧与 YoloDotNet CUDA 人员检测

## 已确认基线

- .NET Framework 4.8 功能基线提交：`d796366`
- .NET 8 迁移分支：`codex/net8-yolodotnet-gpu`
- 相机：`192.168.1.64:8000`，通道 1，子码流
- 主界面 `pictureBox1` 已通过真实相机预览验证
- `Models/yolov8n.onnx` 输出形状：`1x84x8400`
- 真实相机截图检出 `person` 1 个，置信度约 `0.461`

## 实施结构

1. HCNetSDK 负责设备登录和实时码流回调。
2. PlayCtrl 负责码流解码，并继续渲染到原 `pictureBox1`。
3. 解码回调按相机实际帧率提供 YV12 帧，模型忙时直接丢弃新帧。
4. 后台任务只处理最新帧；推理忙时直接丢弃新帧，不建立积压队列。
5. YoloDotNet 2.3.0 通过 ONNX Runtime CUDA 在 GPU 0 执行 `yolov8n.onnx`，只保留 COCO 类别 0：`person`。
6. PlayCtrl 绘图回调把最新检测框、类别和置信度绘制到实时视频。
7. 停止检测或关闭窗体时依次停止推理、停止预览并释放模型与原生句柄。

## 验证要求

- .NET 8 Debug/x64 构建通过。
- HCNetSDK 和 PlayCtrl 启动成功。
- 主界面视频保持连续显示。
- 有人进入画面时出现绿色 `person` 检测框。
- 无人时不保留过期检测框。
- 停止检测后框和视频均停止，重新开始可恢复。

## RTX 4060 Laptop GPU 基准

- YoloDotNet 纯模型连续 200 帧：稳定约 `109.37 FPS`，平均 `9.14 ms`。
- 生产检测函数（YV12 转换、letterbox、CUDA 推理、结果映射）连续 200 帧：稳定约 `73.24 FPS`，平均 `13.65 ms`。
- 实际相机检测 FPS 还受相机输出帧率限制；25 FPS 码流的单相机上限约为 25 FPS。
- 2026-07-24 解锁后实机连续运行 25 秒：主界面实时视频与绿色 `person` 框均正常，结束时 `16.0 FPS`、峰值 `26.0 FPS`、推理约 `30.0 ms`，同帧检出 2 人。
