using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 独立诊断 + 兜底脚本（不改动任何现有文件）：
/// 针对场景中的 jiliBtn（对应 AdConfirm 面板）和 cebianBtn（对应 cebianPanel 面板）：
/// 1. 自动检查按钮持久化 OnClick 目标、可交互性、按钮中心点射线实际命中的物体；
/// 2. 补充代码级点击监听：点击时确保面板激活、位置居中（AnchoredPosition 归零）、移到最前层并打印日志。
///
/// 运行后看 Console 中 [面板诊断] 开头的日志即可定位原因。
/// 如只需要诊断、不要自动兜底打开面板，可把 autoOpenPanelOnClick 关掉。
/// </summary>
public class AdPanelButtonDiagnostic : MonoBehaviour
{
    [Header("点击时自动兜底打开面板并居中（建议先保持 true）")]
    public bool autoOpenPanelOnClick = true;

    [Header("打开面板时将根 AnchoredPosition 归零（修正面板偏左下问题）")]
    public bool centerPanelWhenOpen = true;

    private readonly HashSet<Button> _bound = new HashSet<Button>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        // 场景中若已手动挂载则不重复创建
        if (FindObjectOfType<AdPanelButtonDiagnostic>() != null)
            return;

        var go = new GameObject("[AdPanelButtonDiagnostic]");
        DontDestroyOnLoad(go);
        go.AddComponent<AdPanelButtonDiagnostic>();
    }

    private void Start()
    {
        StartCoroutine(CheckAfterDelay());
    }

    private IEnumerator CheckAfterDelay()
    {
        // 等场景初始化与首帧布局完成
        yield return new WaitForSecondsRealtime(0.5f);

        SetupAdConfirmAsRootOverlay();
        SanitizePanelStructure("cebianPanel");

        TryBind("jiliBtn", "AdConfirm");
        TryBind("cebianBtn", "cebianPanel");
    }

    // AdConfirm 预制体原生设计为场景根级独立 Overlay 弹窗（自带 Canvas/CanvasScaler/GraphicRaycaster），
    // 被塞进主 Canvas(ScreenSpaceCamera) 下后渲染批次错乱。这里把它还原为场景根的独立 Overlay 弹窗并默认隐藏。
    private void SetupAdConfirmAsRootOverlay()
    {
        GameObject panel = FindPanelByName("AdConfirm");
        if (panel == null) return;

        if (panel.transform.parent != null)
        {
            panel.transform.SetParent(null, false);
        }

        Canvas selfCanvas = panel.GetComponent<Canvas>();
        if (selfCanvas != null)
        {
            selfCanvas.enabled = true;
            selfCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            selfCanvas.overrideSorting = true;
            selfCanvas.sortingOrder = 999;
        }

        CanvasScaler scaler = panel.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.enabled = true;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        GraphicRaycaster gr = panel.GetComponent<GraphicRaycaster>();
        if (gr != null) gr.enabled = true;

        panel.SetActive(false);
        Debug.Log("[面板诊断] 已将 AdConfirm 还原为场景根级独立 Overlay 弹窗（SortingOrder=999）并默认隐藏");
    }

    // 提前修好面板自身的结构隐患（禁用多余子 Canvas、统一 Layer 为 5），不改变面板当前激活状态
    private void SanitizePanelStructure(string panelName)
    {
        GameObject panel = FindPanelByName(panelName);
        if (panel == null) return;

        if (panel.transform.parent != null)
        {
            Canvas selfCanvas = panel.GetComponent<Canvas>();
            if (selfCanvas != null) selfCanvas.enabled = false;
            CanvasScaler scaler = panel.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.enabled = false;
            GraphicRaycaster gr = panel.GetComponent<GraphicRaycaster>();
            if (gr != null) gr.enabled = false;
        }

        Transform[] allTrans = panel.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < allTrans.Length; i++)
        {
            allTrans[i].gameObject.layer = 5;
        }
    }

    private void TryBind(string buttonName, string expectedPanelName)
    {
        Button button = FindButtonByName(buttonName);
        if (button == null)
        {
            Debug.LogWarning($"[面板诊断] 未找到按钮：{buttonName}");
            return;
        }

        Debug.Log($"[面板诊断] 检查按钮 {buttonName}：isActiveAndEnabled={button.isActiveAndEnabled}，interactable={button.interactable}，Layer={button.gameObject.layer}，持久化监听数={button.onClick.GetPersistentEventCount()}");

        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
        {
            Object target = button.onClick.GetPersistentTarget(i);
            string targetInfo = target == null
                ? "null（丢失！）"
                : $"{target.GetType().Name} '{target.name}'";
            if (target is GameObject targetGo)
            {
                targetInfo += $"，activeSelf={targetGo.activeSelf}，是否场景实例={targetGo.scene.IsValid()}";
            }
            Debug.Log($"[面板诊断] {buttonName} OnClick[{i}] 方法={button.onClick.GetPersistentMethodName(i)}，目标={targetInfo}");
        }

        // 用按钮当前屏幕中心做一次真实 EventSystem 射线，看有没有被其它 UI 挡住
        RaycastAtButton(button);

        if (autoOpenPanelOnClick && _bound.Add(button))
        {
            string panelName = expectedPanelName;
            button.onClick.AddListener(() => OpenPanel(panelName, button.name));
        }
    }

    private Button FindButtonByName(string buttonName)
    {
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].gameObject.name == buttonName)
                return buttons[i];
        }
        return null;
    }

    private GameObject FindPanelByName(string panelName)
    {
        GameObject[] all = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == panelName)
                return all[i];
        }
        return null;
    }

    private void RaycastAtButton(Button button)
    {
        if (EventSystem.current == null)
        {
            Debug.LogError("[面板诊断] 场景中没有启用的 EventSystem.current！");
            return;
        }

        Canvas canvas = button.GetComponentInParent<Canvas>();
        Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;

        Vector3 screenPos = RectTransformUtility.WorldToScreenPoint(eventCamera, button.transform.position);

        var ped = new PointerEventData(EventSystem.current) { position = screenPos };
        var results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(ped, results);

        if (results.Count == 0)
        {
            Debug.LogWarning($"[面板诊断] {button.name} 屏幕中心 {screenPos} 的射线结果为空（没有任何 Graphic 被命中，按钮可能不会被响应）！");
            return;
        }

        string topHit = results[0].gameObject.name;
        bool hitSelf = results[0].gameObject == button.gameObject || results[0].gameObject.transform.IsChildOf(button.transform);
        Debug.Log($"[面板诊断] {button.name} 屏幕中心={screenPos}，射线共命中 {results.Count} 个物体，最上层是「{topHit}」，{(hitSelf ? "按钮可正常接收射线" : "注意：按钮被其他 UI 挡住，最上层不是该按钮！")}");
    }

    private void OpenPanel(string panelName, string fromButton)
    {
        GameObject panel = FindPanelByName(panelName);
        if (panel == null)
        {
            Debug.LogWarning($"[面板诊断] 点击了 {fromButton}，但没找到面板：{panelName}");
            return;
        }

        Debug.Log($"[面板诊断] 收到 {fromButton} 点击 → 打开 {panelName}（打开前 activeSelf={panel.activeSelf}）");

        // AdConfirm 走场景根级独立 Overlay 弹窗渲染路径
        if (panelName == "AdConfirm")
        {
            if (panel.transform.parent != null)
                panel.transform.SetParent(null, false);

            Canvas selfCanvas = panel.GetComponent<Canvas>();
            if (selfCanvas != null)
            {
                selfCanvas.enabled = true;
                selfCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                selfCanvas.overrideSorting = true;
                selfCanvas.sortingOrder = 999;
            }
            CanvasScaler sc = panel.GetComponent<CanvasScaler>();
            if (sc != null)
            {
                sc.enabled = true;
                sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                sc.referenceResolution = new Vector2(1080f, 1920f);
                sc.matchWidthOrHeight = 0.5f;
            }
            GraphicRaycaster gr2 = panel.GetComponent<GraphicRaycaster>();
            if (gr2 != null) gr2.enabled = true;

            RectTransform art = panel.transform as RectTransform;
            if (art != null)
            {
                art.localScale = Vector3.one;
                art.localRotation = Quaternion.identity;
            }
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();

            Transform[] aTrans = panel.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < aTrans.Length; i++) aTrans[i].gameObject.layer = 5;

            Canvas pCanvas = panel.GetComponent<Canvas>();
            Debug.Log($"[面板诊断] AdConfirm(独立Overlay) 已打开：activeInHierarchy={panel.activeInHierarchy}，" +
                      $"parent={(panel.transform.parent == null ? "场景根(null)" : panel.transform.parent.name)}，" +
                      $"canvasEnabled={pCanvas != null && pCanvas.enabled}，renderMode={pCanvas?.renderMode}，" +
                      $"sortingOrder={pCanvas?.sortingOrder}，rect={art?.rect}，scale={art?.localScale}");
            return;
        }

        panel.SetActive(true);
        panel.transform.SetAsLastSibling();

        // 1. 关键修复：AdConfirm 根节点自带一个子 Canvas（renderMode=Overlay），激活后会把自身 RectTransform
        //    按屏幕像素坐标 (540,960) 驱动，导致脱离父 Canvas 飞到 UICamera 正交视野之外。
        //    禁用这个非根子 Canvas 及其附带的 CanvasScaler / GraphicRaycaster，让它回归父 Canvas 渲染。
        Canvas subCanvas = panel.GetComponent<Canvas>();
        if (subCanvas != null && panel.transform.parent != null)
        {
            subCanvas.enabled = false;
            CanvasScaler scaler = panel.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.enabled = false;
            GraphicRaycaster gr = panel.GetComponent<GraphicRaycaster>();
            if (gr != null) gr.enabled = false;
            Debug.Log($"[面板诊断] 已禁用 {panelName} 根节点上的多余子 Canvas / CanvasScaler / GraphicRaycaster");
        }

        // 2. 修正 RectTransform：铺满父 Canvas，缩放归一，Z 放在与正常可见按钮相近的深度区间
        RectTransform rt = panel.transform as RectTransform;
        if (rt != null)
        {
            if (centerPanelWhenOpen)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            Vector3 lp = rt.localPosition;
            // 场景中正常显示的按钮 localZ 约为 -5370~-5670，原面板为 -5259，保持此深度区间
            lp.z = -5259f;
            rt.localPosition = lp;
        }

        // 3. 把面板根节点及整棵子树的 Layer 全部设为 UI(5)，与 UICamera 的 CullingMask(32) 对齐
        Transform[] allTrans = panel.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < allTrans.Length; i++)
        {
            allTrans[i].gameObject.layer = 5;
        }

        // 4. 使用父级根 Canvas（跳过自身子 Canvas）计算真实屏幕坐标并打印诊断信息
        Canvas rootCanvas = panel.transform.parent != null
            ? panel.transform.parent.GetComponentInParent<Canvas>()
            : null;
        Camera cam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? rootCanvas.worldCamera
            : null;
        Vector3 worldPos = panel.transform.position;
        Vector3 screenPos = RectTransformUtility.WorldToScreenPoint(cam, worldPos);
        Vector2 rectSize = rt != null ? rt.rect.size : Vector2.zero;
        int activeGraphics = 0;
        foreach (Graphic g in panel.GetComponentsInChildren<Graphic>(false))
        {
            if (g.isActiveAndEnabled) activeGraphics++;
        }
        Debug.Log($"[面板诊断] {panelName} 已激活：activeInHierarchy={panel.activeInHierarchy}，" +
                  $"rootCanvas={rootCanvas?.name}(renderMode={rootCanvas?.renderMode}, cam={cam?.name})，" +
                  $"世界坐标={worldPos}，屏幕坐标={screenPos}，rect尺寸={rectSize}，激活的Graphic数={activeGraphics}");
        if (panel.transform.childCount > 0)
        {
            for (int i = 0; i < panel.transform.childCount; i++)
            {
                Transform ch = panel.transform.GetChild(i);
                Vector3 chScreen = RectTransformUtility.WorldToScreenPoint(cam, ch.position);
                Debug.Log($"[面板诊断]   子物体[{ch.name}] active={ch.gameObject.activeInHierarchy} layer={ch.gameObject.layer} " +
                          $"localScale={ch.localScale} localPos={ch.localPosition} 屏幕坐标={chScreen}");
            }
        }
    }
}
