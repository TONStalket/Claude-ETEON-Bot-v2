"""Загрузка и валидация конфигурации из окружения (.env)."""
from __future__ import annotations

import os
from dataclasses import dataclass

from dotenv import load_dotenv

load_dotenv()

# --- Тарифы и модели -------------------------------------------------------

# Какая модель Claude используется для каждого тарифа.
MODEL_BY_TIER: dict[str, str] = {
    "free": "claude-haiku-4-5",
    "sonnet": "claude-sonnet-4-6",
    "opus": "claude-opus-4-8",
}

# Платные планы: ключ -> параметры. amount в Telegram Stars (XTR).
PLANS: dict[str, dict] = {
    "sonnet": {
        "tier": "sonnet",
        "title": "Подписка Sonnet",
        "description": "30 дней безлимитного доступа к Claude Sonnet.",
        "stars": 249,
    },
    "opus": {
        "tier": "opus",
        "title": "Подписка Opus",
        "description": "30 дней безлимитного доступа к Claude Opus.",
        "stars": 349,
    },
}

SUBSCRIPTION_DAYS = 30
FREE_DAILY_LIMIT = 10


@dataclass(frozen=True)
class Config:
    bot_token: str
    anthropic_api_key: str
    db_path: str = "bot.db"


def load_config() -> Config:
    """Читает переменные окружения, падает с понятной ошибкой, если их нет."""
    bot_token = os.getenv("BOT_TOKEN")
    api_key = os.getenv("ANTHROPIC_API_KEY")

    missing = [
        name
        for name, value in (("BOT_TOKEN", bot_token), ("ANTHROPIC_API_KEY", api_key))
        if not value
    ]
    if missing:
        raise RuntimeError(
            "Не заданы обязательные переменные окружения: "
            + ", ".join(missing)
            + ". Заполните их в файле .env."
        )

    return Config(
        bot_token=bot_token,
        anthropic_api_key=api_key,
        db_path=os.getenv("DB_PATH", "bot.db"),
    )
