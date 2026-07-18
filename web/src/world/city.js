import * as THREE from 'three';

// Процедурная генерация ОРИГИНАЛЬНОГО квартала NEOGRAD.
// Ничего не импортируется из сторонних игр — вся геометрия и текстуры строятся кодом.
//
// Возвращает:
//   { group, colliders, playerSpawn, carSpawn, bounds }
// colliders — массив AABB { minX, maxX, minZ, maxZ } для столкновений персонажа/машины.

const BLOCK = 40; // сторона застраиваемого квартала
const ROAD = 14; // ширина дороги между кварталами
const CELL = BLOCK + ROAD; // шаг сетки
const GRID = 4; // сетка GRID x GRID кварталов (чётное — дорога проходит через центр)

export function createCity(scene) {
  const group = new THREE.Group();
  group.name = 'city';
  const colliders = [];
  const rng = mulberry32(20260718); // фиксированный сид — город одинаков при каждом запуске

  const half = (GRID * CELL) / 2;
  const bounds = { minX: -half, maxX: half, minZ: -half, maxZ: half };

  // --- Земля (трава/основание) ---
  const groundGeo = new THREE.PlaneGeometry(GRID * CELL + ROAD, GRID * CELL + ROAD);
  const groundMat = new THREE.MeshStandardMaterial({ color: 0x2b3a24, roughness: 1 });
  const ground = new THREE.Mesh(groundGeo, groundMat);
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  group.add(ground);

  // --- Дорожная сеть ---
  const roadMat = new THREE.MeshStandardMaterial({ color: 0x1c2026, roughness: 0.9 });
  const markMat = new THREE.MeshStandardMaterial({
    color: 0xffcf4d,
    emissive: 0x3a2f00,
    roughness: 0.6,
  });
  for (let i = 0; i <= GRID; i++) {
    const coord = -half + i * CELL - ROAD / 2;
    // Горизонтальная дорога (вдоль X)
    addRoad(group, roadMat, markMat, 0, coord, GRID * CELL + ROAD, ROAD, true);
    // Вертикальная дорога (вдоль Z)
    addRoad(group, roadMat, markMat, coord, 0, ROAD, GRID * CELL + ROAD, false);
  }

  // --- Кварталы с застройкой ---
  const buildingTextures = makeBuildingTextures();
  for (let cx = 0; cx < GRID; cx++) {
    for (let cz = 0; cz < GRID; cz++) {
      const centerX = -half + ROAD / 2 + BLOCK / 2 + cx * CELL;
      const centerZ = -half + ROAD / 2 + BLOCK / 2 + cz * CELL;

      // Один квартал делаем парком для разнообразия.
      const isPark = cx === 1 && cz === 2;
      if (isPark) {
        addPark(group, colliders, centerX, centerZ, BLOCK, rng);
      } else {
        addBlock(group, colliders, centerX, centerZ, BLOCK, rng, buildingTextures);
      }
    }
  }

  // Спавн персонажа — на перекрёстке у центра.
  const playerSpawn = new THREE.Vector3(-ROAD / 2 - 2, 0, 0);
  // Спавн машины — рядом, на дороге.
  const carSpawn = { x: -ROAD / 2 - 2, z: 10, heading: 0 };

  scene.add(group);
  return { group, colliders, playerSpawn, carSpawn, bounds };
}

// Дорога + пунктирная разметка по центру.
function addRoad(group, roadMat, markMat, x, z, w, d, horizontal) {
  const geo = new THREE.PlaneGeometry(w, d);
  const road = new THREE.Mesh(geo, roadMat);
  road.rotation.x = -Math.PI / 2;
  road.position.set(x, 0.02, z);
  road.receiveShadow = true;
  group.add(road);

  // Пунктир по центру.
  const dashLen = 3;
  const gap = 3;
  const total = horizontal ? w : d;
  const count = Math.floor(total / (dashLen + gap));
  const dashGeo = new THREE.PlaneGeometry(
    horizontal ? dashLen : 0.5,
    horizontal ? 0.5 : dashLen
  );
  for (let i = 0; i < count; i++) {
    const dash = new THREE.Mesh(dashGeo, markMat);
    dash.rotation.x = -Math.PI / 2;
    const offset = -total / 2 + dashLen / 2 + i * (dashLen + gap);
    if (horizontal) dash.position.set(x + offset, 0.03, z);
    else dash.position.set(x, 0.03, z + offset);
    group.add(dash);
  }
}

// Застроенный квартал: тротуар-платформа + несколько зданий + фонари.
function addBlock(group, colliders, cx, cz, size, rng, textures) {
  // Тротуар (слегка приподнятая платформа).
  const sidewalkGeo = new THREE.BoxGeometry(size, 0.3, size);
  const sidewalkMat = new THREE.MeshStandardMaterial({ color: 0x555a63, roughness: 1 });
  const sidewalk = new THREE.Mesh(sidewalkGeo, sidewalkMat);
  sidewalk.position.set(cx, 0.15, cz);
  sidewalk.receiveShadow = true;
  group.add(sidewalk);

  // Делим квартал 2x2 на здания (с отступами под тротуар).
  const inner = size * 0.8;
  const cellCount = 2;
  const cell = inner / cellCount;
  const start = -inner / 2 + cell / 2;

  for (let i = 0; i < cellCount; i++) {
    for (let j = 0; j < cellCount; j++) {
      if (rng() < 0.12) continue; // иногда пропуск — двор
      const bw = cell * (0.62 + rng() * 0.28);
      const bd = cell * (0.62 + rng() * 0.28);
      const bh = 8 + Math.floor(rng() * 6) * 6; // 8..38, ступенчато
      const bx = cx + start + i * cell;
      const bz = cz + start + j * cell;

      const tex = textures[Math.floor(rng() * textures.length)];
      const facadeTex = tex.clone();
      facadeTex.needsUpdate = true;
      facadeTex.wrapS = THREE.RepeatWrapping;
      facadeTex.wrapT = THREE.RepeatWrapping;
      facadeTex.repeat.set(Math.max(1, Math.round(bw / 6)), Math.max(1, Math.round(bh / 6)));

      const mat = new THREE.MeshStandardMaterial({
        map: facadeTex,
        color: 0xffffff,
        roughness: 0.85,
        metalness: 0.05,
      });
      const geo = new THREE.BoxGeometry(bw, bh, bd);
      const building = new THREE.Mesh(geo, mat);
      building.position.set(bx, 0.3 + bh / 2, bz);
      building.castShadow = true;
      building.receiveShadow = true;
      group.add(building);

      // Коллайдер по footprint здания.
      colliders.push({
        minX: bx - bw / 2,
        maxX: bx + bw / 2,
        minZ: bz - bd / 2,
        maxZ: bz + bd / 2,
      });
    }
  }

  // Фонари по углам квартала.
  addStreetlight(group, cx - size / 2 + 2, cz - size / 2 + 2);
  addStreetlight(group, cx + size / 2 - 2, cz + size / 2 - 2);
}

// Парк: зелёная площадка + деревья.
function addPark(group, colliders, cx, cz, size, rng) {
  const geo = new THREE.BoxGeometry(size, 0.2, size);
  const mat = new THREE.MeshStandardMaterial({ color: 0x35632f, roughness: 1 });
  const lawn = new THREE.Mesh(geo, mat);
  lawn.position.set(cx, 0.1, cz);
  lawn.receiveShadow = true;
  group.add(lawn);

  const trunkMat = new THREE.MeshStandardMaterial({ color: 0x5b3b22, roughness: 1 });
  const leafMat = new THREE.MeshStandardMaterial({ color: 0x2f7d34, roughness: 1 });
  const treeCount = 10;
  for (let i = 0; i < treeCount; i++) {
    const tx = cx + (rng() - 0.5) * size * 0.8;
    const tz = cz + (rng() - 0.5) * size * 0.8;
    const trunk = new THREE.Mesh(new THREE.CylinderGeometry(0.4, 0.5, 3, 6), trunkMat);
    trunk.position.set(tx, 1.5, tz);
    trunk.castShadow = true;
    group.add(trunk);
    const leaves = new THREE.Mesh(new THREE.ConeGeometry(2.2, 4, 8), leafMat);
    leaves.position.set(tx, 4.5, tz);
    leaves.castShadow = true;
    group.add(leaves);
  }
}

function addStreetlight(group, x, z) {
  const poleMat = new THREE.MeshStandardMaterial({ color: 0x2a2d33, roughness: 0.8 });
  const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.15, 0.2, 6, 6), poleMat);
  pole.position.set(x, 3, z);
  pole.castShadow = true;
  group.add(pole);
  const lampMat = new THREE.MeshStandardMaterial({
    color: 0xfff2c0,
    emissive: 0xffd873,
    emissiveIntensity: 1.4,
  });
  const lamp = new THREE.Mesh(new THREE.SphereGeometry(0.35, 8, 8), lampMat);
  lamp.position.set(x, 6, z);
  group.add(lamp);
}

// Набор процедурных фасадных текстур с «окнами» (canvas → CanvasTexture).
function makeBuildingTextures() {
  const palettes = [
    { wall: '#3d4657', win: '#9fd0ff', lit: '#ffe08a' },
    { wall: '#5a4a4a', win: '#c7d6e6', lit: '#ffd27a' },
    { wall: '#40564f', win: '#bfe9d8', lit: '#ffe6a0' },
    { wall: '#4a4560', win: '#d0c4f0', lit: '#ffd9f0' },
  ];
  return palettes.map((p) => makeFacadeTexture(p));
}

function makeFacadeTexture({ wall, win, lit }) {
  const c = document.createElement('canvas');
  c.width = 128;
  c.height = 128;
  const ctx = c.getContext('2d');
  ctx.fillStyle = wall;
  ctx.fillRect(0, 0, 128, 128);

  const cols = 4;
  const rows = 4;
  const pad = 10;
  const cw = (128 - pad * (cols + 1)) / cols;
  const ch = (128 - pad * (rows + 1)) / rows;
  for (let i = 0; i < cols; i++) {
    for (let j = 0; j < rows; j++) {
      ctx.fillStyle = Math.random() < 0.35 ? lit : win;
      const x = pad + i * (cw + pad);
      const y = pad + j * (ch + pad);
      ctx.fillRect(x, y, cw, ch);
    }
  }
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.anisotropy = 4;
  return tex;
}

// Детерминированный ГПСЧ (mulberry32) для повторяемой генерации.
function mulberry32(a) {
  return function () {
    a |= 0;
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

// Экспортируем константы — пригодятся для миникарты.
export const CITY_META = { BLOCK, ROAD, CELL, GRID };
