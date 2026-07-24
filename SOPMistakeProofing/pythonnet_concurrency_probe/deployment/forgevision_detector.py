"""ForgeVision 自动生成的 Ultralytics Python.NET 推理接口。"""

from __future__ import annotations

import ctypes
import json
import math
import os
from pathlib import Path
from time import perf_counter

MODULE_DIR = Path(__file__).resolve().parent
os.environ.setdefault("YOLO_CONFIG_DIR", str(MODULE_DIR / ".ultralytics"))

import numpy as np
from ultralytics import YOLO

_detector = None
_settings = {}
_task = "unknown"


def _json_response(payload: dict) -> str:
    """把 Python 字典序列化为 C# 可直接反序列化的 UTF-8 JSON。"""
    return json.dumps(payload, ensure_ascii=False, separators=(",", ":"))


def _load_settings() -> dict:
    """读取部署配置，并把相对模型路径解析到部署包目录。"""
    config_path = MODULE_DIR / "deployment_config.json"
    settings = json.loads(config_path.read_text(encoding="utf-8"))
    model_path = Path(str(settings["model_path"]))
    if not model_path.is_absolute():
        settings["model_path"] = str((MODULE_DIR / model_path).resolve())
    return settings


def initialize_detector(model_path=None, confidence=None, iou=None, device=None, imgsz=None):
    """加载一次 YOLO 模型并保存推理参数，成功或失败均返回状态 JSON。"""
    global _detector, _settings, _task
    try:
        _settings = _load_settings()
        overrides = {
            "model_path": model_path,
            "confidence": confidence,
            "iou": iou,
            "device": device,
            "imgsz": imgsz,
        }
        for key, value in overrides.items():
            if value is not None:
                _settings[key] = value
        _detector = YOLO(str(_settings["model_path"]))
        _task = str(getattr(_detector, "task", "unknown") or "unknown")
        names = getattr(_detector, "names", {})
        return _json_response({
            "success": True,
            "message": "模型初始化成功",
            "task": _task,
            "model_path": str(_settings["model_path"]),
            "names": names,
        })
    except Exception as error:
        _detector = None
        return _json_response({"success": False, "message": f"模型初始化失败: {error}"})


def _bitmap_to_bgr(address: int, width: int, height: int, stride: int) -> np.ndarray:
    """将 Bitmap.LockBits 的 Scan0 和步幅映射为不复制的 BGR Numpy 视图。"""
    if address <= 0 or width <= 0 or height <= 0 or stride == 0:
        raise ValueError("Bitmap 指针、宽高或步幅无效")
    row_bytes = abs(int(stride))
    if row_bytes < width * 3:
        raise ValueError("Bitmap 步幅小于一行 24bpp 像素数据")
    buffer_type = ctypes.c_uint8 * (row_bytes * height)
    buffer = buffer_type.from_address(int(address))
    rows = np.ctypeslib.as_array(buffer).reshape(height, row_bytes)
    image = rows[:, : width * 3].reshape(height, width, 3)
    return np.flipud(image) if stride < 0 else image


def _class_name(names, class_id: int) -> str:
    """兼容列表和字典形式的 Ultralytics 类别名称。"""
    if isinstance(names, dict):
        return str(names.get(class_id, class_id))
    if isinstance(names, (list, tuple)) and 0 <= class_id < len(names):
        return str(names[class_id])
    return str(class_id)


def _convert_output_value(value, value_type: str):
    """按照部署页选择的类型转换映射值或固定值。"""
    if value is None or value_type == "auto":
        return value
    if value_type == "string":
        return str(value)
    if value_type == "int":
        return int(value)
    if value_type == "float":
        return float(value)
    if value_type == "bool":
        if isinstance(value, str):
            return value.strip().lower() in {"true", "1", "yes"}
        return bool(value)
    if value_type == "list":
        return json.loads(value) if isinstance(value, str) else list(value)
    return value


def _field_value(field: dict, values: dict):
    """根据字段的数据来源取得检测值或用户配置的固定值。"""
    source = str(field.get("source", ""))
    raw_value = field.get("constant", "") if source == "constant" else values.get(source)
    return _convert_output_value(raw_value, str(field.get("type", "auto")))


def _format_detection_output(canonical: dict) -> str:
    """按结果级和目标级字段配置组装最终检测 JSON。"""
    schema = _settings.get("output_schema") or {}
    result_fields = schema.get("result_fields") or []
    detection_fields = schema.get("detection_fields") or []
    if not result_fields:
        legacy = dict(canonical)
        legacy["list_result"] = legacy.pop("detections", [])
        return _json_response(legacy)
    formatted_detections = []
    for detection in canonical.get("detections", []):
        detection_values = dict(detection)
        detection_values.update({
            "width": float(detection["xmax"] - detection["xmin"]),
            "height": float(detection["ymax"] - detection["ymin"]),
            "center_x": float((detection["xmin"] + detection["xmax"]) / 2),
            "center_y": float((detection["ymin"] + detection["ymax"]) / 2),
        })
        formatted_item = {}
        for field in detection_fields:
            if bool(field.get("enabled", True)):
                formatted_item[str(field.get("name", ""))] = _field_value(field, detection_values)
        formatted_detections.append(formatted_item)
    result_values = dict(canonical)
    result_values["detections"] = formatted_detections
    output = {}
    for field in result_fields:
        if bool(field.get("enabled", True)):
            output[str(field.get("name", ""))] = _field_value(field, result_values)
    return _json_response(output)


def _error_output(message: str) -> str:
    """使用用户配置的字段结构返回统一检测错误。"""
    return _format_detection_output({
        "success": False, "result": "error", "message": message,
        "task": _task, "image_width": 0, "image_height": 0,
        "inference_ms": 0.0, "is_ng": False, "detection_count": 0, "detections": [],
    })


def _serialize_result(result) -> list[dict]:
    """将 Detect 水平框或 OBB 四点框转换为统一的像素坐标字典。"""
    detections = []
    names = getattr(result, "names", {})
    obb = getattr(result, "obb", None)
    if obb is not None and len(obb) > 0:
        points_batch = obb.xyxyxyxy.detach().cpu().numpy()
        classes = obb.cls.detach().cpu().numpy()
        confidences = obb.conf.detach().cpu().numpy()
        for points, class_value, confidence in zip(points_batch, classes, confidences):
            class_id = int(class_value)
            pixel_points = [[float(x), float(y)] for x, y in points]
            xs = [point[0] for point in pixel_points]
            ys = [point[1] for point in pixel_points]
            angle = math.degrees(math.atan2(
                pixel_points[1][1] - pixel_points[0][1],
                pixel_points[1][0] - pixel_points[0][0],
            ))
            detections.append({
                "class_id": class_id,
                "type": _class_name(names, class_id),
                "confidence": float(confidence),
                "xmin": float(min(xs)), "ymin": float(min(ys)),
                "xmax": float(max(xs)), "ymax": float(max(ys)),
                "angle": float(angle), "points": pixel_points,
            })
        return detections
    boxes = getattr(result, "boxes", None)
    if boxes is None or len(boxes) == 0:
        return detections
    coordinates = boxes.xyxy.detach().cpu().numpy()
    classes = boxes.cls.detach().cpu().numpy()
    confidences = boxes.conf.detach().cpu().numpy()
    for xyxy, class_value, confidence in zip(coordinates, classes, confidences):
        class_id = int(class_value)
        detections.append({
            "class_id": class_id,
            "type": _class_name(names, class_id),
            "confidence": float(confidence),
            "xmin": float(xyxy[0]), "ymin": float(xyxy[1]),
            "xmax": float(xyxy[2]), "ymax": float(xyxy[3]),
            "angle": None, "points": None,
        })
    return detections


def _run_detection(source) -> str:
    """执行一次推理并返回包含耗时、判定和目标列表的统一 JSON。"""
    if _detector is None:
        return _error_output("模型尚未初始化")
    try:
        started = perf_counter()
        predictions = _detector.predict(
            source=source,
            conf=float(_settings.get("confidence", 0.25)),
            iou=float(_settings.get("iou", 0.45)),
            imgsz=int(_settings.get("imgsz", 640)),
            device=str(_settings.get("device", "0")),
            verbose=False,
        )
        result = predictions[0]
        detections = _serialize_result(result)
        configured_ng = _settings.get("ng_class_ids")
        is_ng = bool(detections) if configured_ng is None else any(
            item["class_id"] in configured_ng for item in detections
        )
        original_shape = getattr(result, "orig_shape", (0, 0))
        return _format_detection_output({
            "success": True,
            "result": "ng" if is_ng else "ok",
            "is_ng": is_ng,
            "message": "检测完成",
            "task": _task,
            "image_width": int(original_shape[1]),
            "image_height": int(original_shape[0]),
            "inference_ms": round((perf_counter() - started) * 1000, 3),
            "detection_count": len(detections),
            "detections": detections,
        })
    except Exception as error:
        return _error_output(f"检测失败: {error}")


def detect_cv_image(image_or_address, width=None, height=None, stride=None):
    """检测 BGR Numpy 图像；提供宽高步幅时将首个参数解释为 Bitmap Scan0。"""
    if width is not None and height is not None and stride is not None:
        image = _bitmap_to_bgr(int(image_or_address), int(width), int(height), int(stride))
    else:
        image = np.asarray(image_or_address)
        if image.dtype != np.uint8 or image.ndim != 3 or image.shape[2] != 3:
            return _error_output("输入必须是 BGR uint8 HxWx3 图像")
    return _run_detection(image)


def detect_image(image_path):
    """按文件路径检测单张图片，主要用于部署前自检。"""
    path = Path(str(image_path))
    if not path.is_file():
        return _error_output(f"图片不存在: {path}")
    return _run_detection(str(path))
