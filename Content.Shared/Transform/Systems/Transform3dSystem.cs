namespace Content.Shared.Transform.Systems;

public sealed partial class Transform3dSystem : EntitySystem
{
    private EntityQuery<Components.Transform3dComponent> _xformQuery;

    public override void Initialize()
    {
        base.Initialize();
        _xformQuery = GetEntityQuery<Components.Transform3dComponent>();
        EntityManager.ComponentAdded += EntityManagerOnComponentAdded;
    }
    
    public override void Shutdown()
    {
        EntityManager.ComponentAdded -= EntityManagerOnComponentAdded;
    }
    
    private void EntityManagerOnComponentAdded(AddedComponentEventArgs obj)
    {
        if (obj.BaseArgs.Component is TransformComponent)
        {
            AddComp<Components.Transform3dComponent>(obj.BaseArgs.Owner);
        }
    }
}
