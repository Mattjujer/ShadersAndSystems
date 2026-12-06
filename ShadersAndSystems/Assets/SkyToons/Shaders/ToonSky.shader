Shader "ShadersAndSystems/Toon Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.12, 0.42, 0.82, 1)
        _Horizon ("Horizon", Color) = (0.68, 0.87, 0.96, 1)
        _Ground ("Below horizon", Color) = (0.35, 0.53, 0.6, 1)
        _CloudLight ("Cloud sunlight", Color) = (1, 0.98, 0.91, 1)
        _CloudShadow ("Cloud shade", Color) = (0.44, 0.59, 0.78, 1)
        _SunColor ("Sun", Color) = (1, 0.87, 0.57, 1)
        _SunDirection ("Direction to sun", Vector) = (0.42, 0.55, 0.72, 0)
        _SunVisibility ("Sun visibility", Range(0, 1)) = 1
        _Coverage ("Cloud coverage", Range(0, 1)) = 0.32
        _Density ("Cloud density", Range(0.2, 4)) = 1.5
        _EdgeSoftness ("Cloud edge softness", Range(0.035, 0.18)) = 0.085
        _ShadowStrength ("Soft cloud shadows", Range(0, 1)) = 0.82
        _CloudAmount ("Visible cloud groups", Range(0,1)) = 1
        _CloudSize ("Cloud group size", Range(0.45,1.8)) = 1
        _MorphStrength ("Shape evolution strength", Range(0,2)) = 0.9
        _MorphSpeed ("Shape evolution speed", Range(0,4)) = 1
        [HideInInspector] _WindOffset ("Integrated wind", Vector) = (0,0,0,0)
        [HideInInspector] _MorphPhase ("Integrated shape phase", Float) = 0
        [HideInInspector] _UseAnimationClock ("Runtime animation clock", Float) = 0
        _CloudBottom ("Cloud base (metres)", Float) = 90
        _CloudThickness ("Cloud depth (metres)", Float) = 85
        _CloudScale ("Volume scale", Float) = 0.0025
        _Wind ("Wind (metres per second)", Vector) = (2, 0.4, 0, 0)
        [NoScaleOffset] _CloudBankRanks ("Cloud group selection", 2D) = "white" {}
        [NoScaleOffset] _CloudVolume ("Baked cloud volume", 3D) = "white" {}
        [HideInInspector] _StepCount ("Minimum ray steps", Float) = 32
        [HideInInspector] _MaxSteps ("Adaptive ray step limit", Float) = 48
        [HideInInspector] _SkyTimeOverride ("Preview time", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Pass
        {
            Name "Toon sky volume"
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE3D(_CloudVolume); SAMPLER(sampler_CloudVolume);
            TEXTURE2D(_CloudBankRanks); SAMPLER(sampler_CloudBankRanks);
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Ground, _CloudLight, _CloudShadow, _SunColor;
                float4 _SunDirection, _Wind, _WindOffset;
                float _SunVisibility, _Coverage, _Density, _CloudBottom, _CloudThickness, _CloudScale;
                float _EdgeSoftness, _ShadowStrength, _CloudAmount, _CloudSize;
                float _MorphStrength, _MorphSpeed, _MorphPhase, _UseAnimationClock;
                float _StepCount, _MaxSteps, _SkyTimeOverride;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vertex(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.direction = input.positionOS.xyz;
                return o;
            }
            float3 MorphWaves(float3 q,float phase)
            {
                return float3(dot(q,float3(0.16,0.08,0.13))+phase,
                    dot(q,float3(-0.11,0.18,0.14))+phase*1.17+2.3,
                    dot(q,float3(0.12,-0.1,0.17))+phase*0.73+4.1);
            }
            float3 CloudCoordinates(float3 p,float time,out float3 waves)
            {
                bool integrated = _UseAnimationClock>0.5 && _SkyTimeOverride<0;
                float2 drift = integrated ? _WindOffset.xy : _Wind.xy*time;
                float phase = integrated ? _MorphPhase : time*0.075*_MorphSpeed;
                float3 q = float3((p.x-drift.x)*_CloudScale*64,
                    ((p.y-_CloudBottom)/max(_CloudThickness,1)*0.3+0.35)*64,
                    (p.z-drift.y)*_CloudScale*64);
                waves = MorphWaves(q,phase);
                // A bounded, continuous warp evolves each lobe without moving whole banks
                // into the clear gaps. No second volume or temporal history is sampled.
                return q+sin(waves)*float3(0.9,0.65,0.8)*_MorphStrength;
            }
            float CloudDistance(float3 p,float time)
            {
                float3 waves;
                float3 q = CloudCoordinates(p,time,waves);
                float4 field = SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,q/float3(128,64,128),0);
                // Keep the combined expansion below the encoded distance range, including
                // extreme size/coverage settings, so empty space never becomes a solid slab.
                float expansion = min(6.8,(_Coverage-0.32)*8.5+(_CloudSize-1)*4);
                float distance = (field.r-0.5)*16-expansion;
                // The tiny bank map is queried only when groups are being removed.
                [branch] if (_CloudAmount<0.999)
                {
                    float rank = SAMPLE_TEXTURE2D_LOD(_CloudBankRanks,sampler_CloudBankRanks,q.xz/128,0).r;
                    if (rank>_CloudAmount+0.015) distance = max(abs(distance)+0.5,2);
                }
                return distance;
            }
            float3 CloudNormal(float3 p,float time,float3 voxelScale,out float visibility)
            {
                float3 waves;
                float3 q = CloudCoordinates(p,time,waves);
                float4 field = SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,q/float3(128,64,128),0.5);
                float3 n = SafeNormalize(field.gba*2-1);
                // Analytic transpose of the deformation Jacobian keeps the lighting attached
                // to the evolving surface; it needs no finite-difference texture lookups.
                float3 slope = cos(waves)*float3(0.9,0.65,0.8)*_MorphStrength;
                float3 gradient = n+n.x*slope.x*float3(0.16,0.08,0.13)
                    +n.y*slope.y*float3(-0.11,0.18,0.14)+n.z*slope.z*float3(0.12,-0.1,0.17);
                visibility = 1;
                [branch] if (_CloudAmount<0.999)
                {
                    float rank = SAMPLE_TEXTURE2D_LOD(_CloudBankRanks,sampler_CloudBankRanks,q.xz/128,0).r;
                    visibility = smoothstep(rank-0.015,rank+0.015,_CloudAmount);
                }
                return SafeNormalize(gradient*voxelScale+float3(0,0.00001,0));
            }
            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 ray = normalize(input.direction);
                float3 sun = normalize(_SunDirection.xyz);
                float skyGradient = pow(saturate(ray.y), 0.48);
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, skyGradient);
                sky = lerp(sky, _Ground.rgb, smoothstep(0, 0.28, -ray.y));
                float alignment = dot(ray, sun);
                float sunAA = max(fwidth(alignment), 0.00002);
                float disk = smoothstep(0.99955 - sunAA, 0.99955 + sunAA, alignment);
                float halo = pow(saturate(alignment), 90) * 0.14;
                sky += _SunColor.rgb * (disk * 1.25 + halo) * _SunVisibility;
                if (_Coverage < 0.001 || _CloudAmount < 0.001) return half4(sky, 1);

                float dy = abs(ray.y) < 0.002 ? (ray.y >= 0 ? 0.002 : -0.002) : ray.y;
                // Include the taller, staggered lobes so the layer bounds never flatten them.
                float padding = (0.3+max(0,_Coverage-0.32)*0.65+max(0,_CloudSize-1)*0.3+_MorphStrength*0.04)*_CloudThickness;
                float2 hits = (float2(_CloudBottom-padding, _CloudBottom+_CloudThickness+padding) - _WorldSpaceCameraPos.y) / dy;
                float start = max(0, min(hits.x, hits.y));
                int minimumSteps = clamp((int)_StepCount,8,48);
                int maximumSteps = clamp((int)_MaxSteps,minimumSteps,48);
                bool mobile = maximumSteps <= 24;
                float end = min(mobile ? 720 : 1250,max(hits.x,hits.y));
                if (end <= start) return half4(sky,1);
                int steps = maximumSteps;
                float time = _SkyTimeOverride >= 0 ? _SkyTimeOverride : _Time.y;
                float3 voxelScale = float3(_CloudScale*0.5,0.3/max(_CloudThickness,1),_CloudScale*0.5)*float3(128,64,128);
                // Bound the warp derivative so distance-guided steps cannot skip a deformed lobe.
                float rayVoxelScale = length(ray*voxelScale)*(1+_MorphStrength*0.38);
                float distanceAlongRay = start;
                float previousDistance = start;
                bool hit = false;
                bool inside = false;
                [loop] for (int i = 0; i < 48; i++)
                {
                    if (i >= steps || distanceAlongRay > end) break;
                    float3 p = _WorldSpaceCameraPos + ray * distanceAlongRay;
                    float field = CloudDistance(p,time);
                    if (field <= 0.25) { hit = true; inside = i == 0 && start < 0.01; break; }
                    previousDistance = distanceAlongRay;
                    // Conservative distance-guided traversal skips empty space and converges
                    // on the continuous cloud hull, with no fixed horizontal sampling layers.
                    distanceAlongRay += clamp(field/max(rayVoxelScale,0.001)*0.9,2,48);
                }
                if (!hit) return half4(sky,1);
                // Four bounded refinements give the same surface position for neighboring rays,
                // avoiding the contour jumps produced by shading a first coarse march sample.
                [unroll] for (int refine = 0; refine < 4; refine++)
                {
                    float middle = (previousDistance+distanceAlongRay)*0.5;
                    if (CloudDistance(_WorldSpaceCameraPos+ray*middle,time)>0.25) previousDistance = middle;
                    else distanceAlongRay = middle;
                }
                float3 surface = _WorldSpaceCameraPos+ray*distanceAlongRay;
                float visibility;
                float3 cloudNormal = CloudNormal(surface,time,voxelScale,visibility);
                float direct = smoothstep(-0.95, 0.85, dot(cloudNormal, sun));
                float skyFill = smoothstep(-1, 1, cloudNormal.y);
                float light = saturate(0.12 + direct * 0.8 + skyFill * 0.4);
                float shade = lerp(1, lerp(0.15, 1, light), _ShadowStrength);
                half3 lit = lerp(_CloudShadow.rgb, _CloudLight.rgb, shade);
                float facing = saturate(-dot(cloudNormal,ray));
                float edgeWidth = lerp(0.12,0.6,saturate((_EdgeSoftness-0.035)/0.145));
                // Keep concave joins opaque: filtered normals may face away at a join,
                // which must not punch a blue seam through an otherwise solid cloud.
                float opacity = (1-exp(-_Density*3)) * lerp(0.9,1,smoothstep(0,edgeWidth,facing));
                if (inside) opacity = max(opacity,0.95);
                float rim = pow(saturate(alignment),12) * (1-facing) * _SunVisibility * 0.1;
                float rangeFade = 1-smoothstep(mobile ? 510 : 950,mobile ? 710 : 1240,distanceAlongRay);
                float horizonFade = smoothstep(0.025,0.12,abs(ray.y));
                return half4(lerp(sky,lit+_SunColor.rgb*rim,opacity*visibility*rangeFade*horizonFade),1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
