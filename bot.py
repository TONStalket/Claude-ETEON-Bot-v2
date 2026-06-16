"""Точка входа: инициализация и запуск бота (long polling)."""
from __future__ import annotations

import asyncio
import logging

from aiogram import Bot, Dispatcher

from claude_client import ClaudeClient
from config import load_config
from db import Database
from handlers import chat, commands, payments


async def main() -> None:
    logging.basicConfig(
        level=logging.INFO,
        format="%(asctime)s %(levelname)s %(name)s: %(message)s",
    )

    config = load_config()
    db = await Database.connect(config.db_path)
    claude = ClaudeClient(config.anthropic_api_key)

    bot = Bot(config.bot_token)
    dp = Dispatcher()

    # Внедрение зависимостей в хендлеры через workflow data.
    dp["db"] = db
    dp["claude"] = claude

    # Порядок важен: catch-all из chat должен идти последним.
    dp.include_router(commands.router)
    dp.include_router(payments.router)
    dp.include_router(chat.router)

    logging.info("Бот запущен. Ожидание сообщений…")
    try:
        await dp.start_polling(bot)
    finally:
        await db.close()
        await bot.session.close()


if __name__ == "__main__":
    try:
        asyncio.run(main())
    except (KeyboardInterrupt, SystemExit):
        logging.info("Остановка бота.")
