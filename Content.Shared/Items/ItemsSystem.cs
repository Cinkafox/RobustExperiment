using Content.Shared.Bone;
using Content.Shared.Input;
using Content.Shared.Physics.Components;
using Content.Shared.Physics.Constraints;
using Content.Shared.Physics.Data;
using Content.Shared.Physics.Systems;
using Content.Shared.Transform;
using Content.Shared.Transform.Systems;
using Content.Shared.Utils;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Transform3dComponent = Content.Shared.Transform.Components.Transform3dComponent;

namespace Content.Shared.Items;

public sealed partial class ItemsSystem : EntitySystem
{
    [Dependency] private BoneSystem _boneSystem = default!;
    [Dependency] private Transform3dSystem _transform3dSystem = default!;
    [Dependency] private RigidBodySystem _rigidBodySystem = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private ConstraintSystem _constraintSystem = default!;
    
    public override void Initialize()
    {
        SubscribeLocalEvent<CollectibleComponent, CollideObjectEvent>(OnCollide);
        
        CommandBinds.Builder
            .Bind(ContentKeyFunctions.PlayerDropItemAction, new ItemDropKeyHandler(this))
            .Bind(EngineKeyFunctions.Use, new UseItemHandler(this))
            .Register<ItemsSystem>();
    }

    private void OnCollide(Entity<CollectibleComponent> ent, ref CollideObjectEvent args)
    {
        if(ent.Comp.IsTaken || 
           ent.Comp.CollideDelay > _gameTiming.CurTime ||
           !TryComp<ItemCollectorComponent>(args.CollidedEntity, out var collided) || 
           !collided.IsEmpty)
            return;
        
        args.Cancel();
        
        Take(ent.Owner, args.CollidedEntity.Owner);
    }

    public void Take(Entity<CollectibleComponent?> ent, Entity<ItemCollectorComponent?> collector)
    {
        if(!Resolve(ent, ref ent.Comp) || 
           !Resolve(collector, ref collector.Comp) ||
           !_boneSystem.TryGetBone(collector.Owner, collector.Comp.BoneName, out var bone))
            return;
        
        if(!collector.Comp.IsEmpty) 
            Drop(collector);
        
        ent.Comp.TakenBy = collector.Owner;

        if (ent.Comp.TakeAsItem)
        {
            _transform3dSystem.SetParent(ent, bone);
            var transform = Comp<Transform3dComponent>(ent);
            transform.LocalPosition = ent.Comp.Position;
            transform.LocalAngle = ent.Comp.Rotation;
            transform.LocalScale = ent.Comp.Scale;

            if (TryComp<RigidBodyComponent>(ent, out var rigidBody))
            {
                ent.Comp.TakenProperties = rigidBody.Properties;
                RemComp<RigidBodyComponent>(ent);
            }
        }
        else
        {
            var takeToUid = collector.Owner;
            if (_boneSystem.TryGetBone(collector.Owner, collector.Comp.BoneName, out var boneUid))
                takeToUid = boneUid;
            
            _constraintSystem.AddConstraint(ent, takeToUid, new PointToPointConstraint()
            {
                LocalAnchorA = new Vector3(0,0.15f,0),
                LocalAnchorB = new Vector3(0,-0.15f,0),
            });
        }

        collector.Comp.CurrentItem = ent;
        
        Dirty(ent, ent.Comp);
        Dirty(collector, collector.Comp);
        
        RaiseLocalEvent(ent, new ItemPickupEvent(collector));
    }

    public void Drop(Entity<ItemCollectorComponent?> collector)
    {
        if(!Resolve(collector, ref collector.Comp) || 
           collector.Comp.CurrentItem is null)
            return;

        var itemToDrop = collector.Comp.CurrentItem.Value;

        var collectorTransform = Comp<Transform3dComponent>(collector);
        var collectorBody = Comp<RigidBodyComponent>(collector);
        var transform = Comp<Transform3dComponent>(itemToDrop);
        var itemComp = Comp<CollectibleComponent>(itemToDrop);

        if (itemComp.TakeAsItem)
        {
            _transform3dSystem.SetParent(itemToDrop, collectorTransform.ParentUid);

            var translate = Matrix4Helpers.TransformVector(new Vector3(0, 1, 2), collectorTransform.LocalRotation);
        
            transform.LocalPosition = collectorTransform.LocalPosition + translate;
            transform.LocalRotation = collectorTransform.LocalRotation;

            if (itemComp.TakenProperties is not null)
            {
                var rigidBody = AddComp<RigidBodyComponent>(itemToDrop);
                rigidBody.Properties = itemComp.TakenProperties.Value;
                _rigidBodySystem.ApplyForce(new Entity<RigidBodyComponent>(itemToDrop, rigidBody), translate * rigidBody.Mass + collectorBody.LinearVelocity * rigidBody.Mass);
            }
        }
        else
        {
            var takeToUid = collector.Owner;
            if (_boneSystem.TryGetBone(collector.Owner, collector.Comp.BoneName, out var boneUid))
                takeToUid = boneUid;
            
            _constraintSystem.RemoveConstraint(itemToDrop, takeToUid);
        }
        
        collector.Comp.CurrentItem = null;
        Dirty(collector, collector.Comp);
        itemComp.TakenBy = null;
        itemComp.CollideDelay = _gameTiming.CurTime + TimeSpan.FromSeconds(0.5);
        Dirty(itemToDrop, itemComp);
        RaiseLocalEvent(itemToDrop, new ItemDropEvent(collector));
    }

    public override void Update(float frameTime)
    {
        var itemQuery = EntityQueryEnumerator<CollectibleComponent>();
        while (itemQuery.MoveNext(out var itemUid, out var item))
        {
            if (item.TakenBy is not { } collectorUid ||
                !TryComp<ItemCollectorComponent>(collectorUid, out var collector) ||
                collector.CurrentItem != itemUid)
            {
                item.TakenBy = null;
            }
        }

        var collectorQuery = EntityQueryEnumerator<ItemCollectorComponent>();
        while (collectorQuery.MoveNext(out var collectorUid, out var collector))
        {
            if (collector.CurrentItem is not { } itemUid ||
                !TryComp<CollectibleComponent>(itemUid, out var item) ||
                !TryComp<Transform3dComponent>(itemUid, out var itemTransform))
                continue;

            item.TakenBy = collectorUid;

            if (!item.TakeAsItem ||
                !_boneSystem.TryGetBone(collectorUid, collector.BoneName, out var bone) ||
                itemTransform.ParentUid == bone)
                continue;

            _transform3dSystem.SetParent(itemUid, itemTransform, bone);
            itemTransform.LocalPosition = item.Position;
            itemTransform.LocalAngle = item.Rotation;
            itemTransform.LocalScale = item.Scale;
        }
    }

    public void UseCurrentItem(Entity<ItemCollectorComponent?> collector)
    {
        if(!Resolve(collector, ref collector.Comp) || 
           collector.Comp.CurrentItem is null)
            return;

        var ev = new ItemUseEvent(collector);
        RaiseLocalEvent(collector.Comp.CurrentItem.Value, ev);
    }
}

[Serializable]
public sealed class ItemUseEvent(EntityUid usedBy) : EntityEventArgs
{
    public EntityUid UsedBy = usedBy;
}

[Serializable]
public sealed class ItemPickupEvent(EntityUid pickedBy) : EntityEventArgs
{
    public EntityUid PickedBy = pickedBy;
}

[Serializable]
public sealed class ItemDropEvent(EntityUid droppedBy) : EntityEventArgs
{
    public EntityUid DroppedBy = droppedBy;
}

public sealed class ItemDropKeyHandler(ItemsSystem itemsSystem) : InputCmdHandler
{
    public override bool HandleCmdMessage(IEntityManager entManager, ICommonSession? session, IFullInputCmdMessage message)
    {
        if (message.State is BoundKeyState.Down && session is { AttachedEntity: not null }) 
            itemsSystem.Drop(session.AttachedEntity.Value);
        return false;
    }
}

public sealed class UseItemHandler(ItemsSystem itemsSystem) : InputCmdHandler
{
    public override bool HandleCmdMessage(IEntityManager entManager, ICommonSession? session, IFullInputCmdMessage message)
    {
        if (message.State is BoundKeyState.Down && session is { AttachedEntity: not null }) 
            itemsSystem.UseCurrentItem(session.AttachedEntity.Value);
        return false;
    }
}