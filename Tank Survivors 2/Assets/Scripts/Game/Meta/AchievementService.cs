using System;
using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Meta
{
    public struct AchievementClaimResult
    {
        public bool Success;
        public string AchievementId;
        public int ClaimedTier;
        public int ClaimedStepsCount;
        public int GrantedScrap;
        public int GrantedShards;
        public string UnlockedTitleId;
    }

    public enum AchievementCardState
    {
        InProgress = 0,
        Claimable = 1,
        Completed = 2
    }

    /// <summary>
    /// Сервис достижений и званий:
    /// - 14 основных достижений (6 накопительных 3-ступенчатых + 8 вех) + 3 секретных (за коды).
    /// - Zero-allocation трекинг частых боевых событий с накоплением в памяти и сбросом в YG2.saves
    ///   при открытии новой ступени или в конце забега.
    /// - Мгновенное сохранение в YG2.saves при мета-событиях, сборе наград и смене звания.
    /// </summary>
    public sealed class AchievementService : IDisposable
    {
        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private readonly HangarUpgradeService _upgrades;
        private readonly FeatureUnlockService _featureUnlocks;
        private readonly SpecialChallengeService _challenges;

        private readonly int[] _unlockedTiers;
        private readonly int[] _claimedTiers;
        private readonly HashSet<string> _unlockedTitlesSet = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _scratchSkinIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private readonly int _idxKills;
        private readonly int _idxBosses;
        private readonly int _idxDecor;
        private readonly int _idxScrap;
        private readonly int _idxEndless;
        private readonly int _idxVictories;
        private readonly int _idxMission1;
        private readonly int _idxAllMissions;
        private readonly int _idxMythicOne;
        private readonly int _idxMythicFull;
        private readonly int _idxChallengeOne;
        private readonly int _idxChallengeAll;
        private readonly int _idxSkins3;
        private readonly int _idxDaily7;

        private int _memKills;
        private int _memBosses;
        private int _memDecor;
        private long _memScrap;
        private int _memBestEndlessSec;
        private int _memVictories;
        private bool _dirtyCombatCounters;

        private int _completedMainCount;
        private int _unclaimedTierCount;
        private int _unclaimedAchievementCount;
        private bool _isSubscribed;
        private bool _retroSynced;

        public int CompletedMainCount => _completedMainCount;
        public int MainProgressPercent => Mathf.RoundToInt((_completedMainCount * 100f) / AchievementCatalog.MainAchievementCount);
        public int UnclaimedTierCount => _unclaimedTierCount;
        public int UnclaimedAchievementCount => _unclaimedAchievementCount;
        public bool HasUnclaimedRewards => _unclaimedTierCount > 0;
        public int UnlockedTitleCount => _unlockedTitlesSet.Count;
        public bool HasMasterTitle => _unlockedTitlesSet.Contains(AchievementCatalog.TitleArenaLegend);
        public string EquippedTitleId => YG2.saves != null && !string.IsNullOrEmpty(YG2.saves.equippedTitleId) ? YG2.saves.equippedTitleId : string.Empty;

        public AchievementService(
            GameCatalogDatabase catalog,
            IPlatformService platform,
            HangarUpgradeService upgrades,
            FeatureUnlockService featureUnlocks,
            SpecialChallengeService challenges)
        {
            _catalog = catalog;
            _platform = platform;
            _upgrades = upgrades;
            _featureUnlocks = featureUnlocks;
            _challenges = challenges;

            int count = AchievementCatalog.AchievementCount;
            _unlockedTiers = new int[count];
            _claimedTiers = new int[count];

            _idxKills = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdKills);
            _idxBosses = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdBosses);
            _idxDecor = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdDecor);
            _idxScrap = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdScrap);
            _idxEndless = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdEndless);
            _idxVictories = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdVictories);
            _idxMission1 = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdMission1);
            _idxAllMissions = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdAllMissions);
            _idxMythicOne = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdMythicOne);
            _idxMythicFull = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdMythicFull);
            _idxChallengeOne = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdChallengeOne);
            _idxChallengeAll = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdChallengeAll);
            _idxSkins3 = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdSkins3);
            _idxDaily7 = AchievementCatalog.FindAchievementIndex(AchievementCatalog.IdDaily7);

            RefreshFromSaves();
            SubscribeEvents();
        }

        public void Dispose()
        {
            if (!_isSubscribed) return;
            _isSubscribed = false;
            EventBus.Unsubscribe<ChallengeStateChangedEvent>(OnChallengeStateChanged);
            EventBus.Unsubscribe<DailyRewardClaimedEvent>(OnDailyRewardClaimed);
            EventBus.Unsubscribe<SkinChangedEvent>(OnSkinChanged);
            EventBus.Unsubscribe<SecretCodeRedeemedEvent>(OnSecretCodeRedeemed);
            EventBus.Unsubscribe<RunTimerSecondEvent>(OnRunTimerSecond);
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed) return;
            _isSubscribed = true;
            EventBus.Subscribe<ChallengeStateChangedEvent>(OnChallengeStateChanged);
            EventBus.Subscribe<DailyRewardClaimedEvent>(OnDailyRewardClaimed);
            EventBus.Subscribe<SkinChangedEvent>(OnSkinChanged);
            EventBus.Subscribe<SecretCodeRedeemedEvent>(OnSecretCodeRedeemed);
            EventBus.Subscribe<RunTimerSecondEvent>(OnRunTimerSecond);
        }

        public void RefreshFromSaves()
        {
            Array.Clear(_unlockedTiers, 0, _unlockedTiers.Length);
            Array.Clear(_claimedTiers, 0, _claimedTiers.Length);
            _unlockedTitlesSet.Clear();
            _dirtyCombatCounters = false;

            var saves = YG2.saves;
            if (saves == null)
            {
                _memKills = 0; _memBosses = 0; _memDecor = 0;
                _memScrap = 0; _memBestEndlessSec = 0; _memVictories = 0;
                RecalculateSummaryCounts();
                return;
            }

            EnsureSaveListsInitialized(saves);
            _memKills = Mathf.Max(0, saves.totalEnemiesKilled);
            _memBosses = Mathf.Max(0, saves.totalBossesKilled);
            _memDecor = Mathf.Max(0, saves.totalDecorDestroyed);
            _memScrap = saves.totalScrapCollected > 0 ? saves.totalScrapCollected : 0;
            _memBestEndlessSec = Mathf.Max(0, saves.bestEndlessSeconds);
            _memVictories = Mathf.Max(0, saves.totalMissionVictories);

            int n = saves.achievementIds.Count;
            for (int i = 0; i < n; i++)
            {
                int idx = AchievementCatalog.FindAchievementIndex(saves.achievementIds[i]);
                if (idx < 0) continue;
                int maxTier = AchievementCatalog.GetAchievementByIndex(idx).MaxTier;
                int ut = i < saves.achievementUnlockedTiers.Count ? Mathf.Clamp(saves.achievementUnlockedTiers[i], 0, maxTier) : 0;
                int ct = i < saves.achievementClaimedTiers.Count ? Mathf.Clamp(saves.achievementClaimedTiers[i], 0, ut) : 0;
                _unlockedTiers[idx] = ut;
                _claimedTiers[idx] = ct;
            }

            for (int i = 0; i < saves.unlockedTitleIds.Count; i++)
            {
                string tid = saves.unlockedTitleIds[i];
                if (AchievementCatalog.TryGetTitle(tid, out _)) _unlockedTitlesSet.Add(tid);
            }

            // Гарантируем синхронность званий с уже открытыми ступенями достижений
            for (int i = 0; i < AchievementCatalog.AchievementCount; i++)
            {
                ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(i);
                for (int t = 1; t <= _unlockedTiers[i]; t++)
                {
                    string tid = def.Tiers[t - 1].TitleId;
                    if (!string.IsNullOrEmpty(tid)) _unlockedTitlesSet.Add(tid);
                }
            }

            RecalculateSummaryCounts();
            if (_completedMainCount >= AchievementCatalog.MainAchievementCount)
                _unlockedTitlesSet.Add(AchievementCatalog.TitleArenaLegend);

            if (!string.IsNullOrEmpty(saves.equippedTitleId) && !_unlockedTitlesSet.Contains(saves.equippedTitleId))
                saves.equippedTitleId = string.Empty;
        }

        /// <summary>
        /// Однократная ретро-синхронизация прогресса по текущему сохранению (без спама тостов при старте).
        /// </summary>
        public void PerformRetroSync(bool saveIfChanged = true, bool emitToasts = false)
        {
            var saves = YG2.saves;
            if (saves == null) return;
            if (_retroSynced && !emitToasts)
            {
                // При повторном получении облачного сейва мягко пересчитываем флаги без сброса
                EvaluateAllFromSaves(saveIfChanged, emitToasts: false);
                return;
            }
            _retroSynced = true;
            EvaluateAllFromSaves(saveIfChanged, emitToasts);
        }

        private void EvaluateAllFromSaves(bool saveIfChanged, bool emitToasts)
        {
            var saves = YG2.saves;
            if (saves == null) return;
            EnsureSaveListsInitialized(saves);

            bool changed = false;

            // Ретро-оценка побед в миссиях для старых сохранений (один раз, если счётчик ещё пуст)
            int storyCompletedCount = CountCompletedStoryMissions(saves);
            if (_memVictories == 0 && storyCompletedCount > 0)
            {
                _memVictories = storyCompletedCount;
                saves.totalMissionVictories = _memVictories;
                changed = true;
            }

            changed |= EvaluateTieredIndex(_idxKills, _memKills, emitToasts);
            changed |= EvaluateTieredIndex(_idxBosses, _memBosses, emitToasts);
            changed |= EvaluateTieredIndex(_idxDecor, _memDecor, emitToasts);
            changed |= EvaluateTieredIndex(_idxScrap, _memScrap, emitToasts);
            changed |= EvaluateTieredIndex(_idxEndless, _memBestEndlessSec, emitToasts);
            changed |= EvaluateTieredIndex(_idxVictories, _memVictories, emitToasts);

            bool mission1Done = (_featureUnlocks != null && _featureUnlocks.IsStoryMissionCompleted(1)) || storyCompletedCount >= 1 || saves.highestUnlockedLevelIndex >= 1;
            if (mission1Done) changed |= TryUnlockTier(_idxMission1, 1, emitToasts);
            if (storyCompletedCount >= AchievementCatalog.StoryMissionTargetCount || saves.highestUnlockedLevelIndex >= AchievementCatalog.StoryMissionTargetCount)
                changed |= TryUnlockTier(_idxAllMissions, 1, emitToasts);

            int challengeCount = CountCompletedChallenges(saves);
            if (challengeCount >= 1) changed |= TryUnlockTier(_idxChallengeOne, 1, emitToasts);
            if (challengeCount >= AchievementCatalog.SpecialChallengeTargetCount) changed |= TryUnlockTier(_idxChallengeAll, 1, emitToasts);

            int unlockedSkins = CountUnlockedNonDefaultSkins(saves);
            if (unlockedSkins >= AchievementCatalog.SkinsUnlockTargetCount) changed |= TryUnlockTier(_idxSkins3, 1, emitToasts);
            if (saves.dailyRewardTotalClaims >= AchievementCatalog.DailyClaimsTargetCount) changed |= TryUnlockTier(_idxDaily7, 1, emitToasts);

            // Секретные достижения (по уже открытым секретным скинам)
            for (int i = 0; i < AchievementCatalog.AchievementCount; i++)
            {
                ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(i);
                if (!def.IsSecret || string.IsNullOrEmpty(def.SecretSkinId)) continue;
                if (ListContainsOrdinal(saves.ownedSkinIds, def.SecretSkinId))
                    changed |= TryUnlockTier(i, 1, emitToasts);
            }

            changed |= CheckAndUnlockMasterTitle(emitToasts);
            changed |= SyncTitlesIntoSaveList(saves);

            if (changed)
            {
                RecalculateSummaryCounts();
                if (saveIfChanged)
                {
                    SyncCountersToSave(saves);
                    WriteProgressToSave(saves);
                    _platform?.SaveProgress(true);
                }
                EventBus.Publish(new AchievementStateChangedEvent());
            }
        }

        // ------------------------------------------------------------------
        // Боевые и мета-триггеры (Zero-Allocation на горячем пути)
        // ------------------------------------------------------------------

        public void NotifyEnemyKilled()
        {
            _memKills++;
            _dirtyCombatCounters = true;
            if (EvaluateTieredIndex(_idxKills, _memKills, emitToasts: true))
                CommitUnlockImmediately();
        }

        public void NotifyBossKilled()
        {
            _memBosses++;
            _dirtyCombatCounters = true;
            if (EvaluateTieredIndex(_idxBosses, _memBosses, emitToasts: true))
                CommitUnlockImmediately();
        }

        public void NotifyDecorDestroyed()
        {
            _memDecor++;
            _dirtyCombatCounters = true;
            if (EvaluateTieredIndex(_idxDecor, _memDecor, emitToasts: true))
                CommitUnlockImmediately();
        }

        public void NotifyScrapCollected(int amount)
        {
            if (amount <= 0) return;
            _memScrap += amount;
            _dirtyCombatCounters = true;
            if (EvaluateTieredIndex(_idxScrap, _memScrap, emitToasts: true))
                CommitUnlockImmediately();
        }

        public void NotifyEndlessSecond(int totalSeconds)
        {
            if (totalSeconds <= _memBestEndlessSec) return;
            _memBestEndlessSec = totalSeconds;
            _dirtyCombatCounters = true;
            if (EvaluateTieredIndex(_idxEndless, _memBestEndlessSec, emitToasts: true))
                CommitUnlockImmediately();
        }

        public void NotifyMissionVictory()
        {
            _memVictories++;
            _dirtyCombatCounters = true;
            bool changed = EvaluateTieredIndex(_idxVictories, _memVictories, emitToasts: true);
            changed |= EvaluateMissionMilestones(emitToasts: true);
            if (changed) CommitUnlockImmediately();
            else FlushCombatCounters(saveIfDirty: true);
        }

        public void NotifyPartPickedUp(Rarity rarity)
        {
            if (rarity == Rarity.Mythic && TryUnlockTier(_idxMythicOne, 1, emitToasts: true))
                CommitUnlockImmediately();
        }

        public void NotifyLoadoutUpdated(Rarity hull, Rarity turret, Rarity weapon)
        {
            bool changed = false;
            if (hull == Rarity.Mythic || turret == Rarity.Mythic || weapon == Rarity.Mythic)
                changed |= TryUnlockTier(_idxMythicOne, 1, emitToasts: true);
            if (hull == Rarity.Mythic && turret == Rarity.Mythic && weapon == Rarity.Mythic)
                changed |= TryUnlockTier(_idxMythicFull, 1, emitToasts: true);
            if (changed) CommitUnlockImmediately();
        }

        public void FlushCombatCounters(bool saveIfDirty = true)
        {
            if (!_dirtyCombatCounters || YG2.saves == null) return;
            _dirtyCombatCounters = false;
            SyncCountersToSave(YG2.saves);
            if (saveIfDirty) _platform?.SaveProgress(true);
        }

        // ------------------------------------------------------------------
        // Чтение состояния для UI
        // ------------------------------------------------------------------

        public int GetUnlockedTier(int index) => (index >= 0 && index < _unlockedTiers.Length) ? _unlockedTiers[index] : 0;
        public int GetClaimedTier(int index) => (index >= 0 && index < _claimedTiers.Length) ? _claimedTiers[index] : 0;

        public AchievementCardState GetCardState(int index)
        {
            if (index < 0 || index >= AchievementCatalog.AchievementCount) return AchievementCardState.InProgress;
            int maxTier = AchievementCatalog.GetAchievementByIndex(index).MaxTier;
            if (_claimedTiers[index] < _unlockedTiers[index]) return AchievementCardState.Claimable;
            if (_claimedTiers[index] >= maxTier && maxTier > 0) return AchievementCardState.Completed;
            return AchievementCardState.InProgress;
        }

        public long GetCurrentProgressValue(int index)
        {
            if (index < 0 || index >= AchievementCatalog.AchievementCount) return 0;
            var saves = YG2.saves;
            switch (AchievementCatalog.GetAchievementByIndex(index).MetricType)
            {
                case AchievementMetricType.EnemiesKilled: return _memKills;
                case AchievementMetricType.BossesKilled: return _memBosses;
                case AchievementMetricType.DecorDestroyed: return _memDecor;
                case AchievementMetricType.ScrapCollected: return _memScrap;
                case AchievementMetricType.EndlessSeconds: return _memBestEndlessSec;
                case AchievementMetricType.MissionVictories: return _memVictories;
                case AchievementMetricType.Mission1Completed: return _unlockedTiers[index] >= 1 ? 1 : 0;
                case AchievementMetricType.AllStoryMissionsCompleted: return saves != null ? CountCompletedStoryMissions(saves) : 0;
                case AchievementMetricType.MythicPartFound: return _unlockedTiers[index] >= 1 ? 1 : 0;
                case AchievementMetricType.FullMythicLoadout: return _unlockedTiers[index] >= 1 ? 1 : 0;
                case AchievementMetricType.ChallengeOneCompleted: return saves != null ? Mathf.Min(1, CountCompletedChallenges(saves)) : 0;
                case AchievementMetricType.ChallengeAllCompleted: return saves != null ? CountCompletedChallenges(saves) : 0;
                case AchievementMetricType.SkinsUnlockedCount: return saves != null ? CountUnlockedNonDefaultSkins(saves) : 0;
                case AchievementMetricType.DailyRewardsClaimed: return saves != null ? Mathf.Max(0, saves.dailyRewardTotalClaims) : 0;
                default: return _unlockedTiers[index] >= 1 ? 1 : 0;
            }
        }

        public bool IsTitleUnlocked(string titleId) => !string.IsNullOrEmpty(titleId) && _unlockedTitlesSet.Contains(titleId);

        public string GetEquippedTitleLocalized()
        {
            string tid = EquippedTitleId;
            if (!string.IsNullOrEmpty(tid) && AchievementCatalog.TryGetTitle(tid, out TitleDefinition def))
                return LocalizationService.T(def.NameKey);
            return LocalizationService.T("ach_no_title");
        }

        // ------------------------------------------------------------------
        // Сбор наград и выбор звания (мгновенное сохранение в YG2.saves)
        // ------------------------------------------------------------------

        public bool TryClaimNextTier(string achievementId, out AchievementClaimResult result)
        {
            result = default;
            int idx = AchievementCatalog.FindAchievementIndex(achievementId);
            if (idx < 0 || YG2.saves == null) return false;
            if (!ApplyClaimStep(idx, ref result)) return false;

            CommitClaimChanges(YG2.saves);
            return true;
        }

        public bool ClaimAllAvailable(out AchievementClaimResult totalResult)
        {
            totalResult = default;
            if (YG2.saves == null) return false;
            bool any = false;
            for (int i = 0; i < AchievementCatalog.AchievementCount; i++)
            {
                while (_claimedTiers[i] < _unlockedTiers[i])
                {
                    if (!ApplyClaimStep(i, ref totalResult)) break;
                    any = true;
                }
            }
            if (!any) return false;

            CommitClaimChanges(YG2.saves);
            return true;
        }

        public bool EquipTitle(string titleId)
        {
            var saves = YG2.saves;
            if (saves == null) return false;

            string normalized = string.IsNullOrEmpty(titleId) ? string.Empty : titleId;
            if (!string.IsNullOrEmpty(normalized) && !_unlockedTitlesSet.Contains(normalized)) return false;
            if (string.Equals(saves.equippedTitleId, normalized, StringComparison.Ordinal)) return true;

            saves.equippedTitleId = normalized;
            _platform?.SaveProgress(true);
            // Не вызываем GetLeaderboard/getEntries — локальная строка обновляется мгновенно из YG2.saves
            EventBus.Publish(new EquippedTitleChangedEvent { TitleId = normalized });
            return true;
        }

        // ------------------------------------------------------------------
        // Внутренняя логика
        // ------------------------------------------------------------------

        private bool ApplyClaimStep(int idx, ref AchievementClaimResult agg)
        {
            if (_claimedTiers[idx] >= _unlockedTiers[idx]) return false;
            int nextTier = _claimedTiers[idx] + 1;
            ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(idx);
            AchievementTierReward reward = def.Tiers[nextTier - 1];

            _claimedTiers[idx] = nextTier;
            if (reward.Scrap > 0) GrantScrap(reward.Scrap);
            if (reward.DroneShards > 0) GrantShards(reward.DroneShards);
            if (!string.IsNullOrEmpty(reward.TitleId)) _unlockedTitlesSet.Add(reward.TitleId);

            agg.Success = true;
            agg.AchievementId = def.Id;
            agg.ClaimedTier = nextTier;
            agg.ClaimedStepsCount++;
            agg.GrantedScrap += reward.Scrap;
            agg.GrantedShards += reward.DroneShards;
            if (!string.IsNullOrEmpty(reward.TitleId)) agg.UnlockedTitleId = reward.TitleId;
            return true;
        }

        private void GrantScrap(int amount)
        {
            if (_upgrades != null) _upgrades.AddScrap(amount, saveImmediately: false);
            else if (YG2.saves != null)
            {
                YG2.saves.scrapBalance += amount;
                EventBus.Publish(new ScrapChangedEvent { TotalScrap = YG2.saves.scrapBalance });
            }
        }

        private void GrantShards(int amount)
        {
            if (_upgrades != null) _upgrades.AddDroneShards(amount, saveImmediately: false);
            else if (YG2.saves != null)
            {
                if (YG2.saves.droneShards < 0) YG2.saves.droneShards = 0;
                YG2.saves.droneShards += amount;
                EventBus.Publish(new DroneShardsChangedEvent { TotalShards = YG2.saves.droneShards });
            }
        }

        private void CommitClaimChanges(SavesYG saves)
        {
            EnsureSaveListsInitialized(saves);
            SyncTitlesIntoSaveList(saves);
            WriteProgressToSave(saves);
            RecalculateSummaryCounts();
            _platform?.SaveProgress(true);
            EventBus.Publish(new AchievementStateChangedEvent());
        }

        private void CommitUnlockImmediately()
        {
            var saves = YG2.saves;
            if (saves == null) return;
            EnsureSaveListsInitialized(saves);
            CheckAndUnlockMasterTitle(emitToasts: true);
            SyncTitlesIntoSaveList(saves);
            SyncCountersToSave(saves);
            WriteProgressToSave(saves);
            _dirtyCombatCounters = false;
            RecalculateSummaryCounts();
            _platform?.SaveProgress(true);
            EventBus.Publish(new AchievementStateChangedEvent());
        }

        private bool EvaluateTieredIndex(int idx, long value, bool emitToasts)
        {
            if (idx < 0) return false;
            ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(idx);
            int cur = _unlockedTiers[idx];
            if (cur >= def.MaxTier) return false;

            bool unlockedAny = false;
            for (int t = cur; t < def.MaxTier; t++)
            {
                if (value >= def.Tiers[t].Target)
                {
                    if (TryUnlockTier(idx, t + 1, emitToasts)) unlockedAny = true;
                }
                else break;
            }
            return unlockedAny;
        }

        private bool TryUnlockTier(int idx, int targetTier, bool emitToasts)
        {
            if (idx < 0 || idx >= AchievementCatalog.AchievementCount) return false;
            ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(idx);
            if (targetTier <= _unlockedTiers[idx] || targetTier > def.MaxTier) return false;

            bool changed = false;
            for (int t = _unlockedTiers[idx] + 1; t <= targetTier; t++)
            {
                _unlockedTiers[idx] = t;
                changed = true;
                string tid = def.Tiers[t - 1].TitleId;
                if (!string.IsNullOrEmpty(tid)) _unlockedTitlesSet.Add(tid);

                if (emitToasts)
                {
                    EventBus.Publish(new AchievementUnlockedEvent
                    {
                        AchievementId = def.Id,
                        Tier = t,
                        MaxTier = def.MaxTier,
                        IsSecret = def.IsSecret,
                        TitleId = tid ?? string.Empty
                    });
                }
            }
            return changed;
        }

        private bool CheckAndUnlockMasterTitle(bool emitToasts)
        {
            int completedMain = 0;
            for (int i = 0; i < AchievementCatalog.AchievementCount; i++)
            {
                ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(i);
                if (!def.IsSecret && _unlockedTiers[i] >= def.MaxTier) completedMain++;
            }
            if (completedMain < AchievementCatalog.MainAchievementCount) return false;
            if (!_unlockedTitlesSet.Add(AchievementCatalog.TitleArenaLegend)) return false;

            if (emitToasts)
                EventBus.Publish(new MasterTitleUnlockedEvent { TitleId = AchievementCatalog.TitleArenaLegend });
            return true;
        }

        private bool EvaluateMissionMilestones(bool emitToasts)
        {
            var saves = YG2.saves;
            if (saves == null) return false;
            bool changed = false;
            int storyDone = CountCompletedStoryMissions(saves);
            if ((_featureUnlocks != null && _featureUnlocks.IsStoryMissionCompleted(1)) || storyDone >= 1 || saves.highestUnlockedLevelIndex >= 1)
                changed |= TryUnlockTier(_idxMission1, 1, emitToasts);
            if (storyDone >= AchievementCatalog.StoryMissionTargetCount || saves.highestUnlockedLevelIndex >= AchievementCatalog.StoryMissionTargetCount)
                changed |= TryUnlockTier(_idxAllMissions, 1, emitToasts);
            return changed;
        }

        private void OnChallengeStateChanged(ChallengeStateChangedEvent evt)
        {
            var saves = YG2.saves;
            if (saves == null) return;
            int count = CountCompletedChallenges(saves);
            bool changed = false;
            if (count >= 1) changed |= TryUnlockTier(_idxChallengeOne, 1, emitToasts: true);
            if (count >= AchievementCatalog.SpecialChallengeTargetCount) changed |= TryUnlockTier(_idxChallengeAll, 1, emitToasts: true);
            if (changed) CommitUnlockImmediately();
        }

        private void OnDailyRewardClaimed(DailyRewardClaimedEvent evt)
        {
            if (evt.TotalClaims >= AchievementCatalog.DailyClaimsTargetCount && TryUnlockTier(_idxDaily7, 1, emitToasts: true))
                CommitUnlockImmediately();
        }

        private void OnSkinChanged(SkinChangedEvent evt)
        {
            var saves = YG2.saves;
            if (saves == null) return;
            if (CountUnlockedNonDefaultSkins(saves) >= AchievementCatalog.SkinsUnlockTargetCount && TryUnlockTier(_idxSkins3, 1, emitToasts: true))
                CommitUnlockImmediately();
        }

        private void OnSecretCodeRedeemed(SecretCodeRedeemedEvent evt)
        {
            bool changed = false;
            for (int i = 0; i < AchievementCatalog.AchievementCount; i++)
            {
                ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(i);
                if (!def.IsSecret) continue;
                bool codeMatch = !string.IsNullOrEmpty(evt.Code) && string.Equals(evt.Code, def.SecretCode, StringComparison.Ordinal);
                bool skinMatch = !string.IsNullOrEmpty(evt.SkinId) && string.Equals(evt.SkinId, def.SecretSkinId, StringComparison.Ordinal);
                if (codeMatch || skinMatch) changed |= TryUnlockTier(i, 1, emitToasts: true);
            }
            if (YG2.saves != null && CountUnlockedNonDefaultSkins(YG2.saves) >= AchievementCatalog.SkinsUnlockTargetCount)
                changed |= TryUnlockTier(_idxSkins3, 1, emitToasts: true);
            if (changed) CommitUnlockImmediately();
        }

        private void OnRunTimerSecond(RunTimerSecondEvent evt)
        {
            if (evt.OperationDuration < 0f && evt.TotalSeconds >= 1f)
                NotifyEndlessSecond(Mathf.FloorToInt(evt.TotalSeconds));
        }

        private void RecalculateSummaryCounts()
        {
            _completedMainCount = 0;
            _unclaimedTierCount = 0;
            _unclaimedAchievementCount = 0;
            for (int i = 0; i < AchievementCatalog.AchievementCount; i++)
            {
                ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(i);
                if (!def.IsSecret && _unlockedTiers[i] >= def.MaxTier) _completedMainCount++;
                int diff = _unlockedTiers[i] - _claimedTiers[i];
                if (diff > 0)
                {
                    _unclaimedTierCount += diff;
                    _unclaimedAchievementCount++;
                }
            }
        }

        private void SyncCountersToSave(SavesYG saves)
        {
            saves.totalEnemiesKilled = _memKills;
            saves.totalBossesKilled = _memBosses;
            saves.totalDecorDestroyed = _memDecor;
            saves.totalScrapCollected = _memScrap;
            saves.bestEndlessSeconds = _memBestEndlessSec;
            saves.totalMissionVictories = _memVictories;
        }

        private void WriteProgressToSave(SavesYG saves)
        {
            EnsureSaveListsInitialized(saves);
            saves.achievementIds.Clear();
            saves.achievementUnlockedTiers.Clear();
            saves.achievementClaimedTiers.Clear();
            for (int i = 0; i < AchievementCatalog.AchievementCount; i++)
            {
                if (_unlockedTiers[i] <= 0 && _claimedTiers[i] <= 0) continue;
                saves.achievementIds.Add(AchievementCatalog.GetAchievementByIndex(i).Id);
                saves.achievementUnlockedTiers.Add(_unlockedTiers[i]);
                saves.achievementClaimedTiers.Add(_claimedTiers[i]);
            }
        }

        private bool SyncTitlesIntoSaveList(SavesYG saves)
        {
            bool changed = false;
            foreach (string tid in _unlockedTitlesSet)
            {
                if (!ListContainsOrdinal(saves.unlockedTitleIds, tid))
                {
                    saves.unlockedTitleIds.Add(tid);
                    changed = true;
                }
            }
            return changed;
        }

        private int CountCompletedStoryMissions(SavesYG saves)
        {
            if (saves.completedLevelIds == null || saves.completedLevelIds.Count == 0) return 0;
            int count = 0;
            if (_catalog != null && _catalog.levels != null)
            {
                for (int i = 0; i < _catalog.levels.Count; i++)
                {
                    LevelConfigData lvl = _catalog.levels[i];
                    if (lvl == null || lvl.isEndlessMode || string.IsNullOrEmpty(lvl.levelId)) continue;
                    if (ListContainsOrdinal(saves.completedLevelIds, lvl.levelId)) count++;
                }
                return Mathf.Min(count, AchievementCatalog.StoryMissionTargetCount);
            }
            return Mathf.Min(saves.completedLevelIds.Count, AchievementCatalog.StoryMissionTargetCount);
        }

        private int CountCompletedChallenges(SavesYG saves)
        {
            if (_challenges != null) return _challenges.CompletedCount;
            return saves.completedChallengeIds != null ? saves.completedChallengeIds.Count : 0;
        }

        private int CountUnlockedNonDefaultSkins(SavesYG saves)
        {
            if (saves.ownedSkinIds == null || saves.ownedSkinIds.Count == 0) return 0;
            _scratchSkinIds.Clear();
            for (int i = 0; i < saves.ownedSkinIds.Count; i++)
            {
                string sid = saves.ownedSkinIds[i];
                if (string.IsNullOrEmpty(sid) || string.Equals(sid, "skin_default", StringComparison.OrdinalIgnoreCase)) continue;
                TankSkinData data = _catalog != null ? _catalog.FindSkinExact(sid) : null;
                if (data != null && data.unlockType == SkinUnlockType.DefaultFree) continue;
                _scratchSkinIds.Add(sid);
            }
            return _scratchSkinIds.Count;
        }

        private static void EnsureSaveListsInitialized(SavesYG saves)
        {
            if (saves.achievementIds == null) saves.achievementIds = new List<string>();
            if (saves.achievementUnlockedTiers == null) saves.achievementUnlockedTiers = new List<int>();
            if (saves.achievementClaimedTiers == null) saves.achievementClaimedTiers = new List<int>();
            if (saves.unlockedTitleIds == null) saves.unlockedTitleIds = new List<string>();
            if (saves.equippedTitleId == null) saves.equippedTitleId = string.Empty;
        }

        private static bool ListContainsOrdinal(List<string> list, string value)
        {
            if (list == null || string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], value, StringComparison.Ordinal)) return true;
            return false;
        }

#if UNITY_EDITOR
        public void DebugSimulateKills(int amount)
        {
            if (amount <= 0) return;
            _memKills += amount;
            _dirtyCombatCounters = true;
            EvaluateTieredIndex(_idxKills, _memKills, emitToasts: true);
            CommitUnlockImmediately();
        }

        public void DebugSimulateBossKill()
        {
            NotifyBossKilled();
            FlushCombatCounters(saveIfDirty: true);
        }

        public string DebugUnlockNextAchievement()
        {
            for (int i = 0; i < AchievementCatalog.AchievementCount; i++)
            {
                ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(i);
                if (def.IsSecret) continue;
                if (_unlockedTiers[i] < def.MaxTier)
                {
                    TryUnlockTier(i, _unlockedTiers[i] + 1, emitToasts: true);
                    CommitUnlockImmediately();
                    return def.Id;
                }
            }
            return null;
        }

        public void DebugUnlockSecretByCode(string secretCode)
        {
            for (int i = 0; i < AchievementCatalog.AchievementCount; i++)
            {
                ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(i);
                if (def.IsSecret && string.Equals(def.SecretCode, secretCode, StringComparison.Ordinal))
                {
                    TryUnlockTier(i, 1, emitToasts: true);
                    CommitUnlockImmediately();
                    return;
                }
            }
        }

        public void DebugUnlockAllMainAchievements()
        {
            for (int i = 0; i < AchievementCatalog.AchievementCount; i++)
            {
                ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(i);
                if (def.IsSecret) continue;
                TryUnlockTier(i, def.MaxTier, emitToasts: true);
            }
            CommitUnlockImmediately();
        }

        public void DebugResetAllAchievements()
        {
            var saves = YG2.saves;
            if (saves == null) return;
            EnsureSaveListsInitialized(saves);
            saves.totalEnemiesKilled = 0;
            saves.totalBossesKilled = 0;
            saves.totalDecorDestroyed = 0;
            saves.totalScrapCollected = 0;
            saves.bestEndlessSeconds = 0;
            saves.totalMissionVictories = 0;
            saves.achievementIds.Clear();
            saves.achievementUnlockedTiers.Clear();
            saves.achievementClaimedTiers.Clear();
            saves.unlockedTitleIds.Clear();
            saves.equippedTitleId = string.Empty;
            _retroSynced = false;
            RefreshFromSaves();
            _platform?.SaveProgress(true);
            EventBus.Publish(new EquippedTitleChangedEvent { TitleId = string.Empty });
            EventBus.Publish(new AchievementStateChangedEvent());
        }
#endif
    }
}
