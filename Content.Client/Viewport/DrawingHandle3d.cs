using System.Numerics;
using Content.Client.Utils;
using Content.Shared.Utils;
using Robust.Client.Graphics;
using Robust.Shared.Physics;
using Robust.Shared.Profiling;

namespace Content.Client.Viewport;

public sealed class DrawingHandle3d : IDisposable
{
    private const float GroundNormalY = 0.99f;

    private bool Disposed { get; set; }
    
    private readonly DrawingHandleBase _handleBase;
    public readonly DrawingInstance DrawingInstance;

    private ClippingInstance ClippingInstance => DrawingInstance.ClippingInstance;

    private readonly float _width;
    private readonly float _height;
    
    public bool DrawDebug = false;
    public bool DrawLighting = true;

    private readonly CameraProperties _cameraProperties;

    private Matrix4x4 ViewMatrix;
    private Matrix4x4 ProjectionMatrix;
    private Matrix4x4 ViewProjectionMatrix;
    private Matrix4x4 InverseViewProjectionMatrix;
    
    private Vector3 ToScreenVec(Vector4 clipPos)
    {
        if (MathF.Abs(clipPos.W) < 1e-6f)
            return Vector3.Zero;
        
        var ndcX = clipPos.X / clipPos.W;
        var ndcY = clipPos.Y / clipPos.W;
        var ndcZ = clipPos.Z / clipPos.W;
        
        var screenX = (ndcX + 1.0f) * 0.5f * _width;
        var screenY = (ndcY + 1.0f) * 0.5f * _height; 
        
        return new Vector3(screenX, screenY, ndcZ);
    }

    public void DrawDebugFace(List<Vector4> vertices)
    {
        for (int i = 1; i < vertices.Count - 1; i++)
        {
            var triangle = DrawingInstance.DebugTriangleBuffer.Take();
            triangle.p1 = vertices[0];
            triangle.p2 = vertices[i];
            triangle.p3 = vertices[i+1];

            DrawDebugTriangle(triangle);
        }
    }
    
    public bool TryWorldToScreen(Vector3 worldPosition, out Vector2 screenPosition)
    {
        screenPosition = default;

        var clipPos = Vector4.Transform(new Vector4(worldPosition, 1.0f), ViewProjectionMatrix);

        if (clipPos.W >= 0f || MathF.Abs(clipPos.W) < 1e-6f)
            return false;

        var invW = 1f / clipPos.W;
        var ndcX = clipPos.X * invW;
        var ndcY = clipPos.Y * invW;

        if (MathF.Abs(ndcX) > 1f || MathF.Abs(ndcY) > 1f)
            return false;

        screenPosition = new Vector2(
            (ndcX + 1.0f) * 0.5f * _width,
            (ndcY + 1.0f) * 0.5f * _height);

        return true;
    }

    public Ray3D GetMouseRay(Vector2 ndc)
    {
        var farPoint4 = Vector4.Transform(new Vector3(ndc.X, ndc.Y, 1.0f), InverseViewProjectionMatrix);
        var farPoint = new Vector3(farPoint4.X, farPoint4.Y, farPoint4.Z) / farPoint4.W;
        var direction = Vector3.Normalize(farPoint - _cameraProperties.Position);

        return new Ray3D { Origin = _cameraProperties.Position, Direction = direction };
    }

    public void DrawDebugTriangle(Triangle triangle)
    {
        var normal = Vector3.Normalize(triangle.Normal());
        var vCameraRay = Vector3.Normalize(triangle.GetP1() - _cameraProperties.Position);
        
        if (Vector3.Dot(normal, vCameraRay) >= 0f)
            return;
        
        triangle.Transform(ViewMatrix);
        
        ClippingInstance.ClipAgainstClip(
            new Vector3(0.0f, 0.0f, 0.1f), 
            new Vector3(0.0f, 0.0f, 1.0f), 
            triangle, 
            DrawingInstance);
        
        foreach (var clippedTriangle in ClippingInstance.DebugClipping)
        {
            clippedTriangle.Transform(ProjectionMatrix);
            
            clippedTriangle.SetP1(ToScreenVec(clippedTriangle.p1));
            clippedTriangle.SetP2(ToScreenVec(clippedTriangle.p2));
            clippedTriangle.SetP3(ToScreenVec(clippedTriangle.p3));
            
            SetVector2Data(ref DrawingInstance.DrawVertexUntexturedBuffer[0], clippedTriangle.p1.X, clippedTriangle.p1.Y);
            SetVector2Data(ref DrawingInstance.DrawVertexUntexturedBuffer[1], clippedTriangle.p2.X, clippedTriangle.p2.Y);
            SetVector2Data(ref DrawingInstance.DrawVertexUntexturedBuffer[2], clippedTriangle.p3.X, clippedTriangle.p3.Y);
            
            _handleBase.DrawPrimitives(DrawPrimitiveTopology.LineLoop, DrawingInstance.DrawVertexUntexturedBuffer, Color.White);
        }
    }

    public void DrawCircle(Vector3 worldPosition, float worldRadius)
    {
        var clipPos = Vector4.Transform(new Vector4(worldPosition, 1.0f), ViewProjectionMatrix);

        if (clipPos.W >= 0f)
            return;

        var invW = 1f / clipPos.W;
        var ndcX = clipPos.X * invW;
        var ndcY = clipPos.Y * invW;

        if (MathF.Abs(ndcX) > 1.0f || MathF.Abs(ndcY) > 1.0f) return;

        var screenX = (ndcX + 1.0f) * 0.5f * _width;
        var screenY = (ndcY + 1.0f) * 0.5f * _height;

        var radiusPixels = worldRadius * ProjectionMatrix.M22 * -invW * (_height * 0.5f);

        if (radiusPixels < 0.5f) return;

        _handleBase.DrawCircle(new Vector2(screenX, screenY), radiusPixels, Color.White, false);
    }
    
    private const float NearPlaneZ = 0.1f;

    public void DrawLine(Vector3 worldStart, Vector3 worldEnd)
    {
        var start = Vector4.Transform(new Vector4(worldStart, 1.0f), ViewMatrix);
        var end = Vector4.Transform(new Vector4(worldEnd, 1.0f), ViewMatrix);

        if (start.Z < NearPlaneZ && end.Z < NearPlaneZ)
            return;

        if (start.Z < NearPlaneZ)
            start = ClipToNearPlane(start, end);
        else if (end.Z < NearPlaneZ)
            end = ClipToNearPlane(end, start);

        var clipStart = Vector4.Transform(start, ProjectionMatrix);
        var clipEnd = Vector4.Transform(end, ProjectionMatrix);

        if (clipStart.W >= 0f || clipEnd.W >= 0f)
            return;

        var screenStart = ToScreenVec(clipStart);
        var screenEnd = ToScreenVec(clipEnd);

        _handleBase.DrawLine(
            new Vector2(screenStart.X, screenStart.Y),
            new Vector2(screenEnd.X, screenEnd.Y),
            Color.White);
    }

    private static Vector4 ClipToNearPlane(Vector4 behind, Vector4 front)
    {
        var denominator = front.Z - behind.Z;
        if (MathF.Abs(denominator) < 1e-6f)
            return front;

        var t = (NearPlaneZ - behind.Z) / denominator;
        return Vector4.Lerp(behind, front, t);
    }

    public void DrawPolygon(TexturedTriangle triangle)
    {
        CheckDisposed();
        
        var normal = Vector3.Normalize(triangle.Triangle.Normal());
        var vCameraRay = Vector3.Normalize(triangle.Triangle.GetP1() - _cameraProperties.Position);
        if (Vector3.Dot(normal, vCameraRay) >= 0f)
            return;
        
        triangle.Normal = normal;
        
        triangle.Triangle.Transform(ViewMatrix);
        
        ClippingInstance.ClipAgainstClip(
            new Vector3(0.0f, 0.0f, 0.1f), 
            new Vector3(0.0f, 0.0f, 1.0f), 
            triangle, 
            DrawingInstance);

        foreach (var clippedTriangle in ClippingInstance.Clipping)
        {
            // Ground-like surfaces use the farthest depth so they don't pop over
            // entities standing on them. Other faces use centroid depth to avoid
            // large meshes (walls/buildings) being sorted by a single near corner,
            // which made characters/entities render behind them.
            if (MathF.Abs(clippedTriangle.Normal.Y) >= GroundNormalY)
                clippedTriangle.Triangle.SetViewSpaceZToFarthest();
            else
                clippedTriangle.Triangle.SetViewSpaceZToCentroid();

            clippedTriangle.Triangle.Transform(ProjectionMatrix);

            // Convert texture coordinates to screen-space perspective form (u/w, v/w, 1/w)
            // before SetP* overwrites W with 1. This is what makes interpolation
            // perspective-correct instead of affine.
            clippedTriangle.TransformTexture();

            clippedTriangle.Triangle.SetP1(ToScreenVec(clippedTriangle.Triangle.p1));
            clippedTriangle.Triangle.SetP2(ToScreenVec(clippedTriangle.Triangle.p2));
            clippedTriangle.Triangle.SetP3(ToScreenVec(clippedTriangle.Triangle.p3));
            
            DrawingInstance.AddTriangleDrawn(clippedTriangle);
        }
    }
    
    public void Flush(ProfManager profManager)
    {
        using(profManager.Group("prepare_frame"))
        {
            DrawingInstance.PrepareFrame();
        }
        
        using(profManager.Group("draw_frame"))
        {
            foreach (var triToRaster in DrawingInstance.EnumerateDrawnTriangles())
            {
                DrawPrimitiveTriangleWithClipping(triToRaster);
            }
        }
        
        using(profManager.Group("flush_frame"))
        {
            DrawingInstance.Flush();
        }
        Dispose();
    }
    
    private void FlushScreen(TexturedTriangle triangle)
    {
        SetVector3Data(ref DrawingInstance.DrawVertex3dBuffer[0], triangle.Triangle.p1.X / _width , triangle.Triangle.p1.Y / _height, triangle.Triangle.p1.Z);
        SetVector3Data(ref DrawingInstance.DrawVertex3dBuffer[1], triangle.Triangle.p2.X / _width , triangle.Triangle.p2.Y / _height, triangle.Triangle.p2.Z);
        SetVector3Data(ref DrawingInstance.DrawVertex3dBuffer[2], triangle.Triangle.p3.X / _width , triangle.Triangle.p3.Y / _height, triangle.Triangle.p3.Z);
        
        SetVector2Data(ref DrawingInstance.DrawVertexUntexturedBuffer[0], triangle.Triangle.p1.X, triangle.Triangle.p1.Y);
        SetVector2Data(ref DrawingInstance.DrawVertexUntexturedBuffer[1], triangle.Triangle.p2.X, triangle.Triangle.p2.Y);
        SetVector2Data(ref DrawingInstance.DrawVertexUntexturedBuffer[2], triangle.Triangle.p3.X, triangle.Triangle.p3.Y);

        DrawingInstance.DrawVertexTexturePointBuffer[0] = triangle.TexturePoint1;
        DrawingInstance.DrawVertexTexturePointBuffer[1] = triangle.TexturePoint2;
        DrawingInstance.DrawVertexTexturePointBuffer[2] = triangle.TexturePoint3;

        var modulate = Color.FromSrgb(Color.White * _handleBase.Modulate);

        for (var i = 0; i < 3; i++)
        {
            var tex = DrawingInstance.DrawVertexTexturePointBuffer[i];
            SetDrawVertex(ref DrawingInstance.DrawVertexBuffer[i],
                DrawingInstance.DrawVertexUntexturedBuffer[i],
                new Vector2(tex.X, tex.Y),
                new Vector2(tex.Z, 0f),
                modulate);
        }
    }

    private void SetVector3Data(ref Vector3 vector3, float x, float y, float z)
    {
        vector3.X = x;
        vector3.Y = y;
        vector3.Z = z;
    }

    private void SetVector2Data(ref Vector2 vector2, float x, float y)
    {
        vector2.X = x;
        vector2.Y = y;
    }

    private static void SetDrawVertex(ref DrawVertexUV2DColor vertex, in Vector2 position, in Vector2 uv,
        in Vector2 uv2, Color modulate)
    {
        vertex.Position = position;
        vertex.UV = uv;
        vertex.UV2 = uv2;
        vertex.Color = modulate;
    }
    
    private Vector3 _curNormal = Vector3.Zero;

    public Vector3 LightDirection = Vector3.Normalize(new Vector3(-2f, 3f, 0f));

    private void DrawPrimitiveTriangleWithClipping(TexturedTriangle triToRaster)
    {
        DrawingInstance.ListTriangles.Clear();
        
        DrawingInstance.ListTriangles.Enqueue(triToRaster);

        _curNormal = triToRaster.Normal;
        
        var nNewTriangles = 1;

        for (var p = 0; p < 4; p++)
        {
            var nTrisToAdd = 0;
            while (nNewTriangles > 0)
            {
                var test = DrawingInstance.ListTriangles.Dequeue();
                nNewTriangles--;
                
                switch (p)
                {
                    case 0:
                        ClippingInstance.ClipAgainstClip(new Vector3(0.0f, 0.0f, 0.0f), new Vector3(0.0f, 1.0f, 0.0f), test, DrawingInstance);
                        nTrisToAdd = ClippingInstance.Clipping.Length;
                        break;
                    case 1:
                        ClippingInstance.ClipAgainstClip(new Vector3(0.0f, _height - 1, 0.0f), new Vector3(0.0f, -1.0f, 0.0f), test, DrawingInstance);
                        nTrisToAdd = ClippingInstance.Clipping.Length;
                        break;
                    case 2:
                        ClippingInstance.ClipAgainstClip(new Vector3(0.0f, 0.0f, 0.0f), new Vector3(1.0f, 0.0f, 0.0f), test, DrawingInstance);
                        nTrisToAdd = ClippingInstance.Clipping.Length;
                        break;
                    case 3:
                        ClippingInstance.ClipAgainstClip(new Vector3(_width - 1, 0.0f, 0.0f), new Vector3(-1.0f, 0.0f, 0.0f), test, DrawingInstance);
                        nTrisToAdd = ClippingInstance.Clipping.Length;
                        break;
                }
                
                for (var w = 0; w < nTrisToAdd; w++)
                {
                    DrawingInstance.ListTriangles.Enqueue(ClippingInstance.Clipping[w]);
                }
            }
            nNewTriangles = DrawingInstance.ListTriangles.Count;
        }
        
        foreach (var triangle in DrawingInstance.ListTriangles)
        {
            DrawPrimitiveTriangle(triangle);
        }
    }

    private void DrawPrimitiveTriangle(TexturedTriangle triangle)
    {
        var texture = DrawingInstance.TextureBuffer[triangle.TextureId];
        FlushScreen(triangle);
        
        if(DrawLighting)
        {
            var shaderInst = DrawingInstance.ShadersPool.Take();
            shaderInst.SetParameter("normal", _curNormal);
            shaderInst.SetParameter("lightDir", LightDirection);
            shaderInst.SetParameter("p1", DrawingInstance.DrawVertex3dBuffer[0]);
            
            _handleBase.UseShader(shaderInst);
            _handleBase.DrawPrimitives(DrawPrimitiveTopology.TriangleList, texture, DrawingInstance.DrawVertexBuffer);
            _handleBase.UseShader(null);
        }else
        {
            _handleBase.DrawPrimitives(DrawPrimitiveTopology.TriangleList, texture, DrawingInstance.DrawVertexBuffer);
        }
        
        if(!DrawDebug) 
            return;
        
        _handleBase.DrawPrimitives(DrawPrimitiveTopology.LineLoop, DrawingInstance.DrawVertexUntexturedBuffer, Color.White);
    }

    public DrawingHandle3d(DrawingHandleBase handleBase, float width, float height, CameraProperties cameraProperties,
        DrawingInstance drawingInstance)
    {
        _cameraProperties = cameraProperties;
        DrawingInstance = drawingInstance;
        _handleBase = handleBase;
        _width = width;
        _height = height;
            
        var cosPitch = MathF.Cos((float)_cameraProperties.Angle.Pitch);
        var sinPitch = MathF.Sin((float)_cameraProperties.Angle.Pitch);
        var cosYaw = MathF.Cos((float)_cameraProperties.Angle.Yaw);
        var sinYaw = MathF.Sin((float)_cameraProperties.Angle.Yaw);
        
        var zaxis = new Vector3(
            cosPitch * sinYaw,
            -sinPitch,
            cosPitch * cosYaw
        );
        
        var xaxis = new Vector3(
            cosYaw,
            0,
            -sinYaw
        );
        var yaxis = Vector3.Cross(zaxis, xaxis);
        
        ViewMatrix = new Matrix4x4(
            xaxis.X, yaxis.X, zaxis.X, 0,
            xaxis.Y, yaxis.Y, zaxis.Y, 0,
            xaxis.Z, yaxis.Z, zaxis.Z, 0,
            -Vector3.Dot(xaxis, _cameraProperties.Position),
            -Vector3.Dot(yaxis, _cameraProperties.Position),
            -Vector3.Dot(zaxis, _cameraProperties.Position),
            1
        );
        
        ProjectionMatrix = Matrix4x4.CreatePerspectiveFieldOfView(
            MathF.PI / _cameraProperties.FoV,
            _width / _height,
            0.1f, 
            100.0f
        );
        
        ViewProjectionMatrix = ViewMatrix * ProjectionMatrix;
        Matrix4x4.Invert(ViewProjectionMatrix, out InverseViewProjectionMatrix);

        DrawingInstance.ShaderInstance.SetParameter("cameraPos", _cameraProperties.Position);
    }
    
    private void CheckDisposed()
    {
        if (Disposed)
        {
            throw new Exception("DISPOSED");
        }
    }

    public void Dispose()
    {
        Disposed = true;
    }
}

public struct CameraProperties(Vector3 position, EulerAngles angle, float foV)
{
    public Vector3 Position = position;
    public EulerAngles Angle = angle;
    public float FoV = foV;
}

public struct Ray3D
{
    public Vector3 Origin;
    public Vector3 Direction;
}