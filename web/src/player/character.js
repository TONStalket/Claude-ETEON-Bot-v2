import * as THREE from 'three';

// Персонаж игрока от 3-го лица.
// Плейсхолдерная лоу-поли модель (капсула + голова + конечности) — оригинальная,
// собирается из примитивов. Движение относительно направления камеры (yaw).

const WALK_SPEED = 4.2;
const RUN_SPEED = 8.0;
const RADIUS = 0.5; // радиус для столкновений

export class Character {
  constructor() {
    this.group = new THREE.Group();
    this.position = this.group.position; // ссылка на позицию группы (ноги на y=0)
    this.heading = 0; // текущий угол поворота модели
    this._walkPhase = 0;

    this._buildModel();
  }

  _buildModel() {
    const skin = new THREE.MeshStandardMaterial({ color: 0xd9a56b, roughness: 0.8 });
    const jacket = new THREE.MeshStandardMaterial({ color: 0x2f6f9e, roughness: 0.7 });
    const pants = new THREE.MeshStandardMaterial({ color: 0x2a2f3a, roughness: 0.9 });

    // Торс (капсула).
    const torso = new THREE.Mesh(new THREE.CapsuleGeometry(0.32, 0.6, 4, 10), jacket);
    torso.position.y = 1.15;
    torso.castShadow = true;
    this.group.add(torso);

    // Голова.
    const head = new THREE.Mesh(new THREE.SphereGeometry(0.26, 14, 12), skin);
    head.position.y = 1.72;
    head.castShadow = true;
    this.group.add(head);

    // Руки (свингуются при ходьбе).
    this.armL = limb(jacket, 0.12, 0.55);
    this.armL.position.set(-0.42, 1.35, 0);
    this.group.add(this.armL);
    this.armR = limb(jacket, 0.12, 0.55);
    this.armR.position.set(0.42, 1.35, 0);
    this.group.add(this.armR);

    // Ноги.
    this.legL = limb(pants, 0.14, 0.7);
    this.legL.position.set(-0.16, 0.7, 0);
    this.group.add(this.legL);
    this.legR = limb(pants, 0.14, 0.7);
    this.legR.position.set(0.16, 0.7, 0);
    this.group.add(this.legR);
  }

  setPosition(x, y, z) {
    this.group.position.set(x, y, z);
  }

  setVisible(v) {
    this.group.visible = v;
  }

  // moveVec: {x,y} из ввода; yaw: угол камеры; colliders/bounds — для столкновений.
  update(dt, moveVec, yaw, colliders, bounds) {
    // Базис движения относительно камеры.
    const forward = new THREE.Vector3(-Math.sin(yaw), 0, -Math.cos(yaw));
    const right = new THREE.Vector3(Math.cos(yaw), 0, -Math.sin(yaw));

    const dir = new THREE.Vector3();
    dir.addScaledVector(forward, moveVec.y);
    dir.addScaledVector(right, moveVec.x);

    const moving = dir.lengthSq() > 1e-4;
    if (moving) {
      dir.normalize();
      const speed = this._running ? RUN_SPEED : WALK_SPEED;
      const next = this.group.position.clone().addScaledVector(dir, speed * dt);

      resolveCollisions(next, RADIUS, colliders);
      clampToBounds(next, RADIUS, bounds);

      this.group.position.copy(next);

      // Плавный поворот модели к направлению движения.
      const targetHeading = Math.atan2(dir.x, dir.z);
      this.heading = lerpAngle(this.heading, targetHeading, 1 - Math.pow(0.001, dt));
      this.group.rotation.y = this.heading;

      // Анимация ходьбы: качание конечностей.
      const rate = this._running ? 14 : 9;
      this._walkPhase += dt * rate;
      const swing = Math.sin(this._walkPhase) * 0.6;
      this.legL.rotation.x = swing;
      this.legR.rotation.x = -swing;
      this.armL.rotation.x = -swing;
      this.armR.rotation.x = swing;
    } else {
      // Возврат конечностей в нейтраль.
      this._walkPhase = 0;
      this.legL.rotation.x *= 0.8;
      this.legR.rotation.x *= 0.8;
      this.armL.rotation.x *= 0.8;
      this.armR.rotation.x *= 0.8;
    }
  }

  set running(v) {
    this._running = v;
  }
}

// Конечность: бокс с точкой вращения в верхнем конце.
function limb(mat, w, h) {
  const pivot = new THREE.Group();
  const geo = new THREE.BoxGeometry(w, h, w);
  const mesh = new THREE.Mesh(geo, mat);
  mesh.position.y = -h / 2; // свисает вниз от точки поворота
  mesh.castShadow = true;
  pivot.add(mesh);
  return pivot;
}

// Выталкивание из зданий: AABB, расширенный на радиус; сдвиг по минимальному проникновению.
export function resolveCollisions(pos, radius, colliders) {
  for (let iter = 0; iter < 2; iter++) {
    for (const c of colliders) {
      const minX = c.minX - radius;
      const maxX = c.maxX + radius;
      const minZ = c.minZ - radius;
      const maxZ = c.maxZ + radius;
      if (pos.x > minX && pos.x < maxX && pos.z > minZ && pos.z < maxZ) {
        const penLeft = pos.x - minX;
        const penRight = maxX - pos.x;
        const penTop = pos.z - minZ;
        const penBottom = maxZ - pos.z;
        const minPen = Math.min(penLeft, penRight, penTop, penBottom);
        if (minPen === penLeft) pos.x = minX;
        else if (minPen === penRight) pos.x = maxX;
        else if (minPen === penTop) pos.z = minZ;
        else pos.z = maxZ;
      }
    }
  }
}

export function clampToBounds(pos, radius, bounds) {
  const m = radius;
  pos.x = Math.max(bounds.minX + m, Math.min(bounds.maxX - m, pos.x));
  pos.z = Math.max(bounds.minZ + m, Math.min(bounds.maxZ - m, pos.z));
}

// Интерполяция угла по кратчайшей дуге.
function lerpAngle(a, b, t) {
  let diff = b - a;
  while (diff > Math.PI) diff -= Math.PI * 2;
  while (diff < -Math.PI) diff += Math.PI * 2;
  return a + diff * t;
}
