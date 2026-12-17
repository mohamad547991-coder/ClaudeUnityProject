using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace CuratorStudyEditor
{
    public sealed class QuestVoiceNetworkManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 10000;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            // Private LAN/USB speech is HTTP; OnlineInterviewClient still rejects public HTTP.
            // Preserve Unity/OpenXR activities and metadata by editing only this attribute.
            string manifest=Path.Combine(path,"src/main/AndroidManifest.xml");
            var document=new XmlDocument();document.Load(manifest);
            var application=document.SelectSingleNode("/manifest/application") as XmlElement;
            if(application==null) throw new InvalidDataException("Unity application manifest missing");
            application.SetAttribute("usesCleartextTraffic","http://schemas.android.com/apk/res/android","true");
            document.Save(manifest);
        }
    }
}
