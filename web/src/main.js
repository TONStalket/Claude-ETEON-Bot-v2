import * as THREE from 'three';
import { Input } from './core/input.js';
import { createCity, CITY_META } from './world/city.js';
import { Character } from './player/character.js';
import { Car } from './vehicles/car.js';
import { FollowCamera } from './player/camera.js';
import { HUD } from './ui/hud.js';
import { setupTouchControls } from './ui/touch.js';

// ==== Настройки ====
const SKY = 0x8fb0d6;
const ENTER_DISTANCE = 4.0; // радиус, в котором можно сесть в машину

// ==== Рендер ====
const root = document.getElementById('game-root');
const renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' });
renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
renderer.setSize(window.innerWidth, window.innerHeight);
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFSoftShadowMap;
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = 1.1;
renderer.outputColorSpace = THREE.SRGBColorSpace;
root.appendChild(renderer.domElement);

// ==== Сцена и свет ====
const scene = new THREE.Scene();
scene.background = new THREE.Color(SKY);
scene.fog = new THREE.Fog(SKY, 90, 260);

const hemi = new THREE.HemisphereLight(0xbcd6ff, 0x3a3f2e, 0.85);
scene.add(hemi);
scene.add(new THREE.AmbientLight(0xffffff, 0.15));

const sun = new THREE.DirectionalLight(0xfff2d6, 1.35);
sun.position.set(50, 80, 30);
sun.castShadow = true;
sun.shadow.mapSize.set(2048, 2048);
sun.shadow.camera.near = 1;
sun.shadow.camera.far = 200;
const S = 45;
sun.shadow.camera.left = -S;
sun.shadow.camera.right = S;
sun.shadow.camera.top = S;
sun.shadow.camera.bottom = -S;
sun.shadow.bias = -0.0005;
scene.add(sun);
scene.add(sun.target);

// ==== Мир ====
const city = createCity(scene);

// ==== Персонаж / машина / камера ====
const character = new Character();
character.setPosition(city.playerSpawn.x, 0, city.playerSpawn.z);
scene.add(character.group);

const car = new Car(city.carSpawn);
scene.add(car.group);

const followCam = new FollowCamera(window.innerWidth / window.innerHeight);

// ==== Ввод / UI ====
const input = new Input();
const hud = new HUD('Игрок_Неон', 'гражданин');
setupTouchControls(input);

hud.setHealth(100);
hud.setArmor(40);
let money = 7500;
hud.setMoney(money);
hud.addChatLine('', 'Добро пожаловать в NEOGRAD. Это прототип — офлайн-версия.');
hud.addChatLine('Система', 'Подойдите к машине и нажмите F, чтобы сесть за руль.');

// ==== Чат (T открыть, Enter отправить, Esc отмена) ====
window.addEventListener('keydown', (e) => {
  if (!hud.chatOpen && e.code === 'KeyT') {
    e.preventDefault();
    hud.openChat();
    input.typing = true;
  } else if (hud.chatOpen && e.code === 'Enter') {
    e.preventDefault();
    const text = hud.chatInput.value.trim();
    if (text) hud.addChatLine(hud.playerName, text);
    hud.closeChat();
    input.typing = false;
  } else if (hud.chatOpen && e.code === 'Escape') {
    e.preventDefault();
    hud.closeChat();
    input.typing = false;
  }
});

// ==== Состояние ====
let inCar = false;
const tmpV = new THREE.Vector3();

// ==== Игровой цикл ====
const clock = new THREE.Clock();
function frame() {
  const dt = Math.min(clock.getDelta(), 0.05); // защита от больших скачков
  input.update();

  // Обзор камеры.
  const look = input.consumeLook();
  followCam.applyLook(look.dx, look.dy);

  // Сесть/выйти.
  if (input.consumeEnterExit()) {
    if (!inCar) {
      const d = character.group.position.distanceTo(car.group.position);
      if (d <= ENTER_DISTANCE) {
        inCar = true;
        character.setVisible(false);
      }
    } else {
      inCar = false;
      const exit = car.getExitPosition();
      character.setPosition(exit.x, 0, exit.z);
      character.setVisible(true);
    }
  }

  let target;
  if (inCar) {
    followCam.setDistance(9);
    car.update(dt, input.move, input.handbrake, city.colliders, city.bounds);
    target = car.group.position;
    hud.showSpeed(true);
    hud.setSpeed(car.getSpeedKmh());
    hud.hideHint();
  } else {
    followCam.setDistance(7);
    character.running = input.run;
    character.update(dt, input.move, followCam.yaw, city.colliders, city.bounds);
    target = character.group.position;
    hud.showSpeed(false);

    // Подсказка «сесть в машину».
    const d = character.group.position.distanceTo(car.group.position);
    if (d <= ENTER_DISTANCE) hud.showHint('Нажмите <b>F</b> — сесть в машину');
    else hud.hideHint();
  }

  followCam.update(target, dt);

  // Солнечная тень следует за целью.
  sun.position.set(target.x + 50, 80, target.z + 30);
  sun.target.position.set(target.x, 0, target.z);

  // Ник над головой (только пешком).
  updateNametag();

  // Миникарта.
  hud.drawMinimap(
    CITY_META,
    target.x,
    target.z,
    inCar ? car.heading : character.heading
  );

  renderer.render(scene, followCam.cam);
  requestAnimationFrame(frame);
}

function updateNametag() {
  if (inCar) {
    hud.setNametag(0, 0, false);
    return;
  }
  tmpV.set(character.group.position.x, character.group.position.y + 2.1, character.group.position.z);
  tmpV.project(followCam.cam);
  if (tmpV.z > 1) {
    hud.setNametag(0, 0, false);
    return;
  }
  const x = (tmpV.x * 0.5 + 0.5) * window.innerWidth;
  const y = (-tmpV.y * 0.5 + 0.5) * window.innerHeight;
  hud.setNametag(x, y, true);
}

// ==== Resize ====
window.addEventListener('resize', () => {
  renderer.setSize(window.innerWidth, window.innerHeight);
  followCam.onResize(window.innerWidth / window.innerHeight);
});

// ==== Отладочный хук (для автотестов/диагностики) ====
window.NEOGRAD = {
  getState() {
    const p = (inCar ? car.group.position : character.group.position);
    return {
      inCar,
      x: +p.x.toFixed(2),
      z: +p.z.toFixed(2),
      speed: +car.speed.toFixed(2),
      camYaw: +followCam.yaw.toFixed(3),
      money,
    };
  },
  // Тест-хелпер: поставить персонажа вплотную к машине (для проверки посадки/вождения).
  teleportToCar() {
    if (inCar) return;
    const p = car.getExitPosition();
    character.setPosition(p.x, 0, p.z);
  },
};

// ==== Старт ====
requestAnimationFrame(frame);
// Прячем экран загрузки после первого кадра.
requestAnimationFrame(() => {
  const loading = document.getElementById('loading');
  if (loading) loading.classList.add('hidden');
});
