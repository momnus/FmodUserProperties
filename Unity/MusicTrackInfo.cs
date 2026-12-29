// MusicTrackInfo.cs - example 1: music track info from User Properties.
//
// Properties on the music event in FMOD Studio:
//   bpm            120        tempo (number)
//   beats_per_bar  4          meter (number)
//   key            Am         musical key (string)
//   title          Night Run  title for the "now playing" banner (string)
//   artist         ...        artist (string)
//
// Why: the beat callback reports tempo only while the track is playing, but gameplay and UI
// need it before the first beat (to place rhythm targets, to show the banner).

using FMODUnity;
using UnityEngine;

namespace SilentCorner.FmodUserProps
{
    public sealed class MusicTrackInfo : MonoBehaviour
    {
        [SerializeField] private EventReference music;

        public float Bpm { get; private set; }
        public int BeatsPerBar { get; private set; }
        public string Key { get; private set; }
        public string Title { get; private set; }
        public string Artist { get; private set; }

        /// <summary>Length of one beat in seconds.</summary>
        public float BeatSeconds { get { return Bpm > 0f ? 60f / Bpm : 0f; } }

        /// <summary>Length of one bar in seconds.</summary>
        public float BarSeconds { get { return BeatSeconds * BeatsPerBar; } }

        private FMOD.Studio.EventInstance instance;

        private void Start()
        {
            if (!music.IsNull)
            {
                Play(music);
            }
        }

        /// <summary>Read the track info from the bank and start the track.</summary>
        public void Play(EventReference track)
        {
            Stop();
            music = track;

            // Read before the track starts: no sample data is needed,
            // a loaded bank with the event metadata is enough.
            Bpm = FmodUserProps.GetFloat(music, "bpm", 120f);
            BeatsPerBar = FmodUserProps.GetInt(music, "beats_per_bar", 4);
            Key = FmodUserProps.GetString(music, "key", "?");
            Title = FmodUserProps.GetString(music, "title", "Untitled");
            Artist = FmodUserProps.GetString(music, "artist", string.Empty);

            Debug.LogFormat("[Music] {0} - {1}, {2} BPM, {3} beats per bar, key {4}, beat {5:0.000} s",
                Artist, Title, Bpm, BeatsPerBar, Key, BeatSeconds);

            instance = RuntimeManager.CreateInstance(music);
            instance.start();
        }

        public void Stop()
        {
            if (instance.isValid())
            {
                instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                instance.release();
                instance.clearHandle();
            }
        }

        private void OnDestroy()
        {
            Stop();
        }
    }
}
