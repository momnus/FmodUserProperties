// SyncDerivedProperties.js - FMOD Studio script: properties that can be computed
// should not be typed by hand. Silent Corner, MIT.
//
// What it does (menu item Scripts -> Sync Derived User Properties):
//   use_occlusion = 1 is set on events that have a parameter named Occlusion.
//   On all other events the property is removed. The game enables raycasts only where
//   the sound designer actually set up occlusion automation.
//
// Run before building the banks. Returns a report string and prints it to the console.

var SYNC_OCCLUSION_PARAMETER = "Occlusion";

function syncFindProperty(event, key) {
    var found = null;
    event.userProperties.forEach(function (p) { if (p.key === key) { found = p; } });
    return found;
}

function syncSetProperty(event, key, value) {
    var property = syncFindProperty(event, key);
    if (property) {
        if (String(property.value) === String(value)) { return false; }
        property.value = value;
        return true;
    }
    property = studio.project.create("UserProperty");
    property.key = key;
    property.value = value;
    event.relationships.userProperties.add(property);
    return true;
}

function syncRemoveProperty(event, key) {
    var property = syncFindProperty(event, key);
    if (!property) { return false; }
    studio.project.deleteObject(property);
    return true;
}

function syncHasParameter(event, name) {
    var has = false;
    event.parameters.forEach(function (proxy) {
        var preset = proxy.preset;
        var owner = preset ? (preset.presetOwner || preset) : null;
        if (owner && owner.name === name) { has = true; }
    });
    return has;
}

function syncDerivedProperties() {
    var changed = 0;
    var report = [];

    studio.project.model.Event.findInstances().forEach(function (event) {
        var path = event.getPath();

        if (syncHasParameter(event, SYNC_OCCLUSION_PARAMETER)) {
            if (syncSetProperty(event, "use_occlusion", 1)) { changed++; report.push(path + ": use_occlusion = 1"); }
        } else if (syncRemoveProperty(event, "use_occlusion")) {
            changed++; report.push(path + ": use_occlusion removed");
        }
    });

    var text = "Sync Derived User Properties: " + changed + " change(s)" + (report.length ? "\n  " + report.join("\n  ") : "");
    console.log(text);
    return text;
}

studio.menu.addMenuItem({
    name: "Sync Derived User Properties",
    execute: syncDerivedProperties
});
