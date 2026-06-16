# CLAUDE.md — Telegram AI Bot

Guidance for Claude Code (and humans) working in this repo.

> **Reality check (2026-06-16):** The **MVP is implemented**. All core modules
> exist (`bot.py`, `config.py`, `db.py`, `claude_client.py`, `handlers/`), import
> cleanly, and the DB/quota/subscription logic is smoke-tested. Not yet done:
> conversation memory, daily-reset background job, tests, deployment. The bot has
> **not** been run against the live Telegram/Anthropic APIs (placeholder secrets).

---

## 1. Project Overview

A Telegram bot that gives users access to Claude AI models, with a free tier and
two paid subscription tiers billed in **Telegram Stars**.

| Tier   | Model              | Price            | Limits                          |
| ------ | ------------------ | ---------------- | ------------------------------- |
| Free   | `claude-haiku-4-5` | Free             | 10 requests/day, resets midnight UTC |
| Sonnet | `claude-sonnet-4-6`| 249 Stars/month  | Unlimited for 30 days           |
| Opus   | `claude-opus-4-8`  | 349 Stars/month  | Unlimited for 30 days           |

> **Model note:** the original spec listed `claude-opus-4-6` for the top tier.
> The latest Opus is **`claude-opus-4-8`** (same price tier, more capable), so
> that is the recommended ID. Confirm with the maintainer before pinning. Use
> exact model ID strings — no date suffixes.

---

## 2. Tech Stack

- **aiogram 3.x** — async Telegram bot framework
- **anthropic** — official Anthropic Python SDK (Claude API)
- **aiosqlite** — async SQLite for user data / counters / subscriptions
- **python-dotenv** — load secrets from `.env`
- **Telegram Stars** — in-app payments (invoice → pre_checkout_query → successful_payment)
- Python 3.11+

---

## 3. Project Structure

```
Claude-ETEON-Bot-v2/
├── bot.py             # entrypoint: Dispatcher, DI, router wiring, polling
├── config.py          # env load/validate + tier→model map + plan/price table
├── db.py              # aiosqlite Database class: schema, users, quota, subs
├── claude_client.py   # Anthropic SDK wrapper + tier→model routing
├── handlers/
│   ├── __init__.py
│   ├── commands.py    # /start, /help, /status
│   ├── chat.py        # plain text → quota check → Claude → reply (+ unsupported)
│   └── payments.py    # /upgrade, plan buttons, Stars invoice + payment flow
├── requirements.txt
├── CLAUDE.md
├── README.md
├── .env               # placeholder secrets (git-ignored)
├── .env.example       # template for required env vars
└── .gitignore
```

Dependencies (`db`, `claude`) are injected into handlers via aiogram workflow
data (`dp["db"]`, `dp["claude"]`), so handlers just declare them as params.

---

## 4. Implemented Features (what works)

- [x] Repo + branch + secrets (`.env` git-ignored, `.env.example`)
- [x] `requirements.txt`, full module layout
- [x] `config.py` — env validation, tier→model map, plan/price table
- [x] `db.py` — SQLite schema, user create, free-tier daily quota (resets at UTC
      midnight, lazy), subscription activation + lazy expiry downgrade
- [x] `claude_client.py` — async Anthropic wrapper, tier→model routing, refusal
      handling
- [x] `/start`, `/help`, `/status` commands
- [x] `/upgrade` → inline plan buttons → Stars invoice → `pre_checkout_query` →
      `successful_payment` → tier activation
- [x] Text chat: quota enforcement → Claude → reply (4096-char splitting),
      friendly error handling, non-text fallback
- [x] `bot.py` long-polling entrypoint with DI
- [x] Smoke-tested: all modules import; quota/subscription/expiry logic verified

---

## 5. TODO (what's left to build)

1. **Run against live APIs** — replace placeholder secrets, verify end-to-end on
   real Telegram + Anthropic (not yet done).
2. Conversation memory (currently each message is stateless / single-turn).
3. Streaming responses for long answers.
4. Optional background job for daily reset (today it's lazy per-request — fine
   at this scale).
5. Automated tests (pytest) + CI.
6. Deployment (systemd / Docker), structured logging, metrics.
7. Rate-limit/backoff tuning for the Anthropic API under load.

---

## 6. Data Model (planned)

Single `users` table in SQLite (`bot.db`):

| Column                | Type    | Notes                                      |
| --------------------- | ------- | ------------------------------------------ |
| `user_id`             | INTEGER PK | Telegram user id                        |
| `tier`                | TEXT    | `free` \| `sonnet` \| `opus` (default `free`) |
| `requests_today`      | INTEGER | free-tier daily counter (default 0)        |
| `last_reset_date`     | TEXT    | ISO date of last counter reset (UTC)       |
| `subscription_expires`| TEXT    | ISO datetime, NULL for free                |

Quota logic: on each free-tier request, if `last_reset_date` < today (UTC),
reset `requests_today` to 0. Block when `requests_today >= 10`. Paid tiers skip
the counter but check `subscription_expires`; if expired, downgrade to `free`.

---

## 7. Subscription Payment Flow (Telegram Stars)

Stars payments use `currency="XTR"` and **no provider token**.

1. User runs `/upgrade` → bot shows Sonnet / Opus buttons.
2. Bot sends an invoice (`send_invoice`) with the chosen tier:
   `LabeledPrice(amount=249 or 349)`, `currency="XTR"`, `provider_token=""`.
3. Telegram fires `pre_checkout_query` → bot **must** answer within 10s
   (`answer_pre_checkout_query(ok=True)`).
4. On payment, Telegram sends a `successful_payment` update.
5. Handler activates the tier: set `tier`, set
   `subscription_expires = now + 30 days`, persist.
6. Confirm to the user.

Encode which tier was bought in the invoice `payload` so step 5 knows what to
activate.

---

## 8. Model Routing Logic

```
free   → claude-haiku-4-5
sonnet → claude-sonnet-4-6
opus   → claude-opus-4-8
```

Resolve the model from the user's tier at request time (after the expiry check
in §6). Centralize this map in `claude_client.py` so there is one source of
truth.

---

## 9. How to Run Locally

```bash
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
# put real BOT_TOKEN and ANTHROPIC_API_KEY in .env (placeholders won't work)
python bot.py
```

The bot uses **long polling** (no webhook/public URL needed for dev).

---

## 10. Key Decisions

- **Secrets** live only in `.env` (git-ignored). Current values are placeholders;
  replace before running. `.env.example` documents required vars.
- **aiogram 3.x** (not 2.x) — different, router-based API; ensure examples match v3.
- **Telegram Stars** for payments: `currency="XTR"`, empty provider token.
- **Quota reset** keyed to **UTC** midnight to avoid timezone ambiguity.
- **Model IDs**: use the latest (`claude-opus-4-8`) for the top tier; never append
  date suffixes to IDs.
- **Subscriptions** are time-boxed (30 days); enforce expiry lazily on each request
  rather than via a background job (simpler, good enough at this scale).
```
