// FmodUserPropsBrowser.cs - "User Properties Browser" window for the Unity editor.
//
// The FMOD integration does not show User Properties in the editor. This window does:
// an "event - properties" table across all banks, search, required-key validation
// and CSV export (e.g. for localizers or game designers).
// Works in Edit Mode, no need to enter Play Mode.
//
// Menu: Tools -> FMOD User Properties -> Browser.
// For CI: Unity -batchmode -executeMethod SilentCorner.FmodUserProps.EditorTools.FmodUserPropsBrowser.BatchReport

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using FMODUnity;
using UnityEditor;
using UnityEngine;

namespace SilentCorner.FmodUserProps.EditorTools
{
    public sealed class FmodUserPropsBrowser : EditorWindow
    {
        /// <summary>Rule: events whose path starts with this prefix must have properties of the given type.</summary>
        public struct Rule
        {
            public string PathPrefix;
            public string Key;
            public bool Number;

            public Rule(string pathPrefix, string key, bool number)
            {
                PathPrefix = pathPrefix;
                Key = key;
                Number = number;
            }
        }

        // Project schema. Edit to match your folders and keys.
        public static readonly Rule[] Rules =
        {
            new Rule("event:/Music/", "bpm", true),
            new Rule("event:/Music/", "beats_per_bar", true),
            new Rule("event:/Music/", "title", false),
            new Rule("event:/VO/", "unit_id", true),
            new Rule("event:/VO/", "voice_group", false),
            new Rule("event:/VO/", "voice_prefix", false),
            new Rule("event:/Ambience/", "occ_rays", true),
        };

        private sealed class Row
        {
            public string Path;
            public Dictionary<string, UserProp> Props;
            public List<string> Problems;
        }

        private List<Row> rows = new List<Row>();
        private string search = string.Empty;
        private bool onlyProblems;
        private Vector2 scroll;

        [MenuItem("Tools/FMOD User Properties/Browser")]
        public static void Open()
        {
            GetWindow<FmodUserPropsBrowser>("User Properties").Reload();
        }

        private void OnEnable()
        {
            Reload();
        }

        private void Reload()
        {
            rows = Collect();
        }

        private static List<Row> Collect()
        {
            var result = new List<Row>();
            foreach (EditorEventRef eventRef in EventManager.Events.OrderBy(e => e.Path, StringComparer.Ordinal))
            {
                if (!eventRef.Path.StartsWith("event:/", StringComparison.Ordinal))
                {
                    continue; // skip snapshots
                }
                var row = new Row { Path = eventRef.Path, Props = FmodUserPropsEditorBridge.GetAll(eventRef.Guid) };
                row.Problems = Validate(row.Path, row.Props);
                result.Add(row);
            }
            return result;
        }

        public static List<string> Validate(string path, IReadOnlyDictionary<string, UserProp> props)
        {
            var problems = new List<string>();
            foreach (Rule rule in Rules)
            {
                if (!path.StartsWith(rule.PathPrefix, StringComparison.Ordinal))
                {
                    continue;
                }
                UserProp prop;
                if (!props.TryGetValue(rule.Key, out prop))
                {
                    problems.Add("missing property '" + rule.Key + "'");
                }
                else if (rule.Number && !prop.IsNumber)
                {
                    problems.Add("'" + rule.Key + "' must be a number, the bank has the string \"" + prop.Text + "\"");
                }
                else if (!rule.Number && prop.IsNumber)
                {
                    problems.Add("'" + rule.Key + "' must be a string, the bank has the number " + prop.Text);
                }
            }
            return problems;
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                search = GUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(160));
                onlyProblems = GUILayout.Toggle(onlyProblems, "Problems only", EditorStyles.toolbarButton);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton))
                {
                    EventManager.RefreshBanks();
                    Reload();
                }
                if (GUILayout.Button("Export CSV", EditorStyles.toolbarButton))
                {
                    string file = EditorUtility.SaveFilePanel("User Properties", Application.dataPath, "fmod_user_properties", "csv");
                    if (!string.IsNullOrEmpty(file))
                    {
                        File.WriteAllText(file, ToCsv(rows), new UTF8Encoding(true));
                    }
                }
            }

            int bad = rows.Count(r => r.Problems.Count > 0);
            EditorGUILayout.HelpBox(
                string.Format("Events: {0}, with user properties: {1}, with problems: {2}", rows.Count, rows.Count(r => r.Props.Count > 0), bad),
                bad > 0 ? MessageType.Warning : MessageType.Info);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (Row row in rows)
            {
                if (onlyProblems && row.Problems.Count == 0)
                {
                    continue;
                }
                if (search.Length > 0
                    && row.Path.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0
                    && !row.Props.Any(p => p.Key.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                                           || p.Value.Text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    continue;
                }

                EditorGUILayout.LabelField(row.Path, EditorStyles.boldLabel);
                EditorGUI.indentLevel++;
                foreach (KeyValuePair<string, UserProp> pair in row.Props.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    EditorGUILayout.LabelField(pair.Key, (pair.Value.IsNumber ? "number  " : "string  ") + pair.Value.Text);
                }
                foreach (string problem in row.Problems)
                {
                    EditorGUILayout.HelpBox(problem, MessageType.Error);
                }
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(4);
            }
            EditorGUILayout.EndScrollView();
        }

        private static string ToCsv(List<Row> data)
        {
            var sb = new StringBuilder("event;property;type;value\n");
            foreach (Row row in data)
            {
                foreach (KeyValuePair<string, UserProp> pair in row.Props.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    sb.AppendFormat(CultureInfo.InvariantCulture, "{0};{1};{2};\"{3}\"\n",
                        row.Path, pair.Key, pair.Value.IsNumber ? "number" : "string", pair.Value.Text.Replace("\"", "\"\""));
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// CI entry point: writes a CSV and a list of problems next to the project,
        /// exit code 1 if the schema is violated (so the build can be failed).
        /// </summary>
        public static void BatchReport()
        {
            EventManager.RefreshBanks();
            List<Row> data = Collect();
            string dir = Directory.GetParent(Application.dataPath).FullName;
            File.WriteAllText(Path.Combine(dir, "fmod_user_properties.csv"), ToCsv(data), new UTF8Encoding(true));

            var report = new StringBuilder();
            int bad = 0;
            foreach (Row row in data)
            {
                foreach (string problem in row.Problems)
                {
                    report.AppendLine(row.Path + ": " + problem);
                    bad++;
                }
            }
            report.Insert(0, string.Format("Events: {0}, with user properties: {1}, problems: {2}\n",
                data.Count, data.Count(r => r.Props.Count > 0), bad));
            File.WriteAllText(Path.Combine(dir, "fmod_user_properties_report.txt"), report.ToString(), new UTF8Encoding(false));
            Debug.Log("[UserProps] " + report);
            EditorApplication.Exit(bad > 0 ? 1 : 0);
        }
    }
}
