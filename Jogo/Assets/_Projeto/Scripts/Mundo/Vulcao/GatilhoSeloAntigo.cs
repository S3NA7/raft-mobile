using System;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Vulcao
{
    /// <summary>
    /// Pedestal de selo antigo na Ilha Vulcão (E12, puzzle "Os selos antigos"):
    /// funciona como encaixe de artefato das ilhas anteriores (Savana, Caverna, Pirata).
    /// Confere tanto os colecionáveis-artefato salvos em <see cref="EstadoJogo.ilhas"/>
    /// quanto itens alternativos no inventário (ex.: "ouro" do cofre pirata), sem consumir
    /// troféus permanentes, acende o artefato no topo do pedestal em (0, 1.32, 0) e avisa o
    /// <see cref="ControladorPuzzle"/>.
    /// </summary>
    [RequireComponent(typeof(InteragivelPuzzle))]
    public class GatilhoSeloAntigo : Gatilho, IAcionavelPuzzle
    {
        [Tooltip("ID da ilha de origem em EstadoJogo.ilhas (ex.: \"savana\", \"caverna\", \"pirata\").")]
        [SerializeField] private string idIlhaOrigem = "savana";

        [Tooltip("IDs de colecionáveis-artefato aceitos para ativar este selo (basta ter coletado um deles).")]
        [SerializeField] private string[] idsColecionaveisAceitos = new string[0];

        [Tooltip("IDs opcionais de itens no inventário que também comprovam a relíquia (ex.: \"ouro\" da Ilha Pirata).")]
        [SerializeField] private string[] idsItensAceitos = new string[0];

        [Tooltip("Visual da relíquia encaixada no topo do selo (0, 1.32, 0), ligado quando ativado.")]
        [SerializeField] private GameObject visualArtefatoEncaixado;

        [SerializeField] private string chaveRotulo = "puzzle.encaixar";
        [SerializeField] private string chaveAvisoFalta = "puzzle.precisa_item";
        [SerializeField] private string chaveAvisoAtivado = "";
        [SerializeField] private string eventoAudio = "placa";

        public bool Acionar(string itemNaMao = null)
        {
            if (Valor != 0) return false;

            Partida partida = Partida.Instancia;
            if (!PossuiArtefato(partida, itemNaMao))
            {
                if (partida != null && !string.IsNullOrEmpty(chaveAvisoFalta))
                    partida.Avisar(Textos.T(chaveAvisoFalta));
                return false;
            }

            Definir(1);
            return true;
        }

        public string RotuloSugerido()
        {
            if (Valor != 0) return Textos.T("vulcao.selo_ativo");
            if (!string.IsNullOrEmpty(chaveRotulo)
                && !string.Equals(chaveRotulo, "puzzle.encaixar", StringComparison.Ordinal)
                && !string.Equals(chaveRotulo, "vulcao.ativar_selo_savana", StringComparison.Ordinal)
                && !string.Equals(chaveRotulo, "vulcao.ativar_selo_caverna", StringComparison.Ordinal)
                && !string.Equals(chaveRotulo, "vulcao.ativar_selo_pirata", StringComparison.Ordinal))
                return Textos.T(chaveRotulo);
            return Textos.T("vulcao.ativar_selo");
        }

        protected override void AoMudarValor(int novoValor, bool silencioso)
        {
            bool ocupado = novoValor != 0;
            if (visualArtefatoEncaixado != null)
                visualArtefatoEncaixado.SetActive(ocupado);

            if (!silencioso && ocupado)
            {
                if (!string.IsNullOrEmpty(eventoAudio))
                    SistemaAudio.Tocar(eventoAudio, transform.position);
                if (!string.IsNullOrEmpty(chaveAvisoAtivado))
                    Partida.Instancia?.Avisar(Textos.T(chaveAvisoAtivado));
            }
        }

        private bool PossuiArtefato(Partida partida, string itemNaMao)
        {
            if (partida == null) return false;

            // 1. Verifica os colecionáveis-artefato registrados no save da ilha de origem.
            if (partida.Estado != null && idsColecionaveisAceitos != null && idsColecionaveisAceitos.Length > 0)
            {
                DadosIlhaTematica ilha = PersistirPuzzle.ObterIlha(partida.Estado, idIlhaOrigem);
                if (ilha != null)
                {
                    for (int i = 0; i < idsColecionaveisAceitos.Length; i++)
                    {
                        string idCol = idsColecionaveisAceitos[i];
                        if (!string.IsNullOrEmpty(idCol) && PersistirPuzzle.ColecionavelColetado(ilha, idCol))
                            return true;
                    }
                }
            }

            // 2. Verifica itens alternativos no inventário ou na mão (ex.: ouro do Cofre do Capitão).
            if (idsItensAceitos != null)
            {
                for (int i = 0; i < idsItensAceitos.Length; i++)
                {
                    string idItem = idsItensAceitos[i];
                    if (string.IsNullOrEmpty(idItem)) continue;
                    if (string.Equals(itemNaMao, idItem, StringComparison.Ordinal)) return true;
                    if (partida.Inventario.Quantidade(idItem) > 0) return true;
                }
            }

            return false;
        }
    }
}
