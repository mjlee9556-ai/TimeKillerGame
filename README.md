# TimeKillerGame

> **하이브리드 캐주얼 로그라이트** — 오토배틀러 + 아이들 + 덱빌더  
> 타겟: Google Play, Apple App Store, Steam, GOG  
> 엔진: **Godot 4.3+ (C# / .NET 8)**

---

## 🎮 게임 개요

| 항목 | 내용 |
|------|------|
| **장르** | 하이브리드 캐주얼 로그라이트 (Auto-battler + Idle + Deckbuilder) |
| **플랫폼** | Android, iOS, Windows (Steam), Windows (GOG) |
| **엔진** | Godot 4.3+ / C# / .NET 8 |
| **설계 원칙** | 데이터 주도(JSON), 이벤트 기반, 오브젝트 풀링, 클라우드 세이브, 비 P2W |

---

## 🏗️ 아키텍처

```
[GameEvents] ← 전역 이벤트 버스
     ├─ DataManager      → JSON 로드/캐싱/검증
     ├─ SaveManager      → 세이브/로드 + ICloudProvider(Steam/GPGS/GameCenter)
     ├─ SceneManager     → 비동기 씬 전환/오버레이
     ├─ InputManager     → 터치/마우스/게임패드/키보드 통합
     ├─ AudioManager     → BGM/SFX 풀링
     ├─ PoolManager      → 오브젝트 풀링
     ├─ StoreManager     → 코스메틱 전용 수익화 (스킨/이모트/프레임/배경/시즌패스)
     ├─ NetworkManager   → 원격 설정/분석/HTTP(재시도)
     ├─ RunManager       → 런/상점/웨이브/보상 (Gameplay 핵심)
     │    ├─ CombatSystem   → 오토배틀 로직
     │    ├─ SynergySystem  → 시너지 계산
     │    └─ Unit/ItemInstance
     ├─ MetaManager      → 마스터리/프레스티지/시즌패스/건물/업적
     ├─ IdleManager      → 오프라인 진행
     └─ UI Systems       → 9개 씬 + 14개 컴포넌트
```

---

## 📁 프로젝트 구조

```
TimeKillerGame/
├── assets/
│   ├── data/              # 게임 데이터 (JSON)
│   │   ├── units.json           # 16 유닛
│   │   ├── items.json           # 29 아이템
│   │   ├── synergies.json       # 25 시너지
│   │   ├── skills.json          # 29 스킬
│   │   ├── stages.json          # 10 스테이지 (4 챕터)
│   │   ├── buildings.json       # 16 건물
│   │   ├── masteries.json       # 5 마스터리 트리
│   │   ├── season_pass.json     # 2 시즌
│   │   ├── enemies.json         # 14 적 (확장 필요)
│   │   ├── shop_pools.json      # 4 상점 풀 (ID 매핑 필요)
│   │   └── reward_tables.json   # 19 보상 테이블
│   ├── shaders/
│   └── fonts/
├── src/
│   ├── Core/              # GameEvents, GameConfig, SceneManager, InputManager, AudioManager, PoolManager, StoreManager
│   ├── Data/              # DataManager, SaveManager
│   ├── Gameplay/          # CombatSystem, SynergySystem, RunManager, UnitInstance, ItemInstance
│   ├── Meta/              # MetaManager, IdleManager
│   ├── Net/               # NetworkManager
│   └── UI/
│       ├── Scenes/        # 9개 메인 씬
│       └── Components/    # 14개 재사용 컴포넌트
├── project.godot
├── TimeKiller.csproj
└── README.md
```

---

## ✅ 완료된 작업

- [x] 핵심 시스템 13개 싱글톤 구현 (GameEvents, GameConfig, SceneManager, InputManager, AudioManager, PoolManager, StoreManager, DataManager, SaveManager, NetworkManager, RunManager, MetaManager, IdleManager)
- [x] Gameplay 시스템 (CombatSystem, SynergySystem, UnitInstance, ItemInstance)
- [x] Meta 시스템 (마스터리, 프레스티지, 시즌패스, 건물, 업적, 오프라인 진행)
- [x] UI 전체 (9개 씬, 14개 컴포넌트) — MainMenu, CombatScene, ShopScene, MetaProgression, Collection, Settings, RunEnd, Loading, RunPreparation
- [x] 데이터 파일 11종 생성 (units, items, synergies, skills, stages, buildings, masteries, seasons, enemies, shop_pools, rewards)
- [x] **DataManager 스키마 매핑 수정 완료** — 실제 JSON 구조에 맞게 JToken 파싱으로 재작성
  - `SkillData`: `damageType` 기반 `SkillType` 매핑, `targetType` 확장(Backline, Corpse, PassiveAura)
  - `StageData`: 호환 프로퍼티 추가 (`StageIndex`, `RewardTableId`, `ShopPoolId`, `Modifiers`)
  - `SkillData`: 호환 프로퍼티 추가 (`MaxLevel`, `LevelsByRequiredLevel`)

---

## 🟢 완료된 작업 (2026-12-12)

- [x] **enemies.json 확장** — 83개 적 데이터 (스테이지 참조 69개 + 레거시 14개). 스테이지 enemyPool/bossPool 참조 누락 0건 검증 완료
- [x] **shop_pools.json 유닛 ID 매핑** — 실제 유닛 ID (`unit_peasant`, `unit_footman`, `unit_knight`, `unit_dragon` 등 16개)로 교체, 참조 누락 0건
- [x] **enemy Orc_01 공백 제거** — `enemy_orc_01`로 수정
- [x] **DataManager 적 로딩 확장** — stages.json 내장 `enemies` 배열도 로드 + `EnemyData.FromJToken`이 평탄/중첩 스키마 모두 파싱
- [x] **전체 ID 무결성 검증** — stages dropTable→items, units→synergies/skills, reward_stage_01~10 존재 확인, 중복 ID 0건

---

## 🟡 환경 구성 후 진행할 작업

### 빌드/테스트 환경
- [ ] **.NET 8 SDK** 설치: https://dotnet.microsoft.com/download/dotnet/8.0
- [ ] **Godot 4.3+ (.NET 버전)** 설치: https://godotengine.org/download
- [ ] 프로젝트 폴더에서 `dotnet build` 실행
- [ ] Godot 에디터에서 프로젝트 열기 → F5 실행 검증

### 플랫폼별 구현 (나중)
- [ ] SaveManager: `SteamCloudProvider`, `GooglePlayCloudProvider`, `GameCenterCloudProvider` 실제 구현
- [ ] StoreManager: Google Play Billing, Apple StoreKit, Steamworks IAP 연동
- [ ] NetworkManager: 실제 백엔드 엔드포인트 연결 (api.timekiller.example.com → 실제 도메인)

### 에셋 제작
- [ ] 유닛/적/아이템/스킬 아이콘 (PNG, 128x128 권장)
- [ ] 스테이지별 배경 아트 (1080x1920)
- [ ] UI 아틀라스, 폰트 (NotoSansKR-Regular.otf)
- [ ] 사운드 이펙트, BGM (OGG)
- [ ] 셰이더 (아웃라인, 글로우 등)

### 콘텐츠 확장
- [ ] 추가 유닛 (현재 16개 → 50개 목표)
- [ ] 추가 시너지/스킬/스테이지
- [ ] 밸런스 테스트 및 조정
- [ ] 튜토리얼 시스템

---

## 🚀 빠른 시작 (환경 구성 후)

```bash
# 1. 저장소 클론
git clone https://github.com/mjlee9556-ai/TimeKillerGame.git
cd TimeKillerGame

# 2. .NET 빌드
dotnet build

# 3. Godot 에디터에서 열기
godot --path .  # 또는 Godot 실행 후 project.godot 선택

# 4. 실행 (F5)
```

---

## 📋 Claude Desktop 앱에서 이어서 작업하기

이 저장소를 클론한 후 **Claude Desktop 앱**에서 아래 프롬프트로 바로 이어서 작업 가능:

> **프롬프트 예시:**
> ```
> D:\Product\_Something\TimeKillerGame 프로젝트를 열어서 README.md의 "환경 구성 후 진행할 작업" 섹션부터 진행해줘.
> - .NET 8 SDK + Godot 4.3 (.NET 버전) 설치 안내부터 시작
> - dotnet build 빌드 검증
> - Godot 에디터에서 프로젝트 열고 F5 실행 확인
> ```

또는 단계별로:
```
1단계: .NET 8 SDK 설치 확인 (dotnet --version)
2단계: Godot 4.3+ (.NET 버전) 설치
3단계: dotnet build 빌드 성공 확인
4단계: Godot 에디터에서 열기 → F5 실행 → 콘솔 에러 확인
```

---

## 🔗 링크

- **GitHub**: https://github.com/mjlee9556-ai/TimeKillerGame
- **Godot 문서**: https://docs.godotengine.org/en/4.3/
- **GodotSharp (C#)**: https://github.com/godotengine/godotsharp

---

## 📝 라이선스

MIT License — 자유롭게 사용/수정/배포 가능

---

> **마지막 업데이트**: 2026-12-12  
> **작성자**: mjlee9556-ai  
> **다음 마일스톤**: 데이터 정합성 완료 → 빌드 성공 → 첫 플레이테스트