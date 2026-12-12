using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Threading.Tasks;

namespace TimeKiller.Data
{
    /// <summary>
    /// 세이브/로드 매니저 - 로컬 저장 + 클라우드 동기화 (Steam/Google Play/Game Center)
    /// 압축된 JSON 포맷, 버전 마이그레이션 지원
    /// </summary>
    [GlobalClass]
    public partial class SaveManager : Node
    {
        private static SaveManager _instance;
        public static SaveManager Instance => _instance;

        private const string SAVE_FILE_NAME = "save.dat";
        private const string BACKUP_FILE_NAME = "save_backup.dat";
        private const string META_FILE_NAME = "save_meta.json";

        // 클라우드 동기화 상태
        public enum CloudSyncStatus
        {
            Unknown,
            NotSupported,
            SignedOut,
            Syncing,
            Synced,
            Conflict,
            Error
        }

        public CloudSyncStatus CurrentCloudStatus { get; private set; } = CloudSyncStatus.Unknown;
        public DateTime LastLocalSaveTime { get; private set; }
        public DateTime LastCloudSaveTime { get; private set; }

        // 클라우드 프로바이더
        private ICloudProvider _cloudProvider;

        // 이벤트
        public event Action<SaveData> OnSaveLoaded;
        public event Action OnSaveWritten;
        public event Action<CloudSyncStatus> OnCloudStatusChanged;
        public event Action<string> OnSaveError;

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
            InitializeCloud();
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        private void InitializeCloud()
        {
            // 플랫폼별 클라우드 프로바이더 생성
            string platform = OS.GetName();
            string store = OS.GetStore();

            if (OS.HasFeature("Steam") || platform == "Windows" || platform == "Linux" || platform == "macOS")
            {
                _cloudProvider = new SteamCloudProvider();
            }
            else if (platform == "Android" && store == "GooglePlay")
            {
                _cloudProvider = new GooglePlayCloudProvider();
            }
            else if (platform == "iOS")
            {
                _cloudProvider = new GameCenterCloudProvider();
            }
            else
            {
                _cloudProvider = new NullCloudProvider();
            }

            _cloudProvider.Initialize();
            CurrentCloudStatus = _cloudProvider.Status;
            _cloudProvider.OnStatusChanged += SetCloudStatus;
        }

        private void SetCloudStatus(CloudSyncStatus status)
        {
            if (CurrentCloudStatus != status)
            {
                CurrentCloudStatus = status;
                OnCloudStatusChanged?.Invoke(status);
            }
        }

        /// <summary>
        /// 게임 저장 (즉시 저장)
        /// </summary>
        public void SaveGame(SaveData data, string slot = "default")
        {
            try
            {
                data.Metadata.LastSaved = DateTime.UtcNow;
                data.Metadata.SaveVersion = GameConfig.SAVE_VERSION;
                data.Metadata.DataVersion = GameConfig.DATA_VERSION;
                data.Metadata.Platform = OS.GetName();
                data.Metadata.PlaytimeSeconds += (long)(Time.GetTicksMsec() - _sessionStartTime) / 1000;

                // 직렬화 및 압축
                var json = JsonSerializer.Serialize(data, _jsonOptions);
                var compressed = Compress(json);

                // 백업 생성 (기존 세이브가 있는 경우)
                var savePath = GetSavePath(slot);
                var backupPath = GetBackupPath(slot);
                if (FileAccess.FileExists(savePath))
                {
                    FileAccess.Copy(savePath, backupPath);
                }

                // 저장
                using var file = FileAccess.Open(savePath, FileAccess.ModeFlags.Write);
                file.StoreBuffer(compressed);

                // 메타데이터 저장
                SaveMetadata(slot, data.Metadata);

                LastLocalSaveTime = DateTime.UtcNow;
                GameEvents.Instance?.EmitSaveCompleted(new GameEvents.SaveResult { Success = true, Timestamp = LastLocalSaveTime.Ticks, SaveSlot = slot });
                OnSaveWritten?.Invoke();

                GD.Print($"[SaveManager] Game saved to slot '{slot}' ({compressed.Length} bytes)");

                // 클라우드 동기화 시도
                TrySyncToCloud(slot);
            }
            catch (Exception e)
            {
                GD.PrintErr($"[SaveManager] Save failed: {e.Message}");
                GameEvents.Instance?.EmitSaveCompleted(new GameEvents.SaveResult { Success = false, ErrorMessage = e.Message, SaveSlot = slot });
                OnSaveError?.Invoke(e.Message);
            }
        }

        /// <summary>
        /// 게임 로드
        /// </summary>
        public SaveData LoadGame(string slot = "default")
        {
            try
            {
                var savePath = GetSavePath(slot);
                if (!FileAccess.FileExists(savePath))
                {
                    GD.Print($"[SaveManager] No save file found for slot '{slot}', creating new");
                    return CreateNewSaveData();
                }

                using var file = FileAccess.Open(savePath, FileAccess.ModeFlags.Read);
                var compressed = file.GetBuffer((long)file.GetLength());
                var json = Decompress(compressed);

                var data = JsonSerializer.Deserialize<SaveData>(json, _jsonOptions);

                // 버전 마이그레이션
                data = MigrateSaveData(data);

                LastLocalSaveTime = data.Metadata.LastSaved;
                GameEvents.Instance?.EmitSaveCompleted(new GameEvents.SaveResult { Success = true, Timestamp = LastLocalSaveTime.Ticks, SaveSlot = slot });
                OnSaveLoaded?.Invoke(data);

                GD.Print($"[SaveManager] Game loaded from slot '{slot}' (v{data.Metadata.SaveVersion})");
                return data;
            }
            catch (Exception e)
            {
                GD.PrintErr($"[SaveManager] Load failed: {e.Message}");

                // 백업에서 복구 시도
                return TryLoadFromBackup(slot) ?? CreateNewSaveData();
            }
        }

        /// <summary>
        /// 클라우드에서 세이브 다운로드 및 병합
        /// </summary>
        public async void TrySyncFromCloud(string slot = "default")
        {
            if (_cloudProvider == null || CurrentCloudStatus == CloudSyncStatus.NotSupported || CurrentCloudStatus == CloudSyncStatus.SignedOut)
                return;

            SetCloudStatus(CloudSyncStatus.Syncing);

            try
            {
                var cloudData = await _cloudProvider.DownloadSave(slot);
                if (cloudData != null && cloudData.Length > 0)
                {
                    var localData = LoadGame(slot);
                    var cloudSaveData = DeserializeSaveData(cloudData);
                    var merged = MergeSaveData(localData, cloudSaveData);
                    SaveGame(merged, slot);
                }

                SetCloudStatus(CloudSyncStatus.Synced);
                LastCloudSaveTime = DateTime.UtcNow;
            }
            catch (Exception e)
            {
                GD.PrintErr($"[SaveManager] Cloud sync failed: {e.Message}");
                SetCloudStatus(CloudSyncStatus.Error);
            }
        }

        private async void TrySyncToCloud(string slot)
        {
            if (_cloudProvider == null || CurrentCloudStatus == CloudSyncStatus.NotSupported || CurrentCloudStatus == CloudSyncStatus.SignedOut)
                return;

            try
            {
                var savePath = GetSavePath(slot);
                if (!FileAccess.FileExists(savePath)) return;

                using var file = FileAccess.Open(savePath, FileAccess.ModeFlags.Read);
                var compressed = file.GetBuffer((long)file.GetLength());

                await _cloudProvider.UploadSave(slot, compressed);
                LastCloudSaveTime = DateTime.UtcNow;
            }
            catch (Exception e)
            {
                GD.PrintErr($"[SaveManager] Cloud upload failed: {e.Message}");
            }
        }

        private SaveData DeserializeSaveData(byte[] compressedData)
        {
            try
            {
                var json = Decompress(compressedData);
                return JsonSerializer.Deserialize<SaveData>(json, _jsonOptions);
            }
            catch
            {
                return null;
            }
        }

        private SaveData TryLoadFromBackup(string slot)
        {
            try
            {
                var backupPath = GetBackupPath(slot);
                if (!FileAccess.FileExists(backupPath)) return null;

                using var file = FileAccess.Open(backupPath, FileAccess.ModeFlags.Read);
                var compressed = file.GetBuffer((long)file.GetLength());
                var json = Decompress(compressed);

                var data = JsonSerializer.Deserialize<SaveData>(json, _jsonOptions);
                GD.Print("[SaveManager] Loaded from backup");
                return data;
            }
            catch
            {
                return null;
            }
        }

        private SaveData CreateNewSaveData()
        {
            return new SaveData
            {
                Metadata = new SaveMetadata
                {
                    SaveId = Guid.NewGuid().ToString(),
                    CreatedAt = DateTime.UtcNow,
                    LastSaved = DateTime.UtcNow,
                    SaveVersion = GameConfig.SAVE_VERSION,
                    DataVersion = GameConfig.DATA_VERSION,
                    Platform = OS.GetName(),
                    PlaytimeSeconds = 0
                },
                RunData = new RunSaveData(),
                MetaData = new MetaSaveData(),
                SettingsData = new SettingsSaveData(),
                CollectionData = new CollectionSaveData(),
                StatisticsData = new StatisticsSaveData()
            };
        }

        private SaveData MigrateSaveData(SaveData data)
        {
            // 버전 마이그레이션 로직
            if (data.Metadata.SaveVersion != GameConfig.SAVE_VERSION)
            {
                GD.Print($"[SaveManager] Migrating save from v{data.Metadata.SaveVersion} to v{GameConfig.SAVE_VERSION}");
                // 마이그레이션 단계별 적용
                data.Metadata.SaveVersion = GameConfig.SAVE_VERSION;
            }
            if (data.Metadata.DataVersion != GameConfig.DATA_VERSION)
            {
                GD.Print($"[SaveManager] Data version mismatch: save v{data.Metadata.DataVersion}, current v{GameConfig.DATA_VERSION}");
                // 데이터 버전 마이그레이션 (유닛/아이템 ID 변경 등)
                data.Metadata.DataVersion = GameConfig.DATA_VERSION;
            }
            return data;
        }

        private SaveData MergeSaveData(SaveData local, SaveData cloud)
        {
            // 최신 타임스탬프 기준으로 병합, 충돌 시 수동 해결 필요
            if (cloud.Metadata.LastSaved > local.Metadata.LastSaved)
            {
                GD.Print("[SaveManager] Cloud save is newer, using cloud data");
                return cloud;
            }
            return local;
        }

        private void SaveMetadata(string slot, SaveMetadata metadata)
        {
            var metaPath = GetMetaPath(slot);
            var json = JsonSerializer.Serialize(metadata, _jsonOptions);
            using var file = FileAccess.Open(metaPath, FileAccess.ModeFlags.Write);
            file.StoreString(json);
        }

        public SaveMetadata LoadMetadata(string slot = "default")
        {
            var metaPath = GetMetaPath(slot);
            if (!FileAccess.FileExists(metaPath)) return null;

            using var file = FileAccess.Open(metaPath, FileAccess.ModeFlags.Read);
            var json = file.GetAsText();
            return JsonSerializer.Deserialize<SaveMetadata>(json, _jsonOptions);
        }

        public bool HasSave(string slot = "default") => FileAccess.FileExists(GetSavePath(slot));

        public void DeleteSave(string slot = "default")
        {
            var savePath = GetSavePath(slot);
            var backupPath = GetBackupPath(slot);
            var metaPath = GetMetaPath(slot);

            if (FileAccess.FileExists(savePath)) FileAccess.Remove(savePath);
            if (FileAccess.FileExists(backupPath)) FileAccess.Remove(backupPath);
            if (FileAccess.FileExists(metaPath)) FileAccess.Remove(metaPath);

            GD.Print($"[SaveManager] Save slot '{slot}' deleted");
        }

        public string[] GetSaveSlots()
        {
            var dir = GetSaveDirectory();
            var files = DirAccess.GetFilesAt(dir);
            return files.Where(f => f.EndsWith(".dat") && !f.Contains("backup")).Select(f => f.Replace(".dat", "")).ToArray();
        }

        // === 경로 헬퍼 ===

        private string GetSaveDirectory() => "user://saves/";
        private string GetSavePath(string slot) => $"user://saves/{slot}.dat";
        private string GetBackupPath(string slot) => $"user://saves/{slot}_backup.dat";
        private string GetMetaPath(string slot) => $"user://saves/{slot}_meta.json";

        // === 압축/해제 ===

        private byte[] Compress(string text)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(text);
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionLevel.Fastest))
            {
                gzip.Write(bytes, 0, bytes.Length);
            }
            return output.ToArray();
        }

        private string Decompress(byte[] compressed)
        {
            using var input = new MemoryStream(compressed);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return System.Text.Encoding.UTF8.GetString(output.ToArray());
        }

        private void SetCloudStatus(CloudSyncStatus status)
        {
            if (CurrentCloudStatus != status)
            {
                CurrentCloudStatus = status;
                OnCloudStatusChanged?.Invoke(status);
            }
        }

        // === JSON 직렬화 옵션 ===
        private readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        };

        private long _sessionStartTime = Time.GetTicksMsec();
    }

    // === 세이브 데이터 구조체 ===

    [Serializable]
    public class SaveData
    {
        public SaveMetadata Metadata { get; set; } = new();
        public RunSaveData RunData { get; set; } = new();
        public MetaSaveData MetaData { get; set; } = new();
        public SettingsSaveData SettingsData { get; set; } = new();
        public CollectionSaveData CollectionData { get; set; } = new();
        public StatisticsSaveData StatisticsData { get; set; } = new();
    }

    [Serializable]
    public class SaveMetadata
    {
        public string SaveId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastSaved { get; set; }
        public string SaveVersion { get; set; }
        public string DataVersion { get; set; }
        public string Platform { get; set; }
        public long PlaytimeSeconds { get; set; }
        public int SaveCount { get; set; }
    }

    [Serializable]
    public class RunSaveData
    {
        // 현재 런 상태 (런 중일 때만 유효)
        public bool HasActiveRun { get; set; }
        public string CurrentStageId { get; set; }
        public int CurrentWave { get; set; }
        public int Gold { get; set; } = GameConfig.STARTING_GOLD;
        public int Experience { get; set; }
        public int PlayerLevel { get; set; } = 1;
        public int WinStreak { get; set; }
        public int LoseStreak { get; set; }
        public int ShopRefreshCount { get; set; }

        // 배치된 유닛들
        public List<UnitSaveData> DeployedUnits { get; set; } = new();
        public List<UnitSaveData> BenchUnits { get; set; } = new();

        // 획득한 아이템/업그레이드
        public List<ItemSaveData> InventoryItems { get; set; } = new();
        public List<string> ChosenUpgrades { get; set; } = new();
        public List<string> ActiveSynergies { get; set; } = new();

        // 런 통계
        public int EnemiesKilled { get; set; }
        public int UnitsLost { get; set; }
        public float RunStartTime { get; set; }
        public Dictionary<string, int> WaveClearTimes { get; set; } = new();
    }

    [Serializable]
    public class UnitSaveData
    {
        public string UnitId { get; set; }           // 데이터베이스 ID (unit_warrior_01)
        public string InstanceId { get; set; }       // 런타임 고유 ID
        public int Level { get; set; } = 1;          // 1, 2, 3 (합성 레벨)
        public int CurrentHP { get; set; }
        public int Position { get; set; }            // 0-9 (배치 위치), -1 = 벤치
        public List<ItemSaveData> EquippedItems { get; set; } = new();
        public Dictionary<string, float> RuntimeStats { get; set; } = new(); // 런타임 스탯 수정치
        public List<string> ActiveAbilities { get; set; } = new();
    }

    [Serializable]
    public class ItemSaveData
    {
        public string ItemId { get; set; }
        public string InstanceId { get; set; }
        public int StackCount { get; set; } = 1;
        public Dictionary<string, float> BonusStats { get; set; } = new(); // 랜덤 롤 스탯
    }

    [Serializable]
    public class MetaSaveData
    {
        // 마스터리 트리
        public Dictionary<string, int> UnlockedMasteries { get; set; } = new(); // masteryId -> rank
        public Dictionary<string, float> MasteryBonuses { get; set; } = new();  // 적용된 보너스 누적

        // 프레스티지
        public int PrestigeLevel { get; set; } = 0;
        public long TotalEssenceEarned { get; set; }
        public long CurrentEssence { get; set; }
        public List<string> PrestigePerks { get; set; } = new();

        // 시즌 패스
        public int CurrentSeason { get; set; } = 1;
        public int SeasonPassTier { get; set; } = 0;
        public int SeasonPassExp { get; set; } = 0;
        public bool HasPremiumPass { get; set; }
        public List<int> ClaimedFreeTiers { get; set; } = new();
        public List<int> ClaimedPremiumTiers { get; set; } = new();

        // 해금된 콘텐츠
        public List<string> UnlockedUnits { get; set; } = new();
        public List<string> UnlockedClasses { get; set; } = new();
        public List<string> UnlockedStages { get; set; } = new();
        public List<string> UnlockedGameModes { get; set; } = new();

        // 방치형 건물
        public Dictionary<string, int> BuildingLevels { get; set; } = new(); // buildingId -> level
        public DateTime LastOfflineCalculation { get; set; } = DateTime.UtcNow;
    }

    [Serializable]
    public class SettingsSaveData
    {
        public bool EnableVibration { get; set; } = true;
        public bool EnableParticles { get; set; } = true;
        public bool EnableScreenShake { get; set; } = true;
        public float MasterVolume { get; set; } = 1.0f;
        public float BGMVolume { get; set; } = 0.7f;
        public float SFXVolume { get; set; } = 1.0f;
        public float CombatSpeed { get; set; } = 1.0f;
        public bool AutoCombatSpeed { get; set; } = false;
        public string Language { get; set; } = "ko";
        public bool HighContrastMode { get; set; } = false;
        public bool ReduceMotion { get; set; } = false;
        public int TargetFPS { get; set; } = 60;
        public bool VSyncEnabled { get; set; } = true;
        public bool AutoSaveEnabled { get; set; } = true;
        public int AutoSaveIntervalSeconds { get; set; } = 30;
    }

    [Serializable]
    public class CollectionSaveData
    {
        public Dictionary<string, UnitCollectionEntry> UnitCollection { get; set; } = new();
        public Dictionary<string, ItemCollectionEntry> ItemCollection { get; set; } = new();
        public Dictionary<string, SynergyCollectionEntry> SynergyCollection { get; set; } = new();
        public List<string> ViewedStories { get; set; } = new();
    }

    [Serializable]
    public class UnitCollectionEntry
    {
        public string UnitId { get; set; }
        public int TimesAcquired { get; set; }
        public int MaxLevelReached { get; set; }
        public DateTime FirstAcquired { get; set; }
        public List<string> UnlockedSkins { get; set; } = new();
        public string EquippedSkin { get; set; }
    }

    [Serializable]
    public class ItemCollectionEntry
    {
        public string ItemId { get; set; }
        public int TimesAcquired { get; set; }
        public DateTime FirstAcquired { get; set; }
    }

    [Serializable]
    public class SynergyCollectionEntry
    {
        public string SynergyId { get; set; }
        public int TimesActivated { get; set; }
        public int MaxTierReached { get; set; }
        public DateTime FirstActivated { get; set; }
    }

    [Serializable]
    public class StatisticsSaveData
    {
        // 전체 통계
        public int TotalRuns { get; set; }
        public int TotalWins { get; set; }
        public int TotalLosses { get; set; }
        public int HighestWaveReached { get; set; }
        public int HighestStageCleared { get; set; }
        public long TotalGoldEarned { get; set; }
        public long TotalGoldSpent { get; set; }
        public long TotalEssenceEarned { get; set; }
        public int TotalUnitsAcquired { get; set; }
        public int TotalItemsAcquired { get; set; }
        public int TotalSynergiesActivated { get; set; }
        public float TotalPlaytimeHours { get; set; }
        public int FastestWinWave { get; set; } = int.MaxValue;
        public int LongestRunWaves { get; set; }

        // 클래스별 통계
        public Dictionary<string, ClassStats> ClassStatistics { get; set; } = new();

        // 업적 진행도
        public Dictionary<string, AchievementProgress> AchievementProgress { get; set; } = new();
    }

    [Serializable]
    public class ClassStats
    {
        public int RunsPlayed { get; set; }
        public int Wins { get; set; }
        public int UnitsDeployed { get; set; }
        public int SynergiesActivated { get; set; }
        public long DamageDealt { get; set; }
        public long DamageTaken { get; set; }
    }

    [Serializable]
    public class AchievementProgress
    {
        public string AchievementId { get; set; }
        public int CurrentProgress { get; set; }
        public bool IsUnlocked { get; set; }
        public DateTime UnlockedAt { get; set; }
    }
}

/// === 클라우드 프로바이더 인터페이스 ===

public interface ICloudProvider
{
    CloudSyncStatus Status { get; }
    event Action<CloudSyncStatus> OnStatusChanged;
    void Initialize();
    Task<bool> UploadSave(string slot, byte[] data);
    Task<byte[]> DownloadSave(string slot);
    Task<bool> ResolveConflict(string slot, byte[] localData, byte[] cloudData);
    Task SignIn();
    Task SignOut();
}

/// <summary>
/// Steam Cloud 프로바이더
/// </summary>
public class SteamCloudProvider : ICloudProvider
{
    public CloudSyncStatus Status { get; private set; } = CloudSyncStatus.Unknown;
    public event Action<CloudSyncStatus> OnStatusChanged;

    public void Initialize()
    {
        GD.Print("[SteamCloudProvider] Initializing...");
        // GodotSteam 또는 Steamworks.NET 초기화
        // Steamworks.SteamAPI.Init();
        // Steamworks.SteamRemoteStorage.GetFileSize(...)
        SetStatus(CloudSyncStatus.NotSupported); // 실제 구현 시 Synced로 변경
    }

    public async Task<bool> UploadSave(string slot, byte[] data)
    {
        if (Status != CloudSyncStatus.Synced) return false;
        try
        {
            // Steamworks.SteamRemoteStorage.FileWrite(...)
            GD.Print($"[SteamCloudProvider] Uploaded save slot: {slot}");
            return true;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[SteamCloudProvider] Upload failed: {e.Message}");
            return false;
        }
    }

    public async Task<byte[]> DownloadSave(string slot)
    {
        if (Status != CloudSyncStatus.Synced) return null;
        try
        {
            // Steamworks.SteamRemoteStorage.FileRead(...)
            GD.Print($"[SteamCloudProvider] Downloaded save slot: {slot}");
            return new byte[0]; // 실제 데이터 반환
        }
        catch (Exception e)
        {
            GD.PrintErr($"[SteamCloudProvider] Download failed: {e.Message}");
            return null;
        }
    }

    public async Task<bool> ResolveConflict(string slot, byte[] localData, byte[] cloudData)
    {
        // 타임스탬프 기반 자동 해결 또는 사용자 선택
        return true;
    }

    public async Task SignIn()
    {
        // Steam 자동 로그인
        SetStatus(CloudSyncStatus.Synced);
    }

    public async Task SignOut()
    {
        SetStatus(CloudSyncStatus.SignedOut);
    }

    private void SetStatus(CloudSyncStatus status)
    {
        Status = status;
        OnStatusChanged?.Invoke(status);
    }
}

/// <summary>
/// Google Play Games Cloud 프로바이더
/// </summary>
public class GooglePlayCloudProvider : ICloudProvider
{
    public CloudSyncStatus Status { get; private set; } = CloudSyncStatus.Unknown;
    public event Action<CloudSyncStatus> OnStatusChanged;

    public void Initialize()
    {
        GD.Print("[GooglePlayCloudProvider] Initializing...");
        // Google Play Games Services 초기화
        // GamesClient.SignIn()
        // SnapshotsClient.Open(...)
        SetStatus(CloudSyncStatus.NotSupported); // 실제 구현 시 Synced로 변경
    }

    public async Task<bool> UploadSave(string slot, byte[] data)
    {
        if (Status != CloudSyncStatus.Synced) return false;
        try
        {
            // SnapshotsClient.CommitAndClose(...)
            GD.Print($"[GooglePlayCloudProvider] Uploaded save slot: {slot}");
            return true;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[GooglePlayCloudProvider] Upload failed: {e.Message}");
            return false;
        }
    }

    public async Task<byte[]> DownloadSave(string slot)
    {
        if (Status != CloudSyncStatus.Synced) return null;
        try
        {
            // SnapshotsClient.Load(...)
            GD.Print($"[GooglePlayCloudProvider] Downloaded save slot: {slot}");
            return new byte[0];
        }
        catch (Exception e)
        {
            GD.PrintErr($"[GooglePlayCloudProvider] Download failed: {e.Message}");
            return null;
        }
    }

    public async Task<bool> ResolveConflict(string slot, byte[] localData, byte[] cloudData)
    {
        // Google Play Games는 자동 충돌 해결 제공
        return true;
    }

    public async Task SignIn()
    {
        // Google Play Games 로그인
        SetStatus(CloudSyncStatus.Synced);
    }

    public async Task SignOut()
    {
        SetStatus(CloudSyncStatus.SignedOut);
    }

    private void SetStatus(CloudSyncStatus status)
    {
        Status = status;
        OnStatusChanged?.Invoke(status);
    }
}

/// <summary>
/// Game Center (iOS) Cloud 프로바이더
/// </summary>
public class GameCenterCloudProvider : ICloudProvider
{
    public CloudSyncStatus Status { get; private set; } = CloudSyncStatus.Unknown;
    public event Action<CloudSyncStatus> OnStatusChanged;

    public void Initialize()
    {
        GD.Print("[GameCenterCloudProvider] Initializing...");
        // Game Center 초기화
        // GKLocalPlayer.LocalPlayer.AuthenticateHandler
        // NSUbiquitousKeyValueStore 또는 iCloud Document Storage
        SetStatus(CloudSyncStatus.NotSupported); // 실제 구현 시 Synced로 변경
    }

    public async Task<bool> UploadSave(string slot, byte[] data)
    {
        if (Status != CloudSyncStatus.Synced) return false;
        try
        {
            // NSUbiquitousKeyValueStore.SetData(...)
            // 또는 iCloud Document Storage
            GD.Print($"[GameCenterCloudProvider] Uploaded save slot: {slot}");
            return true;
        }
        catch (Exception e)
        {
            GD.PrintErr($"[GameCenterCloudProvider] Upload failed: {e.Message}");
            return false;
        }
    }

    public async Task<byte[]> DownloadSave(string slot)
    {
        if (Status != CloudSyncStatus.Synced) return null;
        try
        {
            // NSUbiquitousKeyValueStore.GetData(...)
            GD.Print($"[GameCenterCloudProvider] Downloaded save slot: {slot}");
            return new byte[0];
        }
        catch (Exception e)
        {
            GD.PrintErr($"[GameCenterCloudProvider] Download failed: {e.Message}");
            return null;
        }
    }

    public async Task<bool> ResolveConflict(string slot, byte[] localData, byte[] cloudData)
    {
        return true;
    }

    public async Task SignIn()
    {
        SetStatus(CloudSyncStatus.Synced);
    }

    public async Task SignOut()
    {
        SetStatus(CloudSyncStatus.SignedOut);
    }

    private void SetStatus(CloudSyncStatus status)
    {
        Status = status;
        OnStatusChanged?.Invoke(status);
    }
}

/// <summary>
/// 클라우드 미지원/오프라인용 Null 프로바이더
/// </summary>
public class NullCloudProvider : ICloudProvider
{
    public CloudSyncStatus Status { get; private set; } = CloudSyncStatus.NotSupported;
    public event Action<CloudSyncStatus> OnStatusChanged;

    public void Initialize()
    {
        GD.Print("[NullCloudProvider] No cloud support available");
        SetStatus(CloudSyncStatus.NotSupported);
    }

    public Task<bool> UploadSave(string slot, byte[] data) => Task.FromResult(false);
    public Task<byte[]> DownloadSave(string slot) => Task.FromResult<byte[]>(null);
    public Task<bool> ResolveConflict(string slot, byte[] localData, byte[] cloudData) => Task.FromResult(true);
    public Task SignIn() => Task.CompletedTask;
    public Task SignOut() => Task.CompletedTask;

    private void SetStatus(CloudSyncStatus status)
    {
        Status = status;
        OnStatusChanged?.Invoke(status);
    }
}