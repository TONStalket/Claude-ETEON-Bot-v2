// Экранное управление для мобильных: виртуальный джойстик (движение),
// зона обзора камеры и кнопки действий. На несенсорных устройствах скрыто.
// Всё кормит единый объект Input, поэтому игровая логика одинакова для тача и клавиатуры.

export function setupTouchControls(input, { onEnterExit } = {}) {
  const isTouch =
    'ontouchstart' in window || navigator.maxTouchPoints > 0 || matchMedia('(pointer: coarse)').matches;
  if (isTouch) document.body.classList.add('touch');

  const container = document.createElement('div');
  container.id = 'touch';

  // Зона обзора — под джойстиком/кнопками, ловит перетаскивание для вращения камеры.
  const lookLayer = document.createElement('div');
  Object.assign(lookLayer.style, {
    position: 'absolute',
    inset: '0',
    pointerEvents: 'auto',
  });
  container.appendChild(lookLayer);

  // Джойстик.
  const joy = document.createElement('div');
  joy.className = 'joystick';
  const knob = document.createElement('div');
  knob.className = 'knob';
  joy.appendChild(knob);
  container.appendChild(joy);

  // Кнопки.
  const btns = document.createElement('div');
  btns.className = 'btns';
  const btnRun = mkBtn('БЕГ');
  const btnBrake = mkBtn('ТОРМОЗ');
  const btnAction = mkBtn('F\nСесть');
  btnAction.classList.add('wide');
  btns.append(btnRun, btnBrake, btnAction);
  container.appendChild(btns);

  document.body.appendChild(container);

  // ---- Джойстик: один палец ----
  const R = 52; // радиус хода кнопки
  let joyId = null;
  let joyCenter = { x: 0, y: 0 };

  joy.addEventListener('pointerdown', (e) => {
    joyId = e.pointerId;
    const r = joy.getBoundingClientRect();
    joyCenter = { x: r.left + r.width / 2, y: r.top + r.height / 2 };
    joy.setPointerCapture(e.pointerId);
    moveJoy(e);
    e.preventDefault();
  });
  joy.addEventListener('pointermove', (e) => {
    if (e.pointerId === joyId) moveJoy(e);
  });
  const endJoy = (e) => {
    if (e.pointerId !== joyId) return;
    joyId = null;
    knob.style.transform = 'translate(0px, 0px)';
    input.setTouchMove(0, 0);
  };
  joy.addEventListener('pointerup', endJoy);
  joy.addEventListener('pointercancel', endJoy);

  function moveJoy(e) {
    let dx = e.clientX - joyCenter.x;
    let dy = e.clientY - joyCenter.y;
    const len = Math.hypot(dx, dy);
    if (len > R) {
      dx = (dx / len) * R;
      dy = (dy / len) * R;
    }
    knob.style.transform = `translate(${dx}px, ${dy}px)`;
    // Вверх по экрану (dy<0) = вперёд (y>0).
    input.setTouchMove(dx / R, -dy / R);
  }

  // ---- Зона обзора: отдельный палец ----
  let lookId = null;
  let lastLook = null;
  lookLayer.addEventListener('pointerdown', (e) => {
    if (lookId !== null) return;
    lookId = e.pointerId;
    lastLook = { x: e.clientX, y: e.clientY };
  });
  lookLayer.addEventListener('pointermove', (e) => {
    if (e.pointerId !== lookId || !lastLook) return;
    input.addLook(e.clientX - lastLook.x, e.clientY - lastLook.y);
    lastLook = { x: e.clientX, y: e.clientY };
  });
  const endLook = (e) => {
    if (e.pointerId !== lookId) return;
    lookId = null;
    lastLook = null;
  };
  lookLayer.addEventListener('pointerup', endLook);
  lookLayer.addEventListener('pointercancel', endLook);

  // ---- Кнопки ----
  holdButton(btnRun, (down) => input.setRun(down));
  holdButton(btnBrake, (down) => input.setHandbrake(down));
  btnAction.addEventListener('pointerdown', (e) => {
    e.preventDefault();
    btnAction.classList.add('pressed');
    input.queueEnterExit();
    if (onEnterExit) onEnterExit();
  });
  const releaseAction = () => btnAction.classList.remove('pressed');
  btnAction.addEventListener('pointerup', releaseAction);
  btnAction.addEventListener('pointercancel', releaseAction);

  return {
    setActionLabel(text) {
      btnAction.textContent = text;
    },
  };
}

function mkBtn(label) {
  const b = document.createElement('div');
  b.className = 'btn';
  b.textContent = label;
  b.style.whiteSpace = 'pre-line';
  return b;
}

function holdButton(btn, cb) {
  const down = (e) => {
    e.preventDefault();
    btn.classList.add('pressed');
    cb(true);
  };
  const up = () => {
    btn.classList.remove('pressed');
    cb(false);
  };
  btn.addEventListener('pointerdown', down);
  btn.addEventListener('pointerup', up);
  btn.addEventListener('pointercancel', up);
  btn.addEventListener('pointerleave', up);
}
