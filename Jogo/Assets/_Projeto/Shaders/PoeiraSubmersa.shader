Shader "Jogo/PoeiraSubmersa"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+3" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OndasComum.hlsl"
            float _Submerso;
            float4 _SolDirecao;
            struct Entrada { float3 pos : POSITION; float2 uv : TEXCOORD0; half4 cor : COLOR; };
            struct Saida { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 cor : COLOR; float3 mundo : TEXCOORD1; };
            Saida vert(Entrada v)
            {
                Saida o;
                o.mundo = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(o.mundo);
                o.uv = v.uv * 2 - 1;
                o.cor = v.cor;
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                float poeira = 1 - smoothstep(0.05, 0.85, r2);
                float bolha = smoothstep(0.25, 0.48, r2) * (1 - smoothstep(0.55, 0.95, r2));
                float perto = smoothstep(0.35, 1.0, distance(i.mundo, _WorldSpaceCameraPos));
                float agua = smoothstep(0, 0.12, AlturaOndaEm(i.mundo.xz) - i.mundo.y);
                half dia = lerp(0.15h, 1.0h, (half)smoothstep(-0.08, 0.2, _SolDirecao.y));
                return half4(i.cor.rgb * dia, i.cor.a * (poeira * 0.35 + bolha * 0.65) * perto * agua * _Submerso);
            }
            ENDHLSL
        }
    }
}
