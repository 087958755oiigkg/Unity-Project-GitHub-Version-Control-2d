using TMPro;
using UnityEngine;

// 在 HUD 顯示「Lv.2  EXP 3 / 6」。PlayerExperience 沒有經驗值變更事件，所以只在數值改變時更新文字。
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public sealed class PlayerLevelPresenter : MonoBehaviour
{
    [SerializeField, Tooltip("留空時自動使用 PlayerController.Instance。")]
    private PlayerController player;

    private TMP_Text label;
    private int shownLevel = -1, shownExp = -1, shownRequired = -1;

    private void Awake() { label = GetComponent<TMP_Text>(); }

    private void Update()
    {
        if (player == null) player = PlayerController.Instance;
        if (player == null || player.Experience == null) return;
        PlayerExperience exp = player.Experience;
        if (exp.Level == shownLevel && exp.CurrentExperience == shownExp && exp.RequiredExperience == shownRequired) return;
        shownLevel = exp.Level;
        shownExp = exp.CurrentExperience;
        shownRequired = exp.RequiredExperience;
        label.text = $"Lv.{shownLevel}  EXP {shownExp} / {shownRequired}";
    }
}
