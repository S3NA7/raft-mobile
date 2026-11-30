using UnityEngine;

namespace Jogo.Core
{
    /// <summary>O que fazer com a cena de uma ilha temática neste momento.</summary>
    public enum AcaoIlha { Nada, Carregar, Descarregar, Reposicionar }

    /// <summary>
    /// Contas puras das ilhas temáticas (E4, GDD seções 7.1 e 0.3): onde a ilha surge (à frente da rota)
    /// e quando carregar, descarregar ou reposicionar. Distâncias no plano XZ, em metros absolutos.
    /// </summary>
    public static class LogicaIlhas
    {
        /// <summary>Ponto à frente da jangada, na direção da rota (graus, 0 = +Z), a uma distância.</summary>
        public static void PosicaoAFrente(double jangadaX, double jangadaZ, float rumoGraus, float distancia,
            out double x, out double z)
        {
            float rad = rumoGraus * Mathf.Deg2Rad;
            x = jangadaX + Mathf.Sin(rad) * distancia;
            z = jangadaZ + Mathf.Cos(rad) * distancia;
        }

        public static double Distancia(double ax, double az, double bx, double bz)
        {
            double dx = ax - bx, dz = az - bz;
            return System.Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Qual ilha já visitada volta à frente da jangada quando não há nenhuma nova (FIX-03). Sair de uma ilha sem
        /// resolver o puzzle não pode tirar para sempre o que só ela tem (projetos, núcleo do farol, recursos).
        /// Percorre em roda, a partir da seguinte à <paramref name="ultima"/> (-1 = do começo): primeiro as que têm
        /// puzzle pendente e, se não houver, qualquer visitada. Devolve -1 se nenhuma foi visitada.
        /// </summary>
        public static int ProximaARevisitar(bool[] visitadas, bool[] pendentes, int total, int ultima)
        {
            for (int volta = 0; volta < 2; volta++)
                for (int i = 1; i <= total; i++)
                {
                    int indice = ((ultima + i) % total + total) % total;
                    if (visitadas[indice] && (volta == 1 || pendentes[indice])) return indice;
                }
            return -1;
        }

        /// <summary>
        /// Decide a ação: carrega perto (com folga de histerese para não piscar carrega/descarrega),
        /// descarrega longe se o jogador não está nela, reposiciona à frente se ficou muito para trás
        /// e ninguém visitou ainda (o progresso dos puzzles não depende da posição).
        /// </summary>
        public static AcaoIlha Decidir(double distancia, bool carregada, bool jogadorNela, bool visitada,
            float distanciaCarregar, float distanciaDescarregar, float distanciaReposicionar)
        {
            if (jogadorNela) return carregada ? AcaoIlha.Nada : AcaoIlha.Carregar;
            if (!visitada && distancia > distanciaReposicionar) return AcaoIlha.Reposicionar;
            if (!carregada && distancia <= distanciaCarregar) return AcaoIlha.Carregar;
            if (carregada && distancia > Mathf.Max(distanciaDescarregar, distanciaCarregar + 20f)) return AcaoIlha.Descarregar;
            return AcaoIlha.Nada;
        }
    }
}
