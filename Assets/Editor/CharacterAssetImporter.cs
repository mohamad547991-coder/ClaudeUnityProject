using UnityEditor;
namespace CuratorStudyEditor
{
    public sealed class CharacterAssetImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if(!assetPath.StartsWith("Assets/Resources/Character/")) return;
            var texture=(TextureImporter)assetImporter;
            texture.maxTextureSize=2048;texture.mipmapEnabled=true;texture.anisoLevel=4;
            texture.alphaIsTransparency=true;texture.textureCompression=TextureImporterCompression.Compressed;
            texture.SetPlatformTextureSettings(new TextureImporterPlatformSettings {name="Android",overridden=true,maxTextureSize=2048,format=TextureImporterFormat.ASTC_6x6});
        }
    }
}
