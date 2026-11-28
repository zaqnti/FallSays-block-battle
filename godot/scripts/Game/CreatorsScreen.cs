using System;
using System.Collections.Generic;
using Godot;

namespace BallGame.Game;

/// <summary>
/// 创作者页：把参与游戏的人按「游戏设计 / 游戏代码 / 创意提供 / 赞助」四个板块列出来。
///
/// 界面骨架（背景、标题、返回按钮、详情弹窗）写在 <c>scenes/Creators.tscn</c>；
/// 本脚本负责三件事：
///   ① 从 <c>assets/data/creators.json</c> 读名单，按数据顺序生成板块标题和名字；
///   ② 有详细说明的名字做成可点文字，点击后显示详情弹窗；
///   ③ 详情弹窗打开时，按 ESC 只关弹窗；没有弹窗时按 ESC / 点「返回主界面」回主界面。
///
/// 名单为空时页面只显示四个板块标题，不显示占位文字；以后在 creators.json 里加人即可。
/// </summary>
public partial class CreatorsScreen : Control
{
    /// <summary>点「返回主界面」或没有弹窗时按 ESC：请上层回到游戏主界面。</summary>
    public event Action? BackRequested;

    private static readonly Color SectionTitleColor = Color.Color8(242, 209, 139);
    private static readonly Color CreatorNameColor = Color.Color8(232, 238, 248);
    private static readonly Color CreatorNameHoverColor = Colors.White;

    private VBoxContainer _sectionList = null!;
    private Control _detailOverlay = null!;
    private Panel _detailPanel = null!;
    private Label _detailName = null!;
    private RichTextLabel _detailBody = null!;

    public override void _Ready()
    {
        _sectionList = GetNode<VBoxContainer>("ContentScroll/Content");
        _detailOverlay = GetNode<Control>("DetailOverlay");
        _detailPanel = GetNode<Panel>("DetailOverlay/DetailPanel");
        _detailName = GetNode<Label>("DetailOverlay/DetailPanel/Margin/VBox/DetailName");
        _detailBody = GetNode<RichTextLabel>("DetailOverlay/DetailPanel/Margin/VBox/DetailBody");

        GetNode<Button>("BackButton").Pressed += () => BackRequested?.Invoke();
        _detailOverlay.GuiInput += OnDetailOverlayGuiInput;

        BuildSections(CreatorCatalog.Load());
    }

    /// <summary>
    /// 根据名单生成页面：每个板块先放标题，再放名字，板块之间只留一小段空白。
    /// 不画横线、不用边框，避免把名单切成一格一格的表格。
    /// </summary>
    private void BuildSections(List<CreatorSection> sections)
    {
        foreach (Node child in _sectionList.GetChildren())
        {
            child.QueueFree();
        }

        for (int sectionIndex = 0; sectionIndex < sections.Count; sectionIndex++)
        {
            CreatorSection section = sections[sectionIndex];
            _sectionList.AddChild(BuildSectionTitle(section.Title));
            foreach (CreatorEntry creator in section.Creators)
            {
                _sectionList.AddChild(BuildCreatorRow(creator));
            }

            // 板块之间只空一小行；最后一个板块后面不需要额外留白。
            if (sectionIndex < sections.Count - 1)
            {
                _sectionList.AddChild(new Control
                {
                    CustomMinimumSize = new Vector2(0, 14),
                    MouseFilter = MouseFilterEnum.Ignore,
                });
            }
        }
    }

    /// <summary>板块标题：只靠字号、颜色和上下间距区分，不加分隔线。</summary>
    private static Label BuildSectionTitle(string title)
    {
        var label = new Label
        {
            Text = title,
            CustomMinimumSize = new Vector2(0, 42),
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeFontOverride("font", UiTheme.FontBold);
        label.AddThemeFontSizeOverride("font_size", 30);
        label.AddThemeColorOverride("font_color", SectionTitleColor);
        return label;
    }

    /// <summary>
    /// 一个名字：有详细说明时用扁平文字按钮（可点、悬停变白）；
    /// 没有详细说明时用普通文字，点击不会有任何反应。
    /// </summary>
    private Control BuildCreatorRow(CreatorEntry creator)
    {
        if (!creator.HasDescription)
        {
            var label = new Label
            {
                Text = creator.Name,
                CustomMinimumSize = new Vector2(0, 34),
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            label.AddThemeFontOverride("font", UiTheme.Font);
            label.AddThemeFontSizeOverride("font_size", 22);
            label.AddThemeColorOverride("font_color", CreatorNameColor);
            return label;
        }

        var button = new Button
        {
            Text = creator.Name,
            Flat = true,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0, 34),
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            ClipText = true,
        };
        button.AddThemeFontOverride("font", UiTheme.Font);
        button.AddThemeFontSizeOverride("font_size", 22);
        button.AddThemeColorOverride("font_color", CreatorNameColor);
        button.AddThemeColorOverride("font_hover_color", CreatorNameHoverColor);
        button.AddThemeColorOverride("font_pressed_color", CreatorNameHoverColor);
        button.AddThemeColorOverride("font_focus_color", CreatorNameColor);
        button.AddThemeStyleboxOverride("normal", UiTheme.GetStyleBox(Colors.Transparent, null, 0, 6));
        button.AddThemeStyleboxOverride("hover", UiTheme.GetStyleBox(new Color(1, 1, 1, 0.07f), null, 0, 6));
        button.AddThemeStyleboxOverride("pressed", UiTheme.GetStyleBox(new Color(1, 1, 1, 0.12f), null, 0, 6));
        button.AddThemeStyleboxOverride("focus", UiTheme.GetStyleBox(Colors.Transparent, null, 0, 6));
        button.Pressed += () => ShowDetail(creator);
        return button;
    }

    /// <summary>打开详情弹窗：名字 + 详细说明，并把正文滚回最上面。</summary>
    private void ShowDetail(CreatorEntry creator)
    {
        _detailName.Text = creator.Name;
        _detailBody.Text = creator.Description;
        _detailBody.ScrollToLine(0);
        _detailOverlay.Visible = true;
    }

    /// <summary>关闭详情弹窗，回到创作者名单。</summary>
    private void CloseDetail()
    {
        _detailOverlay.Visible = false;
    }

    /// <summary>
    /// 点击弹窗外的区域关闭弹窗；点面板内部不关闭。
    /// 面板有自己的 mouse_filter = Stop，所以正常情况下点内部根本不会走到这里；
    /// 这里再判断一次矩形，防止以后改场景时误把面板设成忽略鼠标。
    /// </summary>
    private void OnDetailOverlayGuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton mouse
            || !mouse.Pressed
            || mouse.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        if (!_detailPanel.GetGlobalRect().HasPoint(mouse.GlobalPosition))
        {
            CloseDetail();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key
            || !key.Pressed
            || key.Echo
            || key.Keycode != Key.Escape)
        {
            return;
        }

        HandleEscape();
        // 已经处理过这次 ESC，避免主场景再把它当成“退出游戏”。
        GetViewport().SetInputAsHandled();
    }

    /// <summary>ESC 的实际动作：有弹窗先关弹窗，没有弹窗才返回主界面。</summary>
    private void HandleEscape()
    {
        if (_detailOverlay.Visible)
        {
            CloseDetail();
        }
        else
        {
            BackRequested?.Invoke();
        }
    }

}
