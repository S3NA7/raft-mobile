using System;
using System.Collections.Generic;

namespace Jogo.Core
{
    /// <summary>Baús da jangada (V1-03): ids das estações e número de espaços.</summary>
    public static class BausDaJangada
    {
        public const string Pequeno = "bau_pequeno";
        public const string Grande = "bau_grande";
        public const int EspacosPequeno = 12;
        public const int EspacosGrande = 24;

        public static bool EhBau(string tipo) => tipo == Pequeno || tipo == Grande;

        public static int Capacidade(string tipo) =>
            tipo == Grande ? EspacosGrande : tipo == Pequeno ? EspacosPequeno : 0;
    }

    /// <summary>
    /// Save v3 → v4 (V1-04): a mochila antiga não tinha limite. O que não coube nos espaços vai para baús grandes
    /// criados em células livres da jangada. Sem célula livre, o resto continua nas sobras. Nenhum item se perde.
    /// </summary>
    public static class MigracaoMochila
    {
        /// <summary>Passa as sobras para baús novos. Devolve quantos baús foram criados.</summary>
        public static int GuardarSobrasEmBaus(DadosJangada jangada, List<PilhaItem> sobras, Func<string, RegraItem> regras)
        {
            if (jangada == null || sobras == null || regras == null) return 0;
            int criados = 0;
            for (int i = 0; i < jangada.celulas.Count && sobras.Count > 0; i++)
            {
                CelulaJangada celula = jangada.celulas[i];
                if (!CelulaLivre(jangada, celula.x, celula.z)) continue;
                var bau = new DadosEstacao(celula.x, celula.z, BausDaJangada.Grande);
                Encher(bau, sobras, regras);
                jangada.estacoes.Add(bau);
                criados++;
            }
            return criados;
        }

        /// <summary>
        /// Sem estação na célula. A primeira fundação fica sempre livre: é onde o jogador começa e acorda.
        /// </summary>
        private static bool CelulaLivre(DadosJangada jangada, int x, int z)
        {
            if (jangada.celulas[0].x == x && jangada.celulas[0].z == z) return false;
            return jangada.Estacao(x, z) == null;
        }

        private static void Encher(DadosEstacao bau, List<PilhaItem> sobras, Func<string, RegraItem> regras)
        {
            var recipiente = new RecipienteItens(bau.bau, BausDaJangada.Capacidade(bau.tipo), regras);
            for (int i = sobras.Count - 1; i >= 0; i--)
            {
                int resto = recipiente.Adicionar(sobras[i].id, sobras[i].quantidade);
                if (resto > 0) sobras[i] = new PilhaItem(sobras[i].id, resto);
                else sobras.RemoveAt(i);
            }
        }
    }
}
