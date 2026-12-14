"""Analyse one or more local Wrenchkin development logs. No network or third-party imports."""
import argparse
from collections import Counter
import json
from statistics import median
from pathlib import Path


def inspect(report):
    if report.get("schema") not in {"wrenchkin-qa-v1", "wrenchkin-qa-v2"}:
        raise ValueError("Unsupported QA schema")
    samples = report.get("samples", [])
    legs = report.get("legs", [])
    rows, flags = [], []
    if report.get("errors", 0):
        flags.append("Unity error recorded")
    if report.get("droppedSamples") or report.get("droppedEvents"):
        flags.append("History truncated; absence of incidents is not proof")
    if not legs:
        flags.append("No per-run evidence")
    for leg in legs:
        attempt = leg["attempt"]
        route = [r for r in samples if r["attempt"] == attempt]
        issues = []
        if leg["result"] == "Delivered" and leg["creditsAfter"] - leg["creditsBefore"] != leg["reward"]:
            issues.append("Payout mismatch")
        if leg["stalls"]:
            issues.append("Stopped under throttle")
        if leg["tows"]:
            issues.append("Recovery required")
        if leg["nearRollSeconds"] > .3:
            issues.append("Severe tilt")
        if leg["frames"] < 120:
            issues.append("Too few frames to grade pacing")
        elif leg["p95Ms"] > 34 or leg["hitches"] / leg["frames"] > .02:
            issues.append("Frame pacing outside 30 fps budget")
        markers = []
        for e in report.get("events", []):
            if e["attempt"] != attempt or e["type"] not in ("tow", "player_marker"):
                continue
            # Only use preceding samples. Towing changes position immediately.
            before = [r for r in route if 0 <= e["t"] - r["t"] <= 2]
            markers.append(dict(time=e["t"], event=e["type"], detail=e["detail"], previous=before))
        zones = Counter((int(r["z"] // 2) * 2, r["phase"]) for r in route if r["stallSeconds"] >= 1)
        rows.append(dict(attempt=attempt, mission=leg["mission"], result=leg["result"],
                         seconds=round(leg["seconds"], 2), issues=issues, markers=markers,
                         pair_metre_stall_bins=[dict(z=z, phase=p, samples=n) for (z,p), n in zones.most_common()],
                         metrics=leg))
    return dict(flags=flags, runs=rows, completed=sorted({r["mission"] for r in rows if r["result"] == "Delivered"}),
                input_to_physics_ms=report.get("inputToPhysicsMeanMs"), version=report.get("revision"))


def aggregate(reports):
    """Deduplicate identical files and separate builds and hardware configurations."""
    groups = {}
    seen = set()
    for report in reports:
        identity = json.dumps(report, sort_keys=True)
        if identity in seen:
            continue
        seen.add(identity)
        for run in inspect(report)["runs"]:
            leg = run["metrics"]
            first = next((s for s in report.get("samples", []) if s["attempt"] == run["attempt"]), {})
            parts = tuple(first.get(k) for k in ("wheels","motor","battery","carrier"))
            key = (report.get("revision"),report.get("device"),leg["mission"],parts)
            bucket = groups.setdefault(key, dict(outcomes=Counter(), durations=[], p95=[], stalls=Counter(),
                                                assists=0, stalled=0, attempts=0, markers=0))
            bucket["outcomes"][leg["result"]] += 1
            bucket["attempts"] += 1
            bucket["assists"] += leg["tows"] > 0
            bucket["stalled"] += leg["stalls"] > 0
            bucket["markers"] += sum(m["event"] == "player_marker" for m in run["markers"])
            if leg["result"] == "Delivered":
                bucket["durations"].append(leg["seconds"])
            if leg["frames"] >= 120:
                bucket["p95"].append(leg["p95Ms"])
            # Count affected runs, not hundreds of samples from the same incident.
            for zone in run["pair_metre_stall_bins"]:
                bucket["stalls"][(zone["phase"],zone["z"])] += 1
    summary = []
    for (revision,device,mission,parts), data in groups.items():
        durations, p95 = data.pop("durations"), data.pop("p95")
        hotspots = data.pop("stalls")
        summary.append(dict(revision=revision,device=device,mission=mission,parts=parts,
                            median_delivery_seconds=median(durations) if durations else None,
                            median_run_p95_ms=median(p95) if p95 else None,
                            bottlenecks=[dict(phase=k[0],z=k[1],affected_runs=n) for k,n in hotspots.most_common()],
                            **data))
    return summary


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("logs", nargs="+", type=Path)
    reports = [json.loads(path.read_text(encoding="utf-8-sig")) for path in parser.parse_args().logs]
    print(json.dumps(dict(comparison=aggregate(reports), detail=[inspect(r) for r in reports]),indent=2))
