// UnitVoice.cs - scenario 2: unit voice lines through a programmer instrument and an audio table.
//
// In FMOD Studio each unit has one container event with a programmer instrument.
// The lines themselves live in the bank's audio table, line key: <voice_prefix>_<action>_<number>.
// User Properties link the event to game data:
//   unit_id        101       ID unit ID in the game database (number)
//   voice_group    unit      group: unit / herald - decides who interrupts whom (string)
//   voice_prefix   knight    start of the audio table key (string)
//
// The number of lines per action is not stored in the properties: the game asks
// the audio table itself (getSoundInfo on keys _01, _02, ... until the first miss).
//
// The game only needs the unit ID. The "ID -> event" catalog is built at startup
// from the banks themselves: a new voiced unit shows up with no code or table changes.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using FMODUnity;
using UnityEngine;

namespace SilentCorner.FmodUserProps
{
    public sealed class UnitVoice : MonoBehaviour
    {
        public sealed class Entry
        {
            public int UnitId;
            public string Group;
            public string Prefix;
            public string EventPath;
            public FMOD.Studio.EventDescription Description;
            public readonly Dictionary<string, int> Lines = new Dictionary<string, int>();
        }

        /// <summary>Catalog built from the banks: unit ID -> event and its properties.</summary>
        public readonly Dictionary<int, Entry> Catalog = new Dictionary<int, Entry>();

        /// <summary>Line started: (unit ID, audio table key). Subscribe subtitles here.</summary>
        public event Action<int, string> LineStarted;

        /// <summary>Line finished or was interrupted.</summary>
        public event Action LineEnded;

        private FMOD.Studio.EventInstance current;
        private string currentGroup;
        private GCHandle currentKey;
        // One delegate for the whole lifetime: callbacks of stopped instances still arrive after a new Say.
        private static readonly FMOD.Studio.EVENT_CALLBACK Callback = ProgrammerSoundCallback;

        /// <summary>Walk the loaded banks and build the catalog from the unit_id property.</summary>
        public void BuildCatalog()
        {
            Catalog.Clear();
            FMOD.Studio.Bank[] banks;
            if (RuntimeManager.StudioSystem.getBankList(out banks) != FMOD.RESULT.OK)
            {
                return;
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
                    Dictionary<string, UserProp> props = FmodUserProps.Read(description);
                    UserProp id, prefix;
                    if (!props.TryGetValue("unit_id", out id) || !id.IsNumber
                        || !props.TryGetValue("voice_prefix", out prefix))
                    {
                        continue; // not a unit voice-over event
                    }

                    var entry = new Entry
                    {
                        UnitId = (int)Math.Round(id.Number),
                        Prefix = prefix.Text,
                        Group = props.ContainsKey("voice_group") ? props["voice_group"].Text : "unit",
                        Description = description,
                    };
                    description.getPath(out entry.EventPath);
                    Catalog[entry.UnitId] = entry;
                }
            }
        }

        /// <summary>
        /// Play a unit voice line. Group rule: the herald interrupts units,
        /// units do not interrupt each other - the second line is dropped.
        /// </summary>
        /// <returns>Key of the started line, or null if no line was started.</returns>
        public string Say(int unitId, string action, Vector3 position)
        {
            Entry entry;
            if (!Catalog.TryGetValue(unitId, out entry))
            {
                return null;
            }
            int count = LineCount(unitId, action);
            if (count <= 0)
            {
                return null;
            }

            if (IsSpeaking())
            {
                bool interrupts = entry.Group == "herald" && currentGroup != "herald";
                if (!interrupts)
                {
                    return null;
                }
                StopCurrent();
            }

            string key = string.Format("{0}_{1}_{2:00}", entry.Prefix, action, UnityEngine.Random.Range(1, count + 1));

            if (entry.Description.createInstance(out current) != FMOD.RESULT.OK)
            {
                return null;
            }
            currentGroup = entry.Group;
            currentKey = GCHandle.Alloc(key);
            current.setUserData(GCHandle.ToIntPtr(currentKey));
            current.setCallback(Callback,
                FMOD.Studio.EVENT_CALLBACK_TYPE.CREATE_PROGRAMMER_SOUND
                | FMOD.Studio.EVENT_CALLBACK_TYPE.DESTROY_PROGRAMMER_SOUND
                | FMOD.Studio.EVENT_CALLBACK_TYPE.DESTROYED);
            current.set3DAttributes(RuntimeUtils.To3DAttributes(position));
            current.start();
            current.release();

            if (LineStarted != null)
            {
                LineStarted(unitId, key);
            }
            return key;
        }

        /// <summary>
        /// Number of lines a unit has for an action. Counted once from the audio table:
        /// keys prefix_action_01, _02, ... for as long as getSoundInfo finds them.
        /// </summary>
        public int LineCount(int unitId, string action)
        {
            Entry entry;
            if (!Catalog.TryGetValue(unitId, out entry))
            {
                return 0;
            }
            int count;
            if (entry.Lines.TryGetValue(action, out count))
            {
                return count;
            }

            count = 0;
            FMOD.Studio.SOUND_INFO info;
            while (count < 99 && RuntimeManager.StudioSystem.getSoundInfo(
                       string.Format("{0}_{1}_{2:00}", entry.Prefix, action, count + 1), out info) == FMOD.RESULT.OK)
            {
                count++;
            }
            entry.Lines[action] = count;
            return count;
        }

        public bool IsSpeaking()
        {
            if (!current.isValid())
            {
                return false;
            }
            FMOD.Studio.PLAYBACK_STATE state;
            current.getPlaybackState(out state);
            return state != FMOD.Studio.PLAYBACK_STATE.STOPPED;
        }

        private void Update()
        {
            if (current.hasHandle() && !IsSpeaking())
            {
                current.clearHandle();
                if (LineEnded != null)
                {
                    LineEnded();
                }
            }
        }

        private void StopCurrent()
        {
            current.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            current.clearHandle();
            if (LineEnded != null)
            {
                LineEnded();
            }
        }

        private void OnDestroy()
        {
            if (current.isValid())
            {
                current.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            }
        }

        // Standard FMOD pattern for a programmer instrument: look up the sound in the audio table by key.
        [AOT.MonoPInvokeCallback(typeof(FMOD.Studio.EVENT_CALLBACK))]
        private static FMOD.RESULT ProgrammerSoundCallback(FMOD.Studio.EVENT_CALLBACK_TYPE type, IntPtr instancePtr, IntPtr parameterPtr)
        {
            var instance = new FMOD.Studio.EventInstance(instancePtr);
            IntPtr userData;
            instance.getUserData(out userData);

            switch (type)
            {
                case FMOD.Studio.EVENT_CALLBACK_TYPE.CREATE_PROGRAMMER_SOUND:
                {
                    string key = (string)GCHandle.FromIntPtr(userData).Target;
                    var parameter = (FMOD.Studio.PROGRAMMER_SOUND_PROPERTIES)Marshal.PtrToStructure(
                        parameterPtr, typeof(FMOD.Studio.PROGRAMMER_SOUND_PROPERTIES));

                    FMOD.Studio.SOUND_INFO info;
                    FMOD.RESULT result = RuntimeManager.StudioSystem.getSoundInfo(key, out info);
                    if (result != FMOD.RESULT.OK)
                    {
                        Debug.LogWarning("[UnitVoice] audio table has no key " + key + ": " + result);
                        break;
                    }

                    FMOD.Sound sound;
                    result = RuntimeManager.CoreSystem.createSound(info.name_or_data,
                        FMOD.MODE.CREATECOMPRESSEDSAMPLE | FMOD.MODE.NONBLOCKING | info.mode,
                        ref info.exinfo, out sound);
                    if (result == FMOD.RESULT.OK)
                    {
                        parameter.sound = sound.handle;
                        parameter.subsoundIndex = info.subsoundindex;
                        Marshal.StructureToPtr(parameter, parameterPtr, false);
                    }
                    break;
                }
                case FMOD.Studio.EVENT_CALLBACK_TYPE.DESTROY_PROGRAMMER_SOUND:
                {
                    var parameter = (FMOD.Studio.PROGRAMMER_SOUND_PROPERTIES)Marshal.PtrToStructure(
                        parameterPtr, typeof(FMOD.Studio.PROGRAMMER_SOUND_PROPERTIES));
                    new FMOD.Sound(parameter.sound).release();
                    break;
                }
                case FMOD.Studio.EVENT_CALLBACK_TYPE.DESTROYED:
                {
                    if (userData != IntPtr.Zero)
                    {
                        GCHandle.FromIntPtr(userData).Free();
                    }
                    break;
                }
            }
            return FMOD.RESULT.OK;
        }
    }
}
