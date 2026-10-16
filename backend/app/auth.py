import secrets

from fastapi import Depends, Request
from fastapi.security import APIKeyHeader

from .errors import ApiError

header = APIKeyHeader(name="X-API-Key", auto_error=False)


def valid(key, settings):
    return bool(key and secrets.compare_digest(key.encode(), settings.api_key.get_secret_value().encode()))


def authenticate(request: Request, key: str | None = Depends(header)):
    if not valid(key, request.app.state.runtime.settings):
        raise ApiError(401, "UNAUTHORIZED", "API key thiếu hoặc không hợp lệ.")
