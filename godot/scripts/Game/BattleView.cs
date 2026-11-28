using System;
using System.Collections.Generic;
using BallGame.Core;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 战斗场景画布（对应 Python 原版战斗区绘制）：白底、黑墙、贴图方块、队伍边框、血条、护盾条、状态图标与数字、
/// 绳子贴图、地面火焰区、充能球三层光晕、电球三层光晕、选中描边。只负责“画”，不处理输入。
/// 绘制层级按原版约定：地面召唤物 → 方块 → 墙壁 → 血条 / 状态栏；战斗内容裁切在 800×600 内。
/// </summary>
public partial class BattleView : Node2D
{
    private const float WallThickness = 16f;
    private const float FieldWidth = 800f;
    private const float FieldHeight = 600f;

    // 方块阵营色边框的粗细：画在方块边缘内侧（原版 TEAM_RING_THICKNESS = 4）。
    private const float TeamRingThickness = 4f;

    // ---------- 血条 / 护盾条尺寸（对应 Python 原版 config.py） ----------
    // 原版：HP_BAR_HEIGHT=16、HP_BAR_GAP=6、HP_BAR_BORDER_WIDTH=1.5；
    //       SHIELD_BAR_HEIGHT=6、SHIELD_BAR_GAP=2、SHIELD_BAR_BORDER_WIDTH=1.0。
    // 两张条都是“先画填充、再描一圈黑边（不填充）”，空出来的部分直接露出战场底色。
    private const float HpBarHeight = 16f;
    private const float HpBarGap = 6f;
    private const float HpBarBorderWidth = 1.5f;
    private const float ShieldBarHeight = 6f;
    private const float ShieldBarGap = 2f;
    private const float ShieldBarBorderWidth = 1f;

    private static readonly Color IceTintColor = new(150f / 255f, 210f / 255f, 1f, 1f);
    private const float IceSlowTintRatio = 0.35f;
    private const float FrozenTintRatio = 0.7f;
    private static readonly Color FrozenTimeColor = Colors.White;
    private static readonly Color FreezeHitColor = Color.Color8(255, 220, 120);
    private static readonly Color ChargeNumColor = Color.Color8(55, 130, 255);
    private static readonly Color ChargeNumOutlineColor = Color.Color8(10, 35, 80);
    private static readonly Color BurnNumColor = Color.Color8(200, 130, 30);
    private static readonly Color BurnNumOutlineColor = Color.Color8(20, 20, 45);
    private static readonly Color SelectedOutlineColor = Color.Color8(255, 215, 70);
    private static readonly Color RopeWire = Color.Color8(212, 175, 55);
    private static readonly Color RopeDark = Color.Color8(120, 45, 35);
    private static readonly Color RopeDefault = Color.Color8(170, 95, 45);

    // ---------- buff 栏显示参数（对应 Python 原版 config.py 的 buff栏设置） ----------
    // 整体开关（原版 BUFFBAR_ENABLED）：False 时整栏不画。
    private const bool BuffBarEnabled = true;

    // 格子边长 = 方块宽 ÷ 每排格数，夹在最小/最大边长之间（最大为 0 = 不封顶）；前 1 排画在方块内底边，其余排画在方块下方。
    private const int BuffBarRows = 3;
    private const int BuffBarRowsInBlock = 1;
    private const int BuffBarColumns = 3;
    private const float BuffBarTileMinSize = 24f;
    private const float BuffBarTileMaxSize = 35f;

    // 烧伤图标放大到格子的 1.5 倍；等级/层数数字基准字号 = 图标大小 × 0.8，放不下时自动缩小。
    private const float BurnIconGridRatio = 1.5f;
    private const float BurnNumFontSizeRatio = 0.8f;

    // 描边粗细按原版 ptext 口径：描边像素 = 比例 × 字号 ÷ 24（原版 OUTLINE_UNIT）。
    private const float OutlineUnit = 1f / 24f;
    private const float BurnNumOutlineWidth = 2.2f;
    private const float ChargeNumOutlineWidth = 1.3f;

    /// <summary>要显示的战斗世界；为 null 时只画空战场。</summary>
    public BattleWorld? World { get; private set; }

    /// <summary>右侧详情当前查看的方块；用于在战场上画一圈黄色描边（原版 SIDEBAR_SELECTED_OUTLINE_*）。</summary>
    public BallState? Selected { get; set; }

    /// <summary>
    /// 正在被鼠标拖动的方块（自定义模式）：战场层整块跳过它（本体 / 血条 / buff / 状态数字都不画），
    /// 改由 EditorScreen 的覆盖层在鼠标处画半透明幽灵——拖动时看起来是“虚化”的，
    /// 并且拖到墙上、拖进下方面板也看得见（拖进面板松开 = 回收）。
    /// </summary>
    public BallState? DraggedBall { get; set; }

    /// <summary>方块 id → 贴图相对路径（由 GameSession 注入，例如 block_1 → units/block_1.png）。</summary>
    public Func<string, string?>? TextureProvider { get; set; }

    /// <summary>
    /// 状态 id → buff 栏图标贴图相对路径（由 GameSession 注入，来自状态图鉴的 icon 字段）。
    /// 没有登记图标的状态（例如冰冻、冰减速）不画进 buff 栏——和 Python 原版一致。
    /// </summary>
    public Func<string, string?>? StatusIconProvider { get; set; }

    /// <summary>冰冻 / 冰减速 / 烈焰升级的贴图变体缓存（原版是开局前做一次染色贴图，这里首次用时生成后缓存）。</summary>
    private readonly Dictionary<(string BlockId, string Variant), Texture2D?> _variantTextures = new();

    /// <summary>逐像素处理用的基础贴图副本缓存（同一方块只取一次）。</summary>
    private readonly Dictionary<string, Image?> _variantImageCache = new();

    // ---------- 替身召唤动画（纯视觉：只影响“怎么画”，不改任何战斗数据） ----------

    /// <summary>一次替身召唤动画的时长（秒）：本体残影消失 + 替身从本体中间分出来。</summary>
    private const float SubstituteAnimSeconds = 0.5f;

    /// <summary>本体残影在前 65% 的时长里淡出（剩下的时间只画替身）。</summary>
    private const float SubstituteBodyFadeSpan = 0.65f;

    /// <summary>替身在前 35% 的时长里从小放大到正常大小。</summary>
    private const float SubstituteStandGrowSpan = 0.35f;

    /// <summary>替身刚“分出来”时的起始缩放（0.55 = 出生瞬间只有正常大小的 55%）。</summary>
    private const float SubstituteStandStartScale = 0.55f;

    /// <summary>正在播放的替身召唤动画（每次退场召唤各一条；播完自动移除）。</summary>
    private readonly List<SubstituteSpawnAnimation> _substituteAnimations = new();

    /// <summary>已经播过动画的替身状态，避免同一场替身召唤反复播动画。</summary>
    private readonly HashSet<SubstitutionState> _knownSubstitutions = new();

    /// <summary>方块贴图平均色缓存（给替身光环 / 粒子取冰蓝、火红这类元素色）。</summary>
    private readonly Dictionary<string, Color> _averageColorCache = new();

    /// <summary>
    /// 暂停时冻结替身动画（战斗界面在暂停 / 胜负定格时、赌斗场在暂停时每帧设置）。
    /// 编辑器预览没有战斗，保持默认 false。
    /// </summary>
    public bool AnimationPaused { get; set; }

    /// <summary>一条替身召唤动画：本体残影 + 从本体中间分出来的替身。</summary>
    private sealed class SubstituteSpawnAnimation
    {
        public BallState? Owner;
        public Vector2 BodyCenter;
        public float BodyWidth;
        public float BodyHeight;
        public Color FlashColor;
        public readonly List<SubstituteStandSplit> Stands = new();
        public float Elapsed;
    }

    /// <summary>一个替身“从本体中间分出来”的过程：起点 = 本体中心，终点 = 替身的真实位置。</summary>
    private sealed class SubstituteStandSplit
    {
        public BallState Ball = null!;
        public Vector2 StartCenter;
        public Color HaloColor;
    }

    public void Refresh()
    {
        QueueRedraw();
    }

    public void SetWorld(BattleWorld? world)
    {
        World = world;
        Selected = null;
        // 换战场时清掉上一场的替身动画与“已播过”记录（贴图缓存可以继续复用）。
        _substituteAnimations.Clear();
        _knownSubstitutions.Clear();
        QueueRedraw();
    }

    /// <summary>每帧推进替身召唤动画；动画播完自动移除，不留在场上。</summary>
    public override void _Process(double delta)
    {
        BattleWorld? world = World;
        if (world is null)
        {
            return;
        }

        SyncSubstituteAnimations(world);
        if (AnimationPaused || _substituteAnimations.Count == 0)
        {
            return;
        }

        for (int i = _substituteAnimations.Count - 1; i >= 0; i--)
        {
            SubstituteSpawnAnimation animation = _substituteAnimations[i];
            animation.Elapsed += (float)delta;

            // 替身在动画还没播完时就被打死（例如被电球秒掉）：不再画它的残影。
            animation.Stands.RemoveAll(split => !world.Balls.Contains(split.Ball));

            if (animation.Elapsed >= SubstituteAnimSeconds)
            {
                _substituteAnimations.RemoveAt(i);
            }
        }

        QueueRedraw();
    }

    /// <summary>兼容旧接口（P3 首版使用），现在贴图路径由 TextureProvider 提供。</summary>
    public void SetTextureResolver(Func<string, string> resolver)
    {
        TextureProvider = id => resolver(id);
        QueueRedraw();
    }

    public override void _Draw()
    {
        // ① 白色战场地面
        DrawRect(new Rect2(0, 0, FieldWidth, FieldHeight), UiTheme.BattleBackground);

        BattleWorld? world = World;
        if (world is null)
        {
            DrawWalls();
            return;
        }

        // ② 地面火焰区（在方块下面；裁切在战场内，避免漏到下方面板）
        DrawFireZones(world);

        // ③ 绳子（方块下面、火焰区上面；原版使用绳子贴图拉伸旋转）
        DrawRopes(world);

        // ③.5 替身召唤的底层光晕（画在方块下面：本体位置闪光 + 替身身后的元素光晕）
        DrawSubstituteGlow();

        // ④ 方块本体（贴图、冰冻覆盖、队伍边框）+ 选中黄框。
        // 原版选中框是在方块循环里、墙壁之前画的（只是显示层，不改变碰撞箱），
        // 所以方块贴着墙壁时选中框会被墙壁压住——这里保持同一层级。
        // 本体残影（“自己的身体消失”）画在替身之前，避免挡住刚分出来的替身。
        DrawSubstituteBodyGhosts();
        foreach (BallState ball in world.Balls)
        {
            if (IsDraggedAway(ball))
            {
                continue; // 拖动中的方块由覆盖层画半透明幽灵，这里不再画本体
            }

            DrawBallBody(ball);
            if (Selected is not null && ReferenceEquals(Selected, ball) && ball.IsAlive && !TryGetSubstituteSplit(ball, out _, out _))
            {
                DrawSelectionOutline(ball);
            }
        }

        // ④.5 替身召唤的元素特效（扩散圆环 + 元素色小方块粒子；画在方块上面、墙壁下面）
        DrawSubstituteSparks();

        // ⑤ 充能球 / 电球（原版画在方块上面一层、墙壁下面一层，三层同心圆且不透明）
        DrawChargeBalls(world);
        DrawElectricBalls(world);

        // ⑥ 墙壁（画在方块和球上面，和 Python 原版一致：墙压住越界部分）
        DrawWalls();

        // ⑦ buff 栏（原版画在墙壁之上的信息层；血条显示优先级更高，所以先画 buff 栏）
        foreach (BallState ball in world.Balls)
        {
            if (IsDraggedAway(ball))
            {
                continue; // 拖动中的方块不画 buff 栏
            }

            DrawStatusIcons(ball);
        }

        // ⑧ 血条 / 护盾条（原版显示优先级最高，画在 buff 栏上面）
        foreach (BallState ball in world.Balls)
        {
            if (IsDraggedAway(ball))
            {
                continue; // 拖动中的方块不画血条（幽灵不跟血条走，免得看着像两个东西）
            }

            DrawBallBars(ball);
        }

        // ⑨ 状态数字（冰冻剩余秒、被撞次数、充能次数）：原版画在窗口层、压在所有内容最上面
        foreach (BallState ball in world.Balls)
        {
            if (IsDraggedAway(ball))
            {
                continue; // 拖动中的方块不画状态数字
            }

            DrawStatusNumbers(ball);
        }
    }

    // ---------- 地面 / 绳子 / 召唤物 ----------

    private void DrawFireZones(BattleWorld world)
    {
        Texture2D? texture = UiTheme.LoadTexture("effects/fire_zone.png");
        foreach (FireZoneState zone in world.FireZones)
        {
            float radius = (float)zone.Radius;
            float cx = (float)zone.CenterX;
            float cy = (float)zone.CenterY;
            var dest = new Rect2(cx - radius, cy - radius, radius * 2f, radius * 2f);
            if (texture is not null)
            {
                DrawTextureClipped(texture, dest);
            }
            else
            {
                // 没有贴图时画橙色半透明圆；把半径收进战场内，避免画到面板上。
                float safeRadius = Math.Max(0f, Math.Min(radius, Math.Min(Math.Min(cx, FieldWidth - cx), Math.Min(cy, FieldHeight - cy))));
                if (safeRadius > 0.5f)
                {
                    DrawCircle(new Vector2(cx, cy), safeRadius, new Color(1f, 0.45f, 0.1f, 0.45f));
                }
            }
        }
    }

    /// <summary>把贴图按目标矩形画出，但只画落在 800×600 战场内的部分（对应原版战斗内容裁切）。</summary>
    private void DrawTextureClipped(Texture2D texture, Rect2 dest)
    {
        if (dest.Size.X <= 0.5f || dest.Size.Y <= 0.5f)
        {
            return;
        }

        Rect2 clipped = dest.Intersection(new Rect2(0, 0, FieldWidth, FieldHeight));
        if (clipped.Size.X <= 0.5f || clipped.Size.Y <= 0.5f)
        {
            return;
        }

        float texWidth = texture.GetWidth();
        float texHeight = texture.GetHeight();
        var src = new Rect2(
            (clipped.Position.X - dest.Position.X) / dest.Size.X * texWidth,
            (clipped.Position.Y - dest.Position.Y) / dest.Size.Y * texHeight,
            clipped.Size.X / dest.Size.X * texWidth,
            clipped.Size.Y / dest.Size.Y * texHeight);
        DrawTextureRectRegion(texture, clipped, src);
    }

    private void DrawRopes(BattleWorld world)
    {
        foreach (RopeState rope in world.Ropes)
        {
            var from = new Vector2((float)rope.BallA.CenterX, (float)rope.BallA.CenterY);
            var to = new Vector2((float)rope.BallB.CenterX, (float)rope.BallB.CenterY);
            Vector2 middle = (from + to) * 0.5f;
            float length = from.DistanceTo(to);
            if (length <= 0.5f)
            {
                continue;
            }

            string ropeId = rope.Id ?? "";
            Texture2D? texture = ropeId.Length > 0 ? UiTheme.LoadTexture("ropes/" + ropeId + ".png") : null;
            if (texture is null)
            {
                Color color = ropeId switch
                {
                    "wire" => RopeWire,
                    "default_rope_1" => RopeDark,
                    _ => RopeDefault,
                };
                DrawLine(from, to, color, 3.0f, true);
                continue;
            }

            float texWidth = texture.GetWidth();
            float texHeight = texture.GetHeight();
            if (texWidth <= 0.5f || texHeight <= 0.5f)
            {
                continue;
            }

            // 原版做法：把绳子贴图沿两端中心连线拉伸并旋转。
            float angle = Mathf.Atan2(to.Y - from.Y, to.X - from.X);
            DrawSetTransform(middle, angle, new Vector2(length / texWidth, 1f));
            DrawTexture(texture, new Vector2(-texWidth * 0.5f, -texHeight * 0.5f));
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }

    private void DrawChargeBalls(BattleWorld world)
    {
        foreach (ChargeBallState ball in world.ChargeBalls)
        {
            bool positive = ball.To.IsPositive;
            Color glow = positive ? Color.Color8(255, 248, 190) : Color.Color8(185, 225, 255);
            Color body = positive ? Color.Color8(255, 225, 60) : Color.Color8(70, 150, 255);
            Color core = positive ? Colors.White : Color.Color8(230, 245, 255);
            var center = new Vector2((float)ball.X, (float)ball.Y);

            // 三层同心圆（原版不透明）：外圈光晕 = 半径 × 1.7，球体 = 半径，中心高光 = 半径 × 0.45。
            DrawCircle(center, 6f * 1.7f, glow);
            DrawCircle(center, 6f, body);
            DrawCircle(center, 6f * 0.45f, core);
        }
    }

    private void DrawElectricBalls(BattleWorld world)
    {
        foreach (ElectricBallState ball in world.ElectricBalls)
        {
            var center = new Vector2((float)ball.X, (float)ball.Y);
            float radius = (float)ball.Radius;
            Color glow = Color.Color8(140, 190, 255);

            // 三层同心圆（原版不透明）：光晕 = 半径 × 1.8，球体 = 半径，中心高光 = 半径 × 0.45。
            DrawCircle(center, radius * 1.8f, glow);
            DrawCircle(center, radius, Color.Color8(45, 105, 255));
            DrawCircle(center, radius * 0.45f, Color.Color8(240, 252, 255));
        }
    }

    // ---------- 方块 / 墙壁 ----------

    private void DrawWalls()
    {
        Color wall = UiTheme.BattleWall;
        DrawRect(new Rect2(0, 0, FieldWidth, WallThickness), wall);
        DrawRect(new Rect2(0, FieldHeight - WallThickness, FieldWidth, WallThickness), wall);
        DrawRect(new Rect2(0, 0, WallThickness, FieldHeight), wall);
        DrawRect(new Rect2(FieldWidth - WallThickness, 0, WallThickness, FieldHeight), wall);
    }

    private void DrawBallBody(BallState ball)
    {
        var rect = new Rect2((float)ball.X, (float)ball.Y, (float)ball.HitboxWidth, (float)ball.HitboxHeight);
        float alpha = 1f;

        // 替身召唤动画期间：替身从本体中心滑向自己的真实位置，同时从小放大、逐渐显形。
        if (TryGetSubstituteSplit(ball, out SubstituteStandSplit? standSplit, out SubstituteSpawnAnimation? standAnimation))
        {
            rect = GetStandDrawRect(standSplit!, standAnimation!);
            alpha = Mathf.Clamp(standAnimation!.Elapsed / SubstituteAnimSeconds / 0.25f, 0f, 1f);
        }

        // 贴图（没有贴图时用深色方块兜底）：状态 / 烈焰升级优先换“染色/变体”贴图，
        // 和原版一样是整张贴图换掉，而不是在上面盖一层半透明色。
        Texture2D? texture = GetBallTexture(ball);
        if (texture is not null)
        {
            DrawTextureRect(texture, rect, false, new Color(1f, 1f, 1f, alpha));
        }
        else
        {
            DrawRect(rect, new Color(48f / 255f, 48f / 255f, 54f / 255f, alpha));
        }

        // 队伍色边框：只有 A/B/C/D 四个正常队伍画；隐藏电极阵营不画（原版规则）。
        // 边框必须画在方块边缘内侧（对应原版 make_team_ring：沿贴图边缘往里画 4px），
        // 不能画在方块外围，否则方块看起来会比实际大一圈。
        if (ball.Team is "A" or "B" or "C" or "D")
        {
            Color teamColor = UiTheme.TeamColor(ball.Team);
            teamColor.A = 170f / 255f * alpha;
            if (ball.IsCircle)
            {
                // 圆形方块：半径减掉半个线宽，整条环都落在方块边缘以内。
                var center = new Vector2(rect.Position.X + rect.Size.X * 0.5f, rect.Position.Y + rect.Size.Y * 0.5f);
                float radius = rect.Size.X * 0.5f - TeamRingThickness * 0.5f;
                DrawArc(center, radius, 0f, Mathf.Tau, 48, teamColor, TeamRingThickness, true);
            }
            else
            {
                DrawTeamRingInside(rect, teamColor);
            }
        }
    }

    // ---------- 替身召唤动画（纯视觉，不改战斗数据） ----------

    /// <summary>
    /// 判断这个方块是否正在播“从本体中间分出来”的动画；是则把所属动画一并取出。
    /// 动画只是显示效果，不影响碰撞、伤害、生命值与作战记录。
    /// </summary>
    private bool TryGetSubstituteSplit(BallState ball, out SubstituteStandSplit? split, out SubstituteSpawnAnimation? animation)
    {
        foreach (SubstituteSpawnAnimation candidate in _substituteAnimations)
        {
            foreach (SubstituteStandSplit standSplit in candidate.Stands)
            {
                if (ReferenceEquals(standSplit.Ball, ball))
                {
                    split = standSplit;
                    animation = candidate;
                    return true;
                }
            }
        }

        split = null;
        animation = null;
        return false;
    }

    /// <summary>缓动：先快后慢，替身分出来的动作更自然（不会匀速平移）。</summary>
    private static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp(t, 0f, 1f), 3f);

    /// <summary>替身从本体中心滑向真实位置时的绘制中心。</summary>
    private static Vector2 GetStandDrawCenter(SubstituteStandSplit split, SubstituteSpawnAnimation animation)
    {
        float progress = Mathf.Clamp(animation.Elapsed / SubstituteAnimSeconds, 0f, 1f);
        var actual = new Vector2((float)split.Ball.CenterX, (float)split.Ball.CenterY);
        return split.StartCenter.Lerp(actual, EaseOutCubic(progress));
    }

    /// <summary>替身“分出来”过程的绘制矩形：位置从本体中心滑向真实位置，大小从小放大到正常。</summary>
    private static Rect2 GetStandDrawRect(SubstituteStandSplit split, SubstituteSpawnAnimation animation)
    {
        float progress = Mathf.Clamp(animation.Elapsed / SubstituteAnimSeconds, 0f, 1f);
        Vector2 center = GetStandDrawCenter(split, animation);
        float grow = EaseOutCubic(Mathf.Clamp(progress / SubstituteStandGrowSpan, 0f, 1f));
        float scale = Mathf.Lerp(SubstituteStandStartScale, 1f, grow);
        float width = (float)split.Ball.HitboxWidth * scale;
        float height = (float)split.Ball.HitboxHeight * scale;
        return new Rect2(center.X - width * 0.5f, center.Y - height * 0.5f, width, height);
    }

    /// <summary>把“替身召唤”状态与正在播的动画同步：新出现的替身召唤各起一条动画。</summary>
    private void SyncSubstituteAnimations(BattleWorld world)
    {
        foreach (SubstitutionState state in world.Substitutions)
        {
            if (!_knownSubstitutions.Add(state))
            {
                continue;
            }

            BallState owner = state.Owner;
            var animation = new SubstituteSpawnAnimation
            {
                Owner = owner,
                BodyCenter = new Vector2((float)owner.CenterX, (float)owner.CenterY),
                BodyWidth = (float)owner.HitboxWidth,
                BodyHeight = (float)owner.HitboxHeight,
                FlashColor = GetAverageTextureColor(owner.Id),
            };

            foreach (BallState stand in state.Stands)
            {
                animation.Stands.Add(new SubstituteStandSplit
                {
                    Ball = stand,
                    StartCenter = animation.BodyCenter,
                    HaloColor = GetAverageTextureColor(stand.Id),
                });
            }

            _substituteAnimations.Add(animation);
        }
    }

    /// <summary>
    /// 取一张方块贴图的平均色（跳过全透明像素），给替身光环 / 粒子取元素色：
    /// 冰方块偏冰蓝、火焰方块偏火红，和冰与火之歌贴图左右两半的颜色对应。
    /// </summary>
    private Color GetAverageTextureColor(string blockId)
    {
        if (_averageColorCache.TryGetValue(blockId, out Color cached))
        {
            return cached;
        }

        Color result = Color.Color8(220, 220, 220);
        Image? image = GetEditableImage(blockId);
        if (image is not null && image.GetWidth() > 0 && image.GetHeight() > 0)
        {
            int stepX = Math.Max(1, image.GetWidth() / 16);
            int stepY = Math.Max(1, image.GetHeight() / 16);
            double r = 0, g = 0, b = 0, count = 0;
            for (int y = 0; y < image.GetHeight(); y += stepY)
            {
                for (int x = 0; x < image.GetWidth(); x += stepX)
                {
                    Color pixel = image.GetPixel(x, y);
                    if (pixel.A < 0.5f)
                    {
                        continue;
                    }

                    r += pixel.R;
                    g += pixel.G;
                    b += pixel.B;
                    count++;
                }
            }

            if (count > 0)
            {
                result = new Color((float)(r / count), (float)(g / count), (float)(b / count), 1f);
            }
        }

        // 整体往白色提亮一些，光环和粒子在白色战场上更明显。
        result = result.Lerp(Colors.White, 0.25f);
        result.A = 1f;
        _averageColorCache[blockId] = result;
        return result;
    }

    /// <summary>本体位置的闪光 + 每个替身身后的元素光晕（画在方块下面，表现“从身体里发光分出来”）。</summary>
    private void DrawSubstituteGlow()
    {
        foreach (SubstituteSpawnAnimation animation in _substituteAnimations)
        {
            float progress = Mathf.Clamp(animation.Elapsed / SubstituteAnimSeconds, 0f, 1f);
            float fade = 1f - progress;
            float bodyRadius = Mathf.Max(animation.BodyWidth, animation.BodyHeight) * 0.5f;

            Color flash = animation.FlashColor;
            flash.A = 0.30f * fade;
            DrawCircle(animation.BodyCenter, bodyRadius * (1.0f + 0.9f * progress), flash);

            foreach (SubstituteStandSplit split in animation.Stands)
            {
                Vector2 center = GetStandDrawCenter(split, animation);
                float standRadius = Mathf.Max((float)split.Ball.HitboxWidth, (float)split.Ball.HitboxHeight) * 0.5f;
                Color halo = split.HaloColor;
                halo.A = 0.40f * fade;
                DrawCircle(center, standRadius * (1.5f + 1.0f * progress), halo);
            }
        }
    }

    /// <summary>本体残影：从正常大小缩到 35%、透明度降到 0，表现“他自己的身体消失”。</summary>
    private void DrawSubstituteBodyGhosts()
    {
        foreach (SubstituteSpawnAnimation animation in _substituteAnimations)
        {
            if (animation.Owner is null)
            {
                continue;
            }

            float progress = Mathf.Clamp(animation.Elapsed / SubstituteAnimSeconds, 0f, 1f);
            float fade = Mathf.Clamp(progress / SubstituteBodyFadeSpan, 0f, 1f);
            if (fade >= 1f)
            {
                continue;
            }

            float scale = Mathf.Lerp(1f, 0.35f, EaseOutCubic(fade));
            float width = animation.BodyWidth * scale;
            float height = animation.BodyHeight * scale;
            var rect = new Rect2(animation.BodyCenter.X - width * 0.5f, animation.BodyCenter.Y - height * 0.5f, width, height);
            float alpha = 1f - fade;

            Texture2D? texture = GetBaseTexture(animation.Owner.Id);
            if (texture is not null)
            {
                DrawTextureRect(texture, rect, false, new Color(1f, 1f, 1f, alpha));
            }
            else
            {
                DrawRect(rect, new Color(48f / 255f, 48f / 255f, 54f / 255f, alpha));
            }
        }
    }

    /// <summary>元素特效（画在方块上面）：本体位置扩散的元素色圆环、每个替身的同色小环、小方块粒子。</summary>
    private void DrawSubstituteSparks()
    {
        foreach (SubstituteSpawnAnimation animation in _substituteAnimations)
        {
            float progress = Mathf.Clamp(animation.Elapsed / SubstituteAnimSeconds, 0f, 1f);
            float fade = 1f - progress;
            float bodyRadius = Mathf.Max(animation.BodyWidth, animation.BodyHeight) * 0.5f;

            // 本体位置一圈向外扩散的元素色圆环：越扩越细、越淡。
            Color ring = animation.FlashColor;
            ring.A = 0.85f * fade;
            DrawArc(animation.BodyCenter, bodyRadius * (0.6f + 1.2f * progress), 0f, Mathf.Tau, 48, ring, Mathf.Max(1f, 5f * fade), true);

            foreach (SubstituteStandSplit split in animation.Stands)
            {
                Vector2 center = GetStandDrawCenter(split, animation);
                float standRadius = Mathf.Max((float)split.Ball.HitboxWidth, (float)split.Ball.HitboxHeight) * 0.5f;
                Color standRing = split.HaloColor;
                standRing.A = 0.70f * fade;
                DrawArc(center, standRadius * (1.0f + 1.1f * progress), 0f, Mathf.Tau, 40, standRing, Mathf.Max(1f, 3f * fade), true);
            }

            if (animation.Stands.Count == 0)
            {
                continue;
            }

            // 小方块粒子：每个替身分 4 粒，颜色取各自元素色，从本体中心向外飞散。
            int particleCount = animation.Stands.Count * 4;
            for (int i = 0; i < particleCount; i++)
            {
                Color color = animation.Stands[i % animation.Stands.Count].HaloColor;
                color.A = 0.9f * fade;
                float angle = i * (Mathf.Tau / particleCount) + 0.4f;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float distance = bodyRadius * (0.35f + 1.5f * progress);
                float size = Mathf.Max(2f, bodyRadius * 0.16f * Mathf.Max(0.2f, fade));
                Vector2 position = animation.BodyCenter + direction * distance;
                DrawRect(new Rect2(position - new Vector2(size, size) * 0.5f, new Vector2(size, size)), color);
            }
        }
    }

    /// <summary>方块的阵营色边框画在内侧：上/下各一条 4px 高、左/右各一条 4px 宽，四条恰好拼在方块内沿。</summary>
    private void DrawTeamRingInside(Rect2 rect, Color color)
    {
        float thickness = Math.Min(TeamRingThickness, Math.Min(rect.Size.X, rect.Size.Y) * 0.5f);
        float width = rect.Size.X;
        float height = rect.Size.Y;
        Vector2 origin = rect.Position;

        DrawRect(new Rect2(origin, new Vector2(width, thickness)), color);
        DrawRect(new Rect2(origin + new Vector2(0f, height - thickness), new Vector2(width, thickness)), color);
        DrawRect(new Rect2(origin + new Vector2(0f, thickness), new Vector2(thickness, height - 2f * thickness)), color);
        DrawRect(new Rect2(origin + new Vector2(width - thickness, thickness), new Vector2(thickness, height - 2f * thickness)), color);
    }

    /// <summary>按方块当前状态选择要画的贴图：烈焰升级 &gt; 冰冻 &gt; 冰减速 &gt; 普通。</summary>
    private Texture2D? GetBallTexture(BallState ball)
    {
        if (ball.HasSkill("flame_upgrade") && ball.FlameUpgradeLevel > 0 && World is not null)
        {
            int index = Math.Min(ball.FlameUpgradeLevel - 1, World.Rules.FlameUpgradeLevels.Count - 1);
            if (index >= 0)
            {
                FlameUpgradeLevel level = World.Rules.FlameUpgradeLevels[index];
                Texture2D? flame = GetFlameTexture(ball.Id, index, level.GlowRadius, level.GlowStrength);
                if (flame is not null)
                {
                    return flame;
                }
            }
        }

        if (ball.Frozen)
        {
            return GetTintedTexture(ball.Id, "frozen", FrozenTintRatio);
        }

        if (ball.IceSlowed)
        {
            return GetTintedTexture(ball.Id, "chilled", IceSlowTintRatio);
        }

        return GetBaseTexture(ball.Id);
    }

    private Texture2D? GetBaseTexture(string blockId)
    {
        var key = (blockId, "base");
        if (_variantTextures.TryGetValue(key, out Texture2D? cached))
        {
            return cached;
        }

        string? path = TextureProvider?.Invoke(blockId);
        Texture2D? texture = path is not null ? UiTheme.LoadTexture(path) : null;
        _variantTextures[key] = texture;
        return texture;
    }

    /// <summary>把基础贴图整体往冰蓝色混（对应原版 make_ice_tint：原色×(1-ratio)+冰蓝×ratio，透明度不变）。</summary>
    private Texture2D? GetTintedTexture(string blockId, string variant, float ratio)
    {
        var key = (blockId, variant);
        if (_variantTextures.TryGetValue(key, out Texture2D? cached))
        {
            return cached;
        }

        Image? image = GetEditableImage(blockId);
        if (image is null)
        {
            _variantTextures[key] = null;
            return null;
        }

        float keep = 1f - ratio;
        for (int y = 0; y < image.GetHeight(); y++)
        {
            for (int x = 0; x < image.GetWidth(); x++)
            {
                Color color = image.GetPixel(x, y);
                if (color.A <= 0.001f)
                {
                    continue;
                }

                color.R = color.R * keep + IceTintColor.R * ratio;
                color.G = color.G * keep + IceTintColor.G * ratio;
                color.B = color.B * keep + IceTintColor.B * ratio;
                image.SetPixel(x, y, color);
            }
        }

        var texture = ImageTexture.CreateFromImage(image);
        _variantTextures[key] = texture;
        return texture;
    }

    /// <summary>生成“烈焰升级后变亮”的贴图变体（对应原版 make_flame_glow_texture：中心高亮色向外扩散一圈）。</summary>
    private Texture2D? GetFlameTexture(string blockId, int levelIndex, double glowRadius, double glowStrength)
    {
        string variant = "flame" + levelIndex;
        var key = (blockId, variant);
        if (_variantTextures.TryGetValue(key, out Texture2D? cached))
        {
            return cached;
        }

        Image? image = GetEditableImage(blockId);
        if (image is null || glowRadius <= 0.0 || glowStrength <= 0.0)
        {
            _variantTextures[key] = image is null ? null : GetBaseTexture(blockId);
            return _variantTextures[key];
        }

        int width = image.GetWidth();
        int height = image.GetHeight();
        float sampleLeft = Math.Max(0, width * 0.4f);
        float sampleRight = Math.Min(width, width * 0.6f + 1f);
        float sampleTop = Math.Max(0, height * 0.4f);
        float sampleBottom = Math.Min(height, height * 0.6f + 1f);
        float rSum = 0f;
        float gSum = 0f;
        float bSum = 0f;
        int count = 0;
        for (int y = (int)sampleTop; y < (int)sampleBottom; y++)
        {
            for (int x = (int)sampleLeft; x < (int)sampleRight; x++)
            {
                Color color = image.GetPixel(x, y);
                rSum += color.R;
                gSum += color.G;
                bSum += color.B;
                count++;
            }
        }

        Color highlight = count > 0
            ? new Color(rSum / count, gSum / count, bSum / count)
            : Colors.White;
        float centerX = (width - 1) * 0.5f;
        float centerY = (height - 1) * 0.5f;
        float maxDistance = Mathf.Sqrt(width * 0.5f * width * 0.5f + height * 0.5f * height * 0.5f);
        float radius = (float)glowRadius;
        float strength = (float)glowStrength;
        float falloffWidth = Math.Max(0.0001f, radius * 0.25f);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Color color = image.GetPixel(x, y);
                if (color.A <= 0.001f)
                {
                    continue;
                }

                float dx = x - centerX;
                float dy = y - centerY;
                float distance = Mathf.Sqrt(dx * dx + dy * dy) / maxDistance;
                if (distance > radius)
                {
                    continue;
                }

                float edge = distance > radius - falloffWidth ? (radius - distance) / falloffWidth : 1f;
                float blend = Mathf.Clamp(strength * edge, 0f, 1f);
                color.R += (highlight.R - color.R) * blend;
                color.G += (highlight.G - color.G) * blend;
                color.B += (highlight.B - color.B) * blend;
                image.SetPixel(x, y, color);
            }
        }

        var texture = ImageTexture.CreateFromImage(image);
        _variantTextures[key] = texture;
        return texture;
    }

    /// <summary>
    /// 取一张可逐像素读写的基础贴图副本（缓存的是未改动的原图）。
    /// 每次调用都复制一份再返回：烈焰变体 / 冰色变体都会直接改像素，
    /// 如果共用同一张缓存图，先画到高级烈焰的方块会把原图改亮，
    /// 之后生成的 1、2 级变体就会从“已经变亮”的图开始，导致各级外观趋同。
    /// </summary>
    private Image? GetEditableImage(string blockId)
    {
        if (!_variantImageCache.TryGetValue(blockId, out Image? cached))
        {
            string? path = TextureProvider?.Invoke(blockId);
            Texture2D? texture = path is not null ? UiTheme.LoadTexture(path) : null;
            Image? loaded = texture?.GetImage();
            if (loaded is not null)
            {
                loaded = (Image)loaded.Duplicate();
                if (loaded.IsCompressed())
                {
                    loaded.Decompress();
                }

                loaded.Convert(Image.Format.Rgba8);
            }

            _variantImageCache[blockId] = loaded;
            cached = loaded;
        }

        return cached is null ? null : (Image)cached.Duplicate();
    }

    /// <summary>
    /// 只画矩形描边、不填充：四条边各画一条实心细矩形，描边全部落在矩形以内，
    /// 口径和 Python 原版 pygame.draw.rect(..., width) 一样。血条 / 护盾条用它画黑框，
    /// 这样空掉的血量部分露出的是战场底色，而不是一整块黑。
    /// </summary>
    private void DrawRectBorder(Rect2 rect, Color color, float thickness)
    {
        float t = Math.Max(1f, thickness);
        float inner = Math.Max(0f, rect.Size.Y - 2f * t);
        DrawRect(new Rect2(rect.Position.X, rect.Position.Y, rect.Size.X, t), color);
        DrawRect(new Rect2(rect.Position.X, rect.End.Y - t, rect.Size.X, t), color);
        DrawRect(new Rect2(rect.Position.X, rect.Position.Y + t, t, inner), color);
        DrawRect(new Rect2(rect.End.X - t, rect.Position.Y + t, t, inner), color);
    }

    /// <summary>拖动中的方块：战场层整块不画（由 editor 覆盖层画半透明幽灵）。</summary>
    private bool IsDraggedAway(BallState ball) => DraggedBall is not null && ReferenceEquals(DraggedBall, ball);

    private void DrawBallBars(BallState ball)
    {
        // 替身召唤动画期间不画血条，等动画结束（方块已经落位）再显示。
        if (TryGetSubstituteSplit(ball, out _, out _))
        {
            return;
        }

        float barWidth = (float)ball.HitboxWidth;
        float barX = (float)ball.X;
        float barY = (float)ball.Y - HpBarGap - HpBarHeight;

        // 方块太靠上、头顶没地方放血条时，血条改画到方块下方（原版规则：bar_y < 0 才翻下去；
        // 血条画在墙壁之上，所以压到上墙是允许的）。
        bool flipped = barY < 0f;
        if (flipped)
        {
            barY = (float)ball.Y + (float)ball.HitboxHeight + HpBarGap;
        }

        float ratio = ball.MaxHp <= 0 ? 0f : (float)Math.Clamp(ball.Hp / ball.MaxHp, 0.0, 1.0);

        // 先画绿色填充：宽度 = 血条宽 × 当前生命比例，铺满整个血条高度。
        // 生命越低右边空出来的越多，空的地方直接露出战场底色——这是 Python 原版的做法；
        // 不要先铺一块黑色底再盖（黑底会把黑色生命数字糊住，玩家会看到“一条黑块”）。
        if (ratio > 0f)
        {
            DrawRect(new Rect2(barX, barY, barWidth * ratio, HpBarHeight), UiTheme.HpBarFill);
        }

        // 再描一圈黑色边框包住整条（只描边、不填充，原版 HP_BAR_BORDER_WIDTH = 1.5）。
        DrawRectBorder(new Rect2(barX, barY, barWidth, HpBarHeight), UiTheme.HpBarBorder, HpBarBorderWidth);

        // 生命数字：血条放得下就最多显示 2 位小数，放不下依次降到 1 位、整数，字号固定 13 加粗，
        // 保证数字始终落在整条血条的宽度以内（不再显示 5 位小数，避免数字顶出血条）。
        (string hpText, int hpFontSize) = FormatHpForBar(ball.Hp, barWidth);
        UiTheme.DrawTextCentered(this, hpText, hpFontSize, UiTheme.HpText,
            barX + barWidth * 0.5f, barY + HpBarHeight * 0.5f, bold: true);

        // 护盾条画在血条外侧：血条在上方就画在血条上方；血条翻到下方就画在血条下面。
        // 和血条同一口径：先蓝色填充、再描黑边，空出来的部分露战场底色。
        if (ball.Shield > 0)
        {
            float shieldRatio = ball.MaxHp <= 0 ? 0f : (float)Math.Clamp(ball.Shield / ball.MaxHp, 0.0, 1.0);
            float shieldY = flipped ? barY + HpBarHeight + ShieldBarGap : barY - ShieldBarGap - ShieldBarHeight;
            if (shieldRatio > 0f)
            {
                DrawRect(new Rect2(barX, shieldY, barWidth * shieldRatio, ShieldBarHeight), UiTheme.ShieldBarFill);
            }

            DrawRectBorder(new Rect2(barX, shieldY, barWidth, ShieldBarHeight), UiTheme.ShieldBarBorder, ShieldBarBorderWidth);
        }
    }

    /// <summary>
    /// 血条数字排版：先试最多 2 位小数（末尾的 0 不显示），文字比血条宽就依次降到 1 位小数、整数；
    /// 字号固定 13 加粗，只有整数在极窄血条上仍放不下时才按比例缩小字号（最低 8），保证数字永不出血条。
    /// </summary>
    private static (string Text, int FontSize) FormatHpForBar(double hp, float barWidth)
    {
        const int maxFontSize = 13;
        const int minFontSize = 8;
        float widthLimit = Math.Max(1f, barWidth - 2f); // 左右各留 1px，数字不贴黑边

        foreach (int decimals in new[] { 2, 1, 0 })
        {
            double rounded = Math.Round(hp, decimals);
            string format = decimals == 0 ? "0" : decimals == 1 ? "0.#" : "0.##";
            string text = rounded.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
            if (MeasureHpText(text, maxFontSize) <= widthLimit)
            {
                return (text, maxFontSize);
            }
        }

        // 兜底：整数仍放不下（方块太窄、生命值很长）才逐步缩小字号，绝不超出整条血条的宽度。
        string integerText = Math.Round(hp).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        int fontSize = maxFontSize;
        while (fontSize > minFontSize && MeasureHpText(integerText, fontSize) > widthLimit)
        {
            fontSize--;
        }

        return (integerText, fontSize);
    }

    /// <summary>量血条数字（黑色加粗、无描边）占多宽，用于判断该用几位小数。</summary>
    private static float MeasureHpText(string text, int fontSize)
        => UiTheme.FontBold.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X;

    /// <summary>
    /// 画 buff 栏（对应 Python 原版 build_buff_icons + 画 buff栏的逻辑）：
    /// 只画状态图鉴里登记了 icon 的状态——冰冻 / 冰减速这类没登记图标的状态不会出现、也不占格子。
    /// 从左到右、从上到下排：前 BuffBarRowsInBlock 排贴着方块内底边，其余排画在方块下方；
    /// 格子边长 = 方块宽 ÷ 每排格数，夹在最小 / 最大边长之间（小方块不小于 24，大方块不超过 35）。
    /// 烧伤图标放大到格子的 1.5 倍，图标上再叠烧伤等级（左下）与层数（右下）两个小数字。
    /// </summary>
    private void DrawStatusIcons(BallState ball)
    {
        // 替身召唤动画期间不画 buff 栏，动画结束后再显示。
        if (TryGetSubstituteSplit(ball, out _, out _))
        {
            return;
        }

        Func<string, string?>? iconProvider = StatusIconProvider;
        if (!BuffBarEnabled || iconProvider is null)
        {
            return; // 整栏关闭，或没有图标来源就整栏不画（等价原版 BUFFBAR_ENABLED = False）
        }

        float tile = Mathf.Max((float)ball.HitboxWidth / BuffBarColumns, BuffBarTileMinSize);
        if (BuffBarTileMaxSize > 0f)
        {
            tile = Mathf.Min(tile, BuffBarTileMaxSize); // 最大边长 0 = 不封顶（原版规则）
        }
        int slot = 0;
        foreach (KeyValuePair<string, StatusInstance> pair in ball.Statuses)
        {
            string statusId = pair.Key;
            string? iconPath = iconProvider(statusId);
            if (string.IsNullOrEmpty(iconPath))
            {
                continue; // 没登记 icon：不画、不占格子（原版规则）
            }

            Texture2D? texture = UiTheme.LoadTexture(iconPath);
            if (texture is null)
            {
                continue; // 图标文件缺失：同样不画、不占格子（原版只打警告）
            }

            int row = slot / BuffBarColumns;
            if (row >= BuffBarRows)
            {
                break; // 3 排格位排满就不再往后画
            }

            int col = slot % BuffBarColumns;
            slot++;
            float tileX = (float)ball.X + col * tile;
            float tileY = row < BuffBarRowsInBlock
                ? (float)ball.Y + (float)ball.HitboxHeight - (BuffBarRowsInBlock - row) * tile
                : (float)ball.Y + (float)ball.HitboxHeight + (row - BuffBarRowsInBlock) * tile;

            // 图标在格子正中间；烧伤图标比格子大（占 1.5 格），居中后两边各溢出 0.25 格。
            float iconSize = statusId == "burn" ? tile * BurnIconGridRatio : tile;
            float iconX = tileX + (tile - iconSize) * 0.5f;
            float iconY = tileY + (tile - iconSize) * 0.5f;
            DrawTextureRect(texture, new Rect2(iconX, iconY, iconSize, iconSize), false);

            // 烧伤图标左下角画“等级”、右下角画“层数”（原版 BURN_NUM_*）。
            if (statusId == "burn")
            {
                DrawBurnNumbers(pair.Value, iconX, iconY, iconSize);
            }
        }
    }

    /// <summary>
    /// 烧伤图标上的等级 / 层数数字（原版 BURN_NUM_*）：左下 = 等级，右下 = 层数，深色描边；
    /// 字号从「图标大小 × 0.8」起步，两个数字加边距放不下就按比例自动缩小（最小 8），所以不会重叠。
    /// </summary>
    private void DrawBurnNumbers(StatusInstance burn, float iconX, float iconY, float iconSize)
    {
        string levelText = ((int)Math.Round(burn.GetParam("level"))).ToString();
        string stacksText = ((int)Math.Round(burn.GetParam("stacks"))).ToString();
        int numPx = Math.Max(8, (int)(iconSize * BurnNumFontSizeRatio));
        float numPad = numPx * 0.2f; // 数字离图标角的小边距（原版 num_pad = 字号 × 0.2）
        while (true)
        {
            int outline = OutlineSize(BurnNumOutlineWidth, numPx);
            float levelWidth = MeasureBold(levelText, numPx, outline);
            float stacksWidth = MeasureBold(stacksText, numPx, outline);
            if (numPx <= 8 || levelWidth + stacksWidth + 2f * numPad <= iconSize)
            {
                break;
            }

            int next = Math.Max(8, (int)(numPx * (iconSize - 2f * numPad) / (levelWidth + stacksWidth)));
            if (next >= numPx)
            {
                next = numPx - 1;
            }

            numPx = next;
            numPad = numPx * 0.2f;
        }

        int burnOutline = OutlineSize(BurnNumOutlineWidth, numPx);
        float digitBottom = iconY + iconSize - numPad; // 数字底边对齐图标底边（往上留一点边距）
        // 原版按“数字底边”定位：基线 = 底边 - descent，再换算成 DrawTextBold 的 y
        //（DrawTextBold 内部会把 y 再偏移 字号×0.35 当基线，这里先减掉）。
        float digitBaseline = digitBottom - UiTheme.FontBold.GetDescent(numPx);
        float digitY = digitBaseline - numPx * 0.35f;
        float stacksX = iconX + iconSize - numPad - MeasureBold(stacksText, numPx, burnOutline);
        UiTheme.DrawTextBold(this, levelText, numPx, BurnNumColor, iconX + numPad, digitY,
            outlineColor: BurnNumOutlineColor, outlineSize: burnOutline);
        UiTheme.DrawTextBold(this, stacksText, numPx, BurnNumColor, stacksX, digitY,
            outlineColor: BurnNumOutlineColor, outlineSize: burnOutline);
    }

    /// <summary>原版描边像素口径：描边宽 = 比例 × 字号 ÷ 24，至少 1 像素。</summary>
    private static int OutlineSize(float widthRatio, int fontSize)
        => Math.Max(1, (int)Math.Ceiling(widthRatio * fontSize * OutlineUnit));

    /// <summary>量加粗文字占多宽（含两侧描边），用于“放不下就自动缩小字号”的判断。</summary>
    private static float MeasureBold(string text, int fontSize, int outlineSize)
        => UiTheme.FontBold.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X + outlineSize * 2f;

    // ---------- 状态数字 / 选中描边 ----------

    private void DrawStatusNumbers(BallState ball)
    {
        // 替身召唤动画期间不画状态数字，动画结束后再显示。
        if (TryGetSubstituteSplit(ball, out _, out _))
        {
            return;
        }

        if (ball.Statuses.TryGetValue("frozen", out StatusInstance? frozen))
        {
            // 左上角：冰冻剩余秒（两位小数，白色粗体）
            UiTheme.DrawTextBold(this, frozen.TimeLeft.ToString("0.00"), 12, FrozenTimeColor, (float)ball.X + 1f, (float)ball.Y - 2f);

            // 右上角：冻结期间被撞次数（黄色粗体）
            string hits = ((int)Math.Round(frozen.GetParam("freeze_hit_count"))).ToString();
            float textWidth = UiTheme.FontBold.GetStringSize(hits, HorizontalAlignment.Left, -1, 12).X;
            UiTheme.DrawTextBold(this, hits, 12, FreezeHitColor, (float)(ball.X + ball.HitboxWidth) - textWidth - 1f, (float)ball.Y - 2f);
        }

        // 方块中心：充能次数（只有 >0 才显示）。字号 = 方块宽度 × 0.75，带深蓝描边；
        // 次数很大放不下时按原版算法按比例自动缩小（左右各留字号 15% 的边距），保证不超出方块。
        if (ball.ChargeCount > 0)
        {
            string text = ball.ChargeCount.ToString();
            int fontSize = Math.Max(8, (int)Math.Round((float)ball.HitboxWidth * 0.75f));
            float pad = fontSize * 0.15f;
            while (true)
            {
                int outline = OutlineSize(ChargeNumOutlineWidth, fontSize);
                float width = MeasureBold(text, fontSize, outline);
                if (fontSize <= 8 || width + 2f * pad <= (float)ball.HitboxWidth)
                {
                    break;
                }

                int next = Math.Max(8, (int)(fontSize * ((float)ball.HitboxWidth - 2f * pad) / width));
                if (next >= fontSize)
                {
                    next = fontSize - 1;
                }

                fontSize = next;
                pad = fontSize * 0.15f;
            }

            // 原版用 anchor=0.5（文字中心）定位：数字正中心 = 方块正中心（垂直也真居中）。
            UiTheme.DrawTextCentered(
                this,
                text,
                fontSize,
                ChargeNumColor,
                (float)ball.CenterX,
                (float)ball.CenterY,
                bold: true,
                outlineColor: ChargeNumOutlineColor,
                outlineSize: OutlineSize(ChargeNumOutlineWidth, fontSize));
        }
    }

    private void DrawSelectionOutline(BallState ball)
    {
        if (ball.IsCircle)
        {
            DrawArc(
                new Vector2((float)ball.CenterX, (float)ball.CenterY),
                (float)ball.HitboxWidth * 0.5f,
                0f,
                Mathf.Tau,
                64,
                SelectedOutlineColor,
                3.0f,
                true);
        }
        else
        {
            DrawRect(new Rect2((float)ball.X, (float)ball.Y, (float)ball.HitboxWidth, (float)ball.HitboxHeight), SelectedOutlineColor, false, 3.0f);
        }
    }
}
