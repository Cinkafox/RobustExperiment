using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Physics.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
public sealed partial class RigidBodyComponent : Component
{
    [DataField, AutoNetworkedField] public Vector3 LinearVelocity = Vector3.Zero;
    [DataField, AutoNetworkedField] public PhysType PhysType = PhysType.Dynamic;

    [DataField, AutoNetworkedField] public Shapes.IPhysicShape Shape = new Shapes.SphereShape();
    [DataField, AutoNetworkedField] public float Density = 1f;
    [DataField, AutoNetworkedField] public float Friction = 0.8f;
    [DataField, AutoNetworkedField] public float Restitution = 0.3f;
    [DataField, AutoNetworkedField] public float RollingResistance = 0.015f;
    [DataField, AutoNetworkedField] public int CollisionLayer = 1;
    [DataField, AutoNetworkedField] public int CollisionMask = -1;
    
    [ViewVariables(VVAccess.ReadOnly)] public float Mass => Shape.Area * Density;
    [ViewVariables(VVAccess.ReadOnly)] public float InvMass => (PhysType == PhysType.Dynamic) ? 1f / Mass : 0f;
    [ViewVariables(VVAccess.ReadOnly)] public Vector3 LinearForce => LinearVelocity * Mass;
    
    [ViewVariables(VVAccess.ReadOnly)] public bool IsGrounding { get; private set; }
    [ViewVariables(VVAccess.ReadOnly)] public bool IsGrounded { get; set; }
    [ViewVariables(VVAccess.ReadOnly)] public int GroundContactCount { get; private set; }
    [ViewVariables(VVAccess.ReadOnly)] public float GroundNormalY { get; private set; }

    [ViewVariables]
    public PhysicsProperty Properties
    {
        get => new()
        {
            Friction = Friction,
            Restitution = Restitution,
            Density = Density,
            RollingResistance = RollingResistance,
            Shape = Shape,
            CollisionLayer = CollisionLayer,
            CollisionMask = CollisionMask
        };
        set
        {
            Friction = value.Friction;
            Restitution = value.Restitution;
            Density = value.Density;
            RollingResistance = value.RollingResistance;
            Shape = value.Shape;
            CollisionLayer = value.CollisionLayer;
            CollisionMask = value.CollisionMask;
            InvalidateInertia();
        }
    }
    
    public void ResetGroundState()
    {
        IsGrounding = false;
        GroundContactCount = 0;
        GroundNormalY = 0f;
    }
    
    public void AddGroundContact(float normalY)
    {
        GroundContactCount++;
        GroundNormalY = MathF.Max(GroundNormalY, normalY);
        IsGrounding = true;
    }
}

[Serializable, NetSerializable]
public enum PhysType
{
    Dynamic, Static
}

[DataDefinition]
[Serializable, NetSerializable]
public partial struct PhysicsProperty
{
    [DataField] public Shapes.IPhysicShape Shape = new Shapes.SphereShape();
    [DataField] public float Density = 1f;
    [DataField] public float Friction = 0.8f;
    [DataField] public float Restitution = 0.3f;
    [DataField] public float RollingResistance = 0.015f;
    [DataField] public int CollisionLayer = 1;
    [DataField] public int CollisionMask = -1;
}

[Prototype]
public sealed partial class SurfacePrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;

    [DataField] public FrictionData DefaultFriction;
    [DataField] public Dictionary<ProtoId<SurfacePrototype>, FrictionData> MaterialPairs = [];
}

[DataDefinition]
[Serializable, NetSerializable]
public partial record struct FrictionData
{
    [DataField("static")] public float StaticFriction = 0.8f;
    [DataField("dynamic")] public float DynamicFriction = 0.6f;

    public FrictionData(float staticFriction, float dynamicFriction)
    {
        StaticFriction = staticFriction;
        DynamicFriction = dynamicFriction;
    }
}