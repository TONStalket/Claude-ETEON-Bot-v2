import * as THREE from 'three';

// Орбитальная камера следования от 3-го лица.
// Обзор крутится дельтой из Input (мышь/тач). yaw задаёт направление движения персонажа.

export class FollowCamera {
  constructor(aspect) {
    this.cam = new THREE.PerspectiveCamera(60, aspect, 0.1, 1000);
    this.yaw = 0; // горизонтальный угол (радианы)
    this.pitch = 0.35; // наклон вниз
    this.distance = 7;
    this.targetHeight = 2.2; // высота точки, на которую смотрим (голова)

    this._sensitivity = 0.0045;
    this._minPitch = -0.2;
    this._maxPitch = 1.2;

    // Сглаженная позиция, к которой стремится камера.
    this._current = new THREE.Vector3();
    this._initialized = false;
  }

  setDistance(d) {
    this.distance = d;
  }

  applyLook(dx, dy) {
    this.yaw -= dx * this._sensitivity;
    this.pitch += dy * this._sensitivity;
    this.pitch = Math.max(this._minPitch, Math.min(this._maxPitch, this.pitch));
  }

  // targetPos — THREE.Vector3 позиции цели (персонаж/машина).
  update(targetPos, dt) {
    const focus = new THREE.Vector3(
      targetPos.x,
      targetPos.y + this.targetHeight,
      targetPos.z
    );

    // Сферические координаты позиции камеры относительно фокуса.
    const horiz = Math.cos(this.pitch) * this.distance;
    const offset = new THREE.Vector3(
      Math.sin(this.yaw) * horiz,
      Math.sin(this.pitch) * this.distance + 1.0,
      Math.cos(this.yaw) * horiz
    );
    const desired = focus.clone().add(offset);

    if (!this._initialized) {
      this._current.copy(desired);
      this._initialized = true;
    } else {
      // Экспоненциальное сглаживание, стабильное при разном dt.
      const k = 1 - Math.pow(0.0015, dt);
      this._current.lerp(desired, k);
    }

    this.cam.position.copy(this._current);
    this.cam.lookAt(focus);
  }

  onResize(aspect) {
    this.cam.aspect = aspect;
    this.cam.updateProjectionMatrix();
  }
}
