#ifndef SAS_WATER_CONTACTS_INCLUDED
#define SAS_WATER_CONTACTS_INCLUDED

// Shared by both water styles. All distances use the displaced surface position,
// the mesh's local bounds and its full inverse transform (including parent scale).
float ContactShapeDistance(float3 q,float4 x,float4 y,float4 z,float4 vertical,int shape)
{
    if (shape == 2)
    {
        float3 planes = (abs(q)-1)/max(float3(length(x.xz),length(y.xz),length(z.xz)),0.001);
        return abs(max(planes.x,max(planes.y,planes.z)));
    }
    if (shape == 3)
    {
        float radial = length(q.xz);
        float2 gradient = (q.x*x.xz+q.z*z.xz)/max(radial,0.0001);
        float side = (radial-1)/max(length(gradient),0.001);
        float cap = (abs(q.y)-1)/max(length(y.xz),0.001);
        return abs(max(side,cap));
    }
    if (shape == 4) q.y -= clamp(q.y,-vertical.z,vertical.z);
    float3 axisX = float3(x.x,y.x,z.x), axisZ = float3(x.z,y.z,z.z);
    float field = dot(q,q)-1;
    if (shape == 1)
    {
        // Reject water planes that do not cut the ellipsoid. Without this check a
        // fully submerged or hovering rock can produce a false near-tangent halo.
        float a=dot(axisX,axisX), b=dot(axisX,axisZ), c=dot(axisZ,axisZ);
        float2 projection=float2(dot(q,axisX),dot(q,axisZ));
        float minimum=field-(c*projection.x*projection.x-2*b*projection.x*projection.y+a*projection.y*projection.y)
            /max(a*c-b*b,0.0000000000000001);
        if (minimum>0.0001) return 10000;
    }
    float2 gradient=2*float2(dot(q,axisX),dot(q,axisZ));
    return abs(field)/max(length(gradient),0.001);
}

void WaterObjectContacts(float3 surface,float3 receiver,float reach,out float distanceToObject,out float objectReceiver,out float analyticReceiver)
{
    distanceToObject=10000; objectReceiver=0; analyticReceiver=0;
    if (_FoamContactCount==0) return;
    bool surfaceRegion=all(surface.xz>_FoamContactBounds.xy-reach) && all(surface.xz<_FoamContactBounds.zw+reach);
    bool receiverRegion=all(receiver.xz>_FoamContactBounds.xy-0.1) && all(receiver.xz<_FoamContactBounds.zw+0.1);
    if (!surfaceRegion && !receiverRegion) return;
    // Bounds include both the surface and its opaque receiver; the latter may be
    // horizontally displaced by perspective while still belonging to this object.
    [loop] for (int i=0;i<_FoamContactCount;i++)
    {
        float4 bounds=_FoamContacts[i];
        float2 delta=surface.xz-bounds.xy;
        float2 receiverDelta=receiver.xz-bounds.xy;
        bool nearby=all(abs(delta)<bounds.z+reach);
        bool receiverNearby=all(abs(receiverDelta)<bounds.z+0.1);
        if (!nearby && !receiverNearby) continue;
        float4 x=_FoamContactLocalX[i], y=_FoamContactLocalY[i], z=_FoamContactLocalZ[i];
        float4 vertical=_FoamContactVertical[i];
        int shape=(int)bounds.w;
        if (receiverNearby)
        {
            float4 r=float4(receiver,1);
            float3 localReceiver=float3(dot(x,r),dot(y,r),dot(z,r));
            if (all(abs(localReceiver)<float3(1.03,vertical.w+0.03,1.03)))
            {
                objectReceiver=1;
                if (shape>0) analyticReceiver=1;
            }
        }
        if (!nearby || shape==0 || surface.y<vertical.x || surface.y>vertical.y) continue;
        float4 p=float4(surface,1);
        float3 q=float3(dot(x,p),dot(y,p),dot(z,p));
        distanceToObject=min(distanceToObject,ContactShapeDistance(q,x,y,z,vertical,shape));
    }
}
#endif
