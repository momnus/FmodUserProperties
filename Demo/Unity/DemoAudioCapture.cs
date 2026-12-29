// DemoAudioCapture.cs - for recording the demo video only.
// Switches the FMOD output to WAV file writing (no sound goes to the speakers)
// when the editor is launched with the -demoCapture <folder> argument.
using System;
using FMODUnity;
using UnityEngine;

namespace SilentCorner.FmodUserProps.Demo
{
    public class DemoAudioCapture : PlatformCallbackHandler
    {
        public static string CaptureDir
        {
            get
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                {
                    if (args[i] == "-demoCapture")
                    {
                        return args[i + 1];
                    }
                }
                return null;
            }
        }

        public override void PreInitialize(FMOD.Studio.System system, Action<FMOD.RESULT, string> reportResult)
        {
            if (CaptureDir == null)
            {
                return;
            }

            FMOD.System core;
            reportResult(system.getCoreSystem(out core), "getCoreSystem");
            reportResult(core.setOutput(FMOD.OUTPUTTYPE.WAVWRITER), "setOutput(WAVWRITER)");
            reportResult(core.setSoftwareFormat(48000, FMOD.SPEAKERMODE.STEREO, 0), "setSoftwareFormat");
            Debug.Log("[Demo] FMOD output -> WAV writer (fmodoutput.wav)");
        }
    }
}
