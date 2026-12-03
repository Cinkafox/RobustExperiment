using Robust.Client.Graphics;

namespace Content.Client.Viewport;

public interface IContentOverlay
{
    public void Draw(in ContentOverlayArgs args);
}

public record struct ContentOverlayArgs(DrawingHandleScreen Handle, UIBox2i Bounds, float Scale);