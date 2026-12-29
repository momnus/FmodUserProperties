// OcclusionProbe.cs - scenario 3: occlusion settings live on the event itself.
//
// The game has a single occlusion system, yet it behaves differently for different sounds.
// How many rays a sound gets and how "big" its source is - the sound designer decides
// right on the event, in User Properties:
//   use_occlusion  1      set by the FMOD Studio script on every event that has an Occlusion parameter
//   occ_rays       9      number of rays to cast (important sound - more, background sound - 1-2)
//   occ_radius     1.5    radius of the disc around the source that the rays start from, m
//   occ_height     0.5    height offset of the disc above the source position, m
//   occ_lerp       3      value smoothing speed, 1/s
//
// The idea is borrowed from Nikolaj de Haan (the occlusion system of Men in Black: Most Wanted),
// the property names and the implementation here are my own.

using FMODUnity;
using UnityEngine;

namespace SilentCorner.FmodUserProps
{
    public sealed class OcclusionProbe : MonoBehaviour
    {
        public EventReference eventRef;
        public Transform listener;
        public LayerMask blockers = ~0;
        public bool playOnStart = true;

        public bool UseOcclusion { get; private set; }
        public int Rays { get; private set; }
        public float Radius { get; private set; }
        public float Height { get; private set; }
        public float LerpSpeed { get; private set; }

        /// <summary>Smoothed occlusion 0-1, sent to the event parameter.</summary>
        public float Value { get; private set; }

        /// <summary>Number of rays that hit an obstacle in the last measurement.</summary>
        public int Blocked { get; private set; }

        /// <summary>Ray start points of the last measurement (for debug drawing).</summary>
        public Vector3[] Origins = new Vector3[0];

        /// <summary>Which rays were blocked in the last measurement.</summary>
        public bool[] Hits = new bool[0];

        private FMOD.Studio.EventInstance instance;

        /// <summary>True while the event instance exists.</summary>
        public bool IsPlaying { get { return instance.isValid(); } }

        /// <summary>Read the settings from User Properties. Works in Edit Mode too.</summary>
        public void ReadSettings()
        {
            UseOcclusion = FmodUserProps.GetBool(eventRef, "use_occlusion", false);
            Rays = Mathf.Clamp(FmodUserProps.GetInt(eventRef, "occ_rays", 1), 1, 32);
            Radius = Mathf.Max(0f, FmodUserProps.GetFloat(eventRef, "occ_radius", 0f));
            Height = FmodUserProps.GetFloat(eventRef, "occ_height", 0f);
            LerpSpeed = Mathf.Max(0.1f, FmodUserProps.GetFloat(eventRef, "occ_lerp", 5f));
        }

        private void Start()
        {
            ReadSettings();
            if (playOnStart)
            {
                Play();
            }
        }

        public void Play()
        {
            Stop();
            ReadSettings();
            instance = RuntimeManager.CreateInstance(eventRef);
            instance.set3DAttributes(RuntimeUtils.To3DAttributes(transform));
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
            Value = 0f;
            Blocked = 0;
        }

        private void LateUpdate()
        {
            if (!UseOcclusion || listener == null || !instance.isValid())
            {
                return;
            }

            float target = Measure();
            Value = Mathf.MoveTowards(Value, target, LerpSpeed * Time.unscaledDeltaTime);
            instance.setParameterByName("Occlusion", Value);
        }

        /// <summary>One measurement: the fraction of rays from the disc around the source to the listener that hit an obstacle.</summary>
        public float Measure()
        {
            Vector3 center = transform.position + Vector3.up * Height;
            Vector3 toListener = listener.position - center;
            if (toListener.sqrMagnitude < 0.0001f)
            {
                return 0f;
            }

            // The disc faces the listener: one axis points up, the other runs across the direction.
            Vector3 side = Vector3.Cross(Vector3.up, toListener.normalized);
            if (side.sqrMagnitude < 0.0001f)
            {
                side = Vector3.right;
            }
            side.Normalize();
            Vector3 up = Vector3.Cross(toListener.normalized, side);

            if (Origins.Length != Rays)
            {
                Origins = new Vector3[Rays];
                Hits = new bool[Rays];
            }

            int blocked = 0;
            for (int i = 0; i < Rays; i++)
            {
                // The first ray starts at the center, the rest are spaced evenly around the circle.
                Vector3 offset = Vector3.zero;
                if (i > 0)
                {
                    float angle = (i - 1) / (float)(Rays - 1) * Mathf.PI * 2f;
                    offset = (side * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * Radius;
                }
                Origins[i] = center + offset;
                Hits[i] = Physics.Linecast(Origins[i], listener.position, blockers, QueryTriggerInteraction.Ignore);
                if (Hits[i])
                {
                    blocked++;
                }
            }
            Blocked = blocked;
            return blocked / (float)Rays;
        }

        private void OnDestroy()
        {
            Stop();
        }

        // In the editor, outside Play Mode: the ray disc is drawn from the bank properties.
        private void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying)
            {
                ReadSettings();
            }
            Vector3 center = transform.position + Vector3.up * Height;
#if UNITY_EDITOR
            // The numbers next to the gizmo are the ones read from the bank.
            string label = UseOcclusion
                ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}\nocc_rays {1}   occ_radius {2:0.##} m   occ_height {3:0.##} m", eventRef.Path, Rays, Radius, Height)
                : eventRef.Path + "\nno use_occlusion: occlusion is off";
            var style = new GUIStyle(UnityEditor.EditorStyles.boldLabel) { fontSize = 13, alignment = TextAnchor.LowerCenter };
            style.normal.textColor = Color.white;
            UnityEditor.Handles.Label(center + Vector3.up * (Mathf.Max(Radius, 0.05f) + 0.35f), label, style);
#endif
            if (!UseOcclusion)
            {
                return;
            }
            Gizmos.color = new Color(1f, 0.72f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(center, Mathf.Max(Radius, 0.05f));
        }
    }
}
