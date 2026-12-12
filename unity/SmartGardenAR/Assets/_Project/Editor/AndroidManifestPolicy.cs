#if UNITY_ANDROID || UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Android;

namespace SmartGarden.Editor
{
    // Apply to this generated app project only. Never modify the user's shared EasyAR SDK.
    public sealed class AndroidManifestPolicy : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 10000;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src/main/AndroidManifest.xml");
            var document = XDocument.Load(manifest); var root = document.Root;
            XNamespace android = "http://schemas.android.com/apk/res/android";
            XNamespace tools = "http://schemas.android.com/tools";
            root.SetAttributeValue(XNamespace.Xmlns + "tools", tools.NamespaceName);
            string[] unused = { "android.permission.READ_PHONE_STATE", "android.permission.READ_EXTERNAL_STORAGE", "android.permission.WRITE_EXTERNAL_STORAGE" };
            foreach (string permission in unused)
            {
                foreach (var existing in root.Elements("uses-permission").Where(p => (string)p.Attribute(android + "name") == permission).ToArray()) existing.Remove();
                root.Add(new XElement("uses-permission", new XAttribute(android + "name", permission), new XAttribute(tools + "node", "remove")));
            }
            // Nearby devices are optional. Android 11 and older gate BLE scans on location.
            XElement Entry(string type, string name)
            {
                var node = root.Elements(type).FirstOrDefault(e => (string)e.Attribute(android + "name") == name);
                if (node == null) root.Add(node = new XElement(type, new XAttribute(android + "name", name)));
                return node;
            }
            Entry("uses-feature", "android.hardware.bluetooth_le").SetAttributeValue(android + "required", "false");
            foreach (string name in new[] { "BLUETOOTH", "BLUETOOTH_ADMIN", "ACCESS_FINE_LOCATION" })
                Entry("uses-permission", "android.permission." + name).SetAttributeValue(android + "maxSdkVersion", "30");
            Entry("uses-permission", "android.permission.BLUETOOTH_SCAN").SetAttributeValue(android + "usesPermissionFlags", "neverForLocation");
            Entry("uses-permission", "android.permission.BLUETOOTH_CONNECT");
            bool cleartext = PlayerSettings.insecureHttpOption == InsecureHttpOption.AlwaysAllowed ||
                (EditorUserBuildSettings.development && PlayerSettings.insecureHttpOption == InsecureHttpOption.DevelopmentOnly);
            root.Element("application").SetAttributeValue(android + "usesCleartextTraffic", cleartext ? "true" : "false");
            var application = root.Element("application");
            application.SetAttributeValue(android + "allowBackup", "false");
            const string saveActivity = "com.smartgarden.export.MarkerSaveActivity";
            if (!application.Elements("activity").Any(a => (string)a.Attribute(android + "name") == saveActivity))
                application.Add(new XElement("activity", new XAttribute(android + "name", saveActivity),
                    new XAttribute(android + "exported", "false"),
                    new XAttribute(android + "theme", "@android:style/Theme.Translucent.NoTitleBar")));
            document.Save(manifest);
        }
    }
}
#endif
