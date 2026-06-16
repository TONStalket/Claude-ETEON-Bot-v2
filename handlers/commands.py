"""Команды: /start, /help, /status."""
from __future__ import annotations

from datetime import datetime

from aiogram import Router
from aiogram.filters import Command, CommandStart
from aiogram.types import Message

from config import FREE_DAILY_LIMIT, PLANS
from db import Database

router = Router(name="commands")

_TIER_NAMES = {"free": "Free (Haiku)", "sonnet": "Sonnet", "opus": "Opus"}


@router.message(CommandStart())
async def cmd_start(message: Message, db: Database) -> None:
    await db.ensure_user(message.from_user.id)
    await message.answer(
        "👋 Привет! Я бот с доступом к Claude AI.\n\n"
        f"Бесплатно: модель Haiku, {FREE_DAILY_LIMIT} запросов в день.\n"
        "Просто напиши сообщение — и я отвечу.\n\n"
        "Команды:\n"
        "/help — помощь\n"
        "/status — твой тариф и лимиты\n"
        "/upgrade — оформить подписку (Sonnet / Opus)"
    )


@router.message(Command("help"))
async def cmd_help(message: Message) -> None:
    sonnet = PLANS["sonnet"]["stars"]
    opus = PLANS["opus"]["stars"]
    await message.answer(
        "ℹ️ Как пользоваться:\n\n"
        "Напиши любой вопрос текстом — я отправлю его в Claude и верну ответ.\n\n"
        f"• Free — Haiku, {FREE_DAILY_LIMIT} запросов/день\n"
        f"• Sonnet — {sonnet} ⭐ / 30 дней, безлимит\n"
        f"• Opus — {opus} ⭐ / 30 дней, безлимит\n\n"
        "Команды: /status, /upgrade"
    )


@router.message(Command("status"))
async def cmd_status(message: Message, db: Database) -> None:
    await db.ensure_user(message.from_user.id)
    status = await db.get_status(message.from_user.id)
    tier = status["tier"]

    lines = [f"📊 Тариф: {_TIER_NAMES.get(tier, tier)}"]

    if tier == "free":
        used = status["requests_today"]
        lines.append(f"Запросов сегодня: {used} из {FREE_DAILY_LIMIT}")
        lines.append("Лимит сбрасывается в полночь UTC.")
    else:
        expires = status["subscription_expires"]
        if expires:
            dt = datetime.fromisoformat(expires)
            lines.append(f"Подписка активна до: {dt:%Y-%m-%d %H:%M} UTC")
        lines.append("Безлимитный доступ.")

    await message.answer("\n".join(lines))
