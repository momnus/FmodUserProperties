(function () {
    var log = [];
    try {
        var m = studio.project.model;
        var ws = studio.project.workspace;
        // Set both to absolute paths on your machine before running:
        // SRC - folder with the wav files made by make_audio.py / make_audio2.py (keep the trailing slash),
        // VOICE_DIR - the VoiceTable folder of this FMOD Studio project.
        var SRC = "D:/userprops-demo/src_audio/";
        var VOICE_DIR = "D:/userprops-demo/FmodProject/VoiceTable";

        m.Event.findInstances().forEach(function (e) { studio.project.deleteObject(e); });
        m.EventFolder.findInstances().forEach(function (f) { if (f.id !== ws.masterEventFolder.id) { studio.project.deleteObject(f); } });
        m.AudioTable.findInstances().forEach(function (t) { studio.project.deleteObject(t); });
        m.AudioFile.findInstances().forEach(function (a) { studio.project.deleteObject(a); });
        m.Bank.findInstances().forEach(function (b) { if (b.name !== "Master Bank") { studio.project.deleteObject(b); } });
        m.ParameterPreset.findInstances().forEach(function (p) { studio.project.deleteObject(p); });
        log.push("cleaned");

        function makeBank(name) { var b = studio.project.create("Bank"); b.name = name; b.folder = ws.masterBankFolder; return b; }
        function makeFolder(name) { var f = studio.project.create("EventFolder"); f.name = name; f.folder = ws.masterEventFolder; return f; }
        function setProps(e, props) {
            for (var key in props) {
                var p = studio.project.create("UserProperty");
                p.key = key; p.value = props[key];
                e.relationships.userProperties.add(p);
            }
        }
        function makeEvent(folder, name, bank) {
            var e = studio.project.create("Event");
            e.name = name; e.folder = folder;
            e.relationships.banks.add(bank);
            return e;
        }
        function addLoop(e, file) {
            var asset = studio.project.importAudioFile(SRC + file);
            var track = e.addGroupTrack();
            var sound = track.addSound(e.timeline, "SingleSound", 0, asset.length);
            sound.audioFile = asset;
            e.addMarkerTrack().addRegion(0, asset.length, "Loop", studio.project.regionLoopMode.Looping);
            return track;
        }

        var bMusic = makeBank("Music"), bVO = makeBank("VO"), bAmb = makeBank("Ambience"), bTest = makeBank("Test");
        var fMusic = makeFolder("Music"), fVO = makeFolder("VO"), fAmb = makeFolder("Ambience"), fTest = makeFolder("Test");

        var e;
        e = makeEvent(fMusic, "NightRun", bMusic); addLoop(e, "music_night_run.wav");
        setProps(e, { bpm: 128, beats_per_bar: 4, key: "Am", title: "Night Run", artist: "Silent Corner" });
        e = makeEvent(fMusic, "SlowDawn", bMusic); addLoop(e, "music_slow_dawn.wav");
        setProps(e, { bpm: 90, beats_per_bar: 3, key: "Dm", title: "Slow Dawn", artist: "Silent Corner" });
        log.push("music ok");

        var table = studio.project.create("AudioTable");
        table.name = "VoiceTable";
        table.sourceDirectory = VOICE_DIR;
        table.includeSubDirectories = false;
        table.isLocalized = false;
        try { table.folder = ws.masterAssetFolder; } catch (ex1) { log.push("table.folder: " + ex1); }
        try { bVO.audioTable = table; } catch (ex2) { log.push("bank.audioTable: " + ex2); }
        log.push("audio table: bank=" + (table.bank ? table.bank.name : "none"));

        function makeVoice(name, props) {
            var ev = makeEvent(fVO, name, bVO);
            var track = ev.addGroupTrack();
            var sound = track.addSound(ev.timeline, "ProgrammerSound", 0, 1);
            sound.name = props.voice_prefix + "_select_01";
            sound.isAsync = true;
            ev.masterTrack.mixerGroup.effectChain.addEffect("SpatialiserEffect");
            setProps(ev, props);
            log.push(ev.getPath() + " props=" + ev.userProperties.length);
        }
        makeVoice("Unit_Knight", { unit_id: 101, voice_group: "unit", voice_prefix: "knight" });
        makeVoice("Unit_Archer", { unit_id: 102, voice_group: "unit", voice_prefix: "archer" });
        makeVoice("Herald", { unit_id: 900, voice_group: "herald", voice_prefix: "herald" });

        function makeAmb(name, file, props, occluded) {
            var ev = makeEvent(fAmb, name, bAmb);
            addLoop(ev, file);
            ev.masterTrack.mixerGroup.effectChain.addEffect("SpatialiserEffect");
            if (occluded) {
                var shared = m.ParameterPreset.findInstances().filter(function (p) { return p.name === "Occlusion"; })[0];
                var param = ev.addGameParameter(shared ? shared : { name: "Occlusion", type: studio.project.parameterType.User, min: 0, max: 1 });
                try {
                    var automator = ev.masterTrack.mixerGroup.addAutomator("volume");
                    var curve = automator.addAutomationCurve(param);
                    curve.addAutomationPoint(0, 0);
                    curve.addAutomationPoint(1, -24);
                    log.push(name + " automation ok");
                } catch (ex3) {
                    var names = ""; for (var k in ev.masterTrack.mixerGroup) { if (typeof ev.masterTrack.mixerGroup[k] === "function") { names += k + " "; } }
                    log.push(name + " automation ERR " + ex3 + " | fn: " + names);
                }
            }
            setProps(ev, props);
            log.push(ev.getPath() + " props=" + ev.userProperties.length);
        }
        makeAmb("Generator", "amb_generator.wav", { occ_rays: 9, occ_radius: 1.5, occ_height: 0.5, occ_lerp: 3 }, true);
        makeAmb("Drip", "amb_drip.wav", { occ_rays: 2, occ_radius: 0.3, occ_lerp: 8 }, true);
        makeAmb("Wind", "amb_generator.wav", {}, false);

        e = makeEvent(fTest, "TypeProbe", bTest);
        var asset = studio.project.importAudioFile(SRC + "impact_wood.wav");
        var tr = e.addGroupTrack(); tr.addSound(e.timeline, "SingleSound", 0, asset.length).audioFile = asset;
        setProps(e, { leading_zero: "0042", flag_text: "true", mixed: "12abc", negative: -3.5, CamelCase: "x" });

        studio.project.save();
        log.push("saved");
    } catch (ex) {
        log.push("ERR " + ex);
    }
    return log.join(" || ");
})();
