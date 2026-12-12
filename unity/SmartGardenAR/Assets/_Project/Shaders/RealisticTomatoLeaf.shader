Shader "SmartGarden/Tomato Foliage"
{
    Properties
    {
        [MainTexture] _BaseMap("Source leaf", 2D) = "white" {}
        [MainColor] _BaseColor("Foliage tint", Color) = (1,1,1,1)
        _PhotoMap("Registered leaf photo", 2D) = "white" {}
        _HasPhoto("Has leaf photo", Float) = 0
        _PhotoOutline("Use photographed outline", Float) = 0
        _Cutoff("Cutout", Range(0,1)) = 0.45
        _Grey("Grey", Range(0,1)) = 0
        _Lesions("Lesion level", Range(0,3)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_PhotoMap); SAMPLER(sampler_PhotoMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _HasPhoto, _PhotoOutline, _Cutoff, _Grey, _Lesions;
            CBUFFER_END

            struct Vertex { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varying { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; half tone : TEXCOORD2; };
            Varying Vert(Vertex input)
            {
                Varying o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.tone = input.color.r;
                return o;
            }

            half4 Frag(Varying i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 pigment;
                if (_HasPhoto > 0.5)
                {
                    if (_PhotoOutline < 0.5)
                        clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                    half4 photo = SAMPLE_TEXTURE2D(_PhotoMap, sampler_PhotoMap, i.uv);
                    clip(photo.a - _Cutoff);
                    pigment = photo.rgb;
                }
                else
                {
                    half4 baseLeaf = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                    clip(baseLeaf.a - _Cutoff);
                    pigment = baseLeaf.rgb * _BaseColor.rgb;
                }
                if (_HasPhoto < 0.5 && _Lesions > 0)
                {
                    // Separately driven, illustrative discoloration on the
                    // existing blade. A saved photograph takes precedence.
                    float2 cell = i.uv * float2(8, 10) + i.tone * 43;
                    float2 id = floor(cell);
                    float noise = frac(sin(dot(id, float2(12.9898, 78.233))) * 43758.55);
                    half spot = (1 - smoothstep(.10, .19, length(frac(cell) - .5))) * step(1 - .10 * _Lesions, noise);
                    pigment = lerp(pigment, half3(.19, .085, .022), spot * .8);
                }
                pigment = lerp(pigment, dot(pigment, half3(.2126, .7152, .0722)), _Grey);
                half side = IS_FRONT_VFACE(face, 1.0, -1.0);
                half3 n = normalize(i.normalWS) * side;
                Light key = GetMainLight();
                half diffuse = saturate(dot(n, key.direction));
                half lighting = .67 + .34 * diffuse + .10 * saturate(dot(-n, key.direction));
                half backing = IS_FRONT_VFACE(face, 1.0, .82);
                return half4(pigment * lighting * backing * lerp(.86, 1.12, i.tone), 1);
            }
            ENDHLSL
        }
    }
}
