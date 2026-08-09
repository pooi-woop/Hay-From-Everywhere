using UnityEngine;
using Verse;

namespace HayFE.HayFromEverywhere
{
    /// <summary>
    /// mod 入口类：游戏加载本 mod 时会自动创建它的实例。
    ///
    /// 继承 Verse.Mod 后可以做两件事：
    ///   1. 通过 GetSettings&lt;T&gt;() 拿到设置对象（本 mod 的核心配置）；
    ///   2. 重写 DoSettingsWindowContents() 画出"mod 设置"界面
    ///     （游戏主菜单 → 选项 → Mod 设置 → 找到本 mod 即可看到）。
    /// </summary>
    public class HayFEMod : Mod
    {
        /// <summary>
        /// 静态的设置引用，方便 Harmony 补丁在任何地方直接读取当前设置。
        /// （静态 = 全程序共享一份，不需要层层传参。）
        /// </summary>
        public static HayFESettings Settings;

        /// <summary>
        /// 构造函数：mod 被加载时游戏调用一次。
        /// GetSettings 会自动读取玩家上次的配置（没有则用默认值）。
        /// </summary>
        public HayFEMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<HayFESettings>();
        }

        /// <summary>
        /// 本 mod 在"Mod 设置"列表里显示的名字。
        /// </summary>
        public override string SettingsCategory()
        {
            return "Hay From Everywhere";
        }

        /// <summary>
        /// 绘制设置窗口的内容。游戏每帧都会调用，所以这里只放纯绘制的代码。
        ///
        /// Listing_Standard 是原版提供的"竖排列表"布局工具：
        /// 每加一个控件它自动往下排，不用自己算坐标。
        /// </summary>
        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);

            // 复选框：干草原是否也额外掉落干草
            listing.CheckboxLabeled(
                "收获干草原（Haygrass）时也额外掉落干草",
                ref Settings.includeHaygrass,
                "干草原的收获物本来就是干草。勾选后会按\"粮食作物\"的比例再额外掉落一份。");

            listing.Gap(12f);

            // 说明文字
            listing.Label("掉落比例（以\"一株成熟干草原的干草产量\"为 100%）：");
            listing.Gap(4f);

            // 三条百分比滑条
            DrawPercentSlider(listing, "野生杂草（蒲公英、草丛、浆果丛等）", ref Settings.weedPercent);
            DrawPercentSlider(listing, "粮食作物（水稻、土豆等可种植植物）", ref Settings.cropPercent);
            DrawPercentSlider(listing, "树木", ref Settings.treePercent);

            listing.Gap(12f);
            listing.Label("提示：实际掉落量 = 成熟干草产量 × 植物当前生长度 × 上述比例 × 小人的种植收获率。");

            listing.End();
        }

        /// <summary>
        /// 画一行"标签 + 滑条 + 百分比数字"的控件。
        ///
        /// 原版没有现成的百分比滑条控件，这里用 Widgets.HorizontalSlider 拼一个：
        ///   左边约一半宽度放文字标签，中间是滑条，最右边显示当前数值。
        /// 滑条范围 0% ~ 150%，按 1% 步进取整。
        /// </summary>
        private static void DrawPercentSlider(Listing_Standard listing, string label, ref float value)
        {
            // 向列表申请一行 24 像素高的区域
            Rect row = listing.GetRect(24f);

            float labelWidth = row.width * 0.45f;
            float valueWidth = 48f;

            Rect labelRect = new Rect(row.x, row.y, labelWidth, row.height);
            Rect sliderRect = new Rect(row.x + labelWidth + 8f, row.y, row.width - labelWidth - valueWidth - 16f, row.height);
            Rect valueRect = new Rect(row.xMax - valueWidth, row.y, valueWidth, row.height);

            Widgets.Label(labelRect, label);

            // 画滑条并读回玩家拖动后的值（0.0 ~ 1.5）
            value = Widgets.HorizontalSlider(sliderRect, value, 0f, 1.5f);

            // 按 1% 步进取整，避免出现 73.684% 这种零头
            value = Mathf.Round(value * 100f) / 100f;

            // "P0" = 百分比格式，如 0.75 显示为 "75%"
            Widgets.Label(valueRect, value.ToString("P0"));

            listing.Gap(4f);
        }
    }
}
