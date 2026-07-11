using UnityEngine;

namespace Eteon.Client.Game
{
    /// <summary>
    /// Собирает тестовое окружение из примитивов: площадка, свет,
    /// «кварталы» из блоков вокруг спавна. Позже заменяется реальной
    /// картой — игровая логика от этого не зависит.
    /// </summary>
    public static class SceneBuilder
    {
        public static void BuildTestCity()
        {
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.55f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.65f, 0.7f, 0.8f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 220f;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            sun.intensity = 1.15f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(40f, 1f, 40f); // 400x400 м
            ground.GetComponent<Renderer>().material.color = new Color(0.22f, 0.24f, 0.26f);

            BuildBlocks();
        }

        private static void BuildBlocks()
        {
            var rng = new System.Random(1337);
            var buildingColor = new Color(0.45f, 0.46f, 0.5f);

            // Кольцо «зданий» вокруг спавна с проездами между ними.
            for (int gx = -4; gx <= 4; gx++)
            {
                for (int gz = -4; gz <= 4; gz++)
                {
                    // Центр 3x3 оставляем свободным под спавн-площадь.
                    if (Mathf.Abs(gx) <= 1 && Mathf.Abs(gz) <= 1) continue;
                    if ((gx + gz) % 2 == 0) continue; // шахматный порядок — «улицы»

                    float height = 6f + (float)rng.NextDouble() * 22f;
                    var building = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    building.name = $"Building_{gx}_{gz}";
                    building.transform.position = new Vector3(gx * 26f, height / 2f, gz * 26f);
                    building.transform.localScale = new Vector3(14f, height, 14f);

                    float shade = 0.85f + (float)rng.NextDouble() * 0.3f;
                    building.GetComponent<Renderer>().material.color = buildingColor * shade;
                }
            }

            // Ориентир в центре спавна.
            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "SpawnBeacon";
            beacon.transform.position = new Vector3(0f, 0.05f, 0f);
            beacon.transform.localScale = new Vector3(10f, 0.05f, 10f);
            beacon.GetComponent<Renderer>().material.color = new Color(0.28f, 0.62f, 1f, 1f);
            Object.Destroy(beacon.GetComponent<Collider>());
        }
    }
}
