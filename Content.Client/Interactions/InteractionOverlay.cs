using System.Numerics;
using Content.Client.Resources;
using Content.Client.Viewport;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;

namespace Content.Client.Interactions;

public sealed partial class InteractionOverlay: IContentOverlay
{
    [Dependency] private IResourceCache _resCache = default!;
    [Dependency] private IUserInterfaceManager _uiManager = default!;

    private Font _font = default!;
    
    public string? CurrText {get; set; }

    public InteractionOverlay()
    {
        IoCManager.InjectDependencies(this);
    }

    private float _oldScale = 0;
    
    public void Draw(in ContentOverlayArgs args)
    {
        if(CurrText == null) return;

        var baseScale = args.Scale * 0.9f;
        if (_oldScale != baseScale)
        {
            _font = _resCache.GetFont("/Fonts/Minecraft/minecraft.ttf", (int)(15 * baseScale));
            _oldScale = baseScale;
        }
        
        DrawInteraction(args.Handle, args.Bounds, CurrText, baseScale);
    }

    private void DrawInteraction(DrawingHandleScreen handle, UIBox2i bounds, string textId, float scale)
    {
        var text = "E: " + textId;
        
        var size = handle.GetDimensions(_font, text, scale);
        var startPos = new Vector2(bounds.Right / 2 - size.X / 2, 20 * scale);

        handle.DrawRect(
            UIBox2.FromDimensions(startPos - new Vector2(5) - new Vector2(20, 0),
                size + new Vector2(5 * 2) + new Vector2(20 * 2, 0)), Color.FromHex("#22222299"));
        handle.DrawRect(
            UIBox2.FromDimensions(startPos - new Vector2(5) - new Vector2(10, 0),
                size + new Vector2(5 * 2) + new Vector2(10 * 2, 0)), Color.FromHex("#222222CC"));
        handle.DrawRect(UIBox2.FromDimensions(startPos - new Vector2(5), size + new Vector2(5 * 2)),
            Color.FromHex("#222222"));

        handle.DrawString(_font, startPos, text);
    }
}