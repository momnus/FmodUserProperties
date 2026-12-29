# Adds to Metadata/AudioFile the properties that FMOD Studio did not save
# when importing from a script that ran while the project was loading.
import os
import re
import sys
import wave

root = sys.argv[1]
d = os.path.join(root, "Metadata", "AudioFile")
folder_id = sys.argv[2]
for f in os.listdir(d):
    p = os.path.join(d, f)
    s = open(p, encoding="utf-8").read()
    if "masterAssetFolder" in s:
        continue
    m = re.search(r"<value>([^<]*[.]wav)</value>", s)
    if not m:
        print("skip (no wav)", f)
        continue
    name = m.group(1)
    w = wave.open(os.path.join(root, "Assets", name))
    length = w.getnframes() / w.getframerate()
    add = (
        '\t\t<property name="frequencyInKHz">\n\t\t\t<value>%d</value>\n\t\t</property>\n'
        '\t\t<property name="channelCount">\n\t\t\t<value>%d</value>\n\t\t</property>\n'
        '\t\t<property name="length">\n\t\t\t<value>%r</value>\n\t\t</property>\n'
        '\t\t<relationship name="masterAssetFolder">\n\t\t\t<destination>%s</destination>\n\t\t</relationship>\n'
        "\t</object>"
    ) % (w.getframerate() // 1000, w.getnchannels(), length, folder_id)
    s = s.replace("\t</object>", add, 1)
    open(p, "w", encoding="utf-8", newline="\n").write(s)
    print("patched", name, length)
