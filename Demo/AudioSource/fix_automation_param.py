# Binds the Occlusion volume automation curve to the Occlusion parameter.
# The load-time build script created the curve without its "parameter" relationship,
# so the parameter had no effect on the sound.
import re, sys, glob, os
root = sys.argv[1]
fixed = 0
for path in glob.glob(os.path.join(root, "Metadata", "Event", "*.xml")):
    s = open(path, encoding="utf-8", newline="").read()
    proxy = re.search(r'<object class="ParameterProxy"[^>]*>\s*<relationship name="preset">\s*<destination>(\{[^}]+\})', s)
    if not proxy:
        continue

    def bind(m):
        global fixed
        if 'name="parameter"' in m.group(0):
            return m.group(0)
        fixed += 1
        nl = "\r\n" if "\r\n" in s else "\n"
        return m.group(1) + nl + '\t\t<relationship name="parameter">' + nl + '\t\t\t<destination>' + proxy.group(1) + '</destination>' + nl + '\t\t</relationship>' + m.group(2)

    t = re.sub(r'(<object class="AutomationCurve"[^>]*>)(.*?</object>)', bind, s, flags=re.S)
    if t != s:
        open(path, "w", encoding="utf-8", newline="").write(t)
        print("bound", os.path.basename(path))
print("curves fixed:", fixed)
