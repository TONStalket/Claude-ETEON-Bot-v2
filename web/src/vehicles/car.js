import * as THREE from 'three';
import { resolveCollisions, clampToBounds } from '../player/character.js';

// Оригинальная блочная машина + аркадная физика вождения.
// Модель — из примитивов (кузов/кабина/колёса/фары), никаких сторонних ассетов.

const MAX_FWD = 24; // макс. скорость вперёд, м/с
const MAX_REV = 8; // макс. скорость назад
const ACCEL = 16;
const BRAKE = 34;
const ROLL_DRAG = 1.2; // сопротивление качению (к нулю)
const AIR_DRAG = 0.02; // квадратичное сопротивление
const TURN_RATE = 2.0; // рад/с при полном руле
const BODY_RADIUS = 1.9; // радиус для столкновений

export class Car {
  constructor(spawn) {
    this.group = new THREE.Group();
    this.position = this.group.position;
    this.heading = spawn.heading ?? 0;
    this.speed = 0;
    this._steer = 0;

    this.group.position.set(spawn.x, 0, spawn.z);
    this.group.rotation.y = this.heading;

    this._buildModel();
  }

  _buildModel() {
    const bodyMat = new THREE.MeshStandardMaterial({
      color: 0x9c2b2b,
      roughness: 0.4,
      metalness: 0.4,
    });
    const cabinMat = new THREE.MeshStandardMaterial({
      color: 0x1a2230,
      roughness: 0.2,
      metalness: 0.6,
    });
    const tyreMat = new THREE.MeshStandardMaterial({ color: 0x101216, roughness: 0.9 });

    // Кузов.
    const body = new THREE.Mesh(new THREE.BoxGeometry(2.2, 0.8, 4.4), bodyMat);
    body.position.y = 0.85;
    body.castShadow = true;
    this.group.add(body);

    // Нижняя юбка (шире, ниже) — форма.
    const skirt = new THREE.Mesh(new THREE.BoxGeometry(2.0, 0.5, 4.0), bodyMat);
    skirt.position.y = 0.45;
    this.group.add(skirt);

    // Кабина.
    const cabin = new THREE.Mesh(new THREE.BoxGeometry(1.9, 0.75, 2.2), cabinMat);
    cabin.position.set(0, 1.55, -0.2);
    cabin.castShadow = true;
    this.group.add(cabin);

    // Колёса (перед +Z).
    this.wheels = [];
    const wheelGeo = new THREE.CylinderGeometry(0.5, 0.5, 0.4, 14);
    const positions = [
      [-1.05, 0.5, 1.4, true],
      [1.05, 0.5, 1.4, true],
      [-1.05, 0.5, -1.4, false],
      [1.05, 0.5, -1.4, false],
    ];
    for (const [x, y, z, front] of positions) {
      const pivot = new THREE.Group();
      pivot.position.set(x, y, z);
      const wheel = new THREE.Mesh(wheelGeo, tyreMat);
      wheel.rotation.z = Math.PI / 2; // ось вращения по X
      wheel.castShadow = true;
      pivot.add(wheel);
      pivot.userData.front = front;
      pivot.userData.spin = wheel;
      this.group.add(pivot);
      this.wheels.push(pivot);
    }

    // Фары / стопы.
    const headMat = new THREE.MeshStandardMaterial({
      color: 0xffffff,
      emissive: 0xfff2c0,
      emissiveIntensity: 1.2,
    });
    const tailMat = new THREE.MeshStandardMaterial({
      color: 0x330000,
      emissive: 0xff2a2a,
      emissiveIntensity: 0.8,
    });
    for (const sx of [-0.7, 0.7]) {
      const h = new THREE.Mesh(new THREE.BoxGeometry(0.4, 0.25, 0.1), headMat);
      h.position.set(sx, 0.85, 2.2);
      this.group.add(h);
      const t = new THREE.Mesh(new THREE.BoxGeometry(0.4, 0.25, 0.1), tailMat);
      t.position.set(sx, 0.85, -2.2);
      this.group.add(t);
    }
  }

  // Управляемая машина: throttle из moveVec.y, руль из moveVec.x.
  update(dt, moveVec, handbrake, colliders, bounds) {
    const throttle = moveVec.y;
    const steerInput = moveVec.x;

    // Продольная динамика.
    if (throttle > 0.01) {
      this.speed += ACCEL * throttle * dt;
    } else if (throttle < -0.01) {
      if (this.speed > 0) this.speed += -BRAKE * dt; // тормоз
      else this.speed += ACCEL * throttle * dt; // задний ход
    }

    // Ручник — резкое замедление.
    if (handbrake) this.speed *= Math.pow(0.02, dt);

    // Сопротивления → к нулю.
    const drag = ROLL_DRAG * dt + AIR_DRAG * Math.abs(this.speed) * dt;
    if (this.speed > 0) this.speed = Math.max(0, this.speed - drag);
    else if (this.speed < 0) this.speed = Math.min(0, this.speed + drag);

    this.speed = Math.max(-MAX_REV, Math.min(MAX_FWD, this.speed));

    // Поворот: эффективен только на ходу, инвертируется при заднем ходе.
    const speedFactor = Math.min(1, Math.abs(this.speed) / 6);
    this.heading += -steerInput * TURN_RATE * dt * speedFactor * Math.sign(this.speed);
    this.group.rotation.y = this.heading;

    // Перемещение по направлению (перёд = +Z локально).
    const forward = new THREE.Vector3(Math.sin(this.heading), 0, Math.cos(this.heading));
    const next = this.group.position.clone().addScaledVector(forward, this.speed * dt);

    const before = next.clone();
    resolveCollisions(next, BODY_RADIUS, colliders);
    clampToBounds(next, BODY_RADIUS, bounds);
    // Если оттолкнуло стеной — гасим скорость.
    if (before.distanceToSquared(next) > 0.0004) this.speed *= 0.25;

    this.group.position.copy(next);

    // Визуал: руление передних колёс + вращение всех.
    this._steer = THREE.MathUtils.lerp(this._steer, -steerInput * 0.5, 1 - Math.pow(0.001, dt));
    const spinDelta = (this.speed / 0.5) * dt; // рад
    for (const w of this.wheels) {
      w.rotation.y = w.userData.front ? this._steer : 0;
      w.userData.spin.rotation.x += spinDelta;
    }
  }

  // Точка, куда высадить персонажа (слева от кузова).
  getExitPosition() {
    const left = new THREE.Vector3(-Math.cos(this.heading), 0, Math.sin(this.heading));
    return this.group.position.clone().addScaledVector(left, 2.4);
  }

  getSpeedKmh() {
    return Math.round(Math.abs(this.speed) * 3.6);
  }
}
