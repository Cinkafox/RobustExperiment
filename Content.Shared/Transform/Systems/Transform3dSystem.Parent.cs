using Robust.Shared.Utility;

namespace Content.Shared.Transform.Systems;

public sealed partial class Transform3dSystem
{
    public Components.Transform3dComponent? GetParent(EntityUid uid)
    {
        return GetParent(_xformQuery.GetComponent(uid));
    }

    public Components.Transform3dComponent? GetParent(Components.Transform3dComponent xform)
    {
        if (!xform.ParentUid.IsValid())
            return null;
        return _xformQuery.GetComponent(xform.ParentUid);
    }

    public EntityUid GetParentUid(EntityUid uid)
    {
        return _xformQuery.GetComponent(uid).ParentUid;
    }

    public void SetParent(EntityUid uid, EntityUid parent)
    {
        SetParent(uid, _xformQuery.GetComponent(uid), parent, _xformQuery);
    }

    public void SetParent(EntityUid uid, Components.Transform3dComponent xform, EntityUid parent, Components.Transform3dComponent? parentXform = null)
    {
        SetParent(uid, xform, parent, _xformQuery, parentXform);
    }

    public void SetParent(EntityUid uid, Components.Transform3dComponent xform, EntityUid parent, EntityQuery<Components.Transform3dComponent> xformQuery, Components.Transform3dComponent? parentXform = null)
    {
        DebugTools.AssertOwner(uid, xform);
        if (xform.ParentUid == parent)
            return;

        if (!parent.IsValid())
        {
            DetachEntity(uid, xform);
            return;
        }

        parentXform = EnsureComp<Components.Transform3dComponent>(parent);

        RaiseLocalEvent(uid, new OnEntityAttachingEvent());

        var parRot = parentXform.WorldAngle;
        var parInvMatrix = parentXform.InvWorldMatrix;
        var (pos, rot) = GetWorldPositionRotation(xform, xformQuery);
        var localPos = Vector3.Transform(pos, parInvMatrix);
        var localRot = rot - parRot;

        xform.ParentUid = parent;

        RaiseLocalEvent(uid, new OnEntityAttachedEvent()
        {
            To = parent,
        });

        SetWorldPositionRotationInternal(uid, localPos, localRot);
    }
    
    public void DetachEntity(EntityUid uid, Components.Transform3dComponent xform)
    {
        var parentUid = xform.ParentUid;
        var parentXform = _xformQuery.GetComponent(parentUid);
        
        if(parentXform.IsRooted) 
            return;

        while (!parentXform.IsRooted)
        {
            parentUid = parentXform.ParentUid;
            parentXform = _xformQuery.GetComponent(parentUid);
        }

        SetParent(uid, xform, parentUid, parentXform);
    }
}

[Serializable]
public sealed class OnEntityAttachingEvent : EntityEventArgs
{
    
}

[Serializable]
public sealed class OnEntityAttachedEvent : EntityEventArgs
{
    public EntityUid To;
}