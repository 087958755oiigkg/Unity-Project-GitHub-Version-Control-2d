using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// 編輯器工具：選單 Tools > Level Up > 建立升級三選一
// 一次完成：八份獎勵 SO、中文字型、Panel_LevelUp 與三張卡片、控制器接線、EventSystem、等級文字。
public static class LevelUpSetupMenu
{
    private const string Root = "Assets/LevelUp";
    private const string RewardFolder = Root + "/Rewards";
    private const string FontFile = Root + "/Fonts/NotoSansTC-Bold.otf";
    private const string FontAssetPath = Root + "/Fonts/NotoSansTC-Bold SDF.asset";

    // 課程投影片第 17、18 頁的八份獎勵資料。
    private static readonly (string file, string title, UpgradeStat stat, float delta)[] RewardDefs =
    {
        ("Reward_MaxHealth", "生命強化", UpgradeStat.MaxHealth, 20f),
        ("Reward_Heal", "立即回血", UpgradeStat.Heal, 30f),
        ("Reward_MoveSpeed", "移速強化", UpgradeStat.MoveSpeed, 0.5f),
        ("Reward_Damage", "傷害強化", UpgradeStat.Damage, 5f),
        ("Reward_AttackSpeed", "攻速強化", UpgradeStat.AttackSpeed, 10f),
        ("Reward_AttackRange", "射程強化", UpgradeStat.AttackRange, 1f),
        ("Reward_ProjectileSpeed", "彈速強化", UpgradeStat.ProjectileSpeed, 10f),
        ("Reward_ProjectileLifetime", "持續強化", UpgradeStat.ProjectileLifetime, 10f),
    };

    private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.7f);
    private static readonly Color CardColor = new Color(0.16f, 0.18f, 0.24f, 1f);
    private static readonly Color CardHighlight = new Color(0.30f, 0.36f, 0.50f, 1f);
    private static readonly Color AccentColor = new Color(1f, 0.85f, 0.3f, 1f);

    [MenuItem("Tools/Level Up/建立升級三選一")]
    private static void CreateLevelUpUi()
    {
        if (Resources.Load<TMP_Settings>("TMP Settings") == null)
        {
            EditorUtility.DisplayDialog("Level Up", "請先匯入 TMP Essentials：Window > TextMeshPro > Import TMP Essential Resources。", "OK");
            return;
        }

        PlayerController player = Object.FindObjectOfType<PlayerController>(true);
        if (player == null)
        {
            EditorUtility.DisplayDialog("Level Up", "場景中找不到 PlayerController。", "OK");
            return;
        }

        LevelUpRewardController existing = Object.FindObjectOfType<LevelUpRewardController>(true);
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            EditorUtility.DisplayDialog("Level Up", "場景中已經有升級控制器：" + existing.name + "\n要重建請先刪除 Panel_LevelUp、LevelText 與該控制器。", "OK");
            return;
        }

        List<UpgradeReward> rewards = CreateRewardAssets();
        TMP_FontAsset font = GetOrCreateChineseFont();
        Canvas canvas = FindOrCreateHudCanvas();
        EnsureEventSystem();

        // ---- 面板 ----
        GameObject panel = NewUi("Panel_LevelUp", canvas.transform);
        Stretch((RectTransform)panel.transform);
        Image panelImage = panel.AddComponent<Image>();
        panelImage.color = PanelColor; // 擋住後方點擊

        TMP_Text header = NewText("Text_Title", panel.transform, font, "升級！選擇一項強化", 48, AccentColor);
        Place(header.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(900, 80));

        var cards = new UpgradeRewardCard[3];
        for (int i = 0; i < 3; i++)
        {
            cards[i] = CreateCard(panel.transform, i, font);
            Place((RectTransform)cards[i].transform, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 360, -10), new Vector2(320, 300));
        }

        TMP_Text pending = NewText("Text_Pending", panel.transform, font, "剩餘升級選擇：1", 28, Color.white);
        Place(pending.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -220), new Vector2(600, 50));

        // ---- 控制器（放在 Canvas 上，不能在面板裡）----
        LevelUpRewardController controller = Undo.AddComponent<LevelUpRewardController>(canvas.gameObject);
        var so = new SerializedObject(controller);
        so.FindProperty("player").objectReferenceValue = player;
        so.FindProperty("levelUpPanel").objectReferenceValue = panel;
        so.FindProperty("pendingCountText").objectReferenceValue = pending;
        SerializedProperty cardsProp = so.FindProperty("choiceCards");
        cardsProp.arraySize = 3;
        for (int i = 0; i < 3; i++) cardsProp.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
        SerializedProperty rewardsProp = so.FindProperty("rewards");
        rewardsProp.arraySize = rewards.Count;
        for (int i = 0; i < rewards.Count; i++) rewardsProp.GetArrayElementAtIndex(i).objectReferenceValue = rewards[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        // ---- 等級文字（左上角血條下方）----
        TMP_Text levelText = NewText("LevelText", canvas.transform, font, "Lv.1  EXP 0 / 5", 26, Color.white);
        RectTransform lr = levelText.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(0, 1);
        lr.pivot = new Vector2(0, 1);
        lr.anchoredPosition = new Vector2(24, -64);
        lr.sizeDelta = new Vector2(400, 36);
        levelText.alignment = TextAlignmentOptions.Left;
        levelText.gameObject.AddComponent<PlayerLevelPresenter>();

        panel.transform.SetAsLastSibling(); // 面板畫在所有 HUD 之上
        panel.SetActive(false);

        Selection.activeGameObject = canvas.gameObject;
        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        EditorUtility.DisplayDialog("Level Up",
            $"已建立升級三選一（獎勵池 {rewards.Count} 項）。\n\n測試：Play 後在 Hierarchy 選 {canvas.name}，" +
            "在 LevelUpRewardController 右上角 ⋮ 選「課堂測試：提升一級」。\n\n記得 Ctrl+S 儲存場景。", "OK");
    }

    private static UpgradeRewardCard CreateCard(Transform parent, int index, TMP_FontAsset font)
    {
        GameObject go = NewUi("Area_BonusCard" + (index + 1), parent);
        Image bg = go.AddComponent<Image>();
        bg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        bg.type = Image.Type.Sliced;
        bg.color = Color.white;
        Button button = go.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = CardColor;
        colors.highlightedColor = CardHighlight;
        colors.selectedColor = CardColor;
        colors.pressedColor = AccentColor;
        colors.disabledColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);
        button.colors = colors;

        GameObject iconGo = NewUi("Img_Icon", go.transform);
        Image icon = iconGo.AddComponent<Image>();
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        Place((RectTransform)iconGo.transform, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(96, 96));

        TMP_Text text = NewText("Text_Effort", go.transform, font, "獎勵名稱\n效果說明", 28, Color.white);
        RectTransform tr = text.rectTransform;
        tr.anchorMin = new Vector2(0, 0);
        tr.anchorMax = new Vector2(1, 0.6f);
        tr.offsetMin = new Vector2(16, 16);
        tr.offsetMax = new Vector2(-16, 0);
        text.enableWordWrapping = true;

        UpgradeRewardCard card = go.AddComponent<UpgradeRewardCard>();
        var so = new SerializedObject(card);
        so.FindProperty("iconImage").objectReferenceValue = icon;
        so.FindProperty("effortText").objectReferenceValue = text;
        so.ApplyModifiedPropertiesWithoutUndo();
        return card;
    }

    private static List<UpgradeReward> CreateRewardAssets()
    {
        if (!AssetDatabase.IsValidFolder(RewardFolder)) AssetDatabase.CreateFolder(Root, "Rewards");
        var list = new List<UpgradeReward>();
        foreach (var def in RewardDefs)
        {
            string path = $"{RewardFolder}/{def.file}.asset";
            var reward = AssetDatabase.LoadAssetAtPath<StatUpgradeReward>(path);
            if (reward == null)
            {
                reward = ScriptableObject.CreateInstance<StatUpgradeReward>();
                var so = new SerializedObject(reward);
                so.FindProperty("title").stringValue = def.title;
                so.FindProperty("stat").enumValueIndex = (int)def.stat;
                so.FindProperty("delta").floatValue = def.delta;
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(reward, path);
            }
            list.Add(reward);
        }
        AssetDatabase.SaveAssets();
        return list;
    }

    // 用 Noto Sans TC 建立動態 TMP 字型（用到的中文字會自動加進字型圖集），並加入全域 Fallback。
    private static TMP_FontAsset GetOrCreateChineseFont()
    {
        var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (fontAsset == null)
        {
            Font source = AssetDatabase.LoadAssetAtPath<Font>(FontFile);
            if (source == null)
            {
                Debug.LogWarning("找不到中文字型 " + FontFile + "，卡片會使用 TMP 預設字型（中文可能顯示為方框）。");
                return TMP_Settings.defaultFontAsset;
            }
            fontAsset = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            fontAsset.name = "NotoSansTC-Bold SDF";
            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
            fontAsset.atlasTextures[0].name = fontAsset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
            fontAsset.material.name = fontAsset.name + " Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            AssetDatabase.SaveAssets();
        }

        List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
        if (fallbacks != null && !fallbacks.Contains(fontAsset))
        {
            fallbacks.Add(fontAsset);
            EditorUtility.SetDirty(TMP_Settings.instance);
            AssetDatabase.SaveAssets();
        }
        return fontAsset;
    }

    private static Canvas FindOrCreateHudCanvas()
    {
        PlayerHealthPresenter hud = Object.FindObjectOfType<PlayerHealthPresenter>(true);
        if (hud != null)
        {
            Canvas root = hud.GetComponentInParent<Canvas>(true);
            if (root != null) return root.rootCanvas;
        }
        foreach (Canvas c in Object.FindObjectsOfType<Canvas>(true))
            if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) return c;

        GameObject go = new GameObject("HUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(go, "Create HUD Canvas");
        go.transform.localScale = Vector3.one;
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    private static void EnsureEventSystem()
    {
        // 按鈕需要 Canvas 上的 GraphicRaycaster 與場景中的 EventSystem 才能點擊。
        foreach (Canvas c in Object.FindObjectsOfType<Canvas>(true))
            if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.GetComponent<GraphicRaycaster>() == null)
                Undo.AddComponent<GraphicRaycaster>(c.gameObject);

        if (Object.FindObjectOfType<EventSystem>(true) != null) return;
        GameObject es = new GameObject("EventSystem", typeof(EventSystem));
        Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    private static GameObject NewUi(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        return go;
    }

    private static TMP_Text NewText(string name, Transform parent, TMP_FontAsset font, string content, float size, Color color)
    {
        GameObject go = NewUi(name, parent);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
