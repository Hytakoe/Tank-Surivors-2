# ScriptsMap — Tank Survivors 2

Карта ключевых C#-скриптов из `Tank Survivors 2/Tank Survivors 2/Assets/Scripts`.

## Core / GameLoop
- `Game/Core/GameBootstrapper.cs` — точка входа, инициализация сервисов, каталога и стартового состояния игры.
- `Game/Core/AppState.cs` — управление глобальным состоянием приложения (ангар, бой, пауза, итоги).
- `Game/Core/RunSessionController.cs` — жизненный цикл боевого забега, таймер, волны, завершение и награды.
- `Game/Core/MidRunEventTypes.cs` — типы, фазы, палитра и HUD-снимок для 3 динамических событий посреди забега.
- `Game/Core/MidRunEventController3D.cs` — изолированный контроллер 3 динамических событий (`DropZone`, `LootCourier`, `OverloadTerminal`) с расписанием, безопасным спавном и полной очисткой.
- `Game/Core/MidRunEventVisualRig.cs` — заранее созданный пулируемый набор процедурных 3D-объектов событий с `MaterialPropertyBlock`.
- `Game/Core/LootCourierTarget3D.cs` — убегающий золотой Дрон-курьер (`ICombatTarget`, `IStatusEffectTarget`) с мировым HP-баром и уклонением от препятствий.
- `Game/Core/EventBus.cs` — шина событий для слабосвязанной коммуникации между системами.
- `Game/Core/GameEvents.cs` — определения игровых событий (урон, лут, повышение уровня, смена состояния).
- `Game/Core/PoolService.cs` — пул объектов для снарядов, врагов, эффектов и пикапов.
- `Game/Core/CombatTargetRegistry.cs` — реестр активных целей на арене для наведения и поиска врагов.
- `Game/Core/SpatialHashGridXZ.cs` — пространственная сетка (XZ) для быстрого поиска ближайших объектов.
- `Game/Core/LocalizationService.cs` — сервис локализации текстов (RU/EN и др.).
- `Game/World/InfiniteBiomeChunkStreamer.cs` — процедурная подгрузка и переработка чанков бесконечной арены.
- `Game/World/TopDownCameraRig3D.cs` — управление 3D-камерой вида сверху и следование за танком.
- `Game/World/ExplosiveObstacle3D.cs` — разрушаемые/взрывные препятствия на арене.
- `Game/World/DestructibleProp.cs` — разрушаемые пропы окружения на арене.
- `Game/World/ObstacleCollisionHelper.cs` — вспомогательная логика коллизий с препятствиями на арене.
- `Game/Dialogue/DialogueDirector.cs` — управление диалоговыми последовательностями и репликами.
- `Game/Dialogue/DialoguePortraitProvider.cs` — провайдер портретов персонажей для диалогов.

## Audio
- `Game/Core/AudioService.cs` — воспроизведение звуковых эффектов (SFX), музыки и управление громкостью.

## Input
- `Game/UI/Common/FloatingJoystick3D.cs` — плавающий экранный джойстик для мобильного и сенсорного управления.
- `Game/Tank/TankMovement3D.cs` — обработка ввода движения (клавиатура/джойстик) и физика перемещения танка.

## Player / Tank
- `Game/Tank/PlayerTankController3D.cs` — главный контроллер танка игрока: здоровье, урон (с учётом позиции источника для щитов Новы), подбор лута и интеграция модулей.
- `Game/Tank/PlayerDroneController3D.cs` — боевой контроллер 5 дронов-помощников (Мира, Кира, Айрис, Нова, Вольта): спавн, орбита/подлёт, уровни 1..5 и способности танка ур. 5 с масштабированием mastery 0..5.
- `Game/Tank/DroneCombatVfxRig.cs` — переиспользуемый Zero-Allocation набор VFX дронов (луч хила, конус огня, пул крио-снарядов, Fresnel-сфера и фронтальная дуга щита, пул молний).
- `Game/Tank/ModularTankAssembler.cs` — сборка 3D-модели танка из корпуса, башни, орудия и скина.
- `Game/Tank/TacticalTurretAnimator3D.cs` — процедурная анимация тактической башни.
- `Game/Tank/WalkerLegAnimator3D.cs` — процедурная анимация ног шагохода.
- `Game/Tank/TankAimAndWeapon3D.cs` — наведение башни на ближайшую цель и автоматическая стрельба.
- `Game/Tank/RunStatsCalculator.cs` — расчёт итоговых характеристик танка с учётом деталей, мета-апгрейдов и карточек.
- `Game/Tank/BuildSynergyEvaluator.cs` — Zero-Allocation оценщик 5 системных синергий сборки (пороги 2/3 и 3/3).
- `Game/Tank/MythicAbilityController3D.cs` — управление мифическими/уникальными способностями танка в бою.
- `Game/Tank/HullTacticalAbilityController3D.cs` — активная тактическая способность класса корпуса (Таранный щит / Сейсмический скачок / Фазовый дэш), защита от препятствий и единая точка учёта урона корпуса.
- `Game/Tank/RunMechanicsController3D.cs` — изолированный боевой контроллер 10 механических карточек левел-апа (Zero-Allocation).
- `Game/Tank/RunMechanicsVfxRig.cs` — пулируемый набор 3D-визуалов для механических карточек (орбитальные клинки, крио-зоны, дуги).
- `Game/Cosmetics/SkinLoadoutService.cs` — выбор и применение косметических скинов танка.

## Enemies
- `Game/Enemies/WaveDirector.cs` — спавн волн врагов, масштабирование сложности и запуск боссов.
- `Game/Enemies/HoverEnemyController3D.cs` — логика движения, атаки, статусов (`Burn`, `Slow`, `Freeze`, `ShockStun`) и получения урона обычных врагов.
- `Game/Enemies/EnemyStatusState.cs` — интерфейс `IStatusEffectTarget` и Zero-Allocation структура статусов врагов/боссов с полным сбросом в пуле.
- `Game/Enemies/EnemyHitFlash.cs` — визуальная вспышка материала врага при получении урона и tint статусов через `MaterialPropertyBlock`.
- `Game/Enemies/EnemyDamageStateVfx.cs` — визуальная индикация повреждений (дым/искры/огонь/крен при <65% и <30% HP) без изменения цвета врага и с очисткой в пуле.
- `Game/Enemies/Bosses/BossController3D.cs` — поведение босса, фазы боя и специальные атаки.
- `Game/Enemies/Bosses/BossCoreWeakpoint3D.cs` — логика уязвимых точек (weakpoints) босса.

## Projectiles / Combat
- `Game/Combat/Projectile3D.cs` — полёт, столкновения и нанесение урона снарядами игрока.
- `Game/Combat/EnemyProjectile3D.cs` — снаряды врагов и боссов.
- `Game/Combat/NewWeaponsCombatRig.cs` — боевой риг новых типов оружия.
- `Game/Combat/NewWeaponsLaserRig.cs` — боевой риг лазерного оружия.
- `Game/Combat/NewWeaponsPlasmaRig.cs` — боевой риг плазменного оружия.
- `Game/Combat/NewWeaponsRocketRig.cs` — боевой риг ракетного оружия.
- `Game/Combat/RailBeam3D.cs` — рельсовый луч (мгновенный линейный урон и визуализация).
- `Game/Combat/Mine3D.cs` — мины на арене, срабатывание по триггеру и взрыв.
- `Game/Combat/Explosion3D.cs` — логика взрыва, урон по радиусу и визуальный эффект.
- `Game/Combat/TelegraphZone3D.cs` — зоны предупреждения (телеграфы) перед атаками врагов/боссов.
- `Game/Combat/ShockwaveRingVfx3D.cs` — визуальный эффект ударной волны.
- `Game/Combat/EnemyDebrisVfx3D.cs` — разлёт обломков при уничтожении врага.
- `Game/Combat/HitSparkPool3D.cs` — пул искр при попадании снарядов.
- `Game/Combat/TrackDustPool3D.cs` — пул эффектов пыли из-под гусениц.
- `Game/Combat/TrackDustVfx3D.cs` — отдельный эффект пыли гусениц.

## UI
- `Game/UI/Common/UIRootController.cs` — корневой контроллер UI, переключение экранов и модальных окон.
- `Game/UI/Common/UIThemeConfig.cs` — конфигурация цветов, шрифтов и стилей интерфейса.
- `Game/UI/Common/UITypography.cs` — единая шкала типографики из 4 констант (`Title`, `Subtitle`, `Body`, `Caption`).
- `Game/UI/Common/PartIconProvider.cs` — провайдер иконок деталей танка.
- `Game/UI/Common/UpgradeIconProvider.cs` — провайдер иконок карточек улучшений.
- `Game/UI/Common/SafeAreaFitter.cs` — адаптация UI под вырезы экрана (Safe Area).
- `Game/UI/Common/BeveledBorder.cs` — процедурная/графическая рамка со скошенными углами для UI.
- `Game/UI/Common/ToastNotificationView.cs` — всплывающие уведомления (тосты).
- `Game/UI/Common/AchievementToastView.cs` — всплывающее уведомление о получении достижения.
- `Game/UI/Hangar/HangarScreenView.cs` — экран ангара: выбор уровня, старт боя, магазин и улучшения.
- `Game/UI/Hangar/DronesModalView.cs` — модальное окно управления, экипировки и прокачки дронов.
- `Game/UI/Hangar/AchievementsModalView.cs` — модальное окно достижений.
- `Game/UI/Hangar/ChallengesModalView.cs` — модальное окно специальных испытаний.
- `Game/UI/Hangar/DailyRewardsModalView.cs` — модальное окно ежедневных наград.
- `Game/UI/Hangar/DailyContractsModalView.cs` — модальное окно ежедневных боевых контрактов (3 квеста/день UTC + бонусный сундук 3/3).
- `Game/UI/Hangar/CommanderPassModalView.cs` — модальное окно локального Пропуска Командира (20 уровней Free/Premium, авто-скролл, закрытие по `Esc`).
- `Game/UI/Hangar/LeaderboardPreviewPanelView.cs` — панель Лидерборда 2.0 с 3D-превью сборки танка.
- `Game/UI/Hangar/TitlePickerOverlayView.cs` — оверлей выбора титула игрока.
- `Game/UI/Hangar/FeatureUnlockBannerView.cs` — процедурное модальное уведомление «Новая возможность открыта!» в ангаре.
- `Game/UI/Hud/BattleHudView.cs` — боевой HUD: HP, опыт, уровень, таймер, счётчик убийств, кнопка тактической способности корпуса, бейдж серии убийств (`Kill Streak`) и виджет динамических событий.
- `Game/UI/Hud/MidRunEventHudModule.cs` — компактный статус-виджет динамических событий и экранный указатель (off-screen arrow) на `char[]` без аллокаций.
- `Game/UI/Hud/HullAbilityIconFactory.cs` — кэширующий процедурный генератор 64x64 иконок тактических способностей корпусов для HUD.
- `Game/UI/Modals/LevelUpCardsModalView.cs` — окно выбора карточек улучшений при повышении уровня.
- `Game/UI/Modals/PartComparisonModalView.cs` — окно сравнения найденной детали танка с текущей.
- `Game/UI/Modals/PauseModalView.cs` — меню паузы в бою.
- `Game/UI/Modals/RunResultModalView.cs` — экран результатов забега (победа/поражение, награды).
- `Game/UI/Modals/SkillTreeModalView.cs` — модальное окно дерева навыков (`SkillTree`).
- `Game/UI/Modals/DialogueOverlayView.cs` — оверлей диалогов.
- `Game/UI/Modals/TutorialOverlayView.cs` — оверлей обучения.

## Upgrades / Inventory / Meta
- `Game/Meta/DroneService.cs` — мета-сервис боевых дронов: синхронизация, разблокировка, экипировка, прокачка уровней 1..5 и mastery 0..5 за Осколки.
- `Game/Meta/AchievementCatalog.cs` — каталог достижений.
- `Game/Meta/AchievementService.cs` — сервис отслеживания прогресса и выдачи наград за достижения.
- `Game/Meta/DailyRewardService.cs` — сервис ежедневных наград.
- `Game/Meta/DailyContractService.cs` — сервис ежедневных боевых контрактов (умный фильтр пула, Zero-Allocation учёт, бонусный сундук 3/3, хук для Пропуска Командира).
- `Game/Meta/CommanderPassService.cs` — сервис локального Пропуска Командира (20 уровней, Free/Premium дорожки, битовые маски, интеграция с контрактами и боем).
- `Game/Meta/SkillTreeService.cs` — сервис дерева навыков (`SkillTree`) и их прокачки.
- `Game/Meta/SpecialChallengeService.cs` — сервис специальных испытаний.
- `Game/Meta/LeaderboardTankPreview3D.cs` — 3D-превью сборки танка для Лидерборда 2.0.
- `Game/Meta/HangarUpgradeService.cs` — покупка и прокачка мета-улучшений в ангаре.
- `Game/Meta/LevelProgressionService.cs` — прогрессия уровней, разблокировка локаций и наград.
- `Game/Meta/FeatureUnlockService.cs` — единый реестр (`GameFeatureId`) и сервис поэтапной разблокировки возможностей, хуков дронов и уведомлений.
- `Game/Meta/TestDriveService.cs` — сервис «Тест-драйв» перед боем за RV (лимит 2/сутки по UTC, временное Mythic-орудие / дрон ур. 5 / 3D-скин + Эпик-корпус строго в RAM с гарантированной очисткой).
- `Game/Meta/HangarPodiumController3D.cs` — управление 3D-подиумом танка в ангаре (вращение, показ).
- `Game/Meta/HangarEnvironmentAnimator.cs` — лёгкая фоновая анимация окружения 3D-ангара.
- `Game/Loot/LootPartCrate3D.cs` — ящики с деталями танка, выпадающие на арене.
- `Game/Loot/SimplePickup3D.cs` — подбираемые предметы (опыт, монеты, аптечки).
- `Game/Shop/YandexShopService.cs` — внутриигровой магазин и покупки (включая интеграцию с Яндексом).
- `Game/Data/GameCatalogDatabase.cs` — центральная база данных ScriptableObject-каталогов игры.
- `Game/Data/Enums/GameEnums.cs` — перечисления (типы деталей, редкость, статы, состояния).
- `Game/Data/Common/LocalizedAndStats.cs` — базовые структуры локализованных строк и модификаторов статов.
- `Game/Data/Parts/TankPartData.cs` — базовые данные детали танка.
- `Game/Data/Parts/TankHullData.cs` — данные корпуса танка.
- `Game/Data/Parts/TankTurretData.cs` — данные башни танка.
- `Game/Data/Parts/TankWeaponData.cs` — данные орудия танка.
- `Game/Data/Upgrades/MetaUpgradeData.cs` — данные мета-улучшений ангара.
- `Game/Data/Upgrades/UpgradeCardData.cs` — данные боевых карточек выбора при левел-апе.
- `Game/Data/Cosmetics/TankSkinData.cs` — данные скинов танка.
- `Game/Data/Enemies/EnemyArchetypeData.cs` — архетипы обычных врагов.
- `Game/Data/Enemies/BossEncounterData.cs` — конфигурации боссов.
- `Game/Data/Levels/LevelConfigData.cs` — конфигурации уровней и волн.
- `Game/Data/Levels/LevelWaveConfig.cs` — ScriptableObject-конфигурация фаз волн, весов врагов, лимитов WebGL и таймингов боссов.
- `Game/Data/Levels/BiomeVisualConfigData.cs` — визуальные настройки биомов.
- `Game/Data/Dialogue/CharacterProfileData.cs` — профили персонажей для диалогов.
- `Game/Data/Dialogue/DialogueSequenceData.cs` — данные диалоговых сцен.
- `Game/Data/Drones/DroneData.cs` — ScriptableObject-данные боевого дрона.
- `Game/Data/Shop/ShopProductData.cs` — описания товаров магазина.

## YG2 / Saves
- `Game/Platform/IPlatformService.cs` — интерфейс платформенного сервиса (сейвы, реклама, лидерборды).
- `Game/Platform/YandexPlatformService.cs` — реализация `IPlatformService` поверх PluginYG2 (Яндекс Игры).
- `Game/Platform/LeaderboardExtraDataHelper.cs` — сериализация и разбор доп. данных сборки танка для Лидерборда 2.0.
- `Game/Platform/SavesYG_TS2.cs` — структура сохранений игрока для YG2 (прогресс, инвентарь, валюта, настройки).

## Editor
- `Assets/Editor/DronesCatalogSetupEditor.cs` — Editor-скрипт настройки каталога дронов.
- `Assets/Editor/NewHullsCatalogSetupEditor.cs` — Editor-скрипт настройки каталога новых корпусов.
- `Assets/Editor/NewTurretsCatalogSetupEditor.cs` — Editor-скрипт настройки каталога новых башен.
- `Assets/Editor/NewWeaponsCatalogSetupEditor.cs` — Editor-скрипт настройки каталога новых орудий.
- `Game/Editor/TS2CombatPrefabsBuilder.cs` — сборщик боевых префабов.
- `Game/Editor/TS2ContentGenerator.cs` — генератор контента и ScriptableObject-ассетов проекта.
- `Game/Editor/TS2SceneBuilder.cs` — сборщик игровых сцен.
- `Game/Editor/HangarEnvironmentSetup.cs` — Editor-скрипт настройки окружения 3D-ангара.

## WebGL
- Отдельных WebGL-специфичных скриптов в `Assets/Scripts` нет; интеграция с WebGL и браузерной платформой выполняется через `YandexPlatformService.cs` и `YandexShopService.cs` (PluginYG2).
