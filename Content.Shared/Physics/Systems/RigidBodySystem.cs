using Content.Shared.Physics.Components;
using Content.Shared.Transform;
using Robust.Shared.Reflection;
using Robust.Shared.Sandboxing;
using Transform3dComponent = Content.Shared.Transform.Components.Transform3dComponent;

namespace Content.Shared.Physics.Systems;

public sealed partial class RigidBodySystem : EntitySystem
{
    [Dependency] private ISandboxHelper _sandboxHelper = default!;
    [Dependency] private IReflectionManager _reflectionManager = default!;

    public override void Initialize()
    {
        InitializePrediction();
        InitializeColliders();
        //SimulateStep(5000f, 100);
    }

    public void ApplyForce(Entity<RigidBodyComponent> ent, Vector3 force)
    {
        if (ent.Comp.PhysType == PhysType.Static || !ShouldPredict(ent.Owner)) return;
        ent.Comp.LinearVelocity += force / ent.Comp.Mass;
    }

    public void ApplyRelativeTorque(Entity<RigidBodyComponent> ent, Vector3 localTorque)
    {
        if (!ShouldPredict(ent.Owner))
            return;

        var rotation = Comp<Transform3dComponent>(ent).LocalRotation;
        var worldTorque = Vector3.Transform(localTorque, rotation);

        ApplyTorque(ent, worldTorque);
    }
    
    /// <summary>
    /// Returns the body's current angular momentum in local space. Applying the negative of
    /// this value with <see cref="ApplyRelativeTorque"/> cancels the body's angular velocity.
    /// </summary>
    public Vector3 GetRelativeTorque(Entity<RigidBodyComponent> ent)
    {
        var rotation = Comp<Transform3dComponent>(ent).LocalRotation;
        var inverseRotation = Quaternion.Inverse(rotation);
        var currentWorldTorque = ent.Comp.AngularForce;

        return Vector3.Transform(currentWorldTorque, inverseRotation);
    }

    public void ApplyTorque(Entity<RigidBodyComponent> ent, Vector3 torque)
    {
        if (ent.Comp.PhysType == PhysType.Static || !ShouldPredict(ent.Owner))
            return;

        if (!ent.Comp.EnableAngularVelocity)
            return;

        if (torque.LengthSquared() <= 0.01f)
            return;

        ent.Comp.AngularVelocity += torque * ent.Comp.InvInertia;
    }

    public void ApplyForceAtPoint(
        Entity<RigidBodyComponent> ent,
        Vector3 force,
        Vector3 worldPoint,
        Vector3 centerOfMass)
    {
        if (ent.Comp.PhysType == PhysType.Static || !ShouldPredict(ent.Owner))
            return;

        ApplyForce(ent, force);

        var r = worldPoint - centerOfMass;
        var torque = Vector3.Cross(r, force);

        ApplyTorque(ent, torque);
    }

    public override void Update(float frameTime)
    {
        if (_netManager.IsClient)
            RebuildPredictionSet();

        RebuildBodyCache();
        PrepareNetSnapshots();
        SimulateStep(frameTime, 16);
    }
}