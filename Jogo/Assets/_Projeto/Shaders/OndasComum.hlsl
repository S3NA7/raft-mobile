#ifndef JOGO_ONDAS_COMUM_INCLUDED
#define JOGO_ONDAS_COMUM_INCLUDED

// Fórmula única das ondas compartilhada entre Jogo/Oceano, Jogo/Toon, Jogo/LinhaDagua e Jogo/FundoSubmerso.
// INTOCÁVEL: idêntica à do script Ondas.cs (Ondas.AlturaEm), apenas extraída para ser reutilizada.
float4 _Onda0; // x,y = direção | z = amplitude | w = comprimento
float4 _Onda1;
float4 _Onda2;
float4 _OndaVelocidades; // x,y,z = velocidade de cada onda
float  _OndaTempo;
float  _OndaAmplitudeTotal;
// Origem acumulada enviada pelo OrigemFlutuante. Float tem resolução de ~1 mm a
// 10 km; viagens de milhões de metros exigirão fases reduzidas por onda em double no C#.
float4 _OrigemMundo;

void SomarOnda(float4 onda, float velocidade, float2 xz, inout float altura, inout float2 inclinacao)
{
    float k = 6.2831853 / max(onda.w, 0.1);
    float fase = dot(onda.xy, xz) * k - _OndaTempo * velocidade * k;
    altura += onda.z * sin(fase);
    inclinacao += onda.z * k * cos(fase) * onda.xy;
}

void CalcularOndas(float3 posicaoMundo, out float altura, out float3 normal)
{
    posicaoMundo.xz += _OrigemMundo.xz;
    altura = 0.0;
    float2 inclinacao = float2(0.0, 0.0);
    SomarOnda(_Onda0, _OndaVelocidades.x, posicaoMundo.xz, altura, inclinacao);
    SomarOnda(_Onda1, _OndaVelocidades.y, posicaoMundo.xz, altura, inclinacao);
    SomarOnda(_Onda2, _OndaVelocidades.z, posicaoMundo.xz, altura, inclinacao);
    normal = normalize(float3(-inclinacao.x, 1.0, -inclinacao.y));
}

// Mesma fórmula exata de SomarOnda/CalcularOndas, calculando apenas a altura Y da superfície (mais barata).
float AlturaOndaEm(float2 xzMundo)
{
    float2 xz = xzMundo + _OrigemMundo.xz;
    float altura = 0.0;

    float k0 = 6.2831853 / max(_Onda0.w, 0.1);
    float fase0 = dot(_Onda0.xy, xz) * k0 - _OndaTempo * _OndaVelocidades.x * k0;
    altura += _Onda0.z * sin(fase0);

    float k1 = 6.2831853 / max(_Onda1.w, 0.1);
    float fase1 = dot(_Onda1.xy, xz) * k1 - _OndaTempo * _OndaVelocidades.y * k1;
    altura += _Onda1.z * sin(fase1);

    float k2 = 6.2831853 / max(_Onda2.w, 0.1);
    float fase2 = dot(_Onda2.xy, xz) * k2 - _OndaTempo * _OndaVelocidades.z * k2;
    altura += _Onda2.z * sin(fase2);

    return altura;
}

// Paleta unificada (M1-12) derivada das globais _AguaFunda / _AguaRasa do CicloDia (espaço linear).
// De dia puxa para azul-petróleo profundo; no pôr do sol mantém azul-lilás; à noite e tempestade escurece junto.
half3 CorAguaPetroleo(half3 aguaFunda, half3 aguaRasa)
{
    half3 baseFunda = dot(aguaFunda, half3(1.0h, 1.0h, 1.0h)) > 0.0001h
        ? aguaFunda : half3(0.0034h, 0.107h, 0.332h);
    return baseFunda * half3(0.42h, 0.56h, 0.38h) + aguaRasa * half3(0.008h, 0.022h, 0.022h);
}

half3 CorAguaCrista(half3 aguaFunda, half3 aguaRasa)
{
    half3 baseFunda = dot(aguaFunda, half3(1.0h, 1.0h, 1.0h)) > 0.0001h
        ? aguaFunda : half3(0.0034h, 0.107h, 0.332h);
    return baseFunda * half3(0.48h, 0.78h, 0.58h) + aguaRasa * half3(0.025h, 0.095h, 0.090h);
}

half3 CorDispersaoSubmersa(half3 aguaFunda, half3 aguaRasa)
{
    half3 baseFunda = dot(aguaFunda, half3(1.0h, 1.0h, 1.0h)) > 0.0001h
        ? aguaFunda : half3(0.0034h, 0.107h, 0.332h);
    return baseFunda * half3(0.38h, 0.68h, 0.54h) + aguaRasa * half3(0.035h, 0.14h, 0.13h);
}

#endif
