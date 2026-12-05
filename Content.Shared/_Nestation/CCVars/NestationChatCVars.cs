// Nestation New City CC BY-NC 3.0
using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Shared._Nestation.CCVars;

[CVarDefs]
public sealed class NestationChatCVars : CVars
{
    /// <summary>
    /// Показывать над головой текст, который игрок сейчас набирает в чате. Виден только самому игроку.
    /// </summary>
    public static readonly CVarDef<bool> ChatTypingPreviewEnabled =
        CVarDef.Create("chat.typing_preview_enabled", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Прозрачность фона пузыря с набираемым текстом, от 0 до 1.
    /// </summary>
    public static readonly CVarDef<float> PreviewBubbleBackgroundOpacity =
        CVarDef.Create("accessibility.preview_bubble_background_opacity", 0.5f, CVar.CLIENTONLY | CVar.ARCHIVE);
}
