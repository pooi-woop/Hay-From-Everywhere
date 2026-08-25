using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HayFE.HayFromEverywhere
{
    /// <summary>
    /// 缓存常用 Def（游戏内容的"定义"，比如"干草"这个物品、"干草原"这种植物）。
    ///
    /// [StaticConstructorOnStartup] 是原版提供的特性：
    /// 带这个标记的类，它的静态构造函数会被推迟到"全部 Def 加载完毕之后"执行。
    /// 这样我们按名字查 Def 时才查得到。
    ///
    /// GetNamedSilentFail：按 defName 查找，找不到时返回 null 而不是弹红字报错。
    /// </summary>
    [StaticConstructorOnStartup]
    public static class HayFE_Refs
    {
        /// <summary>干草物品（原版 defName 就叫 "Hay"）</summary>
        public static readonly ThingDef HayDef = DefDatabase<ThingDef>.GetNamedSilentFail("Hay");

        /// <summary>干草原这种植物（原版 defName 是 "Plant_Haygrass"）</summary>
        public static readonly ThingDef HaygrassDef = DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Haygrass");
    }

    /// <summary>
    /// 打补丁的入口。
    ///
    /// Harmony 是一个"运行时修改游戏方法"的库：它能把我们自己的代码
    /// 挂到原版某个方法的前面（Prefix）或后面（Postfix）执行，
    /// 而不需要改动游戏本身的任何文件。
    ///
    /// 同样用 [StaticConstructorOnStartup]，保证游戏启动完成后打一次补丁。
    /// PatchAll() 会自动找到本程序集里所有带 [HarmonyPatch] 标记的类并应用。
    /// </summary>
    [StaticConstructorOnStartup]
    public static class HayFE_Startup
    {
        /// <summary>日志前缀，方便玩家在游戏日志里一眼认出本 mod 的输出。</summary>
        private const string LogTag = "[Hay From Everywhere]";

        static HayFE_Startup()
        {
            try
            {
                // 参数是本 mod 的 patch ID，全局唯一即可，与 About.xml 的 packageId 保持一致。
                // 显式传入本程序集，确保 PatchAll 扫描到的是这个 DLL。
                Harmony harmony = new Harmony("pooiwoop.hayfromeverywhere");
                harmony.PatchAll(Assembly.GetExecutingAssembly());

                // ---- 启动诊断：确认补丁真的挂上了 ----
                // 砍树 / 割杂草 / 收作物在 1.6 里都汇聚到 Plant.PlantCollected 这一个出口
                // （由 JobDriver_PlantWork 调用，且无子类 override），所以只挂这一个方法即可全覆盖。
                bool patched = false;
                foreach (MethodBase method in harmony.GetPatchedMethods())
                {
                    if (method != null && method.DeclaringType == typeof(Plant) && method.Name == "PlantCollected")
                    {
                        patched = true;
                        break;
                    }
                }

                if (patched)
                {
                    Log.Message(LogTag + " Harmony 补丁已成功挂到 Plant.PlantCollected（砍树 / 割杂草 / 收作物的统一出口），mod 已生效。");
                }
                else
                {
                    Log.Error(LogTag + " 补丁未能挂到 Plant.PlantCollected——游戏版本可能已更改收获方法，或与其它 mod 冲突。本 mod 不会掉落干草。");
                }

                // 顺便确认干草 / 干草原的 Def 查到了（查不到时 Postfix 会静默不掉落）。
                if (HayFE_Refs.HayDef == null || HayFE_Refs.HaygrassDef == null)
                {
                    Log.Error(LogTag + " 找不到干草(Hay) 或 干草原(Haygrass) 的 Def，本 mod 不会掉落干草。请确认游戏版本为 1.6。");
                }
            }
            catch (Exception ex)
            {
                Log.Error(LogTag + " 应用 Harmony 补丁时发生异常: " + ex);
            }
        }
    }

    /// <summary>
    /// 核心补丁：拦截 Plant.PlantCollected()。
    ///
    /// PlantCollected 是原版的"植物被收获"方法——不管是收割粮食作物、
    /// 割路边的草，还是砍树，只要小人通过工作指令把一株植物收掉，
    /// 最终都会调用它（原版收获物也是在这个方法里生成的）。
    /// 所以只要在这里追加"额外生成干草"的逻辑，所有植物就都覆盖到了。
    ///
    /// [HarmonyPatch(typeof(Plant), "PlantCollected")] 的意思是：
    /// 把下面的补丁方法挂到 RimWorld.Plant 类的 PlantCollected 方法上。
    /// </summary>
    [HarmonyPatch(typeof(Plant), "PlantCollected")]
    public static class HayFE_PlantCollected_Patch
    {
        /// <summary>
        /// 诊断用：只在每次进游戏后的前几次收获时打印计算日志，避免刷屏。
        /// 用来确认补丁有没有真的触发、以及算出来的数量是多少。
        /// </summary>
        private static int diagLogsLeft = 3;

        /// <summary>
        /// 用来在"收获前"临时保存植物状态的小容器。
        ///
        /// 为什么需要它：PlantCollected 执行完后，这株植物通常已经被销毁了
        /// （从地图上移除），它的位置、生长度等数据会失效。
        /// 所以我们先在 Prefix（原版方法执行【之前】跑）里把需要的数据存起来，
        /// 再在 Postfix（原版方法执行【之后】跑）里用。
        ///
        /// Harmony 约定：Postfix 里名为 __state 的参数，
        /// 拿到的就是 Prefix 通过 out __state 存进去的对象。
        /// </summary>
        private class CapturedState
        {
            public string defName;     // 植物的 defName（仅用于诊断日志）
            public Map map;            // 植物所在的地图
            public IntVec3 cell;       // 植物所在的格子坐标
            public float growth;       // 生长程度（0.0 ~ 1.0，1.0 = 完全成熟）
            public bool isTree;        // 是不是树
            public bool isSowable;     // 能不能被玩家播种（是 → 视为"粮食作物"）
            public bool yieldsHay;     // 收获物本身是不是干草（即：这株是不是干草原）
        }

        /// <summary>
        /// Prefix：在原版收获逻辑执行【之前】运行，负责保存植物状态。
        ///
        /// __instance 是 Harmony 约定参数：被 patch 方法所属的那个对象，
        /// 这里就是这株被收获的植物（Plant 类型）。
        /// </summary>
        private static void Prefix(Plant __instance, out CapturedState __state)
        {
            __state = new CapturedState
            {
                defName = __instance.def.defName,
                map = __instance.Map,
                cell = __instance.Position,
                growth = __instance.Growth,
                // def.plant 是这株植物的"植物属性"，IsTree / sowTags / harvestedThingDef
                // 都是原版植物定义里就有的字段
                isTree = __instance.def.plant.IsTree,
                isSowable = __instance.def.plant.sowTags != null && __instance.def.plant.sowTags.Count > 0,
                yieldsHay = __instance.def.plant.harvestedThingDef != null
                            && __instance.def.plant.harvestedThingDef == HayFE_Refs.HayDef
            };
        }

        /// <summary>
        /// Postfix：在原版收获逻辑执行【之后】运行，负责额外生成干草。
        ///
        /// __state：Prefix 里存好的植物状态（见上）。
        /// __args：Harmony 约定参数，原版方法的所有参数组成的数组。
        ///         PlantCollected 的第一个参数是收获者（Pawn），我们从里面把它找出来。
        ///         用 __args 而不是直接声明 "Pawn collector" 参数，
        ///         是为了兼容：万一游戏更新改了方法签名，补丁也不会失效。
        /// </summary>
        private static void Postfix(CapturedState __state, object[] __args)
        {
            HayFESettings settings = HayFEMod.Settings;

            // 各种安全校验：任一条件不满足就不掉干草，直接返回
            if (settings == null || __state == null) return;        // 设置或状态异常
            if (__state.map == null) return;                        // 找不到地图
            if (__state.growth <= 0f) return;                       // 刚种下的苗，不给
            if (__state.yieldsHay && !settings.includeHaygrass) return; // 干草原，且设置里没勾选
            if (HayFE_Refs.HayDef == null || HayFE_Refs.HaygrassDef == null) return; // 找不到干草 Def

            // 从原版方法的参数里找出"收获者"这个小人（可能为 null，比如某些特殊情况）
            Pawn collector = null;
            if (__args != null)
            {
                foreach (object arg in __args)
                {
                    collector = arg as Pawn;
                    if (collector != null) break;
                }
            }

            // 按植物种类选择掉落比例：树 > 可种植(作物) > 其余都算野生杂草
            float percent = __state.isTree ? settings.treePercent
                          : __state.isSowable ? settings.cropPercent
                          : settings.weedPercent;
            if (percent <= 0f) return; // 比例被玩家在设置里调成 0，不掉

            // ========== 核心计算公式 ==========
            // 干草数量 = 成熟干草产量 × 这株植物的生长度 × 种类比例 × 小人的种植收获率
            //
            // "成熟干草产量"直接读原版干草原的定义值（原版为 18），
            // 不写死数字，这样即使其他 mod 改了干草原产量也能自动适配。
            float matureHayYield = HayFE_Refs.HaygrassDef.plant.harvestYield;

            float amount = matureHayYield * __state.growth * percent;

            // 和原版收获完全一致地乘上小人的 PlantHarvestYield（种植收获率）属性——
            // 种植技能越高，属性越高，收获的干草就越多
            if (collector != null)
            {
                amount *= collector.GetStatValue(StatDefOf.PlantHarvestYield);
            }

            // 原版收获同款取整方式：GenMath.RoundRandom 做"概率取整"，
            // 比如 13.5 会有 50% 概率出 13、50% 概率出 14，
            // 长期平均值正好是 13.5，比直接四舍五入更平滑
            int count = GenMath.RoundRandom(amount);

            // 诊断日志（每次进游戏只打印前几次收获）：确认补丁触发 + 展示算出来的数量。
            // 如果这条日志一直不出现，说明补丁没生效（多半是没重新编译 / Mods 目录里是旧 DLL）。
            if (diagLogsLeft > 0)
            {
                diagLogsLeft--;
                Log.Message($"[Hay From Everywhere] 收获诊断: 植物={__state.defName} 生长度={__state.growth:0.##} 比例={percent:0.##} 干草数量={count}");
            }

            if (count <= 0) return;

            // 造出干草物品并设置数量
            Thing hay = ThingMaker.MakeThing(HayFE_Refs.HayDef);
            hay.stackCount = count;

            // 优先让收获的小人拿在手上；拿不下（比如手上已经捧着刚收的稻米）
            // 就放在植物原来所在的格子附近——和原版"收获物掉在地上"的表现一致
            if (collector == null || !collector.carryTracker.TryStartCarry(hay))
            {
                GenPlace.TryPlaceThing(hay, __state.cell, __state.map, ThingPlaceMode.Near);
            }
        }
    }
}
