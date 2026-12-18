using Content.Shared.Physics.Components;
using Content.Shared.Physics.Data;
using Robust.Shared.Utility;

namespace Content.Shared.Physics.Systems;

public sealed partial class RigidBodySystem
{
    private readonly Dictionary<(Type, Type), ICollider> _colliderRegistry = new();

    private readonly List<ContactManifold> _contacts = new();

    private void InitializeColliders()
    {
        var colliderTypes = _reflectionManager
            .FindTypesWithAttribute<ColliderRegisterAttribute>();

        foreach (var type in colliderTypes)
        {
            if (!type.TryGetCustomAttribute<ColliderRegisterAttribute>(out var attr))
                continue;

            try
            {
                var instance = (ICollider)_sandboxHelper.CreateInstance(type);
                RegisterCollider(attr.A, attr.B, instance);
                if (attr.A != attr.B)
                    RegisterCollider(attr.B, attr.A, new RevCollider(instance));
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to initialize collider {type.Name}: {ex.Message}");
            }
        }
    }

    private void RegisterCollider(Type a, Type b, ICollider collider)
    {
        var key = (a, b);
        if (_colliderRegistry.ContainsKey(key))
        {
            Log.Warning($"Duplicate collider registration for ({a.Name}, {b.Name})");
            return;
        }

        _colliderRegistry[key] = collider;
        Log.Debug($"Registered collider for ({a.Name}, {b.Name})");
    }

    private bool HasConstraintPair(EntityUid a, EntityUid b)
    {
        if (TryComp<ConstraintComponent>(a, out var ca) && ca.Constraints.ContainsKey(b))
            return true;
        if (TryComp<ConstraintComponent>(b, out var cb) && cb.Constraints.ContainsKey(a))
            return true;
        return false;
    }

    private void ResolveCollisions(bool raiseEvents = true)
    {
        UpdateBroadphase();
        _contacts.Clear();

        // Sweep-and-prune broadphase over cached body bounds.
        for (var i = 0; i < _bodyCount; i++)
        {
            var sweepA = _sweepEntries[i];
            ref var a = ref _bodyCache[sweepA.BodyIndex];

            for (var j = i + 1; j < _bodyCount; j++)
            {
                var sweepB = _sweepEntries[j];

                if (sweepB.MinX > a.AabbMax.X)
                    break;

                ref var b = ref _bodyCache[sweepB.BodyIndex];

                if ((!a.Dynamic && !b.Dynamic) || (!a.Predicted && !b.Predicted))
                    continue;

                if (a.Parent != b.Parent)
                    continue; // TODO: Rewrite physics for map separation!

                // Don't collide bodies that are explicitly constrained to each other (e.g. car body/wheels).
                if (HasConstraintPair(a.Uid, b.Uid))
                    continue;

                // Collision layer/mask filter.
                if ((a.CollisionMask & b.CollisionLayer) == 0 || (b.CollisionMask & a.CollisionLayer) == 0)
                    continue;
                
                if (!AabbOverlaps(in a, in b))
                    continue;

                var contact = SolveCollision(in a, in b);

                if (contact is not { } manifold)
                    continue;

                if (raiseEvents)
                {
                    CollideObjectEvent? evA = null;
                    CollideObjectEvent? evB = null;

                    if (a.Predicted)
                    {
                        evA = new CollideObjectEvent(manifold.BodyB);
                        RaiseLocalEvent(a.Uid, evA);
                    }

                    if (b.Predicted)
                    {
                        evB = new CollideObjectEvent(manifold.BodyA);
                        RaiseLocalEvent(b.Uid, evB);
                    }

                    if (evA?.Cancelled == true || evB?.Cancelled == true)
                        continue;
                }

                ResolveContact(ref a, ref b, ref manifold.Points);

                _contacts.Add(manifold);
            }
        }
    }

    private ContactManifold? SolveCollision(in BodyCacheEntry a, in BodyCacheEntry b)
    {
        var bodyA = a.Body;
        var bodyB = b.Body;
        var shapeTypeA = a.ShapeType;
        var shapeTypeB = b.ShapeType;

        if (!_colliderRegistry.TryGetValue((shapeTypeA, shapeTypeB), out var collider))
            throw new Exception($"Collision could not be found: {shapeTypeA}, {shapeTypeB}");

        var contact = collider.ProcessCollision(
            new TransformedPhysicShape(bodyA.Shape, a.WorldPosition, a.WorldRotation, a.WorldScale),
            new TransformedPhysicShape(bodyB.Shape, b.WorldPosition, b.WorldRotation, b.WorldScale));

        if (!contact.HasContact)
            return null;

        return new ContactManifold(contact,
            new Entity<RigidBodyComponent>(a.Uid, bodyA),
            new Entity<RigidBodyComponent>(b.Uid, bodyB),
            a.Predicted,
            b.Predicted);
    }

    private void ResolveContact(
        ref BodyCacheEntry a,
        ref BodyCacheEntry b,
        ref ManifoldPoints contact)
    {
        ContactSolver.Resolve(ref a, ref b, ref contact);
    }
}
