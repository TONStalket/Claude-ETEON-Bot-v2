"""Обёртка над Anthropic SDK + роутинг тариф→модель."""
from __future__ import annotations

from anthropic import AsyncAnthropic

from config import MODEL_BY_TIER

SYSTEM_PROMPT = (
    "Ты — полезный ассистент в Telegram-боте. "
    "Отвечай ясно, по делу и на языке пользователя."
)

MAX_TOKENS = 2048


class ClaudeClient:
    def __init__(self, api_key: str) -> None:
        self._client = AsyncAnthropic(api_key=api_key)

    @staticmethod
    def model_for_tier(tier: str) -> str:
        return MODEL_BY_TIER.get(tier, MODEL_BY_TIER["free"])

    async def ask(self, tier: str, prompt: str) -> str:
        """Один запрос (без истории диалога) к модели выбранного тарифа."""
        model = self.model_for_tier(tier)
        response = await self._client.messages.create(
            model=model,
            max_tokens=MAX_TOKENS,
            system=SYSTEM_PROMPT,
            messages=[{"role": "user", "content": prompt}],
        )

        if response.stop_reason == "refusal":
            return "Извини, я не могу ответить на этот запрос."

        text = "".join(
            block.text for block in response.content if block.type == "text"
        ).strip()
        return text or "Пустой ответ от модели. Попробуй переформулировать запрос."
