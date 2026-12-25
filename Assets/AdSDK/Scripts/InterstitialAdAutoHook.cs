using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ConveyorSort;

/// <summary>
/// 插屏广告自动钩子（只新增本文件，不改动任何现有脚本/场景）：
/// 1. 游戏胜利（GameEvents.LevelWin）播放插屏广告
/// 2. 游戏失败（GameEvents.LevelFail）播放插屏广告
/// 3. 点击设置按钮时播放插屏广告
///    - 自动按名称匹配场景中的设置按钮（默认关键字：设置 / Setting / Settings / Gear）
///    - 也可在 Inspector 手动拖入 settingButtons，或把 OnSettingButtonClicked 绑到 Button.onClick
///
/// 运行方式：放入 Assets 后自动创建常驻对象并生效；
/// 如需调整参数，可手动把本脚本挂到场景任意物体上（不会重复创建）。
/// </summary>
[DisallowMultipleComponent]
public class InterstitialAdAutoHook : MonoBehaviour
{
    private static bool _runtimeCreated;

    [Header("触发开关")]
    public bool showOnWin = true;
    public bool showOnFail = true;
    public bool showOnSettingClick = true;

    [Header("触发延时（秒，真实时间，不受 timeScale 影响）")]
    [Range(0f, 5f)]
    public float showDelay = 0f;

    [Header("本地防抖间隔（秒）；抖音平台另有启动 15s / 两次间隔 30s 的频控")]
    public float minIntervalSeconds = 0.5f;

    [Header("手动指定设置按钮（可选，留空则自动按名称查找）")]
    public List<Button> settingButtons = new List<Button>();

    [Header("自动匹配设置按钮的关键字（不区分大小写）")]
    public string[] settingNameKeywords = { "设置", "Setting", "Settings", "Gear" };

    [Header("是否持续扫描动态生成的设置按钮")]
    public bool autoScanDynamicButtons = true;

    private readonly HashSet<Button> _boundButtons = new HashSet<Button>();
    private float _lastRequestTime = -999f;
    private Coroutine _pendingShow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeFlag()
    {
        _runtimeCreated = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInstall()
    {
        if (_runtimeCreated)
            return;

        // 场景里已经手动挂了本脚本，就不重复创建
        if (FindObjectOfType<InterstitialAdAutoHook>() != null)
        {
            _runtimeCreated = true;
            return;
        }

        var go = new GameObject("[InterstitialAdAutoHook]");
        go.AddComponent<InterstitialAdAutoHook>();
        DontDestroyOnLoad(go);
        _runtimeCreated = true;
    }

    private void OnEnable()
    {
        GameEvents.LevelWin += OnLevelWin;
        GameEvents.LevelFail += OnLevelFail;
        StartCoroutine(ScanButtonsRoutine());
    }

    private void OnDisable()
    {
        GameEvents.LevelWin -= OnLevelWin;
        GameEvents.LevelFail -= OnLevelFail;
        UnbindAllButtons();
    }

    private void OnLevelWin()
    {
        if (showOnWin)
            RequestShowInterstitial("游戏胜利");
    }

    private void OnLevelFail()
    {
        if (showOnFail)
            RequestShowInterstitial("游戏失败");
    }

    /// <summary>供设置按钮 OnClick 直接绑定调用</summary>
    public void OnSettingButtonClicked()
    {
        if (showOnSettingClick)
            RequestShowInterstitial("设置按钮");
    }

    private void RequestShowInterstitial(string reason)
    {
        if (Time.unscaledTime - _lastRequestTime < minIntervalSeconds)
        {
            Debug.Log($"[插屏广告] 触发过于频繁，忽略：{reason}");
            return;
        }

        _lastRequestTime = Time.unscaledTime;

        if (_pendingShow != null)
            StopCoroutine(_pendingShow);

        if (showDelay > 0f)
            _pendingShow = StartCoroutine(ShowAfterDelay(reason));
        else
            ShowNow(reason);
    }

    private IEnumerator ShowAfterDelay(string reason)
    {
        yield return new WaitForSecondsRealtime(showDelay);
        _pendingShow = null;
        ShowNow(reason);
    }

    private void ShowNow(string reason)
    {
        AdManager ad = AdManager.Instance;
        if (ad == null)
        {
            Debug.LogWarning($"[插屏广告] 场景中未找到 AdManager，跳过：{reason}");
            return;
        }

        Debug.Log($"[插屏广告] 触发：{reason}");
        ad.ShowInterstitialAd();
    }

    private IEnumerator ScanButtonsRoutine()
    {
        // 等一帧，确保场景中的 UI 按钮已创建
        yield return null;

        while (true)
        {
            _boundButtons.RemoveWhere(b => b == null);

            if (showOnSettingClick)
            {
                BindButtons(settingButtons);

                if (autoScanDynamicButtons)
                {
                    Button[] allButtons = FindObjectsOfType<Button>(true);
                    for (int i = 0; i < allButtons.Length; i++)
                    {
                        if (IsSettingButton(allButtons[i]))
                            BindButton(allButtons[i]);
                    }
                }
            }

            if (!autoScanDynamicButtons && (settingButtons == null || settingButtons.Count == 0))
                yield break;

            yield return new WaitForSecondsRealtime(1f);
        }
    }

    private bool IsSettingButton(Button button)
    {
        if (button == null || settingNameKeywords == null)
            return false;

        string buttonName = button.gameObject.name;
        for (int i = 0; i < settingNameKeywords.Length; i++)
        {
            string keyword = settingNameKeywords[i];
            if (!string.IsNullOrEmpty(keyword) &&
                buttonName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }

    private void BindButtons(List<Button> buttons)
    {
        if (buttons == null)
            return;

        for (int i = 0; i < buttons.Count; i++)
            BindButton(buttons[i]);
    }

    private void BindButton(Button button)
    {
        if (button == null || _boundButtons.Contains(button))
            return;

        button.onClick.AddListener(OnSettingButtonClicked);
        _boundButtons.Add(button);
        Debug.Log($"[插屏广告] 已绑定设置按钮：{button.name}");
    }

    private void UnbindAllButtons()
    {
        foreach (Button button in _boundButtons)
        {
            if (button != null)
                button.onClick.RemoveListener(OnSettingButtonClicked);
        }
        _boundButtons.Clear();
    }
}
