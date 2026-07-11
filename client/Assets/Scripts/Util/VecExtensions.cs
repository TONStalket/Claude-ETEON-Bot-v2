using Eteon.Shared;
using UnityEngine;

namespace Eteon.Client.Util
{
    public static class VecExtensions
    {
        public static Vector3 ToUnity(this Vec3 v) => new Vector3(v.X, v.Y, v.Z);
        public static Vec3 ToShared(this Vector3 v) => new Vec3(v.x, v.y, v.z);
    }
}
