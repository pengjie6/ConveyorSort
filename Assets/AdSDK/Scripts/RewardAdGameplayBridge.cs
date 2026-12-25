using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ConveyorSort;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 激励广告局内奖励桥接（独立新增文件，不修改任何原有脚本与场景）：
///
/// 1. 【看广告复活】（失败面板上自动生成绿色「看广告复活」按钮）：
///    - 收回暂存槽 + 传送带上在途 + 溢出孤儿的所有自由物品（不销毁，保证关卡物品总数守恒、绝不卡关）；
///    - 优先把物品直接喂给正在需要该颜色的 PickUper（完全复刻原生 PickUpingSystem 的拾取逻辑）；
///    - 剩余物品重置计数器后通过 GameEvents.RaiseSendItemsBack 重新送上送带分拣；
///    - 恢复 GameCore 为 Playing 状态、关闭 FailCanvas、重启传送带；
///    - 附带数秒防溢出保护，避免刚复活又被退回的多余物品撑爆。
///
/// 2. 【看广告智能理货】（游戏进行中点击场景中的 jiliBtn）：
///    - 观看激励视频成功后，自动把暂存槽（ItemSump）里当前能被场上拾取机接收的物品一键分拣入库，推进通关；
///    - 屏幕上方弹出文字提示告知结果。
///
/// 自动常驻生效，也可手动挂载到场景物体上调整参数。
/// </summary>
public class RewardAdGameplayBridge : MonoBehaviour
{
    [Header("复活次数限制（每局最多通过广告复活几次，0 表示不限制）")]
    public int maxRevivePerLevel = 3;

    [Header("点击场景中的 jiliBtn 时：非失败状态观看广告发放「智能理货」奖励")]
    public bool hookJiliButton = true;

    [Header("失败后防溢出保护时长（秒）")]
    public float reviveProtectSeconds = 5f;

    private static RewardAdGameplayBridge _instance;

    // 当前关卡缓存
    private ItemSump _itemSump;
    private CountingMachine _countingMachine;
    private List<PickUper> _pickUpers = new List<PickUper>();
    private LevelConfig _levelConfig;
    private ItemSetConfig _itemSet;

    private int _reviveCount;
    private bool _isRewardProcessing;

    // 防溢出保护截止时间（unscaledTime）
    private float _protectUntil;

    // 缓存的反射字段与方法
    private static readonly FieldInfo HolderItemsField =
        typeof(Holder).GetField("_items", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo CounterCurrentAmountField =
        typeof(CountingMachine).GetField("_currentAmount", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo CounterCapacityField =
        typeof(CountingMachine).GetField("_capacity", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo HolderCapacityField =
        typeof(Holder).GetField("_capacity", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly MethodInfo GameCoreSetStateMethod =
        typeof(GameCore).GetMethod("SetState", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo UiFailCanvasField =
        typeof(UISystem).GetField("_failCanvas", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo AdConfirmBtnConfirmField =
        typeof(AdConfirm).GetField("btnConfirm", BindingFlags.Instance | BindingFlags.NonPublic);

    private Font _chineseFont;
    private GameObject _reviveButtonGo;
    private Text _reviveButtonLabel;
    private GameObject _adConfirmPanelGo;

    // 复活物品安全保管队列（隐藏存放，绝不销毁，保证关卡物品守恒；由协程受控放行，防止瞬间回流撑爆暂存槽）
    private Transform _parkRoot;
    private readonly List<Item> _parkedItems = new List<Item>();
    private Coroutine _trickleCoroutine;
    private LevelConfig _trickleLevelToken;
    private bool _isAutoRecovering;
    private int _autoRecoverCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (FindObjectOfType<RewardAdGameplayBridge>() != null)
            return;

        var go = new GameObject("[RewardAdGameplayBridge]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<RewardAdGameplayBridge>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    private void OnEnable()
    {
        GameEvents.LevelInitialized += OnLevelInitialized;
        GameEvents.LevelFail += OnLevelFail;
        GameEvents.LevelWin += OnLevelWinOrClear;
        GameEvents.LevelCleared += OnLevelWinOrClear;
    }

    private void OnDisable()
    {
        GameEvents.LevelInitialized -= OnLevelInitialized;
        GameEvents.LevelFail -= OnLevelFail;
        GameEvents.LevelWin -= OnLevelWinOrClear;
        GameEvents.LevelCleared -= OnLevelWinOrClear;
    }

    private void Start()
    {
        ResolveChineseFont();
        if (hookJiliButton)
            StartCoroutine(HookJiliButtonRoutine());
    }

    private void OnLevelInitialized(
        LevelConfig lvlConfig,
        ItemSump itemSump,
        CountingMachine countingMachine,
        Receiver receiver,
        Conveyor conveyor,
        List<PickUper> pickUpers,
        List<Deck> decks)
    {
        _levelConfig = lvlConfig;
        _itemSump = itemSump;
        _countingMachine = countingMachine;
        _pickUpers = pickUpers != null ? new List<PickUper>(pickUpers) : new List<PickUper>();
        _itemSet = lvlConfig != null ? lvlConfig.ItemSetConfig : null;
        _reviveCount = 0;
        _isRewardProcessing = false;
        _protectUntil = 0f;
        _isAutoRecovering = false;
        _autoRecoverCount = 0;
        StopTrickleFeed();
        _parkedItems.Clear(); // 关卡切换时原物品已由 Factory.ClearLevel 统一回收，这里只清引用

        if (_reviveButtonLabel != null)
            _reviveButtonLabel.text = "看广告复活";
    }

    private void OnLevelWinOrClear()
    {
        _protectUntil = 0f;
        _isRewardProcessing = false;
        _isAutoRecovering = false;
        _autoRecoverCount = 0;
        StopTrickleFeed();
        _parkedItems.Clear();
    }

    private void OnLevelFail()
    {
        // 保护期内发生的二次溢出：做互斥限次的安全回收（只收入保管队列，绝不回灌传送带，杜绝死循环）
        if (Time.unscaledTime < _protectUntil)
        {
            if (!_isAutoRecovering)
                StartCoroutine(RecoverProtectedFailRoutine());
            return;
        }

        // 正常失败：在 FailCanvas 上生成/展示「看广告复活」按钮
        StartCoroutine(ShowReviveButtonDelayed());
    }

    // =========================================================
    // 1. 失败面板「看广告复活」按钮
    // =========================================================

    private IEnumerator ShowReviveButtonDelayed()
    {
        yield return new WaitForSecondsRealtime(0.2f);

        // 若还在保护期内则不弹复活按钮
        if (Time.unscaledTime < _protectUntil)
            yield break;

        GameObject failCanvas = FindFailCanvas();
        if (failCanvas == null)
        {
            Debug.LogWarning("[广告奖励] 未找到 FailCanvas，无法挂载复活按钮");
            yield break;
        }

        if (_reviveButtonGo == null)
            CreateReviveButton(failCanvas.transform);

        if (_reviveButtonGo != null)
        {
            bool canRevive = maxRevivePerLevel <= 0 || _reviveCount < maxRevivePerLevel;
            _reviveButtonGo.SetActive(canRevive);
            _reviveButtonGo.transform.SetAsLastSibling();
        }
    }

    private void CreateReviveButton(Transform parent)
    {
        // 克隆失败面板原有的重试按钮，保留同款按钮底图与缩放
        Button templateBtn = null;
        Button[] buttons = parent.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].name != "Btn_RewardRevive")
            {
                templateBtn = buttons[i];
                break;
            }
        }

        GameObject btnGo;
        if (templateBtn != null)
        {
            btnGo = Instantiate(templateBtn.gameObject, parent, false);
            btnGo.name = "Btn_RewardRevive";

            // 替换全新的 onClick 事件实例，彻底清掉克隆带来的持久化监听（防止误触发重开）
            Button btn = btnGo.GetComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent();

            // 隐藏克隆体里的图标子物体，用干净绿底+文字
            for (int i = 0; i < btnGo.transform.childCount; i++)
                btnGo.transform.GetChild(i).gameObject.SetActive(false);

            Image bgImg = btnGo.GetComponent<Image>();
            if (bgImg != null)
                bgImg.color = new Color(0.22f, 0.8f, 0.38f, 1f);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                // 原重试按钮在 (0,-300) 尺寸 400x200，Board 底部在 y=10，放在中间空档 (0,-75)
                rt.anchoredPosition = new Vector2(0f, -75f);
                rt.sizeDelta = new Vector2(400f, 170f);
                rt.localScale = Vector3.one;
            }

            _reviveButtonLabel = CreateTextOnObject(btnGo.transform, "Label", "看广告复活", 42);
        }
        else
        {
            btnGo = new GameObject("Btn_RewardRevive", typeof(RectTransform), typeof(Canvas), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);
            btnGo.transform.SetAsLastSibling();
            Image bgImg = btnGo.GetComponent<Image>();
            bgImg.color = new Color(0.22f, 0.8f, 0.38f, 1f);
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(400f, 170f);
            rt.anchoredPosition = new Vector2(0f, -75f);
            _reviveButtonLabel = CreateTextOnObject(btnGo.transform, "Label", "看广告复活", 42);
        }

        Button createdBtn = btnGo.GetComponent<Button>();
        createdBtn.onClick.AddListener(OnReviveButtonClicked);

        btnGo.layer = parent.gameObject.layer;
        foreach (Transform child in btnGo.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = parent.gameObject.layer;

        _reviveButtonGo = btnGo;
    }

    private void OnReviveButtonClicked()
    {
        if (_isRewardProcessing)
            return;

        if (maxRevivePerLevel > 0 && _reviveCount >= maxRevivePerLevel)
        {
            ShowToast("本局复活次数已用完，请重新挑战");
            return;
        }

        PlayRewardAd(
            onSuccess: () =>
            {
                _reviveCount++;
                bool ok = ExecuteRevive();
                if (ok)
                    ShowToast($"复活成功！已清理暂存区并恢复游戏（本局第 {_reviveCount} 次复活）");
            },
            failPrefix: "复活失败"
        );
    }

    // =========================================================
    // 2. jiliBtn 绑定「智能理货」奖励（失败时也可触发复活）
    // =========================================================

    private IEnumerator HookJiliButtonRoutine()
    {
        yield return new WaitForSecondsRealtime(0.6f);

        Button target = null;
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].name == "jiliBtn")
            {
                target = buttons[i];
                break;
            }
        }

        if (target == null)
            yield break;

        target.onClick.AddListener(OnJiliButtonClicked);
        Debug.Log("[广告奖励] 已为 jiliBtn 绑定激励广告奖励（游戏中=智能理货，失败时=复活）");
    }

    /// <summary>
    /// 点击 jiliBtn：第一步只弹出 AdConfirm 确认面板，不直接播放广告。
    /// </summary>
    private void OnJiliButtonClicked()
    {
        if (_isRewardProcessing)
            return;

        GameObject panel = FindAdConfirmObject();
        if (panel == null)
        {
            Debug.LogError("[广告奖励] 未找到 AdConfirm 面板，无法弹出激励广告确认窗口");
            ShowToast("未找到广告确认面板，请重试");
            return;
        }

        _adConfirmPanelGo = panel;
        EnsureAdConfirmOverlay(panel);

        // 接管确认按钮（替换 onClick 实例会清掉 AdConfirm.Awake 里注册的 OnConfirm，
        // 这样 Editor 下点确认也会真正走激励广告，而不是直接跳过广告发奖励；也不会双触发）
        Button btnConfirm = AdConfirmBtnConfirmField != null
            ? AdConfirmBtnConfirmField.GetValue(panel.GetComponent<AdConfirm>()) as Button
            : null;
        if (btnConfirm == null)
        {
            Button[] btns = panel.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < btns.Length; i++)
            {
                if (btns[i].name.ToLower().Contains("confirm"))
                {
                    btnConfirm = btns[i];
                    break;
                }
            }
        }

        if (btnConfirm != null)
        {
            btnConfirm.onClick = new Button.ButtonClickedEvent();
            btnConfirm.onClick.AddListener(OnAdConfirmAccepted);
        }

        // 先激活再确保置顶渲染（层级 5、独立 Overlay、SortingOrder 999）
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        Debug.Log("[广告奖励] jiliBtn 已弹出 AdConfirm 确认面板，等待玩家点击确认后再播放激励广告");
    }

    /// <summary>
    /// 在 AdConfirm 上点击「确认」：关闭弹窗并播放激励视频，看完后发放对应奖励。
    /// </summary>
    private void OnAdConfirmAccepted()
    {
        if (_isRewardProcessing)
            return;

        if (_adConfirmPanelGo != null)
            _adConfirmPanelGo.SetActive(false);
        else
        {
            GameObject p = FindAdConfirmObject();
            if (p != null) p.SetActive(false);
        }

        GameCore core = FindObjectOfType<GameCore>();
        bool isFailState = core != null && core.CurrentState == GameState.LevelFailed;

        if (isFailState)
        {
            if (maxRevivePerLevel > 0 && _reviveCount >= maxRevivePerLevel)
            {
                ShowToast("本局复活次数已用完，请重新挑战");
                return;
            }

            PlayRewardAd(
                onSuccess: () =>
                {
                    _reviveCount++;
                    if (ExecuteRevive())
                        ShowToast($"复活成功！已清理暂存区并恢复游戏（本局第 {_reviveCount} 次复活）");
                },
                failPrefix: "复活失败"
            );
        }
        else
        {
            PlayRewardAd(
                onSuccess: () =>
                {
                    int sorted = ExecuteSmartSortFromSump();
                    ShowToast(sorted > 0
                        ? $"智能理货完成！已自动分拣 {sorted} 件暂存物品"
                        : "当前暂存槽暂无可自动分拣物品，继续加油！");
                },
                failPrefix: "领取奖励失败"
            );
        }
    }

    private GameObject FindAdConfirmObject()
    {
        AdConfirm comp = FindObjectOfType<AdConfirm>(true);
        if (comp != null)
            return comp.gameObject;

        GameObject[] all = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == "AdConfirm")
                return all[i];
        }
        return null;
    }

    private void EnsureAdConfirmOverlay(GameObject panel)
    {
        if (panel.transform.parent != null)
            panel.transform.SetParent(null, false);

        Canvas c = panel.GetComponent<Canvas>();
        if (c != null)
        {
            c.enabled = true;
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.overrideSorting = true;
            c.sortingOrder = 999;
        }

        CanvasScaler sc = panel.GetComponent<CanvasScaler>();
        if (sc != null)
        {
            sc.enabled = true;
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1080f, 1920f);
            sc.matchWidthOrHeight = 0.5f;
        }

        GraphicRaycaster gr = panel.GetComponent<GraphicRaycaster>();
        if (gr != null) gr.enabled = true;

        RectTransform rt = panel.transform as RectTransform;
        if (rt != null)
        {
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
        }

        foreach (Transform tr in panel.GetComponentsInChildren<Transform>(true))
            tr.gameObject.layer = 5;
    }

    // =========================================================
    // 3. 广告调用封装
    // =========================================================

    private void PlayRewardAd(Action onSuccess, string failPrefix)
    {
        _isRewardProcessing = true;

        if (AdManager.Instance == null)
        {
            _isRewardProcessing = false;
            Debug.LogError("[广告奖励] 场景中没有 AdManager，无法播放激励广告");
            ShowToast(failPrefix + "：未找到广告管理器");
            return;
        }

        try
        {
            AdManager.Instance.ShowRewardedVideoAd(
                () =>
                {
                    _isRewardProcessing = false;
                    try { onSuccess?.Invoke(); }
                    catch (Exception e)
                    {
                        Debug.LogError($"[广告奖励] 发放奖励异常：{e}");
                        ShowToast("奖励发放异常，请重试");
                    }
                },
                errMsg =>
                {
                    _isRewardProcessing = false;
                    Debug.LogWarning($"[广告奖励] {failPrefix}：{errMsg}");
                    ShowToast(failPrefix + "：" + errMsg);
                });
        }
        catch (Exception e)
        {
            _isRewardProcessing = false;
            Debug.LogError($"[广告奖励] 调起广告异常：{e.Message}");
            ShowToast(failPrefix + "：调起异常");
        }

        // 兜底：AdManager 内部 CheckTimeLimit 拦截时不会回调，0.6 秒后释放处理锁避免锁死
        StartCoroutine(ReleaseProcessingLockGuard());
    }

    private IEnumerator ReleaseProcessingLockGuard()
    {
        yield return new WaitForSecondsRealtime(0.6f);
        // 若广告正常打开，TikTokPlatform 会把 timeScale 置为 0；只有未调起广告（timeScale 正常）时才释放锁
        if (Time.timeScale > 0f)
            _isRewardProcessing = false;
    }

    // =========================================================
    // 4. 核心玩法奖励逻辑
    // =========================================================

    /// <summary>
    /// 失败复活：
    /// 1. 先把所有散落/暂存/在途物品安全收入隐藏保管队列（不销毁、不占暂存槽、不计数）；
    /// 2. 清空失败面板并恢复 Playing；
    /// 3. 能直接喂给场上 PickUper 的立刻直接喂进机器（不经传送带，零溢出风险）；
    /// 4. 剩余物品由受控协程小批量、按容量放行回传送带，杜绝再次撑爆暂存槽。
    /// </summary>
    private bool ExecuteRevive()
    {
        GameCore core = FindObjectOfType<GameCore>();
        if (core == null || _itemSump == null)
        {
            Debug.LogWarning("[广告奖励] 找不到 GameCore 或 ItemSump，无法复活");
            return false;
        }

        _protectUntil = Time.unscaledTime + Mathf.Max(3f, reviveProtectSeconds);
        _autoRecoverCount = 0;
        StopTrickleFeed();

        // 1. 仍在 LevelFailed 状态下先完成收拢（此时传送带和拾取判定处于停止态，无并发干扰）
        ParkAllLooseItems();

        // 2. 关闭失败面板与确认弹窗，恢复游戏时间与状态
        HideFailCanvas();
        CloseAdConfirmPanel();
        if (Time.timeScale <= 0f)
            Time.timeScale = 1f;
        RestorePlayingState(core);

        // 3. 立即把匹配当前 PickUper 颜色的物品直接送入机器
        int fedNow = FeedParkedMatchingToPickUpers();

        // 4. 剩余物品交给受控放行协程慢慢回流
        StartTrickleFeed();

        Debug.Log($"[广告奖励] 复活执行完成：立即入库 {fedNow} 件，保管队列剩余 {_parkedItems.Count} 件将分批安全回流");
        return true;
    }

    /// <summary>
    /// 游戏中智能理货：优先把暂存槽物品喂给正在需求该颜色的 PickUper，其余少量分批退回传送带。
    /// </summary>
    private int ExecuteSmartSortFromSump()
    {
        if (_itemSump == null)
            return 0;

        _protectUntil = Time.unscaledTime + 3f;
        StopTrickleFeed();
        ParkAllLooseItems();
        int fedNow = FeedParkedMatchingToPickUpers();
        StartTrickleFeed();
        return fedNow;
    }

    private IEnumerator RecoverProtectedFailRoutine()
    {
        _isAutoRecovering = true;
        yield return null; // 等同一帧内其它监听者执行完再统一处理

        try
        {
            // 仍在保护期内且次数未超上限才自动恢复（双保险，永不死循环）
            if (Time.unscaledTime < _protectUntil && _autoRecoverCount < 12)
            {
                _autoRecoverCount++;
                GameCore core = FindObjectOfType<GameCore>();
                if (core != null)
                {
                    // 只把多出来的物品收进保管队列（会同步清空暂存槽溢出列表），绝不立刻推回传送带
                    ParkAllLooseItems();
                    HideFailCanvas();
                    RestorePlayingState(core);
                    StartTrickleFeed();
                    Debug.Log($"[广告奖励] 保护期内吸收一次溢出并安全暂存（第 {_autoRecoverCount} 次）");
                }
            }
        }
        finally
        {
            _isAutoRecovering = false;
        }
    }

    // =========================================================
    // 安全保管队列 + 受控回流实现
    // =========================================================

    private Transform EnsureParkRoot()
    {
        if (_parkRoot == null)
        {
            var go = new GameObject("[ReviveItemParkRoot]");
            go.transform.SetParent(transform, false);
            // 放在远离镜头的位置，隐藏期间绝不会出现在画面里
            go.transform.position = new Vector3(0f, -2000f, 0f);
            _parkRoot = go.transform;
        }
        return _parkRoot;
    }

    /// <summary>
    /// 把所有不属于 PickUper Holder 的物品（暂存槽内、传送带上、溢出孤儿、已在保管队列里的）
    /// 统一收进隐藏保管队列：从暂存槽列表移除、IsOnConveyor 置 false（原有路径协程和拾取追踪会自动退出）、
    /// 脱离原父物体并隐藏，最后把计数器清零归零。
    /// </summary>
    private void ParkAllLooseItems()
    {
        Transform parkRoot = EnsureParkRoot();
        List<Item> sumpItems = _itemSump != null && HolderItemsField?.GetValue(_itemSump) is List<Item> si
            ? si
            : null;

        // 收集所有非暂存槽 Holder 已持有或正在飞入的物品（含 0.25s 飞行途中父物体已挂到 ItemPoint 下的）
        HashSet<Item> holderOwned = new HashSet<Item>();
        Holder[] allHolders = FindObjectsByType<Holder>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var h in allHolders)
        {
            if (h == null || h == _itemSump) continue;
            if (HolderItemsField?.GetValue(h) is List<Item> list)
            {
                foreach (var it in list)
                    if (it != null) holderOwned.Add(it);
            }
            foreach (var childItem in h.GetComponentsInChildren<Item>(true))
                if (childItem != null) holderOwned.Add(childItem);
        }

        HashSet<Item> toPark = new HashSet<Item>();
        Item[] allItems = FindObjectsByType<Item>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var item in allItems)
        {
            if (item == null) continue;
            if (item.transform.IsChildOf(parkRoot))
            {
                if (!_parkedItems.Contains(item)) _parkedItems.Add(item);
                if (item.gameObject.activeSelf) item.gameObject.SetActive(false);
                continue;
            }
            // 牌堆（Deck）里的 Item 只是未出牌的展示模型，绝对不可动
            if (item.GetComponentInParent<Deck>() != null) continue;
            // 对象池里未激活的库存物品也不动
            if (!item.gameObject.activeSelf) continue;
            if (holderOwned.Contains(item)) continue;
            toPark.Add(item);
        }

        // 从暂存槽列表中移除所有被收走的物品（同步列表，防止后续 AddItemInSameType 误判溢出）
        if (sumpItems != null)
        {
            for (int i = sumpItems.Count - 1; i >= 0; i--)
            {
                if (sumpItems[i] == null || toPark.Contains(sumpItems[i]))
                    sumpItems.RemoveAt(i);
            }
        }

        foreach (var item in toPark)
        {
            if (item == null) continue;
            item.ResetState(); // IsOnConveyor=false：ConveyorSystem 路径协程会自然中止，PickUpingSystem 下一帧也会移除追踪
            item.transform.SetParent(parkRoot, false);
            item.gameObject.SetActive(false);
            if (!_parkedItems.Contains(item))
                _parkedItems.Add(item);
        }

        ResetCounterAndRefresh(0);
        GameEvents.RaiseSumpItemAction(); // 刷新暂存槽点击热区（隐藏残留按钮）
    }

    /// <summary>
    /// 将保管队列中匹配当前 PickUper 需求颜色的物品直接送入对应 Holder（跳过传送带，绝不增加暂存压力）。
    /// </summary>
    private int FeedParkedMatchingToPickUpers()
    {
        int fed = 0;
        if (_pickUpers == null || _pickUpers.Count == 0 || _parkedItems.Count == 0)
            return 0;

        foreach (var pu in _pickUpers)
        {
            if (pu == null || !pu.HasActiveType || pu.IsComplete || pu.IsReloading) continue;
            Holder holder = pu.ActiveHolder;
            if (holder == null) continue;

            int guard = 0;
            while (guard++ < 60 && holder.HasFreePoints)
            {
                ItemType wantType = pu.Type;
                Item pick = null;
                for (int i = 0; i < _parkedItems.Count; i++)
                {
                    Item cand = _parkedItems[i];
                    if (cand != null && cand.Type == wantType)
                    {
                        pick = cand;
                        break;
                    }
                }
                if (pick == null) break;

                // 先摆放到机器附近再飞入，避免从远处保管点跨屏跳
                Vector3 nearPos = holder.transform.position + Vector3.up * 3f;
                pick.gameObject.SetActive(true);
                pick.transform.SetParent(null, true);
                pick.transform.position = nearPos;

                var capturedItem = pick;
                var capturedHolder = holder;
                var capturedPu = pu;

                bool added = capturedHolder.TryAddItem(capturedItem, () =>
                {
                    if (capturedItem != null && capturedItem.ChildTr != null && _itemSet != null)
                        capturedItem.ChildTr.localRotation = Quaternion.Euler(_itemSet.ItemRotInPickUper);
                    if (capturedHolder != null && capturedHolder.IsFull && capturedPu != null && !capturedPu.IsReloading)
                        capturedPu.Reload();
                });

                if (!added)
                {
                    // 极端情况下塞不进去则收回保管队列，不丢失
                    pick.transform.SetParent(EnsureParkRoot(), false);
                    pick.gameObject.SetActive(false);
                    break;
                }

                _parkedItems.Remove(pick);
                fed++;
            }
        }
        return fed;
    }

    private void StartTrickleFeed()
    {
        StopTrickleFeed();
        if (_parkedItems.Count == 0) return;

        GameCore core = FindObjectOfType<GameCore>();
        _trickleLevelToken = _levelConfig;
        _trickleCoroutine = StartCoroutine(TrickleFeedRoutine(_trickleLevelToken));
    }

    private void StopTrickleFeed()
    {
        if (_trickleCoroutine != null)
        {
            StopCoroutine(_trickleCoroutine);
            _trickleCoroutine = null;
        }
    }

    /// <summary>
    /// 受控回流协程：周期性先把能喂给 PickUper 的直接喂掉；剩余非急需颜色只有在
    /// 「计数器有明显空余」且「暂存槽占用低于一半」时才小批量（最多 3 个）放回传送带。
    /// </summary>
    private IEnumerator TrickleFeedRoutine(LevelConfig levelToken)
    {
        // 先立刻尝试一轮直接喂入
        FeedParkedMatchingToPickUpers();

        while (_parkedItems.Count > 0)
        {
            // 关卡已切换则退出，不干扰新关卡
            if (_trickleLevelToken != levelToken || _levelConfig != levelToken)
                yield break;

            yield return new WaitForSecondsRealtime(0.6f);

            _parkedItems.RemoveAll(it => it == null);
            FeedParkedMatchingToPickUpers();
            if (_parkedItems.Count == 0)
                break;

            GameCore core = FindObjectOfType<GameCore>();
            if (core == null || core.CurrentState != GameState.Playing || _countingMachine == null || _itemSump == null)
                continue;

            int counterCap = CounterCapacityField != null ? (int)CounterCapacityField.GetValue(_countingMachine) : 20;
            int counterCur = CounterCurrentAmountField != null ? (int)CounterCurrentAmountField.GetValue(_countingMachine) : 0;
            int counterFree = Mathf.Max(0, counterCap - counterCur);
            if (counterFree < 2)
                continue;

            int sumpCount = 0;
            if (HolderItemsField?.GetValue(_itemSump) is List<Item> sumpList)
            {
                for (int i = 0; i < sumpList.Count; i++)
                    if (sumpList[i] != null) sumpCount++;
            }
            int sumpCap = HolderCapacityField != null ? (int)HolderCapacityField.GetValue(_itemSump) : 10;

            // 暂存槽余量必须充足（当前占用不到一半），才允许非急需颜色上带，保证走到终点也不会撑爆暂存槽
            if (sumpCount >= Mathf.Max(1, sumpCap / 2))
                continue;

            // 批量小且永远小于计数器空余（surplus 恒为 0，ConveyorSystem 不会触发 excess→Sump 分支）
            int batchSize = Mathf.Min(3, Mathf.Min(counterFree - 1, _parkedItems.Count));
            if (batchSize <= 0)
                continue;

            List<Item> batch = new List<Item>();
            for (int i = 0; i < batchSize; i++)
            {
                Item it = _parkedItems[i];
                if (it != null) batch.Add(it);
            }
            _parkedItems.RemoveRange(0, batch.Count);

            Vector3 spawnBase = _countingMachine.transform.position + Vector3.up * 3f;
            for (int i = 0; i < batch.Count; i++)
            {
                Item it = batch[i];
                it.ResetState();
                it.transform.SetParent(null, true);
                it.transform.position = spawnBase + new Vector3(i * 0.5f, 0f, 0f);
                it.gameObject.SetActive(true);
            }

            GameEvents.RaiseSendItemsBack(batch);
        }

        _trickleCoroutine = null;
    }

    private void ResetCounterAndRefresh(int currentCount)
    {
        if (_countingMachine == null) return;
        if (CounterCurrentAmountField != null)
            CounterCurrentAmountField.SetValue(_countingMachine, currentCount);
        // 调用公开的 AddAmount(0) 触发刷新数字标签、进度条和静态 AvailableAmount
        _countingMachine.AddAmount(0);
    }

    // =========================================================
    // 5. 状态恢复与 UI 工具
    // =========================================================

    private void RestorePlayingState(GameCore core)
    {
        if (core == null || GameCoreSetStateMethod == null) return;
        if (core.CurrentState != GameState.Playing)
        {
            try
            {
                GameCoreSetStateMethod.Invoke(core, new object[] { GameState.Playing });
                Debug.Log($"[广告奖励] GameCore 状态已恢复为 Playing（触发 GameStateChanged 自动重启传送带）");
            }
            catch (Exception e)
            {
                Debug.LogError($"[广告奖励] 恢复 GameCore 状态失败：{e.Message}");
            }
        }
    }

    private GameObject FindFailCanvas()
    {
        UISystem ui = FindObjectOfType<UISystem>(true);
        if (ui != null && UiFailCanvasField != null)
        {
            GameObject fc = UiFailCanvasField.GetValue(ui) as GameObject;
            if (fc != null) return fc;
        }

        GameObject[] all = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == "FailCanvas")
                return all[i];
        }
        return null;
    }

    private void HideFailCanvas()
    {
        GameObject fc = FindFailCanvas();
        if (fc != null && fc.activeSelf)
            fc.SetActive(false);
    }

    private void CloseAdConfirmPanel()
    {
        GameObject p = _adConfirmPanelGo != null ? _adConfirmPanelGo : FindAdConfirmObject();
        if (p != null && p.activeSelf)
            p.SetActive(false);
    }

    private void ResolveChineseFont()
    {
        // 优先借用 AdConfirm 预制体里已配好中文的 Text.font，确保中文正常渲染
        GameObject prefab = Resources.Load<GameObject>("AdConfirm");
        if (prefab != null)
        {
            Text[] texts = prefab.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null && texts[i].font != null)
                {
                    _chineseFont = texts[i].font;
                    return;
                }
            }
        }

        _chineseFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_chineseFont == null)
            _chineseFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
    }

    private Text CreateTextOnObject(Transform parent, string name, string content, int fontSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        Text t = go.GetComponent<Text>();
        t.text = content;
        t.font = _chineseFont != null ? _chineseFont : ResolveFontFallback();
        t.fontSize = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform rt = t.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        go.layer = parent.gameObject.layer;
        return t;
    }

    private Font ResolveFontFallback()
    {
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return f;
    }

    /// <summary>
    /// 屏幕上方非阻塞式浮动文字提示（独立顶层 Overlay Canvas，不拦截点击）。
    /// </summary>
    private void ShowToast(string message)
    {
        Debug.Log($"[广告奖励] 提示：{message}");

        GameObject canvasGo = new GameObject("[RewardToastCanvas]", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(canvasGo);
        Canvas c = canvasGo.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 30000;

        CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1080f, 1920f);
        cs.matchWidthOrHeight = 0.5f;

        GameObject bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        bgGo.transform.SetParent(canvasGo.transform, false);
        Image bg = bgGo.GetComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.78f);
        bg.raycastTarget = false; // 关键：绝不拦截任何游戏点击

        RectTransform bgRt = bg.rectTransform;
        bgRt.anchorMin = new Vector2(0.5f, 1f);
        bgRt.anchorMax = new Vector2(0.5f, 1f);
        bgRt.pivot = new Vector2(0.5f, 1f);
        bgRt.anchoredPosition = new Vector2(0f, -230f);
        bgRt.sizeDelta = new Vector2(880f, 110f);

        Text txt = CreateTextOnObject(bgGo.transform, "Text", message, 36);
        txt.color = new Color(1f, 0.95f, 0.6f, 1f);

        StartCoroutine(FadeOutToastRoutine(bgGo.GetComponent<CanvasGroup>(), canvasGo, 2.2f));
    }

    private IEnumerator FadeOutToastRoutine(CanvasGroup group, GameObject root, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            if (group != null && t > duration * 0.5f)
                group.alpha = Mathf.Clamp01(1f - (t - duration * 0.5f) / (duration * 0.5f));
            yield return null;
        }
        if (root != null) Destroy(root);
    }
}
