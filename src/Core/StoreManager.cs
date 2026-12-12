using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TimeKiller.Core
{
    /// <summary>
    /// 스토어/IAP 매니저 - 크로스 플랫폼 인앱 구매 처리 (비 P2W)
    /// 지원: Google Play Billing, Apple App Store, Steam Microtransactions, GOG
    /// 상품: 시즌 패스 프리미엄, 코스메틱만 (파워 영향 없음)
    /// </summary>
    [GlobalClass]
    public partial class StoreManager : Node
    {
        private static StoreManager _instance;
        public static StoreManager Instance => _instance;

        // === 상품 카탈로그 ===
        private Dictionary<string, StoreProduct> _products = new();
        private Dictionary<string, StoreProduct> _ownedProducts = new();

        // === 상태 ===
        public bool IsInitialized { get; private set; } = false;
        public bool IsStoreAvailable { get; private set; } = false;
        public StorePlatform CurrentPlatform { get; private set; } = StorePlatform.Unknown;

        // === 이벤트 ===
        public event Action<StoreProduct> OnProductPurchased;
        public event Action<string> OnPurchaseFailed; // productId, error
        public event Action OnStoreInitialized;
        public event Action OnOwnedProductsRefreshed;
        public event Action<string> OnConsumableConsumed;

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
            InitializeStore();
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        private async void InitializeStore()
        {
            GD.Print("[StoreManager] Initializing store...");

            // 플랫폼 감지
            DetectPlatform();

            // 상품 카탈로그 로드
            LoadProductCatalog();

            // 플랫폼별 스토어 초기화
            try
            {
                await InitializePlatformStore();
                IsStoreAvailable = true;
                IsInitialized = true;
                OnStoreInitialized?.Invoke();
                GD.Print("[StoreManager] Store initialized successfully");
            }
            catch (Exception e)
            {
                GD.PrintErr($"[StoreManager] Store initialization failed: {e.Message}");
                IsStoreAvailable = false;
                IsInitialized = true; // 오프라인 모드로 진행
            }

            // 보유 상품 동기화
            await RefreshOwnedProducts();
        }

        private void DetectPlatform()
        {
            string platform = OS.GetName();
            string store = OS.GetStore();

            if (OS.HasFeature("Steam") || platform == "Windows" || platform == "Linux" || platform == "macOS")
            {
                CurrentPlatform = StorePlatform.Steam;
            }
            else if (platform == "Android" && store == "GooglePlay")
            {
                CurrentPlatform = StorePlatform.GooglePlay;
            }
            else if (platform == "Android" && store == "Amazon")
            {
                CurrentPlatform = StorePlatform.Amazon;
            }
            else if (platform == "iOS")
            {
                CurrentPlatform = StorePlatform.AppleAppStore;
            }
            else if (platform == "HTML5")
            {
                CurrentPlatform = StorePlatform.Web;
            }
            else
            {
                CurrentPlatform = StorePlatform.Unknown;
            }

            GD.Print($"[StoreManager] Platform: {CurrentPlatform}, Store: {store}");
        }

        private async Task InitializePlatformStore()
        {
            switch (CurrentPlatform)
            {
                case StorePlatform.Steam:
                    await InitializeSteamStore();
                    break;
                case StorePlatform.GooglePlay:
                    await InitializeGooglePlayStore();
                    break;
                case StorePlatform.AppleAppStore:
                    await InitializeAppleStore();
                    break;
                case StorePlatform.Amazon:
                    await InitializeAmazonStore();
                    break;
                case StorePlatform.GOG:
                    await InitializeGOGStore();
                    break;
                default:
                    GD.Print("[StoreManager] No platform store available, running in offline mode");
                    break;
            }
        }

        private Task InitializeSteamStore()
        {
            // GodotSteam 또는 Steamworks.NET 연동
            // Steam Microtransactions API 사용
            GD.Print("[StoreManager] Steam store initialization placeholder");
            // 실제 구현:
            // Steamworks.SteamAPI.Init();
            // Steamworks.SteamInventory.StartUpdate();
            return Task.CompletedTask;
        }

        private Task InitializeGooglePlayStore()
        {
            // Google Play Billing Library 연동
            // Godot Android Plugin 또는 GodotBilling 플러그인 사용
            GD.Print("[StoreManager] Google Play store initialization placeholder");
            // 실제 구현:
            // var billingClient = BillingClient.NewBuilder(context).SetListener(this).Build();
            // billingClient.StartConnection(...);
            return Task.CompletedTask;
        }

        private Task InitializeAppleStore()
        {
            // StoreKit 2 연동 (iOS 15+) 또는 SKProductsRequest (구버전)
            GD.Print("[StoreManager] Apple App Store initialization placeholder");
            // 실제 구현:
            // SKProductsRequest request = new SKProductsRequest(productIdentifiers);
            // request.Delegate = this;
            // request.Start();
            return Task.CompletedTask;
        }

        private Task InitializeAmazonStore()
        {
            // Amazon In-App Purchasing API
            GD.Print("[StoreManager] Amazon store initialization placeholder");
            return Task.CompletedTask;
        }

        private Task InitializeGOGStore()
        {
            // GOG Galaxy SDK IAP
            GD.Print("[StoreManager] GOG store initialization placeholder");
            return Task.CompletedTask;
        }

        private void LoadProductCatalog()
        {
            // 상품 정의 (비 P2W: 시즌 패스 프리미엄, 코스메틱만)
            _products.Clear();

            // === 시즌 패스 프리미엄 ===
            _products["season_pass_premium"] = new StoreProduct
            {
                Id = "season_pass_premium",
                Type = ProductType.NonConsumable,
                Name = "프리미엄 시즌 패스",
                Description = "현재 시즌의 모든 프리미엄 보상 해금 (코스메틱, 이모트, 프레임 등)",
                PriceUSD = 9.99m,
                PriceKRW = 12000,
                Currency = "USD",
                IconPath = "res://assets/art/store/season_pass_premium.png",
                Tags = new[] { "season_pass", "premium" },
                PlatformProductIds = new Dictionary<StorePlatform, string>
                {
                    { StorePlatform.GooglePlay, "season_pass_premium" },
                    { StorePlatform.AppleAppStore, "season_pass_premium" },
                    { StorePlatform.Steam, "season_pass_premium" },
                    { StorePlatform.GOG, "season_pass_premium" }
                }
            };

            // === 코스메틱: 유닛 스킨 ===
            _products["skin_warrior_golden"] = new StoreProduct
            {
                Id = "skin_warrior_golden",
                Type = ProductType.NonConsumable,
                Name = "황금 기사 스킨",
                Description = "전사 클래스 유닛 황금 스킨 (시각적 변경만)",
                PriceUSD = 4.99m,
                PriceKRW = 5900,
                Currency = "USD",
                IconPath = "res://assets/art/store/skin_warrior_golden.png",
                Tags = new[] { "skin", "warrior", "cosmetic" },
                Metadata = new Dictionary<string, object> { { "unit_class", "Warrior" }, { "skin_id", "golden" } },
                PlatformProductIds = new Dictionary<StorePlatform, string>
                {
                    { StorePlatform.GooglePlay, "skin_warrior_golden" },
                    { StorePlatform.AppleAppStore, "skin_warrior_golden" },
                    { StorePlatform.Steam, "skin_warrior_golden" },
                    { StorePlatform.GOG, "skin_warrior_golden" }
                }
            };

            _products["skin_mage_arcane"] = new StoreProduct
            {
                Id = "skin_mage_arcane",
                Type = ProductType.NonConsumable,
                Name = "비전 마법사 스킨",
                Description = "마법사 클래스 유닛 비전 스킨 (시각적 변경만)",
                PriceUSD = 4.99m,
                PriceKRW = 5900,
                Currency = "USD",
                IconPath = "res://assets/art/store/skin_mage_arcane.png",
                Tags = new[] { "skin", "mage", "cosmetic" },
                Metadata = new Dictionary<string, object> { { "unit_class", "Mage" }, { "skin_id", "arcane" } },
                PlatformProductIds = new Dictionary<StorePlatform, string>
                {
                    { StorePlatform.GooglePlay, "skin_mage_arcane" },
                    { StorePlatform.AppleAppStore, "skin_mage_arcane" },
                    { StorePlatform.Steam, "skin_mage_arcane" },
                    { StorePlatform.GOG, "skin_mage_arcane" }
                }
            };

            _products["skin_archer_shadow"] = new StoreProduct
            {
                Id = "skin_archer_shadow",
                Type = ProductType.NonConsumable,
                Name = "그림자 궁수 스킨",
                Description = "궁수 클래스 유닛 그림자 스킨 (시각적 변경만)",
                PriceUSD = 4.99m,
                PriceKRW = 5900,
                Currency = "USD",
                IconPath = "res://assets/art/store/skin_archer_shadow.png",
                Tags = new[] { "skin", "archer", "cosmetic" },
                Metadata = new Dictionary<string, object> { { "unit_class", "Archer" }, { "skin_id", "shadow" } },
                PlatformProductIds = new Dictionary<StorePlatform, string>
                {
                    { StorePlatform.GooglePlay, "skin_archer_shadow" },
                    { StorePlatform.AppleAppStore, "skin_archer_shadow" },
                    { StorePlatform.Steam, "skin_archer_shadow" },
                    { StorePlatform.GOG, "skin_archer_shadow" }
                }
            };

            // === 코스메틱: 이모트 ===
            _products["emote_victory_dance"] = new StoreProduct
            {
                Id = "emote_victory_dance",
                Type = ProductType.NonConsumable,
                Name = "승리의 춤 이모트",
                Description = "전투 승리 시 재생되는 특별한 춤 이모트",
                PriceUSD = 1.99m,
                PriceKRW = 2500,
                Currency = "USD",
                IconPath = "res://assets/art/store/emote_victory_dance.png",
                Tags = new[] { "emote", "cosmetic" },
                Metadata = new Dictionary<string, object> { { "emote_id", "victory_dance" } },
                PlatformProductIds = new Dictionary<StorePlatform, string>
                {
                    { StorePlatform.GooglePlay, "emote_victory_dance" },
                    { StorePlatform.AppleAppStore, "emote_victory_dance" },
                    { StorePlatform.Steam, "emote_victory_dance" },
                    { StorePlatform.GOG, "emote_victory_dance" }
                }
            };

            _products["emote_thumbs_up"] = new StoreProduct
            {
                Id = "emote_thumbs_up",
                Type = ProductType.NonConsumable,
                Name = "엄지 척 이모트",
                Description = "대기 화면에서 사용 가능한 엄지 척 이모트",
                PriceUSD = 0.99m,
                PriceKRW = 1200,
                Currency = "USD",
                IconPath = "res://assets/art/store/emote_thumbs_up.png",
                Tags = new[] { "emote", "cosmetic" },
                Metadata = new Dictionary<string, object> { { "emote_id", "thumbs_up" } },
                PlatformProductIds = new Dictionary<StorePlatform, string>
                {
                    { StorePlatform.GooglePlay, "emote_thumbs_up" },
                    { StorePlatform.AppleAppStore, "emote_thumbs_up" },
                    { StorePlatform.Steam, "emote_thumbs_up" },
                    { StorePlatform.GOG, "emote_thumbs_up" }
                }
            };

            // === 코스메틱: 프로필 프레임 ===
            _products["frame_legendary"] = new StoreProduct
            {
                Id = "frame_legendary",
                Type = ProductType.NonConsumable,
                Name = "전설 프레임",
                Description = "프로필과 유닛 초상화를 감싸는 전설 등급 프레임",
                PriceUSD = 2.99m,
                PriceKRW = 3500,
                Currency = "USD",
                IconPath = "res://assets/art/store/frame_legendary.png",
                Tags = new[] { "frame", "cosmetic" },
                Metadata = new Dictionary<string, object> { { "frame_id", "legendary" } },
                PlatformProductIds = new Dictionary<StorePlatform, string>
                {
                    { StorePlatform.GooglePlay, "frame_legendary" },
                    { StorePlatform.AppleAppStore, "frame_legendary" },
                    { StorePlatform.Steam, "frame_legendary" },
                    { StorePlatform.GOG, "frame_legendary" }
                }
            };

            _products["frame_prestige_10"] = new StoreProduct
            {
                Id = "frame_prestige_10",
                Type = ProductType.NonConsumable,
                Name = "프레스티지 10 프레임",
                Description = "프레스티지 10회 달성자 전용 프레임 (구매 후에도 프레스티지 10 필요)",
                PriceUSD = 0m, // 무료 (조건부 해금)
                PriceKRW = 0,
                Currency = "USD",
                IconPath = "res://assets/art/store/frame_prestige_10.png",
                Tags = new[] { "frame", "cosmetic", "prestige" },
                Metadata = new Dictionary<string, object> { { "frame_id", "prestige_10" }, { "requires_prestige", 10 } },
                PlatformProductIds = new Dictionary<StorePlatform, string>
                {
                    { StorePlatform.GooglePlay, "frame_prestige_10" },
                    { StorePlatform.AppleAppStore, "frame_prestige_10" },
                    { StorePlatform.Steam, "frame_prestige_10" },
                    { StorePlatform.GOG, "frame_prestige_10" }
                }
            };

            // === 코스메틱: 전투 배경 ===
            _products["bg_celestial"] = new StoreProduct
            {
                Id = "bg_celestial",
                Type = ProductType.NonConsumable,
                Name = "천상의 전장 배경",
                Description = "전투 화면 배경: 별이 빛나는 밤하늘 테마",
                PriceUSD = 3.99m,
                PriceKRW = 4500,
                Currency = "USD",
                IconPath = "res://assets/art/store/bg_celestial.png",
                Tags = new[] { "background", "cosmetic" },
                Metadata = new Dictionary<string, object> { { "background_id", "celestial" } },
                PlatformProductIds = new Dictionary<StorePlatform, string>
                {
                    { StorePlatform.GooglePlay, "bg_celestial" },
                    { StorePlatform.AppleAppStore, "bg_celestial" },
                    { StorePlatform.Steam, "bg_celestial" },
                    { StorePlatform.GOG, "bg_celestial" }
                }
            };

            GD.Print($"[StoreManager] Loaded {_products.Count} products");
        }

        /// <summary>
        /// 상품 구매 요청
        /// </summary>
        public async void PurchaseProduct(string productId)
        {
            if (!_products.ContainsKey(productId))
            {
                OnPurchaseFailed?.Invoke($"Product not found: {productId}");
                return;
            }

            if (!IsStoreAvailable)
            {
                OnPurchaseFailed?.Invoke("Store not available");
                return;
            }

            var product = _products[productId];

            // 이미 보유 중인 경우
            if (_ownedProducts.ContainsKey(productId))
            {
                OnPurchaseFailed?.Invoke("Already owned");
                return;
            }

            // 프레스티지 프레임 같은 조건부 상품 체크
            if (product.Metadata.ContainsKey("requires_prestige"))
            {
                int requiredPrestige = (int)product.Metadata["requires_prestige"];
                if (MetaManager.Instance?.PrestigeLevel < requiredPrestige)
                {
                    OnPurchaseFailed?.Invoke($"Requires Prestige {requiredPrestige}");
                    return;
                }
            }

            GD.Print($"[StoreManager] Purchasing: {productId}");

            try
            {
                bool success = await ProcessPurchase(product);
                if (success)
                {
                    GrantProduct(product);
                    OnProductPurchased?.Invoke(product);
                    GameEvents.Instance?.EmitPlaySFX("purchase_success");
                }
                else
                {
                    OnPurchaseFailed?.Invoke("Purchase cancelled or failed");
                }
            }
            catch (Exception e)
            {
                GD.PrintErr($"[StoreManager] Purchase error: {e.Message}");
                OnPurchaseFailed?.Invoke(e.Message);
            }
        }

        private async Task<bool> ProcessPurchase(StoreProduct product)
        {
            switch (CurrentPlatform)
            {
                case StorePlatform.Steam:
                    return await PurchaseSteam(product);
                case StorePlatform.GooglePlay:
                    return await PurchaseGooglePlay(product);
                case StorePlatform.AppleAppStore:
                    return await PurchaseApple(product);
                case StorePlatform.Amazon:
                    return await PurchaseAmazon(product);
                case StorePlatform.GOG:
                    return await PurchaseGOG(product);
                default:
                    // 개발/테스트 모드: 즉시 성공 처리
                    GD.Print("[StoreManager] Development mode: Simulating successful purchase");
                    await Task.Delay(500); // 네트워크 시뮬레이션
                    return true;
            }
        }

        private Task<bool> PurchaseSteam(StoreProduct product)
        {
            // Steam Microtransactions 구현
            // Steamworks.SteamInventory.StartPurchase(product.PlatformProductIds[StorePlatform.Steam]);
            // 콜백으로 결과 수신
            GD.Print($"[StoreManager] Steam purchase: {product.Id}");
            return Task.FromResult(true);
        }

        private Task<bool> PurchaseGooglePlay(StoreProduct product)
        {
            // Google Play Billing 구현
            // billingClient.launchBillingFlow(activity, BillingFlowParams.newBuilder()
            //     .setProductDetailsParamsList(...).build());
            GD.Print($"[StoreManager] Google Play purchase: {product.Id}");
            return Task.FromResult(true);
        }

        private Task<bool> PurchaseApple(StoreProduct product)
        {
            // StoreKit 2 구현
            // let product = try await Product.products(for: [productId]).first()
            // let result = try await product.purchase()
            GD.Print($"[StoreManager] Apple purchase: {product.Id}");
            return Task.FromResult(true);
        }

        private Task<bool> PurchaseAmazon(StoreProduct product)
        {
            GD.Print($"[StoreManager] Amazon purchase: {product.Id}");
            return Task.FromResult(true);
        }

        private Task<bool> PurchaseGOG(StoreProduct product)
        {
            GD.Print($"[StoreManager] GOG purchase: {product.Id}");
            return Task.FromResult(true);
        }

        private void GrantProduct(StoreProduct product)
        {
            _ownedProducts[product.Id] = product;

            // 상품 타입별 처리
            switch (product.Id)
            {
                case "season_pass_premium":
                    MetaManager.Instance.HasPremiumPass = true;
                    GameEvents.Instance?.EmitShowTooltip("premium_pass_unlocked");
                    break;

                case var id when id.StartsWith("skin_"):
                    // 스킨 해금
                    if (product.Metadata.TryGetValue("unit_class", out var clsObj) &&
                        product.Metadata.TryGetValue("skin_id", out var skinObj))
                    {
                        string unitClass = clsObj.ToString();
                        string skinId = skinObj.ToString();
                        UnlockSkinForClass(unitClass, skinId);
                    }
                    break;

                case var id when id.StartsWith("emote_"):
                    if (product.Metadata.TryGetValue("emote_id", out var emoteObj))
                    {
                        UnlockEmote(emoteObj.ToString());
                    }
                    break;

                case var id when id.StartsWith("frame_"):
                    if (product.Metadata.TryGetValue("frame_id", out var frameObj))
                    {
                        UnlockFrame(frameObj.ToString());
                    }
                    break;

                case var id when id.StartsWith("bg_"):
                    if (product.Metadata.TryGetValue("background_id", out var bgObj))
                    {
                        UnlockBackground(bgObj.ToString());
                    }
                    break;
            }

            OnOwnedProductsRefreshed?.Invoke();
            SaveOwnedProducts();
        }

        private void UnlockSkinForClass(string unitClass, string skinId)
        {
            var saveData = SaveManager.Instance?.LoadGame()?.CollectionData;
            if (saveData == null) return;

            // 해당 클래스의 모든 유닛에 스킨 해금
            foreach (var kvp in saveData.UnitCollection)
            {
                var unitData = DataManager.Instance.GetUnit(kvp.Key);
                if (unitData?.Class.ToString() == unitClass)
                {
                    if (!kvp.Value.UnlockedSkins.Contains(skinId))
                    {
                        kvp.Value.UnlockedSkins.Add(skinId);
                    }
                }
            }

            GameEvents.Instance?.EmitShowTooltip("skin_unlocked", skinId);
        }

        private void UnlockEmote(string emoteId)
        {
            // 이모트 해금 로직
            GameEvents.Instance?.EmitShowTooltip("emote_unlocked", emoteId);
        }

        private void UnlockFrame(string frameId)
        {
            var saveData = SaveManager.Instance?.LoadGame()?.CollectionData;
            if (saveData == null) return;

            // 프레임 해금 저장 (별도 필드 필요 시 확장)
            GameEvents.Instance?.EmitShowTooltip("frame_unlocked", frameId);
        }

        private void UnlockBackground(string backgroundId)
        {
            // 배경 해금 로직
            GameEvents.Instance?.EmitShowTooltip("background_unlocked", backgroundId);
        }

        /// <summary>
        /// 보유 상품 새로고침 (복원 구매)
        /// </summary>
        public async Task RefreshOwnedProducts()
        {
            if (!IsStoreAvailable)
            {
                // 로컬 세이브에서 복원
                LoadOwnedProductsFromSave();
                return;
            }

            try
            {
                switch (CurrentPlatform)
                {
                    case StorePlatform.Steam:
                        await RefreshOwnedSteam();
                        break;
                    case StorePlatform.GooglePlay:
                        await RefreshOwnedGooglePlay();
                        break;
                    case StorePlatform.AppleAppStore:
                        await RefreshOwnedApple();
                        break;
                    case StorePlatform.Amazon:
                        await RefreshOwnedAmazon();
                        break;
                    case StorePlatform.GOG:
                        await RefreshOwnedGOG();
                        break;
                }
            }
            catch (Exception e)
            {
                GD.PrintErr($"[StoreManager] Failed to refresh owned products: {e.Message}");
                LoadOwnedProductsFromSave();
            }
        }

        private Task RefreshOwnedSteam()
        {
            // Steamworks.SteamInventory.GetAllItems()
            GD.Print("[StoreManager] Refreshing owned products from Steam");
            LoadOwnedProductsFromSave();
            return Task.CompletedTask;
        }

        private Task RefreshOwnedGooglePlay()
        {
            // billingClient.queryPurchasesAsync(BillingClient.ProductType.INAPP, ...)
            GD.Print("[StoreManager] Refreshing owned products from Google Play");
            LoadOwnedProductsFromSave();
            return Task.CompletedTask;
        }

        private Task RefreshOwnedApple()
        {
            // StoreKit 2: Transaction.currentEntitlements
            GD.Print("[StoreManager] Refreshing owned products from Apple");
            LoadOwnedProductsFromSave();
            return Task.CompletedTask;
        }

        private Task RefreshOwnedAmazon()
        {
            GD.Print("[StoreManager] Refreshing owned products from Amazon");
            LoadOwnedProductsFromSave();
            return Task.CompletedTask;
        }

        private Task RefreshOwnedGOG()
        {
            GD.Print("[StoreManager] Refreshing owned products from GOG");
            LoadOwnedProductsFromSave();
            return Task.CompletedTask;
        }

        private void LoadOwnedProductsFromSave()
        {
            // 세이브 데이터에서 복원
            // TODO: SaveData에 OwnedProducts 필드 추가 필요
            _ownedProducts.Clear();
            OnOwnedProductsRefreshed?.Invoke();
        }

        private void SaveOwnedProducts()
        {
            // 세이브 데이터에 저장
            // TODO: SaveData에 OwnedProducts 필드 추가 필요
        }

        /// <summary>
        /// 상품 소유 여부 확인
        /// </summary>
        public bool IsProductOwned(string productId) => _ownedProducts.ContainsKey(productId);

        /// <summary>
        /// 상품 정보 조회
        /// </summary>
        public StoreProduct GetProduct(string productId) => _products.TryGetValue(productId, out var p) ? p : null;

        /// <summary>
        /// 태그로 상품 필터링
        /// </summary>
        public List<StoreProduct> GetProductsByTag(string tag)
        {
            return _products.Values.Where(p => p.Tags.Contains(tag)).ToList();
        }

        /// <summary>
        /// 시즌 패스 프리미엄 여부
        /// </summary>
        public bool HasPremiumPass => _ownedProducts.ContainsKey("season_pass_premium") || MetaManager.Instance?.HasPremiumPass == true;

        /// <summary>
        /// 구매 복원 (설정 메뉴에서 호출)
        /// </summary>
        public async void RestorePurchases()
        {
            GD.Print("[StoreManager] Restoring purchases...");
            await RefreshOwnedProducts();
            GameEvents.Instance?.EmitShowTooltip("purchases_restored");
        }
    }

    // === 데이터 구조체 ===

    public enum StorePlatform
    {
        Unknown,
        Steam,
        GooglePlay,
        AppleAppStore,
        Amazon,
        GOG,
        Web
    }

    public enum ProductType
    {
        Consumable,      // 소모성 (게임 내 화폐 등) - 본 게임에선 사용 안 함
        NonConsumable,   // 비소모성 (시즌 패스, 코스메틱)
        Subscription     // 구독 (시즌 패스 자동 갱신 등) - 추후 고려
    }

    public class StoreProduct
    {
        public string Id { get; set; }
        public ProductType Type { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public decimal PriceUSD { get; set; }
        public int PriceKRW { get; set; }
        public string Currency { get; set; } = "USD";
        public string IconPath { get; set; }
        public string[] Tags { get; set; } = new string[0];
        public Dictionary<string, object> Metadata { get; set; } = new();
        public Dictionary<StorePlatform, string> PlatformProductIds { get; set; } = new();

        // 런타임 정보 (플랫폼별 가격 표시용)
        public string LocalizedPrice { get; set; }
        public string LocalizedCurrency { get; set; }
    }
}