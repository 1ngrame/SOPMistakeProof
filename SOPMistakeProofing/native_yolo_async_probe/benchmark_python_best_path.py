"""Benchmark the current Ultralytics/PyTorch path with 3200x1800 images."""

from __future__ import annotations

import json
import statistics
import sys
from time import perf_counter

from ultralytics import YOLO


def consume_results(results) -> str:
    """Forces GPU result transfer and JSON serialization to approximate the current Python.NET response path."""
    payload = []
    for result in results:
        boxes = result.boxes
        if boxes is None:
            payload.append([])
            continue
        coordinates = boxes.xyxy.detach().cpu().tolist()
        classes = boxes.cls.detach().cpu().tolist()
        confidences = boxes.conf.detach().cpu().tolist()
        payload.append(
            [
                {
                    "class_id": int(class_id),
                    "confidence": float(confidence),
                    "xyxy": coordinate,
                }
                for coordinate, class_id, confidence in zip(
                    coordinates, classes, confidences
                )
            ]
        )
    return json.dumps(payload, separators=(",", ":"))


def run_mode(model: YOLO, image_path: str, batch: int, image_count: int) -> dict:
    """Runs either single-image calls or two-image batches and reports full Python-side latency."""
    call_count = image_count // batch
    durations = []
    source = image_path if batch == 1 else [image_path] * batch
    for _ in range(call_count):
        started = perf_counter()
        results = model.predict(
            source=source,
            imgsz=640,
            device="0",
            conf=0.25,
            iou=0.45,
            verbose=False,
        )
        consume_results(results)
        durations.append((perf_counter() - started) * 1000.0)
    return {
        "batch": batch,
        "images": image_count,
        "calls": call_count,
        "total_ms": round(sum(durations), 3),
        "average_call_ms": round(statistics.mean(durations), 3),
        "average_image_ms": round(sum(durations) / image_count, 3),
        "p95_call_ms": round(sorted(durations)[int(len(durations) * 0.95) - 1], 3),
    }


def main() -> int:
    """Loads and warms the model before comparing 100 single images with 50 batches of two."""
    if len(sys.argv) != 3:
        print("Usage: benchmark_python_best_path.py <model.pt> <3200x1800-image>")
        return 2
    model = YOLO(sys.argv[1])
    for _ in range(5):
        consume_results(
            model.predict(
                source=sys.argv[2],
                imgsz=640,
                device="0",
                conf=0.25,
                iou=0.45,
                verbose=False,
            )
        )
    print(json.dumps(run_mode(model, sys.argv[2], 1, 100), ensure_ascii=False))
    print(json.dumps(run_mode(model, sys.argv[2], 2, 100), ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
