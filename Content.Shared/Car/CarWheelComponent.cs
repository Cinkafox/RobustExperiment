using Robust.Shared.GameStates;

namespace Content.Shared.Car;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CarWheelComponent : Component
{
    [DataField, AutoNetworkedField] public Vector3 Direction;
    [DataField, AutoNetworkedField] public float Speed;
    [DataField, AutoNetworkedField] public bool HasBreaking;
    [ViewVariables, AutoNetworkedField] public bool IsBreaking;
    [ViewVariables(VVAccess.ReadOnly)] public Vector3 Velocity => Direction * Speed;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CarWheelSteeringComponent : Component
{
    [DataField, AutoNetworkedField] public Angle SteeringAngle = Angle.FromDegrees(30);

    /// <summary>
    /// Current steering input in [-1; 1]. This is predicted/networked state instead of
    /// mutating the hinge axes incrementally, which would desync during prediction replay.
    /// </summary>
    [ViewVariables, AutoNetworkedField] public float SteerDirection;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CarComponent : Component
{
    [ViewVariables, AutoNetworkedField] public readonly List<EntityUid> Steering = [];
    [ViewVariables, AutoNetworkedField] public readonly List<EntityUid> Wheels = [];
}

[RegisterComponent, NetworkedComponent]
public sealed partial class CarRemoteControllerComponent : Component
{
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PlayerActiveCarRemoteControlComponent : Component
{
    [ViewVariables, AutoNetworkedField] public EntityUid Car;
    [ViewVariables, AutoNetworkedField] public Vector3 LocalPosition;
}