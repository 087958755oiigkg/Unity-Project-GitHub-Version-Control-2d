using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 編輯器工具：選單 Tools > Health UI 一鍵建立玩家 HUD 與敵人頭頂血條。
// 只在 Editor 中使用，不會打包進遊戲。
public static class HealthUISetupMenu
{
    private static readonly Color BackgroundColor = new Color(0.15f, 0.15f, 0.15f, 0.85f);
    private static readonly Color PlayerFillColor = new Color(0.25f, 0.85f, 0.35f, 1f);
    private static readonly Color EnemyFillColor = new Color(0.9f, 0.2f, 0.2f, 1f);

    [MenuItem("Tools/Health UI/1. 建立玩家血條 HUD")]
    private static void CreatePlayerHud()
    {
        PlayerController player = Object.FindObjectOfType<PlayerController>(true);
        if (player == null)
        {
            EditorUtility.DisplayDialog("Health UI", "場景中找不到 PlayerController。", "OK");
            return;
        }

        PlayerHealthPresenter existing = Object.FindObjectOfType<PlayerHealthPresenter>(true);
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            EditorUtility.DisplayDialog("Health UI", "場景中已經有玩家血條：" + existing.name, "OK");
            return;
        }

        // 建立 Screen Space - Overlay Canvas（不重用 World Space Canvas）。
        GameObject canvasObject = new GameObject("HUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Create Player HUD");
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        // 用 new GameObject 建立的 Canvas 可能存成 Scale 0，導致整個 HUD 看不到。
        canvasObject.transform.localScale = Vector3.one;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        Slider slider = CreateSlider("PlayerHealthBar", canvasObject.transform, PlayerFillColor);
        RectTransform rect = (RectTransform)slider.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(24, -24);
        rect.sizeDelta = new Vector2(280, 32);

        TMP_Text text = CreateTextIfTmpReady(slider.transform);

        HealthBarView view = slider.gameObject.AddComponent<HealthBarView>();
        SetReference(view, "healthSlider", slider);
        SetReference(view, "healthText", text);

        PlayerHealthPresenter presenter = slider.gameObject.AddComponent<PlayerHealthPresenter>();
        SetReference(presenter, "player", player);
        SetReference(presenter, "healthBarView", view);

        Finish(slider.gameObject, text == null
            ? "已建立玩家血條。\n\n未顯示數字：專案尚未匯入 TMP Essentials（Window > TextMeshPro > Import TMP Essential Resources）。匯入後刪除 HUDCanvas 再執行一次即可加上數字。"
            : "已建立玩家血條（含數字）。");
    }

    [MenuItem("Tools/Health UI/2. 為敵人樣板加入頭頂血條")]
    private static void CreateEnemyBars()
    {
        int added = 0;
        GameObject last = null;
        foreach (EnemyController enemy in Object.FindObjectsOfType<EnemyController>(true))
        {
            // 生成器物件與已經有血條的敵人跳過。
            if (enemy.IsSpawner || enemy.GetComponent<EnemyHealthPresenter>() != null) continue;
            AddEnemyBar(enemy);
            last = enemy.gameObject;
            added++;
        }

        if (added == 0)
        {
            EditorUtility.DisplayDialog("Health UI", "沒有需要加血條的敵人（找不到 Is Spawner = false 的 EnemyController，或已經加過）。", "OK");
            return;
        }
        Finish(last, $"已為 {added} 個敵人樣板加入頭頂血條。生成器複製出來的敵人都會帶著血條。");
    }

    private static void AddEnemyBar(EnemyController enemy)
    {
        Transform root = enemy.transform;

        GameObject canvasObject = new GameObject("HealthCanvas", typeof(RectTransform), typeof(Canvas));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Add Enemy Health Bar");
        canvasObject.transform.SetParent(root, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        // 讓血條畫在敵人 Sprite 上方。
        SpriteRenderer sprite = enemy.GetComponentInChildren<SpriteRenderer>(true);
        if (sprite != null)
        {
            canvas.sortingLayerID = sprite.sortingLayerID;
            canvas.sortingOrder = sprite.sortingOrder + 10;
        }
        else
        {
            canvas.sortingOrder = 10;
        }

        // 放在 Sprite 頭頂；並抵銷敵人本身的縮放，讓血條在世界中約 1.6 x 0.22 單位。
        Vector3 lossy = root.lossyScale;
        float sx = Mathf.Approximately(lossy.x, 0) ? 1 : Mathf.Abs(lossy.x);
        float sy = Mathf.Approximately(lossy.y, 0) ? 1 : Mathf.Abs(lossy.y);
        RectTransform canvasRect = (RectTransform)canvasObject.transform;
        canvasRect.sizeDelta = new Vector2(160, 22);
        canvasRect.localScale = new Vector3(0.01f / sx, 0.01f / sy, 1f);
        Vector3 localPos = new Vector3(0, 0.85f, 0);
        if (sprite != null)
        {
            Bounds b = sprite.bounds;
            Vector3 worldTop = new Vector3(b.center.x, b.max.y + 0.2f, root.position.z);
            localPos = root.InverseTransformPoint(worldTop);
            localPos.z = 0;
        }
        canvasRect.localPosition = localPos;

        Slider slider = CreateSlider("EnemyHealthBar", canvasObject.transform, EnemyFillColor);
        RectTransform rect = (RectTransform)slider.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        HealthBarView view = slider.gameObject.AddComponent<HealthBarView>();
        SetReference(view, "healthSlider", slider);

        EnemyHealthPresenter presenter = Undo.AddComponent<EnemyHealthPresenter>(enemy.gameObject);
        SetReference(presenter, "healthBarView", view);
    }

    // 用 Unity 內建 Slider 樣式建立，然後移除 Handle、關閉互動與顏色過渡。
    private static Slider CreateSlider(string name, Transform parent, Color fillColor)
    {
        DefaultControls.Resources resources = new DefaultControls.Resources
        {
            standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
            knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
        };
        GameObject go = DefaultControls.CreateSlider(resources);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.layer = LayerMask.NameToLayer("UI");

        Slider slider = go.GetComponent<Slider>();
        Transform handleArea = go.transform.Find("Handle Slide Area");
        if (handleArea != null) Object.DestroyImmediate(handleArea.gameObject);
        slider.handleRect = null;
        slider.direction = Slider.Direction.LeftToRight;
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.wholeNumbers = false;
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.value = 1;

        // Background 與 Fill 撐滿整條，不留預設的上下內縮。
        Transform background = go.transform.Find("Background");
        if (background != null)
        {
            RectTransform bg = (RectTransform)background;
            bg.anchorMin = Vector2.zero;
            bg.anchorMax = Vector2.one;
            bg.offsetMin = bg.offsetMax = Vector2.zero;
            background.GetComponent<Image>().color = BackgroundColor;
        }
        Transform fillArea = go.transform.Find("Fill Area");
        if (fillArea != null)
        {
            RectTransform area = (RectTransform)fillArea;
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(2, 2);
            area.offsetMax = new Vector2(-2, -2);
        }
        if (slider.fillRect != null)
        {
            slider.fillRect.offsetMin = slider.fillRect.offsetMax = Vector2.zero;
            slider.fillRect.sizeDelta = Vector2.zero;
            Image fill = slider.fillRect.GetComponent<Image>();
            fill.color = fillColor;
        }
        return slider;
    }

    private static TMP_Text CreateTextIfTmpReady(Transform parent)
    {
        // 未匯入 TMP Essentials 時不建立文字，避免跳出匯入視窗或缺字型。
        if (Resources.Load<TMP_Settings>("TMP Settings") == null) return null;

        GameObject go = new GameObject("HealthText", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 20;
        text.color = Color.white;
        text.raycastTarget = false;
        text.text = "100 / 100";
        return text;
    }

    private static void SetReference(Object target, string field, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogError($"找不到欄位 {field}（{target.GetType().Name}）", target);
            return;
        }
        prop.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Finish(GameObject select, string message)
    {
        Selection.activeGameObject = select;
        EditorSceneManager.MarkSceneDirty(select.scene);
        EditorUtility.DisplayDialog("Health UI", message + "\n\n記得 Ctrl+S 儲存場景。", "OK");
    }
}
