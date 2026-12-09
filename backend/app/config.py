from pydantic import Field, SecretStr
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_file=None, extra="ignore", hide_input_in_errors=True)
    database_url: SecretStr
    mqtt_host: str = "mosquitto"
    mqtt_port: int = 1883
    mqtt_backend_user: str = "backend"
    mqtt_backend_password: SecretStr
    mqtt_tls_ca: str | None = None  # CA file path: connect with TLS (verify broker cert)
    api_key: SecretStr = Field(min_length=16)
    pump_max_s: int = Field(default=30, ge=1, le=30)
    pump_cooldown_s: int = Field(default=60, ge=60)
    pump_ack_timeout_s: int = Field(default=5, ge=1)
    device_offline_after_s: int = Field(default=45, ge=1)
    auto_water_enabled: bool = False
    auto_stop_enabled: bool = True  # ADR-005: send OFF when soil is already moist while the pump runs
    app_tz: str = "Asia/Ho_Chi_Minh"
    dev_cors: bool = False
    image_store_dir: str = "/data/images"
    model_server_url: str = "http://model-server:8001"
    conf_threshold: float = Field(default=0.6, ge=0, le=1)
    rate_limit_per_min: int = Field(default=120, ge=1)
    diagnose_ip_per_min: int = Field(default=10, ge=1)
