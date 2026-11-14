using System;
using System.Collections.Generic;
using System.Globalization;
using BallGame.Core;
using BallGame.Domain;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 右侧参战名单栏（对应 Python 原版侧边栏）。
///
/// 结构（自上而下）：固定标题栏「面板」→ 固定折叠行「方块属性：」→ 可滚动内容区（详情卡 → 「存活方块：」折叠行 → 阵营卡片）→ 滚动条。
/// 内容区超出可视范围的部分按原版裁掉：这里先画全部内容，再用侧栏底色把内容区外的区域盖回来，最后画固定元素。
///
/// 详情卡的行顺序、数字写法、说明框、阵营卡片颜色与圆点都照 Python 版（tag python-version-final）实现：
/// 标题（阵营）→ 生命 → 护盾 → 攻击（带算式）→ 移速 → 尺寸 → 质量 → 价格 → 防御 → 技能 → 特殊效果 → buff → 标签。
/// 技能/特殊效果/buff 的名字可以点开，在名字行下面弹出浅色说明框（说明框会在排版时插进去，后面的行会往下让）。
/// </summary>
public static class SidebarDrawer
{
    // ---------- 侧边栏整体几何（原版主程序.py:6440-6497） ----------
    public const float X = 800f;
    public const float Width = 260f;
    public const float HeaderHeight = 56f;
    public const float Margin = 12f;
    public const float ToggleHeight = 34f;

    /// <summary>可滚动内容区：x=800+12，y=56+34+12，宽=260-24-8-4，高=900-56-34-24。</summary>
    public const float ViewX = X + Margin;
    public const float ViewY = HeaderHeight + ToggleHeight + Margin;
    public const float ViewWidth = Width - Margin * 2 - ScrollbarWidth - ScrollbarGap;
    public const float ViewHeight = 900f - HeaderHeight - ToggleHeight - Margin * 2;

    // ---------- 内容排布常量（原版 config.py:936-1023） ----------
    private const float ContentMargin = 12f;
    private const float SectionGap = 14f;
    private const int DetailTitleFontSize = 18;
    private const int DetailFontSize = 15;
    private const float DetailTitleLineHeight = 24f;
    private const float DetailLineHeight = 21f;
    private const float DetailSectionGap = 6f;
    private const float DetailItemGap = 4f;
    private const string DetailHintText = "战斗开始后点击方块查看";
    private const string DetailEmptyText = "无";
    private const string TitleString = "方块属性：";
    private const string RosterString = "存活方块：";
    private const string EmptyRosterText = "暂无参战方块";
    private const string MissingDescriptionText = "（暂无描述）";
    private const float CardPadding = 10f;
    private const float CardRadius = 8f;
    private const float CardTextIndent = 16f;
    private const float AccentWidth = 4f;
    private const float FactionFontSize = 18f;
    private const float FactionLineHeight = 26f;
    private const float BlockFontSize = 17f;
    private const float BlockLineHeight = 24f;
    private const float HeaderUnitGap = 6f;
    private const float UnitGap = 4f;
    private const float ToggleTriangleHalf = 7f;
    private const float ToggleTriangleGap = 4f;
    private const float HeaderPaddingLeft = 18f;

    // 说明框（原版 SIDEBAR_SKILL_DESC_*）
    private const int DescFontSize = 14;
    private const float DescLineHeight = 20f;
    private const float DescPadding = 8f;
    private const float DescGap = 4f;
    private const float DescIndent = 6f;

    // ---------- 滚动条（原版 SIDEBAR_SCROLLBAR_*） ----------
    private const float ScrollbarWidth = 8f;
    private const float ScrollbarGap = 4f;
    private const float ScrollbarMargin = 6f;
    private const float ScrollbarMinThumb = 28f;
    private const float ScrollbarTrackHeight = 900f - HeaderHeight - ToggleHeight - Margin;
    private const float ScrollbarTrackY = HeaderHeight + ToggleHeight + ScrollbarMargin;
    private const float ScrollbarTrackX = X + Width - ScrollbarMargin - ScrollbarWidth;

    /// <summary>滚轮每格滚动的像素数（界面层调用 SidebarScroll 时用）。</summary>
    public const float ScrollStep = 44f;

    // ---------- 颜色（原版 config.py 侧栏色值） ----------
    private static readonly Color TextColor = Color.Color8(42, 45, 50);
    private static readonly Color UnitTextColor = Color.Color8(62, 66, 72);
    private static readonly Color ToggleHoverColor = Color.Color8(225, 232, 241);
    private static readonly Color EmptyColor = Color.Color8(150, 155, 162);
    private static readonly Color NeutralColor = Color.Color8(125, 130, 136);
    private static readonly Color HiddenFactionColor = Color.Color8(150, 100, 195);
    private static readonly Color DescBoxBackground = Color.Color8(238, 243, 249);
    private static readonly Color DescBoxBorder = Color.Color8(198, 206, 216);
    private static readonly Color DescBoxText = Color.Color8(60, 66, 74);
    private static readonly Color ScrollbarTrackColor = Color.Color8(214, 219, 225);
    private static readonly Color ScrollbarThumbColor = Color.Color8(150, 158, 166);
    private static readonly Color ScrollbarThumbHoverColor = Color.Color8(118, 128, 140);

    private enum RowKind
    {
        Line,
        Gap,
        DescBox,
    }

    /// <summary>详情卡里的一行：普通文字行 / 空行间距 / 说明框。</summary>
    private sealed class DetailRow
    {
        public RowKind Kind;
        public string Text = "";
        public List<string> TextLines = new();
        public int FontSize;
        public bool Bold;
        public Color Color;
        public float Indent;
        public float Height;

        /// <summary>可点击行的标识（如 "skill:xxx"），说明框行没有。</summary>
        public string? DetailKey;
    }

    /// <summary>详情卡排版结果：行列表、总高度、可点击行的相对位置。</summary>
    private sealed class DetailLayout
    {
        public List<DetailRow> Rows { get; } = new();
        public float Height { get; set; }
        public List<(string Key, float RelativeY, float RowHeight)> Clicks { get; } = new();
    }

    /// <summary>一个阵营分组（标题可能折行，每个方块的名字也可能折行）。</summary>
    private sealed class RosterSection
    {
        public string Label = "";
        public Color Color;
        public List<string> HeaderLines { get; } = new();
        public List<List<string>> UnitLines { get; } = new();
        public float Height { get; set; }
    }

    /// <summary>
    /// 画右侧参战名单栏，返回内容总高度（界面层用来限制滚动范围）。
    /// 滚动量、展开状态、可点击矩形都记在 <paramref name="scroll"/> 上。
    /// </summary>
    public static float Draw(CanvasItem target, GameSession session, BattleWorld? world, BallState? selected, SidebarScroll scroll)
    {
        // ① 整列底色
        target.DrawRect(new Rect2(X, 0, Width, 900), UiTheme.SidebarBackground);

        // 选中方块已经不在场上（阵亡/回收）时，详情按原版自动清空。
        BallState? detailBall = selected;
        if (detailBall is not null && (world is null || !world.Balls.Contains(detailBall) || !detailBall.IsAlive))
        {
            detailBall = null;
        }

        // ② 先按原版规则生成详情卡与名单，算好内容总高度。
        DetailLayout? layout = null;
        float detailHeight = 0f;
        if (scroll.DetailExpanded)
        {
            layout = BuildDetailLayout(session, detailBall, scroll);
            detailHeight = layout.Height;
        }

        List<RosterSection> sections = BuildRosterSections(world);
        float rosterHeight = 0f;
        foreach (RosterSection section in sections)
        {
            rosterHeight += section.Height + SectionGap;
        }

        if (sections.Count > 0)
        {
            rosterHeight -= SectionGap; // 最后一张卡片下面不加间隙
        }

        float contentHeight = ToggleHeight;
        if (scroll.RosterExpanded)
        {
            contentHeight += ContentMargin + rosterHeight;
        }

        if (detailHeight > 0)
        {
            contentHeight += detailHeight + SectionGap;
        }

        scroll.ContentHeight = contentHeight;

        // ③ 可滚动内容：详情卡 → “存活方块”折叠行 → 阵营卡片。
        float viewTop = ViewY;
        float viewBottom = ViewY + ViewHeight;
        float cardY = viewTop - scroll.Value;

        scroll.DetailHits.Clear();
        scroll.DetailCardRect = default;
        if (layout is not null && detailHeight > 0f)
        {
            scroll.DetailCardRect = new Rect2(ViewX, cardY, ViewWidth, detailHeight);
            foreach ((string key, float relativeY, float rowHeight) in layout.Clicks)
            {
                scroll.DetailHits.Add((key, new Rect2(ViewX + CardPadding, cardY + relativeY, ViewWidth - CardPadding * 2, rowHeight)));
            }

            DrawDetailCard(target, layout, detailBall, cardY, viewTop, viewBottom);
            cardY += detailHeight + SectionGap;
        }

        // “存活方块：”折叠行在滚动内容里，跟着名单一起滚。
        var rosterHeaderRect = new Rect2(ViewX, cardY, ViewWidth, ToggleHeight);
        scroll.RosterHeaderRect = rosterHeaderRect;
        DrawToggleRow(target, rosterHeaderRect, RosterString, scroll.RosterExpanded, scroll.Mouse);
        cardY += ToggleHeight + ContentMargin;

        if (scroll.RosterExpanded)
        {
            if (sections.Count == 0)
            {
                // 场上没有方块：标题行下面显示灰色提示（顶边至少压在可视区上方 18px 处）。
                float hintTop = Math.Max(viewTop + 18f, cardY + 6f);
                DrawRowCenteredX(target, EmptyRosterText, 17, EmptyColor, ViewX + ViewWidth * 0.5f, hintTop, 17f);
            }
            else
            {
                foreach (RosterSection section in sections)
                {
                    // 只画和可视区有交集的卡片（完全滚出去的跳过）。
                    if (cardY + section.Height >= viewTop && cardY <= viewBottom)
                    {
                        DrawRosterCard(target, section, cardY);
                    }

                    cardY += section.Height + SectionGap;
                }
            }
        }

        // ④ 模拟原版裁剪：把内容区以外的部分用底色盖回去，再补左边框。
        target.DrawRect(new Rect2(X, 0, Width, viewTop), UiTheme.SidebarBackground);
        target.DrawRect(new Rect2(X, viewBottom, Width, 900f - viewBottom), UiTheme.SidebarBackground);
        target.DrawRect(new Rect2(X, 0, 2, 900), UiTheme.SidebarBorder);

        // ⑤ 固定标题栏（滚动时不动）
        target.DrawRect(new Rect2(X, 0, Width, HeaderHeight), UiTheme.SidebarHeaderBackground);
        target.DrawRect(new Rect2(X, HeaderHeight - 2, Width, 2), UiTheme.SidebarHeaderBorder);
        DrawRowText(target, "面板", 24, true, UiTheme.SidebarHeaderText, X + HeaderPaddingLeft, 0f, HeaderHeight);

        // ⑥ 固定“方块属性：”折叠行（滚动时不动）
        var toggleRect = new Rect2(X, HeaderHeight, Width, ToggleHeight);
        scroll.ToggleRect = toggleRect;
        DrawToggleRow(target, toggleRect, TitleString, scroll.DetailExpanded, scroll.Mouse);

        // ⑦ 滚动条：内容比可视区高时才出现
        DrawScrollbar(target, contentHeight, scroll);

        return contentHeight;
    }

    // ------------------------------------------------------------------
    // 详情卡排版
    // ------------------------------------------------------------------

    /// <summary>按 Python 原版 build_sidebar_detail_layout 生成详情卡的所有行（展开的说明框一并排版）。</summary>
    private static DetailLayout BuildDetailLayout(GameSession session, BallState? ball, SidebarScroll scroll)
    {
        var layout = new DetailLayout();
        List<DetailRow> rows = layout.Rows;
        float textWidth = ViewWidth - CardPadding * 2;

        void AddLine(
            string text,
            int fontSize,
            bool bold = false,
            Color? color = null,
            float indent = 0f,
            int maxLines = 2,
            float gapBefore = 0f,
            bool breakAnywhere = true,
            string? detailKey = null)
        {
            if (gapBefore > 0f)
            {
                rows.Add(new DetailRow { Kind = RowKind.Gap, Height = gapBefore });
            }

            float lineHeight = fontSize >= DetailTitleFontSize ? DetailTitleLineHeight : DetailLineHeight;
            foreach (string part in WrapText(text, fontSize, textWidth - indent, bold, maxLines, breakAnywhere))
            {
                rows.Add(new DetailRow
                {
                    Kind = RowKind.Line,
                    Text = part,
                    FontSize = fontSize,
                    Bold = bold,
                    Color = color ?? UnitTextColor,
                    Indent = indent,
                    Height = lineHeight,
                    DetailKey = detailKey,
                });
            }
        }

        void AddDescriptionBox(string? description)
        {
            string desc = string.IsNullOrWhiteSpace(description) ? MissingDescriptionText : description.Trim();
            float descWidth = Math.Max(20f, textWidth - DescIndent - DescPadding * 2);
            List<string> descLines = WrapText(desc, DescFontSize, descWidth, false, 10);
            float boxHeight = descLines.Count * DescLineHeight + DescPadding * 2;
            rows.Add(new DetailRow { Kind = RowKind.Gap, Height = DescGap });
            rows.Add(new DetailRow
            {
                Kind = RowKind.DescBox,
                TextLines = descLines,
                Indent = DescIndent,
                Height = boxHeight,
            });
        }

        // 加一条“· 名字”行；如果这个名字已展开，就在下一行插说明框（原版同款）。
        void AddDetailItem(string key, string text, string? description)
        {
            AddLine(text, DetailFontSize, indent: 6f, gapBefore: DetailItemGap, detailKey: key);
            if (scroll.ExpandedDetails.Contains(key))
            {
                AddDescriptionBox(description);
            }
        }

        // ---- 还没选中方块：只显示一句提示 ----
        if (ball is null)
        {
            AddLine(DetailHintText, DetailFontSize, color: EmptyColor, maxLines: 2);
        }
        else
        {
            BlockDef? def = session.Data.Blocks.TryGetValue(ball.Id, out BlockDef? blockDef) ? blockDef : null;
            double defMaxHp = def?.MaxHp ?? ball.MaxHp;
            double defAttack = def?.Attack ?? ball.Attack;
            double defSpeed = def?.Speed ?? ball.CruisingSpeed;
            double defSize = def?.Size ?? ball.InitialSize;
            double defMass = def?.Mass ?? ball.Mass;
            double defPrice = def?.Price ?? 0.0;
            double defDefense = def?.Defense ?? ball.Defense;

            // ---- 标题：方块显示名（阵营） ----
            AddLine(ball.Name + "（" + TeamText(ball) + "）", DetailTitleFontSize, bold: true, color: TextColor, maxLines: 2);

            // ---- 生命：当前/最大（最大生命有加成时单独标一行） ----
            AddLine("生命：" + Number(ball.Hp) + "/" + Number(ball.MaxHp), DetailFontSize);
            double maxHpBonus = ball.MaxHp - defMaxHp;
            if (maxHpBonus > 0.005)
            {
                AddLine("（最大生命 +" + Number(maxHpBonus) + "）", DetailFontSize, indent: 6f);
            }

            // ---- 护盾：没有（0）时不写 ----
            if (ball.Shield > 0.005)
            {
                AddLine("护盾：" + Number(ball.Shield), DetailFontSize);
            }

            // ---- 攻击：最终值 + 原版算式（只有存在加成时才多写算式行） ----
            double chargeAttack = ball.ChargeBoosted ? session.Rules.ChargeBoostAttackBonus : 0.0;
            ValueBonus record = ball.GetValueBonus(ValueMath.ValueAttack);
            double slowAttack = ball.Statuses.TryGetValue("ice_slow", out StatusInstance? slowStatus)
                ? slowStatus.GetParam("attack_bonus")
                : 0.0;
            double attackPercent = record.StandardBonus + slowAttack;
            double attackExtraMultiplier = record.ExtraBonus;
            double attackSpecialMultiplier = 1.0;
            foreach (double zoneMultiplier in record.SpecialZones.Values)
            {
                attackSpecialMultiplier *= zoneMultiplier;
            }

            double attackFinalMultiplier = record.FinalMultiplier;
            double attackExtraDamage = record.ExtraDamage;
            double attackFinal = ValueMath.CurrentAttackValue(ball, session.Rules);
            bool hasAttackBonus = Math.Abs(chargeAttack) > 0.005
                || Math.Abs(attackPercent) > 0.005
                || Math.Abs(attackExtraMultiplier) > 0.005
                || Math.Abs(attackSpecialMultiplier - 1.0) > 0.005
                || Math.Abs(attackFinalMultiplier - 1.0) > 0.005
                || Math.Abs(attackExtraDamage) > 0.005;

            if (ball.Frozen)
            {
                AddLine("攻击：0（冰冻中）", DetailFontSize);
            }
            else if (hasAttackBonus)
            {
                double attackFlat = defAttack + chargeAttack;
                string flatText = Math.Abs(chargeAttack) > 0.005
                    ? "(" + Number(defAttack) + "+" + Number(chargeAttack) + ")"
                    : "(" + Number(attackFlat) + ")";
                string formula = flatText;
                if (Math.Abs(attackPercent) > 0.005 || Math.Abs(attackExtraMultiplier) > 0.005)
                {
                    string factor = "1" + SignedNumber(attackExtraMultiplier) + Percent(attackPercent);
                    formula = flatText + " × (" + factor + ")";
                }

                if (Math.Abs(attackSpecialMultiplier - 1.0) > 0.005)
                {
                    formula += " × " + Number(attackSpecialMultiplier);
                }

                if (Math.Abs(attackFinalMultiplier - 1.0) > 0.005)
                {
                    formula += " × " + Number(attackFinalMultiplier);
                }

                if (Math.Abs(attackExtraDamage) > 0.005)
                {
                    formula += " " + SignedNumber(attackExtraDamage);
                }

                if (formula == flatText)
                {
                    formula = "基础 " + flatText;
                }

                AddLine("攻击：" + Number(attackFinal), DetailFontSize);
                AddLine("（" + formula + "）", DetailFontSize, indent: 6f, maxLines: 2);
            }
            else
            {
                AddLine("攻击：" + Number(attackFinal), DetailFontSize);
            }

            // ---- 移速：当前实际速度（巡航速度有加成时标出来） ----
            double currentSpeed = ball.Speed;
            double cruiseTotal = ball.CruisingSpeed + ball.SpeedBonusLeft
                + (ball.ChargeBoosted ? session.Rules.ChargeBoostSpeedBonus : 0.0);
            double speedBonus = cruiseTotal - defSpeed;
            AddLine("移速：" + Number(currentSpeed), DetailFontSize);
            if (Math.Abs(speedBonus) > 0.005 || Math.Abs(currentSpeed - cruiseTotal) > 0.05)
            {
                string extra = Math.Abs(speedBonus) > 0.005 ? "，+" + Number(speedBonus) : "";
                AddLine("（巡航 " + Number(cruiseTotal) + extra + "）", DetailFontSize, indent: 6f);
            }

            // ---- 尺寸：当前值（比图鉴大/小时带正负号标出来） ----
            double sizeBonus = ball.Size - defSize;
            string sizeText = "尺寸：" + Number(ball.Size);
            if (Math.Abs(sizeBonus) > 0.005)
            {
                sizeText += "（" + SignedNumber(sizeBonus) + "）";
            }

            AddLine(sizeText, DetailFontSize);

            // ---- 质量：目前只读图鉴的 mass ----
            AddLine("质量：" + Number(defMass), DetailFontSize);

            // ---- 价格：普通模式显示图鉴价（赌斗场实际成交价字段暂未实现） ----
            AddLine("价格：" + Number(defPrice), DetailFontSize);

            // ---- 防御：没有（0）时不写 ----
            if (ball.Defense > 0.005)
            {
                string defenseText = "防御：" + Number(ball.Defense);
                double defenseBonus = ball.Defense - defDefense;
                if (Math.Abs(defenseBonus) > 0.005)
                {
                    defenseText += "（" + SignedNumber(defenseBonus) + "）";
                }

                AddLine(defenseText, DetailFontSize);
            }

            // ---- 技能：段标题 + 每个技能一行“· 名字”，点名字展开说明框 ----
            AddLine("技能：", DetailFontSize, bold: true, color: TextColor, gapBefore: DetailSectionGap);
            if (ball.SkillIds.Count == 0)
            {
                AddLine("· " + DetailEmptyText, DetailFontSize, color: EmptyColor, indent: 6f, gapBefore: DetailItemGap);
            }
            else
            {
                foreach (string skillId in ball.SkillIds)
                {
                    AddDetailItem("skill:" + skillId, "· " + session.SkillName(skillId), session.SkillDescription(skillId));
                }
            }

            // ---- 特殊效果 ----
            AddLine("特殊效果：", DetailFontSize, bold: true, color: TextColor, gapBefore: DetailSectionGap);
            if (ball.EffectIds.Count == 0)
            {
                AddLine("· " + DetailEmptyText, DetailFontSize, color: EmptyColor, indent: 6f, gapBefore: DetailItemGap);
            }
            else
            {
                foreach (string effectId in ball.EffectIds)
                {
                    AddDetailItem("effect:" + effectId, "· " + session.EffectName(effectId), session.EffectDescription(effectId));
                }
            }

            // ---- buff：烧伤显示等级/层数，其它状态显示剩余秒数 ----
            AddLine("buff：", DetailFontSize, bold: true, color: TextColor, gapBefore: DetailSectionGap);
            if (ball.Statuses.Count == 0)
            {
                AddLine("· " + DetailEmptyText, DetailFontSize, color: EmptyColor, indent: 6f, gapBefore: DetailItemGap);
            }
            else
            {
                foreach (StatusInstance status in ball.Statuses.Values)
                {
                    string suffix = "";
                    if (status.Id == "burn")
                    {
                        suffix = "（等级 " + Number(status.GetParam("level")) + "，层数 "
                            + Number(status.GetParam("stacks")) + "）";
                    }
                    else if (status.TimeLeft < 1e8)
                    {
                        suffix = "（剩余 " + Number(Math.Max(0.0, status.TimeLeft)) + " 秒）";
                    }

                    AddDetailItem("buff:" + status.Id, "· " + status.Name + suffix, session.StatusDescription(status.Id));
                }
            }

            // ---- 标签：中文名之间用“、+零宽空格”连接（折行不劈开词） ----
            AddLine("标签：", DetailFontSize, bold: true, color: TextColor, gapBefore: DetailSectionGap);
            List<string> tagNames = TagNames(session, ball);
            if (tagNames.Count == 0)
            {
                AddLine("· " + DetailEmptyText, DetailFontSize, color: EmptyColor, indent: 6f, gapBefore: DetailItemGap);
            }
            else
            {
                AddLine("· " + string.Join("、\u200B", tagNames), DetailFontSize, indent: 6f,
                    maxLines: 4, breakAnywhere: false, gapBefore: DetailItemGap);
            }
        }

        float total = CardPadding * 2;
        foreach (DetailRow row in rows)
        {
            total += row.Height;
        }

        layout.Height = total;

        float cursor = CardPadding;
        foreach (DetailRow row in rows)
        {
            if (row.Kind != RowKind.Gap && row.DetailKey is not null)
            {
                layout.Clicks.Add((row.DetailKey, cursor, row.Height));
            }

            cursor += row.Height;
        }

        return layout;
    }

    /// <summary>详情卡绘制：白底圆角卡 + 左侧方块颜色竖条，再逐行画文字/说明框。</summary>
    private static void DrawDetailCard(
        CanvasItem target,
        DetailLayout layout,
        BallState? ball,
        float cardY,
        float viewTop,
        float viewBottom)
    {
        var cardRect = new Rect2(ViewX, cardY, ViewWidth, layout.Height);
        if (cardRect.Position.Y + cardRect.Size.Y < viewTop || cardRect.Position.Y > viewBottom)
        {
            return;
        }

        Color accent = ball is null ? NeutralColor : BallColor(ball);
        UiTheme.DrawRoundedRect(target, cardRect, UiTheme.CardBackground, UiTheme.CardBorder, 1, (int)CardRadius);
        UiTheme.DrawRoundedRect(
            target,
            new Rect2(cardRect.Position.X + 1, cardRect.Position.Y + 1, AccentWidth, Math.Max(0f, cardRect.Size.Y - 2)),
            accent,
            null,
            0,
            (int)Math.Max(1f, AccentWidth * 0.5f));

        float textX = cardRect.Position.X + CardPadding;
        float top = cardRect.Position.Y + CardPadding;
        foreach (DetailRow row in layout.Rows)
        {
            if (row.Kind == RowKind.Gap)
            {
                top += row.Height;
                continue;
            }

            if (row.Kind == RowKind.DescBox)
            {
                DrawDescriptionBox(target, row, textX, top, viewTop, viewBottom);
                top += row.Height;
                continue;
            }

            DrawRowText(target, row.Text, row.FontSize, row.Bold, row.Color, textX + row.Indent, top, row.Height);
            top += row.Height;
        }
    }

    private static void DrawDescriptionBox(CanvasItem target, DetailRow row, float textX, float top, float viewTop, float viewBottom)
    {
        float boxX = textX + row.Indent;
        float boxWidth = ViewWidth - CardPadding * 2 - row.Indent;
        if (top + row.Height < viewTop || top > viewBottom)
        {
            return;
        }

        var boxRect = new Rect2(boxX, top, boxWidth, row.Height);
        UiTheme.DrawRoundedRect(target, boxRect, DescBoxBackground, DescBoxBorder, 1, 6);
        float lineTop = top + DescPadding;
        foreach (string line in row.TextLines)
        {
            DrawRowText(target, line, DescFontSize, false, DescBoxText, boxX + DescPadding, lineTop, DescLineHeight);
            lineTop += DescLineHeight;
        }
    }

    // ------------------------------------------------------------------
    // 阵营名单卡片
    // ------------------------------------------------------------------

    private static List<RosterSection> BuildRosterSections(BattleWorld? world)
    {
        var sections = new List<RosterSection>();
        if (world is null)
        {
            return sections;
        }

        // 第一遍：按阵营分组（保持首次出现顺序，供隐藏阵营排序用）。
        var groupedBalls = new Dictionary<string, List<BallState>>(StringComparer.Ordinal);
        var sectionsByKey = new Dictionary<string, RosterSection>(StringComparer.Ordinal);
        var groupOrder = new List<string>();
        foreach (BallState ball in world.Balls)
        {
            if (!ball.IsAlive)
            {
                continue;
            }

            string? team = ball.Team;
            string key;
            if (team is null)
            {
                key = "\u0001neutral";
            }
            else if (IsTeamKey(team))
            {
                key = team;
            }
            else
            {
                key = "\u0001hidden" + team;
            }

            if (!groupedBalls.TryGetValue(key, out List<BallState>? groupBalls))
            {
                groupBalls = new List<BallState>();
                groupedBalls[key] = groupBalls;
                RosterSection section = new RosterSection();
                if (team is null)
                {
                    section.Label = "无阵营单位：";
                    section.Color = NeutralColor;
                }
                else if (IsTeamKey(team))
                {
                    section.Label = "阵营：" + team;
                    section.Color = UiTheme.TeamColor(team);
                }
                else
                {
                    string hiddenName = string.IsNullOrEmpty(ball.ElectrodeFactionName)
                        ? team.Split('#')[0]
                        : ball.ElectrodeFactionName;
                    section.Label = "阵营：" + hiddenName;
                    section.Color = HiddenFactionColor;
                }

                sectionsByKey[key] = section;
                groupOrder.Add(key);
            }

            groupBalls.Add(ball);
        }

        // 固定顺序：A/B/C/D 实际在场 → 隐藏电极阵营（按首次出现顺序）→ 无阵营。
        var orderedKeys = new List<string>();
        foreach (string teamKey in new[] { "A", "B", "C", "D" })
        {
            if (sectionsByKey.ContainsKey(teamKey))
            {
                orderedKeys.Add(teamKey);
            }
        }

        foreach (string key in groupOrder)
        {
            if (key.StartsWith("\u0001hidden", StringComparison.Ordinal))
            {
                orderedKeys.Add(key);
            }
        }

        if (sectionsByKey.ContainsKey("\u0001neutral"))
        {
            orderedKeys.Add("\u0001neutral");
        }

        // 第二遍：折行并算出每张卡片的高度。
        float textWidth = Math.Max(20f, ViewWidth - CardPadding * 2 - CardTextIndent);
        foreach (string key in orderedKeys)
        {
            RosterSection section = sectionsByKey[key];
            section.HeaderLines.AddRange(WrapText(section.Label, (int)FactionFontSize, textWidth, true, 2));
            float height = CardPadding * 2 + section.HeaderLines.Count * FactionLineHeight + HeaderUnitGap;
            foreach (BallState ball in groupedBalls[key])
            {
                List<string> unitLines = WrapText(ball.Name, (int)BlockFontSize, textWidth, false, 2);
                section.UnitLines.Add(unitLines);
                height += unitLines.Count * BlockLineHeight + UnitGap;
            }

            section.Height = height;
            sections.Add(section);
        }

        return sections;
    }

    private static bool IsTeamKey(string team)
    {
        return team is "A" or "B" or "C" or "D";
    }

    private static void DrawRosterCard(CanvasItem target, RosterSection section, float cardY)
    {
        var cardRect = new Rect2(ViewX, cardY, ViewWidth, section.Height);
        UiTheme.DrawRoundedRect(target, cardRect, UiTheme.CardBackground, UiTheme.CardBorder, 1, (int)CardRadius);
        UiTheme.DrawRoundedRect(
            target,
            new Rect2(cardRect.Position.X + 1, cardRect.Position.Y + 1, AccentWidth, Math.Max(0f, cardRect.Size.Y - 2)),
            section.Color,
            null,
            0,
            (int)Math.Max(1f, AccentWidth * 0.5f));

        float textX = cardRect.Position.X + CardPadding + CardTextIndent;
        float textTop = cardRect.Position.Y + CardPadding;
        float dotX = cardRect.Position.X + CardPadding + 5f;

        for (int i = 0; i < section.HeaderLines.Count; i++)
        {
            if (i == 0)
            {
                target.DrawCircle(new Vector2(dotX, textTop + FactionLineHeight * 0.5f), 4f, section.Color);
            }

            DrawRowText(target, section.HeaderLines[i], (int)FactionFontSize, true, TextColor, textX, textTop, FactionLineHeight);
            textTop += FactionLineHeight;
        }

        textTop += HeaderUnitGap;
        foreach (List<string> unitLines in section.UnitLines)
        {
            for (int i = 0; i < unitLines.Count; i++)
            {
                if (i == 0)
                {
                    target.DrawCircle(new Vector2(dotX, textTop + BlockLineHeight * 0.5f), 2.5f, section.Color);
                }

                DrawRowText(target, unitLines[i], (int)BlockFontSize, false, UnitTextColor, textX, textTop, BlockLineHeight);
                textTop += BlockLineHeight;
            }

            textTop += UnitGap;
        }
    }

    // ------------------------------------------------------------------
    // 折叠行 / 滚动条 / 文字绘制
    // ------------------------------------------------------------------

    private static void DrawToggleRow(CanvasItem target, Rect2 rect, string title, bool expanded, Vector2 mouse)
    {
        // 原版折叠行是纯矩形（没有圆角、没有左侧竖条），悬停只换底色。
        target.DrawRect(rect, rect.HasPoint(mouse) ? ToggleHoverColor : UiTheme.ToggleBackground);
        DrawRowText(target, title, 17, true, UiTheme.ToggleText, rect.Position.X + HeaderPaddingLeft, rect.Position.Y, rect.Size.Y);

        float triangleCenterX = rect.Position.X + HeaderPaddingLeft + TextWidthOf(title, 17, true)
            + ToggleTriangleGap + ToggleTriangleHalf;
        float triangleCenterY = rect.GetCenter().Y;
        Vector2[] points = expanded
            ? new[]
            {
                new Vector2(triangleCenterX - ToggleTriangleHalf, triangleCenterY - ToggleTriangleHalf * 0.55f),
                new Vector2(triangleCenterX + ToggleTriangleHalf, triangleCenterY - ToggleTriangleHalf * 0.55f),
                new Vector2(triangleCenterX, triangleCenterY + ToggleTriangleHalf * 0.75f),
            }
            : new[]
            {
                new Vector2(triangleCenterX - ToggleTriangleHalf, triangleCenterY + ToggleTriangleHalf * 0.55f),
                new Vector2(triangleCenterX + ToggleTriangleHalf, triangleCenterY + ToggleTriangleHalf * 0.55f),
                new Vector2(triangleCenterX, triangleCenterY - ToggleTriangleHalf * 0.75f),
            };
        target.DrawColoredPolygon(points, UiTheme.ToggleTriangle);
        target.DrawRect(new Rect2(rect.Position.X, rect.Position.Y + rect.Size.Y - 1, rect.Size.X, 1), UiTheme.ToggleBorder);
    }

    private static void DrawScrollbar(CanvasItem target, float contentHeight, SidebarScroll scroll)
    {
        float maxScroll = Math.Max(0f, contentHeight - ViewHeight);
        if (maxScroll <= 0.5f || contentHeight <= 0f)
        {
            scroll.ThumbRect = default;
            scroll.TrackRect = default;
            return;
        }

        var track = new Rect2(ScrollbarTrackX, ScrollbarTrackY, ScrollbarWidth, ScrollbarTrackHeight);
        scroll.TrackRect = track;
        UiTheme.DrawRoundedRect(target, track, ScrollbarTrackColor, null, 0, (int)(ScrollbarWidth * 0.5f));

        float thumbHeight = Math.Clamp(ScrollbarTrackHeight * ViewHeight / contentHeight, ScrollbarMinThumb, ScrollbarTrackHeight);
        float travel = Math.Max(1f, ScrollbarTrackHeight - thumbHeight);
        float t = Math.Clamp(scroll.Value / maxScroll, 0f, 1f);
        float thumbY = ScrollbarTrackY + travel * t;
        var thumb = new Rect2(ScrollbarTrackX, thumbY, ScrollbarWidth, thumbHeight);
        scroll.ThumbRect = thumb;
        bool hover = scroll.IsDraggingThumb || thumb.HasPoint(scroll.Mouse);
        UiTheme.DrawRoundedRect(
            target,
            thumb,
            hover ? ScrollbarThumbHoverColor : ScrollbarThumbColor,
            null,
            0,
            (int)(ScrollbarWidth * 0.5f));
    }

    /// <summary>把一行文字在 [top, top+height] 区间里垂直居中画出来。</summary>
    private static void DrawRowText(
        CanvasItem target,
        string text,
        int fontSize,
        bool bold,
        Color color,
        float x,
        float top,
        float height)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        SystemFont font = bold ? UiTheme.FontBold : UiTheme.Font;
        float ascent = font.GetAscent(fontSize);
        float descent = font.GetDescent(fontSize);
        float baseline = top + (height - (ascent + descent)) * 0.5f + ascent;
        target.DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    /// <summary>以 x 为水平中心画一行文字（用于“暂无参战方块”这类居中提示）。</summary>
    private static void DrawRowCenteredX(
        CanvasItem target,
        string text,
        int fontSize,
        Color color,
        float centerX,
        float top,
        float height)
    {
        float width = TextWidthOf(text, fontSize, false);
        DrawRowText(target, text, fontSize, false, color, centerX - width * 0.5f, top, height);
    }

    // ------------------------------------------------------------------
    // 文字折行 / 数字格式 / 阵营显示名
    // ------------------------------------------------------------------

    private static float TextWidthOf(string text, int fontSize, bool bold)
    {
        SystemFont font = bold ? UiTheme.FontBold : UiTheme.Font;
        return font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X;
    }

    /// <summary>
    /// 按像素宽度折行（对应 Python 的 sidebar_wrap_text）。
    /// breakAnywhere=true 时逐字折（中文）；false 时只在零宽空格处折（标签用）。
    /// </summary>
    private static List<string> WrapText(
        string text,
        int fontSize,
        float maxWidth,
        bool bold,
        int maxLines,
        bool breakAnywhere = true)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text) || maxLines <= 0)
        {
            return result;
        }

        maxWidth = Math.Max(20f, maxWidth);
        SystemFont font = bold ? UiTheme.FontBold : UiTheme.Font;
        float Measure(string value) => font.GetStringSize(value, HorizontalAlignment.Left, -1, fontSize).X;

        if (breakAnywhere)
        {
            string current = "";
            foreach (char ch in text)
            {
                string candidate = current + ch;
                if (current.Length > 0 && Measure(candidate) > maxWidth)
                {
                    result.Add(current);
                    if (result.Count >= maxLines)
                    {
                        return result;
                    }

                    current = ch.ToString();
                }
                else
                {
                    current = candidate;
                }
            }

            if (current.Length > 0)
            {
                result.Add(current);
            }

            return result;
        }

        // 只在零宽空格处断行，词内不断开。
        string[] tokens = text.Split('\u200B');
        string line = "";
        foreach (string token in tokens)
        {
            string candidate = line.Length == 0 ? token : line + token;
            if (line.Length > 0 && Measure(candidate) > maxWidth)
            {
                result.Add(line);
                if (result.Count >= maxLines)
                {
                    return result;
                }

                line = token;
            }
            else
            {
                line = candidate;
            }
        }

        if (line.Length > 0)
        {
            result.Add(line);
        }

        return result;
    }

    /// <summary>侧边栏数字写法：整数不带小数点，有小数最多保留两位并去掉尾零。</summary>
    private static string Number(double value)
    {
        if (Math.Abs(value - Math.Round(value)) < 0.005)
        {
            return ((long)Math.Round(value)).ToString(CultureInfo.InvariantCulture);
        }

        return value.ToString("0.00", CultureInfo.InvariantCulture).TrimEnd('0').TrimEnd('.');
    }

    /// <summary>带正负号的数字：0 返回空串，正数前面补 +。</summary>
    private static string SignedNumber(double value)
    {
        if (Math.Abs(value) < 0.005)
        {
            return "";
        }

        return (value > 0 ? "+" : "") + Number(value);
    }

    /// <summary>把 0.26 这类比例写成 +26%（原版 sidebar_percent）。</summary>
    private static string Percent(double fraction)
    {
        double percent = fraction * 100.0;
        string sign = percent >= 0 ? "+" : "";
        if (Math.Abs(percent - Math.Round(percent)) < 0.05)
        {
            return sign + Math.Round(percent).ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        return sign + percent.ToString("0.0", CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>方块的显示名（对应 Python sidebar_team_text）：阵营文字优先用电极阵营名。</summary>
    private static string TeamText(BallState ball)
    {
        string? team = ball.Team;
        if (string.IsNullOrEmpty(team))
        {
            return "无阵营";
        }

        if (IsTeamKey(team))
        {
            return team + "队";
        }

        if (!string.IsNullOrEmpty(ball.ElectrodeFactionName))
        {
            return ball.ElectrodeFactionName;
        }

        return team.Split('#')[0];
    }

    /// <summary>侧边栏用的阵营颜色：普通队用队色，隐藏电极阵营用紫色，无阵营用灰色。</summary>
    private static Color BallColor(BallState ball)
    {
        string? team = ball.Team;
        if (string.IsNullOrEmpty(team))
        {
            return NeutralColor;
        }

        return IsTeamKey(team) ? UiTheme.TeamColor(team) : HiddenFactionColor;
    }

    private static List<string> TagNames(GameSession session, BallState ball)
    {
        var names = new List<string>();
        foreach (string tag in ball.Tags)
        {
            string name = session.Data.TagDisplayName(tag);
            if (!names.Contains(name))
            {
                names.Add(name);
            }
        }

        return names;
    }
}
