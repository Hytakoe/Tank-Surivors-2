using System;
using System.Collections.Generic;
using Game.Platform;
using YG;

namespace Game.Core
{
    public enum GameLanguage
    {
        Ru = 0,
        En = 1,
        Tr = 2
    }

    /// <summary>
    /// Сервис локализации (Ru / En / Tr) с автоопределением через SDK (п. 2.14)
    /// и универсальными самоназваниями для переключения (п. 6.9).
    /// Все строки очищены от неподдерживаемых символов и эмодзи под связку Bulatov + AtariFont.
    /// </summary>
    public static class LocalizationService
    {
        private static readonly GameLanguage[] Order = { GameLanguage.Ru, GameLanguage.En, GameLanguage.Tr };
        private static readonly string[] Codes = { "ru", "en", "tr" };
        private static readonly string[] NativeNames = { "Русский", "English", "Turkce" };

        private const string PrefsKey = "ts2_lang";
        private const string PrefsUserFlag = "ts2_lang_manual";

        public static GameLanguage Current { get; private set; } = GameLanguage.Ru;

        public static void Initialize(IPlatformService platform)
        {
            string sdkCode = platform != null ? platform.GetSdkLanguageCode() : "ru";
            bool hasSdk = TryParse(sdkCode, out GameLanguage fromSdk);

            bool hasManual = YG2.saves != null && !string.IsNullOrEmpty(YG2.saves.manualLanguageCode);
            if (hasManual && TryParse(YG2.saves.manualLanguageCode, out GameLanguage fromCloud))
            {
                Current = fromCloud;
                return;
            }

            if (UnityEngine.PlayerPrefs.HasKey(PrefsUserFlag) &&
                TryParse(UnityEngine.PlayerPrefs.GetString(PrefsKey, "ru"), out GameLanguage fromPrefs))
            {
                Current = fromPrefs;
                return;
            }

            Current = hasSdk ? fromSdk : GameLanguage.Ru;
        }

        public static void CycleLanguage(IPlatformService platform)
        {
            int idx = Array.IndexOf(Order, Current);
            SetLanguage(Order[(idx + 1) % Order.Length], platform);
        }

        public static void SetLanguage(GameLanguage lang, IPlatformService platform)
        {
            Current = lang;
            string code = Codes[(int)lang];

            if (YG2.saves != null) YG2.saves.manualLanguageCode = code;
            UnityEngine.PlayerPrefs.SetString(PrefsKey, code);
            UnityEngine.PlayerPrefs.SetString(PrefsUserFlag, "1");
            platform?.SaveProgress(false);

            EventBus.Publish(new LanguageChangedEvent { LanguageCode = code });
        }

        public static string GetCode() => Codes[(int)Current];
        public static string GetNativeName() => NativeNames[(int)Current];
        public static string GetNativeName(GameLanguage lang) => NativeNames[(int)lang];

        public static bool TryParse(string code, out GameLanguage lang)
        {
            lang = GameLanguage.Ru;
            if (string.IsNullOrEmpty(code)) return false;
            for (int i = 0; i < Codes.Length; i++)
            {
                if (code.StartsWith(Codes[i], StringComparison.OrdinalIgnoreCase))
                {
                    lang = Order[i];
                    return true;
                }
            }
            return false;
        }

        public static string T(string key)
        {
            if (!Table.TryGetValue(key, out string[] variants)) return key;
            int idx = (int)Current;
            if (idx >= 0 && idx < variants.Length && !string.IsNullOrEmpty(variants[idx]))
                return variants[idx];
            return variants[0];
        }

        public static string Format(string key, object arg0) => string.Format(T(key), arg0);
        public static string Format(string key, object arg0, object arg1) => string.Format(T(key), arg0, arg1);
        public static string Format(string key, object arg0, object arg1, object arg2) => string.Format(T(key), arg0, arg1, arg2);

        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            // Брендинг (пп. 5.1.3, 6.5-6.6)
            ["game_title"] = new[] { "ТАНКИ: ВЫЖИВАНИЕ 2", "TANK SURVIVORS 2", "TANKLAR: HAYATTA KALMA 2" },
            ["game_subtitle"] = new[] { "Модульный 3D рогалик-выживание", "Modular 3D Roguelike Survival", "Modüler 3D Hayatta Kalma" },

            // Редкости
            ["rarity_Common"] = new[] { "Обычный", "Common", "Standart" },
            ["rarity_Uncommon"] = new[] { "Необычный", "Uncommon", "Olağandışı" },
            ["rarity_Rare"] = new[] { "Редкий", "Rare", "Nadir" },
            ["rarity_Epic"] = new[] { "Эпический", "Epic", "Epik" },
            ["rarity_Legendary"] = new[] { "Легендарный", "Legendary", "Efsanevi" },
            ["rarity_Mythic"] = new[] { "Мифический", "Mythic", "Mitik" },
            ["mythic_tag"] = new[] { "МИФ", "MYTH", "MİT" },

            // Полный 1:1 список всех StatType из GameEnums.StatType (исправляет stat_Regen / stat_Projectiles / stat_Pierce / stat_TurnSpeed!)
            ["stat_MaxHp"] = new[] { "Прочность", "Max HP", "Dayanıklılık" },
            ["stat_MoveSpeed"] = new[] { "Скорость", "Move Speed", "Hız" },
            ["stat_Armor"] = new[] { "Броня", "Armor", "Zırh" },
            ["stat_Regen"] = new[] { "Регенерация", "HP Regen", "Yenilenme" },
            ["stat_Damage"] = new[] { "Урон", "Damage", "Hasar" },
            ["stat_FireRate"] = new[] { "Скорострельность", "Fire Rate", "Atış Hızı" },
            ["stat_ProjectileSpeed"] = new[] { "Скорость снаряда", "Proj Speed", "Mermi Hızı" },
            ["stat_Projectiles"] = new[] { "Снаряды", "Projectiles", "Mermiler" },
            ["stat_ProjectileCount"] = new[] { "Снаряды", "Projectiles", "Mermiler" },
            ["stat_Pierce"] = new[] { "Пробитие", "Pierce", "Delme" },
            ["stat_PierceCount"] = new[] { "Пробитие", "Pierce", "Delme" },
            ["stat_CritChance"] = new[] { "Шанс крита", "Crit Chance", "Kritik Şans" },
            ["stat_CritDamage"] = new[] { "Крит. урон", "Crit Damage", "Kritik Hasar" },
            ["stat_XpGain"] = new[] { "Бонус опыта", "XP Gain", "XP Artışı" },
            ["stat_MagnetRadius"] = new[] { "Магнит", "Magnet", "Mıknatıs" },
            ["stat_TurnSpeed"] = new[] { "Поворот башни", "Turret Speed", "Kule Hızı" },
            ["stat_BlastRadius"] = new[] { "Радиус взрыва", "Blast Radius", "Patlama Alanı" },
            ["stat_ScrapGain"] = new[] { "Добыча лома", "Scrap Gain", "Hurda Kazancı" },
            ["stat_val_instant"] = new[] { "МГН.", "INST", "ANLIK" },
            ["stat_val_pierce_all"] = new[] { "ВСЕ", "ALL", "TÜM" },

            // Ангар и табы
            ["tab_operations"] = new[] { "ВЫСАДКА", "OPERATIONS", "OPERASYONLAR" },
            ["tab_workshop"] = new[] { "МАСТЕРСКАЯ", "WORKSHOP", "ATÖLYE" },
            ["tab_skins"] = new[] { "СКИНЫ", "SKINS", "KAPLAMALAR" },
            ["tab_shop"] = new[] { "МАГАЗИН", "SHOP", "MAĞAZA" },
            ["tab_leaderboard"] = new[] { "ЛИДЕРЫ", "RANKS", "SIRALAMA" },
            ["deploy_btn"] = new[] { "В БОЙ!", "DEPLOY!", "SAVAŞA GİR!" },
            ["deploy_endless"] = new[] { "БЕСКОНЕЧНЫЙ БОЙ", "ENDLESS MODE", "SONSUZ MOD" },
            ["scrap_currency"] = new[] { "Техно-лом: {0}", "Tech Scrap: {0}", "Tekno Hurda: {0}" },
            ["scrap_label_only"] = new[] { "Лом:", "Scrap:", "Hurda:" },
            ["level_locked"] = new[] { "Пройдите предыдущий сектор", "Complete previous sector", "Önceki sektörü tamamla" },
            ["locked_title"] = new[] { "Заблокировано", "Locked", "Kilitli" },
            ["complete_previous_level"] = new[] { "Пройдите предыдущий уровень", "Complete previous level", "Önceki seviyeyi tamamla" },
            ["level_completed"] = new[] { "ПРОЙДЕН", "CLEARED", "GEÇİLDİ" },
            ["selected_short"] = new[] { "ВЫБРАН", "ACTIVE", "SEÇİLİ" },
            ["select_short"] = new[] { "ВЫБРАТЬ", "SELECT", "SEÇ" },
            ["locked_short"] = new[] { "ЗАКРЫТО", "LOCKED", "KİLİTLİ" },
            ["operation_duration"] = new[] { "Время: 07:30  /  Финальный Босс", "Time: 07:30  /  Final Boss", "Süre: 07:30  /  Son Boss" },

            // Мастерская / Скины / Магазин
            ["upgrade_btn"] = new[] { "УЛУЧШИТЬ", "UPGRADE", "GELİŞTİR" },
            ["max_level"] = new[] { "МАКС.", "MAX", "MAKS." },
            ["equip_skin"] = new[] { "НАДЕТЬ", "EQUIP", "KUŞAN" },
            ["equipped_skin"] = new[] { "НАДЕТО", "EQUIPPED", "KUŞANILDI" },
            ["buy_btn"] = new[] { "КУПИТЬ", "BUY", "SATIN AL" },
            ["purchased"] = new[] { "КУПЛЕНО", "OWNED", "ALINDI" },
            ["shop_unavailable"] = new[] { "Магазин временно недоступен. Попробуйте позже.", "Shop is temporarily unavailable. Please try again later.", "Mağaza geçici olarak kullanılamıyor. Lütfen sonra tekrar deneyin." },
            ["shop_unavailable_short"] = new[] { "НЕДОСТУПНО", "UNAVAILABLE", "KAPALI" },
            ["shop_waiting_payment"] = new[] { "Ожидание подтверждения оплаты...", "Waiting for payment...", "Ödeme bekleniyor..." },
            ["shop_waiting_short"] = new[] { "ОПЛАТА...", "PAYING...", "ÖDEME..." },
            ["shop_retry_btn"] = new[] { "ПОВТОРИТЬ", "RETRY", "TEKRAR" },
            ["shop_editor_mock_hint"] = new[] { "Тестовые цены редактора", "Editor test prices", "Editör test fiyatları" },
            ["shop_premium_badge"] = new[] { "ПРЕМИУМ", "PREMIUM", "PREMİUM" },
            ["shop_section_skins"] = new[] { "ПРЕМИУМ-СКИНЫ", "PREMIUM SKINS", "PREMİUM KAPLAMALAR" },
            ["shop_section_shards"] = new[] { "ПАКЕТЫ ОСКОЛКОВ", "SHARD PACKS", "PARÇA PAKETLERİ" },
            ["shop_shards_pack_title"] = new[] { "{0} Осколков", "{0} Shards", "{0} Parça" },
            ["shop_shards_pack_desc_base"] = new[] { "Для прокачки дронов и дерева технологий.", "For upgrading drones and the Tech Tree.", "Dronları ve Teknoloji Ağacını geliştirmek için." },
            ["shop_shards_pack_desc_bonus"] = new[] { "Выгодный набор: +{0}% бонус Осколков!", "Value pack: +{0}% bonus Shards!", "Avantajlı paket: +%{0} bonus Parça!" },
            ["shop_shards_locked_hint"] = new[] { "Осколки сохранятся на балансе и пригодятся после открытия Дронов и Дерева технологий.", "Shards are saved to your balance for Drones and the Tech Tree.", "Parçalar bakiyene kaydedilir ve Dronlar ile Teknoloji Ağacı için kullanılır." },
            ["shop_bonus_badge"] = new[] { "+{0}%", "+{0}%", "+%{0}" },
            ["toast_shards_purchased"] = new[] { "Получено +{0} Осколков!", "Received +{0} Shards!", "+{0} Parça alındı!" },
            ["daily_supply_ad"] = new[] { "ЯЩИК +150 ЛОМА (ВИДЕО)", "SUPPLY +150 SCRAP (VIDEO)", "SANDIK +150 HURDA (REKLAM)" },
            ["daily_supply_ad_scaled"] = new[] { "+{0} ЛОМА ({1}/{2})", "+{0} SCRAP ({1}/{2})", "+{0} HURDA ({1}/{2})" },
            ["daily_supply_ad_limit"] = new[] { "ЛИМИТ ({0}/{1})", "LIMIT ({0}/{1})", "LİMİT ({0}/{1})" },

            // Настройки, авторизация, поддержка (пп. 1.2.1, 6.1, 6.9)
            ["settings_title"] = new[] { "НАСТРОЙКИ", "SETTINGS", "AYARLAR" },
            ["language_label"] = new[] { "Язык:", "Language:", "Dil:" },
            ["sound_label"] = new[] { "Звук", "Audio", "Ses" },
            ["music_vol"] = new[] { "Музыка", "Music", "Müzik" },
            ["sfx_vol"] = new[] { "Звуки", "SFX", "Efektler" },
            ["auto_aim_pc"] = new[] { "Автоприцел башни", "Turret Auto-Aim", "Otomatik Nişan" },
            ["control_mode_label"] = new[] { "Управление", "Controls", "Kontrol" },
            ["control_mode_autoaim"] = new[] { "Автоприцел", "Auto-Aim", "Otomatik Nişan" },
            ["control_mode_twinstick"] = new[] { "Твин-стик", "Twin-Stick", "Çift Çubuk" },
            ["twinstick_autofire_label"] = new[] { "Автострельба (Твин-стик)", "Auto-Fire (Twin-Stick)", "Otomatik Ateş (Çift Çubuk)" },
            ["screen_shake_label"] = new[] { "ТРЯСКА ЭКРАНА", "SCREEN SHAKE", "EKRAN TİTREŞİMİ" },
            ["on_short"] = new[] { "ВКЛ", "ON", "AÇIK" },
            ["off_short"] = new[] { "ВЫКЛ", "OFF", "KAPALI" },
            ["login_btn"] = new[] { "ВОЙТИ В АККАУНТ", "SIGN IN", "GİRİŞ YAP" },
            ["login_benefit"] = new[] { "Авторизация сохранит покупки и прогресс на всех устройствах и откроет таблицу лидеров.", "Sign in to sync purchases and progress across devices and enter the leaderboard.", "Satın alımları ve ilerlemeyi tüm cihazlarda eşitlemek için giriş yapın." },
            ["support_label"] = new[] { "Поддержка: {0}", "Support: {0}", "Destek: {0}" },
            ["close_btn"] = new[] { "ЗАКРЫТЬ", "CLOSE", "KAPAT" },

            // HUD
            ["hud_level_word"] = new[] { "УР.", "LVL", "SEV." },
            ["hud_level"] = new[] { "УР. {0}", "LVL {0}", "SEV. {0}" },
            ["hud_kills_word"] = new[] { "Враги:", "Kills:", "İmha:" },
            ["hud_score_word"] = new[] { "Счёт:", "Score:", "Puan:" },
            ["hud_kills"] = new[] { "Враги: {0}", "Kills: {0}", "İmha: {0}" },
            ["hud_score"] = new[] { "Счёт: {0}", "Score: {0}", "Puan: {0}" },
            ["hud_boss_word"] = new[] { "Босс через", "Boss in", "Boss" },
            ["hud_boss_in"] = new[] { "Босс через {0:00}:{1:00}", "Boss in {0:00}:{1:00}", "Boss {0:00}:{1:00}" },
            ["hud_endless"] = new[] { "БЕСКОНЕЧНО: {0:00}:{1:00}", "ENDLESS: {0:00}:{1:00}", "SONSUZ: {0:00}:{1:00}" },
            ["hud_pause"] = new[] { "ПАУЗА", "PAUSE", "DURAKLAT" },
            ["cores_label"] = new[] { "Ядра: {0}", "Cores: {0}", "Çekirdek: {0}" },
            ["mythic_ready"] = new[] { "Q - НАВЫК", "Q - SKILL", "Q - YETENEK" },
            ["mythic_cd"] = new[] { "КД {0}с", "CD {0}s", "{0}sn" },
            ["mythic_active"] = new[] { "БОНУС {0}с", "BUFF {0}s", "AKTİF {0}sn" },

            // Слоты
            ["slot_Hull"] = new[] { "Корпус", "Hull", "Gövde" },
            ["slot_Turret"] = new[] { "Башня", "Turret", "Kule" },
            ["slot_Weapon"] = new[] { "Орудие", "Weapon", "Silah" },

            // Карточки и Сравнение деталей
            ["level_up_title"] = new[] { "ПОВЫШЕНИЕ УРОВНЯ", "LEVEL UP", "SEVİYE ATLADIN" },
            ["reroll_ad_btn"] = new[] { "ПЕРЕБРОСИТЬ КАРТЫ (ВИДЕО)", "REROLL CARDS (VIDEO)", "KARTLARI YENİLE (REKLAM)" },
            ["reroll_ad_used"] = new[] { "ИСПОЛЬЗОВАНО", "USED", "KULLANILDI" },
            ["claim_all_cards_ad_btn"] = new[] { "ЗАБРАТЬ ВСЕ {0} (ВИДЕО)", "CLAIM ALL {0} (VIDEO)", "TÜMÜNÜ AL {0} (REKLAM)" },
            ["claim_all_cards_ad_left"] = new[] { "ЗАБРАТЬ ВСЕ {0} (ВИДЕО {1}/{2})", "CLAIM ALL {0} (VIDEO {1}/{2})", "TÜMÜNÜ AL {0} (REKLAM {1}/{2})" },
            ["claim_all_cards_ad_used"] = new[] { "ЛИМИТ НА ЗАБЕГ", "RUN LIMIT REACHED", "TUR LİMİTİ DOLDU" },
            ["upgrade_part_rarity_ad_btn"] = new[] { "РЕДКОСТЬ +1: {0} -> {1} (ВИДЕО)", "RARITY +1: {0} -> {1} (VIDEO)", "NADİRLİK +1: {0} -> {1} (REKLAM)" },
            ["toast_part_rarity_upgraded"] = new[] { "Редкость улучшена: {0}!", "Rarity upgraded: {0}!", "Nadirlik arttı: {0}!" },
            ["part_found_title"] = new[] { "НАЙДЕН МОДУЛЬ ТАНКА", "TANK MODULE FOUND", "TANK PARÇASI BULUNDU" },
            ["cmp_new"] = new[] { "НАЙДЕНО", "FOUND", "YENİ" },
            ["cmp_stat"] = new[] { "ПАРАМЕТР", "STAT", "ÖZELLİK" },
            ["cmp_current"] = new[] { "УСТАНОВЛЕНО", "EQUIPPED", "TAKILI" },
            ["nothing_equipped"] = new[] { "Пусто", "Empty", "Boş" },
            ["equip_btn"] = new[] { "УСТАНОВИТЬ [1]", "EQUIP [1]", "TAK [1]" },
            ["scrap_btn"] = new[] { "РАЗОБРАТЬ (+{0} XP, +{1} Лома) [2]", "SCRAP (+{0} XP, +{1} Scrap) [2]", "PARÇALA (+{0} XP, +{1} Hurda) [2]" },

            // Пауза и Итоги
            ["pause_title"] = new[] { "ПАУЗА", "PAUSED", "DURAKLATILDI" },
            ["resume_btn"] = new[] { "ПРОДОЛЖИТЬ", "RESUME", "DEVAM ET" },
            ["hangar_return_btn"] = new[] { "В АНГАР", "TO HANGAR", "HANGARA DÖN" },
            ["defeat_title"] = new[] { "ТАНК УНИЧТОЖЕН", "TANK DESTROYED", "TANK İMHA EDİLDİ" },
            ["victory_title"] = new[] { "СЕКТОР ЗАЧИЩЕН!", "SECTOR CLEARED!", "SEKTÖR TEMİZLENDİ!" },
            ["new_record_badge"] = new[] { "НОВЫЙ РЕКОРД!", "NEW RECORD!", "YENİ REKOR!" },
            ["boss_overtime_title"] = new[] { "ВРЕМЯ ВЫШЛО!", "TIME'S UP!", "SÜRE DOLDU!" },
            ["boss_overtime_ad_btn"] = new[] { "+30 СЕК К БОЮ (ВИДЕО)", "+30 SEC TO FIGHT (VIDEO)", "+30 SN SAVAŞA (REKLAM)" },
            ["boss_overtime_decline_btn"] = new[] { "ЗАВЕРШИТЬ БОЙ", "END BATTLE", "SAVAŞI BİTİR" },
            ["hud_tut_desktop_autoaim"] = new[] { "WASD / Стрелки — движение  •  Space — рывок  •  Башня стреляет сама", "WASD / Arrows — move  •  Space — dash  •  Turret auto-fires", "WASD / Oklar — hareket  •  Space — atılım  •  Kule otomatik ateş eder" },
            ["hud_tut_desktop_twinstick"] = new[] { "WASD / Стрелки — движение  •  Space — рывок  •  Мышь — прицел", "WASD / Arrows — move  •  Space — dash  •  Mouse — aim & fire", "WASD / Oklar — hareket  •  Space — atılım  •  Fare — nişan ve ateş" },
            ["hud_tut_mobile_autoaim"] = new[] { "Левый стик — движение  •  Кнопка рывка — манёвр  •  Автоогонь", "Left stick — move  •  Dash button — evade  •  Auto-fire", "Sol çubuk — hareket  •  Atılım butonu — manevra  •  Oto ateş" },
            ["hud_tut_mobile_twinstick"] = new[] { "Левый стик — ход  •  Правый — прицел  •  Кнопка рывка — манёвр", "Left stick — move  •  Right — aim  •  Dash button — evade", "Sol çubuk — hareket  •  Sağ — nişan  •  Atılım butonu — manevra" },
            ["hud_tut_goal"] = new[] { "Уничтожай врагов, собирай опыт и ящики", "Destroy enemies, collect XP and crates", "Düşmanları yok et, XP ve sandıkları topla" },
            ["revive_ad_btn"] = new[] { "ВОЗРОДИТЬСЯ 100% HP (ВИДЕО)", "REVIVE 100% HP (VIDEO)", "CANLAN %100 HP (REKLAM)" },
            ["double_scrap_ad_btn"] = new[] { "x2 ЛОМ (+{0})", "x2 SCRAP (+{0})", "x2 HURDA (+{0})" },
            ["double_shards_ad_btn"] = new[] { "x2 ОСКОЛКИ (+{0})", "x2 SHARDS (+{0})", "x2 PARÇA (+{0})" },
            ["double_rewards_ad_btn"] = new[] { "x2 НАГРАДЫ (+{0} Лома, +{1} Оск.)", "x2 REWARDS (+{0} Scrap, +{1} Shards)", "x2 ÖDÜL (+{0} Hurda, +{1} Parça)" },
            ["play_again_btn"] = new[] { "ПОВТОРИТЬ", "RETRY", "TEKRAR" },

            // Диалоги и Туториал (пп. 2.2, 6.8)
            ["dialogue_next"] = new[] { "ДАЛЕЕ [Пробел]", "NEXT [Space]", "İLERİ [Boşluk]" },
            ["dialogue_next_mobile"] = new[] { "ДАЛЕЕ", "NEXT", "İLERİ" },
            ["dialogue_done"] = new[] { "ПОНЯТНО", "GOT IT", "TAMAM" },
            ["dialogue_skip"] = new[] { "ПРОПУСТИТЬ", "SKIP", "ATLA" },
            ["dialogue_radio_fallback"] = new[] { "РАДИО", "RADIO", "TELSİZ" },
            ["speaker_commander_name"] = new[] { "Командир", "Commander", "Komutan" },
            ["speaker_commander_role"] = new[] { "Штаб обороны", "Defense Command", "Savunma Komutanlığı" },
            ["speaker_engineer_name"] = new[] { "Инженер", "Engineer", "Mühendis" },
            ["speaker_engineer_role"] = new[] { "Бортовая мастерская", "Hangar Workshop", "Atölye Şefi" },
            ["speaker_role_boss"] = new[] { "Особо опасная цель", "High-Value Target", "Yüksek Tehdit Hedefi" },
            ["tut_line1_desktop_autoaim"] = new[] {
                "Движение: WASD или стрелки. Башня наводится и стреляет сама! В настройках доступен ручной твин-стик (мышь).",
                "Move: WASD or Arrow keys. Your turret auto-aims and fires! Manual Twin-Stick (mouse) is available in Settings.",
                "Hareket: WASD veya Ok tuşları. Kule otomatik nişan alır ve ateş eder! Çift Çubuk (fare) modu Ayarlarda."
            },
            ["tut_line1_desktop_twinstick"] = new[] {
                "Движение: WASD или стрелки. Наводка мышью, огонь на ЛКМ. Автострельбу и автоприцел можно включить в настройках.",
                "Move: WASD or Arrow keys. Aim with mouse and shoot with LMB. Auto-fire and Auto-Aim are available in Settings.",
                "Hareket: WASD veya Ok tuşları. Fare ile nişan al, sol tık ile ateş et. Otomatik ateş ve nişan Ayarlarda."
            },
            ["tut_line1_desktop_twinstick_autofire"] = new[] {
                "Движение: WASD или стрелки. Наводка мышью, стрельба идёт автоматически. Режим управления меняется в настройках.",
                "Move: WASD or Arrow keys. Aim with mouse while auto-fire engages enemies. Change control mode in Settings.",
                "Hareket: WASD veya Ok tuşları. Fare ile nişan al, silah otomatik ateş eder. Kontrol modu Ayarlardan değişir."
            },
            ["tut_line1_mobile_autoaim"] = new[] {
                "Движение: левый джойстик. Башня сама наводится и стреляет! Твин-стик с правым стиком доступен в настройках.",
                "Move: left virtual joystick. Your turret auto-aims and fires! Twin-Stick right stick is available in Settings.",
                "Hareket: sol sanal joystick. Kule otomatik nişan alır ve ateş eder! Sağ çubuklu Çift Çubuk modu Ayarlarda."
            },
            ["tut_line1_mobile_twinstick"] = new[] {
                "Движение: левый джойстик. Прицел и стрельба: правый стик. Автоприцел можно вернуть в настройках.",
                "Move: left joystick. Aim and fire: right joystick. Switch back to Auto-Aim anytime in Settings.",
                "Hareket: sol joystick. Nişan ve ateş: sağ çubuk. İstediğinde Ayarlardan otomatik nişana dönebilirsin."
            },
            ["tut_line2_engineer_loot"] = new[] {
                "Собирайте опыт и техно-лом. Из ящиков выпадают модули танка (корпус, башня, ствол) - сравнивайте редкость и ставьте лучшие!",
                "Collect XP crystals and tech scrap. Crates drop tank modules (hull, turret, weapon) - compare rarity and equip the best!",
                "XP ve tekno hurda topla. Sandıklardan tank parçaları (gövde, kule, silah) düşer - nadirliği karşılaştır ve en iyisini tak!"
            },
            ["tut_line3_commander_boss"] = new[] {
                "Волны врагов будут нарастать, а в конце миссии выйдет босс сектора с жёстким таймером. Успейте усилиться!",
                "Enemy waves will escalate, and a Sector Boss with a strict timer arrives at the end. Power up your tank in time!",
                "Düşman dalgaları güçlenecek ve görev sonunda süreli Sektör Bossu gelecek. Zamanında güçlen!"
            },
            ["tut_line4_engineer_ready"] = new[] {
                "Танк готов, удачи на задании!",
                "Tank is ready, good luck on the mission!",
                "Tank hazır, görevde bol şans!"
            },
            ["intro_dlg_line1"] = new[] {
                "ТРЕВОГА! Началось вторжение! Орды вражеской техники прорываются в наши сектора.",
                "ALERT! The invasion has begun! Hordes of enemy machines are breaching our sectors.",
                "ALARM! İstila başladı! Düşman makineleri sektörlerimize saldırıyor."
            },
            ["intro_dlg_line2"] = new[] {
                "Твоя задача - удержать рубеж, прорвать оборону врага и уничтожить боссов секторов.",
                "Your mission is to hold the line, break through enemy defenses, and destroy sector bosses.",
                "Görevin hattı savunmak, düşman savunmasını yarmak ve sektör bosslarını yok etmek."
            },
            ["intro_dlg_line3"] = new[] {
                "Танк готов! В бою собирай опыт с врагов, чтобы открывать мощные боевые улучшения.",
                "Your tank is ready! Collect XP from fallen enemies to unlock powerful combat upgrades.",
                "Tankın hazır! Güçlü savaş geliştirmeleri açmak için düşmanlardan XP topla."
            },
            ["intro_dlg_line4"] = new[] {
                "Подбирай ящики с деталями - корпус, башню и орудие разной редкости - и копи Лом на апгрейды в ангаре.",
                "Grab loot crates for new tank parts - hull, turret, and weapon of various rarities - and save Scrap for hangar upgrades.",
                "Yeni tank parçaları - farklı nadirlikte gövde, kule ve silah - için sandıkları topla ve hangarda geliştirmek için Hurda biriktir."
            },
            ["intro_dlg_line5"] = new[] {
                "Бойцы готовы к высадке. Жми «В бой» и покажи им, на что способен наш рубеж!",
                "All systems are green. Hit DEPLOY and show them what our frontier can do!",
                "Tüm sistemler hazır. SAVAŞA GİR butonuna bas ve cephemizin gücünü göster!"
            },
            ["boss_timer_alert_mission"] = new[] {
                "ТРЕВОГА! Обнаружен босс сектора! Уничтожьте его за {0}, иначе поражение! Не уходите далеко - иначе босс ускорится!",
                "ALERT! Sector Boss detected! Destroy it within {0} or fail the mission! Stay close - fleeing or low time triggers enrage!",
                "DİKKAT! Sektör Bossu tespit edildi! {0} içinde yok et, yoksa kaybedersin! Uzaklaşma - yoksa hızlanıp öfkelenir!"
            },
            ["boss_timer_alert_endless"] = new[] {
                "ТРЕВОГА! Новый босс на арене! Уложитесь в {0} - после нуля он впадёт в смертельную ярость с тройным уроном!",
                "ALERT! New boss inbound! Defeat it within {0} - at zero it enters deadly enrage with massive speed and damage!",
                "DİKKAT! Yeni boss sahada! {0} içinde yen - süre dolunca aşırı hız ve hasarla ölümcül öfkeye girer!"
            },
            ["boss_taunt_sky_carrier"] = new[] {
                "Ты посмел встать на пути Авангарда? Мои орудия сотрут твой танк в пепел вместе с этим аванпостом!",
                "You dare stand in the Vanguard's path? My guns will grind your tank to ash with this entire outpost!",
                "Öncü'nün yoluna çıkmaya cüret mi ediyorsun? Toplarım tankını bu karakolla birlikte küle çevirecek!"
            },
            ["boss_taunt_obelisk_ravager"] = new[] {
                "Какая жалкая броня... Кристальный резонанс разрежет твой корпус, прежде чем ты успеешь отступить!",
                "Such fragile armor... Crystal resonance will slice your hull apart before you even turn to flee!",
                "Ne kadar zayıf bir zırh... Kristal rezonans, kaçmaya fırsatın olmadan gövdeni ikiye bölecek!"
            },
            ["boss_taunt_polar_leviathan"] = new[] {
                "Здесь правит абсолютный ноль. Твой двигатель замёрзнет, а сталь треснет под моим щитом!",
                "Absolute zero rules here. Your engine will freeze solid and your steel will shatter against my shield!",
                "Burada mutlak sıfır hüküm sürer. Motorun donacak ve çeliğin kalkanıma çarpıp parçalanacak!"
            },
            ["boss_taunt_swarm_mother"] = new[] {
                "Свежий металл для улья... Моя кислота расплавит твою башню, а рой довершит охоту!",
                "Fresh metal for the hive... My acid will melt your turret while the swarm finishes the hunt!",
                "Kovan için taze metal... Asidim kuleni eritecek, sürüm ise avı tamamlayacak!"
            },
            ["boss_taunt_architect_core"] = new[] {
                "Обнаружена аномалия. Запускаю полную зачистку сектора - твоё существование будет стёрто!",
                "Anomaly detected. Initiating total sector purge - your existence will be erased!",
                "Anomali tespit edildi. Tam sektör temizliği başlatılıyor - varlığın silinecek!"
            },
            ["boss_taunt_default"] = new[] {
                "Сектор принадлежит нам. Ты не покинешь эту арену живым!",
                "This sector belongs to us. You will not leave this arena alive!",
                "Bu sektör bize ait. Bu arenadan sağ çıkamayacaksın!"
            },
            ["boss_dossier_sky_carrier"] = new[] {
                "Сканер по цели: две двуствольные турели бьют очередями. Во второй фазе держитесь в движении - пойдут авиаудары по кругу и камикадзе!",
                "Target scan: dual twin-barrel turrets fire crossfire bursts. Keep moving in phase 2 - circular airstrikes and kamikaze drones incoming!",
                "Hedef taraması: iki çift namlulu kule çapraz yaylım ateşi açar. İkinci fazda hareketli kal - hava saldırıları ve kamikazeler geliyor!"
            },
            ["boss_dossier_obelisk_ravager"] = new[] {
                "Сканер по цели: следите за телеграфами - бьёт веером из трёх лучей. Во второй фазе лепестки расходятся и крутят лазерный крест!",
                "Target scan: watch telegraph lines for its 3-beam fan sweep. In phase 2 its petals widen and spin a dangerous laser cross!",
                "Hedef taraması: uyarı çizgilerini izle - üçlü ışın yelpazesi atar. İkinci fazda kanatları açılır ve dönen lazer haçı başlar!"
            },
            ["boss_dossier_polar_leviathan"] = new[] {
                "Сканер по цели: шесть сегментов щита блокируют снаряды - пробивайте их! Уклоняйтесь от крио-кольца, оно замедляет танк.",
                "Target scan: six rotating shield segments block your shots - break them! Dodge the expanding cryo ring that slows your tank.",
                "Hedef taraması: dönen altı kalkan parçası mermilerini engeller - onları kır! Tankını yavaşlatan kriyo halkasından kaç."
            },
            ["boss_dossier_swarm_mother"] = new[] {
                "Сканер по цели: четыре щупальца бьют кислотой на упреждение и оставляют лужи. Зачищайте рой и уходите от круговой волны!",
                "Target scan: four tentacles fire leading acid shots leaving toxic pools. Clear summoned swarms quickly and dodge the acid wave!",
                "Hedef taraması: dört dokunaç zehirli gölet bırakan asit atışları yapar. Sürüyü hızla temizle ve asit dalgasından kaç!"
            },
            ["boss_dossier_architect_core"] = new[] {
                "Сканер по цели: чередует спиральный залп и крест из четырёх лучей с телеграфом. В перегрузке кольца бейте на максимум - урон x1.5!",
                "Target scan: cycles spiral barrages and a telegraphed 4-beam cross volley. Go all-out during ring overload - it takes x1.5 damage!",
                "Hedef taraması: sarmal yaylım ve uyarılı dörtlü ışın haçını kullanır. Halka aşırı yüklenince tam güç vur - hasar x1.5!"
            },
            ["boss_dossier_default"] = new[] {
                "Сканер по цели: уклоняйтесь от телеграфируемых зон удара и удерживайте плотный огонь до истечения таймера!",
                "Target scan: dodge telegraphed attack zones and keep up steady fire before the timer runs out!",
                "Hedef taraması: uyarı bölgelerinden kaç ve süre dolmadan aralıksız ateş et!"
            },
            ["tutorial_title"] = new[] { "КАК ИГРАТЬ", "HOW TO PLAY", "NASIL OYNANIR" },
            ["tutorial_desktop"] = new[] {
                "1. Движение: WASD или стрелки (в любой раскладке).\n2. Прицел: Автоприцел или Твин-стик (мышь + ЛКМ) в настройках.\n3. Собирайте опыт и ящики модулей (Корпус / Башня / Орудие).\n4. Взрывайте цистерны против орды и победите Босса сектора на 07:30.\n5. Активный мифический навык: клавиша Q.",
                "1. Move: WASD or Arrow keys (layout-independent).\n2. Aim: Auto-Aim or Twin-Stick (mouse + LMB) in settings.\n3. Collect XP crystals and module crates (Hull / Turret / Weapon).\n4. Detonate fuel tanks against swarms and defeat the 07:30 Sector Boss.\n5. Active mythic ability: Q key.",
                "1. Hareket: WASD veya Ok tuşları.\n2. Nişan: Ayarlarda Otomatik Nişan veya Çift Çubuk (fare + sol tık).\n3. XP kristalleri ve parça sandıkları topla.\n4. Patlayıcı varilleri kullan ve 07:30 Sektör Bossunu yok et.\n5. Mitik yetenek: Q tuşu."
            },
            ["tutorial_mobile"] = new[] {
                "1. Движение: левый виртуальный джойстик.\n2. Прицел: Автоприцел или Твин-стик (правый стик) в настройках.\n3. Подбирайте опыт и контейнеры модулей танка.\n4. Уклоняйтесь от зон удара Босса и взрывайте цистерны.\n5. Активный мифический навык: кнопка справа внизу.",
                "1. Move: Left virtual joystick.\n2. Aim: Auto-Aim or Twin-Stick (right stick) in settings.\n3. Collect XP crystals and module crates.\n4. Dodge Boss attack zones and shoot explosive tanks.\n5. Active mythic skill: Button at bottom-right.",
                "1. Hareket: Sol sanal joystick.\n2. Nişan: Ayarlarda Otomatik Nişan veya Çift Çubuk (sağ çubuk).\n3. XP kristalleri ve parça sandıkları topla.\n4. Boss saldırılarından kaç.\n5. Mitik yetenek: Sağ alttaki buton."
            },
            ["tutorial_ok"] = new[] { "В БОЙ!", "LET US GO!", "BAŞLA!" },

            // Лидерборд
            ["lb_loading"] = new[] { "Загрузка таблицы...", "Loading leaderboard...", "Sıralama yükleniyor..." },
            ["lb_empty"] = new[] { "Пока нет результатов - станьте первым!", "No records yet - be the first!", "Henüz skor yok - ilk siz olun!" },
            ["lb_your_best"] = new[] { "Ваш рекорд: {0}", "Your best: {0}", "En iyi skorun: {0}" },
            ["lb_your_rank"] = new[] { "Место #{0}  /  {1}", "Rank #{0}  /  {1}", "Sıra #{0}  /  {1}" },
            ["lb_guest_hint"] = new[] { "Войдите в аккаунт, чтобы сохранять рекорды в таблице лидеров.", "Sign in to save your scores on the leaderboard.", "Skorlarını sıralamada kaydetmek için giriş yap." },
            ["lb_frame_label"] = new[] { "Рамка лидерборда", "Leaderboard Frame", "Sıralama Çerçevesi" },
            ["lb_frame_none"] = new[] { "Без рамки", "No frame", "Çerçevesiz" },
            ["lb_frame_secret_locked"] = new[] { "Секретная рамка", "Secret Frame", "Gizli Çerçeve" },
            ["lb_frame_equipped_toast"] = new[] { "Рамка установлена: {0}", "Frame equipped: {0}", "Çerçeve seçildi: {0}" },
            ["lb_frame_cleared_toast"] = new[] { "Рамка лидерборда снята", "Leaderboard frame cleared", "Sıralama çerçevesi kaldırıldı" },
            ["lb_build_title"] = new[] { "СБОРКА ЗАБЕГА", "RUN BUILD", "KOŞU KURULUMU" },
            ["lb_legacy_build"] = new[] { "Сборка из старой версии", "Build from older version", "Eski sürüm kurulumu" },
            ["lb_drag_hint"] = new[] { "Перетащите для вращения", "Drag to rotate", "Döndürmek için sürükle" },
            ["lb_slot_hull"] = new[] { "Корпус", "Hull", "Gövde" },
            ["lb_slot_turret"] = new[] { "Башня", "Turret", "Kule" },
            ["lb_slot_weapon"] = new[] { "Оружие", "Weapon", "Silah" },
            ["lb_slot_skin"] = new[] { "Скин", "Skin", "Kaplama" },
            ["lb_slot_drone"] = new[] { "Дрон", "Drone", "Dron" },
            ["lb_no_drone"] = new[] { "Без дрона", "No drone", "Dron yok" },
            ["lb_unknown_part"] = new[] { "Неизвестный модуль", "Unknown module", "Bilinmeyen modül" },
            ["lb_default_skin"] = new[] { "Стандартный", "Default", "Varsayılan" },
            ["lb_tap_to_inspect"] = new[] { "Нажмите на строку, чтобы осмотреть танк", "Tap a row to inspect tank", "Tankı incelemek için satıra dokun" },
            ["lb_v2_badge"] = new[] { "3D", "3D", "3D" },

            // Уведомления
            ["toast_saved"] = new[] { "Прогресс сохранён", "Progress saved", "İlerleme kaydedildi" },
            ["toast_purchase_ok"] = new[] { "Покупка получена!", "Purchase received!", "Satın alma tamamlandı!" },
            ["toast_purchase_fail"] = new[] { "Покупка отменена", "Purchase cancelled", "Satın alma iptal edildi" },
            ["toast_purchase_error"] = new[] { "Не удалось завершить покупку", "Could not complete purchase", "Satın alma tamamlanamadı" },
            ["toast_boss_incoming"] = new[] { "ВНИМАНИЕ! ОБНАРУЖЕН БОСС СЕКТОРА!", "WARNING! SECTOR BOSS INBOUND!", "DİKKAT! SEKTÖR BOSSU YAKLAŞIYOR!" },
            ["toast_boss_timer_warning"] = new[] { "Уничтожьте босса до истечения таймера!", "Defeat the boss before time runs out!", "Süre dolmadan bossu yok et!" },
            ["toast_miniboss_incoming"] = new[] { "Мини-босс появился!", "Mini-boss appeared!", "Mini-boss ortaya çıktı!" },
            ["toast_core_destroyed"] = new[] { "Энергоядро босса уничтожено!", "Boss energy core destroyed!", "Boss enerji çekirdeği imha edildi!" },
            ["toast_medkit"] = new[] { "Ремкомплект: +{0} прочности", "Repair kit: +{0} HP", "Tamir kiti: +{0} HP" },

            // Скины танка (3 цветовых + 6 модульных 3D)
            ["skin_color_black"] = new[] { "Чёрный Обсидиан", "Obsidian Black", "Obsidyen Siyah" },
            ["skin_color_black_desc"] = new[] { "Матовое тёмно-графитовое покрытие брони.", "Matte dark graphite armor coating.", "Mat koyu grafit zırh kaplaması." },
            ["skin_color_pink"] = new[] { "Розовый Неон", "Neon Pink", "Neon Pembe" },
            ["skin_color_pink_desc"] = new[] { "Яркая розовая боевая окраска корпуса.", "Vibrant pink combat armor finish.", "Canlı pembe savaş zırhı kaplaması." },
            ["skin_color_custom"] = new[] { "Свой Цвет", "Custom Color", "Özel Renk" },
            ["skin_color_custom_desc"] = new[] { "Свободный выбор цвета перекраса танка.", "Pick any custom tank armor color.", "İstediğin tank zırh rengini seç." },
            ["skin_3d_shogun"] = new[] { "Сёгун", "Shogun", "Şogun" },
            ["skin_3d_shogun_desc"] = new[] { "Самурайская броня, шлем кабуто и боевые знамёна.", "Samurai plating, kabuto crest and war banners.", "Samuray zırhı, kabuto miğferi ve savaş sancakları." },
            ["skin_3d_raider"] = new[] { "Рейдер", "Raider", "Akıncı" },
            ["skin_3d_raider_desc"] = new[] { "Тяжёлый отвал, силовой каркас и двойной выхлоп.", "Heavy ramming plow, roll cage and twin exhausts.", "Ağır koçbaşı, koruma kafesi ve çift egzoz." },
            ["skin_3d_valkyrie"] = new[] { "Валькирия", "Valkyrie", "Valkür" },
            ["skin_3d_valkyrie_desc"] = new[] { "Стелс-крылья, сенсорный гребень и рельсовый кожух.", "Stealth aero-wings, sensor pod and rail shroud.", "Hayalet kanatlar, sensör kubbesi ve ray kılıfı." },
            ["skin_3d_royal"] = new[] { "Королевский Чемпион", "Royal Champion", "Kraliyet Şampiyonu" },
            ["skin_3d_royal_desc"] = new[] { "Жемчужно-золотая броня, корона и крылатые сопла.", "Pearl-gold plating, diadem crown and winged thrusters.", "İnci-altın zırh, taç ve kanatlı iticiler." },
            ["skin_3d_ruslan_martin"] = new[] { "Ruslan Martin", "Ruslan Martin", "Ruslan Martin" },
            ["skin_3d_ruslan_martin_desc"] = new[] { "Секретный обсидиановый стелс-GT с фиолетовыми LED.", "Secret obsidian stealth GT with purple LEDs.", "Mor LED şeritli gizli obsidyen hayalet GT." },
            ["skin_3d_architect"] = new[] { "Архитектор", "Architect", "Mimar" },
            ["skin_3d_architect_desc"] = new[] { "Секретная белая керамическая броня с циановым ядром.", "Secret white ceramic armor with cyan core.", "Camgöbeği çekirdekli gizli beyaz seramik zırh." },
            ["skin_3d_victoria"] = new[] { "Виктория", "Victoria", "Victoria" },
            ["skin_3d_victoria_desc"] = new[] { "Секретный кибер-глам скин с неоновыми ушками и спойлером.", "Secret cyber-glam skin with neon cat ears and spoiler.", "Neon kedi kulaklı ve spoylerli gizli siber-glam kaplama." },

            // Секретные коды скинов и предпросмотр
            ["preview_skin"] = new[] { "ОСМОТР", "PREVIEW", "İNCELE" },
            ["previewing_skin"] = new[] { "СБРОС", "CLEAR", "KAPAT" },
            ["color_picker_btn"] = new[] { "ЦВЕТ", "COLOR", "RENK" },
            ["color_picker_title"] = new[] { "ВЫБОР ЦВЕТА", "PICK COLOR", "RENK SEÇ" },
            ["color_hue"] = new[] { "Оттенок", "Hue", "Ton" },
            ["color_saturation"] = new[] { "Насыщенность", "Saturation", "Doygunluk" },
            ["color_brightness"] = new[] { "Яркость", "Brightness", "Parlaklık" },
            ["save_btn"] = new[] { "СОХРАНИТЬ", "SAVE", "KAYDET" },
            ["cancel_btn"] = new[] { "ОТМЕНА", "CANCEL", "İPTAL" },
            ["secret_code_title"] = new[] { "Секретный код", "Secret Code", "Gizli Kod" },
            ["secret_code_placeholder"] = new[] { "Секретный код...", "Secret code...", "Gizli kod..." },
            ["secret_code_apply"] = new[] { "ПРИМЕНИТЬ", "APPLY", "UYGULA" },
            ["secret_code_unlocked"] = new[] { "Код принят! Открыт скин: {0}", "Code accepted! Unlocked skin: {0}", "Kod kabul edildi! Açılan kaplama: {0}" },
            ["secret_code_already_unlocked"] = new[] { "Этот скин уже открыт: {0}", "This skin is already unlocked: {0}", "Bu kaplama zaten açık: {0}" },
            ["secret_code_invalid"] = new[] { "Неверный секретный код", "Invalid secret code", "Geçersiz gizli kod" },
            ["custom_color_title"] = new[] { "Цвет танка", "Tank Color", "Tank Rengi" },
            ["custom_color_preview_hint"] = new[] { "Купите скин, чтобы сохранить цвет", "Buy skin to save color", "Rengi kaydetmek için kaplamayı al" },

            // Валюта «Осколки» и Ежедневные награды (7-дневный цикл, UTC)
            ["shards_currency"] = new[] { "Осколки: {0}", "Shards: {0}", "Parçalar: {0}" },
            ["shards_label_only"] = new[] { "Осколки:", "Shards:", "Parçalar:" },
            ["shards_short"] = new[] { "Осколки", "Shards", "Parça" },
            ["daily_rewards_btn"] = new[] { "НАГРАДЫ", "REWARDS", "ÖDÜLLER" },
            ["daily_rewards_title"] = new[] { "ЕЖЕДНЕВНЫЕ НАГРАДЫ", "DAILY REWARDS", "GÜNLÜK ÖDÜLLER" },
            ["daily_rewards_week_1"] = new[] { "НЕДЕЛЯ 1  /  СПЕЦНАГРАДЫ", "WEEK 1  /  SPECIAL REWARDS", "HAFTA 1  /  ÖZEL ÖDÜLLER" },
            ["daily_rewards_week_repeat"] = new[] { "НЕДЕЛЯ {0}  /  РЕГУЛЯРНЫЙ ЦИКЛ", "WEEK {0}  /  RECURRING CYCLE", "HAFTA {0}  /  TEKRAR DÖNGÜSÜ" },
            ["daily_rewards_progress"] = new[] { "Собрано дней: {0}", "Days claimed: {0}", "Alınan gün: {0}" },
            ["daily_day_label"] = new[] { "ДЕНЬ {0}", "DAY {0}", "GÜN {0}" },
            ["daily_status_claimed"] = new[] { "ПОЛУЧЕНО", "CLAIMED", "ALINDI" },
            ["daily_status_today"] = new[] { "ДОСТУПНО СЕГОДНЯ", "AVAILABLE TODAY", "BUGÜN HAZIR" },
            ["daily_status_future"] = new[] { "БУДУЩИЙ ДЕНЬ", "UPCOMING DAY", "SONRAKİ GÜN" },
            ["daily_claim_btn"] = new[] { "ЗАБРАТЬ", "CLAIM", "AL" },
            ["daily_next_timer"] = new[] { "Следующая награда через: {0}", "Next reward in: {0}", "Sonraki ödül: {0}" },
            ["daily_all_claimed_today"] = new[] { "Награда за сегодня уже получена", "Today's reward has been claimed", "Bugünün ödülü alındı" },
            ["daily_clock_warning"] = new[] { "Обнаружен откат даты устройства. Награда откроется при верной дате UTC.", "Device date rollback detected. Reward unlocks on valid UTC date.", "Cihaz tarihi geri alınmış. Ödül geçerli UTC tarihinde açılır." },
            ["daily_reward_scrap_title"] = new[] { "Техно-лом", "Tech Scrap", "Tekno Hurda" },
            ["daily_reward_scrap_val"] = new[] { "+{0} Лома", "+{0} Scrap", "+{0} Hurda" },
            ["daily_reward_shards_title"] = new[] { "Осколки дронов", "Drone Shards", "Dron Parçaları" },
            ["daily_reward_shards_val"] = new[] { "+{0} Осколков", "+{0} Shards", "+{0} Parça" },
            ["daily_reward_shogun_desc"] = new[] { "Уникальный 3D-скин для танка", "Unique 3D tank skin", "Özel 3D tank kaplaması" },
            ["daily_reward_compensation"] = new[] { "Уже есть: +{0} Лома", "Owned: +{0} Scrap", "Mevcut: +{0} Hurda" },
            ["daily_reward_unique_drone_name"] = new[] { "Дрон Вольта", "Drone Volta", "Volta Dronu" },
            ["daily_reward_unique_drone_desc"] = new[] { "Уникальный дрон + {0} Осколков", "Unique drone + {0} Shards", "Özel dron + {0} Parça" },
            ["daily_reward_drone_unlocked_tag"] = new[] { "АКТИВИРОВАН", "UNLOCKED", "AÇILDI" },
            ["daily_claimed_toast_scrap"] = new[] { "Награда дня {0}: +{1} Лома", "Day {0} reward: +{1} Scrap", "Gün {0} ödülü: +{1} Hurda" },
            ["daily_claimed_toast_shards"] = new[] { "Награда дня {0}: +{1} Осколков", "Day {0} reward: +{1} Shards", "Gün {0} ödülü: +{1} Parça" },
            ["daily_claimed_toast_skin"] = new[] { "Награда дня {0}: открыт скин {1}!", "Day {0} reward: unlocked {1} skin!", "Gün {0} ödülü: {1} açıldı!" },
            ["daily_claimed_toast_skin_comp"] = new[] { "Скин уже есть! Компенсация: +{0} Лома", "Skin already owned! Compensation: +{0} Scrap", "Kaplama mevcut! Telafi: +{0} Hurda" },
            ["daily_claimed_toast_drone"] = new[] { "Награда дня 7: {0} и +{1} Осколков!", "Day 7 reward: {0} and +{1} Shards!", "Gün 7 ödülü: {0} ve +{1} Parça!" },
            ["skin_daily_reward_day2"] = new[] { "Награда за 2-й день входа", "Day 2 Login Reward", "2. Gün Giriş Ödülü" },

            // Система разблокировки возможностей (FeatureUnlockService)
            ["feature_unlock_banner_title"] = new[] { "НОВАЯ ВОЗМОЖНОСТЬ ОТКРЫТА!", "NEW FEATURE UNLOCKED!", "YENİ ÖZELLİK AÇILDI!" },
            ["feature_unlock_ok_btn"] = new[] { "ОТЛИЧНО", "GOT IT", "TAMAM" },
            ["feature_skins_name"] = new[] { "Скины танка", "Tank Skins", "Tank Kaplamaları" },
            ["feature_skins_desc"] = new[] { "Выбирайте окраску и 3D-образы для танка.", "Customize your tank with colors and 3D skins.", "Tankını renk ve 3D kaplamalarla özelleştir." },
            ["feature_daily_rewards_name"] = new[] { "Ежедневные награды", "Daily Rewards", "Günlük Ödüller" },
            ["feature_daily_rewards_desc"] = new[] { "Забирайте бонусы каждый день без потери серии.", "Claim bonuses every day without losing progress.", "İlerleme kaybetmeden her gün ödül al." },
            ["feature_endless_name"] = new[] { "Бесконечный режим", "Endless Mode", "Sonsuz Mod" },
            ["feature_endless_desc"] = new[] { "Испытайте билд против бесконечных волн врагов и боссов.", "Test your build against endless waves of enemies and bosses.", "Sonsuz düşman ve boss dalgalarına karşı kendini dene." },
            ["feature_challenges_name"] = new[] { "Особые испытания", "Special Challenges", "Özel Görevler" },
            ["feature_challenges_desc"] = new[] { "Специальные боевые условия и повышенные награды.", "Special combat modifiers with bonus rewards.", "Özel savaş koşulları ve ek ödüller." },
            ["feature_achievements_name"] = new[] { "Достижения", "Achievements", "Başarımlar" },
            ["feature_achievements_desc"] = new[] { "Выполняйте боевые задачи и получайте награды.", "Complete combat milestones to earn rewards.", "Ödül kazanmak için savaş hedeflerini tamamla." },
            ["feature_drones_name"] = new[] { "Боевые дроны", "Combat Drones", "Savaş Dronları" },
            ["feature_drones_desc"] = new[] { "Собирайте и улучшайте дронов из Осколков.", "Craft and upgrade combat drones using Shards.", "Parçalarla savaş dronları üret ve geliştir." },
            ["feature_skill_tree_name"] = new[] { "Дерево технологий", "Tech Tree", "Teknoloji Ağacı" },
            ["feature_skill_tree_desc"] = new[] { "Открывайте новые ветки деталей за Лом и повышайте шанс редкого дропа за Осколки.", "Unlock new part branches for Scrap and boost high-rarity drop odds with Shards.", "Hurda ile yeni parça dalları aç ve Parça ile yüksek nadirlik şansını artır." },
            ["feature_test_drive_name"] = new[] { "Тест-драйв", "Test Drive", "Test Sürüşü" },
            ["feature_test_drive_desc"] = new[] { "Пробуйте редкое орудие, дрона или 3D-скин бесплатно на 1 бой перед высадкой.", "Try a rare weapon, drone or 3D skin free for 1 battle before deployment.", "Savaştan önce 1 maç boyunca nadir silah, dron veya 3D kaplamayı ücretsiz dene." },
            ["feature_daily_contracts_name"] = new[] { "Ежедневные контракты", "Daily Contracts", "Günlük Sözleşmeler" },
            ["feature_daily_contracts_desc"] = new[] { "Выполняйте 3 боевые задачи в день и забирайте Лом, Осколки и бонусный сундук.", "Complete 3 combat tasks daily to earn Scrap, Shards and a bonus chest.", "Hurda, Parça ve bonus sandık için her gün 3 savaş görevi tamamla." },
            ["feature_commander_pass_name"] = new[] { "Пропуск Командира", "Commander Pass", "Komutan Bileti" },
            ["feature_commander_pass_desc"] = new[] { "Копите XP за бои и контракты, открывая 20 уровней наград без ограничения по времени.", "Earn XP from battles and contracts to unlock 20 reward levels with no time limit.", "Savaşlardan ve sözleşmelerden XP kazanıp süresiz 20 ödül seviyesini aç." },
            ["feature_lock_default"] = new[] { "Условие пока не выполнено", "Unlock requirement not met", "Açma koşulu henüz tamamlanmadı" },
            ["feature_lock_complete_run_1"] = new[] { "Завершите 1-й бой", "Complete your 1st battle", "İlk savaşı tamamla" },
            ["feature_lock_complete_mission_1"] = new[] { "Пройдите 1-ю миссию", "Complete Mission 1", "1. Görevi tamamla" },
            ["feature_lock_complete_mission_n"] = new[] { "Пройдите {0}-ю миссию", "Complete Mission {0}", "{0}. Görevi tamamla" },
            ["feature_lock_drones"] = new[] { "Победите первого босса и подберите Осколок дрона", "Defeat the first boss and pick up a Drone Shard", "İlk bossu yen ve bir Dron Parçası topla" },

            // Уникальные испытания (SpecialChallengeService)
            ["challenges_btn"] = new[] { "ИСПЫТАНИЯ", "CHALLENGES", "GÖREVLER" },
            ["challenges_title"] = new[] { "ОСОБЫЕ ИСПЫТАНИЯ", "SPECIAL CHALLENGES", "ÖZEL GÖREVLER" },
            ["ch_progress_counter"] = new[] { "Пройдено: {0}/{1}", "Cleared: {0}/{1}", "Tamamlanan: {0}/{1}" },
            ["ch_passive_summary_empty"] = new[] { "Пройдите испытания, чтобы открыть постоянные бонусы", "Clear challenges to unlock permanent bonuses", "Kalıcı bonuslar için görevleri tamamla" },
            ["ch_passive_summary_prefix"] = new[] { "Бонусы: {0}", "Bonuses: {0}", "Bonuslar: {0}" },
            ["ch_target_mission_1"] = new[] { "Промышленный аванпост", "Industrial Outpost", "Endüstriyel Karakol" },
            ["ch_target_mission_2"] = new[] { "Багровые пустоши", "Crimson Wasteland", "Kızıl Çorak Topraklar" },
            ["ch_target_mission_3"] = new[] { "Арктическая база", "Arctic Base", "Arktik Üssü" },
            ["ch_target_mission_4"] = new[] { "Ядро улья", "Alien Hive Core", "Uzaylı Kovan Çekirdeği" },
            ["ch_target_mission_5"] = new[] { "Токсичные болота", "Toxic Swamp", "Zehirli Bataklık" },
            ["ch_target_endless_meadow"] = new[] { "Бесконечный: Луг", "Endless: Meadow", "Sonsuz: Çayır" },
            ["ch_reward_line"] = new[] { "Награда: {0}  /  +{1} Лома  /  +{2} Осколков", "Reward: {0}  /  +{1} Scrap  /  +{2} Shards", "Ödül: {0}  /  +{1} Hurda  /  +{2} Parça" },
            ["ch_start_btn"] = new[] { "НАЧАТЬ", "START", "BAŞLA" },
            ["ch_claim_reward_btn"] = new[] { "ЗАБРАТЬ НАГРАДУ", "CLAIM REWARD", "ÖDÜLÜ AL" },
            ["ch_status_done"] = new[] { "ВЫПОЛНЕНО", "COMPLETED", "TAMAMLANDI" },
            ["ch_claimed_toast"] = new[] { "Получено навсегда: {0}  /  +{1} Лома  /  +{2} Осколков", "Permanent bonus: {0}  /  +{1} Scrap  /  +{2} Shards", "Kalıcı bonus: {0}  /  +{1} Hurda  /  +{2} Parça" },
            ["ch_result_banner_new"] = new[] { "Испытание пройдено: {0}! Заберите награду в ангаре", "Challenge cleared: {0}! Claim reward in Hangar", "Görev tamamlandı: {0}! Ödülü Hangarda al" },
            ["ch_result_banner_repeat"] = new[] { "Испытание пройдено снова: {0}", "Challenge cleared again: {0}", "Görev tekrar geçildi: {0}" },
            ["ch_stock_tank_equip_blocked"] = new[] { "Базовая сборка: нельзя ставить детали выше Редкой", "Stock Tank: modules above Rare are forbidden", "Standart Donanım: Nadir üstü parçalar yasak" },

            ["ch_glass_cannon_title"] = new[] { "Стеклянная пушка", "Glass Cannon", "Cam Top" },
            ["ch_glass_cannon_cond"] = new[] { "Макс. HP танка -50%, но ваш урон +40%.", "Tank Max HP -50%, but your damage +40%.", "Tank Maks. HP -50%, ancak hasarın +40%." },
            ["ch_glass_cannon_hud"] = new[] { "-50% HP / +40% Урон", "-50% HP / +40% Dmg", "-50% HP / +40% Hasar" },
            ["ch_glass_cannon_reward"] = new[] { "+15% к урону навсегда", "+15% permanent Damage", "+15% kalıcı Hasar" },

            ["ch_no_repairs_title"] = new[] { "Без ремонта", "No Repairs", "Tamir Yok" },
            ["ch_no_repairs_cond"] = new[] { "Аптечки, регенерация и любой хил отключены на весь забег.", "Medkits, regen and all healing disabled for the run.", "Tamir kitleri, yenilenme ve tüm iyileşme kapalı." },
            ["ch_no_repairs_hud"] = new[] { "Хил отключён", "No healing", "İyileşme yok" },
            ["ch_no_repairs_reward"] = new[] { "+25% к макс. HP навсегда", "+25% permanent Max HP", "+25% kalıcı Maks. HP" },

            ["ch_overdrive_title"] = new[] { "Форсаж", "Overdrive", "Aşırı Yük" },
            ["ch_overdrive_cond"] = new[] { "Враги быстрее на +25% и атакуют чаще. Таймер босса -20%.", "Enemies move +25% faster and attack sooner. Boss timer -20%.", "Düşmanlar +25% daha hızlı ve sık saldırır. Boss süresi -20%." },
            ["ch_overdrive_hud"] = new[] { "Враги +25% / Босс -20%", "Fast foes / Boss -20%", "Hızlı düşman / -20%" },
            ["ch_overdrive_reward"] = new[] { "+12% к скорости танка навсегда", "+12% permanent Move Speed", "+12% kalıcı Hız" },

            ["ch_stock_tank_title"] = new[] { "Базовая сборка", "Stock Tank", "Standart Donanım" },
            ["ch_stock_tank_cond"] = new[] { "Запрещены модули выше редкости Rare (Редкий) на весь забег.", "Tank modules capped at Rare rarity for the entire run.", "Tüm görevde tank parçaları Nadir seviyesiyle sınırlı." },
            ["ch_stock_tank_hud"] = new[] { "Модули до Rare", "Max Rare parts", "Maks. Nadir parça" },
            ["ch_stock_tank_reward"] = new[] { "+20% к лому навсегда", "+20% permanent Scrap Gain", "+20% kalıcı Hurda" },

            ["ch_titan_slayer_title"] = new[] { "Охотник на титанов", "Titan Slayer", "Titan Avcısı" },
            ["ch_titan_slayer_cond"] = new[] { "Победите финального босса в Токсичных болотах. Враги усилены на +25%.", "Defeat the final boss in Toxic Swamp. Enemies +25% stronger.", "Zehirli Bataklıktaki son bossu yen. Düşmanlar +25% daha güçlü." },
            ["ch_titan_slayer_hud"] = new[] { "Враги +25% HP/Урон", "Foes +25% HP/DMG", "Düşman +%25 HP/Hasar" },
            ["ch_titan_slayer_reward"] = new[] { "+20% к магниту сбора навсегда", "+20% permanent Magnet Radius", "+20% kalıcı Mıknatıs" },

            // Система достижений и званий (AchievementService)
            ["achievements_btn"] = new[] { "ДОСТИЖЕНИЯ", "ACHIEVEMENTS", "BAŞARIMLAR" },
            ["achievements_title"] = new[] { "ДОСТИЖЕНИЯ", "ACHIEVEMENTS", "BAŞARIMLAR" },
            ["ach_progress_format"] = new[] { "{0} / {1} ({2}%)", "{0} / {1} ({2}%)", "{0} / {1} ({2}%)" },
            ["ach_claim_all_btn"] = new[] { "ЗАБРАТЬ ВСЁ", "CLAIM ALL", "HEPSİNİ AL" },
            ["ach_claim_btn"] = new[] { "ЗАБРАТЬ", "CLAIM", "AL" },
            ["ach_claim_tier_btn"] = new[] { "ЗАБРАТЬ {0}", "CLAIM {0}", "AL {0}" },
            ["ach_claimed_status"] = new[] { "ПОЛУЧЕНО", "CLAIMED", "ALINDI" },
            ["ach_in_progress_status"] = new[] { "В ПРОЦЕССЕ", "IN PROGRESS", "DEVAM EDİYOR" },
            ["ach_secret_section"] = new[] { "СЕКРЕТНЫЕ ДОСТИЖЕНИЯ", "SECRET ACHIEVEMENTS", "GİZLİ BAŞARIMLAR" },
            ["ach_title_bar_label"] = new[] { "Звание в лидерборде:", "Leaderboard Title:", "Sıralama Unvanı:" },
            ["ach_change_title_btn"] = new[] { "СМЕНИТЬ", "CHANGE", "DEĞİŞTİR" },
            ["ach_title_picker_title"] = new[] { "ВЫБОР ЗВАНИЯ", "SELECT TITLE", "UNVAN SEÇ" },
            ["ach_title_picker_count"] = new[] { "Открыто званий: {0} / {1}", "Titles unlocked: {0} / {1}", "Açık unvan: {0} / {1}" },
            ["ach_no_title"] = new[] { "Без звания", "No Title", "Unvan Yok" },
            ["ach_title_reward_prefix"] = new[] { "Звание: {0}", "Title: {0}", "Unvan: {0}" },
            ["ach_title_tier3_hint"] = new[] { "III: {0}", "III: {0}", "III: {0}" },
            ["ach_reward_scrap"] = new[] { "+{0} Лома", "+{0} Scrap", "+{0} Hurda" },
            ["ach_reward_shards"] = new[] { "+{0} Осколков", "+{0} Shards", "+{0} Parça" },
            ["ach_tier_badge"] = new[] { "Ступень {0}", "Tier {0}", "Aşama {0}" },
            ["ach_tier_max"] = new[] { "МАКС.", "MAX", "MAKS." },
            ["ach_toast_header"] = new[] { "ДОСТИЖЕНИЕ ОТКРЫТО!", "ACHIEVEMENT UNLOCKED!", "BAŞARIM AÇILDI!" },
            ["ach_toast_secret_header"] = new[] { "СЕКРЕТНОЕ ДОСТИЖЕНИЕ!", "SECRET ACHIEVEMENT!", "GİZLİ BAŞARIM!" },
            ["ach_toast_master_header"] = new[] { "100% ДОСТИЖЕНИЙ!", "100% ACHIEVEMENTS!", "100% BAŞARIM!" },
            ["ach_toast_master_body"] = new[] { "Звание: Легенда полигона", "Title: Arena Legend", "Unvan: Arena Efsanesi" },
            ["ach_claimed_toast_summary"] = new[] { "Получено: {0}", "Claimed: {0}", "Alındı: {0}" },
            ["ach_claimed_toast_all"] = new[] { "Собрано наград: {0}", "Rewards claimed: {0}", "Alınan ödül: {0}" },
            ["ach_title_equipped_toast"] = new[] { "Звание: {0}", "Title: {0}", "Unvan: {0}" },
            ["ach_title_cleared_toast"] = new[] { "Звание снято", "Title cleared", "Unvan kaldırıldı" },

            // 6 накопительных достижений
            ["ach_kills_title"] = new[] { "Истребитель машин", "Machine Hunter", "Makine Avcısı" },
            ["ach_kills_desc"] = new[] { "Уничтожить врагов: {0}", "Destroy enemies: {0}", "Düşman imha et: {0}" },
            ["ach_bosses_title"] = new[] { "Охотник на титанов", "Titan Bane", "Titan Avcısı" },
            ["ach_bosses_desc"] = new[] { "Победить боссов и мини-боссов: {0}", "Defeat bosses and mini-bosses: {0}", "Boss ve mini-boss yen: {0}" },
            ["ach_decor_title"] = new[] { "Бульдозер", "Wrecker", "Buldozer" },
            ["ach_decor_desc"] = new[] { "Разрушить объектов декора: {0}", "Destroy decor objects: {0}", "Dekor nesnesi kır: {0}" },
            ["ach_scrap_title"] = new[] { "Стальной магнат", "Scrap Baron", "Hurda Baronu" },
            ["ach_scrap_desc"] = new[] { "Собрать техно-лома: {0}", "Collect tech scrap: {0}", "Tekno hurda topla: {0}" },
            ["ach_endless_title"] = new[] { "Бесконечный рубеж", "Endless Frontier", "Sonsuz Sınır" },
            ["ach_endless_desc"] = new[] { "Продержаться в бесконечном режиме: {0} сек", "Survive in Endless mode: {0} sec", "Sonsuz modda dayan: {0} sn" },
            ["ach_victories_title"] = new[] { "Ветеран передовой", "Frontline Veteran", "Cephe Gazisi" },
            ["ach_victories_desc"] = new[] { "Одержать побед в миссиях: {0}", "Win story missions: {0}", "Görev zaferi kazan: {0}" },

            // 8 разовых вех
            ["ach_mission1_title"] = new[] { "Боевое крещение", "Baptism of Fire", "Ateşten Vaftiz" },
            ["ach_mission1_desc"] = new[] { "Пройти Миссию 1", "Complete Mission 1", "Görev 1 tamamla" },
            ["ach_all_missions_title"] = new[] { "Покоритель секторов", "Sector Conqueror", "Sektör Fatihi" },
            ["ach_all_missions_desc"] = new[] { "Пройти все 5 сюжетных миссий", "Complete all 5 story missions", "5 hikaye görevini tamamla" },
            ["ach_mythic_one_title"] = new[] { "Мифическая мощь", "Mythic Power", "Mitik Güç" },
            ["ach_mythic_one_desc"] = new[] { "Подобрать деталь редкости Mythic", "Pick up a Mythic module", "Mitik parça bul" },
            ["ach_mythic_full_title"] = new[] { "Абсолютная сборка", "Full Mythic", "Tam Mitik" },
            ["ach_mythic_full_desc"] = new[] { "Одновременно надеть Mythic корпус, башню и ствол", "Equip Mythic hull, turret and weapon at once", "Aynı anda Mitik gövde, kule ve silah tak" },
            ["ach_challenge_one_title"] = new[] { "Первое испытание", "First Trial", "İlk Sınav" },
            ["ach_challenge_one_desc"] = new[] { "Пройти любое 1 особое испытание", "Complete any 1 special challenge", "1 özel görevi tamamla" },
            ["ach_challenge_all_title"] = new[] { "Мастер испытаний", "Trial Master", "Görev Ustası" },
            ["ach_challenge_all_desc"] = new[] { "Пройти все 5 особых испытаний", "Complete all 5 special challenges", "5 özel görevi tamamla" },
            ["ach_skins_3_title"] = new[] { "Коллекционер", "Collector", "Koleksiyoncu" },
            ["ach_skins_3_desc"] = new[] { "Открыть 3 новых скина", "Unlock 3 new skins", "3 yeni kaplama aç" },
            ["ach_daily_7_title"] = new[] { "Верный строю", "Loyal Pilot", "Sadık Pilot" },
            ["ach_daily_7_desc"] = new[] { "Забрать 7 ежедневных наград", "Claim 7 daily rewards", "7 günlük ödül al" },

            // 3 секретных достижения
            ["ach_secret_ruslan_title"] = new[] { "Тёмный рыцарь трассы", "Midnight Driver", "Gece Sürücüsü" },
            ["ach_secret_ruslan_desc"] = new[] { "Секретный код активирован", "Secret code redeemed", "Gizli kod kullanıldı" },
            ["ach_secret_architect_title"] = new[] { "Код Архитектора", "Architect's Cipher", "Mimarın Şifresi" },
            ["ach_secret_architect_desc"] = new[] { "Секретный код активирован", "Secret code redeemed", "Gizli kod kullanıldı" },
            ["ach_secret_victoria_title"] = new[] { "Знак Виктории", "Mark of Victoria", "Victoria İşareti" },
            ["ach_secret_victoria_desc"] = new[] { "Секретный код активирован", "Secret code redeemed", "Gizli kod kullanıldı" },

            // 18 званий
            ["title_steel_reaper"] = new[] { "Жнец стали", "Steel Reaper", "Çelik Biçici" },
            ["title_titan_slayer"] = new[] { "Гроза титанов", "Titan Slayer", "Titan Avcısı" },
            ["title_wrecker"] = new[] { "Разрушитель", "Wrecker", "Yıkıcı" },
            ["title_tycoon"] = new[] { "Магнат", "Tycoon", "Baron" },
            ["title_undying"] = new[] { "Бессмертный", "Undying", "Ölümsüz" },
            ["title_veteran"] = new[] { "Ветеран", "Veteran", "Gazi" },
            ["title_recruit"] = new[] { "Рекрут", "Recruit", "Acemi" },
            ["title_conqueror"] = new[] { "Покоритель", "Conqueror", "Fatih" },
            ["title_mythic_ace"] = new[] { "Мифический ас", "Mythic Ace", "Mitik As" },
            ["title_absolute"] = new[] { "Абсолют", "Absolute", "Mutlak" },
            ["title_challenger"] = new[] { "Испытатель", "Challenger", "Meydan Okuyan" },
            ["title_unbreakable"] = new[] { "Несокрушимый", "Unbreakable", "Kırılmaz" },
            ["title_collector"] = new[] { "Коллекционер", "Collector", "Koleksiyoncu" },
            ["title_guardsman"] = new[] { "Гвардеец", "Guardsman", "Muhafız" },
            ["title_arena_legend"] = new[] { "Легенда полигона", "Arena Legend", "Arena Efsanesi" },
            ["title_midnight_rider"] = new[] { "Ночной гонщик", "Midnight Rider", "Gece Yarışçısı" },
            ["title_architect"] = new[] { "Архитектор", "Architect", "Mimar" },
            ["title_victoria"] = new[] { "Виктория", "Victoria", "Victoria" },

            // Система дронов-помощников (пикапы, диалог осколка, обучение в ангаре)
            ["toast_drone_shard_picked"] = new[] { "Осколок дрона: +{0}", "Drone Shard: +{0}", "Dron Parçası: +{0}" },

            ["drone_shard_dlg_line1"] = new[] {
                "Постойте! Это редкий энергетический Осколок из ядра босса. Такие нужны для сборки и прокачки боевых дронов-помощников!",
                "Hold on! That is a rare energy Shard from the boss core. We use these to assemble and upgrade combat helper drones!",
                "Dur! Bu boss çekirdeğinden çıkan nadir bir enerji Parçası. Savaş destek dronlarını kurmak ve geliştirmek için kullanıyoruz!"
            },
            ["drone_shard_dlg_line2"] = new[] {
                "Отсек дронов в Ангаре разблокирован. После боя обязательно загляните туда, чтобы активировать поддержку.",
                "The Drone Bay in the Hangar is now unlocked. Be sure to check it out after this battle to deploy drone support.",
                "Hangardaki Dron Bölmesi artık açık. Destek dronunu devreye almak için savaştan sonra mutlaka uğra."
            },
            ["drone_shard_dlg_line3"] = new[] {
                "Не пропускайте Осколки с мини-боссов и финальных боссов — каждый приближает нас к новому дрону!",
                "Do not miss Shards dropped by mini-bosses and sector bosses — every piece brings a new drone closer!",
                "Mini-boss ve sektör bosslarından düşen Parçaları kaçırma — her biri yeni bir drona yaklaştırır!"
            },

            ["drone_hangar_tut_line1"] = new[] {
                "Добро пожаловать в отсек дронов! Стартовый мед-дрон Мира уже активирован и готов к вылету вместе с вашим танком.",
                "Welcome to the Drone Bay! Your starter repair drone Mira is already unlocked and ready to fly alongside your tank.",
                "Dron Bölmesine hoş geldin! Başlangıç tamir dronu Mira hazır ve tankınla birlikte uçmaya bekliyor."
            },
            ["drone_hangar_tut_line2"] = new[] {
                "Осколки, добытые с боссов, тратятся на разблокировку новых дронов и их усиление до 5-го уровня.",
                "Shards looted from bosses are spent to unlock new drones and upgrade them up to level 5.",
                "Bosslardan toplanan Parçalar yeni dronları açmak ve onları 5. seviyeye kadar geliştirmek için kullanılır."
            },
            ["drone_hangar_tut_line3"] = new[] {
                "На 5-м уровне каждый дрон открывает уникальное усиление для танка, которое можно прокачивать дальше за Осколки!",
                "At level 5, every drone unlocks a unique tank ability bonus that you can upgrade even further with Shards!",
                "5. seviyede her dron, Parçalarla daha da geliştirebileceğin özel bir tank yeteneği açar!"
            },

            // UI экрана дронов в Ангаре и итогов боя
            ["drones_btn"] = new[] { "ДРОНЫ", "DRONES", "DRONLAR" },
            ["drones_modal_title"] = new[] { "ОТСЕК ДРОНОВ", "DRONE BAY", "DRON BÖLMESİ" },
            ["drones_status_equipped"] = new[] { "ВЫБРАН", "EQUIPPED", "SEÇİLİ" },
            ["drones_status_unlocked_lvl"] = new[] { "Ур. {0}", "Lvl {0}", "Sev. {0}" },
            ["drones_status_locked"] = new[] { "ЗАКРЫТ", "LOCKED", "KİLİTLİ" },
            ["drones_equip_btn"] = new[] { "ВЫБРАТЬ", "EQUIP", "SEÇ" },
            ["drones_equipped_btn"] = new[] { "ЭКИПИРОВАН", "EQUIPPED", "SEÇİLİ" },
            ["drones_unlock_btn"] = new[] { "ОТКРЫТЬ ({0})", "UNLOCK ({0})", "AÇ ({0})" },
            ["drones_upgrade_btn"] = new[] { "УЛУЧШИТЬ (Ур. {0} → {1})  [{2}]", "UPGRADE (Lvl {0} → {1})  [{2}]", "GELİŞTİR (Sev. {0} → {1})  [{2}]" },
            ["drones_mastery_btn"] = new[] { "УСИЛИТЬ СПОСОБНОСТЬ (М. {0} → {1})  [{2}]", "BOOST ABILITY (M. {0} → {1})  [{2}]", "YETENEK ARTIR (U. {0} → {1})  [{2}]" },
            ["drones_daily_reward_lock"] = new[] { "Награда за 7-й день ежедневного входа", "Day 7 Daily Login Reward", "7. Gün Giriş Ödülü" },
            ["drones_daily_reward_btn"] = new[] { "ЕЖЕДНЕВНЫЕ НАГРАДЫ", "DAILY REWARDS", "GÜNLÜK ÖDÜLLER" },
            ["drones_max_badge"] = new[] { "МАКСИМУМ", "MAX", "MAKS." },
            ["drones_level_header"] = new[] { "Уровень дрона: {0} / {1}", "Drone Level: {0} / {1}", "Dron Seviyesi: {0} / {1}" },
            ["drones_stats_header"] = new[] { "ХАРАКТЕРИСТИКИ", "STATS", "ÖZELLİKLER" },
            ["drones_ability_header"] = new[] { "УСИЛЕНИЕ ТАНКА (Ур. 5)", "TANK BONUS (Lvl 5)", "TANK BONUSU (Sev. 5)" },
            ["drones_mastery_label"] = new[] { "Мастерство: {0} / {1}", "Mastery: {0} / {1}", "Ustalık: {0} / {1}" },
            ["drones_ability_locked_hint"] = new[] { "Откроется на 5-м уровне дрона", "Unlocks at Drone Level 5", "Dron 5. seviyede açılır" },
            ["drones_shards_short"] = new[] { "Осколки: {0}", "Shards: {0}", "Parça: {0}" },
            ["drones_not_enough_shards"] = new[] { "Недостаточно Осколков", "Not enough Shards", "Yetersiz Parça" },
            ["drones_result_shards"] = new[] { "Осколки: +{0}", "Shards: +{0}", "Parça: +{0}" },

            // Численные характеристики дронов
            ["drone_stat_mira_heal"] = new[] { "Лечение: {0:0.#} HP/с", "Repair: {0:0.#} HP/s", "Onarım: {0:0.#} HP/sn" },
            ["drone_stat_mira_heal_next"] = new[] { "Лечение: {0:0.#} → {1:0.#} HP/с", "Repair: {0:0.#} → {1:0.#} HP/s", "Onarım: {0:0.#} → {1:0.#} HP/sn" },
            ["drone_stat_mira_mastery"] = new[] { "Вампиризм: {0:0.#}% (лимит {1:0} HP/с)", "Lifesteal: {0:0.#}% (cap {1:0} HP/s)", "Can Çalma: %{0:0.#} (limit {1:0} HP/sn)" },
            ["drone_stat_mira_mastery_next"] = new[] { "Вампиризм: {0:0.#}% → {1:0.#}% (лимит {2:0} → {3:0} HP/с)", "Lifesteal: {0:0.#}% → {1:0.#}% (cap {2:0} → {3:0} HP/s)", "Can Çalma: %{0:0.#} → %{1:0.#} (limit {2:0} → {3:0} HP/sn)" },

            ["drone_stat_kira_dmg"] = new[] { "Урон: {0:0.#} | Ожог: {1:0} DPS | КД: {2:0.00}с", "Damage: {0:0.#} | Burn: {1:0} DPS | CD: {2:0.00}s", "Hasar: {0:0.#} | Yanma: {1:0} DPS | BS: {2:0.00}sn" },
            ["drone_stat_kira_dmg_next"] = new[] { "Урон: {0:0.#} → {1:0.#} | Ожог: {2:0} → {3:0} DPS | КД: {4:0.00} → {5:0.00}с", "Damage: {0:0.#} → {1:0.#} | Burn: {2:0} → {3:0} DPS | CD: {4:0.00} → {5:0.00}s", "Hasar: {0:0.#} → {1:0.#} | Yanma: {2:0} → {3:0} DPS | BS: {4:0.00} → {5:0.00}sn" },
            ["drone_stat_kira_mastery"] = new[] { "Поджог снарядов: {0:0} DPS ({1:0.#}с)", "Ignite Shots: {0:0} DPS ({1:0.#}s)", "Ateşli Mermi: {0:0} DPS ({1:0.#}sn)" },
            ["drone_stat_kira_mastery_next"] = new[] { "Поджог снарядов: {0:0} → {1:0} DPS ({2:0.#} → {3:0.#}с)", "Ignite Shots: {0:0} → {1:0} DPS ({2:0.#} → {3:0.#}s)", "Ateşli Mermi: {0:0} → {1:0} DPS ({2:0.#} → {3:0.#}sn)" },

            ["drone_stat_iris_dmg"] = new[] { "Урон: {0:0.#} | Заморозка: {1:0.#}с | Радиус: {2:0.#}м | КД: {3:0.0}с", "Damage: {0:0.#} | Freeze: {1:0.#}s | Radius: {2:0.#}m | CD: {3:0.0}s", "Hasar: {0:0.#} | Donma: {1:0.#}sn | Yarıçap: {2:0.#}m | BS: {3:0.0}sn" },
            ["drone_stat_iris_dmg_next"] = new[] { "Урон: {0:0.#} → {1:0.#} | Заморозка: {2:0.#} → {3:0.#}с | Радиус: {4:0.#} → {5:0.#}м | КД: {6:0.0} → {7:0.0}с", "Damage: {0:0.#} → {1:0.#} | Freeze: {2:0.#} → {3:0.#}s | Radius: {4:0.#} → {5:0.#}m | CD: {6:0.0} → {7:0.0}s", "Hasar: {0:0.#} → {1:0.#} | Donma: {2:0.#} → {3:0.#}sn | Yarıçap: {4:0.#} → {5:0.#}m | BS: {6:0.0} → {7:0.0}sn" },
            ["drone_stat_iris_mastery"] = new[] { "Замедление снарядов: -{0:0}% ({1:0.#}с)", "Slowing Shots: -{0:0}% ({1:0.#}s)", "Yavaşlatma: -%{0:0} ({1:0.#}sn)" },
            ["drone_stat_iris_mastery_next"] = new[] { "Замедление снарядов: -{0:0}% → -{1:0}% ({2:0.#} → {3:0.#}с)", "Slowing Shots: -{0:0}% → -{1:0}% ({2:0.#} → {3:0.#}s)", "Yavaşlatma: -%{0:0} → -%{1:0} ({2:0.#} → {3:0.#}sn)" },

            ["drone_stat_nova_shield"] = new[] { "Перезарядка сферы: {0:0.#}с", "Shield Recharge: {0:0.#}s", "Kalkan Yenileme: {0:0.#}sn" },
            ["drone_stat_nova_shield_next"] = new[] { "Перезарядка сферы: {0:0.#} → {1:0.#}с", "Shield Recharge: {0:0.#} → {1:0.#}s", "Kalkan Yenileme: {0:0.#} → {1:0.#}sn" },
            ["drone_stat_nova_mastery"] = new[] { "Фронтальный щит дула: {0:0} град.", "Frontal Muzzle Shield: {0:0} deg", "Ön Namlu Kalkanı: {0:0} derece" },
            ["drone_stat_nova_mastery_next"] = new[] { "Фронтальный щит дула: {0:0} → {1:0} град.", "Frontal Muzzle Shield: {0:0} → {1:0} deg", "Ön Namlu Kalkanı: {0:0} → {1:0} derece" },

            ["drone_stat_volta_chain"] = new[] { "Урон: {0:0.#} | Цепи: {1} цели | КД: {2:0.00}с", "Damage: {0:0.#} | Chain: {1} targets | CD: {2:0.00}s", "Hasar: {0:0.#} | Zincir: {1} hedef | BS: {2:0.00}sn" },
            ["drone_stat_volta_chain_next"] = new[] { "Урон: {0:0.#} → {1:0.#} | Цепи: {2} → {3} цели | КД: {4:0.00} → {5:0.00}с", "Damage: {0:0.#} → {1:0.#} | Chain: {2} → {3} targets | CD: {4:0.00} → {5:0.00}s", "Hasar: {0:0.#} → {1:0.#} | Zincir: {2} → {3} hedef | BS: {4:0.00} → {5:0.00}sn" },
            ["drone_stat_volta_mastery"] = new[] { "Цепная молния от крита: {0} цели", "Crit Chain Lightning: {0} targets", "Kritik Zincir Yıldırım: {0} hedef" },
            ["drone_stat_volta_mastery_next"] = new[] { "Цепная молния от крита: {0} → {1} цели", "Crit Chain Lightning: {0} → {1} targets", "Kritik Zincir Yıldırım: {0} → {1} hedef" },

            // Ветки деталей и типы шасси (Дерево навыков / технологий)
            ["branch_Tracked"] = new[] { "Гусеничные основы", "Tracked Hulls", "Paletli Gövdeler" },
            ["branch_Walker"] = new[] { "Шагоходы", "Walkers", "Yürüyenler" },
            ["branch_Hover"] = new[] { "Ховеры", "Hovers", "Hoverler" },
            ["branch_StandardTurret"] = new[] { "Танковые башни", "Standard Turrets", "Standart Kuleler" },
            ["branch_TacticalTurret"] = new[] { "Тактические башни", "Tactical Turrets", "Taktik Kuleler" },
            ["locomotion_Tracked"] = new[] { "Гусеницы", "Tracked", "Paletli" },
            ["locomotion_Walker"] = new[] { "Шагоход", "Walker", "Yürüyen" },
            ["locomotion_Hover"] = new[] { "Ховер", "Hover", "Hover" },

            // 6 новых корпусов: 3 Шагохода + 3 Ховера
            ["hull_walker_strider_title"] = new[] { "Страйдер", "Strider", "Strider" },
            ["hull_walker_strider_desc"] = new[] {
                "+65 прочность, +28% скорость, +8% броня, +2,5 регенерация, +8% скорострельность",
                "+65 HP, +28% Speed, +8% Armor, +2.5 Regen, +8% Fire Rate",
                "+65 Can, +28% Hız, +8% Zırh, +2.5 Yenilenme, +8% Atış Hızı"
            },
            ["hull_walker_strider_mythic"] = new[] {
                "МИФ: Кинетический шаг — в движении скорострельность плавно растёт до +20%",
                "MYTH: Kinetic Stride — moving ramps weapon fire rate up to +20%",
                "MİT: Kinetik Adım — hareket halinde atış hızı kademeli olarak +20% artar"
            },

            ["hull_walker_arachnid_title"] = new[] { "Арахнид", "Arachnid", "Arachnid" },
            ["hull_walker_arachnid_desc"] = new[] {
                "+150 прочность, +18% броня, +14% скорость, +4,5 регенерация, +1 магнит",
                "+150 HP, +18% Armor, +14% Speed, +4.5 Regen, +1 Magnet",
                "+150 Can, +18% Zırh, +14% Hız, +4.5 Yenilenme, +1 Mıknatıs"
            },
            ["hull_walker_arachnid_mythic"] = new[] {
                "МИФ: Сейсмоудар — каждые 4,5с удар по земле вокруг танка (урон и отталкивание)",
                "MYTH: Seismic Slam — every 4.5s slams nearby enemies (AoE damage and knockback)",
                "MİT: Sismik Darbe — 4.5sn'de bir yakındaki düşmanlara alan hasarı ve itme"
            },

            ["hull_walker_colossus_title"] = new[] { "Колосс", "Colossus", "Colossus" },
            ["hull_walker_colossus_desc"] = new[] {
                "+460 прочность, +38% броня, -8% скорость, +9 регенерация",
                "+460 HP, +38% Armor, -8% Speed, +9 Regen",
                "+460 Can, +38% Zırh, -8% Hız, +9 Yenilenme"
            },
            ["hull_walker_colossus_mythic"] = new[] {
                "МИФ: Осадная опора — стоя >0,8с: -25% входящего урона и +25% урона оружия",
                "MYTH: Siege Anchor — standing still >0.8s: -25% damage taken and +25% weapon damage",
                "MİT: Kuşatma Çapası — 0.8sn sabit durunca: -25% alınan hasar ve +25% silah hasarı"
            },

            ["hull_hover_dart_title"] = new[] { "Дарт", "Dart", "Dart" },
            ["hull_hover_dart_desc"] = new[] {
                "+35 прочность, +48% скорость, +2 регенерация, +1,5 магнит",
                "+35 HP, +48% Speed, +2 Regen, +1.5 Magnet",
                "+35 Can, +48% Hız, +2 Yenilenme, +1.5 Mıknatıs"
            },
            ["hull_hover_dart_mythic"] = new[] {
                "МИФ: Ионный след — на высокой скорости оставляет энергозоны с периодическим уроном",
                "MYTH: Ion Trail — at high speed leaves energy zones that damage pursuers over time",
                "MİT: İyon İzi — yüksek hızda takip edenlere süreli hasar veren enerji alanları bırakır"
            },

            ["hull_hover_manta_title"] = new[] { "Манта", "Manta", "Manta" },
            ["hull_hover_manta_desc"] = new[] {
                "+120 прочность, +22% скорость, +12% броня, +4 регенерация, +4 магнит",
                "+120 HP, +22% Speed, +12% Armor, +4 Regen, +4 Magnet",
                "+120 Can, +22% Hız, +12% Zırh, +4 Yenilenme, +4 Mıknatıs"
            },
            ["hull_hover_manta_mythic"] = new[] {
                "МИФ: Репульсорный рывок — резкий разворот выпускает ударную волну (КД 4с)",
                "MYTH: Repulsor Dash — sharp turn emits a knockback shockwave (4s CD)",
                "MİT: İtici Atılım — keskin dönüşte itici şok dalgası yayar (4sn BS)"
            },

            ["hull_hover_aegis_title"] = new[] { "Эгида", "Aegis", "Aegis" },
            ["hull_hover_aegis_desc"] = new[] {
                "+340 прочность, +32% броня, +6% скорость, +7 регенерация",
                "+340 HP, +32% Armor, +6% Speed, +7 Regen",
                "+340 Can, +32% Zırh, +6% Hız, +7 Yenilenme"
            },
            ["hull_hover_aegis_mythic"] = new[] {
                "МИФ: Кинетический контур — в движении копит энергощит до 25% макс. HP",
                "MYTH: Kinetic Circuit — moving charges an absorbing shield up to 25% Max HP",
                "MİT: Kinetik Devre — hareket halinde maks. HP'nin %25'ine kadar kalkan şarj eder"
            },

            // 3 новые тактические башни: TwinSync / PulseCore / Orbital
            ["turret_twinsync_title"] = new[] { "Эхо-синхронизатор", "Echo Synchronizer", "Yankı Senkronizatörü" },
            ["turret_twinsync_desc"] = new[] {
                "После каждого выстрела через 0,12с выпускает бесплатный эхо-выстрел (50% урона) в текущем направлении ствола",
                "After every primary shot fires a free echo shot (50% damage) 0.12s later along the current barrel direction",
                "Her ana atıştan 0.12sn sonra namlu yönünde ücretsiz yankı atışı (%50 hasar) yapar"
            },
            ["turret_twinsync_mythic"] = new[] {
                "МИФ: Перегрузка эха — каждый 3-й эхо-выстрел наносит 100% урона и гарантированный крит",
                "MYTH: Echo Overload — every 3rd echo shot deals 100% damage and is a guaranteed crit",
                "MİT: Yankı Aşırı Yükü — her 3. yankı atışı %100 hasar ve kesin kritik vurur"
            },

            ["turret_pulsecore_title"] = new[] { "Реактивный контур", "Reactive Circuit", "Reaktif Devre" },
            ["turret_pulsecore_desc"] = new[] {
                "Копит заряд от выстрелов и попаданий. На 100% выпускает ударную волну с уроном и сильным отталкиванием",
                "Charges from shots and incoming hits. At 100% unleashes a shockwave with AoE damage and strong knockback",
                "Atışlardan ve alınan hasardan şarj olur. %100'de alan hasarı ve güçlü itme veren şok dalgası yayar"
            },
            ["turret_pulsecore_mythic"] = new[] {
                "МИФ: Защитный сброс — волна уничтожает вражеские снаряды в радиусе и даёт +30% скорострельности на 2с",
                "MYTH: Defensive Discharge — shockwave destroys enemy projectiles in radius and grants +30% Fire Rate for 2s",
                "MİT: Savunma Boşaltımı — şok dalgası menzildeki düşman mermilerini yok eder ve 2sn +%30 Atış Hızı verir"
            },

            ["turret_orbital_title"] = new[] { "Орбитальный маяк", "Orbital Beacon", "Yörünge İşareti" },
            ["turret_orbital_desc"] = new[] {
                "Регулярно вызывает орбитальный луч по плотной группе врагов или боссу, игнорируя стены и препятствия",
                "Periodically calls down an orbital beam on the densest enemy cluster or boss, ignoring walls and cover",
                "Düzenli olarak en yoğun düşman grubuna veya bossa duvarları yok sayan yörünge ışını indirir"
            },
            ["turret_orbital_mythic"] = new[] {
                "МИФ: Двойная калибровка — через 0,55с падает второй залп, оставляя выжженную DoT-зону на 3,5с",
                "MYTH: Double Calibration — a second strike lands 0.55s later, leaving a scorched DoT zone for 3.5s",
                "MİT: Çift Kalibrasyon — 0.55sn sonra ikinci ışın iner ve 3.5sn süreli hasar bölgesi bırakır"
            },

            // Ветки орудий (для будущего UI Дерева навыков и карточек)
            ["branch_Kinetic"] = new[] { "Кинетическое оружие", "Kinetic Weapons", "Kinetik Silahlar" },
            ["branch_Plasma"] = new[] { "Плазменное оружие", "Plasma Weapons", "Plazma Silahları" },
            ["branch_Rocket"] = new[] { "Ракетное оружие", "Rocket Weapons", "Roket Silahları" },
            ["branch_Laser"] = new[] { "Лазерное оружие", "Laser Weapons", "Lazer Silahları" },

            // 9 новых орудий: Плазма / Ракеты / Лазеры
            ["weapon_plasma_pulse_title"] = new[] { "Импульсный бластер", "Pulse Blaster", "Darbe Blasterı" },
            ["weapon_plasma_pulse_desc"] = new[] {
                "Скоростная стрельба циан-сгустками плазмы из двух стволов",
                "Rapid-fire twin-alternating cyan plasma bolts",
                "Çift namlulu hızlı camgöbeği plazma atışları"
            },
            ["weapon_plasma_pulse_mythic"] = new[] {
                "МИФ: Перегрузка — каждый 5-й выстрел выпускает большой нестабильный шар со взрывом по области",
                "MYTH: Overload — every 5th shot fires an enlarged unstable plasma sphere with AoE blast",
                "MİT: Aşırı Yük — her 5. atış alan etkili büyük dengesiz plazma küresi fırlatır"
            },

            ["weapon_plasma_mortar_title"] = new[] { "Плазма-мортира", "Plasma Mortar", "Plazma Havanı" },
            ["weapon_plasma_mortar_desc"] = new[] {
                "Крупный медленный лайм-шар плазмы с высоким уроном и большим взрывом",
                "Slow, heavy lime plasma orb with high damage and wide blast radius",
                "Yüksek hasarlı ve geniş patlamalı ağır yeşil plazma küresi"
            },
            ["weapon_plasma_mortar_mythic"] = new[] {
                "МИФ: Расплавленная зона — взрыв оставляет на 3с плазменную лужу с DoT-уроном каждые 0,4с",
                "MYTH: Molten Zone — blast leaves a glowing plasma pool for 3s dealing DoT every 0.4s",
                "MİT: Eriyik Alan — patlama 3sn boyunca her 0.4sn hasar veren plazma göleti bırakır"
            },

            ["weapon_plasma_arc_title"] = new[] { "Волновой излучатель", "Arc Emitter", "Ark Yayıcı" },
            ["weapon_plasma_arc_desc"] = new[] {
                "Широкая горизонтальная дуга плазмы, пробивающая толпу врагов насквозь",
                "Wide horizontal plasma wave piercing straight through enemy groups",
                "Düşman gruplarını delip geçen geniş yatay plazma dalgası"
            },
            ["weapon_plasma_arc_mythic"] = new[] {
                "МИФ: Пробой брони — задетые враги получают +25% входящего урона на 3с",
                "MYTH: Armor Break — hit enemies take +25% incoming damage from all sources for 3s",
                "MİT: Zırh Kırma — isabet alan düşmanlar 3sn +%25 hasar alır"
            },

            ["weapon_rocket_swarm_title"] = new[] { "Кассетный рой", "Swarm Pod", "Sürü Podu" },
            ["weapon_rocket_swarm_desc"] = new[] {
                "Веер из 3–4 самонаводящихся микроракет по разным ближайшим целям",
                "Fan volley of 3–4 homing micro-rockets locking onto different nearby targets",
                "Farklı yakın hedeflere kilitlenen 3–4 güdümlü mikro roket salvosu"
            },
            ["weapon_rocket_swarm_mythic"] = new[] {
                "МИФ: Рой — гибель врага от ракеты выпускает 2 дополнительные мини-ракеты (глубина 1)",
                "MYTH: Swarm — enemy killed by a rocket spawns 2 homing mini-rockets (depth limit 1)",
                "MİT: Sürü — roketle ölen düşmandan 2 güdümlü mini roket fırlar (derinlik 1)"
            },

            ["weapon_rocket_hunter_title"] = new[] { "Охотник", "Hunter Launcher", "Avcı Fırlatıcı" },
            ["weapon_rocket_hunter_desc"] = new[] {
                "Тяжёлые самонаводящиеся ракеты с приоритетом Босса, мини-босса и целей с макс. HP",
                "Heavy homing rockets prioritizing Boss, mini-boss, or highest HP enemy in range",
                "Boss, mini-boss veya en yüksek HP'li hedefe kilitlenen ağır güdümlü roketler"
            },
            ["weapon_rocket_hunter_mythic"] = new[] {
                "МИФ: Кластерная боеголовка — взрыв разбрасывает 3 мини-заряда с детонацией через 0,25с",
                "MYTH: Cluster Warhead — explosion scatters 3 bomblets that detonate 0.25s later",
                "MİT: Parçalı Başlık — patlama 0.25sn sonra patlayan 3 mini bomba saçar"
            },

            ["weapon_rocket_salvo_title"] = new[] { "Реактивный залп", "Salvo Barrage", "Salvo Yaylımı" },
            ["weapon_rocket_salvo_desc"] = new[] {
                "Быстрый веер из 4 неуправляемых ракет с мощным отталкиванием врагов",
                "Fast fan of 4 unguided rockets delivering explosive damage and strong knockback",
                "Güçlü itme ve patlama hasarı veren 4 güdümsüz roketlik hızlı yaylım"
            },
            ["weapon_rocket_salvo_mythic"] = new[] {
                "МИФ: Выжженная земля — расширенный радиус взрыва и статус горения на 3с",
                "MYTH: Scorched Earth — larger blast radius and applies Burn for 3s",
                "MİT: Yanmış Toprak — daha geniş patlama alanı ve 3sn yanma etkisi"
            },

            ["weapon_laser_beam_title"] = new[] { "Термический луч", "Thermal Beam", "Termal Işın" },
            ["weapon_laser_beam_desc"] = new[] {
                "Непрерывный луч с разогревом от 1,0x до 2,2x DPS за 3с на одной цели",
                "Continuous beam ramping DPS from 1.0x to 2.2x over 3s on the same target",
                "Aynı hedefte 3sn içinde hasarı 1.0x'ten 2.2x'e çıkaran sürekli ışın"
            },
            ["weapon_laser_beam_mythic"] = new[] {
                "МИФ: Прожиг — на макс. разогреве луч пробивает цель насквозь до конца дальности",
                "MYTH: Melt-Through — at max heat the beam pierces through targets to full range",
                "MİT: Delip Geçme — tam ısıda ışın hedefleri son menzile kadar delip geçer"
            },

            ["weapon_laser_burst_title"] = new[] { "Импульсный лазер", "Burst Laser", "Seri Lazer" },
            ["weapon_laser_burst_desc"] = new[] {
                "Мгновенные очереди из 3 маджента-импульсов с повышенным шансом крита",
                "Instant 3-pulse magenta laser bursts with elevated critical hit chance",
                "Yüksek kritik şanslı anlık 3'lü mor lazer serisi"
            },
            ["weapon_laser_burst_mythic"] = new[] {
                "МИФ: Зеркальный рикошет — каждый крит-импульс рикошетит в 1–2 ближайших врагов",
                "MYTH: Mirror Ricochet — every crit pulse reflects to 1–2 nearby enemies",
                "MİT: Ayna Sekmesi — her kritik darbe yakındaki 1–2 düşmana seker"
            },

            ["weapon_laser_prism_title"] = new[] { "Призматическая пушка", "Prism Cannon", "Prizma Topu" },
            ["weapon_laser_prism_desc"] = new[] {
                "Циан-белый луч, расщепляющийся от цели на 2 тонких вторичных луча",
                "Cyan-white beam that automatically splits from the target to 2 nearby enemies",
                "Hedeften yakındaki 2 düşmana bölünen camgöbeği-beyaz ışın"
            },
            ["weapon_laser_prism_mythic"] = new[] {
                "МИФ: Фотонная вспышка — гибель врага от луча вызывает световую вспышку с AoE-уроном",
                "MYTH: Photon Flash — killing an enemy with the beam triggers an AoE light flash",
                "MİT: Foton Parlaması — ışınla ölen düşman alan hasarı veren ışık patlaması yaratır"
            },

            // Дерево навыков / Технологий (SkillTreeService + SkillTreeModalView + обучение)
            ["skill_tree_btn"] = new[] { "ТЕХНОЛОГИИ", "TECH TREE", "TEKNOLOJİ" },
            ["skill_tree_title"] = new[] { "ДЕРЕВО ТЕХНОЛОГИЙ", "TECH TREE", "TEKNOLOJİ AĞACI" },
            ["skill_tree_tab_hulls"] = new[] { "КОРПУСА", "HULLS", "GÖVDELER" },
            ["skill_tree_tab_turrets"] = new[] { "БАШНИ", "TURRETS", "KULELER" },
            ["skill_tree_tab_weapons"] = new[] { "ОРУЖИЕ", "WEAPONS", "SİLAHLAR" },
            ["skill_tree_base_badge"] = new[] { "БАЗОВАЯ ВЕТКА", "BASE BRANCH", "TEMEL DAL" },
            ["skill_tree_unlocked_default"] = new[] { "ОТКРЫТО ПО УМОЛЧАНИЮ", "UNLOCKED BY DEFAULT", "VARSAYILAN AÇIK" },
            ["skill_tree_status_unlocked"] = new[] { "ОТКРЫТА", "UNLOCKED", "AÇIK" },
            ["skill_tree_status_available"] = new[] { "ДОСТУПНА", "AVAILABLE", "HAZIR" },
            ["skill_tree_status_locked"] = new[] { "ЗАКРЫТА", "LOCKED", "KİLİTLİ" },
            ["skill_tree_scrap_cost_short"] = new[] { "{0} Лома", "{0} Scrap", "{0} Hurda" },
            ["skill_tree_unlock_btn"] = new[] { "ОТКРЫТЬ ЗА {0} ЛОМА", "UNLOCK FOR {0} SCRAP", "{0} HURDA İLE AÇ" },
            ["skill_tree_unlock_parent_hint"] = new[] { "Сначала откройте: {0}", "Unlock first: {0}", "Önce aç: {0}" },
            ["skill_tree_rarity_header"] = new[] { "ПАРАМЕТРЫ ПО РЕДКОСТИ", "STATS BY RARITY", "NADİRLİĞE GÖRE ÖZELLİKLER" },
            ["skill_tree_rarity_scaled_note"] = new[] { "Предпросмотр. В бою выпадает только Мифический вариант.", "Preview stats. Only the Mythic tier drops in combat.", "Önizleme. Savaşta yalnızca Mitik seviye düşer." },
            ["skill_tree_mythic_header"] = new[] { "МИФИЧЕСКИЙ БОНУС", "MYTHIC BONUS", "MİTİK BONUS" },
            ["skill_tree_mythic_none"] = new[] { "Без особого мифического эффекта", "No special mythic bonus", "Özel mitik bonus yok" },
            ["skill_tree_boost_label"] = new[] { "Шанс редкого дропа: Ур. {0}/5 (+{1}%)", "High-rarity drop chance: Lvl {0}/5 (+{1}%)", "Nadir düşme şansı: Sev. {0}/5 (+{1}%)" },
            ["skill_tree_boost_btn"] = new[] { "УЛУЧШИТЬ ЗА {0} ОСКОЛКОВ", "UPGRADE FOR {0} SHARDS", "{0} PARÇA İLE GELİŞTİR" },
            ["skill_tree_boost_max"] = new[] { "МАКС. (+100% К ШАНСУ)", "MAX (+100% BONUS)", "MAKS. (+100% BONUS)" },
            ["skill_tree_boost_locked_hint"] = new[] { "Откройте деталь, чтобы усиливать шанс редкости", "Unlock module to boost rarity drop chance", "Nadirlik şansını artırmak için parçayı aç" },
            ["skill_tree_unlocked_toast"] = new[] { "Чертеж открыт: {0}!", "Blueprint unlocked: {0}!", "Plan açıldı: {0}!" },
            ["skill_tree_boosted_toast"] = new[] { "{0}: шанс редкого дропа Ур. {1}/5", "{0}: rarity boost Lvl {1}/5", "{0}: nadirlik artışı Sev. {1}/5" },
            ["skill_tree_stat_base_hp"] = new[] { "Базовая прочность", "Base HP", "Temel Can" },
            ["skill_tree_stat_base_speed"] = new[] { "Базовая скорость", "Base Speed", "Temel Hız" },
            ["skill_tree_stat_base_turn"] = new[] { "Базовый поворот", "Base Turn Speed", "Temel Dönüş" },
            ["skill_tree_stat_echo_dmg"] = new[] { "Урон эхо-выстрела", "Echo Shot Damage", "Yankı Hasarı" },
            ["skill_tree_stat_pulse_dmg"] = new[] { "Урон импульса", "Pulse Wave Damage", "Dalga Hasarı" },
            ["skill_tree_stat_pulse_rad"] = new[] { "Радиус импульса", "Pulse Wave Radius", "Dalga Alanı" },
            ["skill_tree_stat_orbital_cd"] = new[] { "Интервал маяка", "Orbital Interval", "Yörünge Süresi" },
            ["skill_tree_stat_orbital_dmg"] = new[] { "Урон маяка", "Orbital Strike", "Yörünge Hasarı" },
            ["skill_tree_select_hint"] = new[] { "Выберите узел в дереве", "Select a node in the tree", "Ağaçtan bir parça seç" },
            ["rarity_short_Common"] = new[] { "Обыч.", "COM", "STD" },
            ["rarity_short_Uncommon"] = new[] { "Необ.", "UNC", "OLA" },
            ["rarity_short_Rare"] = new[] { "Редк.", "RAR", "NAD" },
            ["rarity_short_Epic"] = new[] { "Эпич.", "EPI", "EPK" },
            ["rarity_short_Legendary"] = new[] { "Лег.", "LEG", "EFS" },
            ["rarity_short_Mythic"] = new[] { "Миф.", "MYT", "MİT" },

            // Диалоговое обучение при открытии Дерева технологий
            ["skill_tree_tut_line1"] = new[] {
                "Отличные новости! Штаб открыл доступ к экспериментальным чертежам в Дереве технологий.",
                "Good news! Command has granted access to experimental blueprints in the Tech Tree.",
                "Harika haber! Komutanlık Teknoloji Ağacındaki deneysel planlara erişim açtı."
            },
            ["skill_tree_tut_line2"] = new[] {
                "За техно-лом можно открывать новые ветки деталей - шагоходы, ховеры, тактические башни, плазму, ракеты и лазеры. Они сразу появятся в боевом дропе!",
                "Spend tech scrap to unlock new branches - walkers, hovers, tactical turrets, plasma, rockets and lasers. They immediately enter your combat loot pool!",
                "Tekno hurda ile yeni dallar aç - yürüyenler, hoverler, taktik kuleler, plazma, roket ve lazer. Hemen savaş ganimetine eklenirler!"
            },
            ["skill_tree_tut_line3"] = new[] {
                "А за Осколки можно повышать шанс выпадения высокой редкости любимых деталей. Загляните в инспектор, чтобы изучить их статы и мифические бонусы!",
                "And spend Shards to boost high-rarity drop chances for your favorite modules. Check the inspector to compare stats and mythic bonuses!",
                "Parçalarla da sevdiğin modüllerin yüksek nadirlik şansını artırabilirsin. Özellikleri ve mitik bonusları incelemek için sağ panele bak!"
            },

            // Названия и точные описания всех 34 мифических бонусов (MythicAbilityId)
            ["mythic_title_HullStandardOverload"] = new[] { "Перегрузка", "Overload", "Aşırı Yük" },
            ["mythic_desc_HullStandardOverload"] = new[] { "Пассив: все характеристики танка увеличены в x1.5.", "Passive: all tank stats are multiplied by x1.5.", "Pasif: tüm tank özellikleri x1.5 olur." },
            ["mythic_title_HullLightMomentum"] = new[] { "Импульс движения", "Kinetic Momentum", "Hareket İvmesi" },
            ["mythic_desc_HullLightMomentum"] = new[] { "Пассив: в движении +25% к скорости и +45% к скорострельности.", "Passive: while moving, +25% Move Speed and +45% Fire Rate.", "Pasif: hareket halinde +%25 Hız ve +%45 Atış Hızı." },
            ["mythic_title_HullScoutAuxTurret"] = new[] { "Вспомогательная турель", "Aux Auto-Turret", "Ek Otomatik Taret" },
            ["mythic_desc_HullScoutAuxTurret"] = new[] { "Пассив: дополнительная турель сама наводится и стреляет по врагам.", "Passive: deploys an auxiliary auto-aiming turret alongside your main gun.", "Pasif: düşmanlara otomatik nişan alıp ateş eden ek taret." },
            ["mythic_title_HullHeavyMineDropper"] = new[] { "Минный укладчик", "Mine Dropper", "Mayın Döşeyici" },
            ["mythic_desc_HullHeavyMineDropper"] = new[] { "Пассив: каждые 4с сбрасывает мину с уроном x5 от урона танка.", "Passive: drops a landmine every 4s dealing x5 tank damage.", "Pasif: her 4sn tank hasarının x5 katı mayın bırakır." },
            ["mythic_title_HullFortressThorns"] = new[] { "Аура шипов", "Thorns Aura", "Diken Aurası" },
            ["mythic_desc_HullFortressThorns"] = new[] { "Пассив: каждые 0.45с бьёт врагов в радиусе 4.2м уроном x1.4.", "Passive: pulses every 0.45s hitting nearby foes (4.2m) for x1.4 damage.", "Pasif: her 0.45sn yakındaki düşmanlara (4.2m) x1.4 hasar verir." },

            ["mythic_title_TurretStandardBackfire"] = new[] { "Тыловой огонь", "Rear Cannon", "Arka Top" },
            ["mythic_desc_TurretStandardBackfire"] = new[] { "Пассив: одновременно ведёт дополнительный огонь назад.", "Passive: fires a synchronized rear shot behind the tank.", "Pasif: aynı anda tankın arkasına da ateş eder." },
            ["mythic_title_TurretFastGyro"] = new[] { "Сверхгироскоп", "Hyper Gyro", "Hiper Jiroskop" },
            ["mythic_desc_TurretFastGyro"] = new[] { "Пассив: скорость поворота башни увеличена в x11.", "Passive: multiplies turret turn speed by x11.", "Pasif: kule dönüş hızını x11 artırır." },
            ["mythic_title_TurretSniperAlwaysCrit"] = new[] { "Абсолютный крит", "Guaranteed Crit", "Kesin Kritik" },
            ["mythic_desc_TurretSniperAlwaysCrit"] = new[] { "Пассив: шанс крита 100%, крит. урон +200%.", "Passive: 100% Crit Chance and +200% Crit Damage.", "Pasif: %100 Kritik Şans ve +%200 Kritik Hasar." },
            ["mythic_title_TurretCommandXpBoost"] = new[] { "Тактический штаб", "Command Matrix", "Komuta Matrisi" },
            ["mythic_desc_TurretCommandXpBoost"] = new[] { "Пассив: получаемый опыт увеличен в x2.5 (+150%).", "Passive: multiplies XP gain by x2.5 (+150%).", "Pasif: kazanılan XP'yi x2.5 (+%150) artırır." },
            ["mythic_title_TurretStormRapid"] = new[] { "Шторм огня", "Storm Overclock", "Fırtına Aşırı Yükü" },
            ["mythic_desc_TurretStormRapid"] = new[] { "Пассив: скорострельность увеличена в x2.5 (+150%).", "Passive: multiplies Fire Rate by x2.5 (+150%).", "Pasif: Atış Hızını x2.5 (+%150) artırır." },

            ["mythic_title_WeaponStandardGiant"] = new[] { "Гигантский снаряд", "Giant Shell", "Dev Mermi" },
            ["mythic_desc_WeaponStandardGiant"] = new[] { "Актив [Q]: урон x2 и увеличенные снаряды на 10с (КД 10с).", "Active [Q]: x2 Damage and giant shells for 10s (10s CD).", "Aktif [Q]: 10sn x2 Hasar ve dev mermiler (10sn BS)." },
            ["mythic_title_WeaponApHyperPierce"] = new[] { "Гиперпробитие", "Hyper Pierce", "Hiper Delme" },
            ["mythic_desc_WeaponApHyperPierce"] = new[] { "Актив [Q]: скорость снаряда x4 и +5 пробития на 10с (КД 10с).", "Active [Q]: x4 projectile speed and +5 Pierce for 10s (10s CD).", "Aktif [Q]: 10sn x4 mermi hızı ve +5 Delme (10sn BS)." },
            ["mythic_title_WeaponCannonOrbitalStrike"] = new[] { "Артудар", "Artillery Strike", "Topçu Atışı" },
            ["mythic_desc_WeaponCannonOrbitalStrike"] = new[] { "Актив [Q]: удар в радиусе 4.8м с уроном x50 по ближайшей цели (КД 30с).", "Active [Q]: calls a 4.8m blast on the nearest foe for x50 damage (30s CD).", "Aktif [Q]: en yakın hedefe 4.8m alana x50 hasar (30sn BS)." },
            ["mythic_title_WeaponDuplexDoubleSalvo"] = new[] { "Двойной залп", "Double Salvo", "Çift Yaylım" },
            ["mythic_desc_WeaponDuplexDoubleSalvo"] = new[] { "Актив [Q]: количество снарядов x2 на 10с (КД 10с).", "Active [Q]: doubles projectile count (x2) for 10s (10s CD).", "Aktif [Q]: 10sn mermi sayısını x2 yapar (10sn BS)." },
            ["mythic_title_WeaponMgOverdrive"] = new[] { "Перегрев ствола", "Rotary Overdrive", "Namlu Aşırı Hızı" },
            ["mythic_desc_WeaponMgOverdrive"] = new[] { "Актив [Q]: скорострельность x4 на 10с (КД 15с).", "Active [Q]: multiplies Fire Rate by x4 for 10s (15s CD).", "Aktif [Q]: 10sn Atış Hızını x4 yapar (15sn BS)." },
            ["mythic_title_WeaponRailLaserBeam"] = new[] { "Лучевой пробой", "Rail Beam", "Ray Işını" },
            ["mythic_desc_WeaponRailLaserBeam"] = new[] { "Актив [Q]: мгновенный луч x10 урона, пробивает всех на линии (КД 10с).", "Active [Q]: instant x10 damage beam piercing every target in line (10s CD).", "Aktif [Q]: hattaki tüm hedefleri delen x10 hasarlı ışın (10sn BS)." },
            ["mythic_title_WeaponShotgunNova"] = new[] { "Круговая нова", "Circular Nova", "Dairesel Nova" },
            ["mythic_desc_WeaponShotgunNova"] = new[] { "Актив [Q]: круговой крит-залп (24 снаряда через 15 град., КД 15с).", "Active [Q]: fires a 360-degree crit nova (24 shells, 15s CD).", "Aktif [Q]: 360 derece kritik nova (24 mermi, 15sn BS)." },

            ["mythic_title_HullWalkerStriderStride"] = new[] { "Кинетический шаг", "Kinetic Stride", "Kinetik Adım" },
            ["mythic_desc_HullWalkerStriderStride"] = new[] { "В движении скорострельность плавно растёт до +20%.", "While moving, weapon Fire Rate ramps smoothly up to +20%.", "Hareket halinde atış hızı kademeli olarak +%20 artar." },
            ["mythic_title_HullWalkerArachnidSeismic"] = new[] { "Сейсмоудар", "Seismic Slam", "Sismik Darbe" },
            ["mythic_desc_HullWalkerArachnidSeismic"] = new[] { "Каждые 4.5с удар по земле вокруг танка (урон и отталкивание).", "Every 4.5s slams the ground around the tank (AoE damage and knockback).", "4.5sn'de bir tank çevresine alan hasarı ve itme uygular." },
            ["mythic_title_HullWalkerColossusSiege"] = new[] { "Осадная опора", "Siege Anchor", "Kuşatma Çapası" },
            ["mythic_desc_HullWalkerColossusSiege"] = new[] { "Стоя на месте >0.8с: -25% входящего урона и +25% урона оружия.", "Standing still >0.8s: -25% damage taken and +25% weapon damage.", "0.8sn sabit durunca: -%25 alınan hasar ve +%25 silah hasarı." },
            ["mythic_title_HullHoverDartIonTrail"] = new[] { "Ионный след", "Ion Trail", "İyon İzi" },
            ["mythic_desc_HullHoverDartIonTrail"] = new[] { "На высокой скорости оставляет энергозоны с периодическим уроном.", "At high speed leaves energy zones dealing DoT to pursuers.", "Yüksek hızda takip edenlere süreli hasar veren enerji alanları bırakır." },
            ["mythic_title_HullHoverMantaRepulsor"] = new[] { "Репульсорный рывок", "Repulsor Dash", "İtici Atılım" },
            ["mythic_desc_HullHoverMantaRepulsor"] = new[] { "Резкий разворот выпускает ударную волну с отталкиванием (КД 4с).", "Sharp turn emits a knockback shockwave (4s CD).", "Keskin dönüşte itici şok dalgası yayar (4sn BS)." },
            ["mythic_title_HullHoverAegisKineticShield"] = new[] { "Кинетический контур", "Kinetic Circuit", "Kinetik Devre" },
            ["mythic_desc_HullHoverAegisKineticShield"] = new[] { "В движении заряжает поглощающий щит до 25% макс. HP.", "Moving charges an absorbing energy shield up to 25% Max HP.", "Hareket halinde maks. HP'nin %25'ine kadar kalkan şarj eder." },

            ["mythic_title_TurretTwinSyncOverload"] = new[] { "Перегрузка эха", "Echo Overload", "Yankı Aşırı Yükü" },
            ["mythic_desc_TurretTwinSyncOverload"] = new[] { "Каждый 3-й эхо-выстрел наносит 100% урона и гарантированный крит.", "Every 3rd echo shot deals 100% damage and is a guaranteed crit.", "Her 3. yankı atışı %100 hasar ve kesin kritik vurur." },
            ["mythic_title_TurretPulseCoreDefuse"] = new[] { "Защитный сброс", "Defensive Discharge", "Savunma Boşaltımı" },
            ["mythic_desc_TurretPulseCoreDefuse"] = new[] { "Волна уничтожает вражеские снаряды и даёт +30% скорострельности на 2с.", "Shockwave clears enemy projectiles and grants +30% Fire Rate for 2s.", "Şok dalgası düşman mermilerini yok eder ve 2sn +%30 Atış Hızı verir." },
            ["mythic_title_TurretOrbitalDoubleStrike"] = new[] { "Двойная калибровка", "Double Calibration", "Çift Kalibrasyon" },
            ["mythic_desc_TurretOrbitalDoubleStrike"] = new[] { "Через 0.55с падает второй луч, оставляя выжженную DoT-зону на 3.5с.", "A second beam strikes 0.55s later, leaving a scorched DoT zone for 3.5s.", "0.55sn sonra ikinci ışın iner ve 3.5sn yanma alanı bırakır." },

            ["mythic_title_WeaponPlasmaPulseOverload"] = new[] { "Перегрузка", "Overload", "Aşırı Yük" },
            ["mythic_desc_WeaponPlasmaPulseOverload"] = new[] { "Каждый 5-й выстрел выпускает большой нестабильный шар со взрывом по области.", "Every 5th shot fires an enlarged unstable plasma sphere with AoE blast.", "Her 5. atış alan etkili büyük dengesiz plazma küresi fırlatır." },
            ["mythic_title_WeaponPlasmaMortarMoltenZone"] = new[] { "Расплавленная зона", "Molten Zone", "Eriyik Alan" },
            ["mythic_desc_WeaponPlasmaMortarMoltenZone"] = new[] { "Взрыв оставляет на 3с плазменную лужу с DoT-уроном каждые 0.4с.", "Blast leaves a glowing plasma pool for 3s dealing DoT every 0.4s.", "Patlama 3sn boyunca her 0.4sn hasar veren plazma göleti bırakır." },
            ["mythic_title_WeaponPlasmaArcArmorBreak"] = new[] { "Пробой брони", "Armor Break", "Zırh Kırma" },
            ["mythic_desc_WeaponPlasmaArcArmorBreak"] = new[] { "Задетые враги получают +25% входящего урона из всех источников на 3с.", "Hit enemies take +25% incoming damage from all sources for 3s.", "İsabet alan düşmanlar 3sn boyunca +%25 hasar alır." },
            ["mythic_title_WeaponRocketSwarmCascade"] = new[] { "Каскадный рой", "Swarm Cascade", "Sürü Kaskadı" },
            ["mythic_desc_WeaponRocketSwarmCascade"] = new[] { "Гибель врага от ракеты выпускает 2 дополнительные самонаводящиеся мини-ракеты.", "Enemies killed by a rocket spawn 2 homing mini-rockets (depth 1).", "Roketle ölen düşmandan 2 güdümlü mini roket fırlar." },
            ["mythic_title_WeaponRocketHunterCluster"] = new[] { "Кластерная боеголовка", "Cluster Warhead", "Parçalı Başlık" },
            ["mythic_desc_WeaponRocketHunterCluster"] = new[] { "Взрыв разбрасывает 3 мини-заряда с детонацией через 0.25с.", "Explosion scatters 3 bomblets that detonate 0.25s later.", "Patlama 0.25sn sonra patlayan 3 mini bomba saçar." },
            ["mythic_title_WeaponRocketSalvoScorchedEarth"] = new[] { "Выжженная земля", "Scorched Earth", "Yanmış Toprak" },
            ["mythic_desc_WeaponRocketSalvoScorchedEarth"] = new[] { "Расширенный радиус взрыва и статус горения на 3с.", "Wider blast radius and inflicts Burn for 3s.", "Daha geniş patlama alanı ve 3sn yanma etkisi." },
            ["mythic_title_WeaponLaserBeamMeltThrough"] = new[] { "Прожиг", "Melt-Through", "Delip Geçme" },
            ["mythic_desc_WeaponLaserBeamMeltThrough"] = new[] { "На макс. разогреве луч пробивает цель насквозь до конца дальности.", "At max heat the beam pierces through targets to full range.", "Tam ısıda ışın hedefleri son menzile kadar delip geçer." },
            ["mythic_title_WeaponLaserBurstMirrorRicochet"] = new[] { "Зеркальный рикошет", "Mirror Ricochet", "Ayna Sekmesi" },
            ["mythic_desc_WeaponLaserBurstMirrorRicochet"] = new[] { "Каждый крит-импульс рикошетит в 1-2 ближайших врагов.", "Every crit pulse reflects onto 1-2 nearby enemies.", "Her kritik darbe yakındaki 1-2 düşmana seker." },
            ["mythic_title_WeaponLaserPrismPhotonFlash"] = new[] { "Фотонная вспышка", "Photon Flash", "Foton Parlaması" },
            ["mythic_desc_WeaponLaserPrismPhotonFlash"] = new[] { "Гибель врага от луча вызывает световую вспышку с AoE-уроном.", "Killing an enemy with the beam triggers an AoE light flash.", "Işınla ölen düşman alan hasarı veren ışık patlaması yaratır." },

            // Особенности оружия в инспекторе SkillTree (Ru / En / Tr)
            ["skill_tree_weapon_traits_header"] = new[] { "ОСОБЕННОСТИ ОРУЖИЯ", "WEAPON TRAITS", "SİLAH ÖZELLİKLERİ" },
            ["wtrait_fixed_1_beam"] = new[] { "Всегда 1 луч", "Always 1 beam", "Her zaman 1 ışın" },
            ["wtrait_fixed_burst_3"] = new[] { "Очередь: 3 импульса", "3-pulse burst", "3 darbeli seri atış" },
            ["wtrait_prism_split"] = new[] { "1 основной + 2 боковых луча", "1 main + 2 split beams", "1 ana + 2 yan ışın" },
            ["wtrait_scales_proj"] = new[] { "Масштабируется от +снарядов", "Scales with +Projectiles", "+Mermi bonusu ile artar" },
            ["wtrait_no_proj_scale"] = new[] { "Не зависит от +снарядов", "Ignores +Projectiles", "+Mermi bonusundan etkilenmez" },
            ["wtrait_instant_beam"] = new[] { "Мгновенный луч", "Instant beam", "Anlık ışın" },
            ["wtrait_pierce_inf"] = new[] { "Бесконечное пробитие", "Infinite pierce", "Sınırsız delme" },
            ["wtrait_pierce_arc"] = new[] { "Пробивает насквозь", "Pierces through foes", "Düşmanları delip geçer" },
            ["wtrait_no_pierce"] = new[] { "Без пробития", "No pierce", "Delme yok" },
            ["wtrait_splash_blast"] = new[] { "Взрывной сплеш", "Explosive splash", "Patlayıcı alan hasarı" },
            ["wtrait_no_splash"] = new[] { "Без сплеша", "No splash", "Alan hasarı yok" },
            ["wtrait_heat_ramp"] = new[] { "Разогрев 1x -> 2.2x", "Heat ramp 1x -> 2.2x", "Isınma 1x -> 2.2x" },
            ["wtrait_homing"] = new[] { "Самонаведение", "Homing", "Güdümlü" },
            ["wtrait_priority_boss"] = new[] { "Приоритет: босс / макс. HP", "Targets boss / max HP", "Hedef: boss / maks. HP" },
            ["wtrait_fan_salvo"] = new[] { "Веерный залп (неупр.)", "Unguided fan salvo", "Güdümsüz yelpaze yaylım" },
            ["wtrait_knockback"] = new[] { "Отталкивание", "Heavy knockback", "Güçlü geri itme" },
            ["wtrait_buckshot"] = new[] { "Картечь (мин. 3 дробины)", "Buckshot (min. 3)", "Saçma (min. 3)" },
            ["wtrait_dual_alt"] = new[] { "Два ствола (поочерёдно)", "Dual alternating", "Çift namlu (sıralı)" },
            ["wtrait_rotary"] = new[] { "Высокая скорострельность", "Rotary rapid fire", "Döner seri ateş" },
            ["wtrait_pulse_bolt"] = new[] { "Быстрые энергосгустки", "Fast plasma bolts", "Hızlı plazma atışı" },
            ["wtrait_heavy_mortar"] = new[] { "Тяжёлый плазменный шар", "Heavy plasma orb", "Ağır plazma küresi" },
            ["wtrait_wide_arc"] = new[] { "Широкая дуга", "Wide plasma arc", "Geniş plazma yayı" },

            // Синтезатор Осколков за Лом (Мастерская, UTC лимит 5/сутки)
            ["shard_synth_title"] = new[] { "Синтез Осколков", "Shard Synthesis", "Parça Sentezi" },
            ["shard_synth_reward_tag"] = new[] { "+{0} Осколков", "+{0} Shards", "+{0} Parça" },
            ["shard_synth_desc"] = new[] { "Осталось сегодня: {0}/{1}  |  Цена: {2} лома", "Remaining today: {0}/{1}  |  Cost: {2} scrap", "Bugün kalan: {0}/{1}  |  Fiyat: {2} hurda" },
            ["shard_synth_limit_desc"] = new[] { "Лимит на сегодня исчерпан ({0}/{1})", "Daily limit reached ({0}/{1})", "Günlük limit doldu ({0}/{1})" },
            ["shard_synth_btn"] = new[] { "СИНТЕЗИРОВАТЬ", "SYNTHESIZE", "SENTEZLE" },
            ["shard_synth_limit_btn"] = new[] { "ЛИМИТ", "LIMIT", "LİMİT" },
            ["toast_shard_synthesized"] = new[] { "Синтезировано +{0} Осколков!", "Synthesized +{0} Shards!", "+{0} Parça sentezlendi!" },

            // RV: x2 ежедневная награда и +3 Осколка за видео (UTC лимит 2/сутки)
            ["daily_claim_x2_btn"] = new[] { "ЗАБРАТЬ x2 (ВИДЕО)", "CLAIM x2 (VIDEO)", "x2 AL (REKLAM)" },
            ["daily_claim_x2_drone_btn"] = new[] { "ДРОН + x2 ОСК. (ВИДЕО)", "DRONE + x2 SHARDS (VIDEO)", "DRON + x2 PARÇA (REKLAM)" },
            ["free_shards_rv_btn"] = new[] { "+{0} Оск. (Видео {1}/{2})", "+{0} Shards (Video {1}/{2})", "+{0} Parça (Reklam {1}/{2})" },
            ["toast_free_shards_claimed"] = new[] { "Получено +{0} Осколков!", "Received +{0} Shards!", "+{0} Parça alındı!" },

            // Карточки левел-апа: бейдж модификатора, 2 карты CritDamage и 10 механических модификаторов
            ["card_mod_badge"] = new[] { "МОД", "MOD", "MOD" },

            ["card_critdmg_r_title"] = new[] { "Бронебойный крит", "Armor-Piercing Crit", "Zırh Delen Kritik" },
            ["card_critdmg_r_desc"] = new[] { "+25% к критическому урону", "+25% Critical Damage", "+%25 Kritik Hasar" },
            ["card_critdmg_l_title"] = new[] { "Фатальный резонанс", "Fatal Resonance", "Ölümcül Rezonans" },
            ["card_critdmg_l_desc"] = new[] { "+55% к критическому урону", "+55% Critical Damage", "+%55 Kritik Hasar" },

            ["card_mech_corpse_blast_title"] = new[] { "Детонация обломков", "Debris Detonation", "Enkaz Patlaması" },
            ["card_mech_corpse_blast_desc_1"] = new[] { "Смерть врага: взрыв 2.8м на 35% урона орудия", "Enemy death triggers a 2.8m blast for 35% weapon damage", "Ölen düşman 2.8m alanda %35 silah hasarıyla patlar" },
            ["card_mech_corpse_blast_desc_2"] = new[] { "Усиление: радиус взрыва 3.6м и 60% урона орудия", "Upgraded: 3.6m blast radius and 60% weapon damage", "Güçlendi: 3.6m patlama alanı ve %60 silah hasarı" },

            ["card_mech_ricochet_title"] = new[] { "Рикошет", "Ricochet", "Sekme" },
            ["card_mech_ricochet_desc_1"] = new[] { "Снаряд после пробития отскакивает в врага в 8м (65% урона, +1 отскок)", "After pierce ends, shot bounces to a foe within 8m (65% dmg, +1 bounce)", "Delme bitince mermi 8m içindeki düşmana seker (%65 hasar, +1 sekme)" },
            ["card_mech_ricochet_desc_2"] = new[] { "Усиление: +2 отскока по врагам в радиусе 8м (65% урона)", "Upgraded: +2 bounces between foes within 8m (65% dmg)", "Güçlendi: 8m içindeki düşmanlar arasında +2 sekme (%65 hasar)" },

            ["card_mech_emp_nova_title"] = new[] { "ЭМИ-реактивная броня", "EMP Reactive Armor", "EMP Reaktif Zırh" },
            ["card_mech_emp_nova_desc_1"] = new[] { "При уроне по HP (КД 5с): волна 7м (120% урона, -40% скорости) и снос пуль в 4.5м", "On HP damage (5s CD): 7m EMP wave (120% dmg, 40% slow) clearing bullets in 4.5m", "HP hasarında (5sn BS): 7m EMP dalgası (%120 hasar, %40 yavaşlatma) ve 4.5m mermi silme" },
            ["card_mech_emp_nova_desc_2"] = new[] { "Усиление (КД 3.5с): волна 7м на 180% урона, -40% скорости и снос пуль в 4.5м", "Upgraded (3.5s CD): 7m EMP wave for 180% dmg, 40% slow and 4.5m bullet clear", "Güçlendi (3.5sn BS): 7m alanda %180 hasar, %40 yavaşlatma ve 4.5m mermi silme" },

            ["card_mech_orbital_blades_title"] = new[] { "Орбитальные клинки", "Orbital Blades", "Yörünge Bıçakları" },
            ["card_mech_orbital_blades_desc_1"] = new[] { "1 энерголезвие вращается на орбите 3.4м и бьёт врагов на 75% урона", "1 energy blade orbits at 3.4m, slashing foes for 75% weapon damage", "1 enerji bıçağı 3.4m yörüngede dönüp düşmanlara %75 hasar verir" },
            ["card_mech_orbital_blades_desc_2"] = new[] { "Усиление: 2 энерголезвия на орбите 3.4м (75% урона при касании)", "Upgraded: 2 energy blades orbiting at 3.4m (75% weapon damage on hit)", "Güçlendi: 3.4m yörüngede 2 enerji bıçağı (temasta %75 hasar)" },
            ["card_mech_orbital_blades_desc_3"] = new[] { "Максимум: 3 энерголезвия на орбите 3.4м (75% урона при касании)", "Maxed: 3 energy blades orbiting at 3.4m (75% weapon damage on hit)", "Maksimum: 3.4m yörüngede 3 enerji bıçağı (temasta %75 hasar)" },

            ["card_mech_crit_spark_title"] = new[] { "Грозовая дуга", "Storm Arc", "Fırtına Arkı" },
            ["card_mech_crit_spark_desc_1"] = new[] { "Крит выпускает цепную искру в 2 врагов в 6.5м на 45% урона (КД 0.2с)", "Crits unleash a chain spark to 2 foes within 6.5m for 45% dmg (0.2s CD)", "Kritik vuruş 6.5m içindeki 2 düşmana %45 hasarlı zincir kıvılcım atar (0.2sn BS)" },
            ["card_mech_crit_spark_desc_2"] = new[] { "Усиление: цепная искра в 3 врагов в 6.5м на 65% урона (КД 0.2с)", "Upgraded: chain spark hits 3 foes within 6.5m for 65% dmg (0.2s CD)", "Güçlendi: 6.5m içindeki 3 düşmana %65 hasarlı zincir kıvılcım atar (0.2sn BS)" },

            ["card_mech_execute_title"] = new[] { "Казнь", "Execution", "İnfaz" },
            ["card_mech_execute_desc_1"] = new[] { "Добивает обычных врагов ниже 15% HP; по боссам +20% урона ниже 30% HP", "Instantly finishes normal foes below 15% HP; +20% dmg to bosses below 30% HP", "%15 HP altındaki normal düşmanları anında yok eder; %30 HP altı bosslara +%20 hasar" },
            ["card_mech_execute_desc_2"] = new[] { "Усиление: добивает обычных ниже 22% HP; по боссам +35% урона ниже 30% HP", "Upgraded: finishes normal foes below 22% HP; +35% dmg to bosses below 30% HP", "Güçlendi: %22 HP altı normal düşmanı yok eder; %30 HP altı bosslara +%35 hasar" },

            ["card_mech_cryo_wake_title"] = new[] { "Крио-шлейф", "Cryo Wake", "Kriyo İzi" },
            ["card_mech_cryo_wake_desc_1"] = new[] { "В движении оставляет крио-зоны 2.2м на 2.5с: -30% скорости и 20% урона/с", "Moving leaves 2.2m cryo zones for 2.5s: 30% slow and 20% weapon DPS", "Hareket ederken 2.5sn süren 2.2m kriyo alanları bırakır: %30 yavaşlatma ve %20 DPS" },
            ["card_mech_cryo_wake_desc_2"] = new[] { "Усиление: крио-зоны 2.2м на 2.5с дают -45% скорости и 35% урона/с", "Upgraded: 2.2m cryo zones for 2.5s deal 45% slow and 35% weapon DPS", "Güçlendi: 2.5sn süren 2.2m kriyo alanları %45 yavaşlatma ve %35 DPS verir" },

            ["card_mech_kill_adrenaline_title"] = new[] { "Боевой разгон", "Combat Overdrive", "Savaş İvmesi" },
            ["card_mech_kill_adrenaline_desc_1"] = new[] { "Убийство даёт +4% скорострельности на 3.5с (до 10 стаков, до +40%)", "Each kill grants +4% Fire Rate for 3.5s (up to 10 stacks, max +40%)", "Her imha 3.5sn boyunca +%4 Atış Hızı verir (en fazla 10 kat, +%40)" },
            ["card_mech_kill_adrenaline_desc_2"] = new[] { "Усиление: каждое убийство даёт +6% скорострельности на 3.5с (до +60%)", "Upgraded: each kill grants +6% Fire Rate for 3.5s (up to 10 stacks, +60%)", "Güçlendi: her imha 3.5sn boyunca +%6 Atış Hızı verir (en fazla 10 kat, +%60)" },

            ["card_mech_crit_heal_title"] = new[] { "Крит-наниты", "Crit Nanites", "Kritik Nanitler" },
            ["card_mech_crit_heal_desc_1"] = new[] { "Критическое попадание восстанавливает 1.5 HP танку (КД 0.6с)", "Critical hits repair 1.5 HP to your tank (0.6s CD)", "Kritik vuruşlar tanka 1.5 HP onarım sağlar (0.6sn BS)" },
            ["card_mech_crit_heal_desc_2"] = new[] { "Усиление: критическое попадание восстанавливает 3.0 HP танку (КД 0.6с)", "Upgraded: critical hits repair 3.0 HP to your tank (0.6s CD)", "Güçlendi: kritik vuruşlar tanka 3.0 HP onarım sağlar (0.6sn BS)" },

            ["card_mech_xp_surge_title"] = new[] { "Магнитный разряд", "Magnetic Surge", "Manyetik Boşalım" },
            ["card_mech_xp_surge_desc_1"] = new[] { "Каждый 12-й кристалл опыта бьёт импульсом 6м вокруг танка на 110% урона", "Every 12th XP crystal picked up triggers a 6m pulse for 110% weapon damage", "Her 12. XP kristali tank çevresinde 6m alana %110 silah hasarı vurur" },
            ["card_mech_xp_surge_desc_2"] = new[] { "Усиление: каждый 8-й кристалл опыта бьёт импульсом 6м на 160% урона", "Upgraded: every 8th XP crystal triggers a 6m pulse for 160% weapon damage", "Güçlendi: her 8. XP kristali 6m alana %160 silah hasarı vurur" },

            // Тактическая способность класса корпуса и система серии убийств (Kill Streak)
            ["hull_ability_tracked"] = new[] { "ТАРАН", "RAM SHIELD", "KALKAN" },
            ["hull_ability_walker"] = new[] { "СКАЧОК", "SEISMIC LEAP", "SIÇRAMA" },
            ["hull_ability_hover"] = new[] { "ФАЗА", "PHASE DASH", "FAZ ATILIM" },
            ["hull_ability_hotkey_pc"] = new[] { "[SPACE]", "[SPACE]", "[SPACE]" },
            ["hull_ability_ready_mobile"] = new[] { "РЫВОК", "DASH", "ATILIM" },
            ["kill_streak_label"] = new[] { "СЕРИЯ", "STREAK", "SERİ" },
            ["result_best_streak"] = new[] { "Лучшая серия: x{0}", "Best streak: x{0}", "En iyi seri: x{0}" },

            // Динамические события посреди забега (Зона сброса, Дрон-курьер, Терминал перегрузки)
            ["event_dropzone_title"] = new[] { "ЗОНА СБРОСА", "DROP ZONE", "İNDİRME BÖLGESİ" },
            ["event_courier_title"] = new[] { "ДРОН-КУРЬЕР", "LOOT COURIER", "GANİMET DRONU" },
            ["event_overload_title"] = new[] { "ТЕРМИНАЛ ПЕРЕГРУЗКИ", "OVERLOAD TERMINAL", "AŞIRI YÜK TERMİNALİ" },

            ["event_dropzone_status"] = new[] { "Захват: {0}% ({1}с)", "Capture: {0}% ({1}s)", "Ele geçir: %{0} ({1}sn)" },
            ["event_dropzone_hold_status"] = new[] { "Удержание: {0}% ({1}с)", "Holding: {0}% ({1}s)", "Tutuluyor: %{0} ({1}sn)" },
            ["event_courier_status"] = new[] { "Уничтожь курьера: {0}с", "Destroy courier: {0}s", "Dronu yok et: {0}sn" },
            ["event_overload_wait_status"] = new[] { "Активируй терминал: {0}с", "Activate terminal: {0}s", "Terminali aç: {0}sn" },
            ["event_overload_arm_status"] = new[] { "Запуск перегрузки: {0}%", "Arming overload: {0}%", "Başlatılıyor: %{0}" },
            ["event_overload_active_status"] = new[] { "Перегрузка x2 XP: {0}с", "Overload x2 XP: {0}s", "Aşırı Yük x2 XP: {0}sn" },
            ["event_dist_unit"] = new[] { "м", "m", "m" },

            ["toast_event_dropzone_spawn"] = new[] { "Зона сброса на арене! Удержи 8с ради редкого модуля!", "Drop Zone active! Hold 8s for a high-rarity crate!", "İndirme Bölgesi açıldı! Nadir modül için 8sn tut!" },
            ["toast_event_dropzone_complete"] = new[] { "Зона захвачена! Сброшен контейнер и лом!", "Drop Zone captured! Crate and scrap deployed!", "Bölge ele geçirildi! Sandık ve hurda indirildi!" },
            ["toast_event_dropzone_expired"] = new[] { "Зона сброса деактивирована", "Drop Zone expired", "İndirme Bölgesi kapandı" },

            ["toast_event_courier_spawn"] = new[] { "Золотой Дрон-курьер! Перехвати за 18с!", "Golden Loot Courier spotted! Catch it in 18s!", "Altın Ganimet Dronu! 18sn içinde yakala!" },
            ["toast_event_courier_killed"] = new[] { "Дрон-курьер уничтожен! Щедрый лут выбит!", "Loot Courier destroyed! Jackpot dropped!", "Ganimet Dronu yok edildi! Büyük ganimet düştü!" },
            ["toast_event_courier_escaped"] = new[] { "Дрон-курьер ушёл в варп!", "Loot Courier warped away!", "Ganimet Dronu ışınlanıp kaçtı!" },

            ["toast_event_overload_spawn"] = new[] { "Терминал перегрузки обнаружен (риск ради x2 XP и лута)!", "Overload Terminal detected (risk for x2 XP & Epic+ loot)!", "Aşırı Yük Terminali bulundu (x2 XP ve Epik+ ganimet riski)!" },
            ["toast_event_overload_started"] = new[] { "ПЕРЕГРУЗКА 25с! Враги ускорены, опыт x2!", "OVERLOAD 25s! Faster waves, x2 XP active!", "AŞIRI YÜK 25sn! Hızlı dalgalar, x2 XP aktif!" },
            ["toast_event_overload_complete"] = new[] { "Перегрузка пережита! Выбит контейнер Epic+!", "Overload survived! Epic+ crate dropped!", "Aşırı yük atlatıldı! Epik+ sandık düştü!" },
            ["toast_event_overload_expired"] = new[] { "Терминал перегрузки отключился", "Overload Terminal powered down", "Aşırı Yük Terminali kapandı" },
            ["toast_event_stock_tank_bonus"] = new[] { "Базовая сборка: вместо модуля выдан Лом и XP!", "Stock Tank: bonus Scrap & XP granted instead of crate!", "Temel Kurulum: modül yerine bonus Hurda ve XP verildi!" },

            // Яркие баннеры-предупреждения о событии и его награде
            ["event_alert_badge"] = new[] { "СОБЫТИЕ!", "EVENT!", "ETKİNLİK!" },
            ["event_alert_overload_badge"] = new[] { "ТРЕВОГА!", "ALERT!", "ALARM!" },
            ["event_alert_dz_action"] = new[] { "ЗОНА СБРОСА! Удержи 8с (радиус 4.5м)", "DROP ZONE! Hold 8s (4.5m ring)", "İNDİRME BÖLGESİ! 8sn tut (4.5m)" },
            ["event_alert_dz_reward_rare"] = new[] { "НАГРАДА: Модуль Редкий+ и 25-45 Лома", "REWARD: Rare+ module & 25-45 Scrap", "ÖDÜL: Nadir+ modül ve 25-45 Hurda" },
            ["event_alert_dz_reward_epic"] = new[] { "НАГРАДА: Модуль Эпический+ и 25-45 Лома", "REWARD: Epic+ module & 25-45 Scrap", "ÖDÜL: Epik+ modül ve 25-45 Hurda" },
            ["event_alert_dz_reward_stock"] = new[] { "НАГРАДА: 70-110 Лома и бонус XP", "REWARD: 70-110 Scrap & bonus XP", "ÖDÜL: 70-110 Hurda ve bonus XP" },

            ["event_alert_cr_action"] = new[] { "ЗОЛОТОЙ КУРЬЕР! Перехвати за 18с!", "GOLDEN COURIER! Intercept in 18s!", "ALTIN DRON! 18sn içinde yakala!" },
            ["event_alert_cr_reward_shards_low"] = new[] { "НАГРАДА: 40-80 Лома, аптечка и 1-2 Осколка", "REWARD: 40-80 Scrap, Medkit & 1-2 Shards", "ÖDÜL: 40-80 Hurda, Tamir ve 1-2 Parça" },
            ["event_alert_cr_reward_shards_high"] = new[] { "НАГРАДА: 40-80 Лома, аптечка и 2-3 Осколка", "REWARD: 40-80 Scrap, Medkit & 2-3 Shards", "ÖDÜL: 40-80 Hurda, Tamir ve 2-3 Parça" },
            ["event_alert_cr_reward_shards_low_noheal"] = new[] { "НАГРАДА: 40-80 Лома и 1-2 Осколка", "REWARD: 40-80 Scrap & 1-2 Shards", "ÖDÜL: 40-80 Hurda ve 1-2 Parça" },
            ["event_alert_cr_reward_shards_high_noheal"] = new[] { "НАГРАДА: 40-80 Лома и 2-3 Осколка", "REWARD: 40-80 Scrap & 2-3 Shards", "ÖDÜL: 40-80 Hurda ve 2-3 Parça" },
            ["event_alert_cr_reward_noshards"] = new[] { "НАГРАДА: 75-135 Лома, аптечка и бонус XP", "REWARD: 75-135 Scrap, Medkit & bonus XP", "ÖDÜL: 75-135 Hurda, Tamir ve bonus XP" },
            ["event_alert_cr_reward_noshards_noheal"] = new[] { "НАГРАДА: 75-135 Лома и бонус XP", "REWARD: 75-135 Scrap & bonus XP", "ÖDÜL: 75-135 Hurda ve bonus XP" },

            ["event_alert_ov_action"] = new[] { "ТЕРМИНАЛ ПЕРЕГРУЗКИ! Активируй (риск)", "OVERLOAD TERMINAL! Activate (risk-reward)", "AŞIRI YÜK TERMİNALİ! Etkinleştir (risk)" },
            ["event_alert_ov_reward_epic"] = new[] { "НАГРАДА: Эпический+ (шанс Лег.), x2 XP, 40-70 Лома", "REWARD: Epic+ (Leg. boost), x2 XP, 40-70 Scrap", "ÖDÜL: Epik+ (Efs. şans), x2 XP, 40-70 Hurda" },
            ["event_alert_ov_reward_stock"] = new[] { "НАГРАДА: x2 XP, 100-155 Лома и бонус XP", "REWARD: x2 XP, 100-155 Scrap & bonus XP", "ÖDÜL: x2 XP, 100-155 Hurda ve bonus XP" },
            ["event_alert_ov_started_action"] = new[] { "ПЕРЕГРУЗКА 25с! Враги быстрее и плотнее!", "OVERLOAD 25s! Faster, denser enemy waves!", "AŞIRI YÜK 25sn! Daha hızlı ve yoğun dalgalar!" },
            ["event_alert_ov_started_reward"] = new[] { "АКТИВЕН x2 XP! Выживи ради Эпического+ лута", "x2 XP ACTIVE! Survive for an Epic+ crate", "x2 XP AKTİF! Epik+ sandık için hayatta kal" },
            ["event_alert_ov_started_reward_stock"] = new[] { "АКТИВЕН x2 XP! Выживи ради бонус Лома и XP", "x2 XP ACTIVE! Survive for bonus Scrap & XP", "x2 XP AKTİF! Bonus Hurda ve XP için dayan" },

            // Синергии сборки (Этап 7)
            ["syn_energy_circuit_name"] = new[] { "Энергоконтур", "Energy Circuit", "Enerji Devresi" },
            ["syn_siege_barrage_name"] = new[] { "Осадный шквал", "Siege Barrage", "Kuşatma Yaylımı" },
            ["syn_storm_pulse_name"] = new[] { "Грозовой импульс", "Storm Pulse", "Fırtına Darbesi" },
            ["syn_cryo_bastion_name"] = new[] { "Крио-бастион", "Cryo Bastion", "Kriyo Burç" },
            ["syn_fireline_name"] = new[] { "Огневой рубеж", "Fireline", "Ateş Hattı" },

            ["syn_energy_circuit_t1"] = new[] { "+15% урон, -15% КД корпуса", "+15% DMG, -15% hull CD", "+%15 hasar, -%15 gövde BS" },
            ["syn_energy_circuit_t2"] = new[] { "+30% урон, -25% КД корпуса, +10% скор.", "+30% DMG, -25% hull CD, +10% speed", "+%30 hasar, -%25 gövde BS, +%10 hız" },
            ["syn_siege_barrage_t1"] = new[] { "+15% радиус взр., +15% по боссам", "+15% blast, +15% vs bosses", "+%15 patlama, +%15 boss hasarı" },
            ["syn_siege_barrage_t2"] = new[] { "+30% радиус взр., +30% по боссам, +12% ск-ть", "+30% blast, +30% vs bosses, +12% ROF", "+%30 patlama, +%30 boss, +%12 atış hızı" },
            ["syn_storm_pulse_t1"] = new[] { "+10% крит. шанс, +20% крит. урон", "+10% crit chance, +20% crit DMG", "+%10 kritik şans, +%20 kritik hasar" },
            ["syn_storm_pulse_t2"] = new[] { "+18% крит. шанс, +45% крит. урон, +10% ск-ть", "+18% crit, +45% crit DMG, +10% ROF", "+%18 kritik, +%45 kritik, +%10 atış hızı" },
            ["syn_cryo_bastion_t1"] = new[] { "+8% броня, +15% по замедленным", "+8% armor, +15% vs slowed", "+%8 zırh, +%15 yavaşlayanlara" },
            ["syn_cryo_bastion_t2"] = new[] { "+15% броня, +30% по замедл., +1.5 HP/с", "+15% armor, +30% vs slowed, +1.5 HP/s", "+%15 zırh, +%30 yavaş., +1.5 HP/sn" },
            ["syn_fireline_t1"] = new[] { "+12% скор-ть, +1.2 HP/с реген", "+12% ROF, +1.2 HP/s regen", "+%12 atış hızı, +1.2 HP/sn yenil." },
            ["syn_fireline_t2"] = new[] { "+22% скор-ть, +2.5 HP/с, +15% урон", "+22% ROF, +2.5 HP/s, +15% DMG", "+%22 atış hızı, +2.5 HP/sn, +%15 hasar" },

            ["syn_comp_hover"] = new[] { "Ховер", "Hover", "Hover" },
            ["syn_comp_walker"] = new[] { "Шагоход", "Walker", "Yürüyen" },
            ["syn_comp_tracked"] = new[] { "Гусеницы", "Tracked", "Paletli" },
            ["syn_comp_tactical_turret"] = new[] { "Такт. башня", "Tac. Turret", "Tak. Taret" },
            ["syn_comp_kinetic"] = new[] { "Кинетика", "Kinetic", "Kinetik" },
            ["syn_comp_plasma"] = new[] { "Плазма", "Plasma", "Plazma" },
            ["syn_comp_rocket"] = new[] { "Ракеты", "Rockets", "Roket" },
            ["syn_comp_laser"] = new[] { "Лазер", "Laser", "Lazer" },
            ["syn_comp_drone_nova"] = new[] { "Нова", "Nova", "Nova" },
            ["syn_comp_drone_kira"] = new[] { "Кира", "Kira", "Kira" },
            ["syn_comp_drone_volta"] = new[] { "Вольта", "Volta", "Volta" },
            ["syn_comp_drone_iris"] = new[] { "Айрис", "Iris", "Iris" },
            ["syn_comp_drone_mira"] = new[] { "Мира", "Mira", "Mira" },

            ["syn_toast_activated"] = new[] { "СИНЕРГИЯ: {0} ({1}/3)", "SYNERGY: {0} ({1}/3)", "SİNERJİ: {0} ({1}/3)" },
            ["syn_toast_upgraded"] = new[] { "СИНЕРГИЯ УР. 2: {0} ({1}/3)", "SYNERGY LV. 2: {0} ({1}/3)", "SİNERJİ SV. 2: {0} ({1}/3)" },
            ["pause_synergies_title"] = new[] { "Активные синергии", "Active Synergies", "Aktif Sinerjiler" },
            ["pause_synergies_none"] = new[] { "Соберите 2 из 3 деталей (корпус/башня/оружие + дрон)", "Match 2 of 3 parts (hull/turret/weapon + drone)", "3 parçadan 2'sini eşleştirin (gövde/taret/silah + dron)" },
            ["part_cmp_synergy_gain"] = new[] { "+ Синергия: {0} ({1})", "+ Synergy: {0} ({1})", "+ Sinerji: {0} ({1})" },

            // Разбор урона (DPS Breakdown)
            ["dps_breakdown_header"] = new[] { "Разбор урона: {0}  /  {1} DPS", "Damage Breakdown: {0}  /  {1} DPS", "Hasar Dağılımı: {0}  /  {1} DPS" },
            ["dmg_src_main_weapon"] = new[] { "Основное орудие", "Main Weapon", "Ana Silah" },
            ["dmg_src_tactical_turret"] = new[] { "Такт. башня", "Tactical Turret", "Tak. Taret" },
            ["dmg_src_drone"] = new[] { "Боевой дрон", "Combat Drone", "Savaş Dronu" },
            ["dmg_src_mech_cards"] = new[] { "Модификаторы", "Card Modifiers", "Kart Modülleri" },
            ["dmg_src_abilities_mythic"] = new[] { "Способн. и Мифики", "Abilities & Mythic", "Yetenek ve Mitik" },

            // Магазин: секции, No Ads, Стартовый набор, редиректы при дефиците валюты
            ["shop_section_featured"] = new[] { "ВЫГОДНЫЕ НАБОРЫ", "FEATURED BUNDLES", "AVANTAJLI PAKETLER" },
            ["shop_section_skins_boosters"] = new[] { "СКИНЫ И БУСТЕРЫ", "SKINS & BOOSTERS", "KAPLAMA VE GÜÇLENDİRİCİ" },
            ["shop_section_scrap"] = new[] { "ПАКЕТЫ ЛОМА", "SCRAP PACKS", "HURDA PAKETLERİ" },
            ["go_to_shop_btn"] = new[] { "В МАГАЗИН", "TO SHOP", "MAĞAZAYA" },

            ["shop_no_ads_title"] = new[] { "Без рекламы + 100 Осколков", "No Ads + 100 Shards", "Reklamsız + 100 Parça" },
            ["shop_no_ads_desc"] = new[] { "Отключает всю межстраничную рекламу навсегда + 100 Осколков. Добровольная реклама за награды остаётся.", "Removes all interstitial ads forever + 100 Shards. Optional rewarded ads remain available.", "Tüm geçiş reklamlarını kalıcı olarak kaldırır + 100 Parça. Ödüllü reklamlar açık kalır." },
            ["shop_starter_pack_title"] = new[] { "Стартовый набор", "Starter Pack", "Başlangıç Paketi" },
            ["shop_starter_pack_desc"] = new[] { "+75 Осколков и +2 000 Лома для быстрого старта!", "+75 Shards and +2,000 Scrap for a fast start!", "Hızlı başlangıç için +75 Parça ve +2.000 Hurda!" },
            ["shop_starter_badge"] = new[] { "x2 ВЫГОДА", "x2 VALUE", "x2 FIRSAT" },
            ["toast_no_ads_purchased"] = new[] { "Межстраничная реклама отключена навсегда! +100 Осколков!", "Interstitial ads removed forever! +100 Shards!", "Geçiş reklamları kalıcı olarak kaldırıldı! +100 Parça!" },
            ["toast_starter_pack_purchased"] = new[] { "Стартовый набор получен: +75 Осколков и +2 000 Лома!", "Starter Pack received: +75 Shards & +2,000 Scrap!", "Başlangıç Paketi alındı: +75 Parça ve +2.000 Hurda!" },

            ["starter_popup_title"] = new[] { "СТАРТОВЫЙ НАБОР", "STARTER PACK", "BAŞLANGIÇ PAKETİ" },
            ["starter_popup_subtitle"] = new[] { "Единоразовое выгодное предложение для ускорения прокачки!", "One-time value offer to supercharge your tank!", "Tankını hızla güçlendirmek için tek seferlik fırsat!" },
            ["starter_popup_reward_shards"] = new[] { "+75 Осколков (дроны и технологии)", "+75 Shards (drones & tech tree)", "+75 Parça (dronlar ve teknoloji)" },
            ["starter_popup_reward_scrap"] = new[] { "+2 000 Лома (улучшения Ангара)", "+2,000 Scrap (Hangar upgrades)", "+2.000 Hurda (Atölye geliştirmeleri)" },
            ["starter_popup_buy_btn"] = new[] { "КУПИТЬ ЗА {0}", "BUY FOR {0}", "{0} SATIN AL" },
            ["starter_popup_later_btn"] = new[] { "ПОЗЖЕ", "LATER", "SONRA" },
            ["hangar_starter_badge"] = new[] { "СТАРТОВЫЙ НАБОР", "STARTER PACK", "BAŞLANGIÇ PAKETİ" },

            ["deficit_shards_to_shop"] = new[] { "Не хватает {0} Оск. -> В магазин", "Need {0} Shards -> Shop", "{0} Parça eksik -> Mağaza" },
            ["deficit_scrap_to_shop"] = new[] { "Не хватает {0} Лома -> В магазин", "Need {0} Scrap -> Shop", "{0} Hurda eksik -> Mağaza" },
            ["workshop_short_to_shop"] = new[] { "{0}\n+ В магазин", "{0}\n+ To Shop", "{0}\n+ Mağaza" },

            // Тест-драйв перед боем за RV
            ["test_drive_card_title"] = new[] { "Тест-драйв: {0}", "Test Drive: {0}", "Test Sürüşü: {0}" },
            ["test_drive_card_desc"] = new[] { "Бесплатно на 1 ближайший обычный или Endless бой", "Free for 1 next normal or Endless battle", "Sonraki 1 normal veya Sonsuz savaşta ücretsiz" },
            ["test_drive_video_btn"] = new[] { "ВИДЕО {0}/{1}", "VIDEO {0}/{1}", "REKLAM {0}/{1}" },
            ["test_drive_limit_btn"] = new[] { "ЛИМИТ 0/{0}", "LIMIT 0/{0}", "LİMİT 0/{0}" },
            ["test_drive_active_badge"] = new[] { "АКТИВНО НА ЭТОТ БОЙ: {0}", "ACTIVE FOR THIS RUN: {0}", "BU SAVAŞTA AKTİF: {0}" },
            ["test_drive_active_hint"] = new[] { "Снаряжение выдастся при старте обычного или Endless боя", "Equipped automatically on normal or Endless run start", "Normal veya Sonsuz savaş başında otomatik kuşanılır" },
            ["test_drive_item_mythic"] = new[] { "Мифик-орудие: {0}", "Mythic Weapon: {0}", "Mitik Silah: {0}" },
            ["test_drive_item_drone"] = new[] { "Дрон {0} (Ур. {1})", "Drone {0} (Lv. {1})", "Dron {0} (Sv. {1})" },
            ["test_drive_item_skin_hull"] = new[] { "3D-скин «{0}» + Эпик-корпус", "3D Skin \"{0}\" + Epic Hull", "3D Kaplama \"{0}\" + Epik Gövde" },
            ["toast_test_drive_activated"] = new[] { "Тест-драйв активирован на 1 бой: {0}!", "Test Drive active for 1 battle: {0}!", "Test Sürüşü 1 savaş için aktif: {0}!" },

            // Ежедневные контракты (Этап 7, Чат 9)
            ["daily_contracts_btn"] = new[] { "КОНТРАКТЫ", "CONTRACTS", "SÖZLEŞMELER" },
            ["daily_contracts_title"] = new[] { "ЕЖЕДНЕВНЫЕ КОНТРАКТЫ", "DAILY CONTRACTS", "GÜNLÜK SÖZLEŞMELER" },
            ["daily_contracts_subtitle"] = new[] { "Новые боевые задачи каждый день в 00:00 UTC", "New combat tasks daily at 00:00 UTC", "Her gün 00:00 UTC'de yeni savaş görevleri" },
            ["daily_contracts_timer_prefix"] = new[] { "До обновления:", "Resets in:", "Yenilenme:" },
            ["daily_contracts_claim_btn"] = new[] { "ЗАБРАТЬ", "CLAIM", "AL" },
            ["daily_contracts_status_done"] = new[] { "ВЫПОЛНЕНО", "COMPLETED", "TAMAMLANDI" },
            ["daily_contracts_status_active"] = new[] { "В ПРОЦЕССЕ", "IN PROGRESS", "DEVAM EDİYOR" },
            ["daily_contracts_reward_pair"] = new[] { "+{0} Лома  /  +{1} Оск.", "+{0} Scrap  /  +{1} Shards", "+{0} Hurda  /  +{1} Parça" },
            ["daily_contracts_reward_scrap_only"] = new[] { "+{0} Лома", "+{0} Scrap", "+{0} Hurda" },
            ["daily_contracts_bonus_title"] = new[] { "БОНУСНЫЙ СУНДУК ДНЯ ({0}/3)", "DAILY BONUS CHEST ({0}/3)", "GÜNLÜK BONUS SANDIĞI ({0}/3)" },
            ["daily_contracts_bonus_desc_shards"] = new[] { "Выполните все 3 контракта: +{0} Лома и +{1} Осколков", "Complete all 3 contracts: +{0} Scrap & +{1} Shards", "3 sözleşmeyi tamamla: +{0} Hurda ve +{1} Parça" },
            ["daily_contracts_bonus_desc_scrap"] = new[] { "Выполните все 3 контракта: +{0} Лома", "Complete all 3 contracts: +{0} Scrap", "3 sözleşmeyi tamamla: +{0} Hurda" },
            ["daily_contracts_bonus_claim_btn"] = new[] { "ОТКРЫТЬ СУНДУК", "CLAIM CHEST", "SANDIĞI AÇ" },
            ["daily_contracts_bonus_claimed"] = new[] { "ПОЛУЧЕНО", "CLAIMED", "ALINDI" },
            ["daily_contracts_bonus_locked"] = new[] { "ВЫПОЛНЕНО {0}/3", "DONE {0}/3", "{0}/3 HAZIR" },
            ["daily_contracts_toast_claimed_shards"] = new[] { "Контракт выполнен: +{0} Лома и +{1} Осколков!", "Contract claimed: +{0} Scrap & +{1} Shards!", "Sözleşme ödülü: +{0} Hurda ve +{1} Parça!" },
            ["daily_contracts_toast_claimed_scrap"] = new[] { "Контракт выполнен: +{0} Лома!", "Contract claimed: +{0} Scrap!", "Sözleşme ödülü: +{0} Hurda!" },
            ["daily_contracts_toast_bonus_shards"] = new[] { "Бонусный сундук 3/3: +{0} Лома и +{1} Осколков!", "3/3 Bonus Chest: +{0} Scrap & +{1} Shards!", "3/3 Bonus Sandığı: +{0} Hurda ve +{1} Parça!" },
            ["daily_contracts_toast_bonus_scrap"] = new[] { "Бонусный сундук 3/3: +{0} Лома!", "3/3 Bonus Chest: +{0} Scrap!", "3/3 Bonus Sandığı: +{0} Hurda!" },
            ["result_contracts_completed_banner"] = new[] { "Выполнено контрактов: {0} (заберите в Ангаре)", "Contracts completed: {0} (claim in Hangar)", "Tamamlanan sözleşme: {0} (Hangarda al)" },

            ["dc_kills_120_title"] = new[] { "Зачистка периметра", "Perimeter Sweep", "Çevre Temizliği" },
            ["dc_kills_120_desc"] = new[] { "Уничтожить {0} врагов", "Destroy {0} enemies", "{0} düşman imha et" },
            ["dc_kills_250_title"] = new[] { "Стальной шторм", "Steel Storm", "Çelik Fırtına" },
            ["dc_kills_250_desc"] = new[] { "Уничтожить {0} врагов", "Destroy {0} enemies", "{0} düşman imha et" },
            ["dc_miniboss_2_title"] = new[] { "Охота на офицеров", "Officer Hunt", "Subay Avı" },
            ["dc_miniboss_2_desc"] = new[] { "Уничтожить {0} мини-боссов", "Defeat {0} mini-bosses", "{0} mini-boss yen" },
            ["dc_finalboss_1_title"] = new[] { "Ликвидация флагмана", "Flagship Takedown", "Amiral İmhası" },
            ["dc_finalboss_1_desc"] = new[] { "Победить {0} Финального Босса", "Defeat {0} Final Boss", "{0} Son Boss yen" },
            ["dc_streak_25_title"] = new[] { "Непрерывный натиск", "Relentless Streak", "Kesintisiz Seri" },
            ["dc_streak_25_desc"] = new[] { "Набить серию убийств {0}+ (Kill Streak)", "Reach a {0}+ Kill Streak", "{0}+ İmhaya (Seri) ulaş" },
            ["dc_hull_ability_15_title"] = new[] { "Тактический манёвр", "Tactical Maneuver", "Taktik Manevra" },
            ["dc_hull_ability_15_desc"] = new[] { "Применить способность корпуса (Space / Рывок) {0} раз", "Use hull tactical ability (Space / Dash) {0} times", "Gövde yeteneğini (Space / Atılım) {0} kez kullan" },
            ["dc_events_2_title"] = new[] { "Полевой перехват", "Field Intercept", "Saha Müdahalesi" },
            ["dc_events_2_desc"] = new[] { "Завершить {0} динамических события посреди забега", "Complete {0} mid-run dynamic events", "Savaş ortasında {0} dinamik etkinlik tamamla" },
            ["dc_survive_10m_title"] = new[] { "Стойкость на рубеже", "Frontline Endurance", "Cephe Direnci" },
            ["dc_survive_10m_desc"] = new[] { "Продержаться 10 минут ({0} сек) суммарно в бою", "Survive 10 minutes ({0} sec) total in combat", "Savaşta toplam 10 dakika ({0} sn) hayatta kal" },
            ["dc_exp_weapon_80_title"] = new[] { "Экспериментальный калибр", "Experimental Caliber", "Deneysel Kalibre" },
            ["dc_exp_weapon_80_desc"] = new[] { "Уничтожить {0} врагов с Лазером, Плазмой или Ракетами", "Destroy {0} enemies using Laser, Plasma or Rockets", "Lazer, Plazma veya Roket ile {0} düşman imha et" },
            ["dc_walker_hover_100_title"] = new[] { "Испытание шасси", "Chassis Trial", "Şasi Testi" },
            ["dc_walker_hover_100_desc"] = new[] { "Уничтожить {0} врагов на Шагоходе или Ховере", "Destroy {0} enemies piloting a Walker or Hover hull", "Yürüyen veya Hover gövdeyle {0} düşman imha et" },
            ["dc_synergy_1_title"] = new[] { "Боевой резонанс", "Combat Resonance", "Savaş Rezonansı" },
            ["dc_synergy_1_desc"] = new[] { "Активировать любую Синергию сборки (2/3 или 3/3) в бою", "Activate any Build Synergy (2/3 or 3/3) in combat", "Savaşta herhangi bir Sinerjiyi (2/3 veya 3/3) etkinleştir" },
            ["dc_drone_dmg_15k_title"] = new[] { "Огневая поддержка", "Drone Firepower", "Dron Ateş Desteği" },
            ["dc_drone_dmg_15k_desc"] = new[] { "Нанести {0} урона боевым дроном", "Deal {0} damage with a combat drone", "Savaş dronu ile {0} hasar ver" },

            // Уровни угрозы I-III на 5 сюжетных биомах
            ["threat_selector_title_1"] = new[] { "УГРОЗА: I  (Стандарт)", "THREAT: I  (Standard)", "TEHDİT: I  (Standart)" },
            ["threat_selector_title_2"] = new[] { "УГРОЗА: II  (Высокая)", "THREAT: II  (High)", "TEHDİT: II  (Yüksek)" },
            ["threat_selector_title_3"] = new[] { "УГРОЗА: III  (Экстрим)", "THREAT: III  (Extreme)", "TEHDİT: III  (Ekstrem)" },
            ["threat_info_1"] = new[] { "Враги x1.0  |  Лом x1.0  /  Осколки x1.0", "Enemies x1.0  |  Scrap x1.0  /  Shards x1.0", "Düşman x1.0  |  Hurda x1.0  /  Parça x1.0" },
            ["threat_info_1_unlock_hint"] = new[] { "Лом x1.0 / Осколки x1.0  |  Пройдите Угрозу I, чтобы открыть II", "Scrap x1.0 / Shards x1.0  |  Clear Threat I to unlock II", "Hurda x1.0 / Parça x1.0  |  II'yi açmak için Tehdit I'i geç" },
            ["threat_info_2"] = new[] { "Лом x1.4  /  Осколки x1.4  /  Редкие ящики +15%  (Враги: HP x1.45, Урон x1.3)", "Scrap x1.4  /  Shards x1.4  /  Rare crates +15%  (Foes: HP x1.45, DMG x1.3)", "Hurda x1.4  /  Parça x1.4  /  Nadir sandık +%15  (Düşman: HP x1.45, Hasar x1.3)" },
            ["threat_info_3"] = new[] { "Лом x1.85  /  Осколки x1.85  /  Редкие ящики +30%  (Враги: HP x2.1, Урон x1.7)", "Scrap x1.85  /  Shards x1.85  /  Rare crates +30%  (Foes: HP x2.1, DMG x1.7)", "Hurda x1.85  /  Parça x1.85  /  Nadir sandık +%30  (Düşman: HP x2.1, Hasar x1.7)" },
            ["threat_lock_need_1"] = new[] { "Пройдите Угрозу I в этом секторе", "Complete Threat I in this sector", "Bu sektörde Tehdit I'i tamamla" },
            ["threat_lock_need_2"] = new[] { "Пройдите Угрозу II в этом секторе", "Complete Threat II in this sector", "Bu sektörde Tehdit II'yi tamamla" },
            ["hud_threat_2"] = new[] { "УГРОЗА II", "THREAT II", "TEHDİT II" },
            ["hud_threat_3"] = new[] { "УГРОЗА III", "THREAT III", "TEHDİT III" },

            // Торжественный эпилог после победы над 5-м боссом кампании
            ["epilogue_dlg_line1"] = new[] {
                "Победа, командир! Финальный владыка в Токсичных болотах повержен - все 5 секторов вторжения освобождены! Штаб начислил вам особую премию: +2 000 Лома и +25 Осколков.",
                "Victory, Commander! The apex sovereign in the Toxic Swamp has fallen - all 5 invasion sectors are liberated! Command has awarded you +2,000 Scrap and +25 Shards.",
                "Zafer Komutan! Zehirli Bataklıktaki son hükümdar düştü - 5 istila sektörünün tamamı kurtarıldı! Karargah sana +2.000 Hurda ve +25 Parça ödül verdi."
            },
            ["epilogue_dlg_line2"] = new[] {
                "Во всех зачищенных секторах теперь открыты повышенные Уровни угрозы II и III! Враги там опаснее, но вы получите до x1.85 Лома и Осколков и повышенный шанс редких модулей!",
                "Elevated Threat Levels II and III are now unlocked across cleared sectors! Tougher enemies await, yielding up to x1.85 Scrap and Shards plus boosted high-rarity crates!",
                "Temizlenen tüm sektörlerde artık Tehdit Seviyesi II ve III açık! Daha tehlikeli düşmanlar var ama x1.85'e kadar Hurda ve Parça ile daha çok nadir modül kazanırsın!"
            },
            ["epilogue_dlg_line3"] = new[] {
                "Соберите идеальную боевую машину, прокачайте дронов и бросьте вызов Бесконечному режиму в борьбе за топ Лидерборда! Честь и слава, командир!",
                "Assemble your ultimate war machine, max out your drones, and take on Endless Mode to claim the top of the Leaderboard! Honor and glory, Commander!",
                "Kusursuz savaş makineni kur, dronlarını zirveye taşı ve Sıralamanın tepesi için Sonsuz Modda meydan oku! Şan ve şeref seninle Komutan!"
            },
            ["toast_campaign_epilogue_reward"] = new[] {
                "Победа в кампании: +2 000 Лома и +25 Осколков!",
                "Campaign Victory: +2,000 Scrap & +25 Shards!",
                "Sefer Zaferi: +2.000 Hurda ve +25 Parça!"
            },

            // Пропуск Командира (Этап 7, Чат 10)
            ["title_vanguard_commander"] = new[] { "Командир Авангарда", "Vanguard Commander", "Öncü Komutan" },
            ["title_grand_commander"] = new[] { "Гранд-Командир", "Grand Commander", "Büyük Komutan" },

            ["shop_commander_pass_title"] = new[] { "Пропуск Командира (Премиум)", "Commander Pass (Premium)", "Komutan Bileti (Premium)" },
            ["shop_commander_pass_desc"] = new[] { "Открывает всю Премиум-дорожку (20 ур.): +320 Осколков, +12 000 Лома, эксклюзивная Рамка Лидерборда и звание Гранд-Командир!", "Unlocks the full Premium track (20 lvls): +320 Shards, +12,000 Scrap, exclusive Leaderboard Frame & Grand Commander title!", "Tüm Premium yolunu açar (20 sv.): +320 Parça, +12.000 Hurda, özel Sıralama Çerçevesi ve Büyük Komutan unvanı!" },
            ["shop_pass_badge"] = new[] { "ПРОПУСК", "PASS", "BİLET" },
            ["toast_commander_pass_purchased"] = new[] { "Премиум-пропуск Командира активирован! Награды доступны к сбору!", "Commander Pass Premium activated! Rewards are ready to claim!", "Komutan Bileti Premium açıldı! Ödüller alınmaya hazır!" },
            ["lb_frame_commander_pass"] = new[] { "Рамка Пропуска", "Pass Frame", "Bilet Çerçevesi" },

            ["pass_btn"] = new[] { "ПРОПУСК", "PASS", "BİLET" },
            ["pass_modal_title"] = new[] { "ПРОПУСК КОМАНДИРА", "COMMANDER PASS", "KOMUTAN BİLETİ" },
            ["pass_level_label"] = new[] { "Ур. {0} / {1}", "Lv. {0} / {1}", "Sv. {0} / {1}" },
            ["pass_xp_progress"] = new[] { "{0} / {1} XP", "{0} / {1} XP", "{0} / {1} XP" },
            ["pass_xp_max"] = new[] { "МАКС. УРОВЕНЬ", "MAX LEVEL", "MAKS. SEVİYE" },
            ["pass_claim_all_btn"] = new[] { "ЗАБРАТЬ ВСЁ ({0})", "CLAIM ALL ({0})", "TÜMÜNÜ AL ({0})" },
            ["pass_claim_all_empty"] = new[] { "НЕТ НАГРАД", "NO REWARDS", "ÖDÜL YOK" },
            ["pass_buy_premium_btn"] = new[] { "ОТКРЫТЬ ПРЕМИУМ — {0}", "UNLOCK PREMIUM — {0}", "PREMİUM AÇ — {0}" },
            ["pass_buy_premium_noprice"] = new[] { "ОТКРЫТЬ ПРЕМИУМ", "UNLOCK PREMIUM", "PREMİUM AÇ" },
            ["pass_premium_active_badge"] = new[] { "ПРЕМИУМ АКТИВЕН", "PREMIUM ACTIVE", "PREMİUM AKTİF" },
            ["pass_free_col"] = new[] { "БЕСПЛАТНО", "FREE", "ÜCRETSİZ" },
            ["pass_premium_col"] = new[] { "ПРЕМИУМ", "PREMIUM", "PREMİUM" },
            ["pass_status_locked"] = new[] { "ЗАКРЫТО", "LOCKED", "KİLİTLİ" },
            ["pass_status_claim"] = new[] { "ЗАБРАТЬ", "CLAIM", "AL" },
            ["pass_status_claimed"] = new[] { "ЗАБРАНО", "CLAIMED", "ALINDI" },
            ["pass_reward_scrap"] = new[] { "+{0} Лома", "+{0} Scrap", "+{0} Hurda" },
            ["pass_reward_shards"] = new[] { "+{0} Оск.", "+{0} Shards", "+{0} Parça" },
            ["pass_reward_frame"] = new[] { "Рамка Лидерборда", "Leaderboard Frame", "Sıralama Çerçevesi" },
            ["pass_reward_title_short"] = new[] { "Звание: {0}", "Title: {0}", "Unvan: {0}" },
            ["pass_lvl_cell"] = new[] { "УР. {0}", "LV. {0}", "SV. {0}" },
            ["pass_toast_claimed_single"] = new[] { "Награда Пропуска получена: {0}", "Pass reward claimed: {0}", "Bilet ödülü alındı: {0}" },
            ["pass_toast_claimed_all"] = new[] { "Собрано наград Пропуска: {0} (+{1} Лома, +{2} Оск.)", "Claimed {0} Pass rewards (+{1} Scrap, +{2} Shards)", "{0} Bilet ödülü alındı (+{1} Hurda, +{2} Parça)" },
            ["pass_toast_level_up"] = new[] { "Пропуск Командира: достигнут Ур. {0}!", "Commander Pass reached Lv. {0}!", "Komutan Bileti Sv. {0}!" },
            ["result_pass_xp"] = new[] { "+{0} XP Пропуска", "+{0} Pass XP", "+{0} Bilet XP" },
            ["result_pass_xp_levelup"] = new[] { "+{0} XP Пропуска   /   Ур. Пропуска ↑ {1}!", "+{0} Pass XP   /   Pass Lv. ↑ {1}!", "+{0} Bilet XP   /   Bilet Sv. ↑ {1}!" }
        };
    }
}
