import logging
from contextlib import asynccontextmanager

from fastapi import FastAPI, File, HTTPException, UploadFile
from fastapi.responses import JSONResponse
from starlette.concurrency import run_in_threadpool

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

    @app.post("/predict")
    async def predict(file: UploadFile = File(...)):
        model = engine()
        try:
            data = await file.read(MAX_BYTES + 1)
        finally:
            await file.close()
        try:
            return await run_in_threadpool(model.predict, data, file.content_type)
        except ImageError:
            raise
        except Exception as exc:
            log.error("Inference failed type=%s", type(exc).__name__)
            raise HTTPException(503, "Model unavailable") from exc

    return app


app = create_app()
