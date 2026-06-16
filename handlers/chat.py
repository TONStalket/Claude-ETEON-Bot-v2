"""Обработка обычных текстовых сообщений: квота → Claude → ответ."""
from __future__ import annotations

import logging

from aiogram import F, Router
from aiogram.enums import ChatAction
from aiogram.types import Message

from claude_client import ClaudeClient
from db import Database

logger = logging.getLogger(__name__)
router = Router(name="chat")

_TG_LIMIT = 4096  # максимальная длина одного сообщения в Telegram


def _split(text: str, size: int = _TG_LIMIT) -> list[str]:
    return [text[i : i + size] for i in range(0, len(text), size)] or [""]


# Любой текст, кроме команд (начинающихся с "/").
@router.message(F.text & ~F.text.startswith("/"))
async def on_text(message: Message, db: Database, claude: ClaudeClient) -> None:
    user_id = message.from_user.id
    await db.ensure_user(user_id)

    tier = await db.get_effective_tier(user_id)

    if tier == "free":
        allowed, remaining = await db.consume_quota(user_id)
        if not allowed:
            await message.answer(
                "🚫 Дневной лимит бесплатных запросов исчерпан.\n"
                "Лимит обновится в полночь UTC, либо оформи подписку: /upgrade"
            )
            return

    await message.bot.send_chat_action(message.chat.id, ChatAction.TYPING)

    try:
        answer = await claude.ask(tier, message.text)
    except Exception:  # noqa: BLE001 — показываем пользователю дружелюбную ошибку
        logger.exception("Ошибка запроса к Claude")
        await message.answer(
            "⚠️ Не получилось получить ответ от модели. Попробуй ещё раз чуть позже."
        )
        return

    for chunk in _split(answer):
        await message.answer(chunk)


# Нетекстовые сообщения (фото, стикеры и т.п.), кроме служебных платёжных.
@router.message(~F.successful_payment)
async def on_unsupported(message: Message) -> None:
    await message.answer("Я понимаю только текстовые сообщения. Напиши вопрос текстом.")
