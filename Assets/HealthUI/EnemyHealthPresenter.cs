using UnityEngine;

// 掛在敵人樣板（EnemySpawner 的 Enemy Prefab）上，監聽 EnemyController.HealthChanged。
// 敵人從物件池再次生成時，OnEnable 會重新讀取血量，所以會顯示滿血。
[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyController))]
public sealed class EnemyHealthPresenter : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private HealthBarView healthBarView;

    private EnemyController enemy;

    private void Awake()
    {
        enemy = GetComponent<EnemyController>();

        if (enemy.IsSpawner)
        {
            // 生成器本身不是敵人，不顯示血條。
            if (healthBarView != null) healthBarView.gameObject.SetActive(false);
            enabled = false;
            return;
        }

        if (healthBarView == null) healthBarView = GetComponentInChildren<HealthBarView>(true);
        if (healthBarView == null)
        {
            Debug.LogError("敵人血量 UI 找不到 HealthBarView。", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        if (enemy == null || healthBarView == null) return;
        enemy.HealthChanged += HandleHealthChanged;
        Refresh();
    }

    // 保險：若 OnEnable 比 EnemyController.Awake 早執行，這裡再同步一次。
    private void Start() { Refresh(); }

    private void OnDisable()
    {
        if (enemy != null) enemy.HealthChanged -= HandleHealthChanged;
    }

    private void Refresh()
    {
        if (enemy != null && healthBarView != null)
            HandleHealthChanged(enemy.CurrentHealth, enemy.MaxHealth);
    }

    private void HandleHealthChanged(float currentHealth, float maxHealth)
    {
        healthBarView.SetHealth(currentHealth, maxHealth);
    }
}
