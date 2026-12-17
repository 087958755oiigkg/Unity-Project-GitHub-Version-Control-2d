using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class EnemyController : MonoBehaviour
{
    [Header("敵人數值")]
    [SerializeField, Min(1)] private float maxHealth = 30f;
    [SerializeField, Min(0)] private float moveSpeed = 3f;
    [SerializeField, Min(0)] private float stopDistance = .5f;
    [SerializeField, Min(0)] private float contactDamage = 10f;
    [SerializeField, Min(.01f)] private float attackInterval = 1f;
    [Tooltip("敵人中心與主角中心距離小於此值就會造成傷害（不必碰撞）。應大於 Stop Distance。")]
    [SerializeField, Min(0)] private float attackRange = .7f;
    [Tooltip("被玩家擊殺時給予的經驗值。")]
    [SerializeField, Min(0)] private int experienceReward = 1;

    [Header("敵人動畫")]
    [SerializeField] private Animator visualAnimator;
    [SerializeField] private SpriteRenderer visualSpriteRenderer;
    [SerializeField] private AnimationClip runClip;
    [SerializeField] private string runSourceClipName = "EnemyRun";
    [SerializeField] private string runStatePath = "Base Layer.EnemyRun";
    [SerializeField] private bool flipXByMovement = true;
    [SerializeField] private bool spriteFacesRightByDefault = true;
    [SerializeField, Min(0)] private float facingThreshold = .05f;

    private AnimatorOverrideController animationOverride;
    private int runStateHash;
    private bool animationReady;

    [Header("生成管理：只在場景中的生成器物件啟用")]
    [SerializeField] private bool isSpawner;
    [SerializeField] private EnemyController enemyPrefab;
    [SerializeField] private Transform player;
    [SerializeField] private WorldController groundWorld;
    [SerializeField, Min(0)] private int initialPoolSize = 10;
    [SerializeField, Min(1)] private int maximumPoolSize = 60;
    [SerializeField, Min(1)] private int maximumActiveEnemies = 25;
    [SerializeField, Min(.05f)] private float spawnInterval = 1.5f;
    [SerializeField] private Vector2 spawnHalfExtents = new Vector2(15, 10);
    [SerializeField, Min(0)] private float edgeInset = .5f;

    private Rigidbody2D body;
    private float health, nextAttackTime, nextSpawnTime;
    private EnemyController poolOwner;
    private readonly Queue<EnemyController> available = new Queue<EnemyController>();
    private readonly HashSet<EnemyController> active = new HashSet<EnemyController>();
    private int created;
    public bool IsDead => health <= 0;
    public float CurrentHealth => health;
    public float MaxHealth => maxHealth;
    public bool IsSpawner => isSpawner;
    // 血量 UI 監聽此事件：參數為 (目前血量, 最大血量)。
    public event System.Action<float, float> HealthChanged;
    private void NotifyHealthChanged() { HealthChanged?.Invoke(health, maxHealth); }
    public int ActiveCount => active.Count;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.constraints |= RigidbodyConstraints2D.FreezeRotation;
        health = Mathf.Max(1, maxHealth);
        if (!isSpawner) { SetupAnimation(); return; }
        if (enemyPrefab == null) { Debug.LogError("請指定 Enemy Prefab", this); enabled = false; return; }
        if (player == null && PlayerController.Instance != null) player = PlayerController.Instance.transform;
        for (int i = 0; i < Mathf.Min(initialPoolSize, maximumPoolSize); i++)
        {
            EnemyController enemy = CreateEnemy();
            if (enemy != null) available.Enqueue(enemy);
        }
    }

    private void OnEnable()
    {
        nextAttackTime = Time.time;
        nextSpawnTime = Time.time + spawnInterval;
        if (!isSpawner && animationReady) RestartRunAnimation();
    }

    private void SetupAnimation()
    {
        if (visualAnimator == null) visualAnimator = GetComponentInChildren<Animator>(true);
        if (visualSpriteRenderer == null) visualSpriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        if (visualAnimator == null || visualSpriteRenderer == null || runClip == null) return;
        if (visualAnimator.runtimeAnimatorController == null) return;
        runStateHash = Animator.StringToHash(runStatePath);
        if (!visualAnimator.HasState(0, runStateHash))
        {
            Debug.LogError("敵人找不到 Run State: " + runStatePath, this);
            return;
        }
        animationOverride = new AnimatorOverrideController(visualAnimator.runtimeAnimatorController);
        var clips = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        animationOverride.GetOverrides(clips);
        bool found = false;
        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i].Key == null || clips[i].Key.name != runSourceClipName) continue;
            clips[i] = new KeyValuePair<AnimationClip, AnimationClip>(clips[i].Key, runClip);
            found = true;
        }
        if (!found)
        {
            Debug.LogError("敵人找不到原始動畫 Clip: " + runSourceClipName, this);
            Destroy(animationOverride);
            animationOverride = null;
            return;
        }
        animationOverride.ApplyOverrides(clips);
        visualAnimator.runtimeAnimatorController = animationOverride;
        animationReady = true;
        RestartRunAnimation();
    }

    private void RestartRunAnimation()
    {
        if (!animationReady) return;
        visualSpriteRenderer.flipX = !spriteFacesRightByDefault;
        visualAnimator.Play(runStateHash, 0, 0f);
    }

    private void LateUpdate()
    {
        if (isSpawner || !animationReady || !flipXByMovement || body == null) return;
        float velocityX = body.velocity.x;
        if (Mathf.Abs(velocityX) <= facingThreshold) return;
        bool movingLeft = velocityX < 0;
        visualSpriteRenderer.flipX = spriteFacesRightByDefault ? movingLeft : !movingLeft;
    }

    private void OnDestroy()
    {
        if (animationOverride != null) Destroy(animationOverride);
    }

    private void Update()
    {
        if (!isSpawner) return;
        if (player == null && PlayerController.Instance != null) player = PlayerController.Instance.transform;
        if (Time.time < nextSpawnTime) return;
        nextSpawnTime = Time.time + spawnInterval;
        if (player == null || active.Count >= maximumActiveEnemies) return;
        Vector2 center = player.position;
        Vector2 half = spawnHalfExtents;
        if (groundWorld != null && groundWorld.TryGetActiveGroundBounds(out Bounds groundBounds))
        {
            center = groundBounds.center;
            half = groundBounds.extents;
        }
        float x = Mathf.Max(0, half.x - edgeInset), y = Mathf.Max(0, half.y - edgeInset);
        Vector2 offset;
        switch (Random.Range(0, 4))
        {
            case 0: offset = new Vector2(-x, Random.Range(-y, y)); break;
            case 1: offset = new Vector2(x, Random.Range(-y, y)); break;
            case 2: offset = new Vector2(Random.Range(-x, x), y); break;
            default: offset = new Vector2(Random.Range(-x, x), -y); break;
        }
        Spawn(center + offset);
    }

    private void FixedUpdate()
    {
        if (isSpawner || IsDead || body == null) return;
        PlayerController target = PlayerController.Instance;
        if (target == null || target.IsDead) { body.velocity = Vector2.zero; return; }
        Vector2 direction = (Vector2)target.transform.position - body.position;
        // 距離攻擊：Stop Distance 比碰撞體接觸距離大時，碰撞永遠不會發生，所以用距離判定。
        if (direction.sqrMagnitude <= attackRange * attackRange) AttackPlayer(target);
        if (direction.sqrMagnitude <= stopDistance * stopDistance) { body.velocity = Vector2.zero; return; }
        direction.Normalize();
        body.velocity = direction * moveSpeed;
    }

    private void OnCollisionEnter2D(Collision2D hit) { if (!isSpawner) Attack(hit.collider); }
    private void OnCollisionStay2D(Collision2D hit) { if (!isSpawner) Attack(hit.collider); }
    private void OnTriggerEnter2D(Collider2D hit) { if (!isSpawner) Attack(hit); }
    private void OnTriggerStay2D(Collider2D hit) { if (!isSpawner) Attack(hit); }
    private void Attack(Collider2D hit)
    {
        if (hit == null) return;
        AttackPlayer(hit.GetComponentInParent<PlayerController>());
    }
    private void AttackPlayer(PlayerController target)
    {
        if (IsDead || Time.time < nextAttackTime || target == null || target.IsDead) return;
        if (target.TakeDamage(contactDamage) > 0) nextAttackTime = Time.time + attackInterval;
    }

    public float TakeDamage(float amount)
    {
        if (isSpawner || IsDead || amount <= 0) return 0;
        float applied = Mathf.Min(health, amount);
        health -= applied;
        if (applied > 0) NotifyHealthChanged();
        if (IsDead)
        {
            // 先回收敵人，再給經驗值：升級時遊戲會暫停，這樣畫面上不會留下已死亡的敵人。
            Die();
            if (PlayerController.Instance != null) PlayerController.Instance.AddExperience(experienceReward);
        }
        return applied;
    }
    public float Heal(float amount)
    {
        if (IsDead || amount <= 0) return 0;
        float applied = Mathf.Min(maxHealth - health, amount);
        health += applied;
        if (applied > 0) NotifyHealthChanged();
        return applied;
    }
    public void SetMaxHealth(float amount, bool restore = false)
    {
        maxHealth = Mathf.Max(1, amount);
        health = restore ? maxHealth : Mathf.Min(health, maxHealth);
        NotifyHealthChanged();
        if (IsDead) Die();
    }
    public void RestoreFullHealth() { health = Mathf.Max(1, maxHealth); NotifyHealthChanged(); }
    private void Die()
    {
        if (poolOwner != null) poolOwner.Release(this);
        else Destroy(gameObject);
    }

    private EnemyController CreateEnemy()
    {
        if (created >= maximumPoolSize) return null;
        EnemyController enemy = Instantiate(enemyPrefab, transform);
        enemy.isSpawner = false;
        enemy.poolOwner = this;
        enemy.gameObject.SetActive(false);
        created++;
        return enemy;
    }
    public EnemyController Spawn(Vector2 position)
    {
        if (!isSpawner) return null;
        EnemyController enemy = available.Count > 0 ? available.Dequeue() : CreateEnemy();
        if (enemy == null) return null;
        enemy.transform.position = position;
        enemy.transform.rotation = Quaternion.identity;
        enemy.RestoreFullHealth();
        if (enemy.body != null) { enemy.body.velocity = Vector2.zero; enemy.body.angularVelocity = 0; }
        active.Add(enemy);
        enemy.gameObject.SetActive(true);
        return enemy;
    }
    private void Release(EnemyController enemy)
    {
        if (!active.Remove(enemy)) return;
        if (enemy.body != null) { enemy.body.velocity = Vector2.zero; enemy.body.angularVelocity = 0; }
        enemy.gameObject.SetActive(false);
        available.Enqueue(enemy);
    }
}
