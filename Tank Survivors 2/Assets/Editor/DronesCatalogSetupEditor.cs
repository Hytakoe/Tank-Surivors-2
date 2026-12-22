#if UNITY_EDITOR
using System.Collections.Generic;
using Game.Data;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Создаёт 5 DroneData-ассетов, привязывает FBX из Assets/Models/Drones/
    /// и прописывает их в Assets/Resources/Configs/GameCatalogDatabase.asset.
    /// </summary>
    public static class DronesCatalogSetupEditor
    {
        private const string AssetsFolder = "Assets/Resources/Configs/Drones";
        private const string CatalogPath = "Assets/Resources/Configs/GameCatalogDatabase.asset";
        private const string ModelsFolder = "Assets/Models/Drones/";

        [MenuItem("Tools/TS2/Setup Drones Catalog")]
        public static void SetupDronesCatalog()
        {
            EnsureFolder(AssetsFolder);

            var created = new List<DroneData>(5)
            {
                CreateOrUpdateMira(),
                CreateOrUpdateKira(),
                CreateOrUpdateIris(),
                CreateOrUpdateNova(),
                CreateOrUpdateVolta()
            };

            GameCatalogDatabase catalog = AssetDatabase.LoadAssetAtPath<GameCatalogDatabase>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[SetupDronesCatalog] Catalog not found at {CatalogPath}");
                AssetDatabase.SaveAssets();
                return;
            }

            if (catalog.drones == null)
            {
                catalog.drones = new List<DroneData>();
            }
            catalog.drones.Clear();
            for (int i = 0; i < created.Count; i++)
            {
                if (created[i] != null) catalog.drones.Add(created[i]);
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SetupDronesCatalog] Created/updated {created.Count} drone assets and linked to {CatalogPath}.");
        }

        private static DroneData CreateOrUpdateMira()
        {
            DroneData d = GetOrCreateAsset("Drone_Mira.asset");
            d.id = "drone_mira";
            d.droneType = DroneType.Healer;
            d.unlockType = DroneUnlockType.Starter;
            d.unlockShardCost = 0;
            d.displayName = new LocalizedText("Мира", "Mira", "Mira");
            d.roleTitle = new LocalizedText("Мед-дрон поддержки", "Support Med-Drone", "Destek İyileştirme Dronu");
            d.description = new LocalizedText(
                "Постоянно сканирует корпус танка и восстанавливает прочность в критические моменты.",
                "Continuously scans your tank hull and repairs armor during critical moments.",
                "Tank gövdesini sürekli tarar ve kritik anlarda zırhı onarır.");
            d.abilityName = new LocalizedText("Аварийная регенерация", "Emergency Regeneration", "Acil Yenilenme");
            d.abilityDescription = new LocalizedText(
                "На 5-м уровне усиливает пассивную регенерацию танка и запускает импульс ремонта при низком HP.",
                "At level 5 boosts tank passive regen and triggers a repair pulse at low HP.",
                "5. seviyede tankın pasif yenilenmesini artırır ve düşük HP'de onarım darbesi tetikler.");
            d.modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "Drone_Mira_Healer.fbx");
            d.portraitResourcePath = "Portraits/Drones/Drone_Mira_Portrait";
            d.fullArtResourcePath = "Portraits/Drones/Drone_Mira_Full";
            d.accentColor = new Color(0.55f, 0.95f, 0.25f, 1f); // Лайм
            d.maxLevel = 5;
            d.maxAbilityMasteryLevel = 5;
            d.levelUpgradeShardCosts = new[] { 6, 12, 20, 30 };
            d.masteryUpgradeShardCosts = new[] { 10, 18, 28, 40, 55 };
            d.droneEffectPowerByLevel = new[] { 4.0f, 6.5f, 9.5f, 13.0f, 18.0f };
            d.tankAbilityPowerByMastery = new[] { 1.0f, 1.25f, 1.55f, 1.90f, 2.30f, 2.80f };
            d.victoryLines = new[]
            {
                new LocalizedText(
                    "Мы справились! Прости, я трижды проверила броню... вроде ни одной трещины.",
                    "We made it! Sorry, I checked the armor three times... not a single crack, I think.",
                    "Başardık! Kusura bakma, zırhı üç kez kontrol ettim... tek bir çatlak bile yok sanırım."),
                new LocalizedText(
                    "Пульс реактора в норме! В следующий раз, пожалуйста, не прыгай прямо под залп, ладно?",
                    "Reactor pulse is steady! Next time, please don't drive straight into a volley, okay?",
                    "Reaktör nabzı stabil! Bir dahaki sefere lütfen doğrudan yaylım ateşine girme, olur mu?"),
                new LocalizedText(
                    "Отличная работа, командир! Я уже подготовила запасной ремкомплект на всякий случай.",
                    "Great work, commander! I already packed a spare repair kit just in case.",
                    "Harika iş, komutan! Her ihtimale karşı yedek tamir kitini şimdiden hazırladım."),
                new LocalizedText(
                    "Все показатели идеальны... Ну, почти. Мне просто нужно ещё раз всё откалибровать.",
                    "All readings are perfect... Well, almost. I just need to recalibrate everything once more.",
                    "Tüm değerler mükemmel... Yani neredeyse. Her şeyi bir kez daha kalibre etmem gerek.")
            };
            d.defeatLines = new[]
            {
                new LocalizedText(
                    "Нет, нет, я не успела залатать пробоину... В следующий раз я сработаю точнее, обещаю!",
                    "No, no, I couldn't patch the breach in time... I'll do better next time, I promise!",
                    "Hayır, deliği zamanında kapatamadım... Bir dahaki sefere daha iyi olacağım, söz!"),
                new LocalizedText(
                    "Прости... Если бы я увеличила мощность ремонта ещё на два процента, мы бы выстояли.",
                    "I'm sorry... If I had boosted repair output by just two percent, we would have held.",
                    "Üzgünüm... Onarım gücünü yüzde iki artırsaydım dayanabilirdik."),
                new LocalizedText(
                    "Срочная эвакуация! Я уже пересчитываю схему защиты, чтобы это не повторилось.",
                    "Emergency evac! I'm already recalculating our defense matrix so this won't happen again.",
                    "Acil tahliye! Bunun tekrarlanmaması için savunma şemasını şimdiden yeniden hesaplıyorum."),
                new LocalizedText(
                    "Тяжёлые повреждения... Пожалуйста, дай мне пару минут в ангаре всё исправить.",
                    "Heavy damage... Please give me a few minutes in the hangar to fix everything.",
                    "Ağır hasar... Lütfen hangarda her şeyi düzeltmem için bana birkaç dakika ver.")
            };
            EditorUtility.SetDirty(d);
            return d;
        }

        private static DroneData CreateOrUpdateKira()
        {
            DroneData d = GetOrCreateAsset("Drone_Kira.asset");
            d.id = "drone_kira";
            d.droneType = DroneType.Flamer;
            d.unlockType = DroneUnlockType.Shards;
            d.unlockShardCost = 15;
            d.displayName = new LocalizedText("Кира", "Kira", "Kira");
            d.roleTitle = new LocalizedText("Огнемётный штурмовик", "Flamer Striker", "Alev Taarruz Dronu");
            d.description = new LocalizedText(
                "Сжигает ближайшие волны врагов плазменным потоком и оставляет зоны горения.",
                "Scorches nearby enemy waves with plasma fire and leaves burning zones.",
                "Yakın düşman dalgalarını plazma aleviyle yakar ve yanma alanları bırakır.");
            d.abilityName = new LocalizedText("Зажигательные боеприпасы", "Incendiary Rounds", "Yanıcı Mermiler");
            d.abilityDescription = new LocalizedText(
                "На 5-м уровне снаряды танка поджигают врагов и наносят повышенный урон по горящим целям.",
                "At level 5 tank shells ignite enemies and deal bonus damage to burning targets.",
                "5. seviyede tank mermileri düşmanları tutuşturur ve yanan hedeflere ek hasar verir.");
            d.modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "Drone_Kira_Flamer.fbx");
            d.portraitResourcePath = "Portraits/Drones/Drone_Kira_Portrait";
            d.fullArtResourcePath = "Portraits/Drones/Drone_Kira_Full";
            d.accentColor = new Color(1.00f, 0.50f, 0.14f, 1f); // Оранж
            d.maxLevel = 5;
            d.maxAbilityMasteryLevel = 5;
            d.levelUpgradeShardCosts = new[] { 8, 14, 22, 32 };
            d.masteryUpgradeShardCosts = new[] { 12, 20, 30, 42, 58 };
            d.droneEffectPowerByLevel = new[] { 12.0f, 18.0f, 26.0f, 36.0f, 50.0f };
            d.tankAbilityPowerByMastery = new[] { 1.0f, 1.28f, 1.60f, 1.98f, 2.40f, 2.95f };
            d.victoryLines = new[]
            {
                new LocalizedText(
                    "Ха! Вот это фейерверк! От них даже пепла не осталось!",
                    "Ha! Now that's fireworks! Not even ash is left of them!",
                    "Ha! İşte buna havai fişek denir! Külleri bile kalmadı!"),
                new LocalizedText(
                    "Горячо было, а? Давай в следующий сектор, мои сопла ещё не остыли!",
                    "Getting hot in here, huh? Next sector — my nozzles aren't even cool yet!",
                    "Burası ısındı değil mi? Sıradaki sektöre geçelim, nozullarım hâlâ sıcak!"),
                new LocalizedText(
                    "Я же говорила: если огня не хватает, просто добавь ещё огня!",
                    "Told you: if fire isn't enough, just add more fire!",
                    "Sana söylemiştim: ateş yetmiyorsa biraz daha ateş ekle!"),
                new LocalizedText(
                    "Босс поджарился до хрустящей корочки. Обожаю нашу команду!",
                    "That boss got roasted crispy. I love our squad!",
                    "Boss çıtır çıtır kızardı. Ekibimize bayılıyorum!")
            };
            d.defeatLines = new[]
            {
                new LocalizedText(
                    "Эй, мы только разогрелись! Срочно перезапускаем вылет, я хочу реванш!",
                    "Hey, we were just warming up! Relaunch right now, I want a rematch!",
                    "Hey, daha yeni ısınıyorduk! Hemen tekrar çıkalım, rövanş istiyorum!"),
                new LocalizedText(
                    "Блин, топливо кончилось не вовремя... В следующий раз спалю их всех дотла!",
                    "Dang, ran out of fuel at the worst moment... Next time I'll burn them all!",
                    "Kahretsin, yakıt en kötü anda bitti... Bir dahaki sefere hepsini yakacağım!"),
                new LocalizedText(
                    "Не смейся, они просто задавили числом! Погнали ещё раз, с двойной подачей плазмы!",
                    "Don't laugh, they just swarmed us! Let's go again with double plasma!",
                    "Gülme, sadece sayıları fazlaydı! Çift plazmayla tekrar girelim!"),
                new LocalizedText(
                    "Ладно, счёт один-ноль в их пользу. Но финал точно останется за мной!",
                    "Alright, one-zero for them. But the finale is definitely mine!",
                    "Tamam, skor onlara bir-sıfır. Ama final kesinlikle benim!")
            };
            EditorUtility.SetDirty(d);
            return d;
        }

        private static DroneData CreateOrUpdateIris()
        {
            DroneData d = GetOrCreateAsset("Drone_Iris.asset");
            d.id = "drone_iris";
            d.droneType = DroneType.Cryo;
            d.unlockType = DroneUnlockType.Shards;
            d.unlockShardCost = 20;
            d.displayName = new LocalizedText("Айрис", "Iris", "Iris");
            d.roleTitle = new LocalizedText("Крио-оператор", "Cryo Operator", "Kriyo Operatörü");
            d.description = new LocalizedText(
                "Замораживает врагов по области крио-снарядами и не тратит выстрелы на уже замёрзшие цели.",
                "Freezes enemies in an area with cryo shots and skips already frozen targets.",
                "Kriyo mermilerle alan içinde düşmanları dondurur ve donmuş hedefleri atlar.");
            d.abilityName = new LocalizedText("Абсолютный скол", "Absolute Shatter", "Mutlak Parçalanma");
            d.abilityDescription = new LocalizedText(
                "На 5-м уровне критические выстрелы танка замедляют цели и раскалывают замёрзших врагов.",
                "At level 5 tank crits chill targets and shatter frozen enemies.",
                "5. seviyede kritik tank atışları hedefleri soğutur ve donmuş düşmanları parçalar.");
            d.modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "Drone_Iris_Cryo.fbx");
            d.portraitResourcePath = "Portraits/Drones/Drone_Iris_Portrait";
            d.fullArtResourcePath = "Portraits/Drones/Drone_Iris_Full";
            d.accentColor = new Color(0.28f, 0.88f, 1.00f, 1f); // Циан/лёд
            d.maxLevel = 5;
            d.maxAbilityMasteryLevel = 5;
            d.levelUpgradeShardCosts = new[] { 8, 15, 24, 35 };
            d.masteryUpgradeShardCosts = new[] { 12, 22, 32, 45, 62 };
            d.droneEffectPowerByLevel = new[] { 0.22f, 0.30f, 0.38f, 0.46f, 0.56f };
            d.tankAbilityPowerByMastery = new[] { 1.0f, 1.25f, 1.55f, 1.90f, 2.35f, 2.85f };
            d.victoryLines = new[]
            {
                new LocalizedText(
                    "Сектор чист. Температура цели: ноль.",
                    "Sector clear. Target temperature: zero.",
                    "Sektör temiz. Hedef sıcaklığı: sıfır."),
                new LocalizedText(
                    "Хладнокровный расчёт. Ни единого лишнего движения.",
                    "Cold calculation. Not a single wasted move.",
                    "Soğukkanlı hesap. Tek bir gereksiz hamle yok."),
                new LocalizedText(
                    "Угроза устранена. Хороший темп.",
                    "Threat eliminated. Good pace.",
                    "Tehdit ortadan kaldırıldı. İyi tempo."),
                new LocalizedText(
                    "Враги застыли вовремя. Переходим дальше.",
                    "Enemies froze right on cue. Moving on.",
                    "Düşmanlar tam zamanında dondu. Devam edelim.")
            };
            d.defeatLines = new[]
            {
                new LocalizedText(
                    "Критическая плотность орды. Отступление обосновано.",
                    "Critical horde density. Retreat is justified.",
                    "Kritik sürü yoğunluğu. Geri çekilme mantıklı."),
                new LocalizedText(
                    "Ошибка в угле замедления. Исправлю.",
                    "Timing error in slow pulse. Will correct.",
                    "Yavaşlatma darbesinde zamanlama hatası. Düzelteceğim."),
                new LocalizedText(
                    "Данных достаточно. Повторный вылет будет точнее.",
                    "Data acquired. Next sortie will be cleaner.",
                    "Veri toplandı. Sonraki çıkış daha temiz olacak."),
                new LocalizedText(
                    "Энергия крио-ядра исчерпана. Пауза.",
                    "Cryo-core depleted. Holding.",
                    "Kriyo çekirdeği tükendi. Beklemede.")
            };
            EditorUtility.SetDirty(d);
            return d;
        }

        private static DroneData CreateOrUpdateNova()
        {
            DroneData d = GetOrCreateAsset("Drone_Nova.asset");
            d.id = "drone_nova";
            d.droneType = DroneType.Shield;
            d.unlockType = DroneUnlockType.Shards;
            d.unlockShardCost = 25;
            d.displayName = new LocalizedText("Нова", "Nova", "Nova");
            d.roleTitle = new LocalizedText("Офицер энергообороны", "Defense Shield Officer", "Enerji Kalkan Subayı");
            d.description = new LocalizedText(
                "Проецирует силовой барьер вокруг танка и периодически поглощает входящие удары.",
                "Projects a force barrier around your tank and periodically absorbs incoming hits.",
                "Tankın etrafında enerji bariyeri oluşturarak gelen darbeleri düzenli olarak emer.");
            d.abilityName = new LocalizedText("Протокол Бастион", "Bastion Protocol", "Kale Protokolü");
            d.abilityDescription = new LocalizedText(
                "На 5-м уровне повышает броню танка и отражает ударную волну при разрушении щита.",
                "At level 5 increases tank armor and unleashes a shockwave when the shield breaks.",
                "5. seviyede tank zırhını artırır ve kalkan kırıldığında şok dalgası yayar.");
            d.modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "Drone_Nova_Shield.fbx");
            d.portraitResourcePath = "Portraits/Drones/Drone_Nova_Portrait";
            d.fullArtResourcePath = "Portraits/Drones/Drone_Nova_Full";
            d.accentColor = new Color(0.26f, 0.54f, 1.00f, 1f); // Синий
            d.maxLevel = 5;
            d.maxAbilityMasteryLevel = 5;
            d.levelUpgradeShardCosts = new[] { 10, 16, 26, 38 };
            d.masteryUpgradeShardCosts = new[] { 14, 24, 34, 48, 65 };
            d.droneEffectPowerByLevel = new[] { 35.0f, 55.0f, 80.0f, 110.0f, 150.0f };
            d.tankAbilityPowerByMastery = new[] { 1.0f, 1.25f, 1.55f, 1.90f, 2.30f, 2.85f };
            d.victoryLines = new[]
            {
                new LocalizedText(
                    "Периметр удержан согласно уставу. Благодарю за дисциплину, командир.",
                    "Perimeter held per regulation. Commended for discipline, commander.",
                    "Çevre düzenlemeye uygun şekilde korundu. Disiplininiz için teşekkürler, komutan."),
                new LocalizedText(
                    "Барьер выдержал расчётную нагрузку. Задание выполнено безупречно.",
                    "Barrier sustained rated load. Mission executed without fault.",
                    "Bariyer hesaplanan yüke dayandı. Görev kusursuz tamamlandı."),
                new LocalizedText(
                    "Тактическое превосходство подтверждено. Приступаем к следующей операции.",
                    "Tactical superiority confirmed. Ready for next operation.",
                    "Taktik üstünlük doğrulandı. Bir sonraki operasyona hazırız."),
                new LocalizedText(
                    "Надёжная оборона — основа победы. Сегодня мы это доказали.",
                    "Solid defense is the foundation of victory. Proven today.",
                    "Sağlam savunma zaferin temelidir. Bugün bunu kanıtladık.")
            };
            d.defeatLines = new[]
            {
                new LocalizedText(
                    "Рубеж прорван. Назначить разбор позиционирования и усилить щит.",
                    "Line breached. Scheduling positioning review and shield reinforcement.",
                    "Hat yarıldı. Konumlanma incelemesi ve kalkan güçlendirmesi planlanıyor."),
                new LocalizedText(
                    "Превышен лимит входящего огня. Протокол защиты требует калибровки.",
                    "Incoming fire exceeded threshold. Defense protocol requires calibration.",
                    "Gelen ateş sınırı aştı. Savunma protokolü kalibrasyon gerektiriyor."),
                new LocalizedText(
                    "Поражение принято. Следующий вылет проведём строго по оборонительному плану.",
                    "Defeat logged. Next deployment will follow strict defensive doctrine.",
                    "Yenilgi kaydedildi. Sonraki çıkış sıkı savunma doktrinine göre yapılacak."),
                new LocalizedText(
                    "Без паники. Сохраняем строй и возвращаемся в ангар на переподготовку.",
                    "Stay calm. Maintain formation and return to hangar for refit.",
                    "Panik yok. Düzeni koruyup yenilenmek için hangara dönüyoruz.")
            };
            EditorUtility.SetDirty(d);
            return d;
        }

        private static DroneData CreateOrUpdateVolta()
        {
            DroneData d = GetOrCreateAsset("Drone_Volta.asset");
            d.id = "drone_volta";
            d.droneType = DroneType.Storm;
            d.unlockType = DroneUnlockType.DailyReward;
            d.unlockShardCost = 0;
            d.displayName = new LocalizedText("Вольта", "Volta", "Volta");
            d.roleTitle = new LocalizedText("Грозовой техно-специалист", "Storm Tech-Specialist", "Fırtına Tekno-Uzmanı");
            d.description = new LocalizedText(
                "Бьёт цепными разрядами молний по скоплениям врагов. Награда 7-го дня входа.",
                "Strikes clustered enemies with chain lightning arcs. Day 7 login reward.",
                "Toplu düşmanlara zincirleme şimşek çakar. 7. gün giriş ödülü.");
            d.abilityName = new LocalizedText("Перегрузка дуги", "Arc Overcharge", "Ark Aşırı Yükü");
            d.abilityDescription = new LocalizedText(
                "На 5-м уровне выстрелы танка могут вызывать цепную молнию и ускоряют скорострельность.",
                "At level 5 tank shots can arc chain lightning and boost fire rate.",
                "5. seviyede tank atışları zincirleme yıldırım yayabilir ve atış hızını artırır.");
            d.modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "Drone_Volta_Storm.fbx");
            d.portraitResourcePath = "Portraits/Drones/Drone_Volta_Portrait";
            d.fullArtResourcePath = "Portraits/Drones/Drone_Volta_Full";
            d.accentColor = new Color(0.72f, 0.36f, 1.00f, 1f); // Фиолет
            d.maxLevel = 5;
            d.maxAbilityMasteryLevel = 5;
            d.levelUpgradeShardCosts = new[] { 10, 18, 28, 40 };
            d.masteryUpgradeShardCosts = new[] { 14, 24, 36, 50, 68 };
            d.droneEffectPowerByLevel = new[] { 18.0f, 27.0f, 38.0f, 52.0f, 70.0f };
            d.tankAbilityPowerByMastery = new[] { 1.0f, 1.30f, 1.65f, 2.05f, 2.50f, 3.10f };
            d.victoryLines = new[]
            {
                new LocalizedText(
                    "Бум! Сто тысяч вольт чистого гения! Кто-нибудь вообще успел их посчитать?",
                    "Boom! A hundred thousand volts of pure genius! Did anyone even count them?",
                    "Güm! Yüz bin voltluk saf deha! Sayabilen oldu mu?"),
                new LocalizedText(
                    "Цепная дуга легла идеально! Да, я лучшая, можешь не спорить!",
                    "That chain arc landed flawlessly! Yep, I'm the best, don't even argue!",
                    "Zincirleme ark kusursuz oturdu! Evet, en iyisi benim, tartışma bile!"),
                new LocalizedText(
                    "Искры, драйв и чистый результат! Когда следующий вылет?",
                    "Sparks, hype, and pure results! When's the next drop?",
                    "Kıvılcımlar, enerji ve net sonuç! Sıradaki çıkış ne zaman?"),
                new LocalizedText(
                    "Мои конденсаторы даже не вспотели. Ну, почти!",
                    "My capacitors didn't even break a sweat. Well, almost!",
                    "Kapasitörlerim terlemedi bile. Yani, neredeyse!")
            };
            d.defeatLines = new[]
            {
                new LocalizedText(
                    "Эй, кто вырубил питание?! Это точно был баг в их броне!",
                    "Hey, who pulled the plug?! That was totally a glitch in their armor!",
                    "Hey, fişi kim çekti?! Zırhlarında kesin bir bug vardı!"),
                new LocalizedText(
                    "Окей, перегрузка чуть-чуть вышла из-под контроля. Дай пару секунд — пересоберу схему!",
                    "Okay, the overcharge got slightly out of hand. Give me two seconds to rewire!",
                    "Tamam, aşırı yük biraz kontrolden çıktı. Devreyi yeniden bağlamam iki saniye!"),
                new LocalizedText(
                    "Нечестно! В следующий раз поставлю двойной разрядник и сотру всю карту!",
                    "Not fair! Next time I'm strapping a twin coil and zapping the whole map!",
                    "Haksızlık! Bir dahaki sefere çift bobin takıp tüm haritayı çarpacağım!"),
                new LocalizedText(
                    "Подумаешь, короткое замыкание! Заряжаемся и бьём снова!",
                    "Just a tiny short circuit! Charge up and zap again!",
                    "Alt tarafı ufak bir kısa devre! Şarj olup tekrar çarpalım!")
            };
            EditorUtility.SetDirty(d);
            return d;
        }

        private static DroneData GetOrCreateAsset(string fileName)
        {
            string fullPath = AssetsFolder + "/" + fileName;
            DroneData existing = AssetDatabase.LoadAssetAtPath<DroneData>(fullPath);
            if (existing != null) return existing;

            DroneData created = ScriptableObject.CreateInstance<DroneData>();
            AssetDatabase.CreateAsset(created, fullPath);
            return created;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
#endif
