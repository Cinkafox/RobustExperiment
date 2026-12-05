using System.Linq;
using Content.Shared.Bone;
using Content.Shared.Input;
using Content.Shared.Physics.Components;
using Content.Shared.Physics.Data;
using Content.Shared.Physics.Shapes;
using Content.Shared.Transform.Components;
using Content.Shared.Transform.Systems;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Shared.Interactions;

public sealed partial class InteractableSystem : EntitySystem
{
    [Dependency] private Transform3dSystem _transform3DSystem = default!;
    [Dependency] private BoneSystem _boneSystem = default!;
    [Dependency] private IGameTiming _timing = default!;
    
    public override void Initialize()
    {
        base.Initialize();

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.PlayerUseInteractable, InputCmdHandler.FromDelegate(enabled: OnUse, handle:false))
            .Register<InteractableSystem>();
    }

    private void OnUse(ICommonSession? session)
    {
        if(session == null || 
           !TryComp<InteractionMasterComponent>(session.AttachedEntity, out var interactionMaster) || interactionMaster.ContactedUid.Count == 0) 
            return;
        
        var first = interactionMaster.ContactedUid[0];
        var user = session.AttachedEntity.Value;
        
        var ev = new InteractableUseEvent(user, first);
        RaiseLocalEvent(user, ev);
        RaiseLocalEvent(first, ev);
    }

    [SubscribeLocalEvent]
    private void OnInteractableSpawn(EntityUid uid, InteractableComponent a, ComponentInit args)
    {
        if(!_timing.IsFirstTimePredicted)
            return;
        
        var sub = Spawn();
        var subPhys = AddComp<RigidBodyComponent>(sub);
        subPhys.PhysType = PhysType.Static;
        subPhys.Shape = new SphereShape()
        {
            Radius = a.InteractionRadius
        };
        var subComponent = AddComp<InteractableSubComponent>(sub);
        subComponent.InteractableBody = uid;
        
        EnsureComp<PredictionRootComponent>(sub);

        a.InteractableBody = sub;
        Dirty(uid, a);
        Dirty(sub, subComponent);
        Dirty(sub, subPhys);
    }
    
    [SubscribeLocalEvent]
    private void OnInteractableMasterSpawn(EntityUid uid, InteractionMasterComponent a, ComponentInit args)
    {
        if(!_timing.IsFirstTimePredicted)
            return;
        
        var sub = Spawn();
        var subPhys = AddComp<RigidBodyComponent>(sub);
        //subPhys.PhysType = PhysType.Static; // TODO: при добавлении нового физического типа поменять тут!
        subPhys.Shape = a.InteractableAreaShape;

        var attachTo = uid;
        if (a.AttachToBone is not null)
        {
            if(!_boneSystem.TryGetBone(uid, a.AttachToBone, out var bone))
                throw new ArgumentException($"Bone '{a.AttachToBone}' not found in entity {uid}");
            attachTo = bone;
        }
        
        var subComp = AddComp<InteractionSubMasterComponent>(sub);
        subComp.Attachment = attachTo;
        
        EnsureComp<PredictionRootComponent>(sub);

        a.InteractableBody = sub;
        Dirty(uid, a);
        Dirty(sub, subComp);
        Dirty(sub, subPhys);
    }
    
    [SubscribeLocalEvent]
    private void OnInteractionMasterCollide(EntityUid uid, InteractionSubMasterComponent component, CollideObjectEvent args)
    {
        args.Cancel();
 
        if (!TryComp<InteractableSubComponent>(args.CollidedEntity, out var interactableSub) || 
            component.ContactedUid.Contains(interactableSub.InteractableBody)) 
            return;
        
        component.ContactedUid.Add(interactableSub.InteractableBody);
    }
    
    [SubscribeLocalEvent]
    private void OnInteractableCollide(EntityUid uid, InteractableSubComponent component, CollideObjectEvent args)
    {
        args.Cancel();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (!_timing.IsFirstTimePredicted)
            return;

        var interactableQuery = EntityQueryEnumerator<Transform3dComponent, InteractableComponent>();

        while (interactableQuery.MoveNext(out var uid, out var transform, out var interactable))
        {
            var sub = interactable.InteractableBody;
            if(sub == EntityUid.Invalid) continue;
            
            var subTransform = Comp<Transform3dComponent>(sub);

            if (subTransform.ParentUid != transform.ParentUid)
            {
                _transform3DSystem.SetParent(sub, transform.ParentUid);
            }
            
            subTransform.LocalPosition = transform.LocalPosition;
        }
        
        var query = EntityQueryEnumerator<Transform3dComponent, InteractionMasterComponent>();

        while (query.MoveNext(out var uid, out var transform, out var interactionMaster))
        {
            var sub = interactionMaster.InteractableBody;
            if(sub == EntityUid.Invalid) continue;
            
            var subTransform = Comp<Transform3dComponent>(sub);
            var subMaster = Comp<InteractionSubMasterComponent>(sub);
            
            var attachTransform = Comp<Transform3dComponent>(subMaster.Attachment);
            
            if (subTransform.ParentUid != transform.ParentUid)
            {
                _transform3DSystem.SetParent(sub, transform.ParentUid);
            }
            
            subTransform.WorldRotation = attachTransform.WorldRotation;
            var offset = Vector3.Transform(interactionMaster.Offset, subTransform.WorldRotation);
            subTransform.WorldPosition = attachTransform.WorldPosition + offset;
            
            var contactsChanged = false;

            foreach (var ent in subMaster.ContactedUid)
            {
                if (interactionMaster.ContactedUid.Contains(ent))
                    continue;

                var ev = new InteractableSelectEvent(uid, ent);
                RaiseLocalEvent(uid, ev);
                RaiseLocalEvent(ent, ev);
                contactsChanged = true;
            }

            foreach (var ent in interactionMaster.ContactedUid)
            {
                if (subMaster.ContactedUid.Contains(ent))
                    continue;

                var ev = new InteractableDeselectEvent(uid, ent);
                RaiseLocalEvent(uid, ev);
                RaiseLocalEvent(ent, ev);
                contactsChanged = true;
            }

            if (contactsChanged)
                interactionMaster.ContactedUid = subMaster.ContactedUid.ToList();

            subMaster.ContactedUid.Clear();
        }
    }
}

public abstract class BaseInteractiveEvent(EntityUid interactedBy, EntityUid interactedTo) : EntityEventArgs
{
    public EntityUid InteractedBy = interactedBy;
    public EntityUid InteractedTo = interactedTo;
}

public sealed class InteractableSelectEvent(EntityUid interactedBy, EntityUid interactedTo) : 
    BaseInteractiveEvent(interactedBy, interactedTo);
    
public sealed class InteractableDeselectEvent(EntityUid interactedBy, EntityUid interactedTo) : 
    BaseInteractiveEvent(interactedBy, interactedTo);
    
public sealed class InteractableUseEvent(EntityUid interactedBy, EntityUid interactedTo) : 
    BaseInteractiveEvent(interactedBy, interactedTo);    