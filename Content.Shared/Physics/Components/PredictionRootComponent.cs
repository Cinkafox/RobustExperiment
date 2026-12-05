using Robust.Shared.GameStates;

namespace Content.Shared.Physics.Components;

/// <summary>
/// Marks a rigid body as a client-side prediction root.
/// <para>
/// Such bodies are always predicted on the client, even if they are not connected to the local
/// player by a constraint or a contact. This is used by helper/sensor bodies (for example the
/// interaction trigger) that are moved manually and therefore never appear in the regular
/// prediction graph.
/// </para>
/// <para>
/// The marker is networked on purpose: helper bodies are usually spawned by the server, so the
/// client only learns that it has to predict them if the component is replicated.
/// </para>
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class PredictionRootComponent : Component;
