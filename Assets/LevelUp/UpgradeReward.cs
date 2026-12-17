using UnityEngine;

public abstract class UpgradeReward : ScriptableObject
{
    [SerializeField, Tooltip("顯示在升級按鈕上的獎勵名稱。")]
    private string title;

    [SerializeField, Tooltip("顯示在升級卡片 Img_Icon 上的圖示。可留空。")]
    private Sprite icon;

    public string Title => string.IsNullOrWhiteSpace(title) ? name : title;
    public Sprite Icon => icon;
    public abstract string Description { get; }

    public virtual bool CanApply(PlayerUpgradeStats stats) => stats != null;
    public abstract bool TryApply(PlayerUpgradeStats stats);
}

