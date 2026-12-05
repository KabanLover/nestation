// Nestation New City CC BY-NC 3.0
using System.Numerics;
using Content.Client.Chat.UI;
using Content.Shared._Nestation.CCVars;
using Content.Shared.Speech;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client._Nestation.Chat;

public sealed partial class PreviewBubble : Control
{
    [Dependency] private IEyeManager _eyeManager = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IConfigurationManager _config = default!;

    private const float EntityVerticalOffset = 0.5f;

    private readonly TransformSystem _transformSystem;
    private readonly EntityUid _senderEntity;
    private readonly RichTextLabel _label;
    private readonly PanelContainer _panel;
    private float _verticalOffsetAchieved;

    public float VerticalOffset { get; set; }

    public Vector2 ContentSize { get; private set; }

    public PreviewBubble(EntityUid senderEntity)
    {
        IoCManager.InjectDependencies(this);
        _senderEntity = senderEntity;
        _transformSystem = _entityManager.System<TransformSystem>();

        RectClipContent = true;

        _label = new RichTextLabel
        {
            MaxWidth = SpeechBubble.SpeechMaxWidth,
        };

        _panel = new PanelContainer
        {
            StyleClasses = { "speechBox", "sayBox" },
            Children = { _label },
            ModulateSelfOverride = Color.White.WithAlpha(_config.GetCVar(NestationChatCVars.PreviewBubbleBackgroundOpacity)),
        };

        AddChild(_panel);
        ForceRunStyleUpdate();
    }

    public float UpdateText(string text)
    {
        var oldHeight = ContentSize.Y;

        var msg = new FormattedMessage();
        msg.AddText(text);
        _label.SetMessage(msg);
        _panel.Measure(Vector2Helpers.Infinity);
        ContentSize = _panel.DesiredSize;

        if (oldHeight == 0f)
            _verticalOffsetAchieved = -ContentSize.Y;

        return ContentSize.Y - oldHeight;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_entityManager.Deleted(_senderEntity))
        {
            Modulate = Color.White.WithAlpha(0);
            return;
        }

        if (MathHelper.CloseToPercent(_verticalOffsetAchieved - VerticalOffset, 0, 0.1))
        {
            _verticalOffsetAchieved = VerticalOffset;
        }
        else
        {
            _verticalOffsetAchieved = MathHelper.Lerp(_verticalOffsetAchieved, VerticalOffset, 10 * args.DeltaSeconds);
        }

        if (!_entityManager.TryGetComponent<TransformComponent>(_senderEntity, out var xform)
            || xform.MapID != _eyeManager.CurrentEye.Position.MapId)
        {
            Modulate = Color.White.WithAlpha(0);
            return;
        }

        Modulate = Color.White;

        var baseOffset = 0f;
        if (_entityManager.TryGetComponent<SpeechComponent>(_senderEntity, out var speech))
            baseOffset = speech.SpeechBubbleOffset;

        var offset = (-_eyeManager.CurrentEye.Rotation).ToWorldVec() * -(EntityVerticalOffset + baseOffset);
        var worldPos = _transformSystem.GetRenderWorldPosition((_senderEntity, xform)) + offset;

        var lowerCenter = _eyeManager.WorldToScreen(worldPos) / UIScale;
        var screenPos = lowerCenter - new Vector2(ContentSize.X / 2, ContentSize.Y + _verticalOffsetAchieved);
        screenPos = (screenPos * 2).Rounded() / 2;
        LayoutContainer.SetPosition(this, screenPos);

        var height = MathF.Ceiling(MathHelper.Clamp(lowerCenter.Y - screenPos.Y, 0, ContentSize.Y));
        SetHeight = height;
    }
}
