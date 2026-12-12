using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Meta;
using TimeKiller.Data;

namespace TimeKiller.UI.Components
{
    public partial class BuildingUI : Control
    {
        // UI 참조
        private VBoxContainer _buildingList;
        private Panel _buildingDetailPanel;
        private Label _detailName;
        private Label _detailDesc;
        private Label _detailLevel;
        private Label _detailProduction;
        private Label _detailEffects;
        private Label _detailCost;
        private Button _btnUpgrade;
        private Button _btnMax;
        private Label _productionRateLabel;

        // 상태
        private BuildingData _selectedBuilding = null;

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
        }

        public void Initialize()
        {
            Refresh();
        }

        private void CacheNodes()
        {
            _buildingList = GetNode<VBoxContainer>("BuildingList");
            _buildingDetailPanel = GetNode<Panel>("DetailPanel");
            _detailName = GetNode<Label>("DetailPanel/DetailName");
            _detailDesc = GetNode<Label>("DetailPanel/DetailDesc");
            _detailLevel = GetNode<Label>("DetailPanel/DetailLevel");
            _detailProduction = GetNode<Label>("DetailPanel/DetailProduction");
            _detailEffects = GetNode<Label>("DetailPanel/DetailEffects");
            _detailCost = GetNode<Label>("DetailPanel/DetailCost");
            _btnUpgrade = GetNode<Button>("DetailPanel/BtnUpgrade");
            _btnMax = GetNode<Button>("DetailPanel/BtnMax");
            _productionRateLabel = GetNode<Label>("ProductionRateLabel");
        }

        private void ConnectSignals()
        {
            _btnUpgrade.Pressed += OnUpgradePressed;
            _btnMax.Pressed += OnMaxPressed;
        }

        public void Refresh()
        {
            BuildBuildingList();
            UpdateDetailPanel();
            UpdateProductionRate();
        }

        private void BuildBuildingList()
        {
            _buildingList.GetChildren().ToList().ForEach(c => c.QueueFree());

            var metaManager = MetaManager.Instance;
            var dataManager = DataManager.Instance;

            if (metaManager == null || dataManager == null) return;

            // 카테고리별로 그룹화
            var buildings = dataManager.GetAllBuildings();
            var categories = buildings.Select(b => b.Category).Distinct().OrderBy(c => c).ToList();

            foreach (var category in categories)
            {
                // 카테고리 헤더
                var categoryLabel = new Label();
                categoryLabel.Text = $"=== {category} ===";
                categoryLabel.AddThemeFontSizeOverride("font_size", 20);
                categoryLabel.AddThemeColorOverride("font_color", new Color(1f, 0.9f, 0.3f, 1f));
                categoryLabel.CustomMinimumSize = new Vector2(0, 40);
                _buildingList.AddChild(categoryLabel);

                var categoryBuildings = buildings.Where(b => b.Category == category).OrderBy(b => b.Id).ToList();

                foreach (var building in categoryBuildings)
                {
                    var buildingItem = CreateBuildingItem(building);
                    _buildingList.AddChild(buildingItem);
                }
            }
        }

        private Control CreateBuildingItem(BuildingData building)
        {
            var metaManager = MetaManager.Instance;
            int currentLevel = metaManager?.GetBuildingLevel(building.Id) ?? 0;
            bool isUnlocked = currentLevel > 0 || IsBuildingUnlocked(building);
            bool canUpgrade = isUnlocked && currentLevel < building.MaxLevel && CanAfford(building, currentLevel + 1);

            var container = new HBoxContainer();
            container.CustomMinimumSize = new Vector2(0, 80);
            container.ThemeOverrideConstants = new Godot.Collections.Dictionary { { "h_separation", 10 } };

            // 아이콘
            var icon = new TextureRect();
            icon.CustomMinimumSize = new Vector2(64, 64);
            icon.ExpandMode = TextureRect.ExpandModeEnum.KeepSizeCentered;
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            if (!string.IsNullOrEmpty(building.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(building.IconPath);
                if (texture != null) icon.Texture = texture;
            }
            container.AddChild(icon);

            // 정보 영역
            var infoVBox = new VBoxContainer();
            infoVBox.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

            var nameLabel = new Label();
            nameLabel.Text = building.DisplayName;
            nameLabel.AddThemeFontSizeOverride("font_size", 18);
            nameLabel.AddThemeColorOverride("font_color", isUnlocked ? Colors.White : Colors.Gray);
            infoVBox.AddChild(nameLabel);

            var levelLabel = new Label();
            levelLabel.Text = $"Lv.{currentLevel} / {building.MaxLevel}";
            levelLabel.AddThemeFontSizeOverride("font_size", 14);
            levelLabel.AddThemeColorOverride("font_color", isUnlocked ? new Color(0.8f, 0.9f, 1f, 1f) : Colors.Gray);
            infoVBox.AddChild(levelLabel);

            var descLabel = new Label();
            descLabel.Text = building.Description;
            descLabel.AddThemeFontSizeOverride("font_size", 12);
            descLabel.AddThemeColorOverride("font_color", new Color(0.7f, 0.7f, 0.8f, 1f));
            descLabel.AutowrapMode = TextServer.AutowrapMode.Word;
            infoVBox.AddChild(descLabel);

            container.AddChild(infoVBox);

            // 생산량 표시
            if (isUnlocked && currentLevel > 0)
            {
                var productionLabel = new Label();
                var production = building.GetProduction(currentLevel);
                productionLabel.Text = $"+{production.Amount:N1} {production.Resource}/초";
                productionLabel.AddThemeFontSizeOverride("font_size", 14);
                productionLabel.AddThemeColorOverride("font_color", new Color(0.3f, 1f, 0.5f, 1f));
                productionLabel.HorizontalAlignment = HorizontalAlignment.Right;
                productionLabel.CustomMinimumSize = new Vector2(180, 0);
                container.AddChild(productionLabel);
            }

            // 업그레이드 버튼 / 잠금 상태
            var btnContainer = new VBoxContainer();
            btnContainer.CustomMinimumSize = new Vector2(120, 0);
            btnContainer.Alignment = BoxContainer.AlignmentMode.Center;

            if (!isUnlocked)
            {
                var lockLabel = new Label();
                lockLabel.Text = "[color=#888888]잠금[/color]";
                lockLabel.HorizontalAlignment = HorizontalAlignment.Center;
                lockLabel.BbcodeEnabled = true;
                btnContainer.AddChild(lockLabel);

                var reqLabel = new Label();
                reqLabel.Text = GetUnlockRequirements(building);
                reqLabel.HorizontalAlignment = HorizontalAlignment.Center;
                reqLabel.AddThemeFontSizeOverride("font_size", 10);
                reqLabel.AddThemeColorOverride("font_color", Colors.Gray);
                reqLabel.AutowrapMode = TextServer.AutowrapMode.Word;
                reqLabel.CustomMinimumSize = new Vector2(110, 0);
                btnContainer.AddChild(reqLabel);
            }
            else if (currentLevel >= building.MaxLevel)
            {
                var maxLabel = new Label();
                maxLabel.Text = "[color=#00ff00]MAX[/color]";
                maxLabel.HorizontalAlignment = HorizontalAlignment.Center;
                maxLabel.BbcodeEnabled = true;
                btnContainer.AddChild(maxLabel);
            }
            else
            {
                var cost = building.GetCost(currentLevel + 1);
                var costLabel = new Label();
                costLabel.Text = $"{cost.Gold:N0}G {cost.Essence:N0}E";
                costLabel.HorizontalAlignment = HorizontalAlignment.Center;
                costLabel.AddThemeFontSizeOverride("font_size", 12);
                bool affordable = metaManager.TotalGold >= cost.Gold && metaManager.TotalEssence >= cost.Essence;
                costLabel.AddThemeColorOverride("font_color", affordable ? Colors.White : Colors.Red);
                btnContainer.AddChild(costLabel);

                var upgradeBtn = new Button();
                upgradeBtn.Text = "업그레이드";
                upgradeBtn.CustomMinimumSize = new Vector2(100, 35);
                upgradeBtn.Disabled = !canUpgrade;
                upgradeBtn.Pressed += () => SelectBuilding(building);
                btnContainer.AddChild(upgradeBtn);
            }

            container.AddChild(btnContainer);

            // 선택 가능하게
            container.GuiInput += (evt) =>
            {
                if (evt is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left && isUnlocked)
                {
                    SelectBuilding(building);
                }
            };

            // 툴팁
            container.TooltipText = $"{building.DisplayName}\n{building.Description}\n레벨: {currentLevel}/{building.MaxLevel}";

            return container;
        }

        private bool IsBuildingUnlocked(BuildingData building)
        {
            var metaManager = MetaManager.Instance;
            if (metaManager == null) return false;

            // 선행 건물 체크
            foreach (var req in building.Requirements)
            {
                int reqLevel = metaManager.GetBuildingLevel(req.Key);
                if (reqLevel < req.Value) return false;
            }

            // 스테이지 해금 체크
            var runManager = RunManager.Instance;
            if (runManager != null && !string.IsNullOrEmpty(building.UnlockStage))
            {
                // TODO: 스테이지 클리어 체크
            }

            return true;
        }

        private string GetUnlockRequirements(BuildingData building)
        {
            var metaManager = MetaManager.Instance;
            var dataManager = DataManager.Instance;
            var reqs = new List<string>();

            foreach (var req in building.Requirements)
            {
                int currentLevel = metaManager?.GetBuildingLevel(req.Key) ?? 0;
                var reqBuilding = dataManager?.GetBuilding(req.Key);
                reqs.Add($"{reqBuilding?.DisplayName ?? req.Key} Lv.{req.Value} (현재 {currentLevel})");
            }

            if (!string.IsNullOrEmpty(building.UnlockStage))
            {
                var stage = dataManager?.GetStage(building.UnlockStage);
                reqs.Add($"{stage?.DisplayName ?? building.UnlockStage} 클리어");
            }

            return string.Join("\n", reqs);
        }

        private bool CanAfford(BuildingData building, int nextLevel)
        {
            var metaManager = MetaManager.Instance;
            if (metaManager == null) return false;

            var cost = building.GetCost(nextLevel);
            return metaManager.TotalGold >= cost.Gold && metaManager.TotalEssence >= cost.Essence;
        }

        private void SelectBuilding(BuildingData building)
        {
            _selectedBuilding = building;
            UpdateDetailPanel();

            // 선택 효과 (간단히 툴팁으로 대체)
            GameEvents.Instance?.EmitShowToast($"{building.DisplayName} 선택됨");
        }

        private void UpdateDetailPanel()
        {
            if (_selectedBuilding == null)
            {
                _buildingDetailPanel.Visible = false;
                return;
            }

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            int currentLevel = metaManager.GetBuildingLevel(_selectedBuilding.Id);
            bool isMax = currentLevel >= _selectedBuilding.MaxLevel;
            bool canUpgrade = !isMax && CanAfford(_selectedBuilding, currentLevel + 1);

            _buildingDetailPanel.Visible = true;
            _detailName.Text = _selectedBuilding.DisplayName;
            _detailDesc.Text = _selectedBuilding.Description;
            _detailLevel.Text = $"레벨: {currentLevel} / {_selectedBuilding.MaxLevel}";

            // 현재 생산량
            if (currentLevel > 0)
            {
                var production = _selectedBuilding.GetProduction(currentLevel);
                _detailProduction.Text = $"현재 생산: {production.Amount:N1} {production.Resource}/초";
            }
            else
            {
                _detailProduction.Text = "미건설";
            }

            // 특수 효과
            var effects = new List<string>();
            foreach (var effect in _selectedBuilding.SpecialEffects)
            {
                float value = effect.Value * (effect.PerLevel ? currentLevel : 1);
                effects.Add($"{GetEffectName(effect.Type)}: {value:P1}");
            }
            _detailEffects.Text = effects.Count > 0 ? $"효과: {string.Join(", ", effects)}" : "효과: 없음";

            // 업그레이드 비용/효과
            if (isMax)
            {
                _detailCost.Text = "[color=#00ff00]최대 레벨 달성![/color]";
                _detailCost.BbcodeEnabled = true;
                _btnUpgrade.Disabled = true;
                _btnMax.Disabled = true;
            }
            else
            {
                var nextProduction = _selectedBuilding.GetProduction(currentLevel + 1);
                var cost = _selectedBuilding.GetCost(currentLevel + 1);
                string costText = $"{cost.Gold:N0} 골드, {cost.Essence:N0} 정수";

                bool affordable = metaManager.TotalGold >= cost.Gold && metaManager.TotalEssence >= cost.Essence;
                _detailCost.Text = affordable ?
                    $"다음 레벨 비용: {costText}\n다음 생산: {nextProduction.Amount:N1} {nextProduction.Resource}/초" :
                    $"[color=#ff4444]다음 레벨 비용: {costText} (자원 부족)[/color]";
                _detailCost.BbcodeEnabled = true;

                _btnUpgrade.Disabled = !canUpgrade;
                _btnUpgrade.Text = "업그레이드";
                _btnMax.Disabled = !canUpgrade;
                _btnMax.Text = "최대까지";
            }
        }

        private void UpdateProductionRate()
        {
            var metaManager = MetaManager.Instance;
            var dataManager = DataManager.Instance;

            if (metaManager == null || dataManager == null) return;

            var rates = new Dictionary<string, float>();

            foreach (var building in dataManager.GetAllBuildings())
            {
                int level = metaManager.GetBuildingLevel(building.Id);
                if (level > 0)
                {
                    var prod = building.GetProduction(level);
                    if (!rates.ContainsKey(prod.Resource)) rates[prod.Resource] = 0;
                    rates[prod.Resource] += prod.Amount;
                }
            }

            var texts = rates.Select(kv => $"{kv.Key}: +{kv.Value:N1}/초").ToArray();
            _productionRateLabel.Text = texts.Length > 0 ? $"생산량: {string.Join(" | ", texts)}" : "생산량: 없음";
        }

        private void OnUpgradePressed()
        {
            if (_selectedBuilding == null) return;

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            int currentLevel = metaManager.GetBuildingLevel(_selectedBuilding.Id);
            if (currentLevel >= _selectedBuilding.MaxLevel) return;

            if (metaManager.UpgradeBuilding(_selectedBuilding.Id))
            {
                AudioManager.Instance?.PlayUISound("upgrade_success");
                GameEvents.Instance?.EmitShowToast($"{_selectedBuilding.DisplayName} Lv.{currentLevel + 1} 달성!");
                Refresh();
            }
            else
            {
                AudioManager.Instance?.PlayUISound("error");
            }
        }

        private void OnMaxPressed()
        {
            if (_selectedBuilding == null) return;

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            int currentLevel = metaManager.GetBuildingLevel(_selectedBuilding.Id);
            int maxPossible = currentLevel;

            for (int lvl = currentLevel + 1; lvl <= _selectedBuilding.MaxLevel; lvl++)
            {
                var cost = _selectedBuilding.GetCost(lvl);
                if (metaManager.TotalGold >= cost.Gold && metaManager.TotalEssence >= cost.Essence)
                {
                    maxPossible = lvl;
                    metaManager.TotalGold -= cost.Gold;
                    metaManager.TotalEssence -= cost.Essence;
                }
                else break;
            }

            int levelsGained = maxPossible - currentLevel;
            if (levelsGained > 0)
            {
                for (int i = 0; i < levelsGained; i++)
                {
                    metaManager.UpgradeBuilding(_selectedBuilding.Id);
                }
                AudioManager.Instance?.PlayUISound("upgrade_success");
                GameEvents.Instance?.EmitShowToast($"{_selectedBuilding.DisplayName} {levelsGained}레벨 업그레이드!");
                Refresh();
            }
            else
            {
                AudioManager.Instance?.PlayUISound("error");
                GameEvents.Instance?.EmitShowTooltip("자원이 부족합니다.");
            }
        }

        private string GetEffectName(BuildingEffectType type)
        {
            return type switch
            {
                BuildingEffectType.ShopRarityBonus => "상점 희귀도 보너스",
                BuildingEffectType.UnitStarBonus => "유닛 별 보너스",
                BuildingEffectType.AllUnitHPBonus => "전체 유닛 HP",
                BuildingEffectType.AllUnitATKBonus => "전체 유닛 공격력",
                BuildingEffectType.ConsumableEffectBonus => "소비 아이템 효과",
                BuildingEffectType.PotionDropRate => "포션 드랍률",
                BuildingEffectType.EnchantSuccessRate => "강화 성공률",
                BuildingEffectType.ItemStatBonus => "아이템 스탯",
                BuildingEffectType.ExpGainBonus => "경험치 획득",
                BuildingEffectType.SkillLevelBonus => "스킬 레벨",
                BuildingEffectType.RareUnitChance => "희귀 유닛 확률",
                BuildingEffectType.LegendaryUnitChance => "전설 유닛 확률",
                BuildingEffectType.DivineFavor => "신성한 가호",
                BuildingEffectType.MaxFieldSlots => "필드 슬롯",
                BuildingEffectType.MaxBenchSlots => "벤치 슬롯",
                BuildingEffectType.GoldGainBonus => "골드 획득",
                BuildingEffectType.ShopRefreshDiscount => "상점 새로고침 할인",
                BuildingEffectType.SellPriceBonus => "판매가 보너스",
                BuildingEffectType.WinGoldBonus => "승리 골드",
                BuildingEffectType.WinExpBonus => "승리 경험치",
                BuildingEffectType.ArenaTokens => "투기장 토큰",
                BuildingEffectType.HealPowerBonus => "치유력",
                BuildingEffectType.NatureSynergyBonus => "자연 시너지",
                BuildingEffectType.PotionAutoCraft => "포션 자동 제작",
                BuildingEffectType.CritChanceAll => "치명타 확률",
                BuildingEffectType.CritDamageAll => "치명타 피해",
                BuildingEffectType.DodgeChanceAll => "회피 확률",
                BuildingEffectType.StarDustProduction => "별가루 생산",
                BuildingEffectType.OfflineGoldBonus => "오프라인 골드",
                BuildingEffectType.MaxOfflineTime => "최대 오프라인 시간",
                BuildingEffectType.TheftProtection => "도난 방지",
                BuildingEffectType.SummonStatBonus => "소환 스탯",
                BuildingEffectType.MaxSummonsBonus => "최대 소환수",
                BuildingEffectType.SummonDurationBonus => "소환 지속시간",
                BuildingEffectType.PrestigePointGain => "프레스티지 포인트",
                BuildingEffectType.AllProductionBonus => "전체 생산량",
                _ => type.ToString()
            };
        }
    }
}