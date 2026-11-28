using System;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Encaixe ou pedestal (GDD seção 8.1): aceita um item específico (pedra-símbolo, engrenagem, selo)
    /// e passa de 0 (vazio) para <see cref="valorQuandoEncaixado"/>.
    /// </summary>
    [RequireComponent(typeof(InteragivelPuzzle))] // E1b: Usar
    public class GatilhoEncaixe : Gatilho, IAcionavelPuzzle
    {
        [Tooltip("ID do item exigido (vazio = exige apenas algum item na mão).")]
        [SerializeField] private string idItemExigido = "";

        [Tooltip("Valor inteiro assumido quando o item é encaixado.")]
        [Min(1)]
        [SerializeField] private int valorQuandoEncaixado = 1;

        [SerializeField] private bool consumirItem = true;
        [SerializeField] private GameObject visualEncaixado;
        [SerializeField] private string eventoAudio = "placa";

        // Usar (E1b): o InteragivelPuzzle chama Acionar(itemNaMao).
        public bool Acionar(string itemNaMao)
        {
            if (Valor != 0) return false;

            Partida partida = Partida.Instancia;
            if (!string.IsNullOrEmpty(idItemExigido))
            {
                bool naMao = string.Equals(itemNaMao, idItemExigido, StringComparison.Ordinal);
                bool naMochila = partida != null && partida.Inventario.Quantidade(idItemExigido) > 0;
                if (!naMao && !naMochila)
                {
                    if (partida != null)
                    {
                        if (BancoItens.Item(idItemExigido) != null)
                            partida.Avisar(Textos.F("puzzle.falta_item", BancoItens.Nome(idItemExigido)));
                        else
                            partida.Avisar(Textos.T("puzzle.precisa_item"));
                    }
                    return false;
                }

                if (consumirItem && naMochila)
                    partida.Inventario.Remover(idItemExigido, 1);
            }
            else if (string.IsNullOrEmpty(itemNaMao))
            {
                partida?.Avisar(Textos.T("puzzle.precisa_item"));
                return false;
            }

            Definir(Mathf.Max(1, valorQuandoEncaixado));
            return true;
        }

        /// <summary>Texto pronto da tabela de localização para o botão Usar (E1b).</summary>
        public string RotuloSugerido() => Valor == 0 ? Textos.T("puzzle.encaixar") : Textos.T("puzzle.encaixado");

        protected override void AoMudarValor(int novoValor, bool silencioso)
        {
            bool ocupado = novoValor != 0;
            if (visualEncaixado != null) visualEncaixado.SetActive(ocupado);

            if (!silencioso && ocupado && !string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, transform.position);
        }
    }
}
