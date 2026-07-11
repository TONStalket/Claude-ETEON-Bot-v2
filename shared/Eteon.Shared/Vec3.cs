using System;

namespace Eteon.Shared
{
    /// <summary>
    /// Минимальный вектор для протокола. Не зависит ни от UnityEngine,
    /// ни от System.Numerics, чтобы одинаково работать на сервере и клиенте.
    /// </summary>
    [Serializable]
    public struct Vec3 : IEquatable<Vec3>
    {
        public float X;
        public float Y;
        public float Z;

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Vec3 Zero => new Vec3(0f, 0f, 0f);

        public float SqrMagnitude => X * X + Y * Y + Z * Z;

        public float Magnitude => (float)Math.Sqrt(SqrMagnitude);

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator *(Vec3 a, float k) => new Vec3(a.X * k, a.Y * k, a.Z * k);

        public static float Distance(Vec3 a, Vec3 b) => (a - b).Magnitude;

        public bool Equals(Vec3 other) => X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object obj) => obj is Vec3 other && Equals(other);
        public override int GetHashCode() => (X, Y, Z).GetHashCode();

        public override string ToString() => $"({X:0.##}, {Y:0.##}, {Z:0.##})";
    }
}
