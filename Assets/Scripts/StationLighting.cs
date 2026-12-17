using UnityEngine;

namespace CuratorStudy
{
    public static class StationLighting
    {
        public static void Apply(Transform stationRoot)
        {
            if (stationRoot == null) return;

            Light[] lights = stationRoot.GetComponentsInChildren<Light>(true);
            foreach (Light light in lights)
            {
                if (light == null) continue;
                light.shadows = LightShadows.None;
                if (light.name != "StationLocalLight") continue;

                float z = stationRoot.InverseTransformPoint(light.transform.position).z;
                if (z < -15.25f)
                    Configure(light, 0.55f, 6.2f, new Color(0.90f, 0.94f, 1f));
                else if (z < -13.8f)
                    Configure(light, 0.95f, 6.5f, new Color(1f, 0.96f, 0.88f));
                else if (z < -11.5f)
                    Configure(light, 0.62f, 5.8f, new Color(0.98f, 0.97f, 0.93f));
                else if (z < -8.5f)
                    Configure(light, 0.60f, 6.0f, new Color(0.95f, 0.97f, 1f));
                else
                    Configure(light, 0.68f, 6.2f, new Color(0.98f, 0.97f, 0.92f));
            }
        }

        static void Configure(Light light, float intensity, float range, Color color)
        {
            light.type = LightType.Point;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.renderMode = LightRenderMode.Auto;
            light.intensity = intensity;
            light.range = range;
            light.color = color;
            light.shadows = LightShadows.None;
        }
    }
}
