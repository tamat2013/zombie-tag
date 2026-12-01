// A Quest app only gets the system keyboard (typing the player's name) when its manifest asks for it.
using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace ZombieTag.EditorTools
{
    public sealed class QuestKeyboard : IPostGenerateGradleAndroidProject
    {
        const string Android = "http://schemas.android.com/apk/res/android";
        const string Feature = "oculus.software.overlay_keyboard";

        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var file = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            var manifest = new XmlDocument();
            manifest.Load(file);
            foreach (XmlElement feature in manifest.GetElementsByTagName("uses-feature"))
                if (feature.GetAttribute("name", Android) == Feature) return;
            var added = manifest.CreateElement("uses-feature");
            added.SetAttribute("name", Android, Feature);
            added.SetAttribute("required", Android, "false");
            manifest.DocumentElement.AppendChild(added);
            manifest.Save(file);
        }
    }
}
