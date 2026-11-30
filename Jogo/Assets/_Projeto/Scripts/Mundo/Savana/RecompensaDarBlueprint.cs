using Jogo.Core;
using Jogo.Itens;
using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Savana
{
    /// <summary>
    /// Recompensa de puzzle que entrega e aplica o blueprint de uma receita usando o fluxo da E1b
    /// (<see cref="EfeitoAprenderReceita"/> via <see cref="Partida.UsarItem"/>), com reserva direta em
    /// <see cref="PersistirPuzzle.AprenderReceita"/>. Também pode consumir itens-chave do puzzle
    /// somente depois de resolvido (evitando perda em erros de sequência).
    /// </summary>
    public class RecompensaDarBlueprint : RecompensaPuzzle
    {
        [Tooltip("ID da receita aprendida (ex.: \"tocha\").")]
        [SerializeField] private string idReceita = "tocha";

        [Tooltip("ID do item de blueprint com EfeitoAprenderReceita (ex.: \"blueprint_tocha\").")]
        [SerializeField] private string idItemBlueprint = "blueprint_tocha";

        [Tooltip("Quando ligado, aplica o blueprint na hora (senão deixa na mochila para o jogador usar).")]
        [SerializeField] private bool aprenderNaHora = true;

        [Tooltip("Itens consumidos da mochila somente quando o puzzle é resolvido com sucesso.")]
        [SerializeField] private string[] consumirItensAoResolver = new string[0];

        public override void Executar(string idPuzzle, Vector3 origem)
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;

            // Consome chaves do puzzle apenas na resolução definitiva (evita softlock ao errar ordem).
            if (consumirItensAoResolver != null)
            {
                for (int i = 0; i < consumirItensAoResolver.Length; i++)
                {
                    string idChave = consumirItensAoResolver[i];
                    if (!string.IsNullOrEmpty(idChave) && partida.Inventario.Quantidade(idChave) > 0)
                        partida.Inventario.Remover(idChave, 1);
                }
            }

            if (string.IsNullOrEmpty(idReceita)) return;

            // FIX-03: a receita já é livre (a tocha). Não há o que aprender, então o prêmio é o item pronto.
            ReceitaDefinicao receita = BancoItens.ReceitaDe(idReceita);
            if (receita != null && !receita.precisaBlueprint)
            {
                partida.Dar(idReceita, 1);
                return;
            }

            bool jaConhecia = partida.ConheceReceita(idReceita);
            if (!jaConhecia && !string.IsNullOrEmpty(idItemBlueprint))
            {
                if (aprenderNaHora)
                {
                    partida.Inventario.Adicionar(idItemBlueprint, 1);
                    partida.UsarItem(idItemBlueprint);
                    // Reserva caso o asset do blueprint não tenha efeito configurado.
                    if (!partida.ConheceReceita(idReceita))
                    {
                        partida.Inventario.Remover(idItemBlueprint, 1);
                        PersistirPuzzle.AprenderReceita(partida.Estado, idReceita);
                    }
                }
                else
                {
                    partida.Dar(idItemBlueprint, 1);
                }
            }
            else if (!jaConhecia)
            {
                PersistirPuzzle.AprenderReceita(partida.Estado, idReceita);
            }

            if (aprenderNaHora && !jaConhecia && partida.ConheceReceita(idReceita))
                partida.Avisar(Textos.F("savana.blueprint_aprendido", BancoItens.Nome(idReceita)));
        }
    }
}
