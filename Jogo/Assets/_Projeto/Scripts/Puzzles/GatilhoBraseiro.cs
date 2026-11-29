using System;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Braseiro ou tocha de parede (GDD seção 8.1): acende (1) ao ser acionado com o item certo na mão (padrão: "tocha").
    /// </summary>
    [RequireComponent(typeof(InteragivelPuzzle))] // E1b: Usar
    public class GatilhoBraseiro : Gatilho, IAcionavelPuzzle
    {
        [Tooltip("ID do item que precisa estar na mão para acender (vazio = qualquer coisa acende).")]
        [SerializeField] private string itemExigido = "tocha";

        [SerializeField] private bool permiteApagar = false;

        [Tooltip("Filho visual da chama/brilho emissivo ligado quando aceso.")]
        [SerializeField] private GameObject visualChama;

        [SerializeField] private string eventoAudio = "braseiro_acende";

        [Tooltip("Chaves da tabela de textos do botão Usar (a tocha de parede apagada usa as de tocha).")]
        [SerializeField] private string chaveRotuloApagado = "puzzle.acender_braseiro";
        [SerializeField] private string chaveRotuloAceso = "puzzle.braseiro_aceso";

        // Usar (E1b): o InteragivelPuzzle chama Acionar(itemNaMao).
        public bool Acionar(string itemNaMao)
        {
            if (Valor != 0)
            {
                if (!permiteApagar) return false;
                Definir(0);
                return true;
            }

            if (!string.IsNullOrEmpty(itemExigido) && !string.Equals(itemNaMao, itemExigido, StringComparison.Ordinal))
            {
                Partida partida = Partida.Instancia;
                if (partida != null)
                {
                    if (string.Equals(itemExigido, "tocha", StringComparison.Ordinal))
                        partida.Avisar(partida.Inventario.Tem(itemExigido) ? Textos.T("puzzle.tocha_na_mao") : Textos.T("puzzle.precisa_tocha"));
                    else if (BancoItens.Item(itemExigido) != null)
                        partida.Avisar(Textos.F("puzzle.falta_item", BancoItens.Nome(itemExigido)));
                    else
                        partida.Avisar(Textos.T("puzzle.precisa_tocha"));
                }
                return false;
            }

            Definir(1);
            return true;
        }

        /// <summary>Texto pronto da tabela de localização para o botão Usar (E1b).</summary>
        public string RotuloSugerido()
        {
            return Valor == 0 ? Textos.T(chaveRotuloApagado) : Textos.T(chaveRotuloAceso);
        }

        protected override void AoMudarValor(int novoValor, bool silencioso)
        {
            if (visualChama != null) visualChama.SetActive(novoValor != 0);
            if (!silencioso && novoValor != 0 && !string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, transform.position);
        }
    }
}
