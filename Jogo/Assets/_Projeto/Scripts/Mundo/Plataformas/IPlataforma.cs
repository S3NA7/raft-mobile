using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Piso que se move e leva o jogador junto (GDD 0.4 e 11.5): a jangada e, na E9, o navio pirata.
    /// O jogador anda nas coordenadas LOCAIS da plataforma (sem escorregar com o balanço); a plataforma só
    /// responde onde há piso, o que bloqueia o passo e onde dá para subir vindo da água.
    /// Ordem por quadro: a plataforma se move (Update &lt; 50) → o jogador (50) → o visual.
    /// </summary>
    public interface IPlataforma
    {
        /// <summary>Identidade persistente salva em EstadoJogo.plataformaJogador ("jangada", "navio").</summary>
        string IdPlataforma { get; }

        /// <summary>Espaço local onde o jogador anda.</summary>
        Transform Referencia { get; }

        /// <summary>Quando dois pisos se sobrepõem (prancha sobre a jangada), vence a maior.</summary>
        int Prioridade { get; }

        /// <summary>Velocidade da plataforma em m/s (o jogador herda ao pular ou cair dela).</summary>
        Vector3 Velocidade { get; }

        /// <summary>
        /// Há piso sob este ponto local? Devolve a altura local do piso mais alto que fique até um degrau
        /// (~0,45 m) acima do ponto, para pisos empilhados funcionarem.
        /// </summary>
        bool PisoEm(Vector3 local, out float alturaLocal);

        /// <summary>O passo local (em um eixo) atravessaria parede, amurada ou degrau alto?</summary>
        bool Bloqueia(Vector3 localAtual, Vector3 passoLocal);

        /// <summary>Nadando em <paramref name="mundo"/> e apertando Pular: sobe? Devolve o ponto no piso (mundo).</summary>
        bool PontoDeSubida(Vector3 mundo, out Vector3 destinoMundo);
    }

    /// <summary>Plataforma com cômodos (V1-02, a jangada construída): teto e escada de mão.</summary>
    public interface IPlataformaInterior : IPlataforma
    {
        /// <summary>Altura local do teto mais baixo acima deste ponto.</summary>
        bool TetoEm(Vector3 local, out float alturaLocal);

        /// <summary>
        /// Há escada de mão aqui? <paramref name="direcao"/> é para onde a pessoa anda para subir (horizontal, local)
        /// e <paramref name="topo"/> é a altura local do piso de cima.
        /// </summary>
        bool EscadaDeMaoEm(Vector3 local, out Vector3 direcao, out float topo);
    }

    /// <summary>Plataformas ativas (sem Find, sem lixo: lista fixa que só muda ao ligar/desligar).</summary>
    public static class RegistroPlataformas
    {
        public const float ToleranciaAbaixo = 0.3f;
        public const float ToleranciaAcima = 0.6f;

        private static readonly List<IPlataforma> ativas = new List<IPlataforma>(4);
        public static IReadOnlyList<IPlataforma> Ativas => ativas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reiniciar() => ativas.Clear();

        public static void Registrar(IPlataforma p)
        {
            if (p != null && !ativas.Contains(p)) ativas.Add(p);
        }

        public static void Remover(IPlataforma p) => ativas.Remove(p);

        public static IPlataforma PorId(string id)
        {
            for (int i = 0; i < ativas.Count; i++)
                if (ativas[i] != null && ativas[i].IdPlataforma == id) return ativas[i];
            return null;
        }

        /// <summary>
        /// Plataforma com piso logo sob os pés (de 0,3 m abaixo a 0,6 m acima do piso). Entre várias, vence a de
        /// maior prioridade e, empatando, a de piso mais próximo. <paramref name="ignorar"/> serve para a troca
        /// jangada↔navio na borda.
        /// </summary>
        public static bool Escolher(Vector3 pesMundo, IPlataforma ignorar, out IPlataforma escolhida, out Vector3 local)
        {
            escolhida = null;
            local = default;
            float melhorDiferenca = float.MaxValue;
            int melhorPrioridade = int.MinValue;
            for (int i = 0; i < ativas.Count; i++)
            {
                IPlataforma p = ativas[i];
                if (p == null || p == ignorar || p.Referencia == null) continue;
                Vector3 l = p.Referencia.InverseTransformPoint(pesMundo);
                if (!p.PisoEm(l, out float piso)) continue;
                float diferenca = l.y - piso;
                if (diferenca < -ToleranciaAbaixo || diferenca > ToleranciaAcima) continue;
                float abs = Mathf.Abs(diferenca);
                if (p.Prioridade > melhorPrioridade || (p.Prioridade == melhorPrioridade && abs < melhorDiferenca))
                {
                    melhorPrioridade = p.Prioridade;
                    melhorDiferenca = abs;
                    escolhida = p;
                    local = new Vector3(l.x, Mathf.Max(piso, l.y), l.z);
                }
            }
            return escolhida != null;
        }
    }
}
