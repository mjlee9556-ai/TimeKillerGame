using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Gameplay;

namespace TimeKiller.UI.Scenes
{
    public partial class RewardSelection : Control
    {
        // UI 참조
        private Label _titleLabel;
        private Label _waveLabel;
        private HBoxContainer _rewardContainer;
        private Button _btnReroll;
        private Label _rerollCostLabel;
        private Button _btnSkip;
        private AnimationPlayer _animPlayer;

        // 보상 데이터
        private List<RewardOption> _currentRewards = new();
        private int _rerollCost = 10;
        private int _freeRerolls = 1;
        private bool _isAnimating = false;

        // 이벤트
        [Signal] public delegate void OnRewardSelectedEventHandler(RewardOption reward);
        [Signal] public delegate void OnRewardsSkippedEventHandler();

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
            GenerateRewards();
        }

        public override void _ExitTree()
        {
            UnsubscribeFromEvents();
        }

        private void CacheNodes()
        {
            _titleLabel = GetNode<Label>("Panel/TitleLabel");
            _waveLabel = GetNode<Label>("Panel/WaveLabel");
            _rewardContainer = GetNode<HBoxContainer>("Panel/RewardContainer");
            _btnReroll = GetNode<Button>("Panel/BottomButtons/BtnReroll");
            _rerollCostLabel = GetNode<Label>("Panel/BottomButtons/RerollCostLabel");
            _btnSkip = GetNode<Button>("Panel/BottomButtons/BtnSkip");
            _animPlayer = GetNode<AnimationPlayer>("AnimationPlayer");
        }

        private void ConnectSignals()
        {
            _btnReroll.Pressed += OnRerollPressed;
            _btnSkip.Pressed += OnSkipPressed;
        }

        private void UnsubscribeFromEvents()
        {
            // 추가 정리 필요시
        }

        public void Initialize(int waveIndex, List<RewardOption> predefinedRewards = null)
        {
            _waveLabel.Text = $"Wave {waveIndex + 1} 클리어! 보상 선택";

            if (predefinedRewards != null && predefinedRewards.Count > 0)
            {
                _currentRewards = predefinedRewards;
            }
            else
            {
                GenerateRewards();
            }

            DisplayRewards();
            _animPlayer.Play("popup_in");
        }

        private void GenerateRewards()
        {
            _currentRewards.Clear();

            var runManager = RunManager.Instance;
            var dataManager = DataManager.Instance;

            if (runManager == null || dataManager == null) return;

            // 보상 타입 결정 (웨이브에 따라)
            int wave = runManager.CurrentWaveIndex + 1;
            bool isBossWave = wave % 5 == 0;

            // 3개 보상 생성
            for (int i = 0; i < 3; i++)
            {
                RewardOption reward = GenerateSingleReward(wave, isBossWave, i);
                _currentRewards.Add(reward);
            }

            // 보스 웨이브면 하나는 유닛/아이템으로 보장
            if (isBossWave && _currentRewards.Count > 0)
            {
                _currentRewards[0] = GenerateBossReward(wave);
            }
        }

        private RewardOption GenerateSingleReward(int wave, bool isBossWave, int index)
        {
            var dataManager = DataManager.Instance;
            var metaManager = MetaManager.Instance;

            // 보상 타입 가중치
            float[] weights;
            if (isBossWave)
            {
                weights = new float[] { 0.1f, 0.1f, 0.3f, 0.3f, 0.1f, 0.1f }; // Unit, Item, Gold, Essence, Skill, Cosmetic
            }
            else
            {
                weights = new float[] { 0.15f, 0.2f, 0.25f, 0.2f, 0.1f, 0.1f };
            }

            string[] types = { "Unit", "Item", "Gold", "Essence", "Skill", "Cosmetic" };
            string selectedType = WeightedRandom(types, weights);

            return selectedType switch
            {
                "Unit" => GenerateUnitReward(wave),
                "Item" => GenerateItemReward(wave),
                "Gold" => GenerateGoldReward(wave),
                "Essence" => GenerateEssenceReward(wave),
                "Skill" => GenerateSkillReward(wave),
                "Cosmetic" => GenerateCosmeticReward(wave),
                _ => GenerateGoldReward(wave)
            };
        }

        private RewardOption GenerateUnitReward(int wave)
        {
            var dataManager = DataManager.Instance;
            var runManager = RunManager.Instance;

            // 웨이브에 따른 희귀도 가중치
            float rareChance = 0.05f + wave * 0.01f;
            float epicChance = 0.01f + wave * 0.005f;
            float legendaryChance = wave > 20 ? 0.005f : 0f;

            UnitRarity rarity = UnitRarity.Common;
            float roll = (float)GD.RandRange(0, 1);
            if (roll < legendaryChance) rarity = UnitRarity.Legendary;
            else if (roll < legendaryChance + epicChance) rarity = UnitRarity.Epic;
            else if (roll < legendaryChance + epicChance + rareChance) rarity = UnitRarity.Rare;
            else if (roll < legendaryChance + epicChance + rareChance + 0.15f) rarity = UnitRarity.Uncommon;

            // 해당 희귀도 유닛 필터링
            var availableUnits = dataManager.GetAllUnits()
                .Where(u => u.Rarity == rarity && u.ClassType != UnitClass.None)
                .ToList();

            if (availableUnits.Count == 0)
            {
                availableUnits = dataManager.GetAllUnits().Where(u => u.Rarity <= UnitRarity.Rare).ToList();
            }

            var unitData = availableUnits[GD.Randi() % availableUnits.Count];

            return new RewardOption
            {
                Type = RewardType.Unit,
                UnitData = unitData,
                Amount = 1,
                DisplayName = unitData.DisplayName,
                Description = $"{GetRarityColor(rarity)}{unitData.DisplayName}[/color] 획득",
                IconPath = unitData.IconPath,
                Rarity = rarity
            };
        }

        private RewardOption GenerateItemReward(int wave)
        {
            var dataManager = DataManager.Instance;

            // 장비 위주로
            var equipments = dataManager.GetAllItems()
                .Where(i => i.Type == ItemType.Weapon || i.Type == ItemType.Armor || i.Type == ItemType.Accessory)
                .ToList();

            if (equipments.Count == 0)
            {
                return GenerateGoldReward(wave);
            }

            // 희귀도 가중치
            ItemRarity rarity = ItemRarity.Common;
            float roll = (float)GD.RandRange(0, 1);
            if (roll < 0.02f) rarity = ItemRarity.Legendary;
            else if (roll < 0.07f) rarity = ItemRarity.Epic;
            else if (roll < 0.2f) rarity = ItemRarity.Rare;
            else if (roll < 0.45f) rarity = ItemRarity.Uncommon;

            var filtered = equipments.Where(i => i.Rarity == rarity).ToList();
            if (filtered.Count == 0) filtered = equipments;

            var itemData = filtered[GD.Randi() % filtered.Count];

            return new RewardOption
            {
                Type = RewardType.Item,
                ItemData = itemData,
                Amount = 1,
                DisplayName = itemData.DisplayName,
                Description = $"{GetItemRarityColor(rarity)}{itemData.DisplayName}[/color] 획득",
                IconPath = itemData.IconPath,
                Rarity = (UnitRarity)(int)rarity
            };
        }

        private RewardOption GenerateGoldReward(int wave)
        {
            int baseGold = 50 + wave * 25;
            int variance = GD.Randi() % (wave * 10) - wave * 5;
            int amount = Mathf.Max(10, baseGold + variance);

            // 메타 보너스 적용
            var metaManager = MetaManager.Instance;
            if (metaManager != null)
            {
                float bonus = metaManager.GetGoldGainBonus();
                amount = Mathf.RoundToInt(amount * (1f + bonus));
            }

            return new RewardOption
            {
                Type = RewardType.Gold,
                Amount = amount,
                DisplayName = "골드",
                Description = $"+{amount:N0} 골드 획득",
                IconPath = "res://assets/ui/gold_icon.png",
                Rarity = UnitRarity.Common
            };
        }

        private RewardOption GenerateEssenceReward(int wave)
        {
            int baseEssence = 5 + wave / 2;
            int variance = GD.Randi() % 5;
            int amount = baseEssence + variance;

            var metaManager = MetaManager.Instance;
            if (metaManager != null)
            {
                float bonus = metaManager.GetEssenceGainBonus();
                amount = Mathf.RoundToInt(amount * (1f + bonus));
            }

            return new RewardOption
            {
                Type = RewardType.Essence,
                Amount = amount,
                DisplayName = "정수",
                Description = $"+{amount} 정수 획득",
                IconPath = "res://assets/ui/essence_icon.png",
                Rarity = UnitRarity.Uncommon
            };
        }

        private RewardOption GenerateSkillReward(int wave)
        {
            var dataManager = DataManager.Instance;
            var skills = dataManager.GetAllSkills()
                .Where(s => s.MaxLevel > 1)
                .ToList();

            if (skills.Count == 0)
            {
                return GenerateGoldReward(wave);
            }

            var skill = skills[GD.Randi() % skills.Count];

            return new RewardOption
            {
                Type = RewardType.Skill,
                SkillData = skill,
                Amount = 1,
                DisplayName = skill.DisplayName,
                Description = $"스킬: [color=#00ffff]{skill.DisplayName}[/color] 습득/강화",
                IconPath = skill.IconPath,
                Rarity = UnitRarity.Rare
            };
        }

        private RewardOption GenerateCosmeticReward(int wave)
        {
            var cosmetics = new[]
            {
                new { id = "cosmetic_frame_bronze", name = "청동 테두리", path = "res://assets/cosmetics/frame_bronze.png" },
                new { id = "cosmetic_emote_victory", name = "승리 이모트", path = "res://assets/cosmetics/emote_victory.png" },
                new { id = "cosmetic_pet_fairy", name = "요정 펫", path = "res://assets/cosmetics/pet_fairy.png" }
            };

            var cosmetic = cosmetics[GD.Randi() % cosmetics.Length];

            return new RewardOption
            {
                Type = RewardType.Cosmetic,
                CosmeticId = cosmetic.id,
                Amount = 1,
                DisplayName = cosmetic.name,
                Description = $"꾸미기 아이템: [color=#ffd700]{cosmetic.name}[/color] 획득",
                IconPath = cosmetic.path,
                Rarity = UnitRarity.Epic
            };
        }

        private RewardOption GenerateBossReward(int wave)
        {
            var dataManager = DataManager.Instance;

            // 보스 보상: 고급 유닛 또는 전설 아이템
            float roll = (float)GD.RandRange(0, 1);

            if (roll < 0.5f)
            {
                // 에픽/레전더리 유닛
                var units = dataManager.GetAllUnits()
                    .Where(u => u.Rarity >= UnitRarity.Epic)
                    .ToList();

                if (units.Count > 0)
                {
                    var unit = units[GD.Randi() % units.Count];
                    return new RewardOption
                    {
                        Type = RewardType.Unit,
                        UnitData = unit,
                        Amount = 1,
                        DisplayName = unit.DisplayName,
                        Description = $"[color=#ff66ff]{unit.DisplayName}[/color] 획득 (보스 보상)",
                        IconPath = unit.IconPath,
                        Rarity = unit.Rarity
                    };
                }
            }

            // 전설 아이템
            var items = dataManager.GetAllItems()
                .Where(i => i.Rarity == ItemRarity.Legendary)
                .ToList();

            if (items.Count > 0)
            {
                var item = items[GD.Randi() % items.Count];
                return new RewardOption
                {
                    Type = RewardType.Item,
                    ItemData = item,
                    Amount = 1,
                    DisplayName = item.DisplayName,
                    Description = $"[color=#ff8800]{item.DisplayName}[/color] 획득 (보스 보상)",
                    IconPath = item.IconPath,
                    Rarity = UnitRarity.Legendary
                };
            }

            return GenerateGoldReward(wave * 3);
        }

        private void DisplayRewards()
        {
            _rewardContainer.GetChildren().ToList().ForEach(c => c.QueueFree());

            for (int i = 0; i < _currentRewards.Count; i++)
            {
                var reward = _currentRewards[i];
                var rewardNode = CreateRewardCard(reward, i);
                _rewardContainer.AddChild(rewardNode);
            }

            UpdateRerollUI();
        }

        private Control CreateRewardCard(RewardOption reward, int index)
        {
            var scene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/RewardCard.tscn");
            var card = scene.Instantiate<Control>();

            var script = card.GetScript<RewardCard>();
            if (script != null)
            {
                script.Initialize(reward, index);
                script.OnCardSelected += OnRewardCardSelected;
            }

            return card;
        }

        private void OnRewardCardSelected(RewardOption reward, int index)
        {
            if (_isAnimating) return;

            _isAnimating = true;
            _animPlayer.Play("popup_out");

            // 보상 적용
            ApplyReward(reward);

            // 선택된 카드 강조
            foreach (var child in _rewardContainer.GetChildren())
            {
                if (child is Control ctrl && ctrl.GetScript<RewardCard>()?.RewardIndex == index)
                {
                    ctrl.Modulate = new Color(1f, 1f, 1f, 1f);
                }
                else
                {
                    var tween = ctrl.CreateTween();
                    tween.TweenProperty(ctrl, "modulate:a", 0.3f, 0.3f);
                }
            }

            // 딜레이 후 씬 전환
            var tween = CreateTween();
            tween.TweenCallback(Callable.From(() =>
            {
                EmitSignal(SignalName.OnRewardSelected, reward);
            }));
            tween.SetDelay(0.5f);
        }

        private void ApplyReward(RewardOption reward)
        {
            var runManager = RunManager.Instance;
            var metaManager = MetaManager.Instance;

            if (runManager == null) return;

            switch (reward.Type)
            {
                case RewardType.Unit:
                    if (reward.UnitData != null)
                    {
                        runManager.AddUnit(reward.UnitData.Id);
                        GameEvents.Instance?.EmitShowToast($"{reward.UnitData.DisplayName}을(를) 획득했습니다!");
                    }
                    break;

                case RewardType.Item:
                    if (reward.ItemData != null)
                    {
                        runManager.AddItem(reward.ItemData.Id);
                        GameEvents.Instance?.EmitShowToast($"{reward.ItemData.DisplayName}을(를) 획득했습니다!");
                    }
                    break;

                case RewardType.Gold:
                    runManager.AddGold(reward.Amount);
                    GameEvents.Instance?.EmitShowToast($"+{reward.Amount:N0} 골드 획득!");
                    break;

                case RewardType.Essence:
                    runManager.AddEssence(reward.Amount);
                    GameEvents.Instance?.EmitShowToast($"+{reward.Amount} 정수 획득!");
                    break;

                case RewardType.Skill:
                    if (reward.SkillData != null)
                    {
                        runManager.AddSkill(reward.SkillData.Id);
                        GameEvents.Instance?.EmitShowToast($"스킬 {reward.SkillData.DisplayName} 습득!");
                    }
                    break;

                case RewardType.Cosmetic:
                    if (metaManager != null && !string.IsNullOrEmpty(reward.CosmeticId))
                    {
                        metaManager.UnlockCosmetic(reward.CosmeticId);
                        GameEvents.Instance?.EmitShowToast($"꾸미기 아이템 {reward.DisplayName} 해금!");
                    }
                    break;
            }
        }

        private void OnRerollPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            var runManager = RunManager.Instance;
            if (runManager == null) return;

            if (_freeRerolls > 0)
            {
                _freeRerolls--;
                GenerateRewards();
                DisplayRewards();
                _animPlayer.Play("reroll");
            }
            else if (runManager.CurrentGold >= _rerollCost)
            {
                runManager.SpendGold(_rerollCost);
                _rerollCost = Mathf.RoundToInt(_rerollCost * 1.5f);
                GenerateRewards();
                DisplayRewards();
                _animPlayer.Play("reroll");
            }
            else
            {
                GameEvents.Instance?.EmitShowTooltip("not_enough_gold");
                AudioManager.Instance?.PlayUISound("error");
            }
        }

        private void UpdateRerollUI()
        {
            if (_freeRerolls > 0)
            {
                _rerollCostLabel.Text = $"무료 {_freeRerolls}회";
                _btnReroll.Disabled = false;
            }
            else
            {
                _rerollCostLabel.Text = $"{_rerollCost}G";
                var runManager = RunManager.Instance;
                _btnReroll.Disabled = runManager?.CurrentGold < _rerollCost;
            }
        }

        private void OnSkipPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            _animPlayer.Play("popup_out");

            var tween = CreateTween();
            tween.TweenCallback(Callable.From(() =>
            {
                EmitSignal(SignalName.OnRewardsSkipped);
            }));
            tween.SetDelay(0.3f);
        }

        private string WeightedRandom(string[] items, float[] weights)
        {
            float total = weights.Sum();
            float roll = (float)GD.RandRange(0, total);
            float accum = 0f;

            for (int i = 0; i < items.Length; i++)
            {
                accum += weights[i];
                if (roll <= accum) return items[i];
            }

            return items[0];
        }

        private string GetRarityColor(UnitRarity rarity)
        {
            return rarity switch
            {
                UnitRarity.Common => "[color=#ffffff]",
                UnitRarity.Uncommon => "[color=#00ff00]",
                UnitRarity.Rare => "[color=#0088ff]",
                UnitRarity.Epic => "[color=#aa00ff]",
                UnitRarity.Legendary => "[color=#ff8800]",
                UnitRarity.Mythic => "[color=#ff00ff]",
                _ => "[color=#ffffff]"
            };
        }

        private string GetItemRarityColor(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Common => "[color=#ffffff]",
                ItemRarity.Uncommon => "[color=#00ff00]",
                ItemRarity.Rare => "[color=#0088ff]",
                ItemRarity.Epic => "[color=#aa00ff]",
                ItemRarity.Legendary => "[color=#ff8800]",
                ItemRarity.Mythic => "[color=#ff00ff]",
                _ => "[color=#ffffff]"
            };
        }
    }

    public enum RewardType
    {
        Unit,
        Item,
        Gold,
        Essence,
        Skill,
        Cosmetic
    }

    public class RewardOption
    {
        public RewardType Type { get; set; }
        public UnitData UnitData { get; set; }
        public ItemData ItemData { get; set; }
        public SkillData SkillData { get; set; }
        public string CosmeticId { get; set; }
        public int Amount { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public string IconPath { get; set; }
        public UnitRarity Rarity { get; set; }
    }
}