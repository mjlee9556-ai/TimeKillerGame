using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TimeKiller.Gameplay
{
    /// <summary>
    /// 런타임 유닛 인스턴스 - 데이터(UnitData) + 런타임 상태 + 계산된 스탯
    /// </summary>
    [GlobalClass]
    public partial class UnitInstance : RefCounted
    {
        // === 정적 데이터 참조 ===
        public UnitData Data { get; private set; }
        public string InstanceId { get; private set; }

        // === 런타임 상태 ===
        public int Level { get; set; } = 1;              // 1, 2, 3 (3개 합성시 레벨업)
        public int CurrentHP { get; set; }
        public int MaxHP { get; private set; }
        public int Position { get; set; } = -1;          // 0-9 필드 위치, -1 = 벤치
        public bool IsDead => CurrentHP <= 0;
        public bool IsStunned { get; set; }
        public bool IsSilenced { get; set; }
        public bool IsRooted { get; set; }
        public bool IsStealthed { get; set; }
        public bool IsTaunting { get; set; }
        public float StealthEndTime { get; set; }

        // === 장착 아이템 ===
        public List<ItemInstance> EquippedItems { get; private set; } = new();

        // === 런타임 스탯 수정치 (아이템, 시너지, 버프/디버프) ===
        public Dictionary<string, float> FlatStatModifiers { get; private set; } = new();   // 고정값 추가
        public Dictionary<string, float> PercentStatModifiers { get; private set; } = new(); // 퍼센트 추가
        public Dictionary<string, float> MultiplicativeModifiers { get; private set; } = new(); // 곱연산

        // === 활성 버프/디버프 ===
        public List<ActiveEffect> ActiveEffects { get; private set; } = new();

        // === 전투 통계 ===
        public long TotalDamageDealt { get; set; }
        public long TotalDamageTaken { get; set; }
        public long TotalHealingDone { get; set; }
        public int Kills { get; set; }
        public int TimesAttacked { get; set; }
        public float LastAttackTime { get; set; }

        // === 계산된 최종 스탯 (캐시) ===
        private bool _statsDirty = true;
        private ComputedStats _computedStats;

        public struct ComputedStats
        {
            public int MaxHP;
            public int ATK;
            public int Armor;
            public int MagicResist;
            public float AttackSpeed;
            public int AttackRange;
            public float CritChance;
            public float CritDamage;
            public float DodgeChance;
            public float LifeSteal;
            public float SpellPower;
            public float ManaRegen;
            public float CooldownReduction;
            public float Tenacity; // CC 지속시간 감소
        }

        // === 생성자 ===
        public UnitInstance() { }

        public UnitInstance(UnitData data, string instanceId = null)
        {
            Initialize(data, instanceId ?? Guid.NewGuid().ToString());
        }

        public void Initialize(UnitData data, string instanceId)
        {
            Data = data;
            InstanceId = instanceId;
            Level = 1;
            RecalculateStats();
            CurrentHP = MaxHP;
        }

        /// <summary>
        /// 유닛 복제 (상점 구매시 새 인스턴스 생성)
        /// </summary>
        public UnitInstance Clone(string newInstanceId = null)
        {
            var clone = new UnitInstance(Data, newInstanceId ?? Guid.NewGuid().ToString());
            return clone;
        }

        /// <summary>
        /// 레벨업 (같은 유닛 3개 합성)
        /// </summary>
        public bool TryLevelUp()
        {
            if (Level >= GameConfig.MAX_UNIT_LEVEL) return false;

            Level++;
            _statsDirty = true;
            RecalculateStats();

            // 레벨업시 체력 비율 유지
            float hpRatio = (float)CurrentHP / MaxHP;
            CurrentHP = Mathf.RoundToInt(MaxHP * hpRatio);
            CurrentHP = Math.Max(1, CurrentHP);

            // 레벨업 이펙트 트리거
            GameEvents.Instance?.EmitPlaySFX("unit_levelup");
            GameEvents.Instance?.EmitShowTooltip("unit_levelup", Data.DisplayName, Level);

            return true;
        }

        /// <summary>
        /// 아이템 장착
        /// </summary>
        public bool EquipItem(ItemInstance item)
        {
            if (EquippedItems.Count >= GetMaxItemSlots()) return false;

            // 슬롯 호환성 체크 (무기/방어구/장신구)
            if (!CanEquipItem(item)) return false;

            EquippedItems.Add(item);
            ApplyItemStats(item, true);
            _statsDirty = true;
            return true;
        }

        /// <summary>
        /// 아이템 해제
        /// </summary>
        public ItemInstance UnequipItem(string itemInstanceId)
        {
            var item = EquippedItems.FirstOrDefault(i => i.InstanceId == itemInstanceId);
            if (item == null) return null;

            EquippedItems.Remove(item);
            ApplyItemStats(item, false);
            _statsDirty = true;
            return item;
        }

        private int GetMaxItemSlots()
        {
            // 희귀도별 슬롯 수: Common=1, Uncommon=2, Rare=3, Epic/Legendary=3
            return Data.Rarity switch
            {
                Rarity.Common => 1,
                Rarity.Uncommon => 2,
                _ => 3
            };
        }

        private bool CanEquipItem(ItemInstance item)
        {
            // TODO: 클래스/타입 제한 로직
            return true;
        }

        private void ApplyItemStats(ItemInstance item, bool apply)
        {
            int sign = apply ? 1 : -1;
            foreach (var kvp in item.GetTotalStatModifiers())
            {
                AddFlatModifier(kvp.Key, kvp.Value * sign);
            }
        }

        /// <summary>
        /// 고정값 스탯 수정치 추가
        /// </summary>
        public void AddFlatModifier(string stat, float value)
        {
            if (Mathf.Abs(value) < 0.001f) return;
            FlatStatModifiers[stat] = FlatStatModifiers.GetValueOrDefault(stat, 0) + value;
            _statsDirty = true;
        }

        /// <summary>
        /// 퍼센트 스탯 수정치 추가 (가산)
        /// </summary>
        public void AddPercentModifier(string stat, float percent)
        {
            if (Mathf.Abs(percent) < 0.001f) return;
            PercentStatModifiers[stat] = PercentStatModifiers.GetValueOrDefault(stat, 0) + percent;
            _statsDirty = true;
        }

        /// <summary>
        /// 곱연산 스탯 수정치 추가
        /// </summary>
        public void AddMultiplicativeModifier(string stat, float multiplier)
        {
            if (Mathf.Abs(multiplier - 1f) < 0.001f) return;
            MultiplicativeModifiers[stat] = MultiplicativeModifiers.GetValueOrDefault(stat, 1f) * multiplier;
            _statsDirty = true;
        }

        /// <summary>
        /// 최종 스탯 계산 (더티 플래그 기반 캐싱)
        /// </summary>
        public ComputedStats GetComputedStats()
        {
            if (_statsDirty)
            {
                RecalculateStats();
            }
            return _computedStats;
        }

        private void RecalculateStats()
        {
            var baseStats = Data.GetBaseStatsForLevel(Level);
            var stats = new ComputedStats
            {
                MaxHP = baseStats.HP,
                ATK = baseStats.ATK,
                Armor = baseStats.Armor,
                MagicResist = baseStats.MagicResist,
                AttackSpeed = baseStats.AttackSpeed,
                AttackRange = baseStats.Range,
                CritChance = baseStats.CritChance,
                CritDamage = baseStats.CritDamage,
                DodgeChance = baseStats.DodgeChance,
                LifeSteal = baseStats.LifeSteal,
                SpellPower = baseStats.SpellPower,
                ManaRegen = baseStats.ManaRegen,
                CooldownReduction = baseStats.CooldownReduction,
                Tenacity = baseStats.Tenacity
            };

            // 1. 고정값 적용
            foreach (var kvp in FlatStatModifiers)
            {
                ApplyFlatModifier(ref stats, kvp.Key, kvp.Value);
            }

            // 2. 퍼센트 적용 (가산)
            foreach (var kvp in PercentStatModifiers)
            {
                ApplyPercentModifier(ref stats, kvp.Key, kvp.Value);
            }

            // 3. 곱연산 적용
            foreach (var kvp in MultiplicativeModifiers)
            {
                ApplyMultiplicativeModifier(ref stats, kvp.Key, kvp.Value);
            }

            // 4. 활성 이펙트 적용
            foreach (var effect in ActiveEffects.Where(e => !e.IsExpired))
            {
                ApplyEffect(ref stats, effect);
            }

            // 5. 최소/최대값 클램프
            stats.MaxHP = Math.Max(1, stats.MaxHP);
            stats.ATK = Math.Max(0, stats.ATK);
            stats.Armor = Math.Max(0, stats.Armor);
            stats.MagicResist = Math.Max(0, stats.MagicResist);
            stats.AttackSpeed = Math.Max(0.1f, stats.AttackSpeed);
            stats.CritChance = Math.Clamp(stats.CritChance, 0, 100);
            stats.CritDamage = Math.Max(50, stats.CritDamage); // 최소 50%
            stats.DodgeChance = Math.Clamp(stats.DodgeChance, 0, 75); // 최대 75% 회피
            stats.LifeSteal = Math.Clamp(stats.LifeSteal, 0, 100);
            stats.CooldownReduction = Math.Clamp(stats.CooldownReduction, 0, 0.8f); // 최대 80%
            stats.Tenacity = Math.Clamp(stats.Tenacity, 0, 1f);

            _computedStats = stats;
            _statsDirty = false;

            // MaxHP 변경시 현재 HP 비율 유지
            MaxHP = stats.MaxHP;
        }

        private void ApplyFlatModifier(ref ComputedStats stats, string stat, float value)
        {
            switch (stat.ToLower())
            {
                case "hp": case "maxhp": case "health": stats.MaxHP += Mathf.RoundToInt(value); break;
                case "atk": case "attack": case "damage": stats.ATK += Mathf.RoundToInt(value); break;
                case "armor": case "def": stats.Armor += Mathf.RoundToInt(value); break;
                case "mr": case "magicresist": case "spellarmor": stats.MagicResist += Mathf.RoundToInt(value); break;
                case "atkspeed": case "attackspeed": case "aspd": stats.AttackSpeed += value; break;
                case "range": stats.AttackRange += Mathf.RoundToInt(value); break;
                case "crit": case "critchance": stats.CritChance += value; break;
                case "critdmg": case "critdamage": stats.CritDamage += value; break;
                case "dodge": case "dodgechance": stats.DodgeChance += value; break;
                case "lifesteal": case "omnivamp": stats.LifeSteal += value; break;
                case "spellpower": case "ap": stats.SpellPower += value; break;
                case "manaregen": stats.ManaRegen += value; break;
                case "cdr": case "cooldownreduction": stats.CooldownReduction += value; break;
                case "tenacity": stats.Tenacity += value; break;
            }
        }

        private void ApplyPercentModifier(ref ComputedStats stats, string stat, float percent)
        {
            float mult = 1f + percent / 100f;
            switch (stat.ToLower())
            {
                case "hp": case "maxhp": case "health": stats.MaxHP = Mathf.RoundToInt(stats.MaxHP * mult); break;
                case "atk": case "attack": case "damage": stats.ATK = Mathf.RoundToInt(stats.ATK * mult); break;
                case "armor": case "def": stats.Armor = Mathf.RoundToInt(stats.Armor * mult); break;
                case "mr": case "magicresist": case "spellarmor": stats.MagicResist = Mathf.RoundToInt(stats.MagicResist * mult); break;
                case "atkspeed": case "attackspeed": case "aspd": stats.AttackSpeed *= mult; break;
                case "crit": case "critchance": stats.CritChance *= mult; break;
                case "critdmg": case "critdamage": stats.CritDamage *= mult; break;
                case "dodge": case "dodgechance": stats.DodgeChance *= mult; break;
                case "lifesteal": case "omnivamp": stats.LifeSteal *= mult; break;
                case "spellpower": case "ap": stats.SpellPower *= mult; break;
                case "manaregen": stats.ManaRegen *= mult; break;
            }
        }

        private void ApplyMultiplicativeModifier(ref ComputedStats stats, string stat, float multiplier)
        {
            switch (stat.ToLower())
            {
                case "hp": case "maxhp": case "health": stats.MaxHP = Mathf.RoundToInt(stats.MaxHP * multiplier); break;
                case "atk": case "attack": case "damage": stats.ATK = Mathf.RoundToInt(stats.ATK * multiplier); break;
                case "armor": case "def": stats.Armor = Mathf.RoundToInt(stats.Armor * multiplier); break;
                case "mr": case "magicresist": case "spellarmor": stats.MagicResist = Mathf.RoundToInt(stats.MagicResist * multiplier); break;
                case "atkspeed": case "attackspeed": case "aspd": stats.AttackSpeed *= multiplier; break;
                case "critdmg": case "critdamage": stats.CritDamage *= multiplier; break;
                case "lifesteal": case "omnivamp": stats.LifeSteal *= multiplier; break;
                case "spellpower": case "ap": stats.SpellPower *= multiplier; break;
                case "manaregen": stats.ManaRegen *= multiplier; break;
                case "cdr": case "cooldownreduction": stats.CooldownReduction = 1f - (1f - stats.CooldownReduction) * (1f - multiplier); break;
            }
        }

        private void ApplyEffect(ref ComputedStats stats, ActiveEffect effect)
        {
            foreach (var kvp in effect.StatModifiers)
            {
                ApplyFlatModifier(ref stats, kvp.Key, kvp.Value * effect.StackCount);
            }
        }

        // === 전투 메서드 ===

        /// <summary>
        /// 피해 입기
        /// </summary>
        public DamageResult TakeDamage(DamageInfo damage)
        {
            if (IsDead) return new DamageResult { ActualDamage = 0, Blocked = true };

            var stats = GetComputedStats();
            float actualDamage = damage.Amount;
            bool blocked = false;
            bool dodged = false;
            bool crit = damage.IsCritical;

            // 회피 판정
            if (!damage.IsTrueDamage && !damage.IsPureDamage)
            {
                float dodgeRoll = (float)GD.Randi() / uint.MaxValue * 100f;
                if (dodgeRoll < stats.DodgeChance)
                {
                    dodged = true;
                    actualDamage = 0;
                }
            }

            // 방어력/마법저항 계산
            if (!dodged && !damage.IsTrueDamage)
            {
                if (damage.Type == DamageType.Physical)
                {
                    float reduction = stats.Armor / (stats.Armor + 100f);
                    actualDamage *= (1f - reduction);
                }
                else if (damage.Type == DamageType.Magical)
                {
                    float reduction = stats.MagicResist / (stats.MagicResist + 100f);
                    actualDamage *= (1f - reduction);
                }
            }

            // 실드 처리 (Pure damage는 실드 무시)
            if (!dodged && !damage.IsPureDamage && HasShield())
            {
                // 실드 흡수 로직 필요
            }

            int finalDamage = Mathf.Max(0, Mathf.RoundToInt(actualDamage));
            CurrentHP = Math.Max(0, CurrentHP - finalDamage);

            // 통계 업데이트
            TotalDamageTaken += finalDamage;
            TimesAttacked++;

            // 사망 처리
            if (CurrentHP <= 0)
            {
                Die(damage.Source);
            }

            // 라이프스틸 (공격자 측에서 처리)

            return new DamageResult
            {
                ActualDamage = finalDamage,
                Blocked = blocked,
                Dodged = dodged,
                Critical = crit,
                KillingBlow = CurrentHP <= 0
            };
        }

        /// <summary>
        /// 치유 받기
        /// </summary>
        public int Heal(HealInfo heal)
        {
            if (IsDead && heal.Type != HealType.Revive) return 0;

            var stats = GetComputedStats();
            int healAmount = Mathf.RoundToInt(heal.Amount);
            int oldHP = CurrentHP;
            CurrentHP = Math.Min(MaxHP, CurrentHP + healAmount);
            int actualHeal = CurrentHP - oldHP;

            if (heal.Type == HealType.Revive && IsDead)
            {
                CurrentHP = Math.Max(1, actualHeal);
                actualHeal = CurrentHP;
            }

            TotalHealingDone += actualHeal;
            return actualHeal;
        }

        /// <summary>
        /// 공격 수행 (자동 전투용)
        /// </summary>
        public AttackResult PerformAttack(UnitInstance target)
        {
            if (IsDead || target.IsDead) return null;

            var stats = GetComputedStats();
            var rng = new Random();

            // 공격 딜레이 체크
            float timeSinceLastAttack = Time.GetTicksMsec() / 1000f - LastAttackTime;
            float attackInterval = 1f / stats.AttackSpeed;
            if (timeSinceLastAttack < attackInterval) return null;

            LastAttackTime = Time.GetTicksMsec() / 1000f;

            // 기본 데미지
            float damage = stats.ATK;

            // 치명타 판정
            bool isCrit = false;
            float critRoll = (float)rng.NextDouble() * 100f;
            if (critRoll < stats.CritChance)
            {
                isCrit = true;
                damage *= stats.CritDamage / 100f;
            }

            // 스킬 발동 체크 (클래스별)
            var skillDamage = TryTriggerSkills(target, ref damage, ref isCrit);

            var damageInfo = new DamageInfo
            {
                Amount = damage,
                Type = Data.Class == UnitClass.Mage || Data.Class == UnitClass.Healer ? DamageType.Magical : DamageType.Physical,
                IsCritical = isCrit,
                Source = this,
                AbilityId = skillDamage.abilityId
            };

            var result = target.TakeDamage(damageInfo);

            // 라이프스틸
            if (stats.LifeSteal > 0 && result.ActualDamage > 0)
            {
                int lifestealAmount = Mathf.RoundToInt(result.ActualDamage * stats.LifeSteal / 100f);
                Heal(new HealInfo { Amount = lifestealAmount, Type = HealType.Direct, Source = this });
            }

            // 통계
            TotalDamageDealt += result.ActualDamage;
            if (result.KillingBlow) Kills++;

            // 이벤트 발송
            GameEvents.Instance?.EmitDamageDealt(this, target, damageInfo);

            return new AttackResult
            {
                Attacker = this,
                Target = target,
                Damage = result.ActualDamage,
                IsCritical = isCrit,
                IsKillingBlow = result.KillingBlow,
                SkillTriggered = skillDamage.abilityId
            };
        }

        private (string abilityId, float bonusDamage) TryTriggerSkills(UnitInstance target, ref float damage, ref bool isCrit)
        {
            // 클래스별/유닛별 스킬 트리거 로직
            // TODO: 실제 스킬 시스템 구현시 확장
            return (null, 0);
        }

        /// <summary>
        /// 사망 처리
        /// </summary>
        public void Die(UnitInstance killer = null)
        {
            CurrentHP = 0;
            GameEvents.Instance?.EmitUnitDied(this);

            // 사망 시 효과 처리 (소환사 미니언 소환 등)
            if (Data.Class == UnitClass.Summoner)
            {
                // OnDeath 스킬 트리거
            }
        }

        /// <summary>
        /// 실드 보유 여부
        /// </summary>
        public bool HasShield()
        {
            return ActiveEffects.Any(e => e.Type == EffectType.Shield && e.RemainingValue > 0 && !e.IsExpired);
        }

        /// <summary>
        /// 버프/디버프 추가
        /// </summary>
        public void AddEffect(ActiveEffect effect)
        {
            // 동일 효과 중첩 처리
            var existing = ActiveEffects.FirstOrDefault(e => e.EffectId == effect.EffectId && e.SourceId == effect.SourceId);
            if (existing != null)
            {
                existing.Refresh(effect.Duration);
                existing.StackCount = Math.Min(existing.StackCount + effect.StackCount, effect.MaxStacks);
            }
            else
            {
                ActiveEffects.Add(effect);
            }
            _statsDirty = true;
        }

        /// <summary>
        /// 버프/디버프 제거
        /// </summary>
        public void RemoveEffect(string effectId, string sourceId = null)
        {
            ActiveEffects.RemoveAll(e => e.EffectId == effectId && (sourceId == null || e.SourceId == sourceId));
            _statsDirty = true;
        }

        /// <summary>
        /// 프레임 업데이트 (버프 지속시간 감소 등)
        /// </summary>
        public void Tick(float deltaTime)
        {
            bool anyExpired = false;
            foreach (var effect in ActiveEffects)
            {
                effect.RemainingTime -= deltaTime;
                if (effect.IsExpired)
                    anyExpired = true;
            }

            if (anyExpired)
            {
                ActiveEffects.RemoveAll(e => e.IsExpired);
                _statsDirty = true;
            }

            // 은신 종료 체크
            if (IsStealthed && Time.GetTicksMsec() / 1000f > StealthEndTime)
            {
                IsStealthed = false;
            }
        }

        /// <summary>
        /// 세이브용 데이터 변환
        /// </summary>
        public UnitSaveData ToSaveData()
        {
            return new UnitSaveData
            {
                UnitId = Data.Id,
                InstanceId = InstanceId,
                Level = Level,
                CurrentHP = CurrentHP,
                Position = Position,
                EquippedItems = EquippedItems.Select(i => i.ToSaveData()).ToList(),
                RuntimeStats = new Dictionary<string, float>(FlatStatModifiers),
                ActiveAbilities = ActiveEffects.Where(e => !e.IsExpired).Select(e => e.EffectId).ToList()
            };
        }

        /// <summary>
        /// 세이브 데이터에서 복원
        /// </summary>
        public static UnitInstance FromSaveData(UnitSaveData saveData, UnitData data)
        {
            var instance = new UnitInstance(data, saveData.InstanceId);
            instance.Level = saveData.Level;
            instance.CurrentHP = saveData.CurrentHP;
            instance.Position = saveData.Position;

            // 아이템 복원
            foreach (var itemSave in saveData.EquippedItems)
            {
                var itemData = DataManager.Instance.GetItem(itemSave.ItemId);
                if (itemData != null)
                {
                    var item = ItemInstance.FromSaveData(itemSave, itemData);
                    instance.EquippedItems.Add(item);
                    instance.ApplyItemStats(item, true);
                }
            }

            // 런타임 스탯 복원
            foreach (var kvp in saveData.RuntimeStats)
            {
                instance.FlatStatModifiers[kvp.Key] = kvp.Value;
            }

            instance._statsDirty = true;
            instance.RecalculateStats();

            return instance;
        }
    }

    // === 보조 구조체 ===

    public struct BaseStats
    {
        public int HP;
        public int ATK;
        public int Armor;
        public int MagicResist;
        public float AttackSpeed;
        public int Range;
        public float CritChance;
        public float CritDamage;
        public float DodgeChance;
        public float LifeSteal;
        public float SpellPower;
        public float ManaRegen;
        public float CooldownReduction;
        public float Tenacity;
    }

    public struct DamageResult
    {
        public int ActualDamage;
        public bool Blocked;
        public bool Dodged;
        public bool Critical;
        public bool KillingBlow;
    }

    public struct AttackResult
    {
        public UnitInstance Attacker;
        public UnitInstance Target;
        public int Damage;
        public bool IsCritical;
        public bool IsKillingBlow;
        public string SkillTriggered;
    }

    public class ActiveEffect
    {
        public string EffectId { get; set; }
        public string SourceId { get; set; }
        public EffectType Type { get; set; }
        public float Duration { get; set; }
        public float RemainingTime { get; set; }
        public int StackCount { get; set; } = 1;
        public int MaxStacks { get; set; } = 1;
        public Dictionary<string, float> StatModifiers { get; set; } = new();
        public Action<UnitInstance> OnTick { get; set; }
        public Action<UnitInstance> OnExpire { get; set; }

        public bool IsExpired => RemainingTime <= 0;

        public void Refresh(float newDuration)
        {
            Duration = newDuration;
            RemainingTime = newDuration;
        }
    }

    public enum EffectType
    {
        Buff,
        Debuff,
        Shield,
        HoT,        // Heal over Time
        DoT,        // Damage over Time
        Stun,
        Silence,
        Root,
        Stealth,
        Taunt,
        Disarm
    }
}