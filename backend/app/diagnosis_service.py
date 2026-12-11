import asyncio
import logging
import math
import time
from collections import defaultdict, deque
from uuid import uuid4

import httpx
from pydantic import ValidationError

from . import images
from .db import utcnow
from .errors import ApiError
from .knowledge import DISEASES, serialize
from .models import Diagnosis
from .repository import get_plant
from .responses import ModelPrediction

log = logging.getLogger(__name__)


def validate_prediction(value):
    result = ModelPrediction.model_validate(value).model_dump(exclude_none=True)
    if result["model_version"].startswith("mnv3s-a4-") and "confidence_threshold" not in result:
        raise ValueError("Missing four-class confidence threshold")
    top = result["top_k"]
    if (
        result["label"] not in DISEASES
        or any(item["label"] not in DISEASES for item in top)
        or len({item["label"] for item in top}) != 3
        or result["label"] != top[0]["label"]
        or abs(result["confidence"] - top[0]["p"]) > 1e-6
        or any(top[i]["p"] < top[i + 1]["p"] for i in range(2))
        or sum(item["p"] for item in top) > 1.000001
    ):
        raise ValueError("Inconsistent model response")
    return result


class DiagnosisService:
    def __init__(self, runtime, client=None):
        self.rt = runtime
        self.client = client or httpx.AsyncClient(
            base_url=runtime.settings.model_server_url.rstrip("/"),
            timeout=httpx.Timeout(10),
            trust_env=False,
        )
        self.requests = defaultdict(deque)

    def rate_limit(self, plant_id):
        # Bound repeated CPU/image work to six attempts/minute/plant, including failed model calls.
        now = time.monotonic()
        attempts = self.requests[plant_id]
        while attempts and attempts[0] <= now - 60:
            attempts.popleft()
        if len(attempts) >= 6:
            raise ApiError(
                429,
                "RATE_LIMITED",
                "Chụp ảnh quá nhanh, vui lòng chờ.",
                max(1, math.ceil(attempts[0] + 60 - now)),
            )
        attempts.append(now)

    async def diagnose(self, plant_id, data, content_type):
        async with self.rt.db.sessions() as session:
            await get_plant(session, plant_id)
        self.rate_limit(plant_id)
        image = await asyncio.to_thread(images.decode, data, content_type)
        await asyncio.to_thread(images.require_diagnosis_detail, image)
        identity, now = uuid4(), utcnow()
        path = await asyncio.to_thread(images.save, image, self.rt.settings.image_store_dir, now, identity)
        try:
            try:
                # Send ORIGINAL bytes: JPEG re-encoding must not alter the model's input/parity.
                async with asyncio.timeout(10):
                    response = await self.client.post(
                        "/predict",
                        files={"file": ("leaf", data, content_type)},
                        timeout=10,
                    )
                response.raise_for_status()
                prediction = validate_prediction(response.json())
            except (httpx.HTTPError, TimeoutError, ValueError, ValidationError) as exc:
                log.warning("Model request failed type=%s", type(exc).__name__)
                raise ApiError(502, "MODEL_UNAVAILABLE", "Dịch vụ chẩn đoán chưa sẵn sàng.") from exc
            threshold = prediction.pop("confidence_threshold", self.rt.settings.conf_threshold)
            row = Diagnosis(
                id=identity,
                plant_id=plant_id,
                created_at=utcnow(),
                uncertain=prediction["confidence"] < threshold,
                image_path=str(path),
                **prediction,
            )
            async with self.rt.db.sessions() as session, session.begin():
                session.add(row)
            result = serialize(row)
        except BaseException:
            try:
                await asyncio.to_thread(path.unlink, missing_ok=True)
            except OSError:
                log.warning("Failed to clean image id=%s", identity)
            raise
        self.rt.hub.broadcast(dict(type="diagnosis", plant_id=plant_id, diagnosis=result))
        return result

    async def close(self):
        await self.client.aclose()
