// Игровой HUD NEOGRAD: состояние, деньги, спидометр, подсказки, миникарта,
// ник над головой и заготовка чата. Оригинальный дизайн (см. styles.css).

export class HUD {
  constructor(playerName = 'Игрок_Неон', role = 'гражданин') {
    this.root = el('div', { id: 'hud' });
    document.body.appendChild(this.root);

    // Левый верх: состояние + броня + деньги.
    const topleft = el('div', { class: 'hud-topleft' });
    this._healthBar = bar('состояние', 'health');
    this._armorBar = bar('броня', 'armor');
    const moneyCard = el('div', { class: 'stat-card' });
    this._money = el('div', { class: 'money' });
    this._money.innerHTML = '0 <small>₦</small>';
    moneyCard.append(el('div', { class: 'stat-label' }, 'баланс'), this._money);
    topleft.append(this._healthBar.card, this._armorBar.card, moneyCard);
    this.root.appendChild(topleft);

    // Спидометр.
    this._speed = el('div', { class: 'hud-speed' });
    this._speedVal = el('div', { class: 'val' }, '0');
    this._speed.append(this._speedVal, el('div', { class: 'unit' }, 'КМ/Ч'));
    this.root.appendChild(this._speed);

    // Подсказка действия.
    this._hint = el('div', { class: 'hud-hint' });
    this.root.appendChild(this._hint);

    // Миникарта.
    const mmWrap = el('div', { class: 'hud-minimap' });
    this._mm = el('canvas', { width: 256, height: 256 });
    mmWrap.appendChild(this._mm);
    this.root.appendChild(mmWrap);
    this._mmCtx = this._mm.getContext('2d');

    // Ник над головой.
    this._nametag = el('div', { class: 'nametag' });
    this._nametag.innerHTML = `<span class="role">[${role}]</span> ${playerName}`;
    this._nametag.style.display = 'none';
    this.root.appendChild(this._nametag);

    // Чат.
    const chat = el('div', { class: 'hud-chat' });
    this._chatLog = el('div', { class: 'chat-log' });
    this._chatInput = el('input', {
      class: 'chat-input',
      type: 'text',
      maxlength: '120',
      placeholder: 'Сообщение… (Enter — отправить, Esc — отмена)',
    });
    chat.append(this._chatLog, this._chatInput);
    this.root.appendChild(chat);

    // Подсказки управления (десктоп).
    const help = el('div', { class: 'hud-help' });
    help.innerHTML =
      '<b>WASD</b> — движение · <b>Shift</b> — бег<br/>' +
      '<b>ЛКМ-драг</b> — камера · <b>F</b> — сесть/выйти<br/>' +
      '<b>Space</b> — тормоз · <b>T</b> — чат';
    this.root.appendChild(help);

    this.playerName = playerName;
    this.role = role;
  }

  setHealth(v) {
    this._healthBar.fill.style.width = clampPct(v) + '%';
  }
  setArmor(v) {
    this._armorBar.fill.style.width = clampPct(v) + '%';
  }
  setMoney(v) {
    this._money.innerHTML = `${v.toLocaleString('ru-RU')} <small>₦</small>`;
  }

  showHint(html) {
    this._hint.innerHTML = html;
    this._hint.classList.add('visible');
  }
  hideHint() {
    this._hint.classList.remove('visible');
  }

  showSpeed(visible) {
    this._speed.classList.toggle('visible', visible);
  }
  setSpeed(kmh) {
    this._speedVal.textContent = String(kmh);
  }

  // Позиция ника на экране (px). visible=false прячет.
  setNametag(x, y, visible) {
    if (!visible) {
      this._nametag.style.display = 'none';
      return;
    }
    this._nametag.style.display = 'block';
    this._nametag.style.left = x + 'px';
    this._nametag.style.top = y + 'px';
  }

  addChatLine(who, text) {
    const line = el('div', { class: 'chat-line' });
    line.innerHTML = who
      ? `<span class="who">${escapeHtml(who)}:</span> ${escapeHtml(text)}`
      : escapeHtml(text);
    this._chatLog.appendChild(line);
    while (this._chatLog.children.length > 6) this._chatLog.removeChild(this._chatLog.firstChild);
  }

  // --- Чат ввод ---
  get chatInput() {
    return this._chatInput;
  }
  openChat() {
    this._chatInput.classList.add('active');
    this._chatInput.focus();
  }
  closeChat() {
    this._chatInput.classList.remove('active');
    this._chatInput.value = '';
    this._chatInput.blur();
  }
  get chatOpen() {
    return this._chatInput.classList.contains('active');
  }

  // --- Миникарта: рисуем сетку города + точку игрока ---
  drawMinimap(meta, px, pz, heading) {
    const ctx = this._mmCtx;
    const size = this._mm.width;
    const world = meta.GRID * meta.CELL + meta.ROAD;
    const scale = size / world;
    const toMap = (wx, wz) => [size / 2 + wx * scale, size / 2 + wz * scale];

    ctx.fillStyle = '#0a1220';
    ctx.fillRect(0, 0, size, size);

    // Дороги-сетка.
    ctx.strokeStyle = 'rgba(120,160,220,0.35)';
    ctx.lineWidth = meta.ROAD * scale;
    const half = (meta.GRID * meta.CELL) / 2;
    for (let i = 0; i <= meta.GRID; i++) {
      const c = -half + i * meta.CELL - meta.ROAD / 2;
      const [ax] = toMap(c, 0);
      ctx.beginPath();
      ctx.moveTo(ax, 0);
      ctx.lineTo(ax, size);
      ctx.stroke();
      const [, ay] = toMap(0, c);
      ctx.beginPath();
      ctx.moveTo(0, ay);
      ctx.lineTo(size, ay);
      ctx.stroke();
    }

    // Точка игрока со стрелкой направления.
    const [mx, my] = toMap(px, pz);
    ctx.save();
    ctx.translate(mx, my);
    ctx.rotate(-heading);
    ctx.fillStyle = '#34e0d6';
    ctx.beginPath();
    ctx.moveTo(0, -12);
    ctx.lineTo(8, 8);
    ctx.lineTo(0, 3);
    ctx.lineTo(-8, 8);
    ctx.closePath();
    ctx.fill();
    ctx.restore();
  }
}

// --- helpers ---
function bar(label, cls) {
  const card = el('div', { class: 'stat-card' });
  card.appendChild(el('div', { class: 'stat-label' }, label));
  const b = el('div', { class: 'bar ' + cls });
  const fill = el('span');
  b.appendChild(fill);
  card.appendChild(b);
  return { card, fill };
}

function el(tag, attrs = {}, text) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) e.setAttribute(k, v);
  if (text != null) e.textContent = text;
  return e;
}

function clampPct(v) {
  return Math.max(0, Math.min(100, v));
}

function escapeHtml(s) {
  return String(s)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;');
}
