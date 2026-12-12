using Godot;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace TimeKiller.Net
{
    /// <summary>
    /// 네트워크 매니저 - 클라우드 세이브 동기화, 원격 설정, 분석 이벤트 전송.
    /// 실제 클라우드 프로바이더(Steam/Google/iCloud)는 SaveManager가 담당하고,
    /// 이 매니저는 자체 백엔드 API + 원격 설정(Remote Config) + 분석을 담당한다.
    /// 오프라인 우선 설계: 네트워크 실패 시 게임 플레이에 지장 없음.
    /// </summary>
    [GlobalClass]
    public partial class NetworkManager : Node
    {
        private static NetworkManager _instance;
        public static NetworkManager Instance => _instance;

        // TODO: 출시 시 실제 백엔드 엔드포인트로 교체
        private const string ApiBaseUrl = "https://api.timekiller.example.com/v1";
        private const string RemoteConfigUrl = ApiBaseUrl + "/config";
        private const int RequestTimeoutSeconds = 10;
        private const int MaxRetryCount = 3;

        private HttpClient _httpClient;
        private CancellationTokenSource _cts;
        private bool _isOnline = true;
        private bool _isInitialized;

        // 원격 설정 캐시 (라이브 밸런스 패치용)
        private readonly Dictionary<string, string> _remoteConfig = new();
        private readonly Queue<AnalyticsEvent> _pendingAnalytics = new();

        public bool IsOnline => _isOnline;
        public bool IsInitialized => _isInitialized;

        // === 이벤트 ===
        [Signal] public delegate void ConnectionStateChangedEventHandler(bool isOnline);
        [Signal] public delegate void RemoteConfigUpdatedEventHandler();
        [Signal] public delegate void NetworkErrorEventHandler(string message);

        private sealed class AnalyticsEvent
        {
            public string Name { get; set; }
            public Dictionary<string, object> Properties { get; set; }
            public DateTime Timestamp { get; set; }
        }

        public override void _EnterTree()
        {
            _instance = this;
        }

        public override async void _Ready()
        {
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(RequestTimeoutSeconds) };
            _httpClient.DefaultRequestHeaders.Add("X-Client-Version", ProjectSettings.GetSetting("application/config/version", "1.0.0").AsString());
            _httpClient.DefaultRequestHeaders.Add("X-Platform", OS.GetName());
            _cts = new CancellationTokenSource();
            _isInitialized = true;

            GD.Print("[NetworkManager] Initialized (offline-first mode)");

            // 원격 설정 비동기 로드 (실패해도 무시)
            _ = FetchRemoteConfigAsync();
            _ = FlushAnalyticsAsync();
        }

        public override void _ExitTree()
        {
            _cts?.Cancel();
            _httpClient?.Dispose();
            if (_instance == this) _instance = null;
        }

        public void SetOnline(bool online)
        {
            if (_isOnline == online) return;
            _isOnline = online;
            EmitSignal(SignalName.ConnectionStateChanged, online);
            if (online)
            {
                _ = FetchRemoteConfigAsync();
                _ = FlushAnalyticsAsync();
            }
        }

        // === 원격 설정 (라이브 밸런스) ===

        public string GetRemoteConfigString(string key, string defaultValue = null)
            => _remoteConfig.TryGetValue(key, out var v) ? v : defaultValue;

        public int GetRemoteConfigInt(string key, int defaultValue = 0)
            => _remoteConfig.TryGetValue(key, out var v) && int.TryParse(v, out var i) ? i : defaultValue;

        public float GetRemoteConfigFloat(string key, float defaultValue = 0f)
            => _remoteConfig.TryGetValue(key, out var v) && float.TryParse(v, out var f) ? f : defaultValue;

        public bool GetRemoteConfigBool(string key, bool defaultValue = false)
            => _remoteConfig.TryGetValue(key, out var v) && bool.TryParse(v, out var b) ? b : defaultValue;

        private async Task FetchRemoteConfigAsync()
        {
            if (!_isOnline || _cts == null) return;
            try
            {
                var resp = await _httpClient.GetAsync(RemoteConfigUrl, _cts.Token);
                if (!resp.IsSuccessStatusCode) return;
                var json = await resp.Content.ReadAsStringAsync(_cts.Token);
                var data = JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
                if (data == null) return;
                _remoteConfig.Clear();
                foreach (var kvp in data) _remoteConfig[kvp.Key] = kvp.Value;
                GD.Print($"[NetworkManager] Remote config updated: {_remoteConfig.Count} keys");
                EmitSignal(SignalName.RemoteConfigUpdated);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                GD.PushWarning($"[NetworkManager] Remote config fetch failed (ignored): {ex.Message}");
            }
        }

        // === 분석(Analytics) ===

        public void TrackEvent(string eventName, Dictionary<string, object> properties = null)
        {
            _pendingAnalytics.Enqueue(new AnalyticsEvent
            {
                Name = eventName,
                Properties = properties ?? new Dictionary<string, object>(),
                Timestamp = DateTime.UtcNow
            });
            if (_isOnline) _ = FlushAnalyticsAsync();
        }

        private async Task FlushAnalyticsAsync()
        {
            if (!_isOnline || _cts == null || _pendingAnalytics.Count == 0) return;
            var batch = new List<AnalyticsEvent>();
            while (_pendingAnalytics.Count > 0) batch.Add(_pendingAnalytics.Dequeue());
            try
            {
                var payload = JsonConvert.SerializeObject(batch);
                var content = new StringContent(payload, Encoding.UTF8, "application/json");
                var resp = await _httpClient.PostAsync(ApiBaseUrl + "/analytics", content, _cts.Token);
                if (!resp.IsSuccessStatusCode)
                {
                    // 실패 시 재큐잉 (최대 1회 복구)
                    foreach (var e in batch) _pendingAnalytics.Enqueue(e);
                    GD.PushWarning("[NetworkManager] Analytics flush failed, re-queued");
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                foreach (var e in batch) _pendingAnalytics.Enqueue(e);
                GD.PushWarning($"[NetworkManager] Analytics flush error (ignored): {ex.Message}");
            }
        }

        // === 범용 HTTP 헬퍼 (재시도 포함) ===

        public async Task<string> GetJsonAsync(string relativePath, Dictionary<string, string> query = null)
        {
            if (!_isOnline) return null;
            var url = ApiBaseUrl + relativePath;
            if (query != null && query.Count > 0)
            {
                var parts = new List<string>();
                foreach (var kvp in query)
                    parts.Add($"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}");
                url += "?" + string.Join("&", parts);
            }
            return await SendWithRetryAsync(() => _httpClient.GetAsync(url, _cts.Token));
        }

        public async Task<string> PostJsonAsync(string relativePath, object body)
        {
            if (!_isOnline) return null;
            var url = ApiBaseUrl + relativePath;
            var json = JsonConvert.SerializeObject(body);
            return await SendWithRetryAsync(() =>
            {
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                return _httpClient.PostAsync(url, content, _cts.Token);
            });
        }

        private async Task<string> SendWithRetryAsync(Func<Task<HttpResponseMessage>> send)
        {
            for (int attempt = 0; attempt < MaxRetryCount; attempt++)
            {
                try
                {
                    var resp = await send();
                    if (resp.IsSuccessStatusCode)
                        return await resp.Content.ReadAsStringAsync(_cts.Token);
                    if ((int)resp.StatusCode < 500) return null; // 4xx는 재시도 무의미
                    GD.PushWarning($"[NetworkManager] Server error {(int)resp.StatusCode}, retrying ({attempt + 1}/{MaxRetryCount})");
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    GD.PushWarning($"[NetworkManager] Request failed (attempt {attempt + 1}): {ex.Message}");
                }
                if (attempt < MaxRetryCount - 1)
                    await Task.Delay(500 * (1 << attempt), _cts.Token);
            }
            EmitSignal(SignalName.NetworkError, "네트워크 요청 실패 (오프라인 모드로 진행)");
            return null;
        }
    }
}
