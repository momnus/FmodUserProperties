# Unit voice lines for the audio table: Piper TTS, voice ru_RU-denis-medium (CC0 dataset).
# File name = audio table key: <voice_prefix>_<action>_<number>.
#
# Usage: python make_voice_piper.py <python with piper-tts installed> <.onnx model> <audio table folder>
#   pip install piper-tts   (tested on 1.9.2; the old 2023 piper.exe crashes on this model)
#   model: https://huggingface.co/rhasspy/piper-voices/tree/main/ru/ru_RU/denis/medium
# Requires ffmpeg in PATH (resampling 22.05 kHz -> 48 kHz, mono, 16-bit).
import os
import subprocess
import sys
import tempfile

piper_python, model, out_dir = sys.argv[1], sys.argv[2], sys.argv[3]
lang = sys.argv[4] if len(sys.argv) > 4 else "ru"   # "en": same keys, English lines (voice en_US-ljspeech-medium)

LINES_RU = {
    "knight_select_01": "Слушаю, милорд.",
    "knight_select_02": "К бою готов.",
    "knight_move_01": "Выдвигаюсь.",
    "knight_move_02": "Будет исполнено.",
    "knight_attack_01": "За короля!",
    "archer_select_01": "Лучник на месте.",
    "archer_select_02": "Тетива натянута.",
    "archer_move_01": "Меняю позицию.",
    "archer_attack_01": "Цель вижу.",
    "herald_alert_01": "Нашу базу атакуют!",
    "herald_win_01": "Победа за нами!",
}
LINES_EN = {
    "knight_select_01": "At your command, my lord.",
    "knight_select_02": "Ready for battle.",
    "knight_move_01": "Moving out.",
    "knight_move_02": "It will be done.",
    "knight_attack_01": "For the king!",
    "archer_select_01": "Archer in position.",
    "archer_select_02": "Bow is drawn.",
    "archer_move_01": "Changing position.",
    "archer_attack_01": "Target in sight.",
    "herald_alert_01": "Our base is under attack!",
    "herald_win_01": "Victory is ours!",
}
LINES = LINES_EN if lang == "en" else LINES_RU
# One voice for everyone, told apart by tempo: the knight is slower, the archer is faster.
LENGTH_SCALE = {"knight": "1.15", "archer": "0.9", "herald": "1.0"}

os.makedirs(out_dir, exist_ok=True)
for key, text in LINES.items():
    raw = os.path.join(tempfile.gettempdir(), key + "_22k.wav")
    text_file = os.path.join(tempfile.gettempdir(), key + ".txt")
    with open(text_file, "w", encoding="utf-8") as f:
        f.write(text)
    subprocess.run(
        [piper_python, "-m", "piper", "-m", model, "-i", text_file, "-f", raw,
         "--length-scale", LENGTH_SCALE[key.split("_")[0]]],
        check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    os.remove(text_file)
    subprocess.run(
        ["ffmpeg", "-y", "-loglevel", "error", "-i", raw, "-ar", "48000", "-ac", "1", "-c:a", "pcm_s16le",
         os.path.join(out_dir, key + ".wav")], check=True)
    os.remove(raw)
    print(key)
