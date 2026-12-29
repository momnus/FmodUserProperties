// FmodUserPropsEditorBridge.cs - User Properties in Edit Mode.
//
// At runtime properties are read from RuntimeManager. In the editor outside Play Mode it does not exist,
// but the FMOD integration has a separate system for auditioning (EditorUtils.System).
// This script plugs it into the FmodUserProps helper, which then works
// in gizmos, OnValidate, inspectors and editor windows.

using System.Collections.Generic;
using FMODUnity;
using UnityEditor;

namespace SilentCorner.FmodUserProps.EditorTools
{
    [InitializeOnLoad]
    public static class FmodUserPropsEditorBridge
    {
        private static readonly Dictionary<string, UserProp> Empty = new Dictionary<string, UserProp>();

        static FmodUserPropsEditorBridge()
        {
            FmodUserProps.EditModeProvider = GetAll;
        }

        public static IReadOnlyDictionary<string, UserProp> GetAll(EventReference eventRef)
        {
            return eventRef.IsNull ? Empty : GetAll(eventRef.Guid);
        }

        // No cache: banks are rebuilt often in the editor, and reading costs next to nothing.
        public static Dictionary<string, UserProp> GetAll(FMOD.GUID guid)
        {
            if (!EditorUtils.PreviewBanksLoaded)
            {
                EditorUtils.LoadPreviewBanks();
            }

            FMOD.Studio.EventDescription description;
            if (EditorUtils.System.getEventByID(guid, out description) != FMOD.RESULT.OK)
            {
                return Empty;
            }
            return FmodUserProps.Read(description);
        }
    }
}
