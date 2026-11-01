using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;

namespace Content.Shared.Audio;

public sealed partial class AudioPlaySystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audioSystem = default!;

    [SubscribeLocalEvent]
    public void OnEntInit(EntityUid uid, AutoAudioPlayComponent comp, ComponentInit onInit)
    {
        _audioSystem.PlayEntity(comp.Sound, Filter.Broadcast(), uid, false);
    }
}

[RegisterComponent]
public sealed partial class AutoAudioPlayComponent : Component
{
    [DataField] public SoundSpecifier Sound;
}