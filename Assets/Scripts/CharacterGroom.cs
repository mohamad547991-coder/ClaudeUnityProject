using System;
using UnityEngine;

namespace CuratorStudy
{
    public static class CharacterGroom
    {
        const string AppliedSuffix = "_Groom";

        public static void Apply(CharacterAvatar avatar, bool amjadAppearance)
        {
            if (avatar == null) return;

            foreach (SkinnedMeshRenderer renderer in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!renderer.enabled || (renderer.name != "Hair" && renderer.name != "Brows" && renderer.name != "Lashes")) continue;
                bool hair = renderer.name == "Hair";
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < materials.Length; i++)
                {
                    Material source = materials[i];
                    if (source == null || source.name.EndsWith(AppliedSuffix, StringComparison.Ordinal)) continue;

                    Material groomed = RuntimeAssets.Own(new Material(source));
                    groomed.name = source.name + AppliedSuffix;
                    Color tint = amjadAppearance
                        ? (hair ? new Color(.94f, .925f, .91f, 1f) : new Color(.965f, .955f, .945f, 1f))
                        : (hair ? new Color(.985f, .975f, .965f, 1f) : new Color(.99f, .985f, .98f, 1f));
                    Tint(groomed, tint);
                    BlendSmoothness(groomed, hair ? .24f : .20f, .25f);
                    materials[i] = groomed;
                    changed = true;
                }

                if (changed) renderer.sharedMaterials = materials;
            }
        }

        static void Tint(Material material, Color tint)
        {
            string property = material.HasProperty("_BaseColor") ? "_BaseColor" : material.HasProperty("_Color") ? "_Color" : null;
            if (property == null) return;
            Color color = material.GetColor(property);
            material.SetColor(property, new Color(color.r * tint.r, color.g * tint.g, color.b * tint.b, color.a));
        }

        static void BlendSmoothness(Material material, float target, float weight)
        {
            string property = material.HasProperty("_Smoothness") ? "_Smoothness" : material.HasProperty("_Glossiness") ? "_Glossiness" : null;
            if (property == null) return;
            material.SetFloat(property, Mathf.Lerp(material.GetFloat(property), target, weight));
        }
    }
}
