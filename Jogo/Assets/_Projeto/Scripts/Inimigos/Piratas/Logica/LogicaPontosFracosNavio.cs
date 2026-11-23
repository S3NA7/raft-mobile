using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>
    /// Conta pura para salvar e restaurar os pontos fracos e os baús do navio a partir de
    /// <see cref="DadosNavio"/> (save v3, GDD 22). Ordem canônica dos slots em
    /// <see cref="DadosNavio.vidaPontosFracos"/>:
    /// [0 .. canhoesTotal - 1] = canhões; [canhoesTotal] = mastro; [canhoesTotal + 1] = leme.
    /// </summary>
    public static class LogicaPontosFracosNavio
    {
        public static int QuantidadeSlots(int canhoesTotal) => Math.Max(0, canhoesTotal) + 2;

        public static int IndiceMastro(int canhoesTotal) => Math.Max(0, canhoesTotal);

        public static int IndiceLeme(int canhoesTotal) => Math.Max(0, canhoesTotal) + 1;

        /// <summary>
        /// Preenche <paramref name="destino"/> com as vidas restauradas de <paramref name="salvas"/>.
        /// Entradas ausentes ou inválidas (NaN/Infinity) recebem a vida máxima; valores existentes são
        /// limitados entre 0 e o máximo de cada peça. Não aloca memória.
        /// </summary>
        public static void RestaurarVidas(
            IReadOnlyList<float> salvas,
            int canhoesTotal,
            float vidaMaxCanhao,
            float vidaMaxMastro,
            float vidaMaxLeme,
            float[] destino)
        {
            if (destino == null) return;
            int totalCanhoes = Math.Max(0, canhoesTotal);
            int slots = QuantidadeSlots(totalCanhoes);
            int limite = Math.Min(slots, destino.Length);

            for (int i = 0; i < limite; i++)
            {
                float maximo = VidaMaximaSlot(i, totalCanhoes, vidaMaxCanhao, vidaMaxMastro, vidaMaxLeme);
                if (salvas != null && i < salvas.Count)
                {
                    float valor = salvas[i];
                    destino[i] = float.IsNaN(valor) || float.IsInfinity(valor)
                        ? maximo
                        : Mathf.Clamp(valor, 0f, maximo);
                }
                else
                {
                    destino[i] = maximo;
                }
            }
        }

        public static float VidaMaximaSlot(int indice, int canhoesTotal, float vidaMaxCanhao, float vidaMaxMastro, float vidaMaxLeme)
        {
            int totalCanhoes = Math.Max(0, canhoesTotal);
            if (indice < totalCanhoes) return Mathf.Max(1f, vidaMaxCanhao);
            if (indice == totalCanhoes) return Mathf.Max(1f, vidaMaxMastro);
            return Mathf.Max(1f, vidaMaxLeme);
        }

        /// <summary>Monta <see cref="PontosFracosNavio"/> a partir do vetor de vidas na ordem canônica.</summary>
        public static PontosFracosNavio Resumir(IReadOnlyList<float> vidas, int canhoesTotal)
        {
            int totalCanhoes = Math.Max(0, canhoesTotal);
            int canhoesVivos = 0;
            bool mastro = true;
            bool leme = true;

            if (vidas != null)
            {
                for (int i = 0; i < totalCanhoes && i < vidas.Count; i++)
                    if (vidas[i] > 0f) canhoesVivos++;

                int idxMastro = IndiceMastro(totalCanhoes);
                if (idxMastro < vidas.Count) mastro = vidas[idxMastro] > 0f;

                int idxLeme = IndiceLeme(totalCanhoes);
                if (idxLeme < vidas.Count) leme = vidas[idxLeme] > 0f;
            }
            else
            {
                canhoesVivos = totalCanhoes;
            }

            return new PontosFracosNavio
            {
                canhoesTotal = totalCanhoes,
                canhoesVivos = canhoesVivos,
                mastroInteiro = mastro,
                lemeInteiro = leme,
            };
        }

        /// <summary>Converte o texto salvo em <see cref="DadosNavio.estado"/> sem lançar exceção.</summary>
        public static EstadoNavio ParsearEstado(string texto, EstadoNavio padrao = EstadoNavio.Aproximando)
        {
            if (string.IsNullOrEmpty(texto)) return padrao;
            if (Enum.TryParse(texto, true, out EstadoNavio estado)) return estado;
            return padrao;
        }

        public static bool ContainerJaSaqueado(IReadOnlyList<string> saqueados, string idContainer)
        {
            if (saqueados == null || string.IsNullOrEmpty(idContainer)) return false;
            for (int i = 0; i < saqueados.Count; i++)
                if (string.Equals(saqueados[i], idContainer, StringComparison.Ordinal)) return true;
            return false;
        }

        public static bool TodosSaqueados(IReadOnlyList<string> saqueados, IReadOnlyList<string> todosIds)
        {
            if (todosIds == null || todosIds.Count == 0) return false;
            for (int i = 0; i < todosIds.Count; i++)
                if (!ContainerJaSaqueado(saqueados, todosIds[i])) return false;
            return true;
        }
    }
}
