using UnityEngine;

// 監聽 PlayerController.HealthChanged，更新畫面左上角的玩家血條。
[DisallowMultipleComponent]
[RequireComponent(typeof(HealthBarView))]
public sealed class PlayerHealthPresenter : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerController player;
    [SerializeField] private HealthBarView healthBarView;

    private PlayerController subscribedPlayer;

    private void Awake()
    {
        if (healthBarView == null) healthBarView = GetComponent<HealthBarView>();
    }

    private void OnEnable() { TryBind(); }

    private void Start()
    {
        TryBind();
        if (subscribedPlayer == null)
            Debug.LogError("玩家血量 UI 找不到 PlayerController，請在 Inspector 指定 Player。", this);
    }

    private void OnDisable() { Unbind(); }

    private void Unbind()
    {
        if (subscribedPlayer == null) return;
        subscribedPlayer.HealthChanged -= HandleHealthChanged;
        subscribedPlayer = null;
    }

    private void TryBind()
    {
        if (healthBarView == null) return;
        if (player == null) player = PlayerController.Instance;
        if (player == null) return;

        if (subscribedPlayer != player)
        {
            Unbind();
            subscribedPlayer = player;
            subscribedPlayer.HealthChanged += HandleHealthChanged;
        }

        HandleHealthChanged(subscribedPlayer.CurrentHealth, subscribedPlayer.MaxHealth);
    }

    private void HandleHealthChanged(float currentHealth, float maxHealth)
    {
        healthBarView.SetHealth(currentHealth, maxHealth);
    }
}
