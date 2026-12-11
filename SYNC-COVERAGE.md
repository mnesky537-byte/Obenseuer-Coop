# Покрытие синхронизацией — Obenseuer Co-op 0.12.2 (форк `dsh/sync-all`)

Срез: 11.12.2026. Игра: Obenseuer 0.5.19 (buildid 26404221). Ветка: `sync-all`, коммит `c8b0226`.
Метод: декомпиляция `Assembly-CSharp.dll` (ILSpy 8.2) + разбор метаданных через Mono.Cecil + сверка с исходниками мода и с логом запуска игры.
Артефакты аудита лежат рядом с репозиторием: `..\decomp\` (декомпиляция игры, таблицы, разборы) и `..\tools\` (скрипты). Пути ниже даны от корня репозитория.

---

## 1. Коротко

**Как устроен кооп.** Хост загружает свой сейв. Гость не имеет своего мира: он получает от хоста «билет» с файлами мира (`Globals`, файл сцены, `Dialogue`, `info`, `worldid`), мод вырезает из `Globals` персональные записи игрока и вставляет профиль гостя, после чего гость грузит это как обычный сейв в отдельную папку `Coop`. Дальше мир живёт **двумя независимыми копиями**, а совпадение поддерживают 35 текстовых каналов, гейты на действия гостя и пересинхронизация при входе в локацию.

Отсюда главное следствие: **мир гостя — это снимок сейва хоста на момент передачи**. Всё, что есть в сейве, но не имеет живого канала, с этого момента расходится; расхождение лечится только перезаходом в локацию (или F4 для четырёх подсистем).

**Цифры.**

| Метрика | Значение |
|---|---|
| Каналов синхронизации | 35 (33 в `Wire.Channel` + `look` + `world`) |
| Подсистем с полным набором файлов `Host/Guest/Wire` | 13 (build, container, craft, elevator, item, prison, quest, sauna, shop, slot, talk, train, vend) |
| Файлов исходников мода | 186 |
| Типов игры, объявляющих `Interact()`, на которые ставится страж | 72: **49** обрабатываются кем-то, **7** намеренно локальные, **15** не синхронизированы, **1** не классифицирован (`PowerMeter`) |
| Savable-типов (всё, что попадает в сейв) кроме интерактивов | 149, из них **95** мод не упоминает вообще |
| Доменов, синхронизированных по существу (§3) | 28 |
| Доменов, синхронизированных частично (§4) | 23 |
| Групп несинхронизированного (§5) | 7 |

**Что синхронизировано хорошо:** часы, дата, погода и ускорение времени; строительство и мебель; предметы на полу и подбор; контейнеры с блокировкой; двери, замки и однорежимный свет; жидкости по лизингу; запуск крафта и питание станций; магазины на `BaseShop`; слот-машины; сауна; квесты (снимок + правки целей); право на диалог и Lua-переменные диалогов; позиции NPC и животных; добыча ресурсов, урон и разрушение; динамит; смерть и респавн; движение поезда и лифт; свободное перемещение по локациям.

**Что не синхронизировано и это заметно в игре:**

1. **Почта и посылки** — `MailController`, `Mailbox` (гостю закрыт), `ParcelLocker`, `InteractableComputer` (компьютер показывает почту), `RandommailSender`. Письма у клиентов расходятся, забрать их гость не может.
2. **Состояние NPC** — `NPCInfo` (спит/мёртв/разговаривает), `NPCDirector` (расписание, переходы между локациями, время в локации), `RelationshipController` (отношения), `NPCManager` (кто вообще есть в локации). Позиции едут, состояния — нет: NPC у хоста и гостя уходят в разные локации и в разные активности.
3. **Состояние игрока в реальном времени** — здоровье, голод/жажда, усталость, психика, зависимости, болезни, алкоголь/грибы, розыск (`Crime`), руки (`PlayerHandItems`). Всё это per-player, хост узнаёт цифры только из блоба профиля раз в 60 с и никуда их не применяет. Следствие: союзник не видит, что вы умираете; PvP невозможен физически (урон игрока идёт через `PlayerStatsHealth.Damage`, а `CombatSync` патчит только `IDamageReceiver`).
4. **Логический граф мира** — `Relay` (376 вызовов `triggerOutputs` в коде игры), `logic_state`, `CounterRelay`, `Logic_Sequence`, `logic_branch`, `Logic_math`, `DateRelay`, `Logic_gate`. Мод синхронизирует *эффекты* по доменам (двери, свет, станции), но не сам граф: шлюзы, мультирежимный свет, питание станков и квестовые реле расходятся.
5. **Электрическая сеть и батареи** — `PowerGrid.GridEnabled`/`BaseCapacity`, `PowerGridListener.On`, `BatteryPowerSource`. Синхронизировано только «станция включена / есть питание / топливо».
6. **Экономика за пределами магазинов** — банк (гостю закрыт), счета и `InvoicePaymentMachine`, подписки, `PlayerShopManager` (выручка своего магазина), отель, заправка, арена крыс, `Pajatso`, `CardGameTable`, `InteractableMoney`, `InteractableCashRegister`.
7. **Прогресс и мелочи мира** — `TaskItemsManager` (квестовые предметы), `GlobalState`, `GameObjectStateSave` (видимость объектов), карта и ориентиры, достижения, `FloodGateControl`, `TarpDoor`, `LightTurnOffOnMultiState`, `CraftingUpgrade`, `PersistLocation`.
8. **Квестовые предметы и предметы из мира в руки гостя** — `ParcelLocker`, `RatTrap`, `InteractableFurnitureDisplay`, `InteractableItemRemover`: по умолчанию гость получает предмет у себя локально, у хоста предмет остаётся. Это прямой дубль предметов.

**Три архитектурные причины, а не 30 отдельных багов** (§6, пункты 1-3): логический граф игры не покрыт каналом; нет универсального снимка «состояние сейва» при входе в локацию; персональное состояние уходит только блобом профиля и никем не применяется. Плюс четыре процессные причины (§6, пункты 4-7): гейты вместо синхронизации, маскировка дыр настройкой `AllowRefusedInteract`, односторонние пути и отсутствие обмена между игроками.

---

## 2. Как устроена синхронизация (по коду)

| Механизм | Где | Что делает |
|---|---|---|
| Билет мира | `WorldShip.cs`, `GuestWorld.cs`, `GuestWorld.Splice.cs` | Хост шлёт файлы мира, гость пишет их в `%LocalLow%\Loiste Interactive\Obenseuer\Coop\<id>` и грузит |
| Сплайс `Globals` | `GuestSplice.cs` | Вырезает персональные GUID'ы (`PlayerIdentity`, `PlayerStats`, `Inventory`, `PlayerHandItems`, `Money`, `Crime`, `Backpack/Rucksack/CoolerBag`, `NoteController`, `*SlotController`, `DrunkEffect`, `MushroomEffect`, `OrangeMushroomEffect`, `Tutorial`) и вставляет профиль гостя |
| Профиль гостя | `GuestProfile.cs`, `ProfileStore.cs`, `ProfileStoreFiles.cs`, `ProfileMirror.cs` | Гость собирает свой профиль (блоб) и шлёт хосту; хост хранит его по SteamID и отдаёт при следующем входе |
| Каналы | `Session.cs` + `Session.Register(name, handler)` в `Plugin.cs:159-192` | Текстовые сообщения с разделителем `|`, широковещательные или точечные |
| Авторитет по локации | `FreeRoam.cs` (`IAmAuthority`, `Authority`, `WatchAuthority`) | В локации, где хоста нет, авторитет у находящегося там гостя; часть каналов адресуется авторитету, а не хосту |
| Гейты | `GuestGate.cs`, `GuestGateHooks.cs` (23 точки) | Действие гостя либо форвардится авторитету (запрос/ACK), либо блокируется с уведомлением |
| Страж интерактивов | `InteractableGuard.cs` | Таблица `local` / `handled` / `shared`; патчит `Interact()` каждого типа |
| Пересинхронизация | `Plugin.cs:193-226` (`Events.SceneLoaded`), `ResyncAll.cs` (F4) | ~20 подсистем перезапрашивают снимок при входе в локацию; F4 — строительство, растения, мусор, предметы |

Важная деталь: `GuestRules.AllowRefusedInteract` по умолчанию **включён** (`GuestRules.cs:26`). Поэтому «shared»-интерактивы не блокируются, а **молча выполняются на машине гостя**; в лог пишется одна строка на тип. То есть отсутствие синхронизации не выглядит как ошибка — оно выглядит как расхождение мира через минуту игры.

---

## 3. Что синхронизировано (полностью или по существу)

| Домен | Что именно | Файлы |
|---|---|---|
| Лобби, присутствие, аватары | вход/выход, позиция, поворот, поза, посадка, внешность, чат | `Session.cs`, `Session.Join.cs`, `Puppet.cs`, `PuppetBody.cs`, `PoseSync.cs`, `SitSync.cs`, `AppearanceSync.cs`, `Look.cs`, `CoopChat.cs` |
| Часы, дата, погода | хост ведёт, гость гладит/снапит; своя погода гостя подавляется | `WorldSync.cs`, `WorldHooks.cs`, `TimeSpeed.cs` |
| Ускорение времени | сон (голосование), крафт, ожидание — запросы хосту, он берёт максимум | `TimeSpeed.cs`, `BedVote.cs` |
| Масштаб таймеров процессов | хост задаёт фактор, канал `tcfg` | `TimerScale.cs` |
| Строительство и мебель | постановка, перенос, снятие, чертежи, ключи по GUID | `BuildHost/Guest/Wire/Hooks/Recon/GuestRecon/GuestMove/Gate.cs` |
| Предметы на полу | спавн, подбор, бросок, выдача, перенос между локациями, манифест | `ItemHost*.cs`, `ItemGuest*.cs`, `ItemWire.cs`, `ItemMeta.cs`, `ItemHooks.cs`, `TransferLedger.cs` |
| Контейнеры | содержимое, лизинг «один игрок за раз», откат | `ContainerHost/Guest/Wire/Hooks/Scan*.cs`, `ContainerGuestLock.cs`, `ContainerGuestRevert.cs` |
| Двери, замки, свет | открытие/закрытие, направление, замок, взлом, `LightTurnOffOn` | `DoorSync.cs`, `DoorSyncScan.cs` |
| Жидкости | уровень, тип, мета, лизинг бака | `LiquidSync.cs`, `LiquidSyncLease.cs` |
| Крафт | запуск гостем через хост, очередь, склад, прирост навыка | `CraftHost/Guest/Hooks/Scan/Wire.cs`, `StationState.cs` |
| Питание и топливо станций | вкл/выкл, `powered`, топливо (с глушением тика у гостя) | `PowerSync.cs` |
| Магазины | ассортимент, касса, сделка, деньги мира | `ShopHost/Guest/Trade/Stock/Hooks/Wire.cs` |
| Автоматы | покупка через хост | `VendHost/Guest/Hooks/Wire.cs` |
| Слот-машины | раунды, ставки, выплаты | `SlotHost/Guest/Round/Hooks/Wire.cs` |
| Сауна | включение, температура, пар | `SaunaHost/Guest/Hooks/Wire.cs` |
| Квесты | снимок задач, правки целей гостем, старт только хостом | `QuestHost/Guest/Flow/Start/StartHost/Hooks/Wire.cs` |
| Диалоги | право на диалог (lock), Lua-переменные и поля таблиц, реплики над головой | `TalkHost/Guest/Hooks/Wire.cs`, `DialogueProbe.cs`, `DialogLines.cs` |
| NPC и животные (позиция) | позиция/поворот/скорость анимации, 0.2 с, от авторитета локации | `NpcSync.cs`, `AnimalSync.cs` |
| Добыча, урон, разрушение | ресурсы, лут, `IDamageReceiver.Damage`, `Breakable` | `Harvest.cs`, `CombatSync.cs` |
| Динамит | постановка, снятие, взрыв и повтор эффектов | `DynamiteSync.cs` |
| Поезд (движение) и лифт | скорость, тормоз, сегменты, стрелки; кабина и двери лифта | `TrainHost/Guest/Hooks/Wire.cs`, `ElevatorHost/Guest/Hooks/Wire.cs` |
| Авторитет локации и переходы | кто ведёт локацию, передача сцены при разделении игроков, двери-переходы | `FreeRoam*.cs`, `FreeRoamStore.cs`, `FreeRoamHandoff.cs`, `FreeRoamHold.cs`, `HostTravel.cs` |
| Смерть и респавн | свой экран, F7/F8, авто-возврат, смерть хоста = перезагрузка | `Solo.cs`, `SoloDeath.cs`, `FreeRoamDeath.cs` |
| Кнопки, фонари, замки, радио, ТВ, душ | состояние по GUID, пуш от авторитета | `InteractableSync*.cs`, `InteractableState.cs`, `InteractableStateHooks.cs` |

---

## 4. Что синхронизировано частично

| Система | Что едет | Чего не хватает | Где |
|---|---|---|---|
| Квесты: старт и эффекты целей | старт только хостом, правки целей гостем | гость не стартует квесты; эффекты завершения цели (`CompleteEffects`, награды, флаги) не применяются у гостя; уведомления «Objective Complete»/«Task Finished» только у хоста | `QuestHost.cs:201-261`, `QuestGuest.cs:307-361`, `GuestGateHooks.cs:257-413` |
| Записки | гость→хост | обратного пути нет: прочитанное хостом остаётся у гостя | `NoteSync.cs:42-89` |
| Растения | гость→хост (посадка/сбор) | посадка/сбор хоста гостю не уходят; `ApplyState` (ресинк хост→гость) не вызывается ниоткуда — гость отбрасывает `STATE` по `IsHost` | `FarmSync.cs:53-87`, `:187-191`, `:133-183` |
| Животные | позиция, охота, укус | урон/смерть от авторитета не рассылаются — гость видит животное живым, потом оно исчезает; приручение и разведение локальны | `AnimalSync.cs:69-84`, `:172-181`, `AnimalBreeder.cs:96-181` |
| NPC | позиция и скорость анимации | состояние (`NPCInfo.State`: спит/мёртв), расписание и переходы `NPCDirector`, отношения `RelationshipController`, состав NPC в локации | `NpcSync.cs:45-205` |
| Диалоги: переменные | хост → всем; гость → хосту под lock | поля таблиц от хоста не рассылаются вовсе (`Actor`, `Quest`), деньги/банк/розыск блокируются; приказ NPC из диалога гостя живёт только у гостя | `TalkHost.cs:320-345`, `DialogueProbe.cs:135-139` |
| Двери | всё, кроме мультирежимного света | `LightTurnOffOnMultiState` не подкласс `LightTurnOffOn` → не попадает в скан | `DoorSyncScan.cs:385` |
| Интерактивы | кнопка/фонарь (кроме требующих предмет), состояние от авторитета | `SelectionButton`, `Keypad`, `EditableSign` гостю запрещены; `InteractableRelay` с `requiredItems` гостю недоступен | `InteractableSync.cs:29-31`, `InteractableSyncGuard.cs:102-126` |
| Станции | очередь/склад/прогресс по событиям и раз в 20 с | между пушами гость тикает свой таймер и может «завершить» крафт локально раньше хоста | `CraftHost.cs:334-385`, `StationState.cs:60-93` |
| Жидкости | содержимое и мета | порча/респавн/кипение тикают у обеих копий; автоперелив `Logic_liquidFiller` идёт независимо | `LiquidSync.cs:497-503`, `Logic_liquidFiller.cs:87-91` |
| Магазины | `BaseShop` и касса | `MarketShop`, `Trade`/`TradeSpecial` (лотки NPC) гостю локальны — деньги уходят мимо хоста | `GuestGateHooks.cs:138-142`, `GuestRules.cs:27` |
| Автоматы | покупка | краденые лоты не продаются; ресток глушится | `VendHost.cs:99`, `VendHooks.cs:37-40` |
| Слот-машины | раунды | даблинг гостю запрещён | `SlotHooks.cs:137-150` |
| Сауна | включение/температура | дрова списываются у гостя локально; `SaunaCooling` не синхронизирован | `SaunaGuest.cs:266-292` |
| Тюрьма | камера и изъятое на игрока | срок (`Prison.prisonInSeconds`) — поле мира хоста и сбрасывается при пересборке; арест гостя не блокируется | `PrisonLocal.cs:292-310`, `GuestGateHooks.cs:132-136` |
| Смерть | свой экран и респавн | союзники не видят чужой смерти и состояния «мёртв»; общих правил воскрешения нет | `Solo.cs:132-151` |
| Поезд/лифт | движение, тормоз, сегменты, стрелки, двери лифта | сцепка вагонов, топливо и груз вагона не едут; поезд привязан к `Session.IsHost`, а не к авторитету локации | `TrainHost.cs:24-27`, `TrainWire.cs:42-46`, `InteractableGuard.cs:256,268` |
| Строительство | постановка/снятие/перенос, ключи по GUID | до первого SNAP гость строит локально; куски без GUID получают локальный счётчик `h1…`, который не переживает перезагрузку; скин/alt-префаб мебели гостю не применяется | `BuildHooks.cs:41-44`, `BuildHost.cs:333,357`, `BuildGuest.cs:523-534` |
| Гейт мебели | запертое/неизученное/требует квестовый предмет | только host→guest: изменения гостем до хоста не доходят | `BuildRecon.cs:507-527`, `BuildGuestRecon.cs:322-370` |
| Мета предметов | качество, перк, жидкость, топливо | неизвестные типы и поля молча выпадают; вложенные коллекции запрещены | `ItemMeta.cs:77-81,111-127` |
| Мусор | взятие гостем, состояние кучи | обратного пути нет: взятие хостом не уезжает, у гостя остаётся куча и дубль лута | `TrashSync.cs:44-63,137-187` |
| Тенемент | апгрейды хост→гость | только host→guest: старт апгрейда не рассылается; аренда — только хост | `TenementSync.cs:44-103`, `TenementRentHooks.cs:15-38` |
| Свободное перемещение | сцена гостя-авторитета уезжает хосту | 20 с без HOLD — машина слагает авторитет; нет ответа — берётся сохранённая копия | `FreeRoamHold.cs:53-57`, `FreeRoam.cs:392-399` |

---

## 5. Что не синхронизировано вообще

Сгруппировано по тому, насколько это видно игроку. `[shared]` — тип уже помечен в `InteractableGuard.cs` как несинхронизированный; по умолчанию он не блокируется, а выполняется у гостя локально.

### 5.1. Почта, посылки, компьютеры

| Система | Что происходит сейчас | Где |
|---|---|---|
| `MailController` | письма и посылки приезжают снимком при входе и дальше расходятся; забранное гостем письмо остаётся у хоста | `MailController.cs:203`, `GuestSplice.cs:8-14` |
| `Mailbox` | гостю закрыт полностью | `GuestGateHooks.cs:41`, `GuestGate.cs:26-29` |
| `ParcelLocker` `[shared]` | гость открывает постамат локально, состояние локеров разное | `InteractableGuard.cs:264` |
| `InteractableComputer` `[shared]` | компьютер показывает локальную почту; содержимое экрана не едет | `InteractableGuard.cs:251` |
| `RandommailSender` | случайная почта генерируется на каждой машине по общим часам — разная | `RandommailSender.cs:123-167` |

### 5.2. NPC: состояние, расписание, отношения

| Система | Что происходит сейчас | Где |
|---|---|---|
| `NPCInfo` | `State` (Default/Sleeping/Dead), `talkDisabled`, поза — только на своей машине | `NPCInfo.cs:13-19`, `:409`, `:580-582` |
| `NPCDirector` | `currentActivity`, `currentScene`, `timeInLevel`, переходы между локациями считаются независимо → NPC уходят в разные места | `NPCDirector.cs:245-291` |
| `NPCManager` | кто вообще заспавнен в локации, решает каждая машина | `NPCManager.cs:77-116` |
| `RelationshipController` | подарки/обиды и сдвиги `disposition` остаются там, где шёл диалог | `RelationshipController.cs:17-19`, `:65-84` |
| Поведение после диалога | приказ NPC (follow, уйти, активность) живёт только у гостя и затирается позиционной синхронизацией | `InteractableTalk.cs:348-392`, `NPCController.cs:308-335` |
| `Doctor`, `LegalServicesController` | лечение и юруслуги меняют локальные `Crime`/`Money` гостя, хост не в курсе | `Doctor.cs:12-34`, `LegalServicesController.cs:58-100` |

### 5.3. Игрок: состояние, розыск, сон

| Система | Что происходит сейчас | Где |
|---|---|---|
| `PlayerStats` (здоровье, голод/жажда, усталость, психика, зависимости, болезни, радиация, алкоголь, грибы) | per-player, считается локально; хост узнаёт цифры только из блоба профиля (раз в 60 с) и не применяет | `GuestSplice.cs:10`, `GuestProfile.cs:15,90-95` |
| `PlayerSkill` | локально; хост подставляет присланное число при крафте за гостя | `CraftHooks.cs:166-185` |
| `PlayerHandItems` | руки куклы намеренно пусты — никто не видит, что у другого в руках | `PuppetBody.cs:38,156-172` |
| `Crime`, `TrespassingArea` | розыск и штрафы локальны; снять розыск гость может только отсидкой | `TalkHooks.cs:110-118`, `TrespassingArea.cs:110-200` |
| `SleepEventController` | ночные события (арест, избиение, кража) крутятся на клиенте спящего | `SleepEventController.cs:152-210` |
| `DifficultyController` | сложность хоста приезжает при входе; смена в сессии до гостя не доходит | `Session.cs:228-233` |
| PvP и чужой урон | невозможны: `CombatSync` патчит `IDamageReceiver`, а урон игрока идёт через `PlayerStatsHealth.Damage` | `CombatSync.cs:23-38`, `PlayerStatsHealth.cs:91` |
| `Achievements` | приезжают из `Globals` хоста; триггеры и Steam локальны | `Achievements.cs:58-70` |

### 5.4. Экономика и учреждения

| Система | Что происходит сейчас | Где |
|---|---|---|
| `Bank` (счёт, вклад, кредит, обмен) | гостю закрыт | `GuestGateHooks.cs:42`, `:252-255` |
| `InvoiceController`, `InvoicePaymentMachine` | счёт гасится у гостя, у хоста остаётся и копит `Crime` | `InteractableGuard.cs:266`, `InvoiceController.cs:187` |
| `PlayerSubscriptionsController` | подписки — глобальный сейв хоста, правки гостя теряются | `PlayerSubscriptionsController.cs:42,60` |
| `PlayerShopManager`, `InteractableCashRegister` | выручка и NPC-продажи считаются на каждой машине отдельно | `PlayerShopManager.cs:105-113` |
| `Hotel`, `HotelRoom` | аренда номера, двери, кровати, `reservedDays` — только у гостя | `HotelRoom.cs:81-101` |
| `GasStation`, `FuelPump` | своя цена, свой чек, свой резерв колонки | `GasStation.cs:185-219`, `InteractableGuard.cs:255` |
| `RatFightArena` | ставки и выигрыш локальны | `RatFightArena.cs:224-242` |
| `PajatsoGameplay` `[shared]`, `CardGameTable` `[shared]` | монеты машины уходят в кошелёк гостя | `InteractableGuard.cs:263,253` |
| `InteractableMoney`, `InteractableFurnitureDisplay`, `InteractableItemRemover`, `PutItemSelection`, `RatTrap`, `MinitrainFuelTank`, `CraftingUpgrade` `[shared]` | выполняются у гостя локально: предметы и деньги дублируются | `InteractableGuard.cs:251-268` |
| `MarketShop`, `Trade`/`TradeSpecial`, `InteractableTicketMachine`, `BottleRecycling`, `InteractablePay`, `Phone` | локально у гостя (деньги мимо хоста) или закрыто | `GuestGateHooks.cs:138-142`, `GuestGate.cs:119-128` |

### 5.5. Мир: энергия, логика, вода

| Система | Что происходит сейчас | Где |
|---|---|---|
| `PowerGrid`, `PowerGridListener` | сеть не передаётся: отключение/лимит и выключатели приборов у гостя свои | `PowerSync.cs:61-62,103-107` |
| `BatteryPowerSource` | заряд/разряд и `powering` тикают у каждой копии | `BatteryPowerSource.cs:203-219` |
| `Relay`, `logic_state`, `CounterRelay`, `Logic_Sequence`, `logic_branch`, `Logic_math`, `DateRelay`, `Logic_gate` | граф мира не синхронизирован; эффекты едут только там, где есть свой домен | `Relay.cs:26-29`, `logic_state.cs:69-82` |
| `FloodGateControl` | `currentOpenTime`/`currentCloseTime`/`isBlinking` не передаются | `FloodGateControl.cs:209-345` |
| `TarpDoor` | сам `Door` синхронизирован, брезент — нет | `TarpDoor.cs:32-100` |
| `LightTurnOffOnMultiState` | `currentState` не уезжает | `LightTurnOffOnMultiState.cs:259-288` |
| `Logic_liquidFiller`, `Logic_storage_transfer` | автоперелив идёт в каждой копии | `Logic_liquidFiller.cs:87-91` |
| `GameObjectStateSave` | видимость объектов (двери, заслонки, декор) переключается локально | `GameObjectStateSave.cs:89-93` |
| `GlobalState` | словарь глобальных флагов едет снимком, live-канала нет | `GlobalState.cs:24-85` |

### 5.6. Прогресс, карта, мелочи

| Система | Что происходит сейчас | Где |
|---|---|---|
| `TaskItemsManager` | квестовые предметы только снимком; подбор `CollectibleTaskItem` гостю запрещён | `TaskItemsManager.cs:136-185`, `ItemHooks.cs:9` |
| `MapController`, `LandmarkTrigger` | ориентиры, открытые хостом после входа, до гостя не доходят | `LandmarkTrigger.cs:54-60` |
| `Tutorial` | per-player (вырезан из `Globals`) — по замыслу | `GuestSplice.cs:13` |
| `PersistLocation`, `TriggerMultiple`, `OsratTrigger` | одноразовые триггеры и сохранённые позиции объектов срабатывают/сохраняются у каждого отдельно | `PersistLocation.cs:4-19` |
| `Spawner`, `CharacterSpawner`, `PrefabSpawner`, `AnimalSpawner` | население локаций и лут с респавном у каждого свои (намеренно) | `Spawner.cs:183-288` |
| `Autofarm` | автопосадка гостя перезаписывает грядки хоста, посадка хоста гостю не видна | `Autofarm.cs:89-150`, `FarmSync.cs:58-62` |

### 5.7. Строительство, предметы, транспорт

| Система | Что происходит сейчас | Где |
|---|---|---|
| `FurnitureSurfaceArea` (обои и поверхности) | `SetWallpaper`/`RemoveWallpaper` не синхронизируются, тип не упоминается в моде вовсе | `FurnitureSurfaceArea.cs:147,222` |
| Мебель из других модов | не резолвится у гостя: «Furniture from another mod is not in co-op yet» / «could not be shown» | `BuildHooks.cs:148-152`, `BuildGuest.cs:496-510` |
| Предметы с содержимым (`ItemPackageData.containedItems`, `ItemReceiptData.itemsList`) | посылки и чеки с вложениями не переносятся — мод явно отказывается их синхронизировать | `ItemMeta.cs:111-127` |
| Чертежи, `CollectibleTaskItem`, `FurnitureCollectable`, `WastelandGlow` | подбор гостем запрещён, подбор хостом не транслируется | `ItemHooks.cs:9,97-119` |
| Прямая передача предметов между игроками | механики нет: только выбросить в мир и подобрать; `TransferLedger` работает лишь для магазинных сделок | `TransferLedger.cs:70-137`, `ItemHostGrants.cs:19-61` |
| Сцепка вагонов, топливо поезда, груз вагона, `TrackTrainSpeedRelay` | локально у каждого; в `TrainWire` этих полей нет | `InteractableGuard.cs:256,268`, `MinitrainFuelTank.cs:12`, `MinitrainWagonLoader.cs:58` |

---

## 6. Системные дыры (не «ещё один тип», а причина)

1. **Логический граф игры не покрыт каналом.** `Relay.triggerOutputs` — универсальная точка «в мире что-то произошло» (376 вызовов в коде игры, 10 подклассов `Relay`, состояние в `logic_state`/`CounterRelay`/`Logic_Sequence`). Мод синхронизирует отдельные эффекты (дверь, свет, станция), но не сам граф, поэтому шлюзы, мультирежимный свет, питание станков и квестовые реле расходятся. Один канал `logic` с пушем по GUID реле закрыл бы целый класс расхождений сразу.
2. **Нет универсального снимка «состояние сейва» при входе в локацию.** Точечные ресинки есть у 20 подсистем, но не у почты, NPC, экономики, карты. Универсальный механизм «при входе гость просит у авторитета список изменившихся savable-объектов сцены» (по образцу `BuildGuest.Recon` и `ItemGuestManifest`) снял бы необходимость писать ресинк под каждую подсистему.
3. **Персональное состояние уходит только блобом профиля и никем не применяется.** `GuestProfile` раз в 60 с пишет блоб хосту в файл (`ProfileStore`), но хост его не разбирает: чужого здоровья, инвентаря и рук не видит никто. Нужен маленький live-канал `stats` (HP, нужды, «мёртв», «в тюрьме») — он же даёт основу для общего экрана игроков и для PvP/обыска/торговли между игроками.
4. **Гейты вместо синхронизации.** `GuestGate` честно блокирует недоделанное (банк, телефон, почта, арест, одиночное путешествие) — это одновременно и готовый список задач: каждый `Kind*` в `GuestGate.cs` соответствует отсутствующему каналу.
5. **`AllowRefusedInteract = true` маскирует дыры.** «shared»-интерактивы выполняются у гостя молча; расхождение видно только как «у меня предмет есть, у тебя тоже». Для отладки стоит включать `Guest/AllowRefusedInteract = false` — тогда игра сама скажет, какие типы ещё не покрыты.
6. **Мёртвый код и односторонние пути.** `FarmSync.ApplyState` не вызывается (гость отбрасывает `STATE` по `IsHost`); `GuestGate.KindTravel` не используется; `GuestRules.LocalCleanup` объявлен, но нигде не читается; посадка/сбор растений, записки, мусор, гейт мебели и тенемент синхронизированы только в одну сторону. Это не «не сделано», а «сделано наполовину» — и такие места опаснее отсутствующих: они выглядят работающими и не пишут ошибку в лог.
7. **Обмена между игроками нет как механики.** `TransferLedger` используется только магазинными сделками; прямой передачи предметов или денег между игроками не существует — только выбросить в мир и подобрать. Для коопа это базовая механика, и её отсутствие заметно сразу.

---

## 7. План работ

Приоритеты: **P0** — ломает общий мир и видно в первые минуты; **P1** — заметно при игре в коопе; **P2** — полировка.

| # | Приоритет | Что сделать | Куда встраивать | Зачем |
|---|---|---|---|---|
| 1 | P0 | Канал `logic`: пуш состояния реле по GUID, применение на госте | новый `LogicSync.cs` по образцу `DoorSyncScan.cs:74-91`; состояние — `logic_state.ChangeAndTriggerState`, `CounterRelay.SetCounterValue`, `logic_branch.SetValue` | закрывает шлюзы, мультисвет, питание станков, квестовые реле одним механизмом |
| 2 | P0 | Синхронизация почты: письма, ящик, постамат | `MailController.cs:462-642`, снять блок `GuestGateHooks.cs:247-250`, `ParcelLocker.cs:220-265` → `handled` | гость видит чужую почту и не может её забрать |
| 3 | P0 | Предметы из мира в руки гостя через грант хоста | `ParcelLocker`, `RatTrap`, `InteractableFurnitureDisplay`, `InteractableItemRemover` по образцу `ItemHostGrants.cs`; перевести из `shared` в `handled` | прямой дубль предметов |
| 4 | P0 | Состояние NPC: `State`, расписание, переходы | новый `NpcStateSync` в `NpcSync.cs`; `NPCInfo.ChangeState`, `NPCController.StartActivity/ForceStopActivity`, `NPCDirector` тики | NPC у хоста и гостя уходят в разные локации — самое заметное расхождение |
| 5 | P1 | Канал `stats`: чужое здоровье, смерть, «в тюрьме» | `Plugin.cs:159-192`, патчи `PlayerStatsHealth.Damage`, `Solo.DeathPostfix`; показ в `CoopPlayersPanel` | союзник не видит, что вы умираете |
| 6 | P1 | `GlobalState` и `GameObjectStateSave` live | новый `GlobalWire` на `GlobalState.SetState`; `ChangeState` в `logic`-канал | глобальные флаги хоста и видимость объектов не доходят |
| 7 | P1 | Электросеть и батареи | `PowerSync.cs:103-107,213-217`, хуки `PowerGrid.Toggle`, `PowerGridListener.Toggle`, `BatteryPowerSource` | свет и приборы живут своей жизнью |
| 8 | P1 | Двусторонние растения и записки | убрать `IsGuest`-гейт в `FarmSync.cs:58,76`, вызывать `ApplyState` на госте; обратный путь в `NoteSync.cs` | посадка/сбор хоста не видны гостю, ресинк — мёртвый код |
| 9 | P1 | Мусор в обе стороны | убрать `!Session.IsGuest` из `TrashSync.TakePostfix` (`TrashSync.cs:48`) — хост должен слать `GONE` так же, как гость шлёт `TAKE` | дешёвый фикс: у гостя дубль лута и висящая куча |
| 10 | P1 | Содержимое посылок и чеков | переносить `ItemPackageData.containedItems` и `ItemReceiptData.itemsList` в `ItemMeta` вместо отказа `LosesData` (`ItemMeta.cs:111-127`) | посылки и чеки с вложениями сейчас не переносятся |
| 11 | P1 | Обои и поверхности | канал на `FurnitureSurfaceArea.SetWallpaper`/`RemoveWallpaper` (`FurnitureSurfaceArea.cs:147,222`) | покраска стен не видна второму игроку |
| 12 | P1 | Подбор чертежей и квестовых предметов гостем | снять `CollectibleTaskItem`, `CollectibleRecipe*` из `ItemHooks.Refused` (`ItemHooks.cs:9`) и провести через `ItemHost.Pick` → `TaskItemsManager.AddTaskItem` | гость физически не может выполнить предметные цели |
| 13 | P1 | `TaskItemsManager` live | `TaskItemsManager.cs:136-185` | квестовые предметы только снимком |
| 14 | P1 | Счета и подписки | `InvoiceController.cs:187`, `InvoicePaymentMachine.cs:38` — запрос хосту; либо внести счета в `GuestSplice.RemoveGuids` как персональные | счёт гостя копит розыск у хоста |
| 15 | P1 | `PlayerShopManager` (выручка своего магазина) | `PlayerShopManager.cs:105-113` через хост-авторитет | гость собирает выручку с копии мира в свой кошелёк |
| 16 | P2 | Прямой обмен предметами между игроками | новая команда в `ItemWire` + `TransferLedger` (сейчас только магазины) | базовая механика коопа отсутствует |
| 17 | P2 | Отношения NPC | `RelationshipController` дельты `disposition` | после диалога гостя отношения у хоста не меняются |
| 18 | P2 | Урон/смерть животных от авторитета | `AnimalSync.cs:69-84`, `AnimalStats.Death` | гость видит животное живым, потом оно исчезает |
| 19 | P2 | Скин/alt мебели у гостя | `BuildGuest.cs:523-534` → `FurniturePlaceable.UpdateMeta` | перекраска мебели не видна |
| 20 | P2 | Сцепка, топливо и груз поезда | `TrainWire.cs:42-46`, `TrackTrainInteractableCoupler.cs:12`, `MinitrainFuelTank.cs:12`; заодно перевести поезд с `Session.IsHost` на `FreeRoam.IAmAuthority` | состав и топливо расходятся |
| 21 | P2 | Отель, заправка, арена, `Pajatso`, `CardGameTable` | `HotelRoom.cs:81`, `GasStation.cs:185-219`, `PajatsoGameplay.cs:203` | платные точки расходятся |
| 22 | P2 | Карта и ориентиры | `LandmarkTrigger.cs:54-60` → `MapController.AddLandMark` | открытые хостом ориентиры не видны гостю |
| 23 | P2 | Прогресс станка между пушами | чаще слать `manufacturingProcess.process.remainingInSeconds` либо запретить гостю локальный `FinishProcessing` | гость может «завершить» крафт раньше хоста |

---

## 8. Приложения

### 8.1. Каналы (35)

`look`, `world`, `pose`, `sit`, `build`, `cont`, `profile`, `item`, `train`, `elev`, `talk`, `slot`, `sauna`, `shop`, `quest`, `vend`, `npc`, `animal`, `harvest`, `hit`, `mods`, `chat`, `dlg`, `power`, `dyn`, `liquid`, `door`, `obenseuer.coop.notes`, `obenseuer.coop.farm`, `trash`, `interact`, `craft`, `tcfg`, `tup`, `prison`.

Три имени выбиваются из схемы (`obenseuer.coop.notes`, `obenseuer.coop.farm`, `obenseuer.coop.trash`) — косметика, но при добавлении каналов стоит держать единый стиль.

### 8.2. Полные таблицы

| Файл | Что внутри |
|---|---|
| `..\decomp\interactables.csv` | 86 интерактивных типов (включая тех, кто наследует `Interact()`): статус стража (`handled`/`local`/`shared`), причина, упоминания в моде |
| `..\decomp\savables.csv` | 149 savable-типов кроме интерактивов: базовый тип, файлы мода (пусто = не трогается) |
| `..\decomp\types.tsv` | 3368 типов игры: базовый тип, флаги `savable`/`interactable`, число полей и методов |
| `..\decomp\mod-coverage.csv` | 126 ключевых типов игры × файлы мода, где они упомянуты |
| `..\decomp\audit-player.md`, `audit-npc.md`, `audit-quests.md`, `audit-economy.md`, `audit-world.md`, `audit-build.md` | детальные разборы по доменам с номерами строк |

Одна поправка, чтобы не искать несуществующую дыру: `FurnitureStats` в таблице `savables.csv` выглядит непокрытым, но в 0.5.19 это пустой `[Obsolete]`-класс — синхронизировать в нём нечего, питание мебели ушло в `PowerGrid`.

### 8.3. Как воспроизвести

```powershell
$game = "C:\Program Files (x86)\Steam\steamapps\common\Obenseuer"

# 1. Декомпиляция игры (ILSpy 8.2)
ilspycmd -p -o ..\decomp\game -r "$game\Obenseuer_Data\Managed" "$game\Obenseuer_Data\Managed\Assembly-CSharp.dll"

# 2. Метаданные типов (Mono.Cecil, без загрузки Unity)
dotnet run --project ..\tools\scan -c Release -- "$game\Obenseuer_Data\Managed\Assembly-CSharp.dll" types > ..\decomp\types.tsv

# 3. Классификация интерактивов по таблице стража + покрытие savable-типов
pwsh -File ..\tools\classify.ps1
```

Проверка на живой игре: строка `coop: interact guard patched 15 shared, 7 local, 49 excluded, 0 missing` и `refused 1 unclassified types: PowerMeter` в `BepInEx\logs\obenseuer.coop.log` совпадает со статическим разбором — методика сходится.
