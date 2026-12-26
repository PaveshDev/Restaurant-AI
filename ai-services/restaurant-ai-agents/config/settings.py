from functools import lru_cache
from pathlib import Path
from pydantic_settings import BaseSettings, SettingsConfigDict

service_dir = Path(__file__).resolve().parent.parent
project_env = service_dir.parent.parent / ".env"

class AIServiceSettings(BaseSettings):
    """Environment-driven settings for the RestaurantAI stateless menu assistant service."""

    gemini_api_key: str = ""
    gemini_model: str = ""
    ai_service_api_key: str = ""
    request_timeout_seconds: float = 12.0
    temperature: float = 0.2
    max_output_tokens: int = 450
    log_level: str = "INFO"

    model_config = SettingsConfigDict(
        env_file=(service_dir / ".env", project_env),
        env_ignore_empty=True,
        env_file_encoding="utf-8",
        extra="ignore",
    )


@lru_cache
def get_settings() -> AIServiceSettings:
    return AIServiceSettings()
