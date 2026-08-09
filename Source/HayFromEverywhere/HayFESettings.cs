using Verse;

namespace HayFE.HayFromEverywhere
{
    /// <summary>
    /// mod 设置数据类。
    ///
    /// 继承自 Verse.ModSettings 的类，游戏会自动帮我们把字段保存到
    /// 配置文件里（Windows 下位于 %AppData% 之外的 Ludeon 配置目录），
    /// 下次进游戏自动读回来。我们要做的只有两件事：
    ///   1. 在这里声明字段和默认值；
    ///   2. 在 ExposeData() 里登记每个字段（Scribe 系统负责读写）。
    /// </summary>
    public class HayFESettings : ModSettings
    {
        /// <summary>
        /// 收获干草原（Haygrass）时是否也额外掉落干草。
        /// 干草原的收获物本来就是干草，默认不再额外掉落。
        /// </summary>
        public bool includeHaygrass = false;

        /// <summary>
        /// 野生杂草的掉落比例：相对于"一株成熟干草原产出的干草"的百分比。
        /// 0.75 = 75%。野生杂草指：不是树、也不能被种植的野生植物，
        /// 例如蒲公英、草丛、浆果丛、龙舌兰、安布罗斯等。
        /// </summary>
        public float weedPercent = 0.75f;

        /// <summary>
        /// 粮食作物的掉落比例（默认 40%）。
        /// 判定标准：能被玩家在种植区播种的植物（水稻、土豆、棉花等）。
        /// </summary>
        public float cropPercent = 0.40f;

        /// <summary>
        /// 树木的掉落比例（默认 75%）。
        /// 判定标准：原版标记为"树"的植物（橡树、杨树、柚木等）。
        /// </summary>
        public float treePercent = 0.75f;

        /// <summary>
        /// 游戏保存/读取设置时会调用这个方法。
        /// Scribe_Values.Look 是双向的：保存时写入、读取时读出。
        /// 第三个参数是"配置里没有这一项时的默认值"。
        /// </summary>
        public override void ExposeData()
        {
            base.ExposeData();

            Scribe_Values.Look(ref includeHaygrass, "includeHaygrass", false);
            Scribe_Values.Look(ref weedPercent, "weedPercent", 0.75f);
            Scribe_Values.Look(ref cropPercent, "cropPercent", 0.40f);
            Scribe_Values.Look(ref treePercent, "treePercent", 0.75f);
        }
    }
}
