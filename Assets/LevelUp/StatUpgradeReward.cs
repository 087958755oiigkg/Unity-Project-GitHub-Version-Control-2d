using UnityEngine;

public enum UpgradeStat
{
    MaxHealth, Heal, Damage, MoveSpeed, AttackSpeed,
    AttackRange, ProjectileSpeed, ProjectileLifetime
}

[CreateAssetMenu(menuName = "Survivor/Rewards/Stat Upgrade", fileName = "StatReward")]
public sealed class StatUpgradeReward : UpgradeReward
{
    [SerializeField] private UpgradeStat stat;
    [SerializeField, Min(0f), Tooltip("固定增量，百分比類填 10 代表 10%。")]
    private float delta = 1f;

    public override string Description
    {
        get
        {
            switch (stat)
            {
                case UpgradeStat.MaxHealth: return $"最大生命與目前生命 +{delta:0.##}";
                case UpgradeStat.Heal: return $"恢復 {delta:0.##} 生命";
                case UpgradeStat.Damage: return $"投射物傷害 +{delta:0.##}";
                case UpgradeStat.MoveSpeed: return $"移動速度 +{delta:0.##}";
                case UpgradeStat.AttackSpeed: return $"攻擊間隔 -{delta:0.##}%";
                case UpgradeStat.AttackRange: return $"攻擊射程 +{delta:0.##}";
                case UpgradeStat.ProjectileSpeed: return $"投射物速度 +{delta:0.##}%";
                case UpgradeStat.ProjectileLifetime: return $"投射物存活時間 +{delta:0.##}%";
                default: return string.Empty;
            }
        }
    }

    public override bool CanApply(PlayerUpgradeStats stats)
    {
        if (!base.CanApply(stats) || delta <= 0f) return false;
        if (stat == UpgradeStat.Heal) return stats.CanHeal;
        if (stat == UpgradeStat.AttackSpeed)
        {
            return delta < 100f && stats.CanIncreaseAttackSpeed;
        }
        return true;
    }

    public override bool TryApply(PlayerUpgradeStats stats)
    {
        if (!CanApply(stats)) return false;
        switch (stat)
        {
            case UpgradeStat.MaxHealth: stats.IncreaseMaxHealth(delta); break;
            case UpgradeStat.Heal: stats.RestoreHealth(delta); break;
            case UpgradeStat.Damage: stats.IncreaseDamage(delta); break;
            case UpgradeStat.MoveSpeed: stats.IncreaseMoveSpeed(delta); break;
            case UpgradeStat.AttackSpeed: stats.IncreaseAttackSpeed(delta); break;
            case UpgradeStat.AttackRange: stats.IncreaseRange(delta); break;
            case UpgradeStat.ProjectileSpeed: stats.IncreaseProjectileSpeed(delta); break;
            case UpgradeStat.ProjectileLifetime: stats.IncreaseProjectileLifetime(delta); break;
            default: return false;
        }
        return true;
    }
}

