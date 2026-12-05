using Content.Shared.Physics.Shapes;
using Robust.Shared.GameStates;

namespace Content.Shared.Interactions;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class InteractableComponent : Component
{
    [DataField, AutoNetworkedField] public float InteractionRadius = 3f;
    [DataField, AutoNetworkedField] public LocId InteractionMessage = "interaction-message-default";
    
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
    [DataField(required: true), AutoNetworkedField] public IPhysicShape InteractableAreaShape;
    [DataField, AutoNetworkedField] public string? AttachToBone;
    [DataField, AutoNetworkedField] public Vector3 Offset = Vector3.Zero;
    
    [ViewVariables] public List<EntityUid> ContactedUid = []; 
    [ViewVariables, AutoNetworkedField] public EntityUid InteractableBody;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class InteractionSubMasterComponent : Component
{
    [ViewVariables, AutoNetworkedField] public EntityUid Attachment;
    [ViewVariables] public readonly List<EntityUid> ContactedUid = []; // Fresh data, local to each side.
}