// DumpUserProperties.js - FMOD Studio script: audits User Properties across the whole project.
// Silent Corner, MIT.
//
// Install: put the file into the Scripts folder of the FMOD Studio project
// and run Scripts -> Reload. A "Dump User Properties" item appears in the Scripts menu.
//
// What it does: prints to the console (Window -> Console) every event that has properties
// and, separately, the events that lack the required keys from REQUIRED.
// Properties are typed by hand, so a typo in a name ("bmp" instead of "bpm")
// only shows up in the game. The script catches it before the banks are built.

// Validation rules: event path prefix -> required keys.
// Edit to match your project.
var REQUIRED = [
    { pathPrefix: "event:/Music/", keys: ["bpm", "beats_per_bar"] },
    { pathPrefix: "event:/VO/", keys: ["unit_id", "voice_group", "voice_prefix"] }
];

function dumpUserProperties() {
    var events = studio.project.model.Event.findInstances();
    var withProps = 0;
    var problems = [];
    var lines = [];
    function out(text) { lines.push(text); console.log(text); }

    events.forEach(function (event) {
        var path = event.getPath();
        var found = {};

        if (event.userProperties.length > 0) {
            withProps++;
            out(path);
            event.userProperties.forEach(function (userProperty) {
                found[String(userProperty.key).toLowerCase()] = true;
                out("    " + userProperty.key + " = " + userProperty.value);
            });
        }

        REQUIRED.forEach(function (rule) {
            if (path.indexOf(rule.pathPrefix) !== 0) {
                return;
            }
            rule.keys.forEach(function (key) {
                if (!found[key.toLowerCase()]) {
                    problems.push(path + " - missing '" + key + "'");
                }
            });
        });
    });

    out("---");
    out("Events: " + events.length + ", with user properties: " + withProps);

    if (problems.length > 0) {
        out("Missing required properties (" + problems.length + "):");
        problems.forEach(function (line) {
            out("    " + line);
        });
    } else {
        out("All required properties are in place.");
    }
    return lines.join("\n");
}

studio.menu.addMenuItem({
    name: "Dump User Properties",
    execute: dumpUserProperties
});
