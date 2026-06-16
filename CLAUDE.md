# CLAUDE.md — Telegram AI Bot

Guidance for Claude Code (and humans) working in this repo.

> **Reality check (2026-06-16):** This project is in **scaffolding stage**. No
> bot code exists yet — the repo currently contains only this file, the README,
> and local config (`.env`, `.gitignore`, `.env.example`). Everything in
> "Planned Architecture" below is a design target, **not** an implemented
> feature. The TODO list is the source of truth for what's left.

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

### Current (actual)
```
Claude-ETEON-Bot-v2/
├── CLAUDE.md          # this file
├── README.md          # one-line title only
├── .env               # placeholder secrets (git-ignored)
├── .env.example       # template for required env vars
└── .gitignore         # ignores .env, __pycache__, *.db, venv, etc.
```

### Planned (target layout — not yet created)
```
Claude-ETEON-Bot-v2/
├── bot.py             # entrypoint: Dispatcher, router wiring, polling
├── config.py          # load + validate env vars (BOT_TOKEN, ANTHROPIC_API_KEY)
├── db.py              # aiosqlite: schema init + user/subscription queries
├── claude_client.py   # Anthropic SDK wrapper + tier→model routing
├── handlers/
│   ├── commands.py    # /start, /help, /status, /upgrade
│   ├── chat.py        # plain-message → Claude, with quota enforcement
│   └── payments.py    # Stars invoice, pre_checkout_query, successful_payment
├── requirements.txt
├── CLAUDE.md
├── README.md
├── .env / .env.example / .gitignore
```

---

## 4. Implemented Features (what works)

**Nothing functional yet.** Done so far:
- [x] Repo + branch initialized
- [x] Secrets stored in `.env` (placeholders) and git-ignored
- [x] `.env.example` template
- [x] This documentation

No runnable bot, no database, no API calls.

---

## 5. TODO (what's left to build)

In dependency order:

1. **`requirements.txt`** — pin aiogram 3.x, anthropic, aiosqlite, python-dotenv
2. **`config.py`** — load/validate env vars, fail fast if missing
3. **`db.py`** — schema + async helpers (see §6 for schema)
4. **`claude_client.py`** — SDK wrapper, tier→model routing (§8), streaming
5. **`handlers/commands.py`** — `/start`, `/help`, `/status`, `/upgrade`
6. **`handlers/chat.py`** — message → quota check → Claude → reply
7. **`handlers/payments.py`** — Stars flow (§7)
8. **`bot.py`** — wire routers, start polling
9. Daily quota reset (midnight UTC) + subscription-expiry checks
10. Error handling (API errors, rate limits, refusals), logging
11. Tests + deployment notes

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

## 9. How to Run Locally (once code exists)

```bash
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt          # not created yet
# ensure .env has real BOT_TOKEN and ANTHROPIC_API_KEY
python bot.py                            # not created yet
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
