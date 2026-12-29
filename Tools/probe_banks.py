# Reads User Properties straight from the banks through the FMOD Studio API (ctypes).
# Usage: python probe_banks.py <bank folder> <api folder> <version hex, e.g. 0x00020313>
# Checks: value types, name casing, the error code for a missing property, reading without sample data.
import ctypes, os, sys
api = sys.argv[2]
VERSION = int(sys.argv[3], 16)
os.add_dll_directory(api + r"\core\lib\x64"); os.add_dll_directory(api + r"\studio\lib\x64")
core = ctypes.CDLL("fmod.dll"); st = ctypes.CDLL("fmodstudio.dll")
banks = sys.argv[1]

class U(ctypes.Union):
    _fields_ = [("intvalue", ctypes.c_int), ("boolvalue", ctypes.c_int), ("floatvalue", ctypes.c_float), ("stringvalue", ctypes.c_char_p)]
class PROP(ctypes.Structure):
    _anonymous_ = ("u",)
    _fields_ = [("name", ctypes.c_char_p), ("type", ctypes.c_int), ("u", U)]
TYPES = ["INTEGER", "BOOLEAN", "FLOAT", "STRING"]

sys_ = ctypes.c_void_p()
r = st.FMOD_Studio_System_Create(ctypes.byref(sys_), VERSION); assert r == 0, r
print(f"FMOD runtime header version: {VERSION:#010x}")
# FMOD_INIT_NORMAL; the init flags do not matter without an audio device - NOSOUND is set through core
coresys = ctypes.c_void_p(); st.FMOD_Studio_System_GetCoreSystem(sys_, ctypes.byref(coresys))
core.FMOD_System_SetOutput(coresys, 2)  # FMOD_OUTPUTTYPE_NOSOUND
assert st.FMOD_Studio_System_Initialize(sys_, 32, 0, 0, None) == 0
import glob
bank_files = sorted(glob.glob(os.path.join(banks, "*.bank")), key=lambda f: 0 if f.endswith(".strings.bank") else 1)
handles = []
for b in bank_files:
    h = ctypes.c_void_p()
    r = st.FMOD_Studio_System_LoadBankFile(sys_, b.encode("utf-8"), 0, ctypes.byref(h))
    assert r == 0, (b, r)
    handles.append(h)

def all_event_paths():
    paths = []
    for h in handles:
        n = ctypes.c_int(); st.FMOD_Studio_Bank_GetEventCount(h, ctypes.byref(n))
        arr = (ctypes.c_void_p * max(n.value, 1))()
        st.FMOD_Studio_Bank_GetEventList(h, arr, n.value, ctypes.byref(n))
        for i in range(n.value):
            buf = ctypes.create_string_buffer(512)
            st.FMOD_Studio_EventDescription_GetPath(ctypes.c_void_p(arr[i]), buf, 512, None)
            if buf.value.startswith(b"event:/"):
                paths.append(buf.value.decode())
    return sorted(paths)

def desc(path):
    d = ctypes.c_void_p()
    r = st.FMOD_Studio_System_GetEvent(sys_, path.encode(), ctypes.byref(d)); assert r == 0, (path, r)
    return d

def show(p):
    v = {0: p.intvalue, 1: bool(p.boolvalue), 2: round(p.floatvalue, 4), 3: p.stringvalue.decode() if p.type == 3 else None}[p.type]
    return f"{p.name.decode()} : {TYPES[p.type]} = {v!r}"

for path in all_event_paths():
    d = desc(path); n = ctypes.c_int(); st.FMOD_Studio_EventDescription_GetUserPropertyCount(d, ctypes.byref(n))
    state = ctypes.c_int(); st.FMOD_Studio_EventDescription_GetSampleLoadingState(d, ctypes.byref(state))
    print(f"{path}  (properties: {n.value}, sample loading state: {state.value} = {'UNLOADED' if state.value == 1 else state.value})")
    for i in range(n.value):
        p = PROP(); st.FMOD_Studio_EventDescription_GetUserPropertyByIndex(d, i, ctypes.byref(p)); print("    " + show(p))

d = desc("event:/Music/NightRun")
print("\nLookup by name:")
for name in ["bpm", "BPM", "Bpm", "no_such_property"]:
    p = PROP(); r = st.FMOD_Studio_EventDescription_GetUserProperty(d, name.encode(), ctypes.byref(p))
    print(f"    getUserProperty('{name}') -> result {r}" + (f", {show(p)}" if r == 0 else ""))
d = desc("event:/Test/TypeProbe")
for name in ["CamelCase", "camelcase"]:
    p = PROP(); r = st.FMOD_Studio_EventDescription_GetUserProperty(d, name.encode(), ctypes.byref(p))
    print(f"    getUserProperty('{name}') -> result {r}" + (f", {show(p)}" if r == 0 else ""))
st.FMOD_Studio_System_Release(sys_)
