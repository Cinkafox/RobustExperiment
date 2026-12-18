using Content.Shared.Physics.Data;

namespace Content.Shared.Physics.Systems;

internal sealed class RevCollider : ICollider
{
    private readonly ICollider _inner;

    public RevCollider(ICollider inner) => _inner = inner;

    public ManifoldPoints ProcessCollision(TransformedPhysicShape a, TransformedPhysicShape b)
    {
        var result = _inner.ProcessCollision(b, a);
        result.SwapPoints();
        return result;
    }
}
