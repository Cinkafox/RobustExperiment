using Content.Shared.Physics.Components;
using Content.Shared.Physics.Data;

namespace Content.Shared.Health;

public sealed partial class HealthSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        
        SubscribeLocalEvent<HealthComponent, ComponentInit>(OnCompInit);
        SubscribeLocalEvent<HealthComponent, CollideObjectEvent>(OnCollide);
    }

    // TODO: make some cool logic later
    private void OnCollide(Entity<HealthComponent> ent, ref CollideObjectEvent args)
    {
        var totalForceSquared = args.CollidedEntity.Comp.LinearForce.LengthSquared();
        if (totalForceSquared >= 17000)
        {
            ChangeHealth(ent.Owner, - totalForceSquared / 1000);
        }
    }

    private void OnCompInit(Entity<HealthComponent> ent, ref ComponentInit args)
    {
        if(ent.Comp.CurrentHealth == 0) 
            ent.Comp.CurrentHealth = ent.Comp.MaxHealth;
    }

    public void ChangeHealth(Entity<HealthComponent?> ent, float value)
    {
        if(!Resolve(ent, ref ent.Comp)) return;

        var wasDead = ent.Comp.IsDead;
        var oldHealth = ent.Comp.CurrentHealth;
        ent.Comp.CurrentHealth += value;
        
        var changeEv = new OnEntityHealthChangeEvent(
            oldHealth, 
            value,
            ent.Comp.IsDead ? HealthStatus.Dead : HealthStatus.Alive);
        RaiseLocalEvent(ent, changeEv);
        
        if (!wasDead && ent.Comp.IsDead)
        {
            var ev = new OnEntityHealthStatusEvent(HealthStatus.Dead);
            RaiseLocalEvent(ent, ev);
        }
        
        if (wasDead && !ent.Comp.IsDead)
        {
            var ev = new OnEntityHealthStatusEvent(HealthStatus.Alive);
            RaiseLocalEvent(ent, ev);
        }
        
        Dirty(ent);
    }
}

[Serializable]
public sealed class OnEntityHealthChangeEvent : EntityEventArgs
{
    public float Before;
    public float After;
    public HealthStatus Status;

    public OnEntityHealthChangeEvent(float before, float after, HealthStatus status)
    {
        Before = before;
        After = after;
        Status = status;
    }
}

[Serializable]
public sealed class OnEntityHealthStatusEvent : EntityEventArgs
{
    public HealthStatus Status;

    public OnEntityHealthStatusEvent(HealthStatus status)
    {
        Status = status;
    }
}

public enum HealthStatus: byte
{
    Alive,
    Dead
}