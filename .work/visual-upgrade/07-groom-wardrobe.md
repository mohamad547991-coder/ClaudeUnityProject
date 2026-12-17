Implement subtle groom and clothing visual detail for C:\Users\user\Desktop\ClaudeUnityProject. You own ONLY new Assets/Scripts/CharacterGroom.cs and Assets/Scripts/CharacterWardrobe.cs. Do not edit any existing file.

Unity 6000.6.10f1, URP 17.6, Quest 3S. Read Assets/Scripts/CharacterAvatar.cs, SecurityScenario.cs, SuspectController.cs and supplied character textures, plus Assets/Editor/VisualUpgradeAudit.cs. APIs:
- public static class CharacterGroom { public static void Apply(CharacterAvatar avatar, bool amjadAppearance); }
- public static class CharacterWardrobe { public static void Apply(CharacterAvatar avatar, bool amjadAppearance); }
Coordinator calls each once at the end of CharacterAvatar.Build after all bones and poses exist. Methods must be idempotent and work for Amjad, escort officer and cell prisoner.

Preserve the supplied photo-based face and striped clothing design, skeleton, hit zones, TriangleCount budget and interactions. Avoid uncanny extra geometry. Focus on believable small-scale hair/facial-hair transition and fabric seam/collar/cuff detail that follows existing bones, or deterministic subtle normal/color variation applied through owned materials. Use existing Build helpers and public CharacterAvatar.Bone APIs. Do not alter the supplied source PNGs, add dependencies, produce per-frame work, or add physics/cloth simulations.

You may add a very small number of lightweight detail meshes only if they substantially improve a close-up, have valid normals/tangents/UVs and do not intersect the face. No duplicate body meshes, beards covering lips, face cards or oversized collars. Officer wardrobe must remain a plausible uniform; do not put Amjad's stripes on others. If robust detail cannot be achieved from available mesh/UVs, implement restrained texture/material improvements instead and explain the evidence.

No Unity process; coordinator compiles and validates. Report exactly what changed and integration APIs. No git or agents. Finish with Orca worker_done per your preamble.