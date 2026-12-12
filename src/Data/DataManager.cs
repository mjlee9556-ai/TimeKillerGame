using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TimeKiller.Data
{
    /// <summary>
    /// 데이터 매니저 - 모든 게임 데이터를 JSON에서 로드하고 관리.
    /// 데이터 주도 설계: 밸런스/콘텐츠 변경 시 코드 수정 없이 JSON만 수정하면 됨.
    /// </summary>
    [GlobalClass]
    public partial class DataManager : Node
    {
        private static DataManager _instance;
        public static DataManager Instance => _instance;

        // === 런타임 데이터 캐시 ===
        public Dictionary<string, UnitData> Units { get; private set; } = new();
        public Dictionary<string, ItemData> Items { get; private set; } = new();
        public Dictionary<string, SynergyData> Synergies { get; private set; } = new();
        public Dictionary<string, SkillData> Skills { get; private set; } = new();
        public Dictionary<string, StageData> Stages { get; private set; } = new();
        public Dictionary<string, BuildingData> Buildings { get; private set; } = new();
        public Dictionary<string, MasteryData> Masteries { get; private set; } = new();
        public Dictionary<string, SeasonData> Seasons { get; private set; } = new();
        public Dictionary<string, EnemyData> Enemies { get; private set; } = new();
        public Dictionary<string, ShopPoolData> ShopPools { get; private set; } = new();
        public Dictionary<string, RewardTableData> RewardTables { get; private set; } = new();

        // === 인덱스 ===
        private Dictionary<Rarity, List<string>> _unitsByRarity = new();
        private Dictionary<UnitClass, List<string>> _unitsByClass = new();
        private Dictionary<string, List<string>> _unitsByRace = new();

        public bool IsLoaded { get; private set; }

        [Signal] public delegate void DataLoadedEventHandler();

        public override void _EnterTree()
        {
            _instance = this;
        }

        public override async void _Ready()
        {
            await LoadAllDataAsync();
            IsLoaded = true;
            EmitSignal(SignalName.DataLoaded);
            GD.Print("[DataManager] All data loaded successfully");
        }

        /// <summary>
        /// 모든 데이터 비동기 로드
        /// </summary>
        private async Task LoadAllDataAsync()
        {
            var tasks = new List<Task>
            {
                LoadUnitsAsync(),
                LoadItemsAsync(),
                LoadSynergiesAsync(),
                LoadSkillsAsync(),
                LoadStagesAsync(),
                LoadBuildingsAsync(),
                LoadMasteriesAsync(),
                LoadSeasonsAsync(),
                LoadEnemiesAsync(),
                LoadShopPoolsAsync(),
                LoadRewardTablesAsync()
            };

            await Task.WhenAll(tasks);
            BuildIndexes();
            ValidateData();
        }

        private async Task LoadUnitsAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/units.json");
            if (json == null) return;

            var root = JObject.Parse(json);
            var array = root["units"] as JArray;
            if (array == null) return;

            foreach (var token in array)
            {
                var data = UnitData.FromJToken(token);
                if (data != null)
                    Units[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {Units.Count} units");
        }

        private async Task LoadItemsAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/items.json");
            if (json == null) return;

            var root = JObject.Parse(json);
            var array = root["items"] as JArray;
            if (array == null) return;

            foreach (var token in array)
            {
                var data = ItemData.FromJToken(token);
                if (data != null)
                    Items[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {Items.Count} items");
        }

        private async Task LoadSynergiesAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/synergies.json");
            if (json == null) return;

            var root = JObject.Parse(json);
            var array = root["synergies"] as JArray;
            if (array == null) return;

            foreach (var token in array)
            {
                var data = SynergyData.FromJToken(token);
                if (data != null)
                    Synergies[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {Synergies.Count} synergies");
        }

        private async Task LoadSkillsAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/skills.json");
            if (json == null) return;

            var root = JObject.Parse(json);
            var array = root["skills"] as JArray;
            if (array == null) return;

            foreach (var token in array)
            {
                var data = SkillData.FromJToken(token);
                if (data != null)
                    Skills[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {Skills.Count} skills");
        }

        private async Task LoadStagesAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/stages.json");
            if (json == null) return;

            var root = JObject.Parse(json);
            var array = root["stages"] as JArray;
            if (array == null) return;

            foreach (var token in array)
            {
                var data = StageData.FromJToken(token);
                if (data != null)
                    Stages[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {Stages.Count} stages");

            // stages.json에 내장된 enemies 배열도 함께 로드 (있는 경우)
            var enemiesArray = root["enemies"] as JArray;
            if (enemiesArray != null)
            {
                foreach (var token in enemiesArray)
                {
                    var data = EnemyData.FromJToken(token);
                    if (data != null && !Enemies.ContainsKey(data.Id))
                        Enemies[data.Id] = data;
                }
                GD.Print($"[DataManager] Loaded {enemiesArray.Count} embedded enemies from stages.json (total {Enemies.Count})");
            }
        }

        private async Task LoadBuildingsAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/buildings.json");
            if (json == null) return;

            var root = JObject.Parse(json);
            var array = root["buildings"] as JArray;
            if (array == null) return;

            foreach (var token in array)
            {
                var data = BuildingData.FromJToken(token);
                if (data != null)
                    Buildings[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {Buildings.Count} buildings");
        }

        private async Task LoadMasteriesAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/masteries.json");
            if (json == null) return;

            var root = JObject.Parse(json);
            var array = root["masteries"] as JArray;
            if (array == null) return;

            foreach (var token in array)
            {
                var data = MasteryData.FromJToken(token);
                if (data != null)
                    Masteries[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {Masteries.Count} masteries");
        }

        private async Task LoadSeasonsAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/season_pass.json");
            if (json == null) return;

            var root = JObject.Parse(json);
            var array = root["seasons"] as JArray;
            if (array == null) return;

            foreach (var token in array)
            {
                var data = SeasonData.FromJToken(token);
                if (data != null)
                    Seasons[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {Seasons.Count} seasons");
        }

        private async Task LoadEnemiesAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/enemies.json");
            if (json == null) return;

            // enemies.json은 배열로 바로 시작
            var array = JArray.Parse(json);
            if (array == null) return;

            foreach (var token in array)
            {
                var data = EnemyData.FromJToken(token);
                if (data != null)
                    Enemies[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {Enemies.Count} enemies");
        }

        private async Task LoadShopPoolsAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/shop_pools.json");
            if (json == null) return;

            // shop_pools.json은 배열로 바로 시작
            var array = JArray.Parse(json);
            if (array == null) return;

            foreach (var token in array)
            {
                var data = ShopPoolData.FromJToken(token);
                if (data != null)
                    ShopPools[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {ShopPools.Count} shop pools");
        }

        private async Task LoadRewardTablesAsync()
        {
            var json = await LoadJsonAsync("res://assets/data/reward_tables.json");
            if (json == null) return;

            // reward_tables.json은 배열로 바로 시작
            var array = JArray.Parse(json);
            if (array == null) return;

            foreach (var token in array)
            {
                var data = RewardTableData.FromJToken(token);
                if (data != null)
                    RewardTables[data.Id] = data;
            }
            GD.Print($"[DataManager] Loaded {RewardTables.Count} reward tables");
        }

        private async Task<string> LoadJsonAsync(string path)
        {
            try
            {
                using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
                if (file == null)
                {
                    GD.PushError($"[DataManager] Failed to open file: {path}");
                    return null;
                }
                var json = file.GetAsText();
                file.Close();
                return json;
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Error loading {path}: {ex.Message}");
                return null;
            }
        }

        private void BuildIndexes()
        {
            _unitsByRarity.Clear();
            _unitsByClass.Clear();
            _unitsByRace.Clear();

            foreach (var rarity in Enum.GetValues<Rarity>())
                _unitsByRarity[rarity] = new List<string>();

            foreach (var cls in Enum.GetValues<UnitClass>())
                _unitsByClass[cls] = new List<string>();

            foreach (var unit in Units.Values)
            {
                _unitsByRarity[unit.Rarity].Add(unit.Id);
                _unitsByClass[unit.Class].Add(unit.Id);

                if (!_unitsByRace.ContainsKey(unit.Race))
                    _unitsByRace[unit.Race] = new List<string>();
                _unitsByRace[unit.Race].Add(unit.Id);
            }
        }

        private void ValidateData()
        {
            int errors = 0;

            // 시너지 참조 검증
            foreach (var synergy in Synergies.Values)
            {
                // SynergyData는 이제 RequiredUnitIds 대신 Tiers와 Bonuses를 사용
            }

            // 스테이지 적 참조 검증
            foreach (var stage in Stages.Values)
            {
                foreach (var enemyId in stage.EnemyPool)
                {
                    if (!Enemies.ContainsKey(enemyId))
                    {
                        GD.PrintErr($"[DataManager] Stage '{stage.Id}' references missing enemy: {enemyId}");
                        errors++;
                    }
                }
                foreach (var bossId in stage.BossPool)
                {
                    if (!Enemies.ContainsKey(bossId))
                    {
                        GD.PrintErr($"[DataManager] Stage '{stage.Id}' references missing boss: {bossId}");
                        errors++;
                    }
                }
            }

            // 상점 풀 유닛 참조 검증
            foreach (var pool in ShopPools.Values)
            {
                foreach (var unitId in pool.UnitIds)
                {
                    if (!Units.ContainsKey(unitId))
                    {
                        GD.PrintErr($"[DataManager] ShopPool '{pool.Id}' references missing unit: {unitId}");
                        errors++;
                    }
                }
            }

            if (errors > 0)
                GD.PrintErr($"[DataManager] Validation completed with {errors} errors");
            else
                GD.Print("[DataManager] Data validation passed");
        }

        // === 공개 조회 메서드 ===

        public UnitData GetUnit(string id) => Units.TryGetValue(id, out var u) ? u : null;
        public ItemData GetItem(string id) => Items.TryGetValue(id, out var i) ? i : null;
        public SynergyData GetSynergy(string id) => Synergies.TryGetValue(id, out var s) ? s : null;
        public SkillData GetSkill(string id) => Skills.TryGetValue(id, out var s) ? s : null;
        public StageData GetStage(string id) => Stages.TryGetValue(id, out var s) ? s : null;
        public BuildingData GetBuilding(string id) => Buildings.TryGetValue(id, out var b) ? b : null;
        public MasteryData GetMastery(string id) => Masteries.TryGetValue(id, out var m) ? m : null;
        public SeasonData GetSeason(string id) => Seasons.TryGetValue(id, out var s) ? s : null;
        public EnemyData GetEnemy(string id) => Enemies.TryGetValue(id, out var e) ? e : null;
        public ShopPoolData GetShopPool(string id) => ShopPools.TryGetValue(id, out var s) ? s : null;
        public RewardTableData GetRewardTable(string id) => RewardTables.TryGetValue(id, out var r) ? r : null;

        public IReadOnlyList<string> GetUnitsByRarity(Rarity rarity) => _unitsByRarity.TryGetValue(rarity, out var list) ? list : new List<string>();
        public IReadOnlyList<string> GetUnitsByClass(UnitClass cls) => _unitsByClass.TryGetValue(cls, out var list) ? list : new List<string>();
        public IReadOnlyList<string> GetUnitsByRace(string race) => _unitsByRace.TryGetValue(race, out var list) ? list : new List<string>();

        public IReadOnlyDictionary<string, UnitData> GetAllUnits() => Units;
        public IReadOnlyDictionary<string, ItemData> GetAllItems() => Items;
        public IReadOnlyDictionary<string, SynergyData> GetAllSynergies() => Synergies;

        /// <summary>
        /// 상점 풀에서 랜덤 유닛 선택 (희귀도 가중치 적용)
        /// </summary>
        public string GetRandomUnitFromPool(string poolId, int playerLevel, Random rng = null)
        {
            rng ??= new Random();
            var pool = GetShopPool(poolId);
            if (pool == null) return null;

            // 레벨별 희귀도 가중치 조정
            var weights = pool.GetRarityWeightsForLevel(playerLevel);
            int totalWeight = weights.Values.Sum();
            if (totalWeight == 0) return null;

            int roll = rng.Next(totalWeight);

            int cumulative = 0;
            Rarity selectedRarity = Rarity.Common;
            foreach (var kvp in weights)
            {
                cumulative += kvp.Value;
                if (roll < cumulative)
                {
                    selectedRarity = kvp.Key;
                    break;
                }
            }

            var candidates = GetUnitsByRarity(selectedRarity)
                .Where(id => pool.UnitIds.Length == 0 || pool.UnitIds.Contains(id))
                .ToList();

            if (candidates.Count == 0) return null;
            return candidates[rng.Next(candidates.Count)];
        }

        /// <summary>
        /// 보상 테이블에서 랜덤 보상 생성
        /// </summary>
        public List<RewardData> GenerateRewards(string tableId, int count = 1, Random rng = null)
        {
            rng ??= new Random();
            var table = GetRewardTable(tableId);
            if (table == null) return new List<RewardData>();

            var rewards = new List<RewardData>();
            for (int i = 0; i < count; i++)
            {
                int totalWeight = table.Entries.Sum(e => e.Weight);
                if (totalWeight == 0) continue;

                int roll = rng.Next(totalWeight);
                int cumulative = 0;

                foreach (var entry in table.Entries)
                {
                    cumulative += entry.Weight;
                    if (roll < cumulative)
                    {
                        rewards.Add(entry.CreateReward(rng));
                        break;
                    }
                }
            }
            return rewards;
        }

        /// <summary>
        /// 활성화된 시너지 보너스 계산
        /// </summary>
        public Dictionary<string, float> CalculateSynergyBonuses(List<string> unitIds)
        {
            var bonuses = new Dictionary<string, float>();
            var synergyCounts = new Dictionary<string, int>();

            foreach (var unitId in unitIds)
            {
                var unit = GetUnit(unitId);
                if (unit == null) continue;

                foreach (var synergyId in unit.SynergyIds)
                {
                    if (!synergyCounts.ContainsKey(synergyId))
                        synergyCounts[synergyId] = 0;
                    synergyCounts[synergyId]++;
                }
            }

            foreach (var kvp in synergyCounts)
            {
                var synergy = GetSynergy(kvp.Key);
                if (synergy == null) continue;

                foreach (var tier in synergy.Tiers)
                {
                    if (kvp.Value >= tier.RequiredCount)
                    {
                        foreach (var bonus in tier.Bonuses)
                        {
                            if (!bonuses.ContainsKey(bonus.Key))
                                bonuses[bonus.Key] = 0;
                            bonuses[bonus.Key] += bonus.Value;
                        }
                    }
                }
            }

            return bonuses;
        }
    }

    // === 데이터 클래스들 ===

    public enum UnitClass
    {
        Warrior,
        Ranger,
        Mage,
        Support,
        Rogue,
        Summoner,
        Engineer,
        Bard,
        Assassin,
        Knight
    }

    public enum ItemType
    {
        Weapon,
        Armor,
        Accessory,
        Consumable,
        Material
    }

    public enum Rarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary,
        Mythic
    }

    public enum SynergyType
    {
        Race,
        Class,
        Trait,
        Element
    }

    // 실제 skills.json 스키마에 맞춤
    public enum SkillType
    {
        Active,
        Passive,
        Trigger,
        Ultimate,
        Aura,
        Summon,
        Transform,
        Movement,
        Debuff,
        Buff
    }

    public enum SkillTargetType
    {
        Self,
        Ally,
        Enemy,
        AllAllies,
        AllEnemies,
        RandomAlly,
        RandomEnemy,
        Area,
        Line,
        Cone,
        Backline,
        Corpse,
        PassiveAura
    }

    public class UnitData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public Rarity Rarity { get; set; }
        public UnitClass Class { get; set; }
        public string Race { get; set; }
        public int BaseCost { get; set; }
        public int BaseHP { get; set; }
        public int BaseATK { get; set; }
        public float BaseAttackSpeed { get; set; }
        public int BaseArmor { get; set; }
        public int BaseMagicResist { get; set; }
        public float BaseMoveSpeed { get; set; }
        public float BaseAttackRange { get; set; }
        public float BaseCritChance { get; set; }
        public float BaseCritDamage { get; set; }
        public Dictionary<string, float> GrowthStats { get; set; } = new();
        public string[] SynergyIds { get; set; } = new string[0];
        public string[] SkillIds { get; set; } = new string[0];
        public int MaxLevel { get; set; }
        public int MaxStars { get; set; }
        public int StarUpgradeCost { get; set; }
        public string IconPath { get; set; }

        public static UnitData FromJToken(JToken token)
        {
            try
            {
                var baseStats = token["baseStats"] as JObject;
                var growthStats = token["growthStats"] as JObject;
                var synergyIds = token["synergyIds"] as JArray;
                var skills = token["skills"] as JArray;

                var growth = new Dictionary<string, float>();
                if (growthStats != null)
                {
                    foreach (var prop in growthStats.Properties())
                        growth[prop.Name] = prop.Value.Value<float>();
                }

                return new UnitData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["displayName"]?.Value<string>(),
                    Description = token["description"]?.Value<string>(),
                    Rarity = Enum.Parse<Rarity>(token["rarity"]?.Value<string>() ?? "Common"),
                    Class = Enum.Parse<UnitClass>(token["classType"]?.Value<string>() ?? "Warrior"),
                    Race = token["raceType"]?.Value<string>() ?? "Human",
                    BaseCost = token["baseCost"]?.Value<int>() ?? 1,
                    BaseHP = baseStats?["maxHP"]?.Value<int>() ?? 0,
                    BaseATK = baseStats?["atk"]?.Value<int>() ?? 0,
                    BaseAttackSpeed = baseStats?["atkSpeed"]?.Value<float>() ?? 1.0f,
                    BaseArmor = baseStats?["armor"]?.Value<int>() ?? 0,
                    BaseMagicResist = baseStats?["magicResist"]?.Value<int>() ?? 0,
                    BaseMoveSpeed = baseStats?["moveSpeed"]?.Value<float>() ?? 3.0f,
                    BaseAttackRange = baseStats?["attackRange"]?.Value<float>() ?? 1.0f,
                    BaseCritChance = baseStats?["critChance"]?.Value<float>() ?? 0.05f,
                    BaseCritDamage = baseStats?["critDamage"]?.Value<float>() ?? 1.5f,
                    GrowthStats = growth,
                    SynergyIds = synergyIds?.Select(x => x.Value<string>()).ToArray() ?? new string[0],
                    SkillIds = skills?.Select(x => x.Value<string>()).ToArray() ?? new string[0],
                    MaxLevel = token["maxLevel"]?.Value<int>() ?? 9,
                    MaxStars = token["maxStars"]?.Value<int>() ?? 3,
                    StarUpgradeCost = token["starUpgradeCost"]?.Value<int>() ?? 3,
                    IconPath = token["iconPath"]?.Value<string>() ?? ""
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse unit: {ex.Message}");
                return null;
            }
        }
    }

    public class ItemData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public Rarity Rarity { get; set; }
        public ItemType Type { get; set; }
        public Dictionary<string, float> Stats { get; set; } = new();
        public string UniqueEffect { get; set; }
        public int Price { get; set; }
        public int MaxStack { get; set; }
        public string EquipSlot { get; set; }
        public string[] Tags { get; set; } = new string[0];
        public string IconPath { get; set; }

        public static ItemData FromJToken(JToken token)
        {
            try
            {
                var stats = token["stats"] as JObject;
                var statDict = new Dictionary<string, float>();
                if (stats != null)
                {
                    foreach (var prop in stats.Properties())
                        statDict[prop.Name] = prop.Value.Value<float>();
                }

                var tags = token["tags"] as JArray;

                return new ItemData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["displayName"]?.Value<string>(),
                    Description = token["description"]?.Value<string>(),
                    Rarity = Enum.Parse<Rarity>(token["rarity"]?.Value<string>() ?? "Common"),
                    Type = Enum.Parse<ItemType>(token["itemType"]?.Value<string>() ?? "Material"),
                    Stats = statDict,
                    UniqueEffect = token["uniqueEffect"]?.Value<string>(),
                    Price = token["price"]?.Value<int>() ?? 0,
                    MaxStack = token["maxStack"]?.Value<int>() ?? 1,
                    EquipSlot = token["equipSlot"]?.Value<string>(),
                    Tags = tags?.Select(x => x.Value<string>()).ToArray() ?? new string[0],
                    IconPath = token["iconPath"]?.Value<string>() ?? ""
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse item: {ex.Message}");
                return null;
            }
        }
    }

    public class SynergyData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public SynergyType Type { get; set; }
        public List<SynergyTier> Tiers { get; set; } = new();
        public string IconPath { get; set; }

        public static SynergyData FromJToken(JToken token)
        {
            try
            {
                var tiers = new List<SynergyTier>();
                var tiersArray = token["tiers"] as JArray;
                if (tiersArray != null)
                {
                    foreach (var t in tiersArray)
                    {
                        var bonuses = new Dictionary<string, float>();
                        var bonusesObj = t["bonuses"] as JObject;
                        if (bonusesObj != null)
                        {
                            foreach (var prop in bonusesObj.Properties())
                                bonuses[prop.Name] = prop.Value.Value<float>();
                        }

                        tiers.Add(new SynergyTier
                        {
                            Tier = t["tier"]?.Value<int>() ?? 0,
                            RequiredCount = t["requiredCount"]?.Value<int>() ?? 0,
                            Bonuses = bonuses,
                            Description = t["description"]?.Value<string>() ?? ""
                        });
                    }
                }

                return new SynergyData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["displayName"]?.Value<string>(),
                    Description = token["description"]?.Value<string>(),
                    Type = Enum.Parse<SynergyType>(token["type"]?.Value<string>() ?? "Race"),
                    Tiers = tiers,
                    IconPath = token["iconPath"]?.Value<string>() ?? ""
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse synergy: {ex.Message}");
                return null;
            }
        }
    }

    public class SynergyTier
    {
        public int Tier { get; set; }
        public int RequiredCount { get; set; }
        public Dictionary<string, float> Bonuses { get; set; } = new();
        public string Description { get; set; }
    }

    // 실제 skills.json 스키마에 맞춤
    public class SkillData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public SkillType Type { get; set; }
        public SkillTargetType TargetType { get; set; }
        public float Cooldown { get; set; }
        public int ManaCost { get; set; }
        public float Range { get; set; }
        public float DamageMultiplier { get; set; }
        public string DamageType { get; set; }
        public string Element { get; set; }
        public List<SkillEffect> Effects { get; set; } = new();
        public List<SkillLevelData> Levels { get; set; } = new();
        public string IconPath { get; set; }

        // === 다른 시스템들과의 호환을 위한 계산 프로퍼티 ===
        public int MaxLevel => Levels.Count > 0 ? Levels.Count : 1;
        public Dictionary<int, SkillLevelData> LevelsByRequiredLevel => Levels.ToDictionary(l => l.RequiredUnitLevel);

        public static SkillData FromJToken(JToken token)
        {
            try
            {
                var effects = new List<SkillEffect>();
                var effectsArray = token["effects"] as JArray;
                if (effectsArray != null)
                {
                    foreach (var e in effectsArray)
                    {
                        effects.Add(new SkillEffect
                        {
                            Type = e["type"]?.Value<string>() ?? "",
                            Value = e["value"]?.Value<float>(),
                            Chance = e["chance"]?.Value<float>(),
                            Duration = e["duration"]?.Value<float>(),
                            Radius = e["radius"]?.Value<float>(),
                            Hits = e["hits"]?.Value<int>(),
                            DamageMultiplier = e["damageMultiplier"]?.Value<float>(),
                            Stat = e["stat"]?.Value<string>(),
                            Target = e["target"]?.Value<string>(),
                            Form = e["form"]?.Value<string>(),
                            DamageType = e["damageType"]?.Value<string>(),
                            GuaranteedCrit = e["guaranteedCrit"]?.Value<bool>() ?? false,
                            ArmorPerMissingHP = e["armorPerMissingHP"]?.Value<float>(),
                            ShieldMultiplier = e["shieldMultiplier"]?.Value<float>(),
                            BonusVsUndeadChance = e["bonusVsUndeadChance"]?.Value<float>() ?? e["chance"]?.Value<float>() ?? 1.0f,
                            BonusVsUndeadValue = e["bonusVsUndeadValue"]?.Value<float>()
                        });
                    }
                }

                var levels = new List<SkillLevelData>();
                var levelsArray = token["levels"] as JArray;
                if (levelsArray != null)
                {
                    foreach (var lvl in levelsArray)
                    {
                        levels.Add(new SkillLevelData
                        {
                            RequiredUnitLevel = lvl["requiredUnitLevel"]?.Value<int>() ?? 1,
                            Cooldown = lvl["cooldown"]?.Value<float>(),
                            ManaCost = lvl["manaCost"]?.Value<int>(),
                            Range = lvl["range"]?.Value<float>(),
                            DamageMultiplier = lvl["damageMultiplier"]?.Value<float>(),
                            HealMultiplier = lvl["healMultiplier"]?.Value<float>(),
                            BuffValue = lvl["buffValue"]?.Value<float>(),
                            Hits = lvl["hits"]?.Value<int>(),
                            Duration = lvl["duration"]?.Value<float>(),
                            StealthDuration = lvl["stealthDuration"]?.Value<float>(),
                            StatBonus = lvl["statBonus"]?.Value<float>(),
                            ShieldMultiplier = lvl["shieldMultiplier"]?.Value<float>(),
                            ArmorPerMissingHP = lvl["armorPerMissingHP"]?.Value<float>()
                        });
                    }
                }

                // SkillType 파싱: damageType을 기준으로 매핑
                var dmgType = token["damageType"]?.Value<string>() ?? "Physical";
                var skillType = SkillType.Active;
                switch (dmgType)
                {
                    case "Passive": skillType = SkillType.Passive; break;
                    case "Buff": skillType = SkillType.Buff; break;
                    case "Debuff": skillType = SkillType.Debuff; break;
                    case "Transform": skillType = SkillType.Transform; break;
                    case "Movement": skillType = SkillType.Movement; break;
                    case "Heal": skillType = SkillType.Active; break;
                    case "Holy": skillType = SkillType.Active; break;
                    case "Magic": skillType = SkillType.Active; break;
                    case "Physical": skillType = SkillType.Active; break;
                    default: skillType = SkillType.Active; break;
                }

                // targetType 파싱 - 실제 값들에 맞게 처리
                var targetTypeStr = token["targetType"]?.Value<string>() ?? "Enemy";
                SkillTargetType targetType;
                switch (targetTypeStr)
                {
                    case "Self": targetType = SkillTargetType.Self; break;
                    case "Ally": targetType = SkillTargetType.Ally; break;
                    case "Enemy": targetType = SkillTargetType.Enemy; break;
                    case "AllAllies": targetType = SkillTargetType.AllAllies; break;
                    case "AllEnemies": targetType = SkillTargetType.AllEnemies; break;
                    case "RandomAlly": targetType = SkillTargetType.RandomAlly; break;
                    case "RandomEnemy": targetType = SkillTargetType.RandomEnemy; break;
                    case "Area": targetType = SkillTargetType.Area; break;
                    case "Line": targetType = SkillTargetType.Line; break;
                    case "Cone": targetType = SkillTargetType.Cone; break;
                    case "Backline": targetType = SkillTargetType.Backline; break;
                    case "Corpse": targetType = SkillTargetType.Corpse; break;
                    case "PassiveAura": targetType = SkillTargetType.PassiveAura; break;
                    default: targetType = SkillTargetType.Enemy; break;
                }

                return new SkillData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["displayName"]?.Value<string>(),
                    Description = token["description"]?.Value<string>(),
                    Type = skillType,
                    TargetType = targetType,
                    Cooldown = token["cooldown"]?.Value<float>() ?? 0f,
                    ManaCost = token["manaCost"]?.Value<int>() ?? 0,
                    Range = token["range"]?.Value<float>() ?? 0f,
                    DamageMultiplier = token["damageMultiplier"]?.Value<float>() ?? 0f,
                    DamageType = dmgType,
                    Element = token["element"]?.Value<string>() ?? "",
                    Effects = effects,
                    Levels = levels,
                    IconPath = token["iconPath"]?.Value<string>() ?? ""
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse skill: {ex.Message}");
                return null;
            }
        }
    }

    public class SkillEffect
    {
        public string Type { get; set; }
        public float? Value { get; set; }
        public float? Chance { get; set; }
        public float? Duration { get; set; }
        public float? Radius { get; set; }
        public int? Hits { get; set; }
        public float? DamageMultiplier { get; set; }
        public string Stat { get; set; }
        public string Target { get; set; }
        public string Form { get; set; }
        public string DamageType { get; set; }
        public bool GuaranteedCrit { get; set; }
        public float? ArmorPerMissingHP { get; set; }
        public float? ShieldMultiplier { get; set; }
        public float? BonusVsUndeadChance { get; set; }
        public float? BonusVsUndeadValue { get; set; }
    }

    public class SkillLevelData
    {
        public int RequiredUnitLevel { get; set; }
        public float? Cooldown { get; set; }
        public int? ManaCost { get; set; }
        public float? Range { get; set; }
        public float? DamageMultiplier { get; set; }
        public float? HealMultiplier { get; set; }
        public float? BuffValue { get; set; }
        public int? Hits { get; set; }
        public float? Duration { get; set; }
        public float? StealthDuration { get; set; }
        public float? StatBonus { get; set; }
        public float? ShieldMultiplier { get; set; }
        public float? ArmorPerMissingHP { get; set; }
    }

    public class StageData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public int Chapter { get; set; }
        public int RecommendedLevel { get; set; }
        public int Waves { get; set; }
        public int BossWave { get; set; }
        public string[] EnemyPool { get; set; } = new string[0];
        public string[] BossPool { get; set; } = new string[0];
        public int BaseGoldReward { get; set; }
        public int BaseExpReward { get; set; }
        public int BaseEssenceReward { get; set; }
        public Dictionary<string, List<string>> DropTable { get; set; } = new();
        public JToken UnlockRequirement { get; set; }
        public string BackgroundPath { get; set; }
        public string MusicTrack { get; set; }

        // === 다른 시스템들과의 호환을 위한 계산 프로퍼티 ===
        public int StageIndex => int.TryParse(Id?.Replace("stage_", ""), out var idx) ? idx : 0;
        public int RecommendedPower => RecommendedLevel * 100;
        public string RewardTableId => $"reward_{Id}";
        public string ShopPoolId => Chapter switch
        {
            1 => "shop_pool_early",
            2 => "shop_pool_mid",
            _ => "shop_pool_late"
        };
        public Dictionary<string, object> Modifiers { get; set; } = new();

        public static StageData FromJToken(JToken token)
        {
            try
            {
                var enemyPool = token["enemyPool"] as JArray;
                var bossPool = token["bossPool"] as JArray;
                var dropTable = new Dictionary<string, List<string>>();
                var dropTableObj = token["dropTable"] as JObject;
                if (dropTableObj != null)
                {
                    foreach (var prop in dropTableObj.Properties())
                    {
                        var arr = prop.Value as JArray;
                        if (arr != null)
                            dropTable[prop.Name] = arr.Select(x => x.Value<string>()).ToList();
                    }
                }

                return new StageData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["displayName"]?.Value<string>(),
                    Description = token["description"]?.Value<string>(),
                    Chapter = token["chapter"]?.Value<int>() ?? 1,
                    RecommendedLevel = token["recommendedLevel"]?.Value<int>() ?? 1,
                    Waves = token["waves"]?.Value<int>() ?? 10,
                    BossWave = token["bossWave"]?.Value<int>() ?? 10,
                    EnemyPool = enemyPool?.Select(x => x.Value<string>()).ToArray() ?? new string[0],
                    BossPool = bossPool?.Select(x => x.Value<string>()).ToArray() ?? new string[0],
                    BaseGoldReward = token["baseGoldReward"]?.Value<int>() ?? 0,
                    BaseExpReward = token["baseExpReward"]?.Value<int>() ?? 0,
                    BaseEssenceReward = token["baseEssenceReward"]?.Value<int>() ?? 0,
                    DropTable = dropTable,
                    UnlockRequirement = token["unlockRequirement"],
                    BackgroundPath = token["backgroundPath"]?.Value<string>() ?? "",
                    MusicTrack = token["musicTrack"]?.Value<string>() ?? ""
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse stage: {ex.Message}");
                return null;
            }
        }
    }

    public class BuildingData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public int MaxLevel { get; set; }
        public Dictionary<int, BuildingLevelData> Levels { get; set; } = new();
        public string[] Requirements { get; set; } = new string[0];
        public string IconPath { get; set; }

        public static BuildingData FromJToken(JToken token)
        {
            try
            {
                var levels = new Dictionary<int, BuildingLevelData>();
                var levelsObj = token["levels"] as JObject;
                if (levelsObj != null)
                {
                    foreach (var prop in levelsObj.Properties())
                    {
                        var lvl = prop.Value as JObject;
                        if (lvl != null)
                        {
                            var production = new Dictionary<string, float>();
                            var prodObj = lvl["production"] as JObject;
                            if (prodObj != null)
                            {
                                foreach (var pp in prodObj.Properties())
                                    production[pp.Name] = pp.Value.Value<float>();
                            }

                            var cost = new Dictionary<string, int>();
                            var costObj = lvl["cost"] as JObject;
                            if (costObj != null)
                            {
                                foreach (var cp in costObj.Properties())
                                    cost[cp.Name] = cp.Value.Value<int>();
                            }

                            var effectsArray = lvl["effects"] as JArray;
                            var effects = effectsArray?.Select(x => x.Value<string>()).ToArray() ?? new string[0];

                            levels[int.Parse(prop.Name)] = new BuildingLevelData
                            {
                                Level = int.Parse(prop.Name),
                                Production = production,
                                Cost = cost,
                                Effects = effects,
                                Description = lvl["description"]?.Value<string>() ?? ""
                            };
                        }
                    }
                }

                var reqArray = token["requirements"] as JArray;

                return new BuildingData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["displayName"]?.Value<string>(),
                    Description = token["description"]?.Value<string>(),
                    Category = token["category"]?.Value<string>() ?? "",
                    MaxLevel = token["maxLevel"]?.Value<int>() ?? 10,
                    Levels = levels,
                    Requirements = reqArray?.Select(x => x.Value<string>()).ToArray() ?? new string[0],
                    IconPath = token["iconPath"]?.Value<string>() ?? ""
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse building: {ex.Message}");
                return null;
            }
        }
    }

    public class BuildingLevelData
    {
        public int Level { get; set; }
        public Dictionary<string, float> Production { get; set; } = new();
        public Dictionary<string, int> Cost { get; set; } = new();
        public string[] Effects { get; set; } = new string[0];
        public string Description { get; set; }
    }

    public class MasteryData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public int MaxRank { get; set; }
        public Dictionary<int, MasteryRankData> Ranks { get; set; } = new();
        public string[] Prerequisites { get; set; } = new string[0];
        public string IconPath { get; set; }

        public static MasteryData FromJToken(JToken token)
        {
            try
            {
                var ranks = new Dictionary<int, MasteryRankData>();
                var ranksObj = token["ranks"] as JObject;
                if (ranksObj != null)
                {
                    foreach (var prop in ranksObj.Properties())
                    {
                        var r = prop.Value as JObject;
                        if (r != null)
                        {
                            ranks[int.Parse(prop.Name)] = new MasteryRankData
                            {
                                Rank = int.Parse(prop.Name),
                                Cost = r["cost"]?.Value<int>() ?? 0,
                                Effect = r["effect"]?.Value<string>() ?? "",
                                EffectValue = r["effectValue"]?.Value<float>() ?? 0f,
                                Description = r["description"]?.Value<string>() ?? ""
                            };
                        }
                    }
                }

                var preArray = token["prerequisites"] as JArray;

                return new MasteryData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["displayName"]?.Value<string>(),
                    Description = token["description"]?.Value<string>(),
                    Category = token["category"]?.Value<string>() ?? "",
                    MaxRank = token["maxRank"]?.Value<int>() ?? 10,
                    Ranks = ranks,
                    Prerequisites = preArray?.Select(x => x.Value<string>()).ToArray() ?? new string[0],
                    IconPath = token["iconPath"]?.Value<string>() ?? ""
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse mastery: {ex.Message}");
                return null;
            }
        }
    }

    public class MasteryRankData
    {
        public int Rank { get; set; }
        public int Cost { get; set; }
        public string Effect { get; set; }
        public float EffectValue { get; set; }
        public string Description { get; set; }
    }

    public class SeasonData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public int Number { get; set; }
        public long StartTime { get; set; }
        public long EndTime { get; set; }
        public Dictionary<int, SeasonReward> FreeTrack { get; set; } = new();
        public Dictionary<int, SeasonReward> PremiumTrack { get; set; } = new();
        public string IconPath { get; set; }

        public static SeasonData FromJToken(JToken token)
        {
            try
            {
                var free = new Dictionary<int, SeasonReward>();
                var freeObj = token["freeTrack"] as JObject;
                if (freeObj != null)
                {
                    foreach (var prop in freeObj.Properties())
                    {
                        var r = prop.Value as JObject;
                        if (r != null)
                        {
                            free[int.Parse(prop.Name)] = new SeasonReward
                            {
                                Tier = int.Parse(prop.Name),
                                RewardType = r["type"]?.Value<string>() ?? "",
                                RewardId = r["id"]?.Value<string>() ?? "",
                                Amount = r["amount"]?.Value<int>() ?? 1
                            };
                        }
                    }
                }

                var premium = new Dictionary<int, SeasonReward>();
                var premiumObj = token["premiumTrack"] as JObject;
                if (premiumObj != null)
                {
                    foreach (var prop in premiumObj.Properties())
                    {
                        var r = prop.Value as JObject;
                        if (r != null)
                        {
                            premium[int.Parse(prop.Name)] = new SeasonReward
                            {
                                Tier = int.Parse(prop.Name),
                                RewardType = r["type"]?.Value<string>() ?? "",
                                RewardId = r["id"]?.Value<string>() ?? "",
                                Amount = r["amount"]?.Value<int>() ?? 1
                            };
                        }
                    }
                }

                return new SeasonData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["displayName"]?.Value<string>(),
                    Description = token["description"]?.Value<string>(),
                    Number = token["number"]?.Value<int>() ?? 1,
                    StartTime = token["startTime"]?.Value<long>() ?? 0,
                    EndTime = token["endTime"]?.Value<long>() ?? 0,
                    FreeTrack = free,
                    PremiumTrack = premium,
                    IconPath = token["iconPath"]?.Value<string>() ?? ""
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse season: {ex.Message}");
                return null;
            }
        }
    }

    public class SeasonReward
    {
        public int Tier { get; set; }
        public string RewardType { get; set; }
        public string RewardId { get; set; }
        public int Amount { get; set; }
    }

    public class EnemyData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public int HP { get; set; }
        public int ATK { get; set; }
        public int Armor { get; set; }
        public float AttackSpeed { get; set; }
        public int Range { get; set; }
        public string[] Abilities { get; set; } = new string[0];
        public string IconPath { get; set; }
        public int ExpReward { get; set; }
        public int GoldReward { get; set; }

        public static EnemyData FromJToken(JToken token)
        {
            try
            {
                var abilities = token["abilities"] as JArray;
                var skills = token["skills"] as JArray;
                var baseStats = token["baseStats"] as JObject;
                var rewards = token["rewards"] as JObject;

                // 평탄 스키마 (enemies.json): hp, atk, armor, atk_speed, range, name, icon, exp, gold
                // 중첩 스키마 (stages.json 내장): baseStats{maxHP,atk,atkSpeed,armor,attackRange}, displayName, iconPath, rewards{gold,exp,essence}
                var hp = token["hp"]?.Value<int>() ?? baseStats?["maxHP"]?.Value<int>() ?? 0;
                var atk = token["atk"]?.Value<int>() ?? baseStats?["atk"]?.Value<int>() ?? 0;
                var armor = token["armor"]?.Value<int>() ?? baseStats?["armor"]?.Value<int>() ?? 0;
                var attackSpeed = token["atk_speed"]?.Value<float>() ?? baseStats?["atkSpeed"]?.Value<float>() ?? 1.0f;
                var range = token["range"]?.Value<int>() ?? (int)Math.Round(baseStats?["attackRange"]?.Value<float>() ?? 1.0f);
                var exp = token["exp"]?.Value<int>() ?? rewards?["exp"]?.Value<int>() ?? 0;
                var gold = token["gold"]?.Value<int>() ?? rewards?["gold"]?.Value<int>() ?? 0;

                // abilities가 없으면 skills를 사용
                string[] abilityList;
                if (abilities != null && abilities.Count > 0)
                    abilityList = abilities.Select(x => x.Value<string>()).ToArray();
                else if (skills != null)
                    abilityList = skills.Select(x => x.Value<string>()).ToArray();
                else
                    abilityList = new string[0];

                return new EnemyData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["name"]?.Value<string>() ?? token["displayName"]?.Value<string>() ?? "",
                    HP = hp,
                    ATK = atk,
                    Armor = armor,
                    AttackSpeed = attackSpeed,
                    Range = range,
                    Abilities = abilityList,
                    IconPath = token["icon"]?.Value<string>() ?? token["iconPath"]?.Value<string>() ?? "",
                    ExpReward = exp,
                    GoldReward = gold
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse enemy: {ex.Message}");
                return null;
            }
        }
    }

    public class ShopPoolData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string[] UnitIds { get; set; } = new string[0];
        public Dictionary<string, Dictionary<string, int>> WeightsByLevel { get; set; } = new();

        public Dictionary<Rarity, int> GetRarityWeightsForLevel(int level)
        {
            var keys = WeightsByLevel.Keys.Where(k => int.Parse(k) <= level).ToList();
            if (keys.Count == 0) return new Dictionary<Rarity, int>();

            int closestKey = keys.Max(int.Parse);
            var rarityWeights = new Dictionary<Rarity, int>();
            if (WeightsByLevel.TryGetValue(closestKey.ToString(), out var levelWeights))
            {
                foreach (var kvp in levelWeights)
                {
                    if (Enum.TryParse<Rarity>(kvp.Key, out var rarity))
                        rarityWeights[rarity] = kvp.Value;
                }
            }
            return rarityWeights;
        }

        public static ShopPoolData FromJToken(JToken token)
        {
            try
            {
                var weights = new Dictionary<string, Dictionary<string, int>>();
                var weightsObj = token["weights"] as JObject;
                if (weightsObj != null)
                {
                    foreach (var levelProp in weightsObj.Properties())
                    {
                        var rarityObj = levelProp.Value as JObject;
                        var rarityWeights = new Dictionary<string, int>();
                        if (rarityObj != null)
                        {
                            foreach (var rarityProp in rarityObj.Properties())
                                rarityWeights[rarityProp.Name] = rarityProp.Value.Value<int>();
                        }
                        weights[levelProp.Name] = rarityWeights;
                    }
                }

                var unitsArray = token["units"] as JArray;

                return new ShopPoolData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["name"]?.Value<string>(),
                    UnitIds = unitsArray?.Select(x => x.Value<string>()).ToArray() ?? new string[0],
                    WeightsByLevel = weights
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse shop pool: {ex.Message}");
                return null;
            }
        }
    }

    public class RewardTableData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public List<RewardEntry> Entries { get; set; } = new();

        public static RewardTableData FromJToken(JToken token)
        {
            try
            {
                var entries = new List<RewardEntry>();
                var entriesArray = token["entries"] as JArray;
                if (entriesArray != null)
                {
                    foreach (var e in entriesArray)
                    {
                        entries.Add(new RewardEntry
                        {
                            Weight = e["weight"]?.Value<int>() ?? 0,
                            Type = e["type"]?.Value<string>() ?? "",
                            Min = e["min"]?.Value<int>() ?? 1,
                            Max = e["max"]?.Value<int>() ?? 1,
                            UnitRarity = e["unit_rarity"]?.Value<string>(),
                            ItemRarity = e["item_rarity"]?.Value<string>()
                        });
                    }
                }

                return new RewardTableData
                {
                    Id = token["id"]?.Value<string>(),
                    DisplayName = token["name"]?.Value<string>(),
                    Entries = entries
                };
            }
            catch (Exception ex)
            {
                GD.PushError($"[DataManager] Failed to parse reward table: {ex.Message}");
                return null;
            }
        }
    }

    public class RewardEntry
    {
        public int Weight { get; set; }
        public string Type { get; set; } // Gold, Experience, Unit, Item, Essence, UpgradeChoice, PrestigeCurrency
        public int Min { get; set; }
        public int Max { get; set; }
        public string UnitRarity { get; set; }
        public string ItemRarity { get; set; }

        public RewardData CreateReward(Random rng)
        {
            return new RewardData
            {
                Type = Type,
                Amount = rng.Next(Min, Max + 1),
                UnitRarity = UnitRarity,
                ItemRarity = ItemRarity
            };
        }
    }

    public class RewardData
    {
        public string Type { get; set; }
        public int Amount { get; set; }
        public string UnitRarity { get; set; }
        public string ItemRarity { get; set; }
    }
}