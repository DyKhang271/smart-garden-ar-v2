"""Per-client-IP sliding-window limits (Phase 11): all HTTP routes and /diagnose separately.

Runs before auth so unauthenticated floods are bounded too. /health stays exempt for container
healthchecks. In production uvicorn --proxy-headers makes request.client the real client behind Caddy.
"""

import math
import time
from collections import defaultdict, deque

from fastapi.responses import JSONResponse

EXEMPT = {"/health", "/api/v1/health"}


class IpLimiter:
    def __init__(self, general_per_min=120, diagnose_per_min=10, clock=time.monotonic):
        self.limits = {"all": general_per_min, "diagnose": diagnose_per_min}
        self.clock = clock
        self.hits = defaultdict(deque)

    def check(self, ip, bucket):
        """Record one hit; return retry_after_s when the bucket is already full, else None."""
        now = self.clock()
        hits = self.hits[(ip, bucket)]
        while hits and hits[0] <= now - 60:
            hits.popleft()
        if len(hits) >= self.limits[bucket]:
            return max(1, math.ceil(hits[0] + 60 - now))
        hits.append(now)
        return None


def install(app, limiter):
    @app.middleware("http")
    async def limit(request, call_next):
        path = request.url.path
        if path not in EXEMPT:
            ip = request.client.host if request.client else "unknown"
            buckets = ["all"] + (["diagnose"] if path.endswith("/diagnose") else [])
            for bucket in buckets:
                retry = limiter.check(ip, bucket)
                if retry is not None:
                    error = dict(code="RATE_LIMITED", message="Quá nhiều yêu cầu, vui lòng thử lại sau.",
                                 retry_after_s=retry)
                    return JSONResponse({"error": error}, status_code=429)
        return await call_next(request)
