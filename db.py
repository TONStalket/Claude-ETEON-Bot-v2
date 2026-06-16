"""Слой доступа к данным: aiosqlite, пользователи, квоты, подписки."""
from __future__ import annotations

from datetime import datetime, timedelta, timezone

import aiosqlite

from config import FREE_DAILY_LIMIT, SUBSCRIPTION_DAYS

_SCHEMA = """
CREATE TABLE IF NOT EXISTS users (
    user_id              INTEGER PRIMARY KEY,
    tier                 TEXT    NOT NULL DEFAULT 'free',
    requests_today       INTEGER NOT NULL DEFAULT 0,
    last_reset_date      TEXT,
    subscription_expires TEXT
);
"""


def _today() -> str:
    return datetime.now(timezone.utc).date().isoformat()


def _now() -> datetime:
    return datetime.now(timezone.utc)


class Database:
    """Тонкая обёртка над одним соединением aiosqlite."""

    def __init__(self, conn: aiosqlite.Connection) -> None:
        self.conn = conn

    @classmethod
    async def connect(cls, path: str) -> "Database":
        conn = await aiosqlite.connect(path)
        conn.row_factory = aiosqlite.Row
        db = cls(conn)
        await db.conn.executescript(_SCHEMA)
        await db.conn.commit()
        return db

    async def close(self) -> None:
        await self.conn.close()

    # --- Пользователи ------------------------------------------------------

    async def ensure_user(self, user_id: int) -> None:
        """Создаёт запись пользователя, если её ещё нет."""
        await self.conn.execute(
            "INSERT OR IGNORE INTO users (user_id, tier, requests_today, last_reset_date) "
            "VALUES (?, 'free', 0, ?)",
            (user_id, _today()),
        )
        await self.conn.commit()

    async def _get(self, user_id: int) -> aiosqlite.Row | None:
        async with self.conn.execute(
            "SELECT * FROM users WHERE user_id = ?", (user_id,)
        ) as cur:
            return await cur.fetchone()

    # --- Тариф и подписка --------------------------------------------------

    async def get_effective_tier(self, user_id: int) -> str:
        """Возвращает актуальный тариф, лениво понижая истёкшие подписки."""
        row = await self._get(user_id)
        if row is None:
            return "free"

        tier = row["tier"]
        expires = row["subscription_expires"]

        if tier != "free" and expires:
            if datetime.fromisoformat(expires) <= _now():
                await self.conn.execute(
                    "UPDATE users SET tier = 'free', subscription_expires = NULL "
                    "WHERE user_id = ?",
                    (user_id,),
                )
                await self.conn.commit()
                return "free"
        return tier

    async def activate_subscription(self, user_id: int, tier: str) -> datetime:
        """Активирует платный тариф на SUBSCRIPTION_DAYS дней."""
        await self.ensure_user(user_id)
        expires = _now() + timedelta(days=SUBSCRIPTION_DAYS)
        await self.conn.execute(
            "UPDATE users SET tier = ?, subscription_expires = ? WHERE user_id = ?",
            (tier, expires.isoformat(), user_id),
        )
        await self.conn.commit()
        return expires

    # --- Квота free-тарифа -------------------------------------------------

    async def consume_quota(self, user_id: int) -> tuple[bool, int]:
        """Списывает один запрос free-тарифа.

        Сбрасывает счётчик при наступлении нового дня (UTC).
        Возвращает (разрешено, осталось_сегодня).
        """
        row = await self._get(user_id)
        if row is None:
            await self.ensure_user(user_id)
            row = await self._get(user_id)

        today = _today()
        used = row["requests_today"] if row["last_reset_date"] == today else 0

        if used >= FREE_DAILY_LIMIT:
            return False, 0

        used += 1
        await self.conn.execute(
            "UPDATE users SET requests_today = ?, last_reset_date = ? WHERE user_id = ?",
            (used, today, user_id),
        )
        await self.conn.commit()
        return True, FREE_DAILY_LIMIT - used

    # --- Статус ------------------------------------------------------------

    async def get_status(self, user_id: int) -> dict:
        """Сводка для команды /status (с учётом сброса и истечения)."""
        tier = await self.get_effective_tier(user_id)
        row = await self._get(user_id)

        if row is None:
            return {"tier": "free", "requests_today": 0, "subscription_expires": None}

        today = _today()
        used = row["requests_today"] if row["last_reset_date"] == today else 0
        return {
            "tier": tier,
            "requests_today": used,
            "subscription_expires": row["subscription_expires"] if tier != "free" else None,
        }
