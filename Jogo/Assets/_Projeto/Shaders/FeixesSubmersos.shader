Shader "Jogo/FeixesSubmersos"
{
    Properties
    {
        _Intensidade ("Intensidade", Float) = 0.055
        _Comprimento ("Comprimento", Float) = 8
        _QuantidadeFeixes ("Quantidade", Float) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+2" }
        Blend One One
        ZWrite Off
        ZTest LEqual
        Cull Off
        ColorMask RGB
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "OndasComum.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Intensidade, _Comprimento, _QuantidadeFeixes;
            CBUFFER_END
            float4 _SolDirecao;
            float _Submerso;
            struct Entrada { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Saida { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 mundo : TEXCOORD1; float indice : TEXCOORD2; };
            Saida vert(Entrada v)
            {
                Saida o;
                float indice = v.pos.z;
                float3 frente = float3(UNITY_MATRIX_V[2].x, 0, UNITY_MATRIX_V[2].z);
                frente = -frente * rsqrt(max(dot(frente, frente), 0.001));
                float3 lado = float3(frente.z, 0, -frente.x);
                float3 inicio = _WorldSpaceCameraPos + frente * (3.8 + indice * 1.5) + lado * ((indice - 1) * 2.2);
                inicio.y = AlturaOndaEm(inicio.xz) - 0.05;
                float3 sol = normalize(float3(_SolDirecao.x * 0.65, max(_SolDirecao.y, 0.4), _SolDirecao.z * 0.65));
                float3 centro = inicio - sol * (v.uv.y * _Comprimento);
                float3 largura = cross(sol, SafeNormalize(_WorldSpaceCameraPos - centro));
                largura *= rsqrt(max(dot(largura, largura), 0.001));
                float movimento = sin(_Time.y * 0.22 + indice * 2.1 + v.uv.y * 2) * 0.12;
                o.mundo = centro + largura * (v.pos.x * lerp(0.45, 1.35, v.uv.y) + movimento);
                o.pos = TransformWorldToHClip(o.mundo);
                o.uv = v.uv;
                o.indice = indice;
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                clip(_QuantidadeFeixes - i.indice - 0.5);
                float lateral = 1 - smoothstep(0.05, 0.5, abs(i.uv.x - 0.5));
                float pontas = smoothstep(0, 0.08, i.uv.y) * (1 - smoothstep(0.4, 1, i.uv.y));
                float profundidade = AlturaOndaEm(i.mundo.xz) - i.mundo.y;
                float perto = smoothstep(0.6, 1.8, distance(i.mundo, _WorldSpaceCameraPos));
                float dia = smoothstep(0.02, 0.25, _SolDirecao.y);
                float forca = lateral * pontas * perto * smoothstep(0, 0.2, profundidade) * dia * _Submerso * _Intensidade;
                Light sol = GetMainLight();
                return half4(half3(0.60, 0.88, 0.87) * sol.color * forca, 0);
            }
            ENDHLSL
        }
    }
}
