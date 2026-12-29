// FmodUserPropsDebugOverlay.cs - debug overlay: which events are playing right now
// and what their User Properties say (owner, status, ticket, any other keys).
//
// Handy housekeeping properties on an event:
//   owner        pavel      who owns the sound
//   status       wip        wip / final / placeholder
//   ticket       AUD-123    task in the tracker
//
// Add the component to any object. F9 - show / hide.
// Editor and development builds only.

#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Text;
using FMODUnity;
using UnityEngine;

namespace SilentCorner.FmodUserProps
{
    public sealed class FmodUserPropsDebugOverlay : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.F9;
        public bool visible = true;

        /// <summary>Lines of "event path xN  key=value ..." for all playing events.</summary>
        public static List<string> CollectPlaying()
        {
            var lines = new List<string>();
            FMOD.Studio.Bank[] banks;
            if (!RuntimeManager.IsInitialized || RuntimeManager.StudioSystem.getBankList(out banks) != FMOD.RESULT.OK)
            {
                return lines;
            }

            foreach (FMOD.Studio.Bank bank in banks)
            {
                FMOD.Studio.EventDescription[] events;
                if (bank.getEventList(out events) != FMOD.RESULT.OK)
                {
                    continue;
                }
                foreach (FMOD.Studio.EventDescription description in events)
                {
                    int count;
                    description.getInstanceCount(out count);
                    if (count == 0)
                    {
                        continue;
                    }

                    string path;
                    description.getPath(out path);
                    var sb = new StringBuilder(path).Append("  x").Append(count);
                    foreach (KeyValuePair<string, UserProp> pair in FmodUserProps.Read(description))
                    {
                        sb.Append("   ").Append(pair.Key).Append('=').Append(pair.Value.Text);
                    }
                    lines.Add(sb.ToString());
                }
            }
            return lines;
        }

        private void Update()
        {
            if (FmodUserPropsKeys.Down(toggleKey))
            {
                visible = !visible;
            }
        }

        private void OnGUI()
        {
            if (!visible)
            {
                return;
            }
            List<string> lines = CollectPlaying();
            GUILayout.BeginArea(new Rect(10, 10, Screen.width - 20, 24 + lines.Count * 20), GUI.skin.box);
            GUILayout.Label("FMOD: playing events and their User Properties (" + lines.Count + ")");
            foreach (string line in lines)
            {
                GUILayout.Label(line);
            }
            GUILayout.EndArea();
        }
    }
}
#endif
