using UnityEngine;

// 角色屬性強化的統一入口（改寫自課程版，PlayerUnit / PlayerMovement 改為 PlayerController）。
// PlayerController 會在 Awake 自動加上此元件，也可以手動加到 Player 上。
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerController))]
public sealed class PlayerUpgradeStats : MonoBehaviour
{
    private PlayerController player;

    public float DamageBonus { get; private set; }
    public float RangeBonus { get; private set; }
    public float AttackIntervalMultiplier { get; private set; } = 1f;
    public float ProjectileSpeedMultiplier { get; private set; } = 1f;
    public float ProjectileLifetimeMultiplier { get; private set; } = 1f;
    public bool CanHeal => Player != null && !Player.IsDead && Player.CurrentHealth < Player.MaxHealth;
    public bool CanIncreaseAttackSpeed => AttackIntervalMultiplier > 0.01f;

    private PlayerController Player
    {
        get
        {
            if (player == null) player = GetComponent<PlayerController>();
            return player;
        }
    }

    private void Awake()
    {
        player = GetComponent<PlayerController>();
    }

    public void IncreaseMaxHealth(float delta)
    {
        Player.SetMaxHealth(Player.MaxHealth + delta);
        Player.Heal(delta);
    }

    public void RestoreHealth(float delta) => Player.Heal(delta);
    public void IncreaseDamage(float delta) => DamageBonus += delta;
    public void IncreaseMoveSpeed(float delta) => Player.SetMoveSpeed(Player.MoveSpeed + delta);
    public void IncreaseRange(float delta) => RangeBonus += delta;

    public void IncreaseAttackSpeed(float percent)
    {
        AttackIntervalMultiplier = Mathf.Max(0.01f,
            AttackIntervalMultiplier * (1f - percent / 100f));
    }

    public void IncreaseProjectileSpeed(float percent)
    {
        ProjectileSpeedMultiplier *= 1f + percent / 100f;
    }

    public void IncreaseProjectileLifetime(float percent)
    {
        ProjectileLifetimeMultiplier *= 1f + percent / 100f;
    }
}
