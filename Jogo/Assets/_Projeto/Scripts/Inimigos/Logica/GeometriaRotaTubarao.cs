using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("Jogo")]
[assembly: InternalsVisibleTo("Jogo.Testes")]

namespace Jogo.Inimigos
{
    /// <summary>Contorno conservador: inclui reentrâncias para não atravessar corredores estreitos.</summary>
    internal static class GeometriaRotaTubarao
    {
        internal static float RaioPatrulha(Rect limites, float margem)
        {
            return limites.size.magnitude * 0.5f + margem;
        }

        internal static Vector2 PontoFora(Vector2 centroFundacao, Vector2 lado, float tamanho, float afastamento)
        {
            return centroFundacao + lado * (tamanho * 0.5f + afastamento);
        }

        /// <summary>Só permite investir por lados extremos, com todo o corredor aberto até o mar.</summary>
        internal static bool LadoExterno(Rect limites, Vector2 centro, Vector2 lado, float tamanho)
        {
            Vector2 borda = PontoFora(centro, lado, tamanho, 0f);
            const float tolerancia = 0.01f;
            return (lado.x > 0f && borda.x >= limites.xMax - tolerancia)
                || (lado.x < 0f && borda.x <= limites.xMin + tolerancia)
                || (lado.y > 0f && borda.y >= limites.yMax - tolerancia)
                || (lado.y < 0f && borda.y <= limites.yMin + tolerancia);
        }

        /// <summary>Interseção inclusiva do segmento com o retângulo dilatado pelo corpo.</summary>
        internal static bool CruzaContorno(Rect limites, Vector2 inicio, Vector2 fim, float margem)
        {
            float entrada = 0f;
            float saida = 1f;
            Vector2 delta = fim - inicio;
            return RecortarEixo(inicio.x, delta.x, limites.xMin - margem, limites.xMax + margem, ref entrada, ref saida)
                && RecortarEixo(inicio.y, delta.y, limites.yMin - margem, limites.yMax + margem, ref entrada, ref saida);
        }

        private static bool RecortarEixo(float inicio, float delta, float minimo, float maximo, ref float entrada, ref float saida)
        {
            if (Mathf.Abs(delta) < 0.00001f) return inicio >= minimo && inicio <= maximo;
            float a = (minimo - inicio) / delta;
            float b = (maximo - inicio) / delta;
            entrada = Mathf.Max(entrada, Mathf.Min(a, b));
            saida = Mathf.Min(saida, Mathf.Max(a, b));
            return entrada <= saida;
        }
    }
}
