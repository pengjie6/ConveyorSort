using System;
using System.Collections.Generic;
using System.Reflection;
using ConveyorSort;
using UnityEngine;

/// <summary>
/// 关卡切换性能与内存清理守卫（纯新增独立文件，不修改任何 RoyalCod 原脚本/场景）。
///
/// 修复「关卡打多了会变卡」的底层累积问题：
/// 1. Conveyor.Initialize 每关 new 2 个 Mesh 并通过 .material 实例化 1 个材质，但切关时只 Destroy 了
///    挂它们的 GameObject，网格和材质本体不会被 Unity 自动释放，一直留在内存/渲染资源表里累积。
/// 2. ConveyorSystem / DeckSystem 是跨关卡常驻组件，但 TweenRunner 的协程挂在它们身上（用 Time.timeAsDouble 计时），
///    LevelSystem.ClearLevel 只停了自身的协程，旧关卡没跑完的延迟回调/移动协程会残留并跨关执行。
/// 3. 复活/理货等逻辑把物品 SetParent(null) 到场景根后，若有漏网未被回收的孤儿物品，切关后也会残留在场景根。
///
/// 在 GameEvents.LevelCleared（ClearLevel 内销毁旧 LevelRoot 之后、InitCurrentLevel 生成新关卡之前）同步清理，
/// 不会误伤新生成关卡的对象或协程，也不调用耗时的 Resources.UnloadUnusedAssets() 造成卡顿尖峰。
/// </summary>
[DisallowMultipleComponent]
public class LevelTransitionCleanup : MonoBehaviour
{
    private static LevelTransitionCleanup _instance;

    private static readonly FieldInfo PoolRootsField =
        typeof(Factory).GetField("_poolRoots", BindingFlags.Instance | BindingFlags.NonPublic);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInstall()
    {
        if (_instance != null || FindFirstObjectByType<LevelTransitionCleanup>() != null)
            return;

        var go = new GameObject("[LevelTransitionCleanup]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<LevelTransitionCleanup>();
    }

    private void OnEnable()
    {
        GameEvents.LevelCleared += OnLevelCleared;
    }

    private void OnDisable()
    {
        GameEvents.LevelCleared -= OnLevelCleared;
    }

    private void OnLevelCleared()
    {
        int coroutineHostsStopped = 0;
        int meshesDestroyed = 0;
        int materialsDestroyed = 0;
        int orphanItemsDestroyed = 0;
        int poolRefsTrimmed = 0;

        // 1. 停掉跨关卡常驻系统上旧关卡遗留的 TweenRunner 协程
        //    （本回调发生在 LevelCleared 阶段，新关卡的 OnLevelInitialized 之后才启动新协程，安全）
        var conveyorSystem = FindFirstObjectByType<ConveyorSystem>();
        if (conveyorSystem != null)
        {
            conveyorSystem.StopAllCoroutines();
            coroutineHostsStopped++;
        }

        var deckSystem = FindFirstObjectByType<DeckSystem>();
        if (deckSystem != null)
        {
            deckSystem.StopAllCoroutines();
            coroutineHostsStopped++;
        }

        // 2. 回收旧 LevelRuntime 下的传送带动态 Mesh 和实例化 Material
        //    注意：Destroy(_levelRoot) 在本帧末才真正销毁对象，此刻组件仍然可访问，正好拿到引用释放资源。
        Conveyor[] conveyors = FindObjectsByType<Conveyor>(FindObjectsInactive.Include);
        for (int i = 0; i < conveyors.Length; i++)
        {
            var conv = conveyors[i];
            if (conv == null || !IsUnderLevelRuntime(conv.transform))
                continue;

            MeshFilter[] filters = conv.GetComponentsInChildren<MeshFilter>(true);
            for (int f = 0; f < filters.Length; f++)
            {
                Mesh sharedMesh = filters[f].sharedMesh;
                if (sharedMesh != null && IsRuntimeConveyorMesh(sharedMesh.name))
                {
                    filters[f].sharedMesh = null;
                    Destroy(sharedMesh);
                    meshesDestroyed++;
                }
            }

            MeshRenderer beltRenderer = conv.BeltRenderer;
            if (beltRenderer != null)
            {
                Material mat = beltRenderer.sharedMaterial;
                // 仅销毁 .material 自动实例化的副本（名字带 " (Instance)"），绝不销毁资产材质
                if (mat != null && mat.name.EndsWith("(Instance)", StringComparison.Ordinal))
                {
                    beltRenderer.sharedMaterial = null;
                    Destroy(mat);
                    materialsDestroyed++;
                }
            }
        }

        // 3. 清理场景根下残留的孤儿 Item（例如从场景根发出的旧关卡物体，非对象池内物品）
        Item[] allItems = FindObjectsByType<Item>(FindObjectsInactive.Include);
        for (int i = 0; i < allItems.Length; i++)
        {
            Item item = allItems[i];
            if (item != null && item.transform.parent == null)
            {
                Destroy(item.gameObject);
                orphanItemsDestroyed++;
            }
        }

        // 4. 顺手清理 Factory._poolRoots 里每关重建对象池留下的 null 引用条目，避免 List 无限增长
        if (PoolRootsField != null)
        {
            Factory factory = FindFirstObjectByType<Factory>();
            if (factory != null && PoolRootsField.GetValue(factory) is List<GameObject> poolRoots)
            {
                int before = poolRoots.Count;
                poolRoots.RemoveAll(go => go == null);
                poolRefsTrimmed = before - poolRoots.Count;
            }
        }

        Debug.Log($"[关卡性能清理] 完成：停旧协程宿主={coroutineHostsStopped}，回收网格={meshesDestroyed}，回收材质={materialsDestroyed}，清理孤儿物品={orphanItemsDestroyed}，修剪池引用={poolRefsTrimmed}");
    }

    private static bool IsUnderLevelRuntime(Transform t)
    {
        int guard = 0;
        while (t != null && guard++ < 20)
        {
            if (t.name == "LevelRuntime") return true;
            t = t.parent;
        }
        return false;
    }

    private static bool IsRuntimeConveyorMesh(string meshName)
    {
        return meshName == "Generated Conveyor Body" || meshName == "Generated Conveyor Belt";
    }
}
