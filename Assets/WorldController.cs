using System.Collections.Generic;
using UnityEngine;

// 同一份腳本分別掛到 Main Camera（鏡頭模式）與 GroundSystem（地板模式）。
[DisallowMultipleComponent]
public sealed class WorldController : MonoBehaviour
{
    public enum WorldMode { CameraFollow, InfiniteGround }

    [Header("工作模式")]
    [SerializeField] private WorldMode mode = WorldMode.InfiniteGround;
    [SerializeField] private Transform player;

    [Header("鏡頭追蹤（Main Camera）")]
    [SerializeField] private Vector2 cameraOffset = Vector2.zero;
    [SerializeField, Min(0.01f)] private float smoothTime = 0.15f;
    [SerializeField] private bool snapToTargetOnStart = true;

    [Header("無限地板（GroundSystem）")]
    [SerializeField] private GameObject groundTilePrefab;
    [SerializeField] private Vector2 tileWorldSize = new Vector2(10, 10);
    [SerializeField, Min(1)] private int visibleRadius = 2;

    [Header("每塊地板的障礙物")]
    [SerializeField] private GameObject obstaclePrefab;
    [SerializeField, Min(0)] private int obstacleCount = 3;
    [SerializeField, Min(0)] private float edgePadding = 1f;
    [SerializeField, Min(0)] private float minimumSpacing = 1.5f;
    [SerializeField, Min(0)] private float playerSafeRadius = 2.5f;
    [SerializeField, Min(1)] private int placementAttempts = 25;

    private Vector3 cameraVelocity;
    private float cameraZ;
    private bool initialized;
    private Vector2Int currentCell;
    private readonly Dictionary<Vector2Int, GameObject> activeTiles = new Dictionary<Vector2Int, GameObject>();
    private readonly Queue<GameObject> inactiveTiles = new Queue<GameObject>();
    private readonly List<Vector2Int> removeKeys = new List<Vector2Int>();
    private readonly Dictionary<Transform, List<GameObject>> obstaclesByTile = new Dictionary<Transform, List<GameObject>>();
    private readonly List<Vector2> occupiedPositions = new List<Vector2>();

    private void Awake() { cameraZ = transform.position.z; }

    private void Start()
    {
        if (player == null && PlayerController.Instance != null)
            player = PlayerController.Instance.transform;
        if (player == null)
        {
            Debug.LogError("WorldController：請指定 Player。", this);
            enabled = false;
            return;
        }
        if (mode == WorldMode.CameraFollow)
        {
            if (GetComponent<Camera>() == null)
                Debug.LogWarning("鏡頭模式應掛在 Main Camera。", this);
            if (snapToTargetOnStart) transform.position = GetCameraPosition();
            return;
        }
        if (groundTilePrefab == null || groundTilePrefab == gameObject ||
            groundTilePrefab.GetComponent<WorldController>() != null)
        {
            Debug.LogError("WorldController：Ground Tile Prefab 必須是獨立、無 WorldController 的地板 Prefab。", this);
            enabled = false;
            return;
        }
        tileWorldSize.x = Mathf.Max(0.01f, tileWorldSize.x);
        tileWorldSize.y = Mathf.Max(0.01f, tileWorldSize.y);
        RefreshGround(true);
    }

    private void Update()
    {
        if (mode == WorldMode.InfiniteGround) RefreshGround(false);
    }

    private void LateUpdate()
    {
        if (mode == WorldMode.CameraFollow && player != null)
            transform.position = Vector3.SmoothDamp(transform.position, GetCameraPosition(),
                ref cameraVelocity, smoothTime);
    }

    private Vector3 GetCameraPosition()
    {
        return new Vector3(player.position.x + cameraOffset.x,
            player.position.y + cameraOffset.y, cameraZ);
    }

    // 若有其他系統需要可見地板範圍，可直接使用這個公開方法。
    public bool TryGetActiveGroundBounds(out Bounds bounds)
    {
        if (mode != WorldMode.InfiniteGround || !initialized)
        {
            bounds = default(Bounds);
            return false;
        }
        Vector3 center = transform.position + new Vector3(
            currentCell.x * tileWorldSize.x, currentCell.y * tileWorldSize.y, 0);
        bounds = new Bounds(center, new Vector3(
            (visibleRadius * 2 + 1) * tileWorldSize.x,
            (visibleRadius * 2 + 1) * tileWorldSize.y, 0));
        return true;
    }

    private void RefreshGround(bool force)
    {
        if (player == null) return;
        Vector3 offset = player.position - transform.position;
        Vector2Int cell = new Vector2Int(
            Mathf.FloorToInt(offset.x / tileWorldSize.x + 0.5f),
            Mathf.FloorToInt(offset.y / tileWorldSize.y + 0.5f));
        if (!force && initialized && currentCell == cell) return;
        currentCell = cell;
        initialized = true;
        removeKeys.Clear();
        foreach (var pair in activeTiles)
            if (Mathf.Abs(pair.Key.x - cell.x) > visibleRadius ||
                Mathf.Abs(pair.Key.y - cell.y) > visibleRadius)
                removeKeys.Add(pair.Key);
        foreach (var key in removeKeys)
        {
            GameObject tile = activeTiles[key];
            activeTiles.Remove(key);
            tile.SetActive(false);
            inactiveTiles.Enqueue(tile);
        }
        for (int y = -visibleRadius; y <= visibleRadius; y++)
            for (int x = -visibleRadius; x <= visibleRadius; x++)
            {
                Vector2Int key = cell + new Vector2Int(x, y);
                if (activeTiles.ContainsKey(key)) continue;
                GameObject tile = inactiveTiles.Count > 0
                    ? inactiveTiles.Dequeue() : Instantiate(groundTilePrefab, transform);
                tile.SetActive(false);
                tile.transform.position = transform.position + new Vector3(
                    key.x * tileWorldSize.x, key.y * tileWorldSize.y, 0);
                RefreshObstacles(tile.transform);
                tile.SetActive(true);
                activeTiles.Add(key, tile);
            }
    }

    private void RefreshObstacles(Transform tile)
    {
        if (obstaclePrefab == null || obstacleCount == 0) return;
        List<GameObject> obstacles;
        if (!obstaclesByTile.TryGetValue(tile, out obstacles))
        {
            obstacles = new List<GameObject>();
            obstaclesByTile.Add(tile, obstacles);
        }
        while (obstacles.Count < obstacleCount)
        {
            GameObject item = Instantiate(obstaclePrefab, tile);
            item.SetActive(false);
            obstacles.Add(item);
        }
        occupiedPositions.Clear();
        for (int i = 0; i < obstacles.Count; i++)
        {
            GameObject obstacle = obstacles[i];
            Vector2 pos;
            if (i >= obstacleCount || !TryFindObstaclePosition(tile.position, out pos))
            {
                obstacle.SetActive(false);
                continue;
            }
            obstacle.transform.position = new Vector3(pos.x, pos.y, tile.position.z);
            occupiedPositions.Add(pos);
            obstacle.SetActive(true);
        }
    }

    private bool TryFindObstaclePosition(Vector3 center, out Vector2 position)
    {
        float halfX = Mathf.Max(0, tileWorldSize.x * 0.5f - edgePadding);
        float halfY = Mathf.Max(0, tileWorldSize.y * 0.5f - edgePadding);
        for (int attempt = 0; attempt < placementAttempts; attempt++)
        {
            Vector2 candidate = new Vector2(center.x + Random.Range(-halfX, halfX),
                center.y + Random.Range(-halfY, halfY));
            if (((Vector2)player.position - candidate).sqrMagnitude < playerSafeRadius * playerSafeRadius)
                continue;
            bool overlap = false;
            foreach (Vector2 occupied in occupiedPositions)
                if ((candidate - occupied).sqrMagnitude < minimumSpacing * minimumSpacing)
                {
                    overlap = true;
                    break;
                }
            if (overlap) continue;
            position = candidate;
            return true;
        }
        position = default(Vector2);
        return false;
    }
}
