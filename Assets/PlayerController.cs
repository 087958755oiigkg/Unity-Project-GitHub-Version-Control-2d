using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class PlayerController : MonoBehaviour
{
    public static PlayerController Instance { get; private set; }
    [Header("角色")]
    [SerializeField, Min(1)] private float maxHealth = 100;
    [SerializeField, Min(0)] private float moveSpeed = 5;
    [Header("動畫")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private AnimationClip idleClip, runClip;
    [SerializeField] private string idleSourceClipName = "PlayerIdle", runSourceClipName = "PlayerRun";
    [SerializeField] private string idleStatePath = "Base Layer.idle";
    [SerializeField] private string runStatePath = "Base Layer.run";
    [SerializeField] private bool spriteFacesRightByDefault = true;
    [SerializeField, Min(0)] private float movementThreshold = .05f;
    [SerializeField, Min(0)] private float facingThreshold = .05f;
    [Header("自動攻擊 / 武器槽")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField, Min(0)] private float projectileDamage = 10;
    [SerializeField, Min(.01f)] private float projectileLifetime = 5;
    [SerializeField, Min(.1f)] private float projectileSpeed = 10;
    [SerializeField, Min(0)] private float attackRange = 10;
    [SerializeField, Min(.01f)] private float attackInterval = .5f;
    [SerializeField, Min(1)] private int weaponSlotCount = 1;
    [SerializeField, Min(0)] private float slotRadius = 1.5f;
    [SerializeField] private float startAngle = 90;
    [SerializeField] private bool clockwise = true;

    private Rigidbody2D body;
    private Vector2 input;
    private float health, nextAttackTime;
    private AnimatorOverrideController overrideController;
    private int idleStateHash, runStateHash, currentStateHash = -1;
    private bool animationReady;
    public bool IsDead => health <= 0;
    public float CurrentHealth => health;
    public float MaxHealth => maxHealth;
    public float HealthNormalized => maxHealth > 0 ? health / maxHealth : 0;
    // 血量 UI 監聽此事件：參數為 (目前血量, 最大血量)。
    public event System.Action<float, float> HealthChanged;
    private void NotifyHealthChanged() { HealthChanged?.Invoke(health, maxHealth); }

    // 升級三選一：經驗值 / 等級 / 強化數值。
    private PlayerExperience experience;
    private PlayerUpgradeStats upgradeStats;
    public event System.Action<PlayerController> Died;
    public event System.Action<int> LevelChanged;
    public int Level => experience != null ? experience.Level : 1;
    public PlayerExperience Experience => experience;
    public PlayerUpgradeStats UpgradeStats => upgradeStats;
    public float MoveSpeed => moveSpeed;
    public void SetMoveSpeed(float value) { moveSpeed = Mathf.Max(0, value); }
    public void AddExperience(int amount) { if (!IsDead && experience != null) experience.AddExperience(amount); }
    private void ForwardLevelChanged(int level) { LevelChanged?.Invoke(level); }

    // 武器實際數值 = 基礎值 + 升級加成（新發射的投射物才會套用）。
    private float EffectiveAttackInterval => Mathf.Max(.01f, attackInterval * (upgradeStats != null ? upgradeStats.AttackIntervalMultiplier : 1));
    private float EffectiveAttackRange => attackRange + (upgradeStats != null ? upgradeStats.RangeBonus : 0);
    private float EffectiveDamage => projectileDamage + (upgradeStats != null ? upgradeStats.DamageBonus : 0);
    private float EffectiveProjectileSpeed => projectileSpeed * (upgradeStats != null ? upgradeStats.ProjectileSpeedMultiplier : 1);
    private float EffectiveProjectileLifetime => Mathf.Max(.01f, projectileLifetime * (upgradeStats != null ? upgradeStats.ProjectileLifetimeMultiplier : 1));

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        body = GetComponent<Rigidbody2D>();
        body.constraints |= RigidbodyConstraints2D.FreezeRotation;
        health = Mathf.Max(1, maxHealth);
        // 沒有手動加元件時自動補上，場景不需要另外接線。
        experience = GetComponent<PlayerExperience>();
        if (experience == null) experience = gameObject.AddComponent<PlayerExperience>();
        experience.LevelUp += ForwardLevelChanged;
        upgradeStats = GetComponent<PlayerUpgradeStats>();
        if (upgradeStats == null) upgradeStats = gameObject.AddComponent<PlayerUpgradeStats>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        SetupAnimation();
    }
    private void SetupAnimation()
    {
        if (animator == null || spriteRenderer == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogWarning("主角動畫尚未指定 Animator / SpriteRenderer / Controller。", this);
            return;
        }

        // 優先符合 Foxy.ase 的小寫 State，也相容舊專案的 PlayerIdle / PlayerRun。
        idleStateHash = FindStateHash("Base Layer.idle", idleStatePath, "Base Layer.PlayerIdle", "Base Layer.Idle");
        runStateHash = FindStateHash("Base Layer.run", runStatePath, "Base Layer.PlayerRun", "Base Layer.Run");
        if (idleStateHash == 0 || runStateHash == 0)
        {
            Debug.LogError("主角 Animator 找不到 idle / run State，請檢查 Animator Controller。", this);
            return;
        }

        // Foxy.ase 已內建動畫時，直接使用其 Motion，不強制要求額外的 Clip。
        if (idleClip != null || runClip != null)
        {
            overrideController = new AnimatorOverrideController(animator.runtimeAnimatorController);
            var clips = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrideController.GetOverrides(clips);
            for (int i = 0; i < clips.Count; i++)
            {
                AnimationClip original = clips[i].Key;
                if (original == null) continue;
                bool isIdle = original.name == idleSourceClipName || original.name == "idle";
                bool isRun = original.name == runSourceClipName || original.name == "run";
                if (isIdle && idleClip != null)
                    clips[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, idleClip);
                else if (isRun && runClip != null)
                    clips[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, runClip);
            }
            overrideController.ApplyOverrides(clips);
            animator.runtimeAnimatorController = overrideController;
        }
        animationReady = true;
        spriteRenderer.flipX = !spriteFacesRightByDefault;
        PlayAnimation(idleStateHash);
    }

    private int FindStateHash(params string[] paths)
    {
        foreach (string path in paths)
        {
            if (string.IsNullOrEmpty(path)) continue;
            int hash = Animator.StringToHash(path);
            if (animator.HasState(0, hash)) return hash;
        }
        return 0;
    }

    private void PlayAnimation(int stateHash)
    {
        if (!animationReady || currentStateHash == stateHash) return;
        animator.Play(stateHash, 0, 0f);
        currentStateHash = stateHash;
    }

    private void Update()
    {
        // 升級選單暫停時（timeScale = 0）不讀輸入、不射擊。
        if (IsDead || Time.timeScale <= 0) { input = Vector2.zero; return; }
        Keyboard keyboard = Keyboard.current;
        input = Vector2.zero;
        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed) input.y++;
            if (keyboard.sKey.isPressed) input.y--;
            if (keyboard.aKey.isPressed) input.x--;
            if (keyboard.dKey.isPressed) input.x++;
        }
        input = Vector2.ClampMagnitude(input, 1);
        if (Time.time >= nextAttackTime)
        {
            EnemyController target = FindNearestEnemy();
            if (target != null) { Fire(target); nextAttackTime = Time.time + EffectiveAttackInterval; }
        }
    }
    private void FixedUpdate() { if (body != null) body.velocity = IsDead ? Vector2.zero : input * moveSpeed; }
    private void LateUpdate()
    {
        if (body == null) return;
        Vector2 velocity = body.velocity;
        PlayAnimation(velocity.sqrMagnitude > movementThreshold * movementThreshold ? runStateHash : idleStateHash);
        if (spriteRenderer != null && Mathf.Abs(velocity.x) > facingThreshold)
            spriteRenderer.flipX = spriteFacesRightByDefault ? velocity.x < 0 : velocity.x > 0;
    }
    private EnemyController FindNearestEnemy()
    {
        EnemyController nearest = null;
        float range = EffectiveAttackRange;
        float best = range * range;
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(transform.position, range))
        {
            EnemyController enemy = hit.GetComponentInParent<EnemyController>();
            if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy) continue;
            float dist = ((Vector2)(enemy.transform.position - transform.position)).sqrMagnitude;
            if (dist < best) { best = dist; nearest = enemy; }
        }
        return nearest;
    }
    private void Fire(EnemyController target)
    {
        if (projectilePrefab == null) return;
        int count = Mathf.Max(1, weaponSlotCount);
        for (int i = 0; i < count; i++)
        {
            float angle = (startAngle + i * 360f / count * (clockwise ? -1 : 1)) * Mathf.Deg2Rad;
            Vector2 origin = (Vector2)transform.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * slotRadius;
            Vector2 direction = (Vector2)target.transform.position - origin;
            if (direction.sqrMagnitude < .0001f) continue;
            direction.Normalize();
            float rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            GameObject obj = Instantiate(projectilePrefab, origin, Quaternion.Euler(0, 0, rotation));
            obj.SetActive(true);
            PlayerProjectile shot = obj.GetComponent<PlayerProjectile>();
            if (shot == null) shot = obj.AddComponent<PlayerProjectile>();
            shot.Initialize(EffectiveDamage, EffectiveProjectileLifetime);
            Rigidbody2D projectileBody = obj.GetComponent<Rigidbody2D>();
            if (projectileBody != null) projectileBody.velocity = direction * EffectiveProjectileSpeed;
            else { Debug.LogError("投射物需要 Rigidbody2D", obj); Destroy(obj); }
        }
    }
    public float TakeDamage(float amount)
    {
        if (amount <= 0 || IsDead) return 0;
        float applied = Mathf.Min(health, amount);
        health -= applied;
        if (applied > 0) NotifyHealthChanged();
        if (IsDead) { input = Vector2.zero; if (body != null) body.velocity = Vector2.zero; Debug.Log("玩家死亡", this); Died?.Invoke(this); }
        return applied;
    }
    public float Heal(float amount)
    {
        if (amount <= 0 || IsDead) return 0;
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
    }
    public void RestoreFullHealth() { health = Mathf.Max(1, maxHealth); NotifyHealthChanged(); }
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (experience != null) experience.LevelUp -= ForwardLevelChanged;
        if (overrideController != null) Destroy(overrideController);
    }
    private void OnDrawGizmosSelected() { Gizmos.DrawWireSphere(transform.position, Application.isPlaying ? EffectiveAttackRange : attackRange); }
}

// 輔助類別與主角控制器放在同一份檔案，不需要另外建立腳本。
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class PlayerProjectile : MonoBehaviour
{
    private float damage = 10, remainingLifetime = 5;
    private bool terminated;
    public void Initialize(float amount, float lifetime)
    {
        damage = amount;
        remainingLifetime = lifetime;
        terminated = false;
    }
    private void Update()
    {
        if (terminated) return;
        remainingLifetime -= Time.deltaTime;
        if (remainingLifetime <= 0) Terminate();
    }
    private void OnTriggerEnter2D(Collider2D other) { Hit(other); }
    private void OnCollisionEnter2D(Collision2D collision) { Hit(collision.collider); }
    private void Hit(Collider2D collider)
    {
        if (terminated || collider == null) return;
        EnemyController enemy = collider.GetComponentInParent<EnemyController>();
        if (enemy != null && enemy.TakeDamage(damage) > 0) Terminate();
    }
    private void Terminate() { if (terminated) return; terminated = true; Destroy(gameObject); }
}
