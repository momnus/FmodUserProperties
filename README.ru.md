# FMOD User Properties - примеры для Unity, Unreal Engine и FMOD Studio

[English version](README.md)

Примеры к статье [«User Properties в FMOD: как читать данные ивента в Unity и UE»](https://boosty.to/silentcorner/posts/33e64bed-1b8b-4cb1-b87a-ce0ef0c07067). Лицензия MIT, автор - Silent Corner.

User Properties - пары «имя - значение» (число или строка), которые задаются на ивенте в FMOD Studio
(Event Editor, панель под браузером ивентов -> User Properties), попадают в банк при сборке и читаются из игры через `EventDescription`.

## Состав

| Файл | Что это |
|---|---|
| `Unity/FmodUserProps.cs` | Хелпер: кэш по GUID ивента, `GetFloat` / `GetInt` / `GetBool` / `GetString` / `GetList` / `GetAll`, работа в Edit Mode |
| `Unity/MusicTrackInfo.cs` | Сценарий 1: `bpm`, `beats_per_bar`, `key`, `title`, `artist` до старта трека |
| `Unity/UnitVoice.cs` | Сценарий 2: озвучка юнитов через programmer instrument и audio table; каталог «ID юнита - ивент» по `unit_id`, `voice_group`, `voice_prefix`; число фраз берётся у audio table |
| `Unity/OcclusionProbe.cs` | Сценарий 3: настройки окклюзии на ивент (`use_occlusion`, `occ_rays`, `occ_radius`, `occ_height`, `occ_lerp`), гизмо диска лучей в Edit Mode |
| `Unity/FmodUserPropsDebugOverlay.cs` | Оверлей: играющие ивенты и их свойства (F9), только редактор и development-сборки |
| `Unity/FmodUserPropsKeys.cs` | Проверка клавиш для оверлея и демо: работает и с Input System, и со старым Input Manager |
| `Unity/Editor/FmodUserPropsEditorBridge.cs` | Чтение свойств в Edit Mode через FMOD-систему редактора |
| `Unity/Editor/FmodUserPropsBrowser.cs` | Окно `Tools -> FMOD User Properties -> Browser`: таблица, поиск, проверка схемы, экспорт CSV, режим для CI |
| `Unreal/FMODUserPropsLibrary.h/.cpp` | Blueprint-библиотека: `Get FMOD User Property (Float / String / Bool)`, `Get FMOD User Properties` |
| `Studio/DumpUserProperties.js` | Скрипт FMOD Studio: список всех свойств и проверка обязательных ключей |
| `Studio/SyncDerivedProperties.js` | Скрипт FMOD Studio: сам ставит `use_occlusion` ивентам с параметром `Occlusion` и снимает флаг с остальных |
| `Tools/bank_lint.py` + `user_props_schema.json` | Проверка свойств в собранных банках без движка (для CI) |
| `Tools/probe_banks.py` | Диагностика: типы значений, регистр имён, коды ошибок прямо из банков |
| `Demo/` | Демо-проект FMOD Studio (9 ивентов), исходники демо-сцен Unity и UE, синтез звуков |

## Установка

**Unity.** Скопируйте папку `Unity/` в `Assets/` (подпапка `Editor` должна остаться `Editor`). Нужен FMOD for Unity 2.03.

**Unreal Engine.** Скопируйте оба файла в `Source/<ВашМодуль>/`, добавьте `"FMODStudio"` в `PublicDependencyModuleNames`
в `<ВашМодуль>.Build.cs`, замените `YOURGAME_API` на макрос экспорта вашего модуля.

**FMOD Studio.** Положите оба файла из `Studio/` в папку `Scripts` в корне проекта, выполните `Scripts > Reload`,
откройте `Window > Console` и запустите `Scripts > Dump User Properties` или `Scripts > Sync Derived User Properties`.
Правила проверки - массив `REQUIRED` в начале `DumpUserProperties.js`. Скрипты из папки `Scripts` выполняются и в `fmodstudiocl.exe`.

**CI.** `python Tools/bank_lint.py <папка банков> <папка api из FMOD Engine> Tools/user_props_schema.json`.
Код выхода 1 - схема нарушена. Для Unity то же самое делает
`Unity -batchmode -executeMethod SilentCorner.FmodUserProps.EditorTools.FmodUserPropsBrowser.BatchReport`.

## Что выяснилось на живых банках (FMOD Studio 2.03.09)

- FMOD Studio создаёт только два типа: число (`FLOAT`) и строку (`STRING`). `128` -> FLOAT, `0042` -> FLOAT 42, `true` -> STRING, `12abc` -> STRING.
- `getUserProperty(name)` чувствителен к регистру. Для отсутствующего имени возвращает `FMOD_ERR_EVENT_NOTFOUND` (74).
- Хелперы из этого набора сравнивают имена без учёта регистра.
- Порядок свойств по индексу не совпадает с порядком ввода: сначала числа, потом строки.
- Свойства читаются при состоянии сэмплов `UNLOADED`: sample data не нужна.
- Имена с подчёркиванием (`voice_prefix`) работают.
- Свойства можно создавать скриптом: `studio.project.create("UserProperty")`, поля `key` / `value`, `event.relationships.userProperties.add(...)`.
- Банки 2.03.09 открываются рантаймом 2.04.00.
- В Unity `floatValue()` у строкового свойства молча вернёт `-1`, `stringValue()` у числового - пустую строку.
- Свойства одни на ивент: не на инстанс и не на вариант звука внутри multi-instrument.
- Блок User Properties в интерфейсе 2.03.09 находится под браузером ивентов (рядом с Tags и Notes), а не в правой панели Overview.
- Скрипты из папки `Scripts` проекта выполняются и в `fmodstudiocl.exe`. При выполнении в момент загрузки проекта `studio.project.save()` срабатывает один раз, а `importAudioFile` не записывает длину и формат файла в метаданные.
- В UE флаг запуска `-nosound`, выделенный сервер и коммандлеты отключают рантайм FMOD: свойства там не читаются.
- Свойства уезжают в банках к игрокам: служебные `owner` / `ticket` вычищайте перед релизом.

## Как запустить демо

Архивов три; каждый распаковывается в одну и ту же папку `UserProperties/`, их можно сложить вместе:

- `FMOD-UserProperties-Unity.zip` - `Unity/`, `Demo/Unity/`, готовые банки, `Studio/`, `Tools/`;
- `FMOD-UserProperties-Unreal.zip` - `Unreal/`, `Demo/Unreal/`, готовые банки, `Studio/`, `Tools/`;
- `FMOD-UserProperties-StudioProject.zip` - `Demo/FmodProject/` со звуками и `Demo/AudioSource/`. Нужен, только чтобы менять свойства и пересобирать банки.

В архивах для движков лежат готовые банки с английской озвучкой: `Demo/Banks/Desktop/`. FMOD Studio для запуска демо не нужна,
она понадобится, только если захотите менять свойства и пересобирать банки.

### Unreal Engine 5.5

Понадобится: UE 5.5, Visual Studio 2022 с компонентами для C++ (в проекте есть C++-модуль) и плагин
FMOD for Unreal 2.03 или 2.04 под UE 5.5 (fmod.com -> Download -> FMOD for Unreal). Плагина в архиве нет.

1. Распакуйте плагин так, чтобы появился файл `Demo/Unreal/Plugins/FMODStudio/FMODStudio.uplugin`.
2. Запустите `Demo/Unreal/setup_demo.bat`. Он кладёт библиотеку из `Unreal/` в `Source/UEDemo/` и банки в `Content/FMOD/`.
3. Откройте `Demo/Unreal/UEDemo.uproject`. На вопрос про недостающие модули (Missing modules, rebuild now?) ответьте Yes.
   Первая сборка занимает несколько минут.
4. Редактор откроется на пустом чёрном уровне. Это нормально: в сцене ничего нет, демо рисует всё само после Play.
5. Нажмите Play и один раз кликните внутри окна игры, чтобы оно получило клавиатуру.
6. На экране три блока, все значения в них прочитаны из банков через `UFMODUserPropsLibrary`:
   - MUSIC - паспорт двух треков. `1` и `2` запускают трек, рядом появляется метроном, посчитанный из `bpm` и `beats_per_bar`.
   - UNIT VOICE - `unit_id`, `voice_group`, `voice_prefix` трёх ивентов озвучки.
   - OCCLUSION SETTINGS - настройки окклюзии. `G` и `H` включают и выключают генератор и капли.
   - `0` останавливает всё, `Tab` показывает граничные случаи (имя в другом регистре, нет свойства, не тот тип).
7. Если вместо блоков красная надпись про банки - в `Content/FMOD/` нет банков или плагин не создал ассеты ивентов:
   запустите `setup_demo.bat` ещё раз и перезапустите редактор.

Что ещё посмотреть в редакторе UE:
- ассет ивента `Content/FMOD/Events/Music/NightRun`: внизу секция Event User Properties со всеми значениями;
- в любом Blueprint-графе ноды `Get FMOD User Property (Float / String / Bool)` и `Get FMOD User Properties`.

В UE-демо показано чтение свойств. Реплики через programmer instrument и лучи окклюзии со стеной сделаны в Unity-демо.

### Unity 6

Понадобится: Unity 6 (проверено на 6000.0.61f1) и FMOD for Unity 2.03 (Asset Store или fmod.com).

1. Создайте 3D-проект из любого шаблона (проверено на Universal 3D, он в Unity Hub по умолчанию) и импортируйте FMOD for Unity.
2. В мастере настройки FMOD выберите Single Platform Build и укажите папку `Demo/Banks/Desktop` из архива.
   Если хотите менять свойства - выберите FMOD Studio Project, укажите `Demo/FmodProject/UserPropsDemo.fspro` (архив StudioProject) и соберите банки в FMOD Studio.
3. Создайте папку `Assets/UserPropsDemo`. Скопируйте в неё папку `Unity` из архива под именем `Scripts`,
   а папку `Demo/Unity` под именем `Demo`. Должно получиться `Assets/UserPropsDemo/Scripts/FmodUserProps.cs`
   и `Assets/UserPropsDemo/Demo/DemoDirector.cs`.
4. Меню `Silent Corner -> User Properties Demo -> Build Scene`. Сцена создаётся и открывается сама.
5. Нажмите Play. Сцена показывает по одному сценарию, `Tab` переключает: музыка, озвучка, окклюзия, общий вид, отладочный оверлей.
   Клавиши: `1 / 2` музыка, `Q / W` рыцарь, `E / R` лучник, `T` глашатай, пробел - стена, `G / H` - генератор и капли.
6. Клавиши работают и с пакетом Input System, и со старым Input Manager, настройки проекта менять не нужно.
   Один раз кликните внутри окна Game, чтобы оно получило клавиатуру.

Инструменты редактора (Play Mode не нужен):
- `Tools -> FMOD User Properties -> Browser` - таблица всех ивентов и свойств, поиск, проверка схемы, экспорт в CSV;
- `Silent Corner -> User Properties Demo -> Build Gizmo Scene` - сцена с тремя источниками: выделите их, и Scene view
  покажет сферу окклюзии и числа, прочитанные из банка.

## Демо

`Demo/FmodProject/` - проект FMOD Studio 2.03.09: `event:/Music/NightRun`, `SlowDawn`; `event:/VO/Unit_Knight`, `Unit_Archer`, `Herald`
(programmer instrument + audio table `VoiceTable/` на 11 фраз); `event:/Ambience/Generator`, `Drip` (параметр `Occlusion`), `Wind`; `event:/Test/TypeProbe`.
Звуки синтезированы скриптами `Demo/AudioSource/make_audio.py` и `make_audio2.py`. Реплики сгенерированы в Piper TTS
голосом `ru_RU-denis-medium` (`make_voice_piper.py`). Проект наполнен скриптом `build_project2.js`; после него `fix_audiofile_meta.py` дописывает длину файлов,
а `fix_automation_param.py` привязывает кривую громкости к параметру `Occlusion` (скрипт создаёт её без привязки).

`Demo/Unity/` - `DemoDirector` (сцена: паспорт трека, каталог озвучки и реплики, лучи окклюзии и стена) и запись видео.
Сцена показывает по одному сценарию: `Tab` переключает музыку, озвучку, окклюзию, общий вид и отладочный оверлей
(то же задаёт поле `Part` у компонента или аргумент `-demoPart music|voice|occlusion|all|overlay`).
Клавиши: `1 / 2` музыка, `Q / W` рыцарь, `E / R` лучник, `T` глашатай, пробел - стена, `G / H` - включить и выключить генератор и капли.

`Demo/Unreal/` - `AUserPropsDemoHUD`: после Play показывает свойства, прочитанные через `UFMODUserPropsLibrary`, и запускает ивенты с клавиш. `setup_demo.bat` собирает проект из архива.

`Demo/Unity/Editor/DemoEditorShots.cs` - сцена с гизмо окклюзии для Edit Mode и съёмка окон редактора.

`Demo/Banks/Desktop/` - готовые банки (английская озвучка).

Концепт озвучки юнитов собран на собственных данных; настройки окклюзии на ивент подсмотрены в посте Nikolaj de Haan
про Men in Black: Most Wanted, имена свойств и реализация свои.

## Лицензии звуков в демо

- Музыка, гул и капли синтезированы кодом из этого архива, сторонних семплов нет.
- Реплики: Piper TTS 1.9.2. По умолчанию в проекте английские фразы (`Demo/FmodProject/VoiceTable/`): голос
  `en_US-ljspeech-medium`, датасет LJ Speech в общественном достоянии. Русские лежат рядом в `VoiceTable_ru/` (те же ключи):
  голос `ru_RU-denis-medium`, в карточке модели указан датасет под CC0.
- Сам Piper и его фонемизатор espeak-ng распространяются под GPL-3.0; это лицензия программы, в архив она не входит,
  здесь лежат только сгенерированные WAV.
- Встроенные голоса Windows не используются: явного разрешения Microsoft на распространение таких записей найти не удалось.

## Язык демо

Демо по умолчанию английское: интерфейс сцены и озвучка. Русский вариант: скопировать файлы из `VoiceTable_ru/`
поверх `VoiceTable/`, пересобрать банки и поставить галочку `Russian` у компонента `DemoDirector` (или аргумент `-demoLang ru`).
Комментарии в коде и вывод инструментов - на английском.

## Статус проверки

См. таблицу в конце статьи и `work/demos/fmod-user-properties/` (логи запусков).
