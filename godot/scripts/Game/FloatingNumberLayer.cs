using System;
using System.Collections.Generic;
using System.Globalization;
using BallGame.Core;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 伤害 / 回血飘字层：普通战斗和赌斗场共用同一套字号、偏移、跟随与淡出规则。
/// 原先这套逻辑只写在 BattleScreen 里，赌斗场没有飘字层，所以赌斗场完全看不到掉血数字。
/// </summary>
public sealed class FloatingNumberLayer
{
    // 对应 Python 原版 config.py 的 DAMAGE_* / HEAL_*：
    // 字号 = clamp(方块宽 × 0.3, 20, 50) → 再按「数值 ÷ 50」缩放 → 再夹回 20~50。
    private const double FontSizeFactor = 0.3;
    private const double FontSizeMin = 20.0;
    private const double FontSizeMax = 50.0;
    private const double FontSizeBase = 50.0;
    private const double OffsetMin = 25.0;
    private const double OffsetMax = 60.0;
    private const double OffsetOpacity = 50.0 / 255.0;

    // 描边：文字最边缘套 1 像素白色描边，同色数字（比如两个红字）叠在一起时靠白边区分开。
    private const int OutlineSize = 1;
    private static readonly Color OutlineColor = new(1f, 1f, 1f);

    private readonly List<FloatingNumber> _numbers = new();

    /// <summary>清空当前所有飘字（换世界 / 重开一局时用）。</summary>
    public void Clear()
    {
        _numbers.Clear();
    }

    /// <summary>数字文本：先四舍五入到 2 位小数去掉浮点尾巴；整数显示整数，小数保留实际位数。</summary>
    public static string FormatValue(double value)
    {
        double rounded = Math.Round(value, 2);
        return rounded.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 新增一个飘字：字号随数值缩放；同一个方块上已有显眼旧数字时随机左/右/下错开。
    /// </summary>
    public void Add(string text, BallState ball, Color color, double amount)
    {
        double baseSize = Math.Clamp(ball.HitboxWidth * FontSizeFactor, FontSizeMin, FontSizeMax);
        double scaled = baseSize * (amount / FontSizeBase);
        int fontSize = (int)Math.Round(Math.Clamp(scaled, FontSizeMin, FontSizeMax));

        bool hasVisible = false;
        foreach (FloatingNumber existing in _numbers)
        {
            if (ReferenceEquals(existing.Ball, ball) && FloatAlpha(existing.Age) >= (float)OffsetOpacity)
            {
                hasVisible = true;
                break;
            }
        }

        float offsetX = 0f;
        float offsetY = 0f;
        if (hasVisible)
        {
            // 和原版 random.choice([(-1,0),(1,0),(0,1)]) 一致：左 / 右 / 下。
            int direction = Random.Shared.Next(3);
            float distance = (float)(OffsetMin + Random.Shared.NextDouble() * (OffsetMax - OffsetMin));
            if (direction == 0)
            {
                offsetX = -distance;
            }
            else if (direction == 1)
            {
                offsetX = distance;
            }
            else
            {
                offsetY = distance;
            }
        }

        _numbers.Add(new FloatingNumber
        {
            Text = text,
            Position = new Vector2((float)ball.CenterX + offsetX, (float)ball.CenterY + offsetY),
            Color = color,
            FontSize = fontSize,
            Ball = ball,
            OffsetX = offsetX,
            OffsetY = offsetY,
        });
    }

    /// <summary>推进飘字年龄并跟随仍然存活的方块；1.5 秒后移除。</summary>
    public void Update(double delta)
    {
        for (int i = _numbers.Count - 1; i >= 0; i--)
        {
            FloatingNumber number = _numbers[i];
            number.Age += delta;
            if (number.Ball is not null && number.Ball.IsAlive)
            {
                number.Position = new Vector2(
                    (float)number.Ball.CenterX + number.OffsetX,
                    (float)number.Ball.CenterY + number.OffsetY);
            }

            if (FloatAlpha(number.Age) <= 0f)
            {
                _numbers.RemoveAt(i);
            }
        }
    }

    /// <summary>画在最上层；字号随数值、向上飘 48 像素/秒、1 秒后淡出。</summary>
    public void Draw(DrawOverlay overlay)
    {
        foreach (FloatingNumber number in _numbers)
        {
            float alpha = FloatAlpha(number.Age);
            var color = new Color(number.Color.R, number.Color.G, number.Color.B, alpha);
            var outline = new Color(OutlineColor.R, OutlineColor.G, OutlineColor.B, alpha);
            float y = number.Position.Y - (float)(number.Age * 48.0);
            UiTheme.DrawTextCentered(
                overlay,
                number.Text,
                number.FontSize,
                color,
                number.Position.X,
                y,
                bold: true,
                outlineColor: outline,
                outlineSize: OutlineSize);
        }
    }

    private static float FloatAlpha(double age)
        => age <= 1.0 ? 1f : Math.Max(0f, 1f - (float)(age - 1.0) * 2f);

    private sealed class FloatingNumber
    {
        public string Text = "";
        public Vector2 Position;
        public Color Color;
        public int FontSize = 30;
        public double Age;
        public BallState? Ball;
        public float OffsetX;
        public float OffsetY;
    }
}
