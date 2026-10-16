import json
from pathlib import Path

from .errors import ApiError

DISEASES = json.loads((Path(__file__).parent / "kb/diseases.vi.json").read_text(encoding="utf-8"))
LABELS_VI = {label: entry["label_vi"] for label, entry in DISEASES.items()}


def disease(label):
    if label not in DISEASES:
        raise ApiError(404, "DISEASE_NOT_FOUND", "Không tìm thấy nhãn bệnh.")
    return DISEASES[label]


def serialize(row):
    from .db import iso

    kb = disease(row.label)
    return dict(
        id=str(row.id),
        plant_id=row.plant_id,
        created_at=iso(row.created_at),
        label=row.label,
        label_vi=kb["label_vi"],
        confidence=row.confidence,
        uncertain=row.uncertain,
        top_k=row.top_k,
        model_version=row.model_version,
        inference_ms=row.inference_ms,
        advice=None
        if row.uncertain
        else {key: kb[key] for key in ("summary", "actions", "prevention", "severity", "sources")},
    )
