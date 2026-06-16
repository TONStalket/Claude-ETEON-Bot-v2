# Claude-ETEON-Bot-v2

Telegram-бот с доступом к моделям Claude AI. Бесплатный тариф (Haiku, 10
запросов/день) и платные подписки за Telegram Stars (Sonnet — 249⭐, Opus —
349⭐ за 30 дней).

## Стек
aiogram 3.x · Anthropic SDK · aiosqlite · Telegram Stars

## Запуск
```bash
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
cp .env.example .env   # затем впишите реальные BOT_TOKEN и ANTHROPIC_API_KEY
python bot.py
```

Подробности архитектуры, схема БД и флоу оплаты — в [CLAUDE.md](CLAUDE.md).
