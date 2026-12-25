using System.Reflection;
using ConveyorSort;
using UnityEngine;

/// <summary>
/// 关卡进度自动存档（纯新增独立文件，不修改任何原有脚本与场景配置）：
///
/// 1. 【启动恢复】在场景 Awake 之后、所有 Start() 之前（RuntimeInitializeOnLoadMethod.AfterSceneLoad），
///    通过反射把本地存档的关卡下标写入 LevelSystem._currentLvl，使 GameCore.Start() 初始化时直接生成该关卡，
///    无需二次重建关卡、无闪屏。
/// 2. 【自动保存】监听 LevelInitialized 与 LevelWin，在关卡生成完成及胜利时立即写入 PlayerPrefs 并落盘，
///    即使玩家在胜利弹窗直接退出小游戏，下次进来也会从下一关继续。
/// 3. 【循环规则一致】关卡末尾与 LevelSystem 原生规则一致：最后一关通过后回到第 1 关（下标 0）。
/// </summary>
public class LevelProgressSave : MonoBehaviour
{
    private const string SaveKey = "ShanYuGuiHong_SavedLevel";

    private static readonly FieldInfo CurrentLvlField =
        typeof(LevelSystem).GetField("_currentLvl", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo LevelConfigsField =
        typeof(LevelSystem).GetField("_levelConfigs", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo GameCoreDataField =
        typeof(GameCore).GetField("_gameData", BindingFlags.Instance | BindingFlags.NonPublic);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (FindObjectOfType<LevelProgressSave>() != null)
            return;

        var go = new GameObject("[LevelProgressSave]");
        DontDestroyOnLoad(go);
        go.AddComponent<LevelProgressSave>();

        // 在任何 Start() 执行之前写入初始关卡下标，使首次 InitCurrentLevel 直接加载存档关卡
        RestoreBeforeLevelInit();
    }

    private static void RestoreBeforeLevelInit()
    {
        LevelSystem ls = FindObjectOfType<LevelSystem>(true);
        if (ls == null || CurrentLvlField == null)
        {
            Debug.LogWarning("[关卡存档] 未找到 LevelSystem，本次跳过启动关卡恢复");
            return;
        }

        int levelCount = GetLevelCount(ls);
        int savedLevel = PlayerPrefs.GetInt(SaveKey, 0);
        if (levelCount > 0)
            savedLevel = Mathf.Clamp(savedLevel, 0, levelCount - 1);
        else
            savedLevel = Mathf.Max(0, savedLevel);

        CurrentLvlField.SetValue(ls, savedLevel);
        Debug.Log($"[关卡存档] 启动恢复关卡：第 {savedLevel + 1} 关（下标 {savedLevel}，共 {(levelCount > 0 ? levelCount.ToString() : "?")} 关）");
    }

    private void OnEnable()
    {
        GameEvents.LevelInitialized += OnLevelInitialized;
        GameEvents.LevelWin += OnLevelWin;
    }

    private void OnDisable()
    {
        GameEvents.LevelInitialized -= OnLevelInitialized;
        GameEvents.LevelWin -= OnLevelWin;
    }

    private void OnLevelInitialized(
        LevelConfig lvlConfig,
        ItemSump itemSump,
        CountingMachine countingMachine,
        Receiver receiver,
        Conveyor conveyor,
        System.Collections.Generic.List<PickUper> pickUpers,
        System.Collections.Generic.List<Deck> decks)
    {
        // 每次关卡真正生成完毕时保存当前关卡下标（覆盖首次进入、下一关、重开本关等所有路径）
        LevelSystem ls = FindObjectOfType<LevelSystem>();
        if (ls == null) return;
        SaveCurrentIndex(ls, ReadCurrentIndex(ls), "关卡开始");
    }

    private void OnLevelWin()
    {
        // 胜利瞬间先把「下一关」写进存档；若玩家随后点下一关，OnLevelInitialized 会再次写入相同下标
        LevelSystem ls = FindObjectOfType<LevelSystem>();
        if (ls == null) return;

        int levelCount = GetLevelCount(ls);
        int next = ReadCurrentIndex(ls) + 1;
        if (levelCount > 0 && next >= levelCount)
            next = 0; // 与原生 CurrentLvl setter 的循环规则保持一致

        SaveCurrentIndex(ls, next, "关卡胜利");
    }

    private static int ReadCurrentIndex(LevelSystem ls)
    {
        if (CurrentLvlField != null && CurrentLvlField.GetValue(ls) is int v)
            return Mathf.Max(0, v);
        return 0;
    }

    private static int GetLevelCount(LevelSystem ls)
    {
        // Initialize 前 _levelConfigs 还未赋值，先从 GameCore 的 GameData 里取关卡总数
        if (LevelConfigsField != null && LevelConfigsField.GetValue(ls) is LevelConfig[] arr && arr.Length > 0)
            return arr.Length;

        GameCore core = ls.GetComponent<GameCore>();
        if (core == null) core = FindObjectOfType<GameCore>(true);
        if (core != null && GameCoreDataField != null && GameCoreDataField.GetValue(core) is GameData gd && gd.LevelConfigs != null)
            return gd.LevelConfigs.Length;

        return 0;
    }

    private static void SaveCurrentIndex(LevelSystem ls, int index, string reason)
    {
        int levelCount = GetLevelCount(ls);
        if (levelCount > 0)
            index = Mathf.Clamp(index, 0, levelCount - 1);
        else
            index = Mathf.Max(0, index);

        PlayerPrefs.SetInt(SaveKey, index);
        PlayerPrefs.Save();
        Debug.Log($"[关卡存档] 已保存进度（{reason}）：第 {index + 1} 关");
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            LevelSystem ls = FindObjectOfType<LevelSystem>();
            if (ls != null)
                SaveCurrentIndex(ls, ReadCurrentIndex(ls), "切后台");
        }
    }

    private void OnApplicationQuit()
    {
        LevelSystem ls = FindObjectOfType<LevelSystem>();
        if (ls != null)
            SaveCurrentIndex(ls, ReadCurrentIndex(ls), "退出游戏");
    }

    /// <summary>
    /// 可选的外部清档接口（例如以后做「重新开始」按钮时调用）。
    /// </summary>
    public static void ClearSave()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
        Debug.Log("[关卡存档] 存档已清空，下次启动将从第 1 关开始");
    }
}
