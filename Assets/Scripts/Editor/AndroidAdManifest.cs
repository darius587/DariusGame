#if UNITY_ANDROID
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEngine;

namespace Zhuzbai.Platformer.Editor
{
    internal sealed class AndroidAdManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
                manifestPath = Path.Combine(path, "unityLibrary", "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
            {
                Debug.LogWarning("Check hardware acceleration in the Android banner host manifest.");
                return;
            }
            var manifest = XDocument.Load(manifestPath, LoadOptions.PreserveWhitespace);
            XNamespace android = "http://schemas.android.com/apk/res/android";
            var activity = manifest.Descendants("activity").FirstOrDefault(element =>
                (string)element.Attribute(android + "name") is
                    "com.unity3d.player.UnityPlayerGameActivity" or "com.unity3d.player.UnityPlayerActivity");
            if (activity == null)
            {
                Debug.LogWarning("Verify hardware acceleration on the custom Android activity hosting banner ads.");
                return;
            }

            // Android video banners require hardware acceleration in the host activity.
            activity.SetAttributeValue(android + "hardwareAccelerated", "true");
            manifest.Save(manifestPath, SaveOptions.DisableFormatting);
        }
    }
}
#endif
