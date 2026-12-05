using Robust.Shared.GameStates;

namespace Content.Shared.Physics.Components;

/// <summary>
/// Gives a body directional friction: the usual <see cref="RigidBodyComponent.Friction"/> is used
/// along the rolling direction, while <see cref="Friction"/> is used along <see cref="LocalAxis"/>.
/// <para>
/// This is used by wheels to keep their grip when sliding sideways without making the wheel
/// harder to roll/accelerate in its rolling direction.
/// </para>
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LateralFrictionComponent : Component
{
    /// <summary>
    /// Coulomb friction coefficient applied along <see cref="LocalAxis"/>.
    /// </summary>
    [DataField, AutoNetworkedField] public float Friction = 4f;

    /// <summary>
    /// Local direction of the wheel axle (the direction the wheel must not slide along).
    /// </summary>
    [DataField, AutoNetworkedField] public Vector3 LocalAxis = Vector3.UnitY;
}
