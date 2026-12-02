using Content.Shared.Physics.Shapes;
using Robust.Shared.GameStates;

namespace Content.Shared.Interactions;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class InteractableComponent : Component
{
    [DataField] public float InteractionRadius = 3f;
    [DataField] public LocId InteractionMessage = "interaction-message-default";
    
    [ViewVariables, AutoNetworkedField] public EntityUid InteractableBody;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class InteractableSubComponent : Component
{
    [DataField, AutoNetworkedField] public EntityUid InteractableBody;
}


[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class InteractionMasterComponent : Component
{
    [DataField(required: true)] public IPhysicShape InteractableAreaShape;
    [DataField] public string? AttachToBone;
    [DataField] public Vector3 Offset = Vector3.Zero;
    
    [ViewVariables, AutoNetworkedField] public List<EntityUid> ContactedUid = []; // last tick data
    [ViewVariables, AutoNetworkedField] public EntityUid InteractableBody;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class InteractionSubMasterComponent : Component
{
    [ViewVariables, AutoNetworkedField] public EntityUid Attachment;
    [ViewVariables, AutoNetworkedField] public readonly List<EntityUid> ContactedUid = []; // Fresh data
}