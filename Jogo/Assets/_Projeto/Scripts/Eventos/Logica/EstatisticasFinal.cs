using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Números da tela do resgate (E12), tirados só do que o save guarda de verdade.</summary>
    public struct EstatisticasFinal
    {
        public int dias;
        public int nivel;
        public int ilhasVisitadas;
        public int colecionaveis;
        public int itensColetados;
        public int tubaroesRepelidos;
        public int receitas;

        public static EstatisticasFinal Montar(EstadoJogo e, float segundosPorDia)
        {
            var s = new EstatisticasFinal();
            if (e == null) return s;
            s.dias = 1 + Mathf.FloorToInt((float)(e.tempoDeJogo / Mathf.Max(1f, segundosPorDia)));
            s.nivel = e.progressao != null ? Mathf.Max(1, e.progressao.nivel) : 1;
            if (e.ilhas != null)
            {
                for (int i = 0; i < e.ilhas.Count; i++)
                {
                    DadosIlhaTematica ilha = e.ilhas[i];
                    if (ilha == null) continue;
                    if (ilha.visitada) s.ilhasVisitadas++;
                    if (ilha.colecionaveis != null) s.colecionaveis += ilha.colecionaveis.Count;
                }
            }
            s.itensColetados = e.itensColetados;
            s.tubaroesRepelidos = e.ataquesRepelidos;
            s.receitas = e.receitasConhecidas != null ? e.receitasConhecidas.Count : 0;
            return s;
        }
    }
}
