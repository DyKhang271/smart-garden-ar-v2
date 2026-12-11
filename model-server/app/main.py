import asyncio
import logging
from contextlib import asynccontextmanager

from fastapi import FastAPI, HTTPException, Request
from fastapi.responses import JSONResponse
from starlette.concurrency import run_in_threadpool
from starlette.datastructures import UploadFile
from starlette.formparsers import MultiPartException, MultiPartParser

from .config import Settings
from .inference import MAX_BYTES, Engine, ImageError

log = logging.getLogger(__name__)


def create_app(settings=None):
    @asynccontextmanager
    async def lifespan(app):
        config = settings or Settings()
        app.state.engine = None
        try:
            app.state.engine = Engine(config)
        except Exception as exc:
            log.error("Model unavailable directory=%s type=%s", config.model_dir, type(exc).__name__)
        yield

    app = FastAPI(title="Smart Garden internal model server", version="0.6.0", lifespan=lifespan)

    @app.exception_handler(ImageError)
    async def bad_image(request, exc):
        return JSONResponse({"error": {"code": exc.code, "message": exc.message}}, status_code=exc.status)

    def engine():
        if app.state.engine is None:
            raise HTTPException(503, "Model unavailable")
        return app.state.engine

    @app.get("/health")
    def health():
        return JSONResponse(
            {"status": "ok" if app.state.engine else "unavailable"},
            status_code=200 if app.state.engine else 503,
        )

    @app.get("/model/info")
    def info():
        return engine().info()

    slots = asyncio.Semaphore(1)  # A decoded 20 MP RGB image alone takes ~60 MB.

    @app.post("/predict", openapi_extra={"requestBody": {"required": True, "content": {
        "multipart/form-data": {"schema": {"type": "object", "required": ["file"], "properties": {
            "file": {"type": "string", "format": "binary"}}}}}}})
    async def predict(request: Request):
        model = engine()
        if slots.locked():
            raise HTTPException(503, "Model busy")
        limit = MAX_BYTES + 65536
        size = request.headers.get("content-length")
        if size is not None and (not size.isascii() or not size.isdecimal() or len(size) > 19):
            raise HTTPException(400, "Invalid Content-Length")
        if size is not None and int(size) > limit:
            raise ImageError(413, "FILE_TOO_LARGE", "Ảnh vượt quá 5 MB.")
        if request.headers.get("content-type", "").split(";", 1)[0].strip().lower() != "multipart/form-data":
            raise HTTPException(422, "Expected multipart file")
        consumed = 0
        async def bounded():
            nonlocal consumed
            async for chunk in request.stream():
                consumed += len(chunk)
                if consumed > limit:
                    raise MultiPartException("Body too large")  # Parser closes any partial spool.
                yield chunk
        async with slots:
            try:
                form = await MultiPartParser(request.headers, bounded(), max_files=1, max_fields=0).parse()
            except (MultiPartException, ValueError) as exc:
                if consumed > limit:
                    raise ImageError(413, "FILE_TOO_LARGE", "Ảnh vượt quá 5 MB.") from exc
                raise HTTPException(400, "Invalid multipart body") from exc
            try:
                file = form.get("file")
                if not isinstance(file, UploadFile):
                    raise HTTPException(422, "Missing file")
                data = await file.read(MAX_BYTES + 1)
                media = file.content_type
            finally:
                await form.close()
            try:
                return await run_in_threadpool(model.predict, data, media)
            except ImageError:
                raise
            except Exception as exc:
                log.error("Inference failed type=%s", type(exc).__name__)
                raise HTTPException(503, "Model unavailable") from exc

    return app


app = create_app()
