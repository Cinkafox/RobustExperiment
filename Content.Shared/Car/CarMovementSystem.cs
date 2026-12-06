using System.Numerics;
using Content.Shared.Camera;
using Content.Shared.EntityConstraint;
using Content.Shared.Input;
using Content.Shared.Interactions;
using Content.Shared.Movement;
using Content.Shared.Physics.Components;
using Content.Shared.Physics.Constraints;
using Content.Shared.Physics.Systems;
using Content.Shared.Transform.Components;
using Content.Shared.Transform.Systems;
using Content.Shared.Utils;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Shared.Car;

public sealed partial class CarMovementSystem : EntitySystem
{
    [Dependency] private RigidBodySystem _rigidBodySystem = default!;
    [Dependency] private CameraSystem _cameraSystem = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private Transform3dSystem _transform3DSystem = default!;

    public override void Initialize()
    {
        CommandBinds.Builder
            .Bind(ContentKeyFunctions.CarMoveForwardAction, new SpeedupWheelCarHandler(1, this))
            .Bind(ContentKeyFunctions.CarMoveBackwardAction, new SpeedupWheelCarHandler(-1 , this))
            .Bind(ContentKeyFunctions.CarMoveLeftAction, new RotateWheelCarHandler(-1f, this))
            .Bind(ContentKeyFunctions.CarMoveRightAction, new RotateWheelCarHandler(1f, this))
            .Bind(ContentKeyFunctions.CarExit, InputCmdHandler.FromDelegate(enabled: OnCarExit, handle:false))
            .Bind(ContentKeyFunctions.CarBreak, new BreakWheelCarHandler(this))
            .Register<CarMovementSystem>();
    }

    private void OnCarExit(ICommonSession? session)
    {
        if(!TryComp<PlayerActiveCarRemoteControlComponent>(session?.AttachedEntity, out var activeCarRemoteControl))
            return;

        var sessionAttachedEntity = session.AttachedEntity.Value;
        
        if (TryComp<CarComponent>(activeCarRemoteControl.Car, out var carComp))
        {
            foreach (var wheel in carComp.Wheels)
            {
                SetWheelBrake(wheel, false);
            }
        }

        _cameraSystem.RemoveFollowEntity(sessionAttachedEntity, activeCarRemoteControl.Car);
        RemComp<PlayerActiveCarRemoteControlComponent>(sessionAttachedEntity);

        var transformComp = Comp<Transform3dComponent>(sessionAttachedEntity);
        transformComp.LocalPosition = activeCarRemoteControl.LocalPosition;
        _transform3DSystem.SetParent(sessionAttachedEntity, 
            Comp<Transform3dComponent>(activeCarRemoteControl.Car).ParentUid);
        var physComp = Comp<RigidBodyComponent>(sessionAttachedEntity);
        physComp.PhysType = PhysType.Dynamic;
        Dirty(sessionAttachedEntity, physComp);
        Dirty(sessionAttachedEntity, transformComp);
    }

    [SubscribeLocalEvent]
    private void OnWheelSteeringInit(EntityUid uid, CarWheelSteeringComponent component, ComponentInit args)
    {
        if(!TryComp<EntityConstraintChildComponent>(uid, out var constraint)) return;
        if (!_timing.IsFirstTimePredicted)
            return;
        var carComp = EnsureComp<CarComponent>(constraint.ParentUid);
        carComp.Steering.Add(uid);
        Dirty(constraint.ParentUid, carComp);
    }

    [SubscribeLocalEvent]
    private void OnWheelInit(EntityUid uid, CarWheelComponent component, ComponentInit args)
    {
        if(!TryComp<EntityConstraintChildComponent>(uid, out var constraint)) return;
        if (!_timing.IsFirstTimePredicted)
            return;
        var carComp = EnsureComp<CarComponent>(constraint.ParentUid);
        carComp.Wheels.Add(uid);
        Dirty(constraint.ParentUid, carComp);
    }

    [SubscribeLocalEvent]
    private void OnControllerUse(EntityUid uid, CarRemoteControllerComponent component, InteractableUseEvent args)
    {
        var carUid = EntityUid.Invalid;

        if (TryComp<EntityConstraintChildComponent>(uid, out var constraint))
            carUid = constraint.ParentUid;

        if (TryComp<CarComponent>(uid, out _))
            carUid = uid;
        
        if(carUid == EntityUid.Invalid)
            return;

        if(!_timing.IsFirstTimePredicted)
            return;

        var activeCarComp = EnsureComp<PlayerActiveCarRemoteControlComponent>(args.InteractedBy);
        activeCarComp.Car = carUid;
        _cameraSystem.AddFollowEntity(args.InteractedBy, carUid, new Vector3(6,3,2), 
            new EulerAngles(Angle.FromDegrees(15),Angle.FromDegrees(-100),0), true);
        
        _transform3DSystem.SetParent(args.InteractedBy, carUid);
            
        var interactedTransform = Comp<Transform3dComponent>(args.InteractedBy);
        activeCarComp.LocalPosition =  interactedTransform.LocalPosition;
        interactedTransform.LocalPosition = Vector3.Zero;
        
        var physComp = Comp<RigidBodyComponent>(args.InteractedBy);
        physComp.PhysType = PhysType.Static;
        
        Dirty(args.InteractedBy, activeCarComp);
        Dirty(args.InteractedBy, physComp);
        Dirty(args.InteractedBy, interactedTransform);
    }
    
    [SubscribeLocalEvent]
    private void OnEntityMoving(EntityUid uid, PlayerActiveCarRemoteControlComponent component, EntityMovingEvent args)
    {
        args.Handled = true;
    }
    
    public void DoBreakWheel(EntityUid wheelUid, bool doBreak)
    {
        SetWheelBrake(wheelUid, doBreak);
    }

    private void SetWheelBrake(EntityUid wheelUid, bool doBreak)
    {
        if(!TryComp<CarWheelComponent>(wheelUid, out var wheelComponent)) 
            return;
        
        wheelComponent.IsBreaking = doBreak;
        Dirty(wheelUid, wheelComponent);
    }

    public void RotateWheel(EntityUid wheelUid, EntityUid carUid, float dir)
    {
        if(!TryComp<CarWheelSteeringComponent>(wheelUid, out var steering)) 
            return;
        if(!TryComp<ConstraintComponent>(carUid, out var constraintComp))
            return;
        if(!constraintComp.Constraints.TryGetValue(wheelUid, out var rawConstraint) ||
           rawConstraint is not HingeConstraint constraint)
            return;

        steering.SteerDirection = Math.Clamp(steering.SteerDirection + dir, -1f, 1f);
        Dirty(wheelUid, steering);

        var rotationMatrix = Matrix4x4.CreateRotationY((float)(steering.SteeringAngle * steering.SteerDirection));
        constraintComp.Constraints[wheelUid] = new HingeConstraint
        {
            LocalAnchorA = constraint.LocalAnchorA,
            LocalAnchorB = constraint.LocalAnchorB,
            Axis = Vector3.Transform(constraint.BaseAxis, rotationMatrix),
            AxisB = Vector3.Transform(constraint.BaseAxisB, rotationMatrix),
            BaseAxis = constraint.BaseAxis,
            BaseAxisB = constraint.BaseAxisB,
            BaseInitialized = true,
        };

        Dirty(carUid, constraintComp);
    }

    public void SpeedupWheel(EntityUid wheelUid, EntityUid carUid, float dir)
    {
        if(!TryComp<CarWheelComponent>(wheelUid, out var wheel))
            return;

        wheel.Speed += dir;
        Dirty(wheelUid, wheel);
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<CarWheelComponent, RigidBodyComponent>();
        while (query.MoveNext(out var uid, out var carWheelComp, out var rigidBodyComponent))
        {
            var ent = new Entity<RigidBodyComponent>(uid, rigidBodyComponent);
            if(carWheelComp.IsBreaking)
            {
                // Only wheels marked as braking lock up. The rest simply coast: no engine
                // torque is applied while the brake is held.
                if(carWheelComp.HasBreaking)
                {
                    _rigidBodySystem.ApplyRelativeTorque(ent,
                        -_rigidBodySystem.GetRelativeTorque(ent));
                }
            }
            else
                _rigidBodySystem.ApplyRelativeTorque(ent, carWheelComp.Velocity);
            
        }
    }
}


public sealed class SpeedupWheelCarHandler(float direction, CarMovementSystem carSystem) : InputCmdHandler
{
    public override bool HandleCmdMessage(IEntityManager entManager, ICommonSession? session, IFullInputCmdMessage message)
    {
        if(!entManager.TryGetComponent<PlayerActiveCarRemoteControlComponent>(session?.AttachedEntity, out var playerActiveCarRemoteControl) ||
           !entManager.TryGetComponent<CarComponent>(playerActiveCarRemoteControl.Car, out var carComp)) 
            return false;
        
        var rotSpeed = direction * (message.State is BoundKeyState.Up ?  1 : -1);
        foreach (var rotatingWheels in carComp.Wheels)
        {
            carSystem.SpeedupWheel(rotatingWheels, playerActiveCarRemoteControl.Car, rotSpeed * 15);
        }

        return false;
    }
}

public sealed class RotateWheelCarHandler(float direction, CarMovementSystem carSystem) : InputCmdHandler
{
    public override bool HandleCmdMessage(IEntityManager entManager, ICommonSession? session, IFullInputCmdMessage message)
    {
        if(!entManager.TryGetComponent<PlayerActiveCarRemoteControlComponent>(session?.AttachedEntity, out var playerActiveCarRemoteControl) ||
           !entManager.TryGetComponent<CarComponent>(playerActiveCarRemoteControl.Car, out var carComp)) 
            return false;
        
        var rotSpeed = direction * (message.State is BoundKeyState.Up ?  1 : -1);
        foreach (var rotatingWheels in carComp.Wheels)
        {
            carSystem.RotateWheel(rotatingWheels, playerActiveCarRemoteControl.Car, rotSpeed);
        }

        return false;
    }
}


public sealed class BreakWheelCarHandler(CarMovementSystem carSystem) : InputCmdHandler
{
    public override bool HandleCmdMessage(IEntityManager entManager, ICommonSession? session, IFullInputCmdMessage message)
    {
        if(!entManager.TryGetComponent<PlayerActiveCarRemoteControlComponent>(session?.AttachedEntity, out var playerActiveCarRemoteControl) ||
           !entManager.TryGetComponent<CarComponent>(playerActiveCarRemoteControl.Car, out var carComp)) 
            return false;
        
        foreach (var wheels in carComp.Wheels)
        {
            carSystem.DoBreakWheel(wheels, message.State is BoundKeyState.Down);
        }

        return false;
    }
}
