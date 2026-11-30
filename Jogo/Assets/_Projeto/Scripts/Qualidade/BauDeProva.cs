using Jogo.Construcao;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>Monta um baú pequeno com itens perto do jogador, para as fotos e para as medições das telas.</summary>
    public static class BauDeProva
    {
        /// <summary>Na célula livre mais perto (longe, o jogo fecharia a tela). null = não há célula livre.</summary>
        public static DadosEstacao Criar(Partida partida, Jangada jangada)
        {
            Vector3 jogador = jangada.transform.InverseTransformPoint(partida.PosicaoJogador);
            var melhor = new Vector2Int(int.MaxValue, 0);
            float menor = float.MaxValue;
            foreach (CelulaJangada c in jangada.Dados.celulas)
            {
                var celula = new Vector2Int(c.x, c.z);
                float distancia = (jangada.PosicaoLocal(celula) - jogador).sqrMagnitude;
                if (distancia >= menor || !jangada.PodeColocarEstacao(celula)) continue;
                menor = distancia;
                melhor = celula;
            }
            if (melhor.x == int.MaxValue || !jangada.AdicionarEstacao(melhor, BausDaJangada.Pequeno)) return null;

            DadosEstacao bau = jangada.Dados.Estacao(melhor.x, melhor.y);
            RecipienteItens espacos = partida.Baus.De(bau);
            espacos.Adicionar("tabua", 42);
            espacos.Adicionar("corda", 12);
            espacos.Adicionar("pedra", 30);
            espacos.Adicionar("lanca", 1, 0.1f);
            return bau;
        }
    }
}
