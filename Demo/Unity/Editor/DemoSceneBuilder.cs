// DemoSceneBuilder.cs - builds the demo scene and starts capture from the command line.
using System.Linq;
using FMODUnity;
using SilentCorner.FmodUserProps.Demo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SilentCorner.FmodUserProps.DemoEditor
{
    public static class DemoSceneBuilder
    {
        private const string ScenePath = "Assets/UserPropsDemo/Demo/UserPropsDemo.unity";
        private const string HandlerPath = "Assets/UserPropsDemo/Demo/DemoAudioCapture.asset";

        [MenuItem("Silent Corner/User Properties Demo/Build Scene")]
        public static void Build()
        {
            EventManager.RefreshBanks();

            var handler = AssetDatabase.LoadAssetAtPath<DemoAudioCapture>(HandlerPath);
            if (handler == null)
            {
                handler = ScriptableObject.CreateInstance<DemoAudioCapture>();
                AssetDatabase.CreateAsset(handler, HandlerPath);
            }

            // FMOD initialization hook: only needed to capture the demo to WAV.
            foreach (Platform platform in new[] { Settings.Instance.PlayInEditorPlatform, Settings.Instance.DefaultPlatform })
            {
                var so = new SerializedObject(platform);
                so.FindProperty("Properties.CallbackHandler.Value").objectReferenceValue = handler;
                so.FindProperty("Properties.CallbackHandler.HasValue").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(platform);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("DemoDirector").AddComponent<DemoDirector>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();

            Debug.Log("[Demo] scene built. Banks: " + string.Join(", ", EventManager.Banks.Select(b => b.Name).ToArray())
                + " | events: " + EventManager.Events.Count);
        }

        public static void BuildAndQuit()
        {
            Build();
            EditorApplication.Exit(0);
        }

        // Edit Mode read check: OcclusionProbe takes its settings from the bank without entering Play Mode.
        public static void EditModeCheck()
        {
            EventManager.RefreshBanks();
            foreach (string path in new[] { "event:/Ambience/Generator", "event:/Ambience/Drip", "event:/Ambience/Wind" })
            {
                var go = new GameObject("Emitter");
                var probe = go.AddComponent<OcclusionProbe>();
                EditorEventRef editorRef = EventManager.EventFromPath(path);
                probe.eventRef = new EventReference { Guid = editorRef.Guid, Path = path };
                probe.ReadSettings();
                Debug.Log("[EditMode] isPlaying=" + Application.isPlaying + "  " + path
                    + "  use_occlusion=" + probe.UseOcclusion + "  rays=" + probe.Rays + "  radius=" + probe.Radius
                    + "  height=" + probe.Height + "  lerp=" + probe.LerpSpeed);
                Object.DestroyImmediate(go);
            }
            EditorApplication.Exit(0);
        }

        // Unity.exe -batchmode -projectPath ... -executeMethod ...DemoSceneBuilder.Capture -demoCapture <folder>
        public static void Capture()
        {
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }
    }

    // Survives the domain reload on entering Play Mode: once capture
    // has finished and the editor is back in Edit Mode, close it.
    [InitializeOnLoad]
    public static class DemoCaptureExit
    {
        static DemoCaptureExit()
        {
            if (DemoAudioCapture.CaptureDir == null)
            {
                return;
            }
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    EditorApplication.Exit(0);
                }
            };
        }
    }
}
