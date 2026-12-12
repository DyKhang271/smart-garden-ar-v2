"""Per-client-IP sliding-window limits (Phase 11): all HTTP routes and /diagnose separately.

Runs before auth so unauthenticated floods are bounded too. /health stays exempt for container
healthchecks. In production uvicorn --proxy-headers makes request.client the real client behind Caddy.
"""

import asyncio
import math
import re
import time
from collections import OrderedDict, deque
from email.message import Message

from fastapi import Request
from fastapi.responses import JSONResponse
from starlette.requests import ClientDisconnect

from .auth import valid
from .images import MAX_BYTES
from .schemas import PumpRequest

EXEMPT = {"/health", "/api/v1/health"}
# Include FastAPI's trailing-slash redirect: a full bucket must not prevent reaching a valid OFF.
PUMP = re.compile(r"^/api/v1/plants/[^/]+/pump/?$")


class IpLimiter:
    def __init__(self, general_per_min=120, diagnose_per_min=10, clock=time.monotonic, max_entries=10000):
        self.limits = {"all": general_per_min, "diagnose": diagnose_per_min}
        self.clock = clock
        self.max_entries = max_entries
        # Ordered by last accepted hit, so global expiry is amortized O(1). Never evict live buckets:
        # cycling through fresh IPs must not reset another client's allowance.
        self.hits = OrderedDict()

    def check(self, ip, bucket):
        """Record one hit; return retry_after_s when the bucket is already full, else None."""
        now = self.clock()
        while self.hits and next(iter(self.hits.values()))[-1] <= now - 60:
            self.hits.popitem(last=False)
        key = (ip, bucket)
        hits = self.hits.get(key)
        if hits is None:
            if len(self.hits) >= self.max_entries:
                oldest = next(iter(self.hits.values()))
                return max(1, math.ceil(oldest[-1] + 60 - now))
            hits = self.hits[key] = deque()
        while hits and hits[0] <= now - 60:
            hits.popleft()
        if len(hits) >= self.limits[bucket]:
            return max(1, math.ceil(hits[0] + 60 - now))
        hits.append(now)
        self.hits.move_to_end(key)
        return None


def is_off_payload(request, body):
    """Only a request the pump route can validate as OFF gets the safety exemption."""
    # Match FastAPI's strict JSON Content-Type handling, including application/*+json.
    media = Message()
    media["content-type"] = request.headers.get("content-type", "")
    if media.get_content_maintype() != "application":
        return False
    subtype = media.get_content_subtype()
    if subtype != "json" and not subtype.endswith("+json"):
        return False
    try:
        payload = PumpRequest.model_validate_json(body)
    except (ValueError, RecursionError):
        return False
    return payload.action == "off"


def install(app, limiter):
    def guard(app):
        images = asyncio.Semaphore(1)
        async def middleware(scope, receive, send):
            if scope["type"] != "http":
                return await app(scope, receive, send)
            request = Request(scope, receive)
            path = scope["path"].rstrip("/")
            protected = path.startswith("/api/v1/") and request.method in {"POST", "PUT", "PATCH"}
            authorized = protected and valid(
                request.headers.get("X-API-Key"), scope["app"].state.runtime.settings
            )
            pump = authorized and PUMP.fullmatch(path)
            ip = request.client.host if request.client else "unknown"

            async def reject(status, code, message, **extra):
                response = JSONResponse(
                    {"error": dict(code=code, message=message, **extra)}, status_code=status
                )
                await response(scope, receive, send)

            def quota():
                retry = limiter.check(ip, "all")
                if not retry and path.endswith("/diagnose"):
                    retry = limiter.check(ip, "diagnose")
                return retry

            if path not in EXEMPT and not pump and (retry := quota()):
                return await reject(429, "RATE_LIMITED", "Quá nhiều yêu cầu.", retry_after_s=retry)
            if not protected:
                return await app(scope, receive, send)
            if not authorized:
                return await reject(401, "UNAUTHORIZED", "API key thiếu hoặc không hợp lệ.")
            # Bound the multipart envelope before FastAPI parses it; OFF has its own small JSON budget.
            limit = MAX_BYTES + 65536 if path.endswith("/diagnose") else 65536
            async def bounded():
                size = request.headers.get("content-length")
                if size is not None and (not size.isascii() or not size.isdecimal() or len(size) > 19):
                    return await reject(400, "VALIDATION", "Content-Length không hợp lệ.")
                if size is not None and int(size) > limit:
                    return await reject(413, "FILE_TOO_LARGE", "Nội dung vượt giới hạn.")
                body = bytearray()
                try:
                    async for chunk in request.stream():
                        if len(body) + len(chunk) > limit:
                            return await reject(413, "FILE_TOO_LARGE", "Nội dung vượt giới hạn.")
                        body.extend(chunk)
                except ClientDisconnect:
                    return
                if pump and not is_off_payload(request, body) and (retry := quota()):
                    return await reject(429, "RATE_LIMITED", "Quá nhiều yêu cầu.", retry_after_s=retry)
                async def replay():
                    nonlocal body
                    if body is None:
                        return await receive()
                    data, body = bytes(body), None
                    return {"type": "http.request", "body": data, "more_body": False}
                return await app(scope, replay, send)
            if path.endswith("/diagnose"):
                if images.locked():
                    return await reject(429, "RATE_LIMITED", "Đang xử lý ảnh khác.", retry_after_s=1)
                async with images:
                    return await bounded()
            return await bounded()
        return middleware
    app.add_middleware(guard)
