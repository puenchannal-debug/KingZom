// เส้นขอบรอบโมเดลตอนเอาเมาส์ชี้ (inverted hull): ขยาย mesh ออกตาม normal แล้ววาดด้านหลังเป็นสีเดียว
// ใช้โดย Highlight.cs (ต่อท้ายเป็นวัสดุชิ้นสุดท้ายของ Renderer)
Shader "CastleDefense/OutlineHull"
{
    Properties
    {
        _Color ("Outline Color", Color) = (1, 1, 1, 1)
        _Width ("Outline Width (world units)", Float) = 0.05
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert (Attributes i)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 nWS = normalize(TransformObjectToWorldNormal(i.normalOS));
                o.positionCS = TransformWorldToHClip(posWS + nWS * _Width);
                return o;
            }

            half4 frag (Varyings i) : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
