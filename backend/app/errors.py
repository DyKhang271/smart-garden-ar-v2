import logging

from fastapi import Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from sqlalchemy.exc import SQLAlchemyError
from starlette.exceptions import HTTPException


class ApiError(Exception):
    def __init__(self, status, code, message, retry_after_s=None):
        self.status, self.code, self.message, self.retry_after_s = status, code, message, retry_after_s


def install(app):
    @app.exception_handler(ApiError)
    async def api_error(request: Request, exc: ApiError):
        error = dict(code=exc.code, message=exc.message)
        if exc.retry_after_s is not None:
            error["retry_after_s"] = exc.retry_after_s
        return JSONResponse({"error": error}, status_code=exc.status)

    @app.exception_handler(RequestValidationError)
    async def validation(request, exc):
        return await api_error(request, ApiError(422, "VALIDATION", "Dữ liệu yêu cầu không hợp lệ."))

    @app.exception_handler(HTTPException)
    async def http_error(request, exc):
        return await api_error(request, ApiError(exc.status_code, "HTTP_ERROR", "Yêu cầu không hợp lệ."))

    @app.exception_handler(SQLAlchemyError)
    async def db_error(request, exc):
        return await api_error(request, ApiError(503, "DB_UNAVAILABLE", "Cơ sở dữ liệu chưa sẵn sàng."))

    @app.exception_handler(Exception)
    async def unexpected(request, exc):
        logging.getLogger(__name__).error("request failed type=%s", type(exc).__name__)
        return await api_error(request, ApiError(500, "INTERNAL_ERROR", "Có lỗi xử lý yêu cầu."))
