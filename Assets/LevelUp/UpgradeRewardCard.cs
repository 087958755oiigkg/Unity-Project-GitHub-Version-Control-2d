using UnityEngine;
using UnityEngine.UI;
using TMPro;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class UpgradeRewardCard : MonoBehaviour
{
    [Header("卡片顯示")]
    [SerializeField, Tooltip("卡片的 Img_Icon 圖示元件。")]
    private Image iconImage;

    [SerializeField, Tooltip("卡片的 Text_Effort 文字元件。")]
    private TMP_Text effortText;

    private Button choiceButton;

    public Button ChoiceButton
    {
        get
        {
            if (choiceButton == null)
            {
                choiceButton = GetComponent<Button>();
            }

            return choiceButton;
        }
    }

    public bool IsConfigured =>
        ChoiceButton != null && iconImage != null && effortText != null;

    public void Bind(UpgradeReward reward)
    {
        if (!IsConfigured)
        {
            Debug.LogError("升級卡片缺少 Button、Img_Icon 或 Text_Effort。", this);
            return;
        }

        Sprite sprite = reward != null ? reward.Icon : null;
        iconImage.sprite = sprite;
        iconImage.enabled = sprite != null;
        effortText.text = reward != null
            ? $"{reward.Title}\n{reward.Description}"
            : string.Empty;
        ChoiceButton.interactable = reward != null;
    }
}

