# CHANGELOG — Obenseuer Co-op (форк)

История форка: исправление производительности мода Obenseuer Co-op 0.12.2 и меню конфига по Esc.
Ветка-основа: `axewoo/Obenseuer-Coop`, `fixes-game-0.5.19`.
Дата работ: 08.12.2026. Машина: Ryzen 5 4500, RX 6650 XT 8 ГБ, 16 ГБ DDR4-2666 (один канал), Windows 11, игра 0.5.19 (buildid 26404221).

---

## Инструкция для агентов (обязательна)

Прочитал этот файл — дальше работай только так. Инструкция рассчитана на любой компьютер: пути не хардкодятся, а находятся по месту. Конкретные пути машины владельца — только примеры (см. §2).

1. **Найди корень репозитория.** `git rev-parse --show-toplevel` или папка, где лежит этот `CHANGELOG.md` рядом с `ObenseuerCoop.csproj`. Все команды ниже — из неё.
2. **Проверь инструменты.**
   - `git --version`. Если git нет: Windows — `C:\Program Files\Git\cmd\git.exe`, `C:\Users\<user>\git\cmd\git.exe`; Linux/macOS — пакетный менеджер.
   - `dotnet --version` (нужен .NET SDK 8). Если SDK нет — `dotnet-install.ps1` (Windows) или `dotnet-install.sh` (Linux) в профиль, без админа.
3. **Найди игру.** Сборка ссылается на DLL игры, без неё проект не соберётся. Порядок: `-p:GameDir=...` → переменная `OBENSEUER_DIR` → `GameDir.user.props` в корне репо → стандартные библиотеки Steam. Папки библиотек перечислены в `steamapps\libraryfolders.vdf` (строки `"path"`), игра лежит в `<library>\steamapps\common\Obenseuer`. На Linux/Proton — `~/.local/share/Steam/steamapps/common/Obenseuer` (сборка там не проверялась).
4. **Собери.** `dotnet build ObenseuerCoop.csproj -c Release -p:Loader=BepInEx5 -p:GameDir="<game dir>"`. Для BepInEx 6 — без `-p:Loader`. Нужно 0 ошибок и 0 предупреждений.
5. **Проверь в игре, а не только сборкой.** Скопируй DLL в `<game>\BepInEx\plugins\ObenseuerCoop\`, запусти `Obenseuer.exe` (Steam должен быть запущен), дойди до затронутого места и посмотри `<game>\BepInEx\logs\obenseuer.coop.log` на исключения. Для UI — скриншот окна. Если игры или Steam на машине нет — честно напиши, что проверена только сборка, не выдавай это за тест и не пушь поведенческие изменения.
6. **Сверь версию игры.** Ветка рассчитана на 0.5.19 (buildid 26404221). На другой версии сначала убедись, что мод грузится и хуки встали, и укажи версию игры в записи.
7. **Запиши изменение в этот файл:** дата, что, зачем, как проверено (машина, версия игры), что применяется в реальном времени, что требует рестарта или перезахода.
8. **Обнови README.md**, если поменялись установка, клавиши или поведение.
9. **Запушь.** `git pull --rebase`, затем `git add`, `git commit`, `git push origin main`.
   - На машине владельца remote — `git@github-obenseuer:mnesky537-byte/Obenseuer-Coop.git`: ключ `~/.ssh/obenseuer_deploy` и хост `github-obenseuer` уже прописаны в `~/.ssh/config`, возиться с ключами не нужно.
   - На другой машине используй свои учётные данные (HTTPS-токен или свой SSH-ключ) либо открой PR. Чужой deploy key не копируй, не коммить и не пересылай.
10. **Не коммить** `bin/`, `obj/`, `BepInEx/config`, сейвы, скриншоты и тестовые логи. Не пушь без теста. Поднимай `Plugin.Version`, если меняется совместимость лобби.

---

## Обновление 09.12.2026 — меню конфига по Esc

**Что сделано.** В игре по Esc, когда открыто меню паузы, слева сверху появляется панель `CO-OP CONFIG`. В ней восемь настроек: Send look, Timer speed, Players on map, Clock snap, Clock smooth, Mirror puppet, Debug lines, Debug verbose. Наведение на строку показывает пояснение. Изменения сразу пишутся в `BepInEx\config\obenseuer.coop.cfg`.

**Меняется ли в реальном времени.** Да, всё, что есть в панели, применяется на месте — без перезахода в лобби, мир или игру.

| Строка | Ключ | Где читается | Реальное время |
|---|---|---|---|
| Send look | `Coop/SendLook` | `AppearanceSync.Tick`, `Plugin.Mirror` | да, панель сразу выставляет `AppearanceSync.Enabled` |
| Timer speed | `Co-op/TimerSpeed` | `TimerScale.Tick` у хоста | да у хоста; гостю значение приходит от хоста |
| Players on map | `Map/ShowOtherPlayers` | `CoopMap.Tick` | да |
| Clock snap | `General/ClockSnapMinutes` | `WorldSync.Tick` | да, панель обновляет `WorldSync.SnapMinutes` |
| Clock smooth | `General/ClockSmoothSeconds` | `WorldSync.Tick` | да, панель обновляет `WorldSync.SmoothSeconds` |
| Mirror puppet | `General/DebugMirrorPuppet` | `Plugin.Update` | да |
| Debug lines | `Debug/Enabled` | `CoopDebug` на каждой записи | да (F10 тоже) |
| Debug verbose | `Debug/Verbose` | `CoopDebug` на каждой записи | да |

Вне панели остаются только клавиши мода (F7/F8, регистрируются при старте) и self-check-флаги `Debug/*SelfCheck` — им нужен рестарт. Перезаход в лобби не нужен ни одной настройке панели.

**Проверено.** Сборка BepInEx 5 — 0 ошибок. Панель отрисована в игре поверх меню паузы (скриншот окна), переключение строки пишет `coop: config Mirror puppet = off` в лог и значение в cfg. Тултипы собраны тем же путём, что и панель; отдельный скриншот наведения не снят.

**Файлы.** `CoopConfigPanel.cs` (новый), `CoopUi.cs` (вызов в паузе), `Plugin.cs` (записи конфига вынесены в `internal static`), `CoopMap.cs`, `CoopDebug.cs`, `TimerScale.cs` (доступ к записям), `CoopPlayersPanel.cs` (`DrawBox` и `Fill` стали `internal`).

---

## Обновление 09.12.2026 — диалоги над головами

**Что сделано.** Когда кто-то говорит с NPC, фраза из диалогового окна появляется над головой говорящего: реплика NPC — над NPC, выбранный игроком ответ — над игроком. Пропуск фразы (continue) убирает её и над головой. Текст рисуется в screen-space оверлее поверх всего, поэтому его не перекрывают ни предметы, ни головы; строка живёт, пока зритель в 10 м от говорящего. До 3 м размер постоянный, дальше уменьшается по дистанции. Шрифт — Erika Ormig из `BepInEx\plugins\ObenseuerCoop\fonts\Erika Ormig.ttf`; если файла нет — шрифт диалогового окна игры. Цвет белый с принудительно включённой чёрной обводкой 0.18 (`OUTLINE_ON` на отдельном материале).

**Позиция.** Игра при старте диалога наводит камеру на `InteractableTalk.lookAtTarget` (это передаётся в `GameController.ControlsDisabledMove`). В своём диалоге строка ставится от центра экрана, потому что камера уже смотрит в эту точку. Чужие диалоги используют тот же `lookAtTarget` NPC — он есть в сцене у каждого клиента, поэтому другой игрок видит строку на том же месте над головой. Если `lookAtTarget` нет — головная кость, затем скины, затем фиксированное смещение.

**Сеть.** Канал `dlg`: `L|n|...` — реплика NPC, `L|p|...` — ответ игрока, `X|...` — очистка. Хост рассылает всем, гость отправляет хосту, хост пересылает остальным. Показывается только в той же локации; в другой локации текст не появляется.

**Проверено.** В игре: Pera Harju (сидит) и Ulrik Takala (стоит) — положение и размер подтверждены, яркость подобрана. Ошибка «у одного NPC диалог не грузится» оказалась не багом: текст был за пределами обзора камеры с той точки.

**Файлы.** `DialogLines.cs` (новый), `Plugin.cs` (install, канал, тик, смена сцены), `ObenseuerCoop.csproj` (ссылка на `UnityEngine.TextCoreFontEngineModule`, копирование `fonts`), `.gitignore`, `fonts/README.md`.

---

## 0. Кратко

| | До | После |
|---|---|---|
| FPS в тенементе (кооп, хостинг) | **14–19** | **55–66** |
| FPS в главной локации | 60–90 (ваниль) | 60–90 |
| GPU | 12–21 % (простаивала) | 53–63 % |
| Время кадра | 62 мс | 13–16 мс |

**Причина лагов:** плагин `SpacewarLink` в своём `OnGUI()` каждый кадр (точнее, дважды — Layout и Repaint) вызывал `Object.FindObjectsOfType(typeof(SteamManager))`, то есть полный обход всех объектов сцены. В тенементе это стоило ~50 мс на кадр.

**Исправление:** `ShowStatus = false` в `BepInEx\config\obenseuer.coop.spacewar.cfg` — статусная строка, а вместе с ней и обход сцены, убраны из кадра.

---

## 1. Хронология

### 1.1. Исходная жалоба
В коопе 14–19 FPS в тенементе; у напарника-хоста после загрузки — 60–70. Репак FreeTP: BepInEx 5.4.23.6 + Obenseuer Co-op 0.12.2 + Modding Framework 0.12.1 + SpacewarLink (AppID 480).

### 1.2. Первые замеры (гость, 16:02)
- Меню 51,8–55,1 FPS; мир 16,0–18,5 FPS (54–62 мс/кадр), пики до 127 с при загрузке зон.
- GPU 30–45 %, CPU по ядрам 76–93 % (среднее 25–52 %), RAM свободно 0,5 ГБ, commit 29,8/32,9 ГБ, page faults 114–570/с, диск 0,1 %.
- Вывод: не GPU. Упор в память (один канал 16 ГБ) и главный поток.

### 1.3. Первый тюнинг (16:20)
В `obenseuer.coop.cfg` выставлены `SyncScale = 2`, `FixedDeltaTime = 0.0333`, `PerfLogSeconds = 30`, `SendLook = false`. Меню 52→67 FPS, но мир остался 16–18. Ручки репака не помогли.

### 1.4. Соло с модом (16:35)
Intro 57,5 FPS; Interior Start 40,4; тенемент 24,4 → 8,4 → 2,2 (ступор 30,4 с) → 13,6.
Значит мод не единственная причина — но и не он виноват в основном провале.

### 1.5. Ваниль (16:42, BepInEx отключён)
Главная локация 60–90 FPS, лёгкие сцены до 145, GPU 76–86 %, private 7,1–7,9 ГБ.

### 1.6. Профилировщик (17:05, наша сборка из исходников)
Добавлены агрегирующие `Lap()`-метрики + `GUI`, `gc0`, `frames`, позже `RunCallbacks`.

```
prof: window 10s | frames 215 | gc0 0 | GUI 2.1 ms in 430 calls |
  TickBuild 211.2 | WorldSync 63.1 | LiquidSync 52.6 | AnimalSync 33.8 | ...
```
Тики мода — 5–7 % кадра, GUI 1–5 мс за 10 с, GC почти нет. То есть внутри мода тормозов нет.

### 1.7. A/B-тесты (17:14–17:25)

| Конфигурация | FPS | GPU |
|---|---|---|
| Ваниль (без BepInEx) | 60–90 | 76–86 % |
| BepInEx + Core + WebUi + Coop + Spacewar | 14–19 | 12 % |
| BepInEx + Core + WebUi + Spacewar (без Coop) | 18,6 | 21 % |
| BepInEx + Spacewar (без Coop и фреймворка) | 19,1 | 21 % |
| **BepInEx без всех плагинов** | **70,6** | 63 % |

Сужено до SpacewarLink.

### 1.8. Разбор SpacewarLink
`steam_appid.txt` = 480, но `SteamAppId=480` в окружении не работает: Steam отвечает «is not ready» (нет лицензии на Spacewar). Значит нужен SteamFix — и он остаётся.

Плагин `SpacewarLink.dll` (17 КБ) декомпилирован ILSpy. В `OnGUI()`:

```csharp
GUI.Label(..., "SteamManager ready: " + (ManagerReady() ? "yes" : "no") + ...);

private bool ManagerReady()
{
    Object[] array = Object.FindObjectsOfType(tManager);  // полный обход сцены
    ...
}
```

`OnGUI` вызывается минимум дважды за кадр → два обхода сцены за кадр.

### 1.9. Исправление и результат (17:41)
`ShowStatus = false` → 616 кадров за 10 с = **61 FPS** в тенементе, `RunCallbacks` 0,018 мс на вызов (нативный SteamFix ни при чём).

---

## 2. Изменения

### 2.1. Сборка мода (воспроизводимость)

`ObenseuerCoop.csproj` / `NuGet.config`:

1. **NuGet.config** рядом с csproj: добавлен `nuget.org` (глобальный конфиг пуст).
2. **BepInEx5-ветка** ссылалась на пакеты `BepInEx.BaseLib` и `HarmonyX` — их нет на nuget.org (они на nuget.bepinex.dev). Заменено на прямые ссылки:
   ```xml
   <Reference Include="BepInEx"><HintPath>$(BepInExCore)/BepInEx.dll</HintPath></Reference>
   <Reference Include="0Harmony"><HintPath>$(BepInExCore)/0Harmony.dll</HintPath></Reference>
   ```
3. **`NoStdLib=true` + Unity-mscorlib ломают Roslyn**: `System.Collections.Generic.Queue<T>` объявлен в Unity-`System.dll` как type forwarder, цель не находится (CS1069). Решение: `NoStdLib=false`, `DisableImplicitFrameworkReferences=false`, убраны явные ссылки на `mscorlib`, `netstandard`, `System`, `System.Core` — BCL берётся из net472 reference assemblies SDK.

Сборка:
```
dotnet build ObenseuerCoop.csproj -c Release -p:Loader=BepInEx5 ^
  -p:GameDir="<game dir>"
```
Выход: `bin\be5\ObenseuerCoop.BepInEx5.dll` (839 КБ, против 849 КБ у репака — разница в патчах репака).

### 2.2. Профилировщик (диагностика)

`Plugin.cs`:
- `Lap()` теперь копит суммы по каждому тику (раньше писал только если тик дольше 250 мс).
- `ProfReport()` раз в 10 с пишет строку `prof: window 10s | frames N | gc0 N | GUI X ms in N calls | RunCallbacks X ms in N calls | <тики>`.
- `OnGUI` обёрнут в Stopwatch (счётчик `GUI`).

`SteamProfiler.cs` (новый файл):
- Harmony-патч на `Steamworks.SteamAPI.RunCallbacks` (тип в `Assembly-CSharp-firstpass.dll`), суммарное время за окно.

Всё это — только диагностика, в релизной ветке можно оставить (стоимость — один Stopwatch на тик, они и так были).

### 2.3. Фикс производительности

`BepInEx\config\obenseuer.coop.spacewar.cfg`:
```ini
[Spacewar]
ShowStatus = false
```
Убирает `OnGUI`-статус и `FindObjectsOfType` из кадра. Сам SteamFix (AppID 480) не затрагивается — Family Sharing и лобби работают как раньше.

`BepInEx\plugins\SpacewarLink\SteamFix.ini`:
```ini
[Misc]
Overlay = false
```
На FPS почти не влияет (проверено: 17,1 FPS и с ним, и без), но оверлей в игре не нужен. Важно: `SteamFix64.dll` перезаписывает этот ini при запуске — чтобы значение удержалось, файлу нужен атрибут read-only.

### 2.4. Мод-конфиг (из репака, оставлено)

`obenseuer.coop.cfg`: `SyncScale = 2`, `FixedDeltaTime = 0.0333`, `PerfLogSeconds = 30`, `SendLook = false`.
Эти ручки есть только в сборке репака; в апстриме их нет. На фоне найденной причины эффект небольшой (меню 52→67 FPS), но вреда нет.

---

## 3. Замеры после исправления

```
[frame 6192] frames 616 | gc0 0 | GUI 4.2 ms in 1232 calls | RunCallbacks 22.3 ms in 1232 calls
  TickBuild 646.6 | WorldSync 207.6 | LiquidSync 127.0 | FreeRoam 89.9 | QuestHost 77.6 | ...
```
616 кадров за 10 с = **61 FPS**; тики мода ~2,4 мс на кадр (15 % кадра 16 мс).
В лёгких сценах — 107–118 FPS.

---

## 4. Что осталось

1. **`EnsureManager` раз в 5 секунд** делает такой же `FindObjectsOfType` — короткий подхват. Лечится пересборкой `SpacewarLink.dll` из декомпилированного исходника с кэшированием ссылки на SteamManager.
2. **Тики мода ~2,4 мс/кадр** — `TickBuild` самый дорогой. При 60 FPS это уже не критично.
3. **Железо**: 16 ГБ одним каналом — тесно; вторая планка даст запас (в ванили разница 60–90 против 145 в лёгких сценах).
4. **Загрузка зон** у гостя 30–120 с — архитектурное свойство мода, не регрессия.

---

## 5. Артефакты

- Сборка для напарника: `Obenseuer-Co-op-fix.zip` (333 КБ, SHA-256 `7634909B5EB079923038EABCD18999E57C9F5CBAF3BDF07D6EB3883865D48C8A`):
  - `BepInEx/plugins/ObenseuerCoop/ObenseuerCoop.BepInEx5.dll`
  - `BepInEx/config/obenseuer.coop.spacewar.cfg`
  - `BepInEx/plugins/SpacewarLink/SteamFix.ini`
  - `ЧИТАЙ_МЕНЯ.txt`
- Заметки по сборке и тестам: `NOTES.md`.
- Декомпилированный плагин: `decomp/spacewarlink/SpacewarLink.decompiled.cs`.
