using Content.Client.Game.UI;
using Content.Shared.Interactions;
using Robust.Client.Player;
using Robust.Client.UserInterface;

namespace Content.Client.Interactions;

public sealed partial class ClientInteractionSystem : EntitySystem
{
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IUserInterfaceManager _userInterfaceManager = default!;
    
    private EntityUid _player;
    
    private InteractionOverlay? _overlay;

    public override void Initialize()
    {
        _playerManager.LocalPlayerAttached += OnLocalPlayerAttached;
        _playerManager.LocalPlayerDetached += OnLocalPlayerDeattached;
        _userInterfaceManager.OnScreenChanged += OnScreenChanged;
    }

    private void OnScreenChanged((UIScreen? Old, UIScreen? New) obj)
    {
        if (obj.New is ContentGame game && _overlay != null)
        {
             game.MainViewport.AddOverlay(_overlay);
        }
    }

    [SubscribeLocalEvent]
    private void OnDeselected(EntityUid uid, InteractableComponent component, InteractableDeselectEvent args)
    {
        if(args.InteractedBy != _player) return;
        _overlay?.CurrText = null;
    }

    [SubscribeLocalEvent]
    private void OnSelected(EntityUid uid, InteractableComponent component, InteractableSelectEvent args)
    {
        if(args.InteractedBy != _player) return;
        _overlay?.CurrText = Loc.GetString(component.InteractionMessage);
    }

    private void OnLocalPlayerDeattached(EntityUid obj)
    {
        var scr = _userInterfaceManager.ActiveScreen as ContentGame;
        if (_overlay != null) scr?.MainViewport.RemoveOverlay(_overlay);
        
        _overlay = null;
        _player = default;
    }

    private void OnLocalPlayerAttached(EntityUid uid)
    {
        _overlay = new InteractionOverlay();
        _player = uid;
        
        var scr = _userInterfaceManager.ActiveScreen as ContentGame;
        scr?.MainViewport.AddOverlay(_overlay);
    }
}