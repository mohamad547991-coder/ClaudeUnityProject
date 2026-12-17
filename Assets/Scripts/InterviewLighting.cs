using UnityEngine;

namespace CuratorStudy
{
    public static class InterviewLighting
    {
        public static void Apply(Transform interviewRoot)
        {
            if (interviewRoot == null) return;

            Light[] lights = interviewRoot.GetComponentsInChildren<Light>(true);
            Light key = Find(lights, "TableLight");
            if (key == null)
                key = Create(interviewRoot, "TableLight", new Vector3(0f, 2.28f, 0.3f));

            foreach (Light light in lights)
            {
                if (light == null || light == key) continue;
                light.shadows = LightShadows.None;

                switch (light.name)
                {
                    case "FaceFill":
                        ConfigurePoint(light, 0.16f, 3.0f, new Color(0.94f, 0.96f, 1f));
                        break;
                    case "RoomFill":
                        ConfigurePoint(light, 0.24f, 4.6f, new Color(1f, 0.97f, 0.93f));
                        break;
                    case "HallLight":
                        ConfigurePoint(light, 0.26f, 4.8f, new Color(1f, 0.97f, 0.92f));
                        break;
                    case "GalleryFill":
                        ConfigurePoint(light, 0.14f, 3.4f, new Color(0.92f, 0.95f, 1f));
                        break;
                }
            }

            if (Find(lights, "FaceFill") == null)
                ConfigurePoint(Create(interviewRoot, "FaceFill", new Vector3(-0.8f, 1.8f, 0.8f)),
                    0.16f, 3.0f, new Color(0.94f, 0.96f, 1f));

            key.gameObject.SetActive(true);
            key.enabled = true;
            key.type = LightType.Spot;
            key.lightmapBakeType = LightmapBakeType.Realtime;
            key.renderMode = LightRenderMode.ForcePixel;
            key.cullingMask = ~0;
            key.transform.localPosition = new Vector3(0f, 2.28f, 0.3f);
            key.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            key.color = new Color(1f, 0.96f, 0.89f);
            key.intensity = 1.85f;
            key.range = 4.8f;
            key.spotAngle = 115f;
            key.innerSpotAngle = 100f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.85f;
            key.shadowNearPlane = 0.12f;
            key.shadowBias = 0.04f;
            key.shadowNormalBias = 0.35f;
        }

        static Light Find(Light[] lights, string name)
        {
            foreach (Light light in lights)
                if (light != null && light.name == name) return light;
            return null;
        }

        static Light Create(Transform parent, string name, Vector3 localPosition)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go.AddComponent<Light>();
        }

        static void ConfigurePoint(Light light, float intensity, float range, Color color)
        {
            light.enabled = true;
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
