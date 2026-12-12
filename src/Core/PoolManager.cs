using Godot;
using System;
using System.Collections.Generic;

namespace TimeKiller.Core
{
    /// <summary>
    /// 오브젝트 풀 매니저 - 유닛, 이펙트, 투사체 등 빈번 생성/소멸 객체 풀링
    /// GC 압박 최소화 및 성능 최적화
    /// </summary>
    [GlobalClass]
    public partial class PoolManager : Node
    {
        private static PoolManager _instance;
        public static PoolManager Instance => _instance;

        // 풀 딕셔너리: 프리팹 경로 -> 풀
        private Dictionary<string, ObjectPool> _pools = new();
        private Dictionary<string, PackedScene> _prefabCache = new();

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }

        public override void _ExitTree()
        {
            // 모든 풀 정리
            foreach (var pool in _pools.Values)
            {
                pool.Clear();
            }
            _pools.Clear();
            _prefabCache.Clear();

            if (_instance == this) _instance = null;
        }

        /// <summary>
        /// 오브젝트 스폰 (풀에서 가져오기 또는 새로 생성)
        /// </summary>
        public T Spawn<T>(string prefabPath, Node parent = null, Vector2 position = default, float rotation = 0) where T : Node
        {
            var pool = GetOrCreatePool(prefabPath);
            var obj = pool.Get() as T;

            if (obj == null) return null;

            // 상태 리셋
            if (obj is IPoolable poolable)
            {
                poolable.OnSpawn();
            }

            // 트랜스폼 설정
            if (obj is Node2D node2D)
            {
                node2D.GlobalPosition = position;
                node2D.Rotation = rotation;
                node2D.Visible = true;
                node2D.ProcessMode = ProcessModeEnum.Inherit;
            }
            else if (obj is Node3D node3D)
            {
                node3D.GlobalPosition = new Vector3(position.X, 0, position.Y);
                node3D.Rotation = new Vector3(0, rotation, 0);
                node3D.Visible = true;
            }

            // 부모에 추가
            if (parent != null)
            {
                parent.AddChild(obj);
            }
            else
            {
                GetTree().Root.AddChild(obj);
            }

            return obj;
        }

        /// <summary>
        /// 오브젝트 디스폰 (풀로 반환)
        /// </summary>
        public void Despawn(Node obj, string prefabPath = null)
        {
            if (obj == null) return;

            // IPoolable 인터페이스 호출
            if (obj is IPoolable poolable)
            {
                poolable.OnDespawn();
            }

            // 트랜스폼 리셋
            if (obj is Node2D node2D)
            {
                node2D.Visible = false;
                node2D.ProcessMode = ProcessModeEnum.Disabled;
                node2D.GlobalPosition = Vector2.Zero;
                node2D.Rotation = 0;
            }
            else if (obj is Node3D node3D)
            {
                node3D.Visible = false;
                node3D.ProcessMode = ProcessModeEnum.Disabled;
                node3D.GlobalPosition = Vector3.Zero;
            }

            // 부모에서 제거
            obj.GetParent()?.RemoveChild(obj);

            // 풀로 반환
            string path = prefabPath ?? obj.GetMeta("__pool_path", "");
            if (!string.IsNullOrEmpty(path) && _pools.TryGetValue(path, out var pool))
            {
                pool.Return(obj);
            }
            else
            {
                // 풀이 없으면 그냥 해제
                obj.QueueFree();
            }
        }

        /// <summary>
        /// 프리팹 경로로 풀 조회/생성
        /// </summary>
        private ObjectPool GetOrCreatePool(string prefabPath)
        {
            if (_pools.TryGetValue(prefabPath, out var pool))
                return pool;

            var prefab = LoadPrefab(prefabPath);
            if (prefab == null)
            {
                GD.PrintErr($"[PoolManager] Failed to load prefab: {prefabPath}");
                return new ObjectPool(null, 0);
            }

            pool = new ObjectPool(prefab, 10); // 초기 크기 10
            _pools[prefabPath] = pool;
            return pool;
        }

        private PackedScene LoadPrefab(string path)
        {
            if (_prefabCache.TryGetValue(path, out var cached))
                return cached;

            if (!FileAccess.FileExists(path))
            {
                GD.PrintErr($"[PoolManager] Prefab not found: {path}");
                return null;
            }

            var prefab = ResourceLoader.Load<PackedScene>(path);
            _prefabCache[path] = prefab;
            return prefab;
        }

        /// <summary>
        /// 풀 예열 (게임 시작시 미리 생성)
        /// </summary>
        public void Prewarm(string prefabPath, int count)
        {
            var pool = GetOrCreatePool(prefabPath);
            pool.Prewarm(count);
        }

        /// <summary>
        /// 풀 통계 조회
        /// </summary>
        public PoolStats GetPoolStats(string prefabPath)
        {
            if (_pools.TryGetValue(prefabPath, out var pool))
            {
                return new PoolStats
                {
                    PrefabPath = prefabPath,
                    ActiveCount = pool.ActiveCount,
                    InactiveCount = pool.InactiveCount,
                    TotalCreated = pool.TotalCreated
                };
            }
            return null;
        }

        /// <summary>
        /// 모든 풀 통계 출력 (디버그용)
        /// </summary>
        public void PrintPoolStats()
        {
            GD.Print("=== Pool Statistics ===");
            foreach (var kvp in _pools)
            {
                var stats = GetPoolStats(kvp.Key);
                GD.Print($"{kvp.Key}: Active={stats.ActiveCount}, Inactive={stats.InactiveCount}, Created={stats.TotalCreated}");
            }
        }
    }

    /// <summary>
    /// 단일 오브젝트 풀
    /// </summary>
    public class ObjectPool
    {
        private PackedScene _prefab;
        private Stack<Node> _inactive = new();
        private HashSet<Node> _active = new();
        public int TotalCreated { get; private set; } = 0;
        public int ActiveCount => _active.Count;
        public int InactiveCount => _inactive.Count;

        public ObjectPool(PackedScene prefab, int initialSize)
        {
            _prefab = prefab;
            Prewarm(initialSize);
        }

        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                CreateNew();
            }
        }

        public Node Get()
        {
            Node obj;

            if (_inactive.Count > 0)
            {
                obj = _inactive.Pop();
            }
            else
            {
                obj = CreateNew();
            }

            _active.Add(obj);
            return obj;
        }

        public void Return(Node obj)
        {
            if (_active.Remove(obj))
            {
                _inactive.Push(obj);
            }
        }

        public void Clear()
        {
            foreach (var obj in _active)
            {
                obj.QueueFree();
            }
            _active.Clear();

            while (_inactive.Count > 0)
            {
                _inactive.Pop().QueueFree();
            }
        }

        private Node CreateNew()
        {
            if (_prefab == null) return new Node();

            var obj = _prefab.Instantiate();
            obj.SetMeta("__pool_path", _prefab.ResourcePath);
            TotalCreated++;
            return obj;
        }
    }

    /// <summary>
    /// 풀 가능한 오브젝트 인터페이스
    /// </summary>
    public interface IPoolable
    {
        void OnSpawn();
        void OnDespawn();
    }

    /// <summary>
    /// 풀 통계
    /// </summary>
    public struct PoolStats
    {
        public string PrefabPath;
        public int ActiveCount;
        public int InactiveCount;
        public int TotalCreated;
    }
}