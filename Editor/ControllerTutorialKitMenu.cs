using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ControllerTutorialKit.EditorTools
{
    /// <summary>
    /// The kit's own editor commands: make a profile asset, say what state the kit is in, and
    /// ship the folder to another project.
    ///
    /// None of them is needed for the tutorial to run. It runs on defaults with no asset.
    /// The commands that build a card live with the UI adapter, because a card is that
    /// adapter's business.
    /// </summary>
    public static class ControllerTutorialKitMenu
    {
        public const string MenuRoot = "Tools/Controller Tutorial Kit/";
        public const string AssetFolder = "Assets/ControllerTutorial";
        public const string ProfilePath = AssetFolder + "/ControllerTutorialProfile.asset";
        public const string PracticeMaterialPath = AssetFolder + "/ControllerTutorialPracticeBall.mat";

        private const string RuntimeAssembly = "ControllerTutorialKit";

        /// <summary>The adapter assemblies the kit ships, and what each is for.</summary>
        private static readonly KeyValuePair<string, string>[] Adapters =
        {
            new KeyValuePair<string, string>("ControllerTutorialKit.Adapters.Meta", "input + haptics (Meta XR)"),
            new KeyValuePair<string, string>("ControllerTutorialKit.Adapters.UGUI", "card (Unity UI + TextMesh Pro)"),
        };

        [MenuItem(MenuRoot + "Create Profile Asset", false, 20)]
        public static void CreateProfile()
        {
            ControllerTutorialProfile profile = EnsureAsset<ControllerTutorialProfile>(ProfilePath, out bool created);
            AssignPracticeMaterial(profile, PracticeMaterialPath);

            Selection.activeObject = profile;
            EditorGUIUtility.PingObject(profile);
            Debug.Log(created
                ? "[ControllerTutorial] Created " + ProfilePath + ". Assign it to a Controller " +
                  "Tutorial component's Profile; with none assigned the same defaults run."
                : "[ControllerTutorial] The profile already exists at " + ProfilePath + ". Selected it.",
                profile);
        }

        /// <summary>
        /// One line, so it survives a console that shows only the first: which adapters
        /// compiled, and what a tutorial in the open scenes would run with.
        /// </summary>
        [MenuItem(MenuRoot + "Report Status", false, 21)]
        public static void ReportStatus()
        {
            var parts = new List<string>();

            foreach (KeyValuePair<string, string> adapter in Adapters)
                parts.Add(adapter.Value + ": " + (IsCompiled(adapter.Key)
                    ? "compiled"
                    : "NOT COMPILED, its package is missing, so this half does nothing"));

            ControllerTutorial[] tutorials = UnityEngine.Object.FindObjectsByType<ControllerTutorial>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (tutorials.Length == 0)
            {
                parts.Add("no Controller Tutorial in the open scenes");
            }
            else
            {
                foreach (ControllerTutorial tutorial in tutorials)
                {
                    bool card = tutorial.GetComponentInChildren<IControllerTutorialView>(true) != null;
                    parts.Add("'" + tutorial.name + "' in " + tutorial.gameObject.scene.name + ": " +
                              (tutorial.enabled ? "enabled (begins on Play)" : "disabled (a host begins it)") +
                              ", " + (card ? "card authored" : "no card, one is built when it begins"));
                }
            }

            if (Application.isPlaying)
                parts.Add("registered now: " + ControllerTutorialServices.Describe());

            Debug.Log("[ControllerTutorial] Status | " + string.Join(" | ", parts));
        }

        [MenuItem(MenuRoot + "Export Package…", false, 40)]
        private static void ExportPackage()
        {
            string folder = PackageFolder();
            if (folder == null)
            {
                Debug.LogError("[ControllerTutorial] Could not find the kit's own folder (no " +
                               "assembly definition named '" + RuntimeAssembly + "'), so there " +
                               "is nothing to export.");
                return;
            }

            string file = EditorUtility.SaveFilePanel("Export Controller Tutorial Kit", string.Empty,
                                                      "ControllerTutorialKit.unitypackage", "unitypackage");
            if (string.IsNullOrEmpty(file)) return;

            AssetDatabase.ExportPackage(folder, file, ExportPackageOptions.Recurse);
            Debug.Log("[ControllerTutorial] Exported '" + folder + "' to " + file + ". Import it " +
                      "into any project: an adapter whose package is absent there is skipped, " +
                      "not broken.");
        }

        /// <summary>
        /// The kit's root, found from its runtime assembly definition rather than assumed, so
        /// the export still ships the right folder after someone has moved it.
        /// </summary>
        public static string PackageFolder()
        {
            foreach (string guid in AssetDatabase.FindAssets(RuntimeAssembly + " t:AssemblyDefinitionAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != RuntimeAssembly) continue;

                // <root>/Runtime/ControllerTutorialKit.asmdef
                string runtime = Path.GetDirectoryName(path);
                return Path.GetDirectoryName(runtime)?.Replace('\\', '/');
            }

            return null;
        }

        /// <summary>
        /// Give a profile a practice material if it has none: a copy of the project's render
        /// pipeline default, saved as an asset so a build ships it.
        ///
        /// It is a COPY made in the editor on purpose. The pipeline's default material is only
        /// reachable in the editor, and a primitive's own default is not included in a player.
        /// </summary>
        public static void AssignPracticeMaterial(ControllerTutorialProfile profile, string materialPath)
        {
            if (profile == null) return;

            var so = new SerializedObject(profile);
            SerializedProperty property = so.FindProperty("_practiceMaterial");
            if (property == null || property.objectReferenceValue != null) return;

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                Material source = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null
                    ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultMaterial
                    : null;

                Shader fallback = Shader.Find("Standard");
                if (source == null && fallback == null)
                {
                    Debug.LogWarning("[ControllerTutorial] Could not make a practice material: " +
                                     "the render pipeline has no default material and there is " +
                                     "no Standard shader. Assign one on the profile by hand.", profile);
                    return;
                }

                material = source != null ? new Material(source) : new Material(fallback);
                EnsureFolder(Path.GetDirectoryName(materialPath)?.Replace('\\', '/'));
                AssetDatabase.CreateAsset(material, materialPath);
            }

            property.objectReferenceValue = material;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Load an asset, or create it (and its folders) if it is not there.</summary>
        public static T EnsureAsset<T>(string path, out bool created) where T : ScriptableObject
        {
            created = false;

            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;

            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));

            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            created = true;
            return asset;
        }

        private static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private static bool IsCompiled(string assemblyName)
        {
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (assembly.GetName().Name == assemblyName) return true;

            return false;
        }
    }
}
