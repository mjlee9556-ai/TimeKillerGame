using Godot;
using System;
using System.Collections.Generic;

namespace TimeKiller.Core
{
    /// <summary>
    /// 오디오 매니저 - BGM, SFX, 적응형 오디오 관리
    /// </summary>
    [GlobalClass]
    public partial class AudioManager : Node
    {
        private static AudioManager _instance;
        public static AudioManager Instance => _instance;

        // 오디오 버스 인덱스
        private const int BUS_MASTER = 0;
        private const int BUS_BGM = 1;
        private const int BUS_SFX = 2;
        private const int BUS_UI = 3;
        private const int BUS_VOICE = 4;
        private const int BUS_AMBIENT = 5;

        // 현재 재생 중인 BGM
        private AudioStreamPlayer _bgmPlayer;
        private AudioStreamPlayer _bgmCrossfadePlayer;
        private string _currentBgmId;
        private float _bgmFadeTimer;
        private float _bgmFadeDuration;
        private string _targetBgmId;

        // SFX 풀링
        private Queue<AudioStreamPlayer> _sfxPool = new();
        private const int SFX_POOL_SIZE = 32;
        private Dictionary<string, AudioStream> _sfxCache = new();

        // 적응형 오디오
        private Dictionary<string, AudioStream> _adaptiveLayers = new();
        private float _combatIntensity = 0f; // 0-1

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
            InitializeAudioBuses();
            InitializeSfxPool();
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        public override void _Process(double delta)
        {
            // BGM 크로스페이드 처리
            if (_bgmFadeTimer > 0)
            {
                _bgmFadeTimer -= (float)delta;
                float t = 1f - _bgmFadeTimer / _bgmFadeDuration;

                if (_bgmPlayer != null)
                    _bgmPlayer.VolumeDb = Mathf.Lerp(0, -80, t); // 페이드 아웃

                if (_bgmCrossfadePlayer != null)
                    _bgmCrossfadePlayer.VolumeDb = Mathf.Lerp(-80, 0, t); // 페이드 인

                if (_bgmFadeTimer <= 0)
                {
                    _bgmPlayer?.QueueFree();
                    _bgmPlayer = _bgmCrossfadePlayer;
                    _bgmCrossfadePlayer = null;
                    _currentBgmId = _targetBgmId;
                }
            }

            // 적응형 오디오 레이어 볼륨 조절
            UpdateAdaptiveLayers();
        }

        private void InitializeAudioBuses()
        {
            // 버스 레이아웃이 프로젝트 설정에 이미 정의되어 있다고 가정
            // 코드로 동적 생성도 가능하지만 프로젝트 설정에서 관리하는 것이 권장됨
        }

        private void InitializeSfxPool()
        {
            for (int i = 0; i < SFX_POOL_SIZE; i++)
            {
                var player = new AudioStreamPlayer();
                player.Name = $"SFXPlayer_{i}";
                player.Bus = "SFX";
                AddChild(player);
                _sfxPool.Enqueue(player);
            }
        }

        /// <summary>
        /// BGM 재생 (크로스페이드 지원)
        /// </summary>
        public void PlayBGM(string bgmId, float fadeTime = 1.0f)
        {
            if (_currentBgmId == bgmId) return;

            var audioStream = LoadAudioStream($"res://assets/audio/bgm/{bgmId}.ogg");
            if (audioStream == null)
            {
                GD.PrintErr($"[AudioManager] BGM not found: {bgmId}");
                return;
            }

            _targetBgmId = bgmId;
            _bgmFadeDuration = fadeTime;
            _bgmFadeTimer = fadeTime;

            // 크로스페이드용 새 플레이어 생성
            _bgmCrossfadePlayer = new AudioStreamPlayer();
            _bgmCrossfadePlayer.Name = $"BGM_{bgmId}";
            _bgmCrossfadePlayer.Stream = audioStream;
            _bgmCrossfadePlayer.Bus = "BGM";
            _bgmCrossfadePlayer.VolumeDb = -80f; // 무음에서 시작
            _bgmCrossfadePlayer.Autoplay = true;
            AddChild(_bgmCrossfadePlayer);

            // 기존 BGM이 없으면 바로 페이드 인
            if (_bgmPlayer == null)
            {
                _bgmFadeTimer = 0;
                _bgmPlayer = _bgmCrossfadePlayer;
                _bgmCrossfadePlayer = null;
                _currentBgmId = bgmId;
                _bgmPlayer.VolumeDb = 0;
            }
        }

        /// <summary>
        /// BGM 정지
        /// </summary>
        public void StopBGM(float fadeTime = 1.0f)
        {
            if (_bgmPlayer == null) return;

            _bgmFadeDuration = fadeTime;
            _bgmFadeTimer = fadeTime;
            _targetBgmId = null;
            _bgmCrossfadePlayer = null; // 크로스페이드 없이 페이드 아웃만
        }

        /// <summary>
        /// SFX 재생 (풀링 사용)
        /// </summary>
        public void PlaySFX(string sfxId, string variation = "default", float pitchVariance = 0.1f)
        {
            string cacheKey = $"{sfxId}_{variation}";
            AudioStream stream;

            if (!_sfxCache.TryGetValue(cacheKey, out stream))
            {
                string path = $"res://assets/audio/sfx/{sfxId}/{variation}.ogg";
                stream = LoadAudioStream(path);
                if (stream == null)
                {
                    // variation 없이 시도
                    path = $"res://assets/audio/sfx/{sfxId}.ogg";
                    stream = LoadAudioStream(path);
                }

                if (stream != null)
                    _sfxCache[cacheKey] = stream;
            }

            if (stream == null)
            {
                GD.PrintErr($"[AudioManager] SFX not found: {sfxId}/{variation}");
                return;
            }

            var player = GetSfxPlayer();
            if (player == null) return;

            player.Stream = stream;
            player.PitchScale = 1f + (float)(GD.Randi() % 1000) / 1000f * pitchVariance * 2 - pitchVariance;
            player.Play();
        }

        /// <summary>
        /// 3D 위치 기반 SFX 재생
        /// </summary>
        public void PlaySFXAtPosition(string sfxId, Vector2 position, float maxDistance = 500f)
        {
            // 2D 게임에서는 카메라 거리 기반 볼륨 조절
            var camera = GetViewport().GetCamera2D();
            if (camera != null)
            {
                float dist = camera.GlobalPosition.DistanceTo(position);
                float volumeDb = Mathf.Lerp(0, -40, Mathf.Clamp(dist / maxDistance, 0, 1));

                var player = GetSfxPlayer();
                if (player == null) return;

                string path = $"res://assets/audio/sfx/{sfxId}.ogg";
                var stream = LoadAudioStream(path);
                if (stream != null)
                {
                    player.Stream = stream;
                    player.VolumeDb = volumeDb;
                    player.Play();
                }
            }
            else
            {
                PlaySFX(sfxId);
            }
        }

        /// <summary>
        /// UI 사운드 재생
        /// </summary>
        public void PlayUISound(string soundId)
        {
            var player = GetSfxPlayer();
            if (player == null) return;

            string path = $"res://assets/audio/ui/{soundId}.ogg";
            var stream = LoadAudioStream(path);
            if (stream != null)
            {
                player.Bus = "UI";
                player.Stream = stream;
                player.Play();
            }
        }

        private AudioStreamPlayer GetSfxPlayer()
        {
            if (_sfxPool.Count == 0)
            {
                // 풀이 비었으면 가장 오래된 것 재사용 (단순화)
                return new AudioStreamPlayer { Bus = "SFX" };
            }
            return _sfxPool.Dequeue();
        }

        private void ReturnSfxPlayer(AudioStreamPlayer player)
        {
            if (_sfxPool.Count < SFX_POOL_SIZE)
            {
                _sfxPool.Enqueue(player);
            }
        }

        private AudioStream LoadAudioStream(string path)
        {
            if (!FileAccess.FileExists(path)) return null;
            return ResourceLoader.Load<AudioStream>(path);
        }

        /// <summary>
        /// 볼륨 설정
        /// </summary>
        public void SetBusVolume(string busName, float volumeLinear)
        {
            int busIndex = AudioServer.GetBusIndex(busName);
            if (busIndex >= 0)
            {
                AudioServer.SetBusVolumeDb(busIndex, Mathf.LinearToDb(volumeLinear));
            }
        }

        public float GetBusVolume(string busName)
        {
            int busIndex = AudioServer.GetBusIndex(busName);
            if (busIndex >= 0)
            {
                return Mathf.DbToLinear(AudioServer.GetBusVolumeDb(busIndex));
            }
            return 1f;
        }

        /// <summary>
        /// 적응형 오디오 레이어 등록
        /// </summary>
        public void RegisterAdaptiveLayer(string layerId, AudioStream stream)
        {
            _adaptiveLayers[layerId] = stream;
        }

        /// <summary>
        /// 전투 강도 설정 (0-1) - 적응형 오디오용
        /// </summary>
        public void SetCombatIntensity(float intensity)
        {
            _combatIntensity = Mathf.Clamp(intensity, 0f, 1f);
        }

        private void UpdateAdaptiveLayers()
        {
            // 전투 강도에 따른 레이어 볼륨 조절
            // 예: 기본 앰비언트 + 전투 레이어 + 긴장감 레이어
            foreach (var kvp in _adaptiveLayers)
            {
                // 레이어별 강도 커브 적용
            }
        }

        /// <summary>
        /// 일시정지/재개
        /// </summary>
        public void SetPaused(bool paused)
        {
            AudioServer.SetPause(paused);
        }
    }
}