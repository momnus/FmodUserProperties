// DemoEditorShots.cs - the editor side of the demo: a scene with occlusion probes to look at in Edit Mode
// and screenshots of the editor windows for the article.
//
// Menu: Silent Corner -> User Properties Demo -> Build Gizmo Scene
//   three emitters (Generator, Drip, Wind) with OcclusionProbe; select them and the Scene view draws
//   the ray disc and the numbers read from the bank, without entering Play Mode.
//
// Screenshots (the editor must run with its window, not in -batchmode):
//   Unity.exe -projectPath ... -executeMethod SilentCorner.FmodUserProps.DemoEditor.DemoEditorShots.Shots -shotDir <folder>
using System;
using System.IO;
using System.Reflection;
using FMODUnity;
using SilentCorner.FmodUserProps.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SilentCorner.FmodUserProps.DemoEditor
{
    public static class DemoEditorShots
    {
        private const string ScenePath = "Assets/UserPropsDemo/Demo/GizmoDemo.unity";

        [MenuItem("Silent Corner/User Properties Demo/Build Gizmo Scene")]
        public static void BuildGizmoScene()
        {
            EventManager.RefreshBanks();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightGo = new GameObject("Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            lightGo.transform.position = new Vector3(-12f, 8f, 12f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            Paint(floor, new Color(0.22f, 0.25f, 0.3f));

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall";
            wall.transform.position = new Vector3(-3.5f, 0.75f, 0f);
            wall.transform.localScale = new Vector3(0.4f, 1.5f, 9f);
            Paint(wall, new Color(0.5f, 0.55f, 0.62f));

            GameObject listener = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            listener.name = "Listener";
            listener.transform.position = new Vector3(-7f, 0.5f, 0f);
            listener.transform.localScale = Vector3.one * 0.8f;
            Paint(listener, new Color(0.35f, 0.75f, 1f));

            var probes = new[]
            {
                MakeProbe("event:/Ambience/Generator", new Vector3(2f, 0f, 5.5f), listener.transform),
                MakeProbe("event:/Ambience/Drip", new Vector3(2f, 0f, 0f), listener.transform),
                MakeProbe("event:/Ambience/Wind", new Vector3(2f, 0f, -5.5f), listener.transform),
            };

            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.objects = probes;
        }

        private static void Paint(GameObject go, Color color)
        {
            var material = new Material(Shader.Find("Unlit/Color")) { color = color };
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static GameObject MakeProbe(string path, Vector3 position, Transform listener)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = path.Substring(path.LastIndexOf('/') + 1);
            go.transform.position = position;
            go.transform.localScale = new Vector3(0.4f, 0.2f, 0.4f);
            Paint(go, new Color(1f, 0.72f, 0.2f));
            var probe = go.AddComponent<OcclusionProbe>();
            EditorEventRef editorRef = EventManager.EventFromPath(path);
            probe.eventRef = new EventReference { Guid = editorRef.Guid, Path = path };
            probe.listener = listener;
            return go;
        }

        // ---------- screenshots ----------

        private static string shotDir;
        private static int ticks;
        private static SceneView sceneView;
        private static FmodUserPropsBrowser browser;

        public static void Shots()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-shotDir");
            shotDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Directory.GetParent(Application.dataPath).FullName;
            Directory.CreateDirectory(shotDir);

            BuildGizmoScene();

            // A separate floating Scene view of a fixed size: the docked one takes whatever the layout gives it.
            sceneView = ScriptableObject.CreateInstance<SceneView>();
            sceneView.ShowUtility();
            sceneView.position = new Rect(60, 60, 1280, 760);
            sceneView.drawGizmos = true;
            sceneView.sceneLighting = false;
            sceneView.in2DMode = false;
            sceneView.showGrid = false;
            Tools.hidden = true;   // no move handles over the gizmos
            sceneView.LookAt(new Vector3(-1.5f, 0.8f, 0f), Quaternion.Euler(30f, -90f, 0f), 7.5f, false, true);

            browser = ScriptableObject.CreateInstance<FmodUserPropsBrowser>();
            browser.titleContent = new GUIContent("User Properties");
            browser.ShowUtility();
            browser.position = new Rect(1380, 20, 620, 1040);

            ticks = 0;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            ticks++;
            if (ticks % 20 == 0)
            {
                sceneView.Repaint();
                browser.Repaint();
            }
            if (ticks < 240)
            {
                return;
            }
            EditorApplication.update -= Tick;
            try
            {
                Save(sceneView, "editor-gizmo.png");
                Save(browser, "editor-browser.png");
                Debug.Log("[Shots] saved to " + shotDir);
            }
            catch (Exception e)
            {
                Debug.LogError("[Shots] failed: " + e);
            }
            browser.Close();
            sceneView.Close();
            Tools.hidden = false;
            EditorApplication.Exit(0);
        }

        // Reads the window's own picture, so other windows on top of the editor do not get into the shot.
        private static void Save(EditorWindow window, string file)
        {
            float scale = EditorGUIUtility.pixelsPerPoint;
            int width = Mathf.RoundToInt(window.position.width * scale);
            int height = Mathf.RoundToInt(window.position.height * scale);
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);

            object host = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
            MethodInfo grab = host.GetType().GetMethod("GrabPixels", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            string how;
            if (grab != null)
            {
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                grab.Invoke(host, new object[] { rt, new Rect(0, 0, width, height) });
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = previous;
                texture.Apply();
                // GrabPixels returns the picture upside down.
                Color[] pixels = texture.GetPixels();
                var flipped = new Color[pixels.Length];
                for (int y = 0; y < height; y++)
                {
                    Array.Copy(pixels, y * width, flipped, (height - 1 - y) * width, width);
                }
                texture.SetPixels(flipped);
                how = "GrabPixels";
            }
            else
            {
                Vector2 corner = window.position.position * scale;
                texture.SetPixels(UnityEditorInternal.InternalEditorUtility.ReadScreenPixel(corner, width, height));
                how = "ReadScreenPixel";
            }
            texture.Apply();
            File.WriteAllBytes(Path.Combine(shotDir, file), texture.EncodeToPNG());
            Debug.Log("[Shots] " + file + " " + width + "x" + height + " via " + how);
        }
    }
}
