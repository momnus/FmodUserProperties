// FmodUserProps.cs - reads FMOD Studio event User Properties in Unity.
// Silent Corner, MIT. Tested in Unity 6000.0.61f1 with FMOD for Unity 2.03.09.
//
// User Properties are set on the event in FMOD Studio (Event Editor -> Overview),
// get built into the bank and are read through EventDescription.
// They cannot change at runtime, so each event is read once and cached.
//
// Call from the Unity main thread: the cache is a plain Dictionary with no locking.

using System;
using System.Collections.Generic;
using System.Globalization;
using FMODUnity;

namespace SilentCorner.FmodUserProps
{
    /// <summary>A single event property: a number or a string.</summary>
    public readonly struct UserProp
    {
        public readonly bool IsNumber;
        public readonly float Number;
        public readonly string Text;

        public UserProp(float number)
        {
            IsNumber = true;
            Number = number;
            Text = number.ToString(CultureInfo.InvariantCulture);
        }

        public UserProp(string text)
        {
            IsNumber = false;
            Number = 0f;
            Text = text ?? string.Empty;
        }

        public override string ToString() { return Text; }
    }

    public static class FmodUserProps
    {
        // The key is the event GUID (FMOD.GUID in FMOD for Unity has its own Equals / GetHashCode).
        // The native getUserProperty(name) is case-sensitive: "BPM" instead of "bpm"
        // returns ERR_EVENT_NOTFOUND. Names are compared case-insensitively here,
        // so a casing typo does not turn into "property not found".
        private static readonly Dictionary<FMOD.GUID, Dictionary<string, UserProp>> Cache =
            new Dictionary<FMOD.GUID, Dictionary<string, UserProp>>();

        private static readonly Dictionary<string, UserProp> Empty =
            new Dictionary<string, UserProp>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Property source for Edit Mode. Installed by the editor script
        /// FmodUserPropsEditorBridge: it reads banks through the editor FMOD system,
        /// so the helper works in gizmos, OnValidate and inspectors without entering Play Mode.
        /// </summary>
        public static Func<EventReference, IReadOnlyDictionary<string, UserProp>> EditModeProvider;

        /// <summary>All properties of an event. An empty dictionary if the event is not found or the bank is not loaded.</summary>
        public static IReadOnlyDictionary<string, UserProp> GetAll(EventReference eventRef)
        {
            if (eventRef.IsNull)
            {
                return Empty;
            }

#if UNITY_EDITOR
            if (!UnityEngine.Application.isPlaying)
            {
                return EditModeProvider != null ? EditModeProvider(eventRef) : Empty;
            }
#endif

            Dictionary<string, UserProp> props;
            if (Cache.TryGetValue(eventRef.Guid, out props))
            {
                return props;
            }

            FMOD.Studio.EventDescription description;
            try
            {
                // Throws EventNotFoundException if the event's bank is not loaded yet.
                description = RuntimeManager.GetEventDescription(eventRef);
            }
            catch (EventNotFoundException)
            {
                return Empty; // not cached: the bank may load later
            }

            props = Read(description);
            Cache[eventRef.Guid] = props;
            return props;
        }

        /// <summary>Properties of a playing instance, for when there is no EventReference at hand.</summary>
        public static IReadOnlyDictionary<string, UserProp> GetAll(FMOD.Studio.EventInstance instance)
        {
            FMOD.Studio.EventDescription description;
            if (!instance.isValid() || instance.getDescription(out description) != FMOD.RESULT.OK)
            {
                return Empty;
            }

            FMOD.GUID guid;
            if (description.getID(out guid) != FMOD.RESULT.OK)
            {
                return Read(description);
            }

            Dictionary<string, UserProp> props;
            if (!Cache.TryGetValue(guid, out props))
            {
                props = Read(description);
                Cache[guid] = props;
            }
            return props;
        }

        public static bool TryGetFloat(EventReference eventRef, string name, out float value)
        {
            UserProp prop;
            if (GetAll(eventRef).TryGetValue(name, out prop) && prop.IsNumber)
            {
                value = prop.Number;
                return true;
            }
            value = 0f;
            return false;
        }

        public static bool TryGetString(EventReference eventRef, string name, out string value)
        {
            UserProp prop;
            if (GetAll(eventRef).TryGetValue(name, out prop))
            {
                value = prop.Text; // numbers are returned as strings too - handy for UI
                return true;
            }
            value = string.Empty;
            return false;
        }

        public static float GetFloat(EventReference eventRef, string name, float fallback)
        {
            float value;
            return TryGetFloat(eventRef, name, out value) ? value : fallback;
        }

        public static string GetString(EventReference eventRef, string name, string fallback)
        {
            string value;
            return TryGetString(eventRef, name, out value) ? value : fallback;
        }

        /// <summary>FMOD Studio has no int type: every number arrives as a float.</summary>
        public static int GetInt(EventReference eventRef, string name, int fallback)
        {
            float value;
            return TryGetFloat(eventRef, name, out value) ? (int)Math.Round(value) : fallback;
        }

        /// <summary>
        /// FMOD Studio has no bool type. Convention: 1 / 0 as a number
        /// or true / yes / on as a string.
        /// </summary>
        public static bool GetBool(EventReference eventRef, string name, bool fallback)
        {
            UserProp prop;
            if (!GetAll(eventRef).TryGetValue(name, out prop))
            {
                return fallback;
            }
            if (prop.IsNumber)
            {
                return Math.Abs(prop.Number) > 0.0001f;
            }
            string text = prop.Text.Trim();
            return text.Equals("true", StringComparison.OrdinalIgnoreCase)
                || text.Equals("yes", StringComparison.OrdinalIgnoreCase)
                || text.Equals("on", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Comma-separated list: "select, move, attack" -> ["select", "move", "attack"].</summary>
        public static string[] GetList(EventReference eventRef, string name, char separator = ',')
        {
            string raw;
            if (!TryGetString(eventRef, name, out raw) || raw.Length == 0)
            {
                return Array.Empty<string>();
            }

            string[] parts = raw.Split(separator);
            var result = new List<string>(parts.Length);
            foreach (string part in parts)
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0)
                {
                    result.Add(trimmed);
                }
            }
            return result.ToArray();
        }

        /// <summary>Call after banks are unloaded or reloaded (e.g. during live update).</summary>
        public static void ClearCache()
        {
            Cache.Clear();
        }

        /// <summary>Read all properties from the event description, bypassing the cache.</summary>
        public static Dictionary<string, UserProp> Read(FMOD.Studio.EventDescription description)
        {
            var props = new Dictionary<string, UserProp>(StringComparer.OrdinalIgnoreCase);

            int count;
            if (!description.isValid() || description.getUserPropertyCount(out count) != FMOD.RESULT.OK)
            {
                return props;
            }

            for (int i = 0; i < count; i++)
            {
                FMOD.Studio.USER_PROPERTY raw;
                if (description.getUserPropertyByIndex(i, out raw) != FMOD.RESULT.OK)
                {
                    continue;
                }

                string name = raw.name; // StringWrapper -> string, copied out of the bank data

                // Always check type: floatValue() on a string silently returns -1,
                // and stringValue() on a number returns an empty string.
                switch (raw.type)
                {
                    case FMOD.Studio.USER_PROPERTY_TYPE.FLOAT:
                        props[name] = new UserProp(raw.floatValue());
                        break;
                    case FMOD.Studio.USER_PROPERTY_TYPE.INTEGER:
                        props[name] = new UserProp(raw.intValue());
                        break;
                    case FMOD.Studio.USER_PROPERTY_TYPE.BOOLEAN:
                        props[name] = new UserProp(raw.boolValue() ? 1f : 0f);
                        break;
                    case FMOD.Studio.USER_PROPERTY_TYPE.STRING:
                        props[name] = new UserProp(raw.stringValue());
                        break;
                }
            }

            return props;
        }
    }
}
