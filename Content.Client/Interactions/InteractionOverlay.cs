using System.Numerics;
using Content.Client.Resources;
using Content.Client.Viewport;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;

namespace Content.Client.Interactions;

public sealed partial class InteractionOverlay: IContentOverlay
{
    [Dependency] private IResourceCache _resCache = default!;

    private readonly Font _font;
    
    public string? CurrText {get; set; }

    public InteractionOverlay()
    {
        IoCManager.InjectDependencies(this);
        _font = _resCache.GetFont("/Fonts/Minecraft/minecraft.ttf", 25);
    }
    
    public void Draw(in ContentOverlayArgs args)
    {
        if(CurrText == null) return;
        DrawInteraction(args.Handle, args.Bounds, CurrText);
    }

    private void DrawInteraction(DrawingHandleScreen handle, UIBox2i bounds, string textId)
    {
        var text = "E: " + textId;
        
        var size = handle.GetDimensions(_font, text, 1);
        var startPos = new Vector2(bounds.Right / 2 - size.X / 2, 20);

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