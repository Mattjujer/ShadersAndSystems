#ifndef OIL_PAINT_INPUT_INCLUDED
#define OIL_PAINT_INPUT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BrushMap); SAMPLER(sampler_BrushMap);
TEXTURE2D(_BrushRelief); SAMPLER(sampler_BrushRelief);
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor, _ShadowColor, _LightColor;
    float _BrushScale, _BrushAngle, _AngleVariation, _BrushLength;
    float _PaintVariation, _TemperatureVariation, _Impasto, _Bristles, _Canvas;
    float _ValueSteps, _StepSoftness, _Wrap, _Gloss, _Specular, _VertexColor, _Unlit;
    float _BakedBrush, _Pastel, _DryBrush;
CBUFFER_END
#endif
