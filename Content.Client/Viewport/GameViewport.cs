using System.Numerics;
using System.Text;
using Content.Client.Chat;
using Content.Client.ConfigurationUI;
using Content.Client.DimensionEnv;
using Content.Client.DimensionEnv.ObjRes;
using Content.Client.Resources;
using Content.Client.Transform;
using Content.Shared.Camera;
using Content.Shared.Mouse;
using Content.Shared.Physics;
using Content.Shared.Physics.Components;
using Content.Shared.Physics.Data;
using Content.Shared.Transform;
using Content.Shared.Utils;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.ResourceManagement;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Profiling;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Transform3dComponent = Content.Shared.Transform.Components.Transform3dComponent;

namespace Content.Client.Viewport;

public sealed partial class GameViewport : Control
{
    [Dependency] private ProfManager _profManager = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IInputManager _inputManager = default!;
    [Dependency] private IUserInterfaceManager _userInterfaceManager = default!;
    [Dependency] private ConfigurationUIManager _configuration = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IResourceCache _resourceCache = default!;
    [Dependency] private IClyde _clyde = default!;
    
    private bool RelativeMode
    {
        get;
        set
        {
            if(value == field)
                return;
            
            field = value;
            _clyde.MainWindow.SetRelativeMouseMode(value);
        }
    }

    public bool EnableMouseRelative
    {
        get;
        set
        {
            MouseFilter = value ? MouseFilterMode.Stop : MouseFilterMode.Pass;
            field = value;
        }
    } = true;

    private CameraSystem? _cameraSystem;
    private Transform3dVisualsSystem? _transform3dVisuals;
    private ChatSystem? _chatSystem;
    private Font? _chatFont;
    
    private readonly ShaderInstance _skyInstance;
    
    public readonly DrawingInstance DrawingInstance;

    private List<IContentOverlay> _overlays = [];

    public void AddOverlay(IContentOverlay overlay)
    {
        _overlays.Add(overlay);
    }

    public void RemoveOverlay(IContentOverlay overlay)
    {
        _overlays.Remove(overlay);
    }
    
    public GameViewport()
    {
        IoCManager.InjectDependencies(this);
        RectClipContent = true;
        DrawingInstance = new DrawingInstance(_prototypeManager);
        
        _skyInstance = _prototypeManager.Index<ShaderPrototype>("SkyShader").InstanceUnique();
    }
    
    private void DrawSkyBox(CameraSystem cameraSystem,DrawingHandleScreen handle)
    {
        if(!cameraSystem.TryGetCamera(_playerManager.LocalEntity, out var camera)) 
            return;

        var angle = Matrix4Helpers.TransformVector(Vector3.UnitX, camera.Value.Comp2.WorldRotation);

        _skyInstance.SetParameter("cameraDir", angle);
        
        handle.UseShader(_skyInstance);
        handle.DrawRect(PixelRect, Color.White);
        handle.UseShader(null);
    }

    private void DrawChatBubbles(DrawingHandleScreen handle, DrawingHandle3d drawHandle)
    {
        var chat = _chatSystem ??= _entityManager.System<ChatSystem>();
        var messages = chat.Messages;

        if (messages.Count == 0)
            return;

        var font = _chatFont ??= _resourceCache.GetFont("/Fonts/Minecraft/minecraft.ttf", 14);
        const float scale = 1f;
        var lineHeight = (float) font.GetLineHeight(scale);
        var stacks = new Dictionary<EntityUid, int>();

        for (var i = messages.Count - 1; i >= 0; i--)
        {
            var message = messages[i];

            if (!_entityManager.TryGetComponent<Transform3dComponent>(message.Source, out var transform))
                continue;

            var anchor = transform.WorldPosition + new Vector3(0f, 2.2f, 0f);

            if (!drawHandle.TryWorldToScreen(anchor, out var screenPosition))
                continue;

            var stack = stacks.GetValueOrDefault(message.Source);
            stacks[message.Source] = stack + 1;
            screenPosition.Y -= stack * (lineHeight + 10f);

            var textWidth = MeasureTextWidth(font, message.Text, scale);
            var bubbleSize = new Vector2(MathF.Max(textWidth, 24f) + 12f, lineHeight + 8f);
            var topLeft = screenPosition - new Vector2(bubbleSize.X * 0.5f, bubbleSize.Y);

            handle.DrawRect(new UIBox2(topLeft, topLeft + bubbleSize), new Color(0.05f, 0.05f, 0.08f, 0.85f));
            handle.DrawString(font, topLeft + new Vector2(6f, 4f), message.Text, scale, Color.White);
        }
    }

    private static float MeasureTextWidth(Font font, string text, float scale)
    {
        var width = 0f;

        foreach (var rune in text.EnumerateRunes())
        {
            if (font.TryGetCharMetrics(rune, scale, out var metrics))
                width += metrics.Advance;
        }

        return width;
    }
    
    protected override void Draw(DrawingHandleScreen handle)
    {
        using (_profManager.Group("3d"))
        {
            Draw3d(handle);
        }

        foreach (var overlay in _overlays)
        {
           overlay.Draw(new ContentOverlayArgs(handle, PixelSizeBox, UIScale));
        }
    }

    private void Draw3d(DrawingHandleScreen handle)
    {
        if(_configuration.GetValue<bool>("pause_render"))
            return;

        if (_cameraSystem is null)
            _cameraSystem = _entityManager.System<CameraSystem>();
        
        if(!_cameraSystem.TryGetCamera(_playerManager.LocalEntity, out var camera))
           return;

        var transform3dVisuals = _transform3dVisuals ??= _entityManager.System<Transform3dVisualsSystem>();

        if(_configuration.GetValue<bool>("render_shitty_skybox"))
        {
            using (_profManager.Group("DrawSkyBox"))
            {
                DrawSkyBox(_cameraSystem, handle);
            }
        }

        var translate  = Matrix4Helpers.TransformVector(camera.Value.Comp1.Shift, camera.Value.Comp2.WorldAngle - camera.Value.Comp1.Rotation);
        var cameraProperties = new CameraProperties(camera.Value.Comp2.WorldPosition + translate, camera.Value.Comp2.WorldAngle, camera.Value.Comp1.FoV);
        
        var drawHandle = new DrawingHandle3d(handle, PixelSize.X, PixelSize.Y, cameraProperties, DrawingInstance);
        
        if (_configuration.GetValue<bool>("render_debug"))
            drawHandle.DrawDebug = true;

        //var ray = drawHandle.GetMouseRay(UserInterfaceManager.MousePositionScaled.Position);
        //TODO: ray item selection
                
        if (!_configuration.GetValue<bool>("render_lighting"))
            drawHandle.DrawLighting = false;

        using (_profManager.Group("DrawAllMeshes"))
        {
            var query = _entityManager.EntityQueryEnumerator<Transform3dComponent, ModelComponent>();
            while (query.MoveNext(out var uid, out var transform3dComponent, out var modelComponent))
            {
                if (!modelComponent.MeshRenderInitialized)
                {
                    modelComponent.MeshRender = new MeshRender(modelComponent.CurrentMesh,
                        DrawingInstance.AllocTexture(modelComponent.CurrentMesh.Materials));
                    modelComponent.MeshRenderInitialized = true;
                }

                modelComponent.MeshRender.Transform = transform3dVisuals.GetWorldMatrix(uid, transform3dComponent);

                using (_profManager.Group("DrawMesh_"+uid))
                {
                    modelComponent.MeshRender.Draw(drawHandle);
                }
            }
        }
        
        using (_profManager.Group("Flush"))
        {
            drawHandle.Flush(_profManager);
        }

        using (_profManager.Group("DrawChatBubbles"))
        {
            DrawChatBubbles(handle, drawHandle);
        }
        
        if(_configuration.GetValue<bool>("transform_view_enabled"))
        {
            using (_profManager.Group("DrawTransform"))
            {
                var q1 = _entityManager.EntityQueryEnumerator<ConstraintComponent>();

                while (q1.MoveNext(out var constraint))
                {
                    var debugHandler = new DebugDrawingHandle();
                    foreach (var constraintsValue in constraint.Constraints.Values)
                    {
                        constraintsValue.DrawDebug(debugHandler);
                    }
                    
                    foreach (var (radius, position) in debugHandler.SphereBuffer)
                    {
                        drawHandle.DrawCircle(position, radius);
                    }
                    
                    foreach (var (start, end) in debugHandler.LineBuffer)
                    {
                        drawHandle.DrawLine(start, end);
                    }
                    
                    foreach (var vertexes in debugHandler.VertexBuffer)
                    {
                        drawHandle.DrawDebugFace(vertexes);
                    }
                }
                
                var q2 = _entityManager.EntityQueryEnumerator<Transform3dComponent>();
                while (q2.MoveNext(out var transform3d))
                {
                    drawHandle.DrawCircle(transform3d.WorldPosition, 0.05f);
                }

                var q = _entityManager.EntityQueryEnumerator<Transform3dComponent, RigidBodyComponent>();
                while (q.MoveNext(out var transform3d, out var rigidBodyComponent))
                {
                    var transformedPhysics = new TransformedPhysicShape(transform3d, rigidBodyComponent.Shape);
                    var debugHandler = new DebugDrawingHandle();
                    rigidBodyComponent.Shape.DrawShape(debugHandler, transformedPhysics);
                
                    foreach (var (radius, position) in debugHandler.SphereBuffer)
                    {
                        drawHandle.DrawCircle(position, radius);
                    }

                    foreach (var (start, end) in debugHandler.LineBuffer)
                    {
                        drawHandle.DrawLine(start, end);
                    }

                    foreach (var vertexes in debugHandler.VertexBuffer)
                    {
                        drawHandle.DrawDebugFace(vertexes);
                    }
                }
            }
        }
    }
    
    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Handled)
            return;

        _inputManager.ViewportKeyEvent(this, args);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Handled)
            return;

        _inputManager.ViewportKeyEvent(this, args);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_userInterfaceManager.ControlFocused == this)
        {
            if(!EnableMouseRelative) 
                EnableMouseRelative = true;
        }
        
        if(_userInterfaceManager.CurrentlyHovered == this && EnableMouseRelative)
        {
            if(!RelativeMode)
                RelativeMode = true;
        }
        else
        {
            if(RelativeMode)
                RelativeMode = false;
        }
    }

    private const float RadiansPerPixel = 0.12f * MathF.PI / 180f;
    
    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        if(!RelativeMode) return;
        
        var relativeMovement = RadiansPerPixel * args.Relative;
        
        if(_playerManager.LocalEntity is not null)
            _entityManager.EventBus.RaiseLocalEvent(_playerManager.LocalEntity.Value, new OnMouseMoveEvent(relativeMovement));
    }
}