using Robust.Shared.GameStates;

namespace Content.Shared.Physics.Components;

public sealed partial class RigidBodyComponent
{
    [DataField, AutoNetworkedField] public bool EnableAngularVelocity = true;
    
    [DataField, AutoNetworkedField] public Vector3 AngularVelocity = Vector3.Zero;

    /// <summary>
    /// Angular momentum in world space. Applying its negative as a torque cancels the
    /// body's angular velocity.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public Vector3 AngularForce =>
        PhysType == PhysType.Dynamic
            ? AngularVelocity * Inertia
            : Vector3.Zero;
    
    [DataField] public float InertiaScale = 0.7f;

    [ViewVariables(VVAccess.ReadOnly)]
    public float Inertia
    {
        get
        {
            if (PhysType != PhysType.Dynamic)
                return float.PositiveInfinity;

            return Shape switch
            {
                Shapes.SphereShape sphere =>
                    0.4f * Mass * sphere.Radius * sphere.Radius,

                Shapes.BoxShape box =>
                    (1f / 12f) * Mass *
                    (box.Size.X * box.Size.X +
                     box.Size.Y * box.Size.Y +
                     box.Size.Z * box.Size.Z),

                Shapes.CylinderShape cylinder =>
                    (1f / 12f) * Mass *
                    (3f * cylinder.Radius * cylinder.Radius +
                     cylinder.Height * cylinder.Height),

                _ => Mass
            } * InertiaScale;
        }
    }

    [ViewVariables(VVAccess.ReadOnly)]
    public float InvInertia =>
        PhysType == PhysType.Dynamic && Inertia > 0f
            ? 1f / Inertia
            : 0f;
}