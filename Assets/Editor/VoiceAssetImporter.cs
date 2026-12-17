using UnityEditor;

namespace CuratorStudyEditor
{
    public class VoiceAssetImporter : AssetPostprocessor
    {
        void OnPreprocessAsset()
        {
            if(!(assetImporter is PluginImporter plugin)) return;
            if(assetPath.StartsWith("Assets/Plugins/x86_64/") && assetPath.EndsWith(".dll"))
            {
                plugin.SetCompatibleWithAnyPlatform(false);
                plugin.SetCompatibleWithEditor(true);
                plugin.SetEditorData("OS","Windows");plugin.SetEditorData("CPU","x86_64");
                plugin.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64,true);
                plugin.SetPlatformData(BuildTarget.StandaloneWindows64,"CPU","x86_64");
            }
            else if(assetPath.EndsWith("libvosk.so"))
            {
                plugin.SetCompatibleWithAnyPlatform(false);plugin.SetCompatibleWithEditor(false);
                plugin.SetCompatibleWithPlatform(BuildTarget.Android,true);
                plugin.SetPlatformData(BuildTarget.Android,"CPU","ARM64");
            }
        }
        void OnPreprocessAudio()
        {
            if(!assetPath.StartsWith("Assets/Resources/Dialogue/")) return;
            var audio=(AudioImporter)assetImporter;
            audio.forceToMono=true;
            var settings=audio.defaultSampleSettings;
            settings.loadType=UnityEngine.AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat=UnityEngine.AudioCompressionFormat.Vorbis;settings.quality=0.65f;
            audio.defaultSampleSettings=settings;
        }
    }
}
