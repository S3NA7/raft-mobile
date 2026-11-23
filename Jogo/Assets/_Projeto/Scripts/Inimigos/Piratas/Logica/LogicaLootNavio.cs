using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Extras sorteados ao abrir um baú/barril do navio (além das pilhas de itens).</summary>
    public struct ResultadoSaqueNavio
    {
        public bool aprendeuBlueprint;
        public string idReceitaBlueprint;
        public string idPistaMapa;
    }

    /// <summary>
    /// Regras puras do saque de navios piratas (E9, GDD 11.6):
    /// - Tabela padrão do tier 1 (cartucho do sinalizador, comida, água, metal, corda, balas de canhão);
    /// - Blueprint do canhão da jangada garantido no 1º navio (enquanto o jogador ainda não conhece a receita);
    /// - Chance de mapa do tesouro que vira pista no diário (em EstadoJogo.ilhas, bioma "pirata").
    /// </summary>
    public static class LogicaLootNavio
    {
        public const string IdReceitaCanhao = "canhao";
        public const string IdIlhaPistas = "pirata";

        public static readonly string[] PistasMapaTier1 =
        {
            "pirata/mapa_tesouro_1",
            "pirata/mapa_tesouro_2",
            "pirata/mapa_tesouro_3",
        };

        /// <summary>Tabela padrão do navio pirata tier 1 (só itens que já existem no projeto).</summary>
        public static EntradaLoot[] CriarTabelaPadraoTier1()
        {
            return new[]
            {
                new EntradaLoot("cartucho", 1, 2, 0.85f, 1),
                new EntradaLoot("peixe_assado", 1, 2, 0.75f, 1),
                new EntradaLoot("copo_agua", 1, 2, 0.55f, 1),
                new EntradaLoot("peca_motor", 2, 4, 0.90f, 1),
                new EntradaLoot("corda", 2, 4, 0.80f, 1),
                new EntradaLoot("bala_canhao", 1, 3, 0.65f, 1),
                new EntradaLoot("tabua", 3, 6, 0.70f, 1),
            };
        }

        /// <summary>
        /// Sorteia um container do navio com semente determinística.
        /// O blueprint do canhão sai somente no baú principal e somente se o jogador ainda não o conhece
        /// (1º navio). A pista de mapa tem chance configurável no baú principal e escolhe a próxima pista
        /// ainda não registrada.
        /// </summary>
        public static ResultadoSaqueNavio RolarContainer(
            IReadOnlyList<EntradaLoot> tabela,
            int nivel,
            int semente,
            bool ehBauPrincipal,
            bool jaConheceBlueprint,
            string idReceitaBlueprint,
            float chanceMapa,
            IReadOnlyList<string> pistasJaRegistradas,
            List<PilhaItem> destinoItens)
        {
            RolarLoot.Rolar(tabela, nivel, semente, destinoItens);

            var resultado = new ResultadoSaqueNavio();
            if (!ehBauPrincipal) return resultado;

            if (!jaConheceBlueprint && !string.IsNullOrEmpty(idReceitaBlueprint))
            {
                resultado.aprendeuBlueprint = true;
                resultado.idReceitaBlueprint = idReceitaBlueprint;
            }

            if (chanceMapa > 0f)
            {
                var gerador = new RolarLoot.Gerador(semente ^ 0x51A7F3);
                if (gerador.Valor() < Mathf.Clamp01(chanceMapa))
                    resultado.idPistaMapa = ProximaPistaNaoAchada(pistasJaRegistradas);
            }

            return resultado;
        }

        public static string ProximaPistaNaoAchada(IReadOnlyList<string> jaRegistradas)
        {
            for (int i = 0; i < PistasMapaTier1.Length; i++)
            {
                string candidata = PistasMapaTier1[i];
                if (!Contem(jaRegistradas, candidata)) return candidata;
            }
            return null;
        }

        /// <summary>Registra a pista do mapa no save v3 (<see cref="EstadoJogo.ilhas"/>) para aparecer no diário.</summary>
        public static bool RegistrarPistaNoEstado(EstadoJogo estado, string idPista)
        {
            if (estado == null || string.IsNullOrEmpty(idPista)) return false;
            if (estado.ilhas == null) estado.ilhas = new List<DadosIlhaTematica>();

            DadosIlhaTematica ilha = null;
            for (int i = 0; i < estado.ilhas.Count; i++)
            {
                if (estado.ilhas[i] != null && string.Equals(estado.ilhas[i].id, IdIlhaPistas, StringComparison.Ordinal))
                {
                    ilha = estado.ilhas[i];
                    break;
                }
            }

            if (ilha == null)
            {
                ilha = new DadosIlhaTematica { id = IdIlhaPistas, bioma = IdIlhaPistas };
                estado.ilhas.Add(ilha);
            }

            if (ilha.colecionaveis == null) ilha.colecionaveis = new List<string>();
            if (Contem(ilha.colecionaveis, idPista)) return false;
            ilha.colecionaveis.Add(idPista);
            return true;
        }

        /// <summary>Obtém as pistas já registradas para a Ilha Pirata (ou null se nenhuma).</summary>
        public static IReadOnlyList<string> PistasRegistradas(EstadoJogo estado)
        {
            if (estado == null || estado.ilhas == null) return null;
            for (int i = 0; i < estado.ilhas.Count; i++)
            {
                DadosIlhaTematica ilha = estado.ilhas[i];
                if (ilha != null && string.Equals(ilha.id, IdIlhaPistas, StringComparison.Ordinal))
                    return ilha.colecionaveis;
            }
            return null;
        }

        private static bool Contem(IReadOnlyList<string> lista, string valor)
        {
            if (lista == null) return false;
            for (int i = 0; i < lista.Count; i++)
                if (string.Equals(lista[i], valor, StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
