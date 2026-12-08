# CONTEXT — Obenseuer Co-op, форк под производительность

Файл для сохранения контекста при переносе работ в чистую ветку.
История изменений по шагам — в [CHANGELOG.md](CHANGELOG.md). Здесь — состояние, решения и что делать дальше.

Дата среза: 08.12.2026.

---

## 1. Что это за ветка и зачем

База: `axewoo/Obenseuer-Coop`, ветка `fixes-game-0.5.19` (zip, SHA-256 `C03D3241215C53891941130512EEBBB374B1145AC4CCE51078E860622C647F7C`).

Задача была: кооп в Obenseuer тормозит — 14–19 FPS в тенементе против 60–90 в ванили.
Итог: причина найдена и устранена, FPS 55–66. Подробности — CHANGELOG.

В эту ветку имеет смысл тащить:
- `CHANGELOG.md`, `CONTEXT.md` (этот файл);
- правки `ObenseuerCoop.csproj` + `NuGet.config` (иначе не собирается на чистой машине);
- профилировщик: `Plugin.cs` (агрегирующий `Lap`, `ProfReport`, `GUI`-счётчик) и `SteamProfiler.cs`.

Не тащить: конфиги из `BepInEx\config` (это состояние машины, а не код) и `bin/obj`.

---

## 2. Окружение этой машины

| Что | Где |
|---|---|
| Игра | `C:\Program Files (x86)\Steam\steamapps\common\Obenseuer` (0.5.19, buildid 26404221, BepInEx 5.4.23.6) |
| Исходники мода | `C:\Users\mnesk\obenseuer-coop\src\Obenseuer-Coop-fixes-game-0.5.19` |
| .NET SDK 8.0.428 | `C:\Users\mnesk\dotnet` (dotnet-install в профиль, без админа) |
| ILSpy CLI 8.2 | `C:\Users\mnesk\.dotnet\tools\ilspycmd.exe` |
| Декомпиляция SpacewarLink | `C:\Users\mnesk\obenseuer-coop\decomp\spacewarlink\SpacewarLink.decompiled.cs` |
| Бэкап DLL репака | `C:\Users\mnesk\obenseuer-coop\ObenseuerCoop.BepInEx5.repack.bak` |
| Бэкап сейвов | `D:\_Obenseuer_saves_backup` (896 МБ, 1461 файл) |
| Сборка для напарника | `Obenseuer-Co-op-fix.zip` (333 КБ) |

`git` на машине **не установлен** — ветку создавать через GitHub (веб-загрузка) или поставить git отдельно.

---

## 3. Что сейчас стоит в игре

| Файл | Состояние | Зачем |
|---|---|---|
| `BepInEx\plugins\ObenseuerCoop\ObenseuerCoop.BepInEx5.dll` | наша сборка 0.12.2 (861 184 Б) | профилировщик + совпадение версии с напарником |
| `BepInEx\config\obenseuer.coop.spacewar.cfg` | `ShowStatus = false` | **сам фикс**: убирает `FindObjectsOfType` из кадра |
| `BepInEx\plugins\SpacewarLink\SteamFix.ini` | `Overlay = false`, атрибут read-only | SteamFix64.dll перезаписывает файл при старте |
| `BepInEx\plugins\SpacewarLink\SpacewarLink.dll` | включён | AppID 480, без него Family Sharing не пускает вторую копию |
| `BepInEx\plugins\SpacewarLink\SteamFix64.dll` | на месте, не тронут | нативный SteamFix |

Откат: `RESTORE_REPACK.cmd` (вернуть DLL репака), вернуть конфиги из `*.bak`.

---

## 4. Сборка

```
C:\Users\mnesk\dotnet\dotnet.exe build ObenseuerCoop.csproj -c Release ^
  -p:Loader=BepInEx5 -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Obenseuer"
```
Выход: `bin\be5\ObenseuerCoop.BepInEx5.dll`.

Три правки, без которых не собирается (детали в CHANGELOG §2.1):
1. `NuGet.config` с nuget.org (глобальный конфиг пуст).
2. `BepInEx.BaseLib`/`HarmonyX` заменить на прямые ссылки на `$(BepInExCore)\BepInEx.dll` и `0Harmony.dll`.
3. `NoStdLib=false`, `DisableImplicitFrameworkReferences=false`, убрать явные `mscorlib`/`netstandard`/`System`/`System.Core` — иначе CS1069 на `Queue<T>` из-за type forwarder в Unity-`System.dll`.

---

## 5. Как мерить

- **FPS**: MSI Afterburner, разделяемая память `MAHMSharedMemory` (датчики `Framerate`, `Frametime`, `GPU usage`, `CPU usage`). Читается из PowerShell через P/Invoke — скрипты в `default-workspace` (`vanilla_sampler.ps1` и др.).
- **Профиль мода**: `BepInEx\logs\obenseuer.coop.log`, строки
  `prof: window 10s | frames N | gc0 N | GUI X ms in N calls | RunCallbacks X ms in N calls | <тики>`.
- **Важно**: `runInBackground = false` — в фоне игра не рендерит, FPS 0. Мерить только когда окно в фокусе.
- **A/B**: переименовать плагин `X.dll` → `X.dll.off`, перезапустить игру.

---

## 6. Решения и отброшенные варианты

| Вариант | Итог |
|---|---|
| `SteamAppId=480` в окружении вместо SteamFix | **не работает**: «Steam is not ready», у аккаунта нет лицензии на Spacewar |
| Отключить SteamFix/SpacewarLink | **нельзя**: Family Sharing не пустит вторую копию |
| Оверлей Steam как причина | **нет**: 17,1 FPS и с `Overlay=false`, и без |
| Кооп-мод как причина | **нет**: без него 18,6 FPS |
| ObenseuerCore/WebUi как причина | **нет**: без них 19,1 FPS |
| Голый BepInEx | **70,6 FPS** → сузило до SpacewarLink |
| Goldberg-эмулятор | не понадобился |
| `FindObjectsOfType` в `OnGUI` | **причина**, устранена через `ShowStatus=false` |

---

## 7. Открытые задачи

1. **Пересобрать `SpacewarLink.dll`** из декомпилированного исходника: кэшировать ссылку на `SteamManager` вместо `FindObjectsOfType` в `ManagerReady()`/`EnsureManager()`. Уберёт подхват раз в 5 секунд и позволит отдать фикс как плагин, а не как «положи файл в config».
2. **Решить судьбу профилировщика** в релизе: оставить (диагностика, ~2,4 мс/кадр на тики были и так) или вырезать.
3. **Железо**: вторая планка 16 ГБ (сейчас один канал 2666) — даст запас, в ванили лёгкие сцены шли 145 FPS против 60–90 в главной локации.
4. **Отдать в coop-anything**: `games/obenseuer/README.md` + запись в `data/directory.yaml` (QA level: automated-нет, player reports-да).
5. **Проверить с напарником**: лобби, синхронизация, одинаковые ли DLL у обоих.

---

## 8. Полезные ссылки

- coop-anything: `https://github.com/cranebeaker/coop-anything` (AGENTS.md, playbook)
- исходный мод: `https://github.com/axewoo/Obenseuer-Coop` (ветка `fixes-game-0.5.19`)
- фреймворк мода: `https://github.com/NomadsReach/Obenseuer-Modding-Framework`
