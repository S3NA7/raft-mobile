#ifndef JOGO_AGUA_SUBMERSA_COMUM
#define JOGO_AGUA_SUBMERSA_COMUM
#include "OndasComum.hlsl"

// Mesma projeção para o objeto próximo, o fundo e a linha da lente.
float3 ContatoLenteAgua(float3 posicao, float3 camera, float4 plano)
{
    float3 raio = posicao - camera;
    return camera + raio * (plano.w / max(dot(raio, plano.xyz), 0.0001));
}

float ProfundidadeVisivelAgua(float3 posicao, float3 camera, float4 plano, float profundidadeCamera)
{
    float profundidade = AlturaOndaEm(posicao.xz) - posicao.y;
    // Nunca colore um ponto fisicamente acima da onda, nem a mão no convés.
    if (profundidade <= 0.0 || plano.w <= 0.0 || profundidadeCamera <= -1.35)
        return profundidade;
    float distancia = length(posicao - camera);
    // Só o primeiro metro pode atravessar o plano óptico do menisco. Objetos distantes
    // continuam usando a superfície real; a transição de distância é contínua.
    float pesoContato = 1.0 - smoothstep(0.65, 1.2, distancia);
    float3 contato = ContatoLenteAgua(posicao, camera, plano);
    float profundidadeContato = AlturaOndaEm(contato.xz) - contato.y;
    return min(profundidade, lerp(profundidade, profundidadeContato, pesoContato));
}

float CaminhoAbsorcaoAgua(float profundidade, float caminhoOlho, float cameraSubmersa, float distanciaCamera)
{
    // 0,85 por metro de fundo é o ajuste aprovado no A3 para a jangada, os peixes e as praias: não muda.
    // Na pele a 10 cm ele tirava só ~4% do vermelho, e o braço parecia seco. O que está a menos de ~1 m da lente
    // ganha um trecho extra que entra logo abaixo da onda, para de crescer e some até 2 m de distância.
    float entrada = 1.2 * (1.0 - exp(-max(profundidade, 0.0) * 6.0)) * (1.0 - smoothstep(1.0, 2.0, distanciaCamera));
    return profundidade * 0.85 + entrada + caminhoOlho * lerp(0.55, 0.30, cameraSubmersa);
}

half3 TransmitanciaAgua(float caminho)
{
    return (half3)exp(-max(caminho, 0.0) * float3(0.46, 0.13, 0.075));
}

half3 GradienteFundoAgua(float direcaoY, float profundidadeCamera, half3 rasa, half3 funda)
{
    float profundidadeVista = max(0.0, profundidadeCamera) + max(0.0, -direcaoY) * 18.0;
    half pesoFundo = (half)(1.0 - exp(-profundidadeVista * 0.095));
    half luzSuperficie = (half)saturate(direcaoY * 0.5 + 0.5);
    return lerp(rasa * lerp(0.85h, 1.3h, luzSuperficie), funda * 0.48h, pesoFundo);
}
#endif
