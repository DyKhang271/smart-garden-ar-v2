"""Summarize measured Unity frame samples; never substitute Editor data for Honor."""
import argparse
import gzip
import json
import statistics
from pathlib import Path


def percentile(values, fraction):
    values = sorted(values)
    return values[min(len(values) - 1, int((len(values) - 1) * fraction))]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("capture", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    raw = json.loads(gzip.decompress(args.capture.read_bytes()).decode() if args.capture.suffix == ".gz" else args.capture.read_text())
    rows = raw["samples"]
    assert len(rows) > 100 and rows[-1]["elapsed"] >= 59, "Require a complete 60s capture"
    frames = [r["frameMs"] for r in rows if r["frameMs"] > 0]
    windows = {}
    for row in rows:
        windows.setdefault(int(row["elapsed"]), []).append(row["frameMs"])
    complete = [1000 / statistics.mean(ms) for second, ms in windows.items() if 1 <= second <= 58]
    result = {k: v for k, v in raw.items() if k not in {"samples", "renderCounterDefinitions"}}
    result.update(samples=len(rows), duration_s=rows[-1]["elapsed"], average_fps=1000 / statistics.mean(frames),
                  frame_ms_p50=statistics.median(frames), frame_ms_p95=percentile(frames, .95),
                  frame_ms_max=max(frames), minimum_instantaneous_fps=1000 / max(frames),
                  frames_over_33_333ms=sum(ms > 1000 / 30 for ms in frames), min_complete_1s_fps=min(complete),
                  complete_1s_windows_below_30=sum(fps < 30 for fps in complete))
    for field in ["cpuMainMs", "cpuRenderMs", "gpuMs", "timingCpuMainMs", "timingCpuRenderMs", "drawCalls", "triangles"]:
        values = [r.get(field, 0) for r in rows if r.get(field, 0) > 0]
        result[field] = dict(available=bool(values), valid_samples=len(values), median=statistics.median(values) if values else None,
                             p95=percentile(values, .95) if values else None, maximum=max(values) if values else None)
    result["render_counters"] = []
    for index, definition in enumerate(raw.get("renderCounterDefinitions", [])):
        if definition["unit"] == "TimeNanoseconds":
            continue
        values = [r["renderCounterValues"][index] for r in rows if r["renderCounterValues"][index] > 0]
        result["render_counters"].append(dict(**definition, positive_samples=len(values), median=statistics.median(values) if values else None,
                                             p95=percentile(values, .95) if values else None, maximum=max(values) if values else None))
    args.output.write_text(json.dumps(result, indent=2) + "\n")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
