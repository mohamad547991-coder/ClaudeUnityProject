using UnityEngine;
using UnityEngine.Rendering;

namespace CuratorStudy
{
    public static class ReferenceAppearance
    {
        public static GameObject CreateImage(Transform parent, string name, Texture2D texture, Vector3 localPosition, Vector3 facing, float width, float height, bool transparent = false)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = Quaternion.LookRotation(-facing.normalized);
            GameObject image = GameObject.CreatePrimitive(PrimitiveType.Quad);
            image.name = name + "Image";
            image.transform.SetParent(root.transform, false);
            image.transform.localScale = new Vector3(width, height, 1f);
            Collider collider = image.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            MeshRenderer renderer = image.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = PhotoMaterial(name + "Material", texture, transparent);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return root;
        }

        public static Material PhotoMaterial(string name, Texture2D texture, bool transparent)
        {
            Shader shader = transparent ? Shader.Find("Sprites/Default") : Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find(transparent ? "Unlit/Transparent" : "Unlit/Texture");
            Material material = RuntimeAssets.Own(new Material(shader));
            material.name = name;
            material.mainTexture = texture;
            material.color = Color.white;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
            material.SetShaderPassEnabled("ShadowCaster", false);
            if (transparent)
            {
                if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
                if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
                material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            return material;
        }
    }
}
