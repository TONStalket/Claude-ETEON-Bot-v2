// Единый слой ввода: объединяет клавиатуру/мышь (десктоп) и тач-управление (мобилка).
// UI (ui/touch.js) кормит этот же объект через setMove/addLook/setAction — поэтому
// остальная игра не знает, откуда пришёл ввод.

export class Input {
  constructor() {
    // Вектор движения в диапазоне [-1..1]. y>0 — вперёд, x>0 — вправо.
    this.move = { x: 0, y: 0 };
    // Накопленная за кадр дельта обзора камеры (px). Обнуляется после чтения.
    this.look = { dx: 0, dy: 0 };
    this.run = false;

    // Кнопки-состояния и «нажатия одним фронтом» (edge).
    this._enterExitQueued = false; // сесть/выйти из машины
    this.handbrake = false;

    // Текущее состояние клавиш для движения.
    this._keys = new Set();
    // Источник движения с клавиатуры (чтобы тач мог переопределять).
    this._kbMove = { x: 0, y: 0 };
    // Источник движения с джойстика.
    this._touchMove = { x: 0, y: 0 };
    this._touchActive = false;

    // Захвачена ли мышь для обзора (десктоп, ЛКМ-драг).
    this._pointerLookActive = false;
    this._lastPointer = null;

    // Признак: сейчас фокус в поле ввода (чат) — игнорируем игровые клавиши.
    this.typing = false;

    this._bindKeyboard();
    this._bindMouse();
  }

  // ---- Клавиатура ----
  _bindKeyboard() {
    window.addEventListener('keydown', (e) => {
      if (this.typing) return;
      const code = e.code;
      if (MOVE_CODES.has(code)) e.preventDefault();
      this._keys.add(code);

      if (code === 'ShiftLeft' || code === 'ShiftRight') this.run = true;
      if (code === 'Space') this.handbrake = true;
      if (code === 'KeyF' || code === 'KeyE') this._enterExitQueued = true;

      this._recomputeKbMove();
    });

    window.addEventListener('keyup', (e) => {
      const code = e.code;
      this._keys.delete(code);
      if (code === 'ShiftLeft' || code === 'ShiftRight') this.run = false;
      if (code === 'Space') this.handbrake = false;
      this._recomputeKbMove();
    });

    // Сбрасываем зажатия при потере фокуса окна.
    window.addEventListener('blur', () => {
      this._keys.clear();
      this.run = false;
      this.handbrake = false;
      this._kbMove.x = 0;
      this._kbMove.y = 0;
    });
  }

  _recomputeKbMove() {
    let x = 0;
    let y = 0;
    if (this._keys.has('KeyW') || this._keys.has('ArrowUp')) y += 1;
    if (this._keys.has('KeyS') || this._keys.has('ArrowDown')) y -= 1;
    if (this._keys.has('KeyD') || this._keys.has('ArrowRight')) x += 1;
    if (this._keys.has('KeyA') || this._keys.has('ArrowLeft')) x -= 1;
    this._kbMove.x = x;
    this._kbMove.y = y;
  }

  // ---- Мышь (обзор камеры перетаскиванием) ----
  _bindMouse() {
    const canvasArea = () => document.getElementById('game-root');

    window.addEventListener('mousedown', (e) => {
      // Обзор только при клике по игровому полю (не по кнопкам UI).
      const root = canvasArea();
      if (root && root.contains(e.target)) {
        this._pointerLookActive = true;
        this._lastPointer = { x: e.clientX, y: e.clientY };
      }
    });
    window.addEventListener('mousemove', (e) => {
      if (!this._pointerLookActive || !this._lastPointer) return;
      this.look.dx += e.clientX - this._lastPointer.x;
      this.look.dy += e.clientY - this._lastPointer.y;
      this._lastPointer = { x: e.clientX, y: e.clientY };
    });
    window.addEventListener('mouseup', () => {
      this._pointerLookActive = false;
      this._lastPointer = null;
    });
  }

  // ---- API для тач-UI ----
  setTouchMove(x, y) {
    this._touchMove.x = x;
    this._touchMove.y = y;
    this._touchActive = x !== 0 || y !== 0;
  }

  addLook(dx, dy) {
    this.look.dx += dx;
    this.look.dy += dy;
  }

  setRun(v) {
    this.run = v;
  }

  setHandbrake(v) {
    this.handbrake = v;
  }

  queueEnterExit() {
    this._enterExitQueued = true;
  }

  // ---- Чтение состояния из игрового цикла ----

  // Итоговый вектор движения: тач имеет приоритет, если активен.
  update() {
    if (this._touchActive) {
      this.move.x = this._touchMove.x;
      this.move.y = this._touchMove.y;
    } else {
      this.move.x = this._kbMove.x;
      this.move.y = this._kbMove.y;
    }
    // Нормализация, чтобы диагональ не была быстрее.
    const len = Math.hypot(this.move.x, this.move.y);
    if (len > 1) {
      this.move.x /= len;
      this.move.y /= len;
    }
  }

  // Возвращает и обнуляет дельту обзора за кадр.
  consumeLook() {
    const out = { dx: this.look.dx, dy: this.look.dy };
    this.look.dx = 0;
    this.look.dy = 0;
    return out;
  }

  // true один раз на каждое нажатие «сесть/выйти».
  consumeEnterExit() {
    if (this._enterExitQueued) {
      this._enterExitQueued = false;
      return true;
    }
    return false;
  }
}

const MOVE_CODES = new Set([
  'KeyW',
  'KeyA',
  'KeyS',
  'KeyD',
  'ArrowUp',
  'ArrowDown',
  'ArrowLeft',
  'ArrowRight',
  'Space',
]);
