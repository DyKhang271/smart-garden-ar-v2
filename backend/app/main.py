import os
from contextlib import asynccontextmanager
from datetime import datetime, timedelta
from types import SimpleNamespace
from typing import Annotated, Literal
from uuid import UUID

from fastapi import APIRouter, Depends, FastAPI, File, Query, Request, UploadFile, WebSocket
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse, Response
from sqlalchemy import select, text

from . import errors, ip_limit, logging_config
from .auth import authenticate, valid
from .config import Settings
from .db import iso, utcnow
from .images import MAX_BYTES
from .knowledge import disease, serialize
from .markers import issued_target_png, print_pdf
from .models import Alert, Diagnosis, Plant, PumpCommand
from .plant_service import available_devices, change_plant, create_plant
from .pump_service import serialized
from .repository import get_plant, summary
from .responses import (
    AlertResponse,
    CommandStatus,
    DiagnosisResponse,
    Disease,
    ErrorResponse,
    HealthResponse,
    PlantSummary,
    PumpAccepted,
    ReadingSeries,
)
from .runtime import Runtime
from .schemas import PlantCreate, PlantEdit, PumpRequest


def create_app(settings=None, runtime=None):
    logging_config.install()

    @asynccontextmanager
    async def lifespan(app):
        rt = runtime or Runtime(settings or Settings())
        app.state.runtime = rt
        if hasattr(rt, "prepare"):
            await rt.prepare()
        rt.start()
        try:
            yield
        finally:
            await rt.close()

    app = FastAPI(title="Smart Garden AR API", version="0.4.0", lifespan=lifespan)
    errors.install(app)
    limits = settings or SimpleNamespace(
        rate_limit_per_min=int(os.getenv("RATE_LIMIT_PER_MIN", "120")),
        diagnose_ip_per_min=int(os.getenv("DIAGNOSE_IP_PER_MIN", "10")),
    )
    ip_limit.install(app, ip_limit.IpLimiter(limits.rate_limit_per_min, limits.diagnose_ip_per_min))
    if (settings and settings.dev_cors) or (
        not settings and os.getenv("DEV_CORS", "false").lower() == "true"
    ):
        app.add_middleware(CORSMiddleware, allow_origins=["*"], allow_methods=["*"], allow_headers=["*"])

    async def health(request: Request):
        rt = request.app.state.runtime
        db_ok = False
        try:
            async with rt.db.sessions() as session:
                await session.execute(text("SELECT 1"))
            db_ok = True
        except Exception:
            pass
        ok = db_ok and rt.mqtt.connected
        return JSONResponse(
            dict(
                status="ok" if ok else "degraded",
                db="connected" if db_ok else "disconnected",
                mqtt="connected" if rt.mqtt.connected else "disconnected",
            ),
            status_code=200 if ok else 503,
        )

    app.add_api_route("/health", health, methods=["GET"], tags=["health"], response_model=HealthResponse)
    app.add_api_route(
        "/api/v1/health", health, methods=["GET"], tags=["health"], response_model=HealthResponse
    )
    api = APIRouter(
        prefix="/api/v1",
        dependencies=[Depends(authenticate)],
        responses={s: {"model": ErrorResponse} for s in (400, 401, 404, 409, 413, 415, 422, 429, 502, 503)},
    )

    @api.get("/plants", tags=["plants"], response_model=list[PlantSummary])
    async def plants(request: Request):
        rt = request.app.state.runtime
        async with rt.db.sessions() as session:
            items = (
                await session.scalars(
                    select(Plant).where(Plant.archived_at.is_(None)).order_by(Plant.created_at, Plant.id)
                )
            ).all()
            return [await summary(session, plant, rt.settings) for plant in items]

    @api.get("/plants/{plant_id}", tags=["plants"], response_model=PlantSummary)
    async def plant(plant_id: str, request: Request):
        rt = request.app.state.runtime
        async with rt.db.sessions() as session:
            return await summary(session, await get_plant(session, plant_id), rt.settings)

    @api.get("/devices/available", tags=["plants"])
    async def devices_available(request: Request):
        return await available_devices(request.app.state.runtime)

    @api.post("/plants", status_code=201, tags=["plants"], response_model=PlantSummary)
    async def add_plant(payload: PlantCreate, request: Request):
        return await create_plant(request.app.state.runtime, payload)

    @api.put("/plants/{plant_id}", tags=["plants"], response_model=PlantSummary)
    async def edit_plant(plant_id: str, payload: PlantEdit, request: Request):
        return await change_plant(request.app.state.runtime, plant_id, payload)

    @api.delete("/plants/{plant_id}", tags=["plants"])
    async def archive_plant(plant_id: str, request: Request):
        return await change_plant(request.app.state.runtime, plant_id)

    @api.get("/plants/{plant_id}/marker", tags=["plants"])
    async def marker(plant_id: str, request: Request, format: Literal["png", "pdf"] = "png"):
        async with request.app.state.runtime.db.sessions() as session:
            plant = await get_plant(session, plant_id)
            png = issued_target_png(plant.marker_id, plant.marker_png)
            data = print_pdf(plant, png) if format == "pdf" else png
            return Response(
                data,
                media_type="application/pdf" if format == "pdf" else "image/png",
                headers={
                    "Content-Disposition": f'attachment; filename="{plant.marker_id}.{format}"',
                    "Cache-Control": "private, no-store",
                },
            )

    @api.get("/plants/{plant_id}/readings", tags=["plants"], response_model=ReadingSeries)
    async def history(
        plant_id: str,
        request: Request,
        bucket: Literal["raw", "1m", "5m", "15m", "1h"] = "15m",
        start: Annotated[datetime | None, Query(alias="from")] = None,
        end: Annotated[datetime | None, Query(alias="to")] = None,
    ):
        rt = request.app.state.runtime
        end = end or utcnow()
        start = start or end - timedelta(hours=24)
        if start.tzinfo is None or end.tzinfo is None or start >= end:
            raise errors.ApiError(422, "VALIDATION", "Khoảng thời gian UTC không hợp lệ.")
        async with rt.db.sessions() as session:
            plant = await get_plant(session, plant_id)
            time_expr = "time" if bucket == "raw" else "time_bucket(CAST(:width AS interval), time)"
            binding_filter = "AND received_at>=:bound" if plant.device_bound_at else ""
            # raw groups simultaneous readings: deterministic, strictly increasing times.
            sql = f"""SELECT {time_expr} AS time, avg(soil_moisture_pct) AS soil_moisture_pct,
                avg(temp_c) AS temp_c, avg(humidity_pct) AS humidity_pct, avg(light_lux) AS light_lux,
                round(avg(light_raw))::integer AS light_raw
                FROM readings WHERE device_id=:device AND time>=:start AND time<:end
                {binding_filter}
                GROUP BY 1 ORDER BY 1 LIMIT 2000"""
            widths = {
                key: timedelta(seconds=seconds)
                for key, seconds in (("1m", 60), ("5m", 300), ("15m", 900), ("1h", 3600))
            }
            rows = (
                (
                    await session.execute(
                        text(sql),
                        dict(
                            device=plant.device_id,
                            start=start,
                            bound=plant.device_bound_at,
                            end=end,
                            width=widths.get(bucket),
                        ),
                    )
                )
                .mappings()
                .all()
            )
            return dict(
                plant_id=plant_id,
                bucket=bucket,
                points=[{**dict(row), "time": iso(row["time"])} for row in rows],
            )

    @api.post("/plants/{plant_id}/pump", status_code=202, tags=["pump"], response_model=PumpAccepted)
    async def pump(plant_id: str, payload: PumpRequest, request: Request):
        return await request.app.state.runtime.pump.request(plant_id, payload)

    @api.get("/pump-commands/{cmd_id}", tags=["pump"], response_model=CommandStatus)
    async def command(cmd_id: UUID, request: Request):
        async with request.app.state.runtime.db.sessions() as session:
            value = await session.get(PumpCommand, cmd_id)
            if not value:
                raise errors.ApiError(404, "COMMAND_NOT_FOUND", "Không tìm thấy lệnh bơm.")
            return serialized(value)

    @api.get("/plants/{plant_id}/alerts", tags=["alerts"], response_model=list[AlertResponse])
    async def alert_list(
        plant_id: str, request: Request, only_open: Annotated[bool, Query(alias="open")] = True
    ):
        async with request.app.state.runtime.db.sessions() as session:
            await get_plant(session, plant_id)
            query = select(Alert).where(Alert.plant_id == plant_id).order_by(Alert.created_at.desc())
            if only_open:
                query = query.where(Alert.resolved_at.is_(None))
            rows = (await session.scalars(query)).all()
            return [
                dict(
                    id=row.id,
                    plant_id=row.plant_id,
                    kind=row.kind,
                    message=row.message,
                    created_at=iso(row.created_at),
                    resolved_at=iso(row.resolved_at),
                )
                for row in rows
            ]

    @api.post(
        "/plants/{plant_id}/diagnose", status_code=201, tags=["diagnosis"], response_model=DiagnosisResponse
    )
    async def diagnose(plant_id: str, request: Request, image: UploadFile = File(...)):
        try:
            data = await image.read(MAX_BYTES + 1)
        finally:
            await image.close()
        return await request.app.state.runtime.diagnosis.diagnose(plant_id, data, image.content_type)

    @api.get("/plants/{plant_id}/diagnoses", tags=["diagnosis"], response_model=list[DiagnosisResponse])
    async def diagnoses(plant_id: str, request: Request, limit: int = Query(default=10, ge=1, le=100)):
        async with request.app.state.runtime.db.sessions() as session:
            await get_plant(session, plant_id)
            query = (
                select(Diagnosis)
                .where(Diagnosis.plant_id == plant_id)
                .order_by(Diagnosis.created_at.desc(), Diagnosis.id.desc())
                .limit(limit)
            )
            return [serialize(row) for row in (await session.scalars(query)).all()]

    @api.get("/diseases/{label}", tags=["diagnosis"], response_model=Disease)
    async def get_disease(label: str):
        return disease(label)

    app.include_router(api)

    @app.websocket("/ws")
    async def websocket(ws: WebSocket):
        rt = ws.app.state.runtime
        # Accept then close to transmit a visible 4401 to WebSocket clients.
        key = ws.headers.get("x-api-key")
        if key is None:  # APK 0.7.9 compatibility. Never override a supplied header.
            key = ws.query_params.get("api_key")
        if not valid(key, rt.settings):
            await ws.accept()
            await ws.close(code=4401)
            return
        await rt.hub.serve(ws)

    return app


# Settings resolved at startup, so importing OpenAPI or unit tests needs no secrets.
app = create_app()
