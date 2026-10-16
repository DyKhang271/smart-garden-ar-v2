from pathlib import Path

from pydantic import Field
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_file=None, extra="ignore")
    model_dir: Path = Path("/models")
    ort_threads: int = Field(default=2, ge=1, le=32)
