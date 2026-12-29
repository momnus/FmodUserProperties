// DemoDirector.cs - demo scene for the article on FMOD User Properties.
// Everything shown on screen is read from the banks through FmodUserProps:
// track info, the unit voice-over catalog, occlusion settings.
//
// The default language is English, Russian is enabled with -demoLang ru or the Russian checkbox.
// The scene shows one scenario at a time: Tab switches music -> voice -> occlusion -> all together
// (or set Part in the inspector, or pass -demoPart music|voice|occlusion|all|overlay).
// Keys: 1 / 2 - music, Q / W - knight, E / R - archer, T - herald, space - wall, G / H - generator / drip on and off.
// When launched with -demoCapture <folder> the scene plays the script of the chosen part on its own and writes frames.

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FMODUnity;
using UnityEngine;
using UnityEngine.UI;

namespace SilentCorner.FmodUserProps.Demo
{
    public enum DemoPart { All, Music, Voice, Occlusion, Overlay }

    public sealed class DemoDirector : MonoBehaviour
    {
        // Which scenario is on screen. One at a time reads better than everything together.
        public DemoPart part = DemoPart.Music;
        private static bool partOverridden;
        private static DemoPart partOverride;

        // Overlay: the combined view plus the debug overlay strip with the playing events and their properties.
        private bool ShowOverlay { get { return part == DemoPart.Overlay; } }
        private bool Combined { get { return part == DemoPart.All || ShowOverlay; } }
        private bool ShowMusic { get { return Combined || part == DemoPart.Music; } }
        private bool ShowVoice { get { return Combined || part == DemoPart.Voice; } }
        private bool ShowOcclusion { get { return Combined || part == DemoPart.Occlusion; } }
        private bool Single { get { return !Combined; } }

        private const int Width = 1280;
        private const int Height = 720;
        // "Game database": all it knows about a unit is its ID and name.
        private static readonly Dictionary<int, string> UnitNamesRu = new Dictionary<int, string>
        {
            { 101, "Рыцарь" }, { 102, "Лучник" }, { 900, "Глашатай" },
        };

        private static readonly Dictionary<int, string> UnitNamesEn = new Dictionary<int, string>
        {
            { 101, "Knight" }, { 102, "Archer" }, { 900, "Herald" },
        };

        // The demo defaults to English. Russian: -demoLang ru on the command line
        // or the Russian checkbox in the inspector (plus the Russian voice bank, see README).
        public bool russian;
        private static bool En = true;

        private static string L(string ru, string en)
        {
            return En ? en : ru;
        }

        private static Dictionary<int, string> UnitNames
        {
            get { return En ? UnitNamesEn : UnitNamesRu; }
        }

        private static Dictionary<string, string> Subtitles
        {
            get { return En ? SubtitlesEn : SubtitlesRu; }
        }

        private static readonly Dictionary<string, string> SubtitlesEn = new Dictionary<string, string>
        {
            { "knight_select_01", "At your command, my lord." }, { "knight_select_02", "Ready for battle." },
            { "knight_move_01", "Moving out." }, { "knight_move_02", "It will be done." },
            { "knight_attack_01", "For the king!" },
            { "archer_select_01", "Archer in position." }, { "archer_select_02", "Bow is drawn." },
            { "archer_move_01", "Changing position." }, { "archer_attack_01", "Target in sight." },
            { "herald_alert_01", "Our base is under attack!" }, { "herald_win_01", "Victory is ours!" },
        };

        // The "game" localization table: the line key matches the audio table key.
        private static readonly Dictionary<string, string> SubtitlesRu = new Dictionary<string, string>
        {
            { "knight_select_01", "Слушаю, милорд." }, { "knight_select_02", "К бою готов." },
            { "knight_move_01", "Выдвигаюсь." }, { "knight_move_02", "Будет исполнено." },
            { "knight_attack_01", "За короля!" },
            { "archer_select_01", "Лучник на месте." }, { "archer_select_02", "Тетива натянута." },
            { "archer_move_01", "Меняю позицию." }, { "archer_attack_01", "Цель вижу." },
            { "herald_alert_01", "Нашу базу атакуют!" }, { "herald_win_01", "Победа за нами!" },
        };

        private static readonly Color Panel = new Color(0.07f, 0.09f, 0.12f, 0.92f);
        private static readonly Color Accent = new Color(1.0f, 0.72f, 0.2f);
        private static readonly Color Dim = new Color(0.62f, 0.68f, 0.76f);

        private Camera cam;
        private Font font;
        private MusicTrackInfo music;
        private UnitVoice voice;
        private OcclusionProbe generator, drip;

        private Text musicText, voiceText, impactText, rawText, subtitleText, hintText, bigBeatText, overlayText;
        private Image subtitleBox;
        private readonly List<Image> beatDots = new List<Image>();
        private readonly List<Image> bigBeatDots = new List<Image>();
        private float musicStartTime = -1f;
        private int speakingUnit;

        // Occlusion meter of one source: a bar with the current value and its history over the last seconds.
        private sealed class Meter
        {
            public Text Label;
            public RectTransform Fill;
            public Image FillImage;
            public RectTransform[] Columns;
            public Image[] ColumnImages;
            public readonly float[] History = new float[HistoryLength];
            public float Top;
        }

        private const int HistoryLength = 85;
        private const float MeterWidth = 340f;
        private const float HistoryHeight = 46f;
        private Meter generatorMeter, dripMeter;
        private float lastHistorySample;

        private Transform listenerPoint, wall, knight, archer;
        private readonly List<LineRenderer> rayLines = new List<LineRenderer>();
        private float wallStart = -100f;

        private readonly List<string> voiceLog = new List<string>();
        private bool ready;

        // capture
        private string captureDir;
        private RenderTexture rt;
        private Texture2D readback;
        private StreamWriter frameLog;
        private int frameIndex;
        private double lastCaptureAudioTime = -1;
        private float scriptTime, scriptStart = -1f;
        private int scriptStep;
        private List<KeyValuePair<float, System.Action>> script;
        private float[] wallKeys;

        private void Awake()
        {
            captureDir = DemoAudioCapture.CaptureDir;
            string[] args = System.Environment.GetCommandLineArgs();
            int langArg = System.Array.IndexOf(args, "-demoLang");
            bool ru = russian || langArg >= 0 && langArg + 1 < args.Length && args[langArg + 1] == "ru";
            En = !ru;
            int partArg = System.Array.IndexOf(args, "-demoPart");
            if (partOverridden)
            {
                part = partOverride;
            }
            else if (partArg >= 0 && partArg + 1 < args.Length)
            {
                part = (DemoPart)System.Enum.Parse(typeof(DemoPart), args[partArg + 1], true);
            }
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildWorld();
            BuildUi();

            music = gameObject.AddComponent<MusicTrackInfo>();
            voice = gameObject.AddComponent<UnitVoice>();
            voice.LineStarted += OnLineStarted;
            voice.LineEnded += OnLineEnded;

            if (captureDir != null)
            {
                Directory.CreateDirectory(captureDir);
                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                readback = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                cam.targetTexture = rt;
                frameLog = new StreamWriter(Path.Combine(captureDir, "frames.txt"), false, new UTF8Encoding(false));
                Application.runInBackground = true;
                Application.targetFrameRate = 30;
            }
        }

        private void OnDestroy()
        {
            if (frameLog != null)
            {
                frameLog.Dispose();
            }
        }

        private void Update()
        {
            if (!ready)
            {
                if (!RuntimeManager.HaveAllBanksLoaded)
                {
                    return;
                }
                ready = true;
                if (ShowMusic)
                {
                    musicText.text = L("банки загружены, музыка не запущена", "banks loaded, music not started");
                    ShowRaw("event:/Music/NightRun");
                }
                if (ShowVoice)
                {
                    voice.BuildCatalog();
                    ShowCatalog();
                    ShowRaw("event:/VO/Unit_Knight");
                }
                if (ShowOcclusion)
                {
                    // In the occlusion clip the sources play one at a time, the script starts them.
                    bool play = !(captureDir != null && (Single || ShowOverlay));
                    generator = MakeEmitter("event:/Ambience/Generator", new Vector3(11f, 0f, 3.5f), play);
                    drip = MakeEmitter("event:/Ambience/Drip", new Vector3(11f, 0f, -4.5f), play);
                    ShowRaw("event:/Ambience/Generator");
                }
            }

            if (captureDir != null)
            {
                RunScript();
            }
            else
            {
                HandleKeys();
            }

            UpdateBeatDots();
            UpdateWorld();
            UpdateOverlay();
        }

        // The strip shows what FmodUserPropsDebugOverlay shows on F9: the events playing right now and their User Properties.
        private void UpdateOverlay()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (overlayText == null || !ready)
            {
                return;
            }
            List<string> lines = FmodUserPropsDebugOverlay.CollectPlaying();
            lines.Sort(System.StringComparer.Ordinal);
            var sb = new StringBuilder();
            sb.Append("<color=#9EADC2>FmodUserPropsDebugOverlay (F9)   ")
                .Append(L("играющие ивенты и их User Properties", "playing events and their User Properties"))
                .Append(":  ").Append(lines.Count).Append("</color>\n");
            foreach (string line in lines)
            {
                int cut = line.IndexOf("  x", System.StringComparison.Ordinal);
                sb.Append("<color=#FFB833>").Append(cut < 0 ? line : line.Substring(0, cut).PadRight(26)).Append("</color>")
                    .Append(cut < 0 ? string.Empty : line.Substring(cut)).Append('\n');
            }
            overlayText.text = sb.ToString();
#endif
        }

        private void LateUpdate()
        {
            if (captureDir == null || !ready)
            {
                return;
            }

            double audioTime = AudioClockSeconds();
            if (audioTime - lastCaptureAudioTime < 1.0 / 30.0 - 0.002)
            {
                return;
            }
            lastCaptureAudioTime = audioTime;

            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = previous;
            string file = string.Format(CultureInfo.InvariantCulture, "f_{0:00000}.jpg", frameIndex++);
            File.WriteAllBytes(Path.Combine(captureDir, file), readback.EncodeToJPG(92));
            frameLog.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} {1:0.00000}", file, audioTime));
        }

        // During capture everything in the scene runs on the FMOD audio clock, so the picture
        // stays in sync with the sound even if the editor renders frames slowly.
        private float Now
        {
            get { return captureDir != null && ready ? (float)AudioClockSeconds() : Time.unscaledTime; }
        }

        // Time on the FMOD audio clock: frames are later assembled into a video by these timestamps,
        // so the picture and the WAV match to within one mixer block.
        private static double AudioClockSeconds()
        {
            FMOD.ChannelGroup master;
            RuntimeManager.CoreSystem.getMasterChannelGroup(out master);
            ulong clock, parent;
            master.getDSPClock(out clock, out parent);
            int rate; FMOD.SPEAKERMODE mode; int raw;
            RuntimeManager.CoreSystem.getSoftwareFormat(out rate, out mode, out raw);
            return clock / (double)rate;
        }

        // ---------- capture script ----------

        private void RunScript()
        {
            if (scriptStart < 0f)
            {
                // Wait for the editor to settle: the first frames after entering Play Mode stutter.
                if (frameIndex < 12)
                {
                    return;
                }
                scriptStart = Now;
                File.WriteAllText(Path.Combine(captureDir, "start.txt"), scriptStart.ToString("0.00000", CultureInfo.InvariantCulture));
                BuildScript();
            }
            scriptTime = Now - scriptStart;
            while (scriptStep < script.Count && scriptTime >= script[scriptStep].Key)
            {
                script[scriptStep++].Value();
            }
        }

        private void At(float time, System.Action action)
        {
            script.Add(new KeyValuePair<float, System.Action>(time, action));
        }

        private void BuildScript()
        {
            script = new List<KeyValuePair<float, System.Action>>();
            float end;
            switch (part)
            {
                case DemoPart.Music:
                    At(1.0f, () =>
                    {
                        PlayMusic("event:/Music/NightRun");
                        Caption(L("Метроном считается из bpm и beats_per_bar,\nпрочитанных из банка", "The metronome is computed from bpm and beats_per_bar\nread from the bank"));
                    });
                    At(9.5f, () =>
                    {
                        PlayMusic("event:/Music/SlowDawn");
                        Caption(L("Другой трек: код тот же,\nчисла пришли из его свойств", "Another track: the code is the same,\nthe numbers come from its own properties"));
                    });
                    At(18.0f, StopMusic);
                    end = 18.6f;
                    break;

                case DemoPart.Voice:
                    At(1.0f, () => Say(101, "select"));
                    At(3.5f, () => Say(102, "select"));
                    At(6.0f, () => Say(101, "move"));
                    At(6.35f, () => Say(102, "attack"));   // the knight is still speaking - the archer's line is dropped
                    At(6.65f, () => { Say(900, "alert"); LogOverlay(); });   // the herald interrupts the knight mid-line
                    At(10.4f, () => Say(900, "win"));
                    end = 13.2f;
                    break;

                case DemoPart.Occlusion:
                    // The wall crosses each source at the same slow speed, one source at a time.
                    // time, z of the wall centre
                    wallKeys = new[]
                    {
                        0f, 18f, 2.0f, 18f, 3.0f, 5.9f, 7.8f, 3.5f, 9.3f, 3.5f, 12.3f, 5.9f, 13.0f, 18f,
                        13.5f, 18f, 13.6f, -18f, 14.8f, -6.4f, 17.8f, -4.9f, 19.3f, -4.9f, 21.2f, -6.4f, 22.0f, -18f,
                    };
                    At(0.6f, () =>
                    {
                        generator.Play();
                        ShowRaw("event:/Ambience/Generator");
                        Caption(L("Генератор: occ_rays = 9, occ_radius = 1.5 м\nШирокий источник - стена закрывает его луч за лучом", "Generator: occ_rays = 9, occ_radius = 1.5 m\nA wide source - the wall covers it ray by ray"));
                    });
                    At(13.2f, () => generator.Stop());
                    At(13.6f, () =>
                    {
                        drip.Play();
                        ShowRaw("event:/Ambience/Drip");
                        Caption(L("Капли: occ_rays = 2, occ_radius = 0.3 м\nТочечный источник - та же стена глушит его почти сразу", "Drip: occ_rays = 2, occ_radius = 0.3 m\nA point source - the same wall mutes it almost at once"));
                    });
                    At(22.6f, () => drip.Stop());
                    end = 23.2f;
                    break;

                case DemoPart.Overlay:
                    // Events start and stop one by one, the overlay strip follows them.
                    At(1.0f, () => PlayMusic("event:/Music/NightRun"));
                    At(3.0f, () => generator.Play());
                    At(5.0f, () => drip.Play());
                    At(7.0f, () => Say(101, "select"));
                    At(9.5f, () => Say(102, "select"));
                    At(11.5f, () => Say(101, "move"));
                    At(12.15f, () => Say(900, "alert"));   // for a moment both the knight and the herald are listed
                    At(15.0f, StopMusic);
                    At(16.5f, () => drip.Stop());
                    At(18.0f, () => generator.Stop());
                    end = 19.5f;
                    break;

                default:
                    At(1.0f, () => PlayMusic("event:/Music/NightRun"));
                    At(3.0f, () => Say(101, "select"));
                    At(6.0f, () => Say(102, "select"));
                    At(8.6f, () => Say(101, "move"));
                    At(8.95f, () => Say(102, "attack"));
                    At(9.25f, () => { Say(900, "alert"); LogOverlay(); });
                    At(12.0f, StopMusic);
                    At(13.0f, () => wallStart = Now);
                    At(21.0f, () => Say(900, "win"));
                    end = 24.5f;
                    break;
            }

            At(end, () =>
            {
                frameLog.Flush();
                Debug.Log("[Demo] capture finished, part: " + part + ", frames: " + frameIndex);
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
            });
        }

        private static void LogOverlay()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            foreach (string line in FmodUserPropsDebugOverlay.CollectPlaying())
            {
                Debug.Log("[Overlay] " + line);
            }
#endif
        }

        private void StopMusic()
        {
            music.Stop();
            musicText.text = L("музыка остановлена", "music stopped");
            RebuildBeatDots(0);
            Caption(null);
        }

        // A two-line explanation at the bottom of the screen (the subtitle box is reused).
        private void Caption(string text)
        {
            if (!Single)
            {
                return;
            }
            subtitleBox.enabled = !string.IsNullOrEmpty(text);
            subtitleText.text = string.IsNullOrEmpty(text) ? string.Empty : "<size=20>" + text + "</size>";
        }

        private void HandleKeys()
        {
            if (FmodUserPropsKeys.Down(KeyCode.Tab))
            {
                // Next scenario: the scene is simply reloaded with another part.
                partOverride = part == DemoPart.Music ? DemoPart.Voice
                    : part == DemoPart.Voice ? DemoPart.Occlusion
                    : part == DemoPart.Occlusion ? DemoPart.All
                    : part == DemoPart.All ? DemoPart.Overlay : DemoPart.Music;
                partOverridden = true;
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
                return;
            }
            if (ShowMusic)
            {
                if (FmodUserPropsKeys.Down(KeyCode.Alpha1)) PlayMusic("event:/Music/NightRun");
                if (FmodUserPropsKeys.Down(KeyCode.Alpha2)) PlayMusic("event:/Music/SlowDawn");
            }
            if (ShowVoice)
            {
                if (FmodUserPropsKeys.Down(KeyCode.Q)) Say(101, "select");
                if (FmodUserPropsKeys.Down(KeyCode.W)) Say(101, "move");
                if (FmodUserPropsKeys.Down(KeyCode.E)) Say(102, "select");
                if (FmodUserPropsKeys.Down(KeyCode.R)) Say(102, "attack");
                if (FmodUserPropsKeys.Down(KeyCode.T)) Say(900, "alert");
            }
            if (ShowOcclusion)
            {
                if (FmodUserPropsKeys.Down(KeyCode.Space)) wallStart = Now;
                if (FmodUserPropsKeys.Down(KeyCode.G)) Toggle(generator, "event:/Ambience/Generator");
                if (FmodUserPropsKeys.Down(KeyCode.H)) Toggle(drip, "event:/Ambience/Drip");
            }
        }

        private void Toggle(OcclusionProbe probe, string path)
        {
            if (probe.IsPlaying)
            {
                probe.Stop();
            }
            else
            {
                probe.Play();
                ShowRaw(path);
            }
        }

        // ---------- the three scenarios from the article ----------

        private void PlayMusic(string path)
        {
            music.Play(RuntimeManager.PathToEventReference(path));
            musicStartTime = Now;

            musicText.text = string.Format(CultureInfo.InvariantCulture,
                L("<size=26><b>{0}</b></size>\n{1}\n\n<color=#FFB833>{2:0}</color> BPM     размер <color=#FFB833>{3}/4</color>     тональность <color=#FFB833>{4}</color>\nдоля {5:0.000} c     такт {6:0.000} c", "<size=26><b>{0}</b></size>\n{1}\n\n<color=#FFB833>{2:0}</color> BPM     time <color=#FFB833>{3}/4</color>     key <color=#FFB833>{4}</color>\nbeat {5:0.000} s     bar {6:0.000} s"),
                music.Title, music.Artist, music.Bpm, music.BeatsPerBar, music.Key, music.BeatSeconds, music.BarSeconds);
            RebuildBeatDots(music.BeatsPerBar);
            ShowRaw(path);
        }

        private void Say(int unitId, string action)
        {
            Vector3 position = unitId == 101 ? knight.position : unitId == 102 ? archer.position : listenerPoint.position;
            string key = voice.Say(unitId, action, position);

            UnitVoice.Entry entry;
            voice.Catalog.TryGetValue(unitId, out entry);
            voiceLog.Add(string.Format(CultureInfo.InvariantCulture, "Say({0}, {1})  ->  {2}",
                unitId, action,
                key != null ? "<color=#7CFC9A>" + key + "</color>"
                            : "<color=#FF7A6B>" + L("отброшена: говорит другой ", "dropped: another ") + (entry != null ? entry.Group : "?") + L("", " is speaking") + "</color>"));
            if (voiceLog.Count > 4)
            {
                voiceLog.RemoveAt(0);
            }
            ShowCatalog();
            if (entry != null)
            {
                ShowRaw(entry.EventPath);
            }
        }

        // The catalog is built from the banks: the game knows only the ID, everything else comes from User Properties.
        private void ShowCatalog()
        {
            var sb = new StringBuilder();
            foreach (KeyValuePair<int, UnitVoice.Entry> pair in voice.Catalog)
            {
                // The game gets the line count from the audio table, it is not in User Properties.
                string lines = string.Empty;
                foreach (string action in new[] { "select", "move", "attack", "alert", "win" })
                {
                    int n = voice.LineCount(pair.Key, action);
                    if (n > 0)
                    {
                        lines += action + " " + n + "  ";
                    }
                }
                string name;
                UnitNames.TryGetValue(pair.Key, out name);
                sb.AppendFormat("<color=#FFB833>{0}</color> {1}  <color=#9EADC2>{2}, {3}:</color> {4}\n", pair.Key, name, pair.Value.Group, pair.Value.Prefix, lines);
            }
            sb.Append("\n").Append(string.Join("\n", voiceLog.ToArray()));
            voiceText.text = sb.ToString();
        }

        private void OnLineStarted(int unitId, string key)
        {
            string text, name;
            if (!Subtitles.TryGetValue(key, out text))
            {
                text = L("[нет строки для ключа ", "[no line for key ") + key + "]";
            }
            UnitNames.TryGetValue(unitId, out name);
            speakingUnit = unitId;
            if (ShowOverlay)
            {
                return;   // the overlay strip takes the place of the subtitles
            }
            subtitleText.text = "<color=#FFB833>" + name + ":</color>  " + text + "\n<size=14><color=#9EADC2>audio table key = " + key + "</color></size>";
            subtitleBox.enabled = true;
        }

        private void OnLineEnded()
        {
            speakingUnit = 0;
            subtitleText.text = string.Empty;
            subtitleBox.enabled = false;
        }

        private OcclusionProbe MakeEmitter(string path, Vector3 position, bool play)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = path;
            Destroy(go.GetComponent<Collider>());
            go.transform.position = position;
            go.transform.localScale = new Vector3(0.8f, 0.3f, 0.8f);
            go.GetComponent<Renderer>().material = new Material(Shader.Find("Unlit/Color")) { color = Accent };
            var probe = go.AddComponent<OcclusionProbe>();
            probe.eventRef = RuntimeManager.PathToEventReference(path);
            probe.listener = listenerPoint;
            probe.playOnStart = play;
            return probe;
        }

        private static string ProbeLine(string name, OcclusionProbe p)
        {
            if (!p.IsPlaying)
            {
                return string.Format(CultureInfo.InvariantCulture,
                    L("<color=#6F7B8C>{0}  лучей {1}  радиус {2:0.0} м  сглаж. {3:0}\n   сейчас не звучит</color>", "<color=#6F7B8C>{0}  rays {1}  radius {2:0.0} m  lerp {3:0}\n   not playing now</color>"),
                    name, p.Rays, p.Radius, p.LerpSpeed);
            }
            return string.Format(CultureInfo.InvariantCulture,
                L("{0}  лучей <color=#FFB833>{1}</color>  радиус <color=#FFB833>{2:0.0} м</color>  сглаж. <color=#FFB833>{3:0}</color>\n   перекрыто {4}/{1}  ->  Occlusion <color=#FFB833>{5:0.00}</color>", "{0}  rays <color=#FFB833>{1}</color>  radius <color=#FFB833>{2:0.0} m</color>  lerp <color=#FFB833>{3:0}</color>\n   blocked {4}/{1}  ->  Occlusion <color=#FFB833>{5:0.00}</color>"),
                name, p.Rays, p.Radius, p.LerpSpeed, p.Blocked, p.Value);
        }

        private void ShowRaw(string path)
        {
            var sb = new StringBuilder();
            sb.Append("<b>").Append(path).Append("</b>   <color=#9EADC2>").Append(L("прочитано из банка", "read from the bank")).Append("</color>\n");
            foreach (KeyValuePair<string, UserProp> pair in FmodUserProps.GetAll(RuntimeManager.PathToEventReference(path)))
            {
                sb.AppendFormat("{0,-14} <color=#9EADC2>{1,-6}</color> {2}\n", pair.Key, pair.Value.IsNumber ? "FLOAT" : "STRING", pair.Value.Text);
            }
            rawText.text = sb.ToString();
        }

        // ---------- world ----------

        private void BuildWorld()
        {
            cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.transform.position = new Vector3(-1.76f, 26f, -1.44f);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.orthographic = true;
            cam.orthographicSize = 13f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.035f, 0.045f, 0.06f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(floor.GetComponent<Collider>());
            floor.transform.localScale = new Vector3(8f, 1f, 8f);
            floor.GetComponent<Renderer>().material = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.085f, 0.10f, 0.13f) };

            listenerPoint = MakeMarker("Listener", new Vector3(0f, 0.5f, -0.5f), new Color(0.35f, 0.75f, 1f), PrimitiveType.Sphere, 0.9f);
            listenerPoint.gameObject.AddComponent<StudioListener>();
            // Only the objects of the chosen scenario are placed in the scene.
            listenerPoint.GetComponent<Renderer>().enabled = ShowVoice || ShowOcclusion;
            if (ShowVoice)
            {
                knight = MakeMarker("Knight", new Vector3(3.5f, 0.5f, 6.5f), new Color(0.75f, 0.8f, 0.9f), PrimitiveType.Capsule, 0.8f);
                archer = MakeMarker("Archer", new Vector3(3.5f, 0.5f, -7.5f), new Color(0.55f, 0.85f, 0.55f), PrimitiveType.Capsule, 0.8f);
            }
            if (!ShowOcclusion)
            {
                return;
            }

            GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = "Wall";
            w.transform.localScale = new Vector3(0.6f, 4f, 6f);
            w.GetComponent<Renderer>().material = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.45f, 0.5f, 0.58f) };
            wall = w.transform;
            wall.position = new Vector3(6f, 1f, -18f);
        }

        private static Transform MakeMarker(string name, Vector3 position, Color color, PrimitiveType type, float scale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.position = position;
            go.transform.localScale = Vector3.one * scale;
            go.GetComponent<Renderer>().material = new Material(Shader.Find("Unlit/Color")) { color = color };
            return go.transform;
        }

        private void UpdateWorld()
        {
            // The unit that is speaking pulses.
            if (knight != null)
            {
                float pulse = 0.8f * (1.3f + 0.2f * Mathf.Sin(Now * 14f));
                knight.localScale = Vector3.one * (speakingUnit == 101 ? pulse : 0.8f);
                archer.localScale = Vector3.one * (speakingUnit == 102 ? pulse : 0.8f);
            }

            if (wall == null)
            {
                return;
            }

            wall.position = new Vector3(6f, 1f, WallZ());
            Physics.SyncTransforms();

            if (generator == null)
            {
                return;
            }

            int index = 0;
            foreach (OcclusionProbe probe in new[] { generator, drip })
            {
                probe.GetComponent<Renderer>().material.color = probe.IsPlaying ? Accent : new Color(0.3f, 0.33f, 0.38f);
                for (int i = 0; probe.IsPlaying && i < probe.Origins.Length; i++)
                {
                    if (index >= rayLines.Count)
                    {
                        var line = new GameObject("Ray").AddComponent<LineRenderer>();
                        line.useWorldSpace = true;
                        line.positionCount = 2;
                        line.widthMultiplier = 0.07f;
                        line.material = new Material(Shader.Find("Sprites/Default"));
                        rayLines.Add(line);
                    }
                    LineRenderer r = rayLines[index++];
                    r.enabled = true;
                    r.SetPosition(0, probe.Origins[i] + Vector3.up * 3f);
                    r.SetPosition(1, listenerPoint.position + Vector3.up * 3f);
                    Color c = probe.Hits[i] ? new Color(1f, 0.35f, 0.3f, 0.9f) : new Color(0.49f, 0.99f, 0.6f, 0.55f);
                    r.startColor = r.endColor = c;
                }
            }
            for (; index < rayLines.Count; index++)
            {
                rayLines[index].enabled = false;
            }

            string generatorLine = ProbeLine(L("Генератор", "Generator"), generator);
            string dripLine = ProbeLine(L("Капли", "Drip"), drip);
            if (generatorMeter == null)
            {
                impactText.text = generatorLine + "\n" + dripLine;
                return;
            }

            bool sample = Now - lastHistorySample >= 0.1f;
            if (sample)
            {
                lastHistorySample = Now;
            }
            UpdateMeter(generatorMeter, generator, generatorLine, sample);
            UpdateMeter(dripMeter, drip, dripLine, sample);
        }

        // Where the wall is: the capture script of the occlusion clip moves it by keyframes,
        // otherwise it travels between the listener and the sources over 7 seconds after the space key.
        private float WallZ()
        {
            if (wallKeys == null)
            {
                float t = wallStart < 0f ? 0f : Mathf.Clamp01((Now - wallStart) / 7f);
                return Mathf.Lerp(-18f, 17f, t);
            }
            for (int i = 2; i < wallKeys.Length; i += 2)
            {
                if (scriptTime <= wallKeys[i])
                {
                    return Mathf.Lerp(wallKeys[i - 1], wallKeys[i + 1], Mathf.InverseLerp(wallKeys[i - 2], wallKeys[i], scriptTime));
                }
            }
            return wallKeys[wallKeys.Length - 1];
        }

        private static Color MeterColor(float value)
        {
            return Color.Lerp(new Color(0.49f, 0.99f, 0.6f), new Color(1f, 0.35f, 0.3f), value);
        }

        private void UpdateMeter(Meter meter, OcclusionProbe probe, string label, bool sample)
        {
            meter.Label.text = label;
            float value = probe.IsPlaying ? probe.Value : 0f;
            meter.Fill.sizeDelta = new Vector2(MeterWidth * value, 12f);
            meter.FillImage.color = MeterColor(value);
            if (!sample)
            {
                return;
            }

            System.Array.Copy(meter.History, 1, meter.History, 0, HistoryLength - 1);
            meter.History[HistoryLength - 1] = probe.IsPlaying ? value : -1f;
            for (int i = 0; i < HistoryLength; i++)
            {
                float v = meter.History[i];
                float h = v < 0f ? 0f : 2f + (HistoryHeight - 4f) * v;
                meter.Columns[i].sizeDelta = new Vector2(3f, h);
                meter.Columns[i].anchoredPosition = new Vector2(meter.Columns[i].anchoredPosition.x, -(meter.Top + HistoryHeight - 1f - h));
                meter.ColumnImages[i].color = MeterColor(Mathf.Max(v, 0f));
            }
        }

        // ---------- UI ----------

        private void BuildUi()
        {
            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvasGo.transform;

            string titleSuffix = part == DemoPart.Music ? L(":  паспорт трека", ":  track passport")
                : part == DemoPart.Voice ? L(":  голос юнита", ":  unit voice")
                : part == DemoPart.Occlusion ? L(":  настройки окклюзии", ":  occlusion settings")
                : ShowOverlay ? L(":  отладочный оверлей", ":  debug overlay") : string.Empty;
            MakeText(root, "FMOD User Properties  ->  Unity" + titleSuffix, 22, Accent, new Rect(24, 14, 700, 32), TextAnchor.MiddleLeft);
            string hint = part == DemoPart.Music ? L("1 / 2 музыка   Tab - следующий сценарий", "1 / 2 music   Tab - next scenario")
                : part == DemoPart.Voice ? L("Q W рыцарь   E R лучник   T глашатай   Tab - следующий сценарий", "Q W knight   E R archer   T herald   Tab - next scenario")
                : part == DemoPart.Occlusion ? L("пробел - стена   G H генератор / капли   Tab - следующий сценарий", "space - wall   G H generator / drip   Tab - next scenario")
                : L("1 / 2 музыка   Q W рыцарь   E R лучник   T глашатай   пробел - стена   Tab", "1 / 2 music   Q W knight   E R archer   T herald   space - wall   Tab");
            hintText = MakeText(root, hint, 15, Dim, new Rect(660, 14, 596, 32), TextAnchor.MiddleRight);

            // Panels go down the left column one after another; a single scenario gets the whole column.
            float y = 56f;
            if (ShowMusic)
            {
                MakePanel(root, new Rect(24, y, 400, 196));
                MakeText(root, L("МУЗЫКА   bpm / beats_per_bar / key / title / artist", "MUSIC   bpm / beats_per_bar / key / title / artist"), 13, Dim, new Rect(38, y + 6, 380, 22), TextAnchor.MiddleLeft);
                musicText = MakeText(root, L("загрузка банков...", "loading banks..."), 17, Color.white, new Rect(38, y + 32, 376, 120), TextAnchor.UpperLeft);
                y += 208f;
            }
            if (ShowVoice)
            {
                float h = Single ? 196f : 172f;
                MakePanel(root, new Rect(24, y, 400, h));
                MakeText(root, L("ОЗВУЧКА   unit_id / voice_group / voice_prefix", "UNIT VOICE   unit_id / voice_group / voice_prefix"), 13, Dim, new Rect(38, y + 6, 380, 22), TextAnchor.MiddleLeft);
                voiceText = MakeText(root, string.Empty, Single ? 14 : 13, Color.white, new Rect(38, y + 32, 376, h - 38), TextAnchor.UpperLeft);
                y += h + 12f;
            }
            if (ShowOcclusion)
            {
                float h = Single ? 300f : 108f;
                MakePanel(root, new Rect(24, y, 400, h));
                MakeText(root, L("ОККЛЮЗИЯ   use_occlusion / occ_rays / occ_radius / occ_lerp", "OCCLUSION   use_occlusion / occ_rays / occ_radius / occ_lerp"), 13, Dim, new Rect(38, y + 6, 380, 22), TextAnchor.MiddleLeft);
                if (Single)
                {
                    generatorMeter = MakeMeter(root, y + 34f);
                    dripMeter = MakeMeter(root, y + 166f);
                }
                else
                {
                    impactText = MakeText(root, string.Empty, 14, Color.white, new Rect(38, y + 30, 376, 74), TextAnchor.UpperLeft);
                }
                y += h + 12f;
            }

            // With the overlay strip on screen the "read from the bank" panel has no room and stays off screen.
            float rawY = ShowOverlay ? 2000f : y;
            MakePanel(root, new Rect(24, rawY, 400, 140));
            rawText = MakeText(root, string.Empty, 13, Color.white, new Rect(38, rawY + 4, 376, 134), TextAnchor.UpperLeft);
            rawText.font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 14);
            if (ShowOverlay)
            {
                MakePanel(root, new Rect(24, 576, 1232, 132));
                overlayText = MakeText(root, string.Empty, 15, Color.white, new Rect(38, 582, 1210, 122), TextAnchor.UpperLeft);
                overlayText.font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 15);
                overlayText.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            if (ShowVoice || ShowOcclusion)
            {
                MakeText(root, L("слушатель", "listener"), 14, Dim, new Rect(589, 380, 200, 24), TextAnchor.MiddleCenter);
            }
            if (ShowOcclusion)
            {
                MakeText(root, L("генератор", "generator"), 14, Dim, new Rect(960, 190, 200, 24), TextAnchor.MiddleCenter);
                MakeText(root, L("капли", "drip"), 14, Dim, new Rect(960, 495, 200, 24), TextAnchor.MiddleCenter);
            }
            if (ShowVoice)
            {
                MakeText(root, L("рыцарь", "knight"), 14, Dim, new Rect(685, 108, 200, 24), TextAnchor.MiddleCenter);
                MakeText(root, L("лучник", "archer"), 14, Dim, new Rect(685, 555, 200, 24), TextAnchor.MiddleCenter);
            }
            if (part == DemoPart.Music)
            {
                bigBeatText = MakeText(root, string.Empty, 30, Color.white, new Rect(453, 210, 800, 50), TextAnchor.MiddleCenter);
            }

            subtitleBox = MakePanel(root, new Rect(470, 600, 780, 92));
            subtitleBox.enabled = false;
            subtitleText = MakeText(root, string.Empty, 24, Color.white, new Rect(486, 606, 748, 80), TextAnchor.MiddleCenter);
        }

        // top - the y of the meter block inside the 1280x720 layout.
        private Meter MakeMeter(Transform root, float top)
        {
            var meter = new Meter();
            meter.Label = MakeText(root, string.Empty, 14, Color.white, new Rect(38, top, 376, 40), TextAnchor.UpperLeft);
            MakePanel(root, new Rect(38, top + 46, MeterWidth, 12)).color = new Color(0.16f, 0.19f, 0.24f);
            meter.FillImage = MakePanel(root, new Rect(38, top + 46, 0, 12));
            meter.Fill = meter.FillImage.rectTransform;
            meter.Top = top + 66f;
            MakePanel(root, new Rect(38, meter.Top, MeterWidth, HistoryHeight)).color = new Color(0.11f, 0.13f, 0.17f);
            meter.Columns = new RectTransform[HistoryLength];
            meter.ColumnImages = new Image[HistoryLength];
            for (int i = 0; i < HistoryLength; i++)
            {
                meter.History[i] = -1f;
                meter.ColumnImages[i] = MakePanel(root, new Rect(38 + i * 4, meter.Top + HistoryHeight - 1f, 3, 0));
                meter.Columns[i] = meter.ColumnImages[i].rectTransform;
            }
            MakeText(root, L("Occlusion за последние 8 с", "Occlusion over the last 8 s"), 11, Dim, new Rect(38, meter.Top + HistoryHeight + 1f, 340, 16), TextAnchor.MiddleLeft);
            return meter;
        }

        private void RebuildBeatDots(int count)
        {
            foreach (Image dot in beatDots)
            {
                Destroy(dot.gameObject);
            }
            foreach (Image dot in bigBeatDots)
            {
                Destroy(dot.gameObject);
            }
            beatDots.Clear();
            bigBeatDots.Clear();
            Transform root = musicText.canvas.transform;
            for (int i = 0; i < count; i++)
            {
                Image dot = MakePanel(root, new Rect(40 + i * 34, 214, 24, 24));
                dot.color = new Color(0.25f, 0.28f, 0.33f);
                beatDots.Add(dot);
            }
            if (bigBeatText == null)
            {
                return;
            }

            // The same metronome, large: one square per beat of the bar.
            bigBeatText.text = string.Empty;
            float total = count * 96f + (count - 1) * 28f;
            for (int i = 0; i < count; i++)
            {
                bigBeatDots.Add(MakePanel(root, new Rect(853f - total / 2f + i * 124f, 290, 96, 96)));
            }
        }

        // The UI metronome is computed from bpm and beats_per_bar, not from track callbacks.
        private void UpdateBeatDots()
        {
            if (beatDots.Count == 0 || music.BeatSeconds <= 0f)
            {
                return;
            }
            float t = Now - musicStartTime;
            int beat = Mathf.FloorToInt(t / music.BeatSeconds) % beatDots.Count;
            float phase = (t % music.BeatSeconds) / music.BeatSeconds;
            Color idle = new Color(0.25f, 0.28f, 0.33f);
            for (int i = 0; i < beatDots.Count; i++)
            {
                Color c = i == beat ? Color.Lerp(Accent, idle, phase * 0.8f) : idle;
                beatDots[i].color = c;
                if (i < bigBeatDots.Count)
                {
                    bigBeatDots[i].color = c;
                }
            }
            if (bigBeatText != null)
            {
                bigBeatText.text = string.Format(CultureInfo.InvariantCulture,
                    L("такт <color=#FFB833>{0}</color>     доля <color=#FFB833>{1}</color> из {2}", "bar <color=#FFB833>{0}</color>     beat <color=#FFB833>{1}</color> of {2}"),
                    Mathf.FloorToInt(t / music.BarSeconds) + 1, beat + 1, beatDots.Count);
            }
        }

        // Rect is in pixels of the 1280x720 layout, from the top-left corner.
        private static RectTransform Place(GameObject go, Transform parent, Rect r)
        {
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            if (rect == null)
            {
                rect = go.AddComponent<RectTransform>();
            }
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(r.x, -r.y);
            rect.sizeDelta = new Vector2(r.width, r.height);
            return rect;
        }

        private static Image MakePanel(Transform parent, Rect r)
        {
            var go = new GameObject("Panel");
            var image = go.AddComponent<Image>();
            image.color = Panel;
            Place(go, parent, r);
            return image;
        }

        private Text MakeText(Transform parent, string value, int size, Color color, Rect r, TextAnchor anchor)
        {
            var go = new GameObject("Text");
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = value;
            Place(go, parent, r);
            return text;
        }
    }
}
