using System;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Fechadura (GDD seção 8.1): destranca (1) quando acionada com a chave exigida na mão ou na mochila.
    /// </summary>
    [RequireComponent(typeof(InteragivelPuzzle))] // E1b: Usar
    public class GatilhoFechadura : Gatilho, IAcionavelPuzzle
    {
        [Tooltip("ID do item de chave exigido para destrancar (vazio = destranca direto).")]
        [SerializeField] private string idChaveExigida = "chave_teste";

        [Tooltip("Se ligado, consome 1 unidade da chave na mochila ao destrancar.")]
        [SerializeField] private bool consumirChave = true;

        [SerializeField] private GameObject visualTrancado;
        [SerializeField] private GameObject visualAberto;
        [SerializeField] private string eventoAudio = "porta_abre";

        // Usar (E1b): o InteragivelPuzzle chama Acionar(itemNaMao).
        public bool Acionar(string itemNaMao)
        {
            if (Valor != 0) return false;

            if (!string.IsNullOrEmpty(idChaveExigida))
            {
                Partida partida = Partida.Instancia;
                bool naMao = string.Equals(itemNaMao, idChaveExigida, StringComparison.Ordinal);
                bool naMochila = partida != null && partida.Inventario.Quantidade(idChaveExigida) > 0;
                if (!naMao && !naMochila)
                {
                    if (partida != null)
                    {
                        if (BancoItens.Item(idChaveExigida) != null)
                            partida.Avisar(Textos.F("puzzle.falta_item", BancoItens.Nome(idChaveExigida)));
                        else
                            partida.Avisar(Textos.T("puzzle.precisa_chave"));
                    }
                    return false;
                }

                if (consumirChave && naMochila)
                    partida.Inventario.Remover(idChaveExigida, 1);
            }

            Definir(1);
            return true;
        }

        /// <summary>Texto pronto da tabela de localização para o botão Usar (E1b).</summary>
        public string RotuloSugerido() => Valor == 0 ? Textos.T("puzzle.destrancar") : Textos.T("puzzle.destrancado");

        protected override void AoMudarValor(int novoValor, bool silencioso)
        {
            bool aberta = novoValor != 0;
            if (visualTrancado != null) visualTrancado.SetActive(!aberta);
            if (visualAberto != null) visualAberto.SetActive(aberta);

            if (!silencioso && aberta && !string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, transform.position);
        }
    }
}
