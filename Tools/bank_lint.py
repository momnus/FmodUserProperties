#!/usr/bin/env python3
# bank_lint.py - validates User Properties directly in built FMOD banks, no engine needed.
# Silent Corner, MIT.
#
# Why: run it in CI after the bank build. The script loads the banks through the FMOD Studio API
# (only fmod.dll + fmodstudio.dll from FMOD Engine are needed), reads the User Properties
# of every event and checks them against a schema: required keys, types, forbidden values
# (e.g. status=placeholder must not ship in a release).
#
# Usage:
#   python bank_lint.py <bank folder> <api folder from FMOD Engine> <schema.json> [--dump]
# Example:
#   python bank_lint.py Build/Desktop "C:/Program Files/FMOD SoundSystem/FMOD Studio API Windows/api" user_props_schema.json
#
# Exit code: 0 - all good, 1 - violations found, 2 - failed to load FMOD or the banks.

import ctypes
import glob
import json
import os
import re
import sys


class _Value(ctypes.Union):
    _fields_ = [("intvalue", ctypes.c_int), ("boolvalue", ctypes.c_int),
                ("floatvalue", ctypes.c_float), ("stringvalue", ctypes.c_char_p)]


class UserProperty(ctypes.Structure):
    _anonymous_ = ("u",)
    _fields_ = [("name", ctypes.c_char_p), ("type", ctypes.c_int), ("u", _Value)]


FMOD_OUTPUTTYPE_NOSOUND = 2
TYPE_STRING = 3


def header_version(api_dir):
    text = open(os.path.join(api_dir, "core", "inc", "fmod_common.h"), encoding="utf-8", errors="ignore").read()
    return int(re.search(r"#define\s+FMOD_VERSION\s+(0x[0-9a-fA-F]+)", text).group(1), 16)


def load_all(banks_dir, api_dir):
    """Returns {event path: {property name: value (float or str)}}."""
    os.add_dll_directory(os.path.join(api_dir, "core", "lib", "x64"))
    os.add_dll_directory(os.path.join(api_dir, "studio", "lib", "x64"))
    core = ctypes.CDLL("fmod.dll")
    studio = ctypes.CDLL("fmodstudio.dll")

    system = ctypes.c_void_p()
    if studio.FMOD_Studio_System_Create(ctypes.byref(system), header_version(api_dir)) != 0:
        raise RuntimeError("FMOD_Studio_System_Create failed (header version does not match the dll?)")
    core_system = ctypes.c_void_p()
    studio.FMOD_Studio_System_GetCoreSystem(system, ctypes.byref(core_system))
    core.FMOD_System_SetOutput(core_system, FMOD_OUTPUTTYPE_NOSOUND)  # no audio device needed
    if studio.FMOD_Studio_System_Initialize(system, 32, 0, 0, None) != 0:
        raise RuntimeError("FMOD_Studio_System_Initialize failed")

    files = sorted(glob.glob(os.path.join(banks_dir, "*.bank")))
    if not files:
        raise RuntimeError("no .bank files in " + banks_dir)
    # strings bank first, so the events have paths
    files.sort(key=lambda f: 0 if f.endswith(".strings.bank") else 1)

    result = {}
    for file in files:
        bank = ctypes.c_void_p()
        r = studio.FMOD_Studio_System_LoadBankFile(system, file.encode("utf-8"), 0, ctypes.byref(bank))
        if r != 0:
            raise RuntimeError(f"failed to load {file}: FMOD_RESULT {r}")
        count = ctypes.c_int()
        studio.FMOD_Studio_Bank_GetEventCount(bank, ctypes.byref(count))
        events = (ctypes.c_void_p * max(count.value, 1))()
        studio.FMOD_Studio_Bank_GetEventList(bank, events, count.value, ctypes.byref(count))
        for i in range(count.value):
            description = ctypes.c_void_p(events[i])
            buf = ctypes.create_string_buffer(512)
            studio.FMOD_Studio_EventDescription_GetPath(description, buf, 512, None)
            path = buf.value.decode("utf-8")
            if not path.startswith("event:/"):
                continue
            n = ctypes.c_int()
            studio.FMOD_Studio_EventDescription_GetUserPropertyCount(description, ctypes.byref(n))
            props = {}
            for k in range(n.value):
                p = UserProperty()
                studio.FMOD_Studio_EventDescription_GetUserPropertyByIndex(description, k, ctypes.byref(p))
                # FMOD Studio only creates FLOAT and STRING; INTEGER / BOOLEAN are converted to a number
                if p.type == TYPE_STRING:
                    props[p.name.decode("utf-8")] = p.stringvalue.decode("utf-8")
                elif p.type == 2:
                    props[p.name.decode("utf-8")] = float(p.floatvalue)
                else:
                    props[p.name.decode("utf-8")] = float(p.intvalue)
            result[path] = props
    studio.FMOD_Studio_System_Release(system)
    return result


def lint(events, schema):
    problems = []
    for path in sorted(events):
        props = events[path]
        lower = {k.lower(): k for k in props}
        for rule in schema.get("rules", []):
            if not path.startswith(rule["path_prefix"]):
                continue
            for key, kind in rule.get("required", {}).items():
                if key not in props:
                    if key.lower() in lower:
                        problems.append(f"{path}: '{lower[key.lower()]}' has different letter case, expected '{key}' (FMOD name lookup is case-sensitive)")
                    else:
                        problems.append(f"{path}: missing property '{key}'")
                elif kind == "number" and not isinstance(props[key], float):
                    problems.append(f"{path}: '{key}' must be a number, the bank has the string \"{props[key]}\"")
                elif kind == "string" and isinstance(props[key], float):
                    problems.append(f"{path}: '{key}' must be a string, the bank has the number {props[key]:g}")
        for key, bad_values in schema.get("forbidden_values", {}).items():
            if key in props and str(props[key]) in bad_values:
                problems.append(f"{path}: {key}={props[key]} is forbidden by the schema")
    return problems


def main():
    if len(sys.argv) < 4:
        print(__doc__ or "usage: bank_lint.py <banks> <api> <schema.json> [--dump]")
        return 2
    try:
        events = load_all(sys.argv[1], sys.argv[2])
    except Exception as error:  # noqa: BLE001 - CI needs a readable message
        print("ERROR:", error)
        return 2
    schema = json.load(open(sys.argv[3], encoding="utf-8"))

    if "--dump" in sys.argv:
        for path in sorted(events):
            print(path)
            for key in sorted(events[path]):
                value = events[path][key]
                print(f"    {key} = {value:g}" if isinstance(value, float) else f"    {key} = \"{value}\"")

    problems = lint(events, schema)
    with_props = sum(1 for p in events.values() if p)
    print(f"Events: {len(events)}, with user properties: {with_props}, problems: {len(problems)}")
    for line in problems:
        print("  " + line)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
