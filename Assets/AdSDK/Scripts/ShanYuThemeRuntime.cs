using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 山隅静候归鸿 —— 水墨主题运行时收尾（纯新增独立文件，不修改任何原有代码/场景）
/// 1. 在主画布顶部居中显示「山隅静候归鸿」水墨题匾，柔化融入环境、不拦截任何点击。
/// 2. 将运行时动态生成的文本（复活按钮、浮动提示等）统一为古风中文，并统一中文字体，避免乱码方框。
/// 3. 为浅色文字补充描边/阴影并按水墨色系调整复活按钮，保证新 UI 下文字清晰可读。
/// </summary>
[DisallowMultipleComponent]
public class ShanYuThemeRuntime : MonoBehaviour
{
    private const string GameTitle = "山隅静候归鸿";
    private const string BannerResource = "雪落无声闯关600";
    private const string FontResource = "Font/DroidSansFallback";

    private static ShanYuThemeRuntime _instance;
    private Font _chineseFont;
    private Sprite _bannerSprite;
    private GameObject _logoGo;
    private float _scanTimer;
    private readonly HashSet<Text> _processed = new HashSet<Text>();

    // 玩家可见文本：现代口语 -> 古风中文（全部无英文）
    private static readonly string[] TextReplacements =
    {
        "看广告复活|观片续候",
        "复活失败|续候未成",
        "复活成功|归鸿续候",
        "复活次数已用完|续候之机已尽",
        "请重新挑战|请再启山程",
        "智能理货完成|鸿羽归位",
        "已自动分拣|已自动归位",
        "件暂存物品|件暂存之物",
        "智能理货|鸿羽归位",
        "奖励发放异常|鸿羽未至",
        "请重试|请再候",
        "未找到广告管理器|未寻得鸿音",
        "调起异常|鸿音未启",
        "本局复活次数已用完|本程续候之机已尽",
        "暂无广告|暂无鸿音",
        "添加金币|添鸿羽",
        "看广告获得奖励|观片得鸿羽",
        "智勇生存者|静候归鸿客",
        "食神工坊记|山隅静候归鸿",
        "食神工厂记|山隅静候归鸿",
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("[ShanYuThemeRuntime]");
        _instance = go.AddComponent<ShanYuThemeRuntime>();
        DontDestroyOnLoad(go);
        SceneManager.sceneLoaded += OnSceneLoaded;
        _instance.InitResources();
        _instance.RefreshLogo();
        _instance.ApplyThemeToAllTexts();
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _instance = null;
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (_instance == null) return;
        _instance._logoGo = null;
        _instance._processed.Clear();
        _instance.RefreshLogo();
        _instance.ApplyThemeToAllTexts();
    }

    private void InitResources()
    {
        if (_chineseFont == null)
            _chineseFont = Resources.Load<Font>(FontResource);
        if (_bannerSprite == null)
            _bannerSprite = Resources.Load<Sprite>(BannerResource);
    }

    private void Update()
    {
        _scanTimer += Time.unscaledDeltaTime;
        if (_scanTimer < 0.25f) return;
        _scanTimer = 0f;

        if (_logoGo == null || !_logoGo.activeInHierarchy)
            RefreshLogo();

        ApplyThemeToAllTexts();
    }

    /// <summary>在主画布顶部居中放置水墨题匾，不遮挡任何按钮。</summary>
    private void RefreshLogo()
    {
        if (_bannerSprite == null || _logoGo != null) return;

        Canvas mainCanvas = null;
        int bestOrder = int.MinValue;
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas c = canvases[i];
            if (c.isActiveAndEnabled && c.sortingOrder >= bestOrder && c.transform.parent != null)
            {
                bestOrder = c.sortingOrder;
                mainCanvas = c;
            }
        }
        if (mainCanvas == null) return;

        GameObject go = new GameObject("ShanYuTitleLogo", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        go.transform.SetParent(mainCanvas.transform, false);
        go.transform.SetAsLastSibling();

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -18f);
        rt.sizeDelta = new Vector2(320f, 320f);
        rt.localScale = Vector3.one;

        Image img = go.GetComponent<Image>();
        img.sprite = _bannerSprite;
        img.preserveAspect = true;
        img.raycastTarget = false; // 关键：绝不拦截游戏点击

        CanvasGroup cg = go.GetComponent<CanvasGroup>();
        cg.alpha = 0.86f;         // 与山水环境柔和相融
        cg.blocksRaycasts = false;
        cg.interactable = false;

        go.layer = mainCanvas.gameObject.layer;
        _logoGo = go;
        Debug.Log("[山隅静候归鸿] 水墨题匾已显示于画面顶部（不拦截点击）");
    }

    private void ApplyThemeToAllTexts()
    {
        Text[] texts = FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < texts.Length; i++)
        {
            Text t = texts[i];
            if (t == null || !t.isActiveAndEnabled) continue;

            // 侧边栏面板（cebianPanel）保持原版文案与样式，不做古风替换
            if (IsInsideCebianPanel(t.transform))
            {
                string restored = RestoreCebianText(t.text);
                if (!string.Equals(t.text, restored, StringComparison.Ordinal))
                    t.text = restored;
                continue;
            }

            string original = t.text;
            string updated = ReplaceText(original);
            bool changed = !string.Equals(original, updated, StringComparison.Ordinal);
            if (changed)
                t.text = updated;

            // 修复运行时脚本使用 LegacyRuntime/Arial 导致中文显示成方框的问题
            if (_chineseFont != null && (t.font == null || t.font.name == "LegacyRuntime.ttf" || t.font.name == "Arial"))
                t.font = _chineseFont;

            if (!_processed.Contains(t))
            {
                _processed.Add(t);
                EnsureContrast(t);
            }
        }

        // 复活按钮改青玉色，融入水墨主题
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null && buttons[i].name == "Btn_RewardRevive")
            {
                Image bg = buttons[i].GetComponent<Image>();
                if (bg != null && bg.color.g > 0.7f && bg.color.r < 0.4f)
                    bg.color = new Color(0.27f, 0.46f, 0.38f, 1f); // 青玉墨绿
            }
        }
    }

    private static bool IsInsideCebianPanel(Transform t)
    {
        int guard = 0;
        while (t != null && guard++ < 20)
        {
            if (t.name == "cebianPanel") return true;
            t = t.parent;
        }
        return false;
    }

    private static string RestoreCebianText(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        switch (s)
        {
            case "山隅笺": return "侧边栏";
            case "一、轻点抖音主界面山隅小筑": return "1，点击抖音主界面侧边栏图标";
            case "二、寻归鸿同游之处进入": return "2，点击同款小游戏进入";
            case "前往山隅笺": return "前往侧边栏";
            case "入山隅笺": return "进入侧边栏";
            default: return s;
        }
    }

    private static string ReplaceText(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        string result = s;
        for (int i = 0; i < TextReplacements.Length; i++)
        {
            int sep = TextReplacements[i].IndexOf('|');
            string from = TextReplacements[i].Substring(0, sep);
            string to = TextReplacements[i].Substring(sep + 1);
            if (result.Contains(from))
                result = result.Replace(from, to);
        }
        return result;
    }

    private static void EnsureContrast(Text t)
    {
        // 浅色文字加柔和深色阴影，在墨玉/青玉底板上更清晰
        if (t.color.r > 0.75f && t.color.g > 0.75f && t.color.b > 0.75f)
        {
            Shadow sh = t.GetComponent<Shadow>();
            if (sh == null)
            {
                sh = t.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0.05f, 0.09f, 0.11f, 0.85f);
                sh.effectDistance = new Vector2(2f, -2f);
            }
        }
    }
}
