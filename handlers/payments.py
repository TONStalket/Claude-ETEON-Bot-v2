"""Оплата подписки через Telegram Stars (XTR).

Поток: /upgrade → выбор плана → send_invoice → pre_checkout_query →
successful_payment → активация тарифа.
"""
from __future__ import annotations

import logging

from aiogram import F, Router
from aiogram.filters import Command
from aiogram.types import (
    CallbackQuery,
    InlineKeyboardButton,
    InlineKeyboardMarkup,
    LabeledPrice,
    Message,
    PreCheckoutQuery,
)

from config import PLANS, SUBSCRIPTION_DAYS
from db import Database

logger = logging.getLogger(__name__)
router = Router(name="payments")

_PAYLOAD_PREFIX = "sub"  # payload вида "sub:sonnet"


def _plans_keyboard() -> InlineKeyboardMarkup:
    buttons = [
        [
            InlineKeyboardButton(
                text=f"{plan['title']} — {plan['stars']} ⭐",
                callback_data=f"buy:{key}",
            )
        ]
        for key, plan in PLANS.items()
    ]
    return InlineKeyboardMarkup(inline_keyboard=buttons)


@router.message(Command("upgrade"))
async def cmd_upgrade(message: Message) -> None:
    await message.answer(
        "Выбери подписку (оплата в Telegram Stars):",
        reply_markup=_plans_keyboard(),
    )


@router.callback_query(F.data.startswith("buy:"))
async def on_buy(callback: CallbackQuery) -> None:
    plan_key = callback.data.split(":", 1)[1]
    plan = PLANS.get(plan_key)
    if plan is None:
        await callback.answer("Неизвестный план.", show_alert=True)
        return

    await callback.message.answer_invoice(
        title=plan["title"],
        description=plan["description"],
        payload=f"{_PAYLOAD_PREFIX}:{plan_key}",
        currency="XTR",  # Telegram Stars
        prices=[LabeledPrice(label=plan["title"], amount=plan["stars"])],
        provider_token="",  # для Stars провайдер-токен не нужен
    )
    await callback.answer()


@router.pre_checkout_query()
async def on_pre_checkout(query: PreCheckoutQuery) -> None:
    # Обязательно ответить в течение 10 секунд, иначе платёж сорвётся.
    await query.answer(ok=True)


@router.message(F.successful_payment)
async def on_successful_payment(message: Message, db: Database) -> None:
    payload = message.successful_payment.invoice_payload
    try:
        _, plan_key = payload.split(":", 1)
        tier = PLANS[plan_key]["tier"]
    except (ValueError, KeyError):
        logger.error("Некорректный payload платежа: %r", payload)
        await message.answer(
            "Платёж получен, но не удалось определить тариф. "
            "Свяжись с поддержкой."
        )
        return

    expires = await db.activate_subscription(message.from_user.id, tier)
    await message.answer(
        f"✅ Подписка «{PLANS[plan_key]['title']}» активирована!\n"
        f"Действует {SUBSCRIPTION_DAYS} дней — до {expires:%Y-%m-%d %H:%M} UTC.\n"
        "Безлимитный доступ. Просто пиши сообщения."
    )
